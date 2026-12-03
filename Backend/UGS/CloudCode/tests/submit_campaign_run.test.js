// Run: node --test Backend/UGS/CloudCode/tests
// Offline tests of Assets/_Game/UGS/CloudCode/submit_campaign_run.js against in-memory Cloud Save + Leaderboards fakes.
// The fakes yield between every call (random delays), so concurrent submissions really interleave.
const test = require("node:test");
const assert = require("node:assert/strict");
const script = require("../../../../Assets/_Game/UGS/CloudCode/submit_campaign_run.js");

const { CONFIG, FORMULAS, LEVELS, validate, runScore } = script._internal;
// These tests cover scoring / replay / order / sync. Run tickets have their own file (run_tickets.test.js), so the
// ticket gate is switched off here (each node test file runs in its own process).
CONFIG.ticketModes.development = "off";
script._internal.SEASON.enabledEnvironments = []; // season scoring has its own file (season.test.js)
const logger = { info() {}, warning() {}, error() {} };
const pause = () => new Promise((r) => setTimeout(r, Math.floor(Math.random() * 4)));

function makeDeps() {
  const items = new Map(); // `${player}|${key}` -> value (Cloud Save protected, last write wins like a real blind write)
  const board = new Map(); // player -> { score, metadata }   ("Best score" strategy)
  const deps = {
    items,
    board,
    failBoardWrites: 0,
    failBoardReadStatus: 0,
    failListStatus: 0,
    boardWrites: 0,
    async listItems(projectId, playerId) {
      await pause();
      if (deps.failListStatus) throw Object.assign(new Error("list"), { response: { status: deps.failListStatus } });
      const out = [];
      for (const [k, v] of items) if (k.startsWith(playerId + "|")) out.push({ key: k.slice(playerId.length + 1), value: JSON.parse(JSON.stringify(v)) });
      return out;
    },
    async putItem(projectId, playerId, key, value) {
      await pause();
      items.set(playerId + "|" + key, JSON.parse(JSON.stringify(value)));
    },
    async readBoardScore(projectId, playerId) {
      await pause();
      if (deps.failBoardReadStatus) throw Object.assign(new Error("read"), { response: { status: deps.failBoardReadStatus } });
      const e = board.get(playerId);
      return e ? e.score : 0;
    },
    async writeBoard(projectId, playerId, score, metadata) {
      await pause();
      if (deps.failBoardWrites > 0) {
        deps.failBoardWrites--;
        throw Object.assign(new Error("unavailable"), { response: { status: 503 } });
      }
      deps.boardWrites++;
      const e = board.get(playerId);
      if (!e || score > e.score) board.set(playerId, { score, metadata });
    },
  };
  return deps;
}

let seq = 0;
function run(levelId, hp = 80, extra = {}) {
  return { runId: "run-" + (++seq).toString().padStart(8, "0"), levelId, victory: true, hpPercent: hp, combatSeconds: 700, formulaVersion: 2, ...extra };
}

function call(deps, params, playerId = "player-A", environmentName = "development") {
  script._deps = deps;
  return script({ params, context: { projectId: "proj", playerId, environmentName }, logger });
}

function callEnv(deps, params, environmentName) {
  script._deps = deps;
  return script({ params, context: { projectId: "proj", playerId: "player-A", environmentName }, logger });
}

const v2 = (level, hp) => runScore(2, level, hp);
const boardOf = (deps, p = "player-A") => (deps.board.get(p) || { score: 0 }).score;
const recordsOf = (deps, p = "player-A") => [...deps.items.keys()].filter((k) => k.startsWith(p + "|gcr_")).length;

// ------------------------------------------------------------------ formula v2

test("formula v2 matches the Unity table (integers, floor)", () => {
  assert.equal(v2("level_01", 100), 1750);
  assert.equal(v2("level_02", 100), 2450);
  assert.equal(v2("level_03", 100), 3150);
  assert.equal(v2("level_04", 100), 4025);
  assert.equal(v2("level_05", 100), 5250);
  assert.equal(Object.keys(LEVELS).reduce((s, id) => s + v2(id, 100), 0), 16625);
  assert.equal(v2("level_03", 82), 1800 + 738);
  assert.equal(v2("level_04", 33), 2300 + 379); // floor(2300*33/200)=379.5 -> 379
  assert.equal(v2("level_01", 0), 1000);
  assert.equal(v2("level_01", 99), 1495); // no perfect bonus below 100
  assert.equal(FORMULAS[2](1000, 100), 1750);
});

