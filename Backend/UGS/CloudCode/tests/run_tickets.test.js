// Run: node --test Backend/UGS/CloudCode/tests
// Run tickets: start_campaign_run issues a server-timed ticket, submit_campaign_run checks it before an improvement.
// In-memory Cloud Save with writeLock semantics (409 on a stale lock) and a controllable clock.
const test = require("node:test");
const assert = require("node:assert/strict");
const start = require("../../../../Assets/_Game/UGS/CloudCode/start_campaign_run.js");
const submit = require("../../../../Assets/_Game/UGS/CloudCode/submit_campaign_run.js");

const logger = { info() {}, warning() {}, error() {} };
const T0 = Date.UTC(2026, 10, 23, 10, 0, 0);
let now = T0;
Date.now = () => now;
start._internal.CONFIG.settleMs = 5; // real setTimeout in tests: keep the creation-window wait short
submit._internal.SEASON.enabledEnvironments = []; // season scoring has its own file (season.test.js)
const pause = (max) => new Promise((r) => setTimeout(r, Math.floor(Math.random() * max)));

function makeDeps() {
  const items = new Map(); // `${player}|${key}` -> { value, lock }
  let lockSeq = 0;
  const deps = {
    items,
    conflictsToInject: 0,
    board: new Map(),
    jitterMs: 0, // random delay before every read / write (concurrency tests)
    slowBlindRun: null, // a run id whose BLIND (lock-less) write is held back slowBlindMs
    slowBlindMs: 0,
    async sleep(ms) {
      await new Promise((r) => setTimeout(r, ms));
    },
    // --- start_campaign_run
    async readItem(projectId, playerId, key) {
      if (deps.jitterMs) await pause(deps.jitterMs);
      const e = items.get(playerId + "|" + key);
      return e ? { value: JSON.parse(JSON.stringify(e.value)), writeLock: e.lock } : null;
    },
    async writeItem(projectId, playerId, key, value, writeLock) {
      if (deps.jitterMs) await pause(deps.jitterMs);
      if (!writeLock && deps.slowBlindRun && value.list.some((t) => t.run === deps.slowBlindRun)) await deps.sleep(deps.slowBlindMs);
      const k = playerId + "|" + key;
      const e = items.get(k);
      if (deps.conflictsToInject > 0) {
        deps.conflictsToInject--;
        // someone else wrote in between: bump the lock so this write is stale
        if (e) e.lock = "lock-" + ++lockSeq;
        throw Object.assign(new Error("conflict"), { response: { status: 409 } });
      }
      if (e && writeLock && e.lock !== writeLock) throw Object.assign(new Error("conflict"), { response: { status: 409 } });
      items.set(k, { value: JSON.parse(JSON.stringify(value)), lock: "lock-" + ++lockSeq });
    },
    // --- submit_campaign_run
    async listItems(projectId, playerId) {
      const out = [];
      for (const [k, v] of items) if (k.startsWith(playerId + "|")) out.push({ key: k.slice(playerId.length + 1), value: JSON.parse(JSON.stringify(v.value)) });
      return out;
    },
    async putItem(projectId, playerId, key, value) {
      items.set(playerId + "|" + key, { value: JSON.parse(JSON.stringify(value)), lock: "lock-" + ++lockSeq });
    },
    async readBoardScore(projectId, playerId) {
      const e = deps.board.get(playerId);
      return e ? e.score : 0;
    },
    async writeBoard(projectId, playerId, score) {
      const e = deps.board.get(playerId);
      if (!e || score > e.score) deps.board.set(playerId, { score });
    },
  };
  return deps;
}

function ctx(env = "development", playerId = "player-A") {
  return { projectId: "proj", playerId, environmentName: env };
}

function startRun(deps, runId, levelId = "level_01", env = "development", playerId = "player-A") {
  start._deps = deps;
  return start({ params: { runId, levelId, clientVersion: "test" }, context: ctx(env, playerId), logger });
}

function submitRun(deps, runId, levelId = "level_01", hp = 80, seconds = 90, env = "development", playerId = "player-A") {
  submit._deps = deps;
  return submit({
    params: { runId, levelId, victory: true, hpPercent: hp, combatSeconds: seconds, formulaVersion: 2, clientVersion: "test" },
    context: ctx(env, playerId),
    logger,
  });
}

const tickets = (deps, p = "player-A") => {
  const e = deps.items.get(p + "|galactic_run_tickets");
  return e ? e.value.list : [];
};

