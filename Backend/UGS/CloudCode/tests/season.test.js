// Run: node --test Backend/UGS/CloudCode/tests
// Galactic Season: 28-day server seasons, one board per season, grace window, per-level bests, history.
const test = require("node:test");
const assert = require("node:assert/strict");
const submit = require("../../../../Assets/_Game/UGS/CloudCode/submit_campaign_run.js");
const season = require("../../../../Assets/_Game/UGS/CloudCode/get_galactic_season.js");
const start = require("../../../../Assets/_Game/UGS/CloudCode/start_campaign_run.js");

const logger = { info() {}, warning() {}, error() {} };
const { SEASON, runScore, seasonFor, creditSeason, applySeasonRun } = submit._internal;
const DAY = 24 * 3600 * 1000;
const S1_START = SEASON.epochUtcMs;
const S1_END = S1_START + 28 * DAY;
let now = S1_START + 14 * DAY;
Date.now = () => now;
SEASON.settleMs = 15; // > the fake store latency (0-3 ms), like 800 ms > Cloud Save latency in production
start._internal.CONFIG.settleMs = 2;
const pause = () => new Promise((r) => setTimeout(r, Math.floor(Math.random() * 3)));

function makeDeps() {
  const items = new Map();
  let seq = 0;
  const boards = new Map(); // boardId -> Map(player -> score)
  const board = (id) => (boards.has(id) ? boards.get(id) : boards.set(id, new Map()).get(id));
  return {
    items,
    boards,
    async listItems(p, player) {
      await pause();
      const out = [];
      for (const [k, v] of items) if (k.startsWith(player + "|")) out.push({ key: k.slice(player.length + 1), value: JSON.parse(JSON.stringify(v.value)), writeLock: v.lock });
      return out;
    },
    async putItem(p, player, key, value) {
      items.set(player + "|" + key, { value: JSON.parse(JSON.stringify(value)), lock: "l" + ++seq });
    },
    async readItem(p, player, key) {
      await pause();
      const e = items.get(player + "|" + key);
      return e ? { value: JSON.parse(JSON.stringify(e.value)), writeLock: e.lock } : null;
    },
    async readItems(p, player, keys) {
      return keys.filter((k) => items.has(player + "|" + k)).map((k) => ({ key: k, value: JSON.parse(JSON.stringify(items.get(player + "|" + k).value)) }));
    },
    async writeItem(p, player, key, value, writeLock) {
      await pause();
      const e = items.get(player + "|" + key);
      if (e && writeLock && e.lock !== writeLock) throw Object.assign(new Error("conflict"), { response: { status: 409 } });
      items.set(player + "|" + key, { value: JSON.parse(JSON.stringify(value)), lock: "l" + ++seq });
    },
    async sleep(ms) { await new Promise((r) => setTimeout(r, ms)); },
    async readBoardScore() { return 0; },
    async writeBoard() {},
    async readSeasonBoardScore(p, boardId, player) { return board(boardId).get(player) || 0; },
    async writeSeasonBoard(p, boardId, player, score) {
      const b = board(boardId);
      if (!b.has(player) || score > b.get(player)) b.set(player, score);
    },
    async readRank(p, boardId, player) {
      const b = board(boardId);
      if (!b.has(player)) return 0;
      return [...b.values()].filter((s) => s > b.get(player)).length + 1;
    },
  };
}

let n = 0;
const id = () => "run-season" + String(++n).padStart(5, "0");
const ctx = (env = "development", p = "player-A") => ({ projectId: "proj", playerId: p, environmentName: env });

async function startTicket(deps, runId, level, p = "player-A", env = "development") {
  start._deps = deps;
  await start({ params: { runId, levelId: level }, context: ctx(env, p), logger });
}

async function send(deps, runId, level, hp, p = "player-A", env = "development") {
  submit._deps = deps;
  return submit({ params: { runId, levelId: level, victory: true, hpPercent: hp, combatSeconds: 300, formulaVersion: 2 }, context: ctx(env, p), logger });
}

async function win(deps, level, hp, { env = "development", p = "player-A", ticket = true, runId = id() } = {}) {
  if (ticket) {
    await startTicket(deps, runId, level, p, env);
    now += 200 * 1000;
  }
  return send(deps, runId, level, hp, p, env);
}