// ------------------------------------------------------------------ gates & validation

test("shipped file writes on development and production only", () => {
  delete require.cache[require.resolve("../../../../Assets/_Game/UGS/CloudCode/submit_campaign_run.js")];
  const fresh = require("../../../../Assets/_Game/UGS/CloudCode/submit_campaign_run.js");
  assert.deepEqual(fresh._internal.CONFIG.enabledEnvironments, ["development", "production"]);
  assert.equal(fresh._internal.CONFIG.formulaVersion, 2);
});

test("unknown environment answers disabled and writes nothing", async () => {
  const deps = makeDeps();
  for (const env of [undefined, "staging", "Production"]) {
    const a = await callEnv(deps, run("level_01"), env);
    assert.equal(a.status, "disabled");
  }
  assert.equal(deps.items.size, 0);
});

test("unauthenticated call is rejected", async () => {
  script._deps = makeDeps();
  const a = await script({ params: run("level_01"), context: { projectId: "p", environmentName: "development" }, logger });
  assert.equal(a.reason, "unauthenticated");
});

test("schema: wrong types, ranges, unknown level, loss, oversized payload", () => {
  const bad = [
    [{ ...run("level_01"), hpPercent: "100" }, "bad_hp"],
    [{ ...run("level_01"), hpPercent: 100.5 }, "bad_hp"],
    [{ ...run("level_01"), hpPercent: -1 }, "bad_hp"],
    [{ ...run("level_01"), hpPercent: 101 }, "bad_hp"],
    [{ ...run("level_01"), combatSeconds: 0 }, "implausible_duration"],
    [{ ...run("level_01"), combatSeconds: -5 }, "implausible_duration"],
    [{ ...run("level_01"), combatSeconds: 59 }, "implausible_duration"],
    [{ ...run("level_01"), combatSeconds: 1e9 }, "implausible_duration"],
    [{ ...run("level_01"), combatSeconds: NaN }, "implausible_duration"],
    [{ ...run("level_05"), combatSeconds: 300 }, "implausible_duration"],
    [{ ...run("level_99") }, "unknown_level"],
    [{ ...run("__proto__") }, "unknown_level"],
    [{ ...run("constructor") }, "unknown_level"],
    [{ ...run("level_01"), victory: false }, "not_a_victory"],
    [{ ...run("level_01"), victory: "true" }, "not_a_victory"],
    [{ ...run("level_01"), runId: "x" }, "bad_run_id"],
    [{ ...run("level_01"), runId: "bad id with spaces" }, "bad_run_id"],
    [{ ...run("level_01"), junk: "x".repeat(2000) }, "payload_too_large"],
  ];
  for (const [params, reason] of bad) assert.equal(validate(params).error, reason, JSON.stringify(params).slice(0, 80));
});

test("wrong formula version -> outdated_client (not a silent drop)", async () => {
  const deps = makeDeps();
  const a = await call(deps, run("level_01", 80, { formulaVersion: 1 }));
  assert.equal(a.status, "outdated_client");
  assert.equal(deps.items.size, 0);
});

test("client playerId / score / leaderboardId are ignored", async () => {
  const deps = makeDeps();
  const a = await call(deps, run("level_01", 50, { playerId: "victim", score: 999999, leaderboardId: "other" }));
  assert.equal(a.status, "accepted");
  assert.equal(a.campaignScore, v2("level_01", 50));
  assert.equal(deps.board.has("victim"), false);
  assert.equal(boardOf(deps), v2("level_01", 50));
});

// ------------------------------------------------------------------ scoring rules