test.beforeEach(() => {
  now = T0;
});

// ------------------------------------------------------------------ start_campaign_run

test("both scripts share the same level table", () => {
  assert.deepEqual(start._internal.LEVELS, submit._internal.LEVELS);
});

test("issues a server-timed ticket bound to the run id and level", async () => {
  const deps = makeDeps();
  const r = await startRun(deps, "run-aaaa0001");
  assert.equal(r.status, "issued");
  assert.equal(r.issuedAt, T0);
  assert.equal(r.expiresAt, T0 + start._internal.CONFIG.ticketTtlMs);
  assert.deepEqual(tickets(deps).map((t) => [t.run, t.level, t.at]), [["run-aaaa0001", "level_01", T0]]);
});

test("a resend returns the same ticket (same start time); a different level for the same run id is refused", async () => {
  const deps = makeDeps();
  await startRun(deps, "run-aaaa0002");
  now += 5000;
  const again = await startRun(deps, "run-aaaa0002");
  assert.equal(again.issuedAt, T0, "start time cannot be moved by resending");
  assert.equal(tickets(deps).length, 1);
  const other = await startRun(deps, "run-aaaa0002", "level_02");
  assert.equal(other.status, "rejected");
  assert.equal(other.reason, "run_id_reused");
});

test("bad input, unknown level and disabled environment are refused", async () => {
  const deps = makeDeps();
  assert.equal((await startRun(deps, "x")).reason, "bad_run_id");
  assert.equal((await startRun(deps, "run-aaaa0003", "level_99")).reason, "unknown_level");
  assert.equal((await startRun(deps, "run-aaaa0004", "level_01", "staging")).status, "disabled", "unknown environment");
});

test("ticket issuing is rate limited per hour", async () => {
  const deps = makeDeps();
  const max = start._internal.CONFIG.maxIssuedPerHour;
  for (let i = 0; i < max; i++) {
    now += 1000;
    assert.equal((await startRun(deps, "run-rate" + String(i).padStart(4, "0"))).status, "issued");
  }
  const r = await startRun(deps, "run-rate9999");
  assert.equal(r.status, "throttled");
  assert.ok(r.retryAfterSeconds >= 60);
  now += 3600 * 1000;
  assert.equal((await startRun(deps, "run-rate9999")).status, "issued");
});

test("the list stays bounded and expired tickets are dropped", async () => {
  const deps = makeDeps();
  const { maxTickets, ticketTtlMs } = start._internal.CONFIG;
  for (let i = 0; i < maxTickets + 10; i++) {
    now += 120 * 1000; // under the hourly limit
    await startRun(deps, "run-cap" + String(i).padStart(5, "0"));
  }
  assert.equal(tickets(deps).length, maxTickets);
  assert.equal(tickets(deps)[0].run, "run-cap00010", "oldest dropped first");
  now += ticketTtlMs + 1;
  await startRun(deps, "run-capfresh");
  assert.deepEqual(tickets(deps).map((t) => t.run), ["run-capfresh"]);
});

test("a concurrent write (409) is retried on a fresh read, nothing is lost", async () => {
  const deps = makeDeps();
  await startRun(deps, "run-conf0001");
  deps.conflictsToInject = 2;
  const r = await startRun(deps, "run-conf0002");
  assert.equal(r.status, "issued");
  assert.deepEqual(tickets(deps).map((t) => t.run), ["run-conf0001", "run-conf0002"]);
  deps.conflictsToInject = 10;
  assert.equal((await startRun(deps, "run-conf0003")).status, "busy");
});

test("race: 15 concurrent FIRST level starts (fresh player, no key yet) - every ticket survives", async () => {
  const deps = makeDeps();
  deps.jitterMs = 4;
  const saved = start._internal.CONFIG.settleMs;
  start._internal.CONFIG.settleMs = 40; // > the fake's worst read->write gap
  try {
    const ids = Array.from({ length: 15 }, (_, i) => "run-race" + String(i).padStart(4, "0"));
    const answers = await Promise.all(ids.map((id) => startRun(deps, id)));
    assert.ok(answers.every((a) => a.status === "issued"), JSON.stringify(answers.map((a) => a.status)));
    assert.deepEqual(tickets(deps).map((t) => t.run).sort(), ids.slice().sort());
  } finally {
    start._internal.CONFIG.settleMs = saved;
  }
});