const getSeason = (deps, env = "development", p = "player-A") => {
  season._deps = deps;
  return season({ context: ctx(env, p), logger });
};

test.beforeEach(() => {
  now = S1_START + 14 * DAY;
});

test("schedule is identical in both scripts; 28-day seasons from the epoch", () => {
  const sched = season._internal.SCHEDULE;
  assert.equal(sched.epochUtcMs, SEASON.epochUtcMs);
  assert.equal(sched.lengthDays, SEASON.lengthDays);
  assert.equal(sched.graceMs, SEASON.graceMs);
  assert.equal(sched.boardPrefix, SEASON.boardPrefix);
  assert.equal(SEASON.lengthDays, 28);
  assert.deepEqual(season._internal.LEVELS, submit._internal.LEVELS);
  const s1 = seasonFor(S1_START);
  assert.deepEqual([s1.number, s1.id, s1.boardId, s1.end - s1.start], [1, "S001", "galactic_season_s001", 28 * DAY]);
  assert.equal(seasonFor(S1_END - 1).id, "S001");
  assert.equal(seasonFor(S1_END).id, "S002");
  assert.equal(seasonFor(S1_START - 1).upcoming, true);
});

test("creditSeason: server ticket time decides; grace window; closed seasons get nothing", () => {
  assert.equal(creditSeason(S1_END - 60000, S1_END + 3600000).id, "S001", "started before the end, sent 1 h later: S001");
  assert.equal(creditSeason(S1_END - 60000, S1_END + SEASON.graceMs), null, "after the grace window: closed");
  assert.equal(creditSeason(0, S1_END + 3600000).id, "S002", "no ticket: server receive time decides");
  assert.equal(creditSeason(0, S1_START - 1), null, "before season 1: nothing");
});

test("applySeasonRun keeps per-level bests and ignores other seasons / tampered values", () => {
  const v = applySeasonRun(null, "S001", "level_01", 1400);
  assert.deepEqual(v, { v: 1, season: "S001", best: { level_01: 1400 }, total: 1400 });
  assert.equal(applySeasonRun(v, "S001", "level_01", 1200), null);
  assert.equal(applySeasonRun({ season: "S000", best: { level_01: 1750 } }, "S001", "level_01", 1000).total, 1000);
  assert.equal(applySeasonRun({ season: "S001", best: { level_01: 1e12, level_99: 5 } }, "S001", "level_02", 1400).best.level_99, undefined);
});

test("a victory raises the season board of ITS season; All-Time is a separate board", async () => {
  const deps = makeDeps();
  assert.equal((await win(deps, "level_01", 100)).status, "accepted");
  assert.equal(deps.boards.get("galactic_season_s001").get("player-A"), 1750);
  assert.equal(deps.boards.has("galactic_campaign_alltime"), false, "season code never touches the All-Time board");
});

test("new season starts from zero; the old board stays as the archive and shows in history with its rank", async () => {
  const deps = makeDeps();
  await win(deps, "level_01", 100, { p: "player-B" });
  await win(deps, "level_01", 80); // A: 1400 in S001, rank 2 behind B 1750
  now = S1_END + SEASON.graceMs + DAY; // S002, S001 finalized
  const s = await getSeason(deps);
  assert.deepEqual([s.seasonId, s.seasonNumber, s.state, s.score], ["S002", 2, "active", 0]);
  assert.deepEqual([s.previousSeasonId, s.previousScore, s.previousRank], ["S001", 1400, 2]);
  assert.equal(s.history.length, 1);
  assert.deepEqual(s.history[0], { seasonId: "S001", seasonNumber: 1, score: 1400, rank: 2, finalized: true });
  await win(deps, "level_01", 60);
  assert.equal((await getSeason(deps)).score, runScore(2, "level_01", 60));
  assert.equal(deps.boards.get("galactic_season_s001").get("player-A"), 1400, "archive untouched");
});