test("first win accepted, synced, mirror written", async () => {
  const deps = makeDeps();
  const a = await call(deps, run("level_01", 80));
  assert.deepEqual([a.status, a.synced, a.campaignScore], ["accepted", true, 1400]);
  assert.deepEqual(deps.board.get("player-A").metadata.levels, [{ id: "level_01", best: 1400 }]);
  const summary = deps.items.get("player-A|galactic_campaign_state");
  assert.equal(summary.total, 1400);
  assert.equal(summary.synced, true);
});

test("duplicate runId: no double points, answers duplicate+synced", async () => {
  const deps = makeDeps();
  const p = run("level_01", 90);
  await call(deps, p);
  const again = await call(deps, p);
  assert.deepEqual([again.status, again.synced, again.campaignScore], ["duplicate", true, v2("level_01", 90)]);
  assert.equal(recordsOf(deps), 1);
});

test("lower replay never lowers; higher replay raises only that level; farming L1 cannot add up", async () => {
  const deps = makeDeps();
  await call(deps, run("level_01", 90));
  assert.equal((await call(deps, run("level_01", 40))).status, "not_improved");
  assert.equal(boardOf(deps), v2("level_01", 90));
  for (let i = 0; i < 10; i++) await call(deps, run("level_01", 100));
  assert.equal(boardOf(deps), 1750);
  await call(deps, run("level_02", 50));
  assert.equal(boardOf(deps), 1750 + v2("level_02", 50));
  assert.equal(recordsOf(deps), 3, "non-improving wins store nothing");
});

test("campaign order: level 3 before level 2 -> needs_replay(level_02), then accepted once L2 exists", async () => {
  const deps = makeDeps();
  await call(deps, run("level_01"));
  const p3 = run("level_03");
  const early = await call(deps, p3);
  assert.deepEqual([early.status, early.requiredLevelId], ["needs_replay", "level_02"]);
  await call(deps, run("level_02"));
  assert.equal((await call(deps, p3)).status, "accepted");
});

test("existing player with local progress but no server history: L4 needs replay from L1", async () => {
  const deps = makeDeps();
  const a = await call(deps, run("level_04"));
  assert.deepEqual([a.status, a.requiredLevelId], ["needs_replay", "level_03"]);
  assert.equal(boardOf(deps), 0, "local progress is never uploaded");
});

test("offline batch: 5 real wins sent back-to-back are all accepted (no 'match duration' spacing)", async () => {
  const deps = makeDeps();
  for (const id of Object.keys(LEVELS)) assert.equal((await call(deps, run(id, 100))).status, "accepted", id);
  assert.equal(boardOf(deps), 16625);
});

test("API rate limit: throttled with retry-after, nothing stored", async () => {
  const deps = makeDeps();
  let hp = 1;
  for (let i = 0; i < CONFIG.maxAcceptedPerHour; i++) assert.equal((await call(deps, run("level_01", hp++))).status, "accepted");
  const over = await call(deps, run("level_01", hp));
  assert.equal(over.status, "throttled");
  assert.ok(over.retryAfterSeconds >= 60);
  assert.equal(recordsOf(deps), CONFIG.maxAcceptedPerHour);
});

// ------------------------------------------------------------------ concurrency

test("two concurrent FIRST submissions (no state yet): both kept, nothing overwritten", async () => {
  for (let trial = 0; trial < 25; trial++) {
    const deps = makeDeps();
    const [a, b] = await Promise.all([call(deps, run("level_01", 60)), call(deps, run("level_01", 90))]);
    assert.ok([a.status, b.status].includes("accepted"));
    assert.equal(boardOf(deps), v2("level_01", 90), "best of both always wins");
    // after any later call the summary/board reflect the max of all records
    const resend = await call(deps, run("level_01", 10));
    assert.equal(resend.campaignScore, v2("level_01", 90));
  }
});

test("two concurrent submissions on DIFFERENT levels: total is the sum, never lost", async () => {
  for (let trial = 0; trial < 25; trial++) {
    const deps = makeDeps();
    await call(deps, run("level_01", 50));
    await call(deps, run("level_02", 50));
    const [a, b] = await Promise.all([call(deps, run("level_01", 100)), call(deps, run("level_02", 100))]);
    assert.equal(a.status, "accepted");
    assert.equal(b.status, "accepted");
    assert.equal(boardOf(deps), 1750 + 2450, "board = full total after both");
  }
});