test("race: a STALLED blind write lands after others wrote - erased tickets are re-added", async () => {
  const deps = makeDeps();
  const saved = start._internal.CONFIG.settleMs;
  start._internal.CONFIG.settleMs = 150;
  deps.slowBlindRun = "run-slow0001"; // reads "no key", then its blind write lands 60 ms later
  deps.slowBlindMs = 60;
  try {
    const slow = startRun(deps, "run-slow0001");
    await new Promise((r) => setTimeout(r, 5));
    const a = startRun(deps, "run-aaaa1111"); // creates the key (blind) while B is stalled
    await new Promise((r) => setTimeout(r, 15));
    const c = startRun(deps, "run-cccc2222"); // locked write on the young key
    const answers = await Promise.all([slow, a, c]);
    assert.ok(answers.every((x) => x.status === "issued"));
    assert.deepEqual(tickets(deps).map((t) => t.run).sort(), ["run-aaaa1111", "run-cccc2222", "run-slow0001"]);
  } finally {
    start._internal.CONFIG.settleMs = saved;
  }
});

test("race: concurrent resends of the SAME run id create exactly one ticket", async () => {
  const deps = makeDeps();
  deps.jitterMs = 4;
  const answers = await Promise.all(Array.from({ length: 8 }, () => startRun(deps, "run-same0001")));
  assert.ok(answers.every((a) => a.status === "issued"));
  assert.equal(tickets(deps).filter((t) => t.run === "run-same0001").length, 1);
});

test("old keys without a creation time are treated as old (no wait), new keys record it", async () => {
  const deps = makeDeps();
  deps.items.set("player-A|galactic_run_tickets", { value: { v: 1, list: [] }, lock: "lock-legacy" });
  let slept = 0;
  deps.sleep = async () => { slept++; };
  await startRun(deps, "run-legacy01");
  assert.equal(slept, 0, "legacy key: no creation-window wait");
  assert.equal(deps.items.get("player-A|galactic_run_tickets").value.c, 0);
  const fresh = makeDeps();
  fresh.sleep = async () => { slept++; };
  await startRun(fresh, "run-fresh001");
  assert.equal(fresh.items.get("player-A|galactic_run_tickets").value.c, T0);
  assert.equal(slept, 1, "fresh key: one settle + re-check");
});

test("tickets are per player: another player's ticket does not exist for me", async () => {
  const deps = makeDeps();
  await startRun(deps, "run-shared01", "level_01", "development", "player-B");
  now += 120 * 1000;
  const r = await submitRun(deps, "run-shared01");
  assert.equal(r.status, "rejected");
  assert.equal(r.reason, "ticket_required");
});

// ------------------------------------------------------------------ submit_campaign_run with tickets (enforce)

test("enforce: an improvement without a ticket is refused, nothing is written", async () => {
  const deps = makeDeps();
  const r = await submitRun(deps, "run-none0001");
  assert.equal(r.status, "rejected");
  assert.equal(r.reason, "ticket_required");
  assert.equal(deps.board.size, 0);
  assert.equal([...deps.items.keys()].filter((k) => k.includes("gcr_")).length, 0);
});

test("enforce: a ticketed run is accepted once enough real time passed (x2 speed + slack)", async () => {
  const deps = makeDeps();
  await startRun(deps, "run-good0001");
  now += 31 * 1000; // 31 s real -> up to 31*2+30 = 92 s of game time
  const r = await submitRun(deps, "run-good0001", "level_01", 80, 90);
  assert.equal(r.status, "accepted", JSON.stringify(r));
  assert.equal(r.synced, true);
  const rec = deps.items.get("player-A|gcr_run-good0001").value;
  assert.equal(rec.t, 1, "record stamped as ticket-verified");
});

test("enforce: claiming more game time than the server clock allows is refused", async () => {
  const deps = makeDeps();
  await startRun(deps, "run-fast0001");
  now += 10 * 1000; // 10 s real -> at most 50 s of game time, but level_01 needs 60+
  const r = await submitRun(deps, "run-fast0001", "level_01", 100, 60);
  assert.equal(r.reason, "duration_exceeds_ticket");
  now += 200 * 1000;
  assert.equal((await submitRun(deps, "run-fast0001", "level_01", 100, 60)).status, "accepted", "same run, later: allowed");
});