test("a run started before the end and sent within the grace window counts for the closing season", async () => {
  const deps = makeDeps();
  const runId = id();
  now = S1_END - 5 * 60000;
  await startTicket(deps, runId, "level_01");
  now = S1_END + 3600000; // 1 h into S002, still inside S001's grace
  assert.equal((await send(deps, runId, "level_01", 90)).status, "accepted");
  assert.equal(deps.boards.get("galactic_season_s001").get("player-A"), runScore(2, "level_01", 90));
  assert.equal(deps.boards.has("galactic_season_s002"), false, "not credited to the new season");
});

test("after the grace window a late run counts for no season (All-Time still does)", async () => {
  const deps = makeDeps();
  const runId = id();
  now = S1_END - 60000;
  await startTicket(deps, runId, "level_01");
  now = S1_END + SEASON.graceMs + 1000;
  assert.equal((await send(deps, runId, "level_01", 80)).status, "accepted");
  assert.equal(deps.boards.size, 0);
});

test("farming Level 1 cannot add up; duplicates never add season points", async () => {
  const deps = makeDeps();
  for (let i = 0; i < 5; i++) await win(deps, "level_01", 80);
  await win(deps, "level_02", 50);
  const runId = id();
  await win(deps, "level_03", 40, { runId });
  const before = (await getSeason(deps)).score;
  assert.equal((await send(deps, runId, "level_03", 40)).status, "duplicate");
  assert.equal((await getSeason(deps)).score, before);
  assert.equal(before, runScore(2, "level_01", 80) + runScore(2, "level_02", 50) + runScore(2, "level_03", 40));
});

test("concurrent first wins of a season on different levels: none lost", async () => {
  const deps = makeDeps();
  await win(deps, "level_01", 50);
  await win(deps, "level_02", 50);
  now = S1_END + SEASON.graceMs + DAY;
  const runs = [["level_01", 70], ["level_02", 70], ["level_03", 70]].map(([lvl, hp]) => ({ lvl, hp, runId: id() }));
  for (const r of runs) await startTicket(deps, r.runId, r.lvl);
  now += 200 * 1000;
  await Promise.all(runs.map((r) => send(deps, r.runId, r.lvl, r.hp)));
  assert.equal((await getSeason(deps)).score, runScore(2, "level_01", 70) + runScore(2, "level_02", 70) + runScore(2, "level_03", 70));
});

test("enforce (development): an unticketed run raises no season", async () => {
  const deps = makeDeps();
  assert.equal((await win(deps, "level_01", 80, { ticket: false })).status, "rejected");
  assert.equal(deps.boards.size, 0);
});

test("submit answer shape unchanged; season failures contained", async () => {
  const deps = makeDeps();
  deps.writeSeasonBoard = async () => { throw Object.assign(new Error("down"), { response: { status: 404 } }); }; // board not created
  const a = await win(deps, "level_01", 80);
  assert.deepEqual(Object.keys(a).sort(), ["campaignScore", "formulaVersion", "status", "synced"]);
  assert.equal(a.status, "accepted");
});

test("before season 1 the season is 'upcoming' and nothing is credited", async () => {
  const deps = makeDeps();
  now = S1_START - DAY;
  await win(deps, "level_01", 80);
  const s = await getSeason(deps);
  assert.deepEqual([s.state, s.seasonId, s.score], ["upcoming", "S001", 0]);
  assert.equal(deps.boards.size, 0);
});

test("production: season OFF everywhere; rewards OFF", async () => {
  const deps = makeDeps();
  assert.equal((await win(deps, "level_01", 80, { env: "production" })).status, "accepted");
  assert.equal([...deps.items.keys()].some((k) => k.includes("galactic_season_")), false);
  assert.equal((await getSeason(deps, "production")).status, "disabled");
  assert.deepEqual(SEASON.enabledEnvironments, ["development"]);
  assert.equal(season._internal.CONFIG.rewardsEnabled, false);
});

test("get_galactic_season answer shape is exactly what the client declares", async () => {
  const s = await getSeason(makeDeps());
  assert.deepEqual(Object.keys(s).sort(), ["boardId", "endUtcMs", "graceEndUtcMs", "history", "levels", "previousRank", "previousScore",
    "previousSeasonId", "reason", "rewardsEnabled", "score", "seasonId", "seasonNumber", "serverNowMs", "startUtcMs", "state", "status"]);
});