test("same runId sent twice at the same time: one record, no double points", async () => {
  for (let trial = 0; trial < 25; trial++) {
    const deps = makeDeps();
    const p = run("level_01", 70);
    await Promise.all([call(deps, p), call(deps, p)]);
    assert.equal(recordsOf(deps), 1);
    assert.equal(boardOf(deps), v2("level_01", 70));
  }
});

test("ten concurrent mixed submissions: board equals the sum of per-level maxima", async () => {
  for (let trial = 0; trial < 10; trial++) {
    const deps = makeDeps();
    await call(deps, run("level_01", 10));
    await call(deps, run("level_02", 10));
    const batch = [];
    const hps = [20, 95, 40, 100, 60, 70, 30, 85, 55, 99];
    hps.forEach((hp, i) => batch.push(call(deps, run(i % 2 ? "level_02" : "level_01", hp))));
    await Promise.all(batch);
    await call(deps, run("level_01", 1)); // any later call reconciles
    const expect = Math.max(...hps.filter((_, i) => i % 2 === 0).map((h) => v2("level_01", h)))
      + Math.max(...hps.filter((_, i) => i % 2 === 1).map((h) => v2("level_02", h)));
    assert.equal(boardOf(deps), expect);
  }
});

// ------------------------------------------------------------------ partial failures between the two services

test("A: record saved but board write fails -> synced=false; resend (duplicate) heals the board", async () => {
  const deps = makeDeps();
  deps.failBoardWrites = 1;
  const p = run("level_01", 60);
  const first = await call(deps, p);
  assert.deepEqual([first.status, first.synced], ["accepted", false]);
  assert.equal(boardOf(deps), 0);
  const resend = await call(deps, p);
  assert.deepEqual([resend.status, resend.synced], ["duplicate", true]);
  assert.equal(boardOf(deps), v2("level_01", 60));
});

test("B/E: board written but the response is lost -> resend is a synced duplicate, no extra points", async () => {
  const deps = makeDeps();
  const p = run("level_01", 60);
  await call(deps, p); // pretend the client never saw this answer
  const writes = deps.boardWrites;
  const resend = await call(deps, p);
  assert.deepEqual([resend.status, resend.synced], ["duplicate", true]);
  assert.equal(deps.boardWrites, writes, "board already in sync: no write");
  assert.equal(boardOf(deps), v2("level_01", 60));
});

test("board read error -> synced=false (client keeps the run), later call heals", async () => {
  const deps = makeDeps();
  deps.failBoardReadStatus = 429;
  const p = run("level_01", 60);
  const a = await call(deps, p);
  assert.deepEqual([a.status, a.synced], ["accepted", false]);
  deps.failBoardReadStatus = 0;
  assert.equal((await call(deps, p)).synced, true);
});

test("Cloud Save errors (401/403/404/429/5xx) throw -> client gets a retryable error, nothing half-written", async () => {
  for (const status of [401, 403, 404, 429, 500, 503]) {
    const deps = makeDeps();
    deps.failListStatus = status;
    await assert.rejects(() => call(deps, run("level_01")), (e) => e.response.status === status);
    assert.equal(deps.items.size, 0);
    assert.equal(deps.board.size, 0);
  }
});

test("two players have independent records and entries", async () => {
  const deps = makeDeps();
  await call(deps, run("level_01", 100), "player-A");
  await call(deps, run("level_01", 10), "player-B");
  assert.equal(boardOf(deps, "player-A"), 1750);
  assert.equal(boardOf(deps, "player-B"), v2("level_01", 10));
  assert.equal(recordsOf(deps, "player-B"), 1);
});

test("malformed / tampered stored records are ignored", async () => {
  const deps = makeDeps();
  deps.items.set("player-A|gcr_forged0001", { v: 1, f: 2, level: "level_01", score: 999999, at: 1 });
  deps.items.set("player-A|gcr_forged0002", { v: 1, f: 2, level: "nope", score: 100, at: 1 });
  const a = await call(deps, run("level_01", 0));
  assert.equal(a.campaignScore, 1000, "records above the level maximum are not trusted");
});