test("enforce: a ticket of another level, or an expired ticket, is refused", async () => {
  const deps = makeDeps();
  await startRun(deps, "run-lvl00001", "level_02");
  now += 300 * 1000;
  assert.equal((await submitRun(deps, "run-lvl00001", "level_01")).reason, "ticket_level_mismatch");

  await startRun(deps, "run-exp00001", "level_01");
  now += start._internal.CONFIG.ticketTtlMs + 1;
  assert.equal((await submitRun(deps, "run-exp00001", "level_01")).reason, "ticket_expired");
});

test("enforce: resends and worse replays never need a ticket again (idempotent)", async () => {
  const deps = makeDeps();
  await startRun(deps, "run-idem0001");
  now += 120 * 1000;
  assert.equal((await submitRun(deps, "run-idem0001", "level_01", 90, 120)).status, "accepted");
  // the ticket list is wiped (e.g. bounded out): the same run is still answered as a duplicate
  deps.items.delete("player-A|galactic_run_tickets");
  const again = await submitRun(deps, "run-idem0001", "level_01", 90, 120);
  assert.equal(again.status, "duplicate");
  assert.equal(again.synced, true);
  const worse = await submitRun(deps, "run-idem0002", "level_01", 10, 120);
  assert.equal(worse.status, "not_improved", "no write -> no ticket needed");
});

// ------------------------------------------------------------------ observe mode (production default)

test("SHIPPED CONFIG: tickets issued on development + production; production submit stays OBSERVE", () => {
  assert.deepEqual(start._internal.CONFIG.enabledEnvironments, ["development", "production"]);
  assert.equal(submit._internal.CONFIG.ticketModes.production, "observe", "enforce on production is NOT approved");
  assert.equal(submit._internal.CONFIG.ticketModes.development, "enforce");
});

test("observe (production): old clients - no ticket at all - keep working end to end", async () => {
  const deps = makeDeps();
  // an old build: never calls start_campaign_run, sends exactly the old parameters
  const first = await submitRun(deps, "run-old00001", "level_01", 80, 300, "production");
  assert.equal(first.status, "accepted");
  assert.equal(first.synced, true);
  assert.equal((await submitRun(deps, "run-old00001", "level_01", 80, 300, "production")).status, "duplicate", "resend");
  assert.equal((await submitRun(deps, "run-old00002", "level_01", 40, 300, "production")).status, "not_improved", "worse replay");
  assert.equal((await submitRun(deps, "run-old00003", "level_02", 100, 300, "production")).status, "accepted", "next level");
  assert.equal(deps.board.get("player-A").score, submit._internal.runScore(2, "level_01", 80) + submit._internal.runScore(2, "level_02", 100));
});

test("observe (production): a ticketed run is stamped verified, a too-fast claim is still ACCEPTED (stamped 0)", async () => {
  const deps = makeDeps();
  await startRun(deps, "run-obsT0001", "level_01", "production");
  now += 120 * 1000;
  assert.equal((await submitRun(deps, "run-obsT0001", "level_01", 80, 90, "production")).status, "accepted");
  assert.equal(deps.items.get("player-A|gcr_run-obsT0001").value.t, 1);
  await startRun(deps, "run-obsT0002", "level_01", "production");
  const fast = await submitRun(deps, "run-obsT0002", "level_01", 100, 3000, "production");
  assert.equal(fast.status, "accepted", "observe never refuses");
  assert.equal(deps.items.get("player-A|gcr_run-obsT0002").value.t, 0);
});

test("observe: production accepts runs without a ticket but stamps them unverified", async () => {
  const deps = makeDeps();
  const r = await submitRun(deps, "run-obs00001", "level_01", 80, 90, "production");
  assert.equal(r.status, "accepted");
  assert.equal(deps.items.get("player-A|gcr_run-obs00001").value.t, 0);
});

test("checkTicket is pure and honours the modes", () => {
  const { checkTicket } = submit._internal;
  const input = { runId: "run-pure0001", levelId: "level_01", hp: 80, seconds: 90 };
  const value = { list: [{ run: "run-pure0001", level: "level_01", at: T0, exp: T0 + 1e9 }] };
  assert.deepEqual(checkTicket(value, input, T0 + 31000, "enforce"), { ok: true, verified: true, reason: null });
  assert.equal(checkTicket(null, input, T0, "enforce").ok, false);
  assert.equal(checkTicket(null, input, T0, "observe").ok, true);
  assert.equal(checkTicket(null, input, T0, "off").ok, true);
});