// ---------------------------------------------------------------- Phase C hardening (3.5)
const boardScoreOf = (deps, board, p = "player-A") => (deps.boards.has(board) ? deps.boards.get(board).get(p) : undefined);
test("registry: all three scripts + the Editor board tool carry the SAME server schedule", () => {
  const friends = require("../../../../Assets/_Game/UGS/CloudCode/get_friends_scores.js");
  assert.deepEqual(season._internal.SCHEDULE.schedules, SEASON.schedules);
  assert.deepEqual(friends._internal.SCHEDULE.schedules, SEASON.schedules);
  assert.equal(SEASON.schedules.production, undefined, "production season NOT active (proposal only)");
  const cs = require("node:fs").readFileSync(require("node:path").join(__dirname, "../../../../Assets/_Game/Scripts/Editor/Online/SeasonBoardTools.cs"), "utf8");
  assert.match(cs, /new DateTime\(2026, 11, 9, 0, 0, 0, DateTimeKind\.Utc\)/, "Editor tool epoch = development epoch");
  assert.match(cs, /LengthDays = 28/);
});

test("UTC boundaries: start, start-1 s, end, grace edge, after grace", () => {
  const sched = SEASON.schedules.development;
  assert.equal(seasonFor(S1_START, sched).id, "S001");
  assert.equal(seasonFor(S1_START - 1000, sched).upcoming, true);
  assert.equal(seasonFor(S1_END, sched).id, "S002", "the end instant belongs to the NEXT season");
  assert.equal(creditSeason(S1_END - 1, S1_END + SEASON.graceMs - 1, sched).id, "S001", "last ms of grace still counts");
  assert.equal(creditSeason(S1_END - 1, S1_END + SEASON.graceMs, sched), null, "grace edge is exclusive");
  assert.equal(creditSeason(S1_START - 1000, S1_START + 1000, sched), null, "a run started before season 1 earns no season");
});

test("never two active seasons: every instant maps to exactly one season", () => {
  const sched = SEASON.schedules.development;
  for (let t = S1_START; t < S1_START + 90 * DAY; t += 3 * 3600 * 1000) {
    const s = seasonFor(t, sched);
    assert.ok(s.start <= t && t < s.end);
  }
});

test("server registry: a season without a registered board earns nothing and shows 'unavailable'", async () => {
  const deps = makeDeps();
  now = S1_START + 100 * DAY; // S004 - not registered on development
  await win(deps, "level_01", 80);
  assert.equal(deps.boards.size, 0, "unregistered board never written");
  assert.equal([...deps.items.keys()].some((k) => k.includes("galactic_season_S004")), false);
  const s = await getSeason(deps);
  assert.deepEqual([s.state, s.boardId, s.score], ["unavailable", "", 0]);
});

test("client cannot move a run to another season: extra season / time params are ignored", async () => {
  const deps = makeDeps();
  const runId = id();
  await startTicket(deps, runId, "level_01");
  now += 200 * 1000;
  submit._deps = deps;
  const a = await submit({ params: { runId, levelId: "level_01", victory: true, hpPercent: 80, combatSeconds: 120, formulaVersion: 2,
    seasonId: "S002", boardId: "galactic_season_s002", startedAt: S1_END + DAY }, context: ctx(), logger });
  assert.equal(a.status, "accepted");
  assert.equal(deps.boards.has("galactic_season_s002"), false);
  assert.equal(deps.boards.get("galactic_season_s001").get("player-A"), runScore(2, "level_01", 80));
});

test("tickets: another account's ticket / another level / reused run id never score a season", async () => {
  const deps = makeDeps();
  await win(deps, "level_01", 50); // campaign order: level 2 is now allowed
  const runA = id();
  await startTicket(deps, runA, "level_01", "player-A");
  now += 200 * 1000;
  assert.equal((await send(deps, runA, "level_01", 80, "player-B")).status, "rejected", "B cannot use A's ticket (enforce)");
  const mismatch = await send(deps, runA, "level_02", 80, "player-A");
  assert.deepEqual([mismatch.status, mismatch.reason], ["rejected", "ticket_level_mismatch"], "ticket is bound to its level");
  assert.equal((await send(deps, runA, "level_01", 80, "player-A")).status, "accepted");
  assert.equal((await send(deps, runA, "level_01", 80, "player-A")).status, "duplicate", "a consumed run id adds nothing");
  assert.equal(deps.boards.get("galactic_season_s001").get("player-B"), undefined);
});

test("late runs: +2 h counts for the closing season, +6 h does not; All-Time is accepted either way", async () => {
  for (const [delay, counted] of [[2 * 3600 * 1000, true], [6 * 3600 * 1000, false]]) {
    const deps = makeDeps();
    const runId = id();
    now = S1_END - 10 * 60000;
    await startTicket(deps, runId, "level_01");
    now = S1_END + delay;
    assert.equal((await send(deps, runId, "level_01", 80)).status, "accepted");
    assert.equal(boardScoreOf(deps, "galactic_season_s001") !== undefined, counted);
    assert.equal(boardScoreOf(deps, "galactic_season_s002"), undefined, "never credited to the NEXT season");
  }
});

test("partial failure: record saved but board write failed -> reconciled by a resend or by get_galactic_season", async () => {
  const deps = makeDeps();
  const realWrite = deps.writeSeasonBoard;
  deps.writeSeasonBoard = async () => { throw Object.assign(new Error("timeout"), { response: { status: 503 } }); };
  const runId = id();
  assert.equal((await win(deps, "level_01", 80, { runId })).status, "accepted", "All-Time answer unaffected");
  assert.equal(boardScoreOf(deps, "galactic_season_s001"), undefined);
  deps.writeSeasonBoard = realWrite;
  await getSeason(deps); // reconciliation pass
  assert.equal(deps.boards.get("galactic_season_s001").get("player-A"), runScore(2, "level_01", 80));
  // resend path also heals (board already right -> no change)
  assert.equal((await send(deps, runId, "level_01", 80)).status, "duplicate");
  assert.equal(deps.boards.get("galactic_season_s001").get("player-A"), runScore(2, "level_01", 80));
});

test("reconciliation never touches an archived season", async () => {
  const deps = makeDeps();
  deps.items.set("player-A|galactic_season_S001", { value: { v: 1, season: "S001", best: { level_01: 1400 }, total: 1400 }, lock: "x" });
  now = S1_END + SEASON.graceMs + 1;
  await getSeason(deps);
  assert.equal(boardScoreOf(deps, "galactic_season_s001"), undefined, "closed board is final");
  now = S1_END + 3600 * 1000; // inside grace: the closing season is still repaired
  await getSeason(deps);
  assert.equal(deps.boards.get("galactic_season_s001").get("player-A"), 1400);
});

test("QA series: identical constants in the Editor board tool; development only; own key prefix", () => {
  const qa = SEASON.qaSchedules.development;
  const cs = require("node:fs").readFileSync(require("node:path").join(__dirname, "../../../../Assets/_Game/Scripts/Editor/Online/SeasonBoardTools.cs"), "utf8");
  assert.match(cs, /QaEpochUtc = new DateTime\(2026, 11, 23, 0, 0, 0, DateTimeKind\.Utc\)/);
  assert.equal(qa.epochUtcMs, Date.UTC(2026, 10, 23));
  assert.match(cs, new RegExp("QaLengthMinutes = " + qa.lengthMs / 60000 + ";"));
  assert.match(cs, new RegExp('QaBoardPrefix = "' + qa.boardPrefix + '"'));
  assert.deepEqual(Object.keys(SEASON.qaSchedules), ["development"]);
  assert.notEqual(qa.keyPrefix, SEASON.keyPrefix);
  const s = seasonFor(qa.epochUtcMs + 5 * qa.lengthMs + 1000, qa);
  assert.deepEqual([s.id, s.boardId, s.graceMs, s.registered], ["Q000006", "galactic_qa_q000006", 60000, true]);
  assert.equal(creditSeason(s.end - 1000, s.end + 59000, qa).id, "Q000006", "QA grace (1 min) honoured");
  assert.equal(creditSeason(s.end - 1000, s.end + 60000, qa), null);
});
