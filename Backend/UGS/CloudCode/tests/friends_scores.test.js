// Run: node --test Backend/UGS/CloudCode/tests
// get_friends_scores Phase A: the friends list comes from the Friends service (caller's token), never from the client.
const test = require("node:test");
const assert = require("node:assert/strict");
const script = require("../../../../Assets/_Game/UGS/CloudCode/get_friends_scores.js");

const logger = { info() {}, warning() {}, error() {} };
const ME = "player-me-0001";
const SB = script._internal.seasonBoardAt(Date.now()); // current season board
const ctx = (env = "development") => ({ projectId: "proj", playerId: ME, environmentName: env, accessToken: "token-of-me" });
const friend = (id) => ({ id: "rel-" + id, type: "FRIEND", members: [{ id: ME }, { id }] });
const block = (id) => ({ id: "blk-" + id, type: "BLOCK", members: [{ id: ME }, { id }] });
const request = (id) => ({ id: "req-" + id, type: "FRIEND_REQUEST", members: [{ id: ME, role: "SOURCE" }, { id, role: "TARGET" }] });

function deps({ relationships = [], scores = {}, relFail = 0, scoreFail = 0 } = {}) {
  const d = {
    scoreReads: [],
    relCalls: 0,
    async listRelationships(offset) {
      d.relCalls++;
      if (relFail) throw Object.assign(new Error("x"), { response: { status: relFail } });
      return relationships.slice(offset, offset + script._internal.CONFIG.pageSize);
    },
    async readScore(projectId, boardId, playerId) {
      d.scoreReads.push(playerId);
      if (scoreFail) throw Object.assign(new Error("x"), { response: { status: scoreFail } });
      const s = scores[boardId + "|" + playerId];
      return s === undefined ? null : { playerId, playerName: playerId + "#12345", score: s, updatedUtcMs: 1 };
    },
  };
  return d;
}

const call = (d, params, env) => {
  script._deps = d;
  return script({ params, context: ctx(env), logger });
};
const ids = (r) => r.entries.map((e) => e.playerId).sort();

test("friends come from the Friends service: me + mutual FRIENDs, scored ones only", async () => {
  const d = deps({
    relationships: [friend("friend-0001"), friend("friend-0002"), request("pending-0001")],
    scores: { "galactic_campaign_alltime|friend-0001": 1400, [`galactic_campaign_alltime|${ME}`]: 1490, "galactic_campaign_alltime|pending-0001": 9999 },
  });
  const r = await call(d, { boardId: "alltime" });
  assert.equal(r.status, "ok");
  assert.deepEqual(ids(r), ["friend-0001", ME].sort());
  assert.ok(!d.scoreReads.includes("pending-0001"), "a pending request is not a friend");
  assert.deepEqual(Object.keys(r).sort(), ["boardId", "entries", "reason", "status"]);
  assert.deepEqual(Object.keys(r.entries[0]).sort(), ["playerId", "playerName", "score", "updatedUtcMs"]);
});

test("FORGED list: arbitrary third-party ids sent by the client are ignored", async () => {
  const d = deps({ relationships: [friend("friend-0001")], scores: { "galactic_campaign_alltime|stranger-0001": 5000, "galactic_campaign_alltime|friend-0001": 1 } });
  const r = await call(d, { boardId: "alltime", playerIds: ["stranger-0001", "friend-0001"] });
  assert.deepEqual(ids(r), ["friend-0001"]);
  assert.ok(!d.scoreReads.includes("stranger-0001"), "a stranger's score is never even read");
});

test("BLOCK wins over FRIEND (either direction / stale friendship)", async () => {
  const d = deps({ relationships: [friend("friend-0001"), block("friend-0001"), friend("friend-0002")],
    scores: { "galactic_campaign_alltime|friend-0001": 100, "galactic_campaign_alltime|friend-0002": 200 } });
  const r = await call(d, { boardId: "alltime" });
  assert.deepEqual(ids(r), ["friend-0002"]);
});

test("filter can only narrow the verified set; the caller is always included", async () => {
  const d = deps({ relationships: [friend("friend-0001"), friend("friend-0002")],
    scores: { [SB + "|friend-0001"]: 10, [SB + "|friend-0002"]: 20, [SB + "|" + ME]: 30 } });
  const r = await call(d, { boardId: "season", playerIds: ["friend-0002"] });
  assert.deepEqual(ids(r), ["friend-0002", ME].sort());
});

test("more than 50 friends: relationships are paged (limit 50) up to maxFriends", async () => {
  const rels = Array.from({ length: 120 }, (_, i) => friend("friend-" + String(i).padStart(4, "0")));
  const d = deps({ relationships: rels });
  const r = await call(d, { boardId: "alltime" });
  assert.equal(r.status, "ok");
  assert.equal(d.relCalls, 3, "pages of 50: 50 + 50 + 20");
  assert.equal(d.scoreReads.length, 121, "120 friends + me");
});

test("empty alliance / no scores: ok with an empty (or self-only) list", async () => {
  const r = await call(deps({}), { boardId: "alltime" });
  assert.equal(r.status, "ok");
  assert.deepEqual(r.entries, []);
});

test("validation: unknown board, bad ids, too many filter ids", async () => {
  const d = deps({});
  assert.equal((await call(d, { boardId: "x" })).reason, "unknown_board");
  assert.equal((await call(d, { boardId: "alltime", playerIds: "nope" })).reason, "bad_player_ids");
  assert.equal((await call(d, { boardId: "alltime", playerIds: ["../hack"] })).reason, "bad_player_id");
  assert.equal((await call(d, { boardId: "alltime", playerIds: Array.from({ length: 201 }, (_, i) => "player-" + String(i).padStart(4, "0")) })).reason, "too_many_players");
  assert.equal(d.relCalls, 0);
});

test("Friends service down / board down: clean error answers, nothing leaks", async () => {
  const a = await call(deps({ relFail: 503 }), { boardId: "alltime" });
  assert.deepEqual([a.status, a.reason, a.entries.length], ["error", "friends_unavailable", 0]);
  const b = await call(deps({ relationships: [friend("friend-0001")], scoreFail: 503 }), { boardId: "season" });
  assert.deepEqual([b.status, b.reason, b.entries.length], ["error", "leaderboards_unavailable", 0]);
});

test("production is disabled; unauthenticated is rejected", async () => {
  assert.equal((await call(deps({}), { boardId: "alltime" }, "production")).status, "disabled");
  script._deps = deps({});
  const r = await script({ params: { boardId: "alltime" }, context: { projectId: "p", environmentName: "development" }, logger });
  assert.equal(r.reason, "unauthenticated");
});

test("verifiedFriends ignores malformed relationships and the caller's own id", () => {
  const set = script._internal.verifiedFriends([null, { type: "FRIEND" }, { type: "FRIEND", members: [{ id: ME }] }, friend("ok-friend-01"),
    { type: "FRIEND", members: [{ id: ME }, { id: "../bad" }] }], ME);
  assert.deepEqual([...set], ["ok-friend-01"]);
});

test("concurrency is bounded", async () => {
  let inFlight = 0, peak = 0;
  const rels = Array.from({ length: 40 }, (_, i) => friend("friend-" + String(i).padStart(4, "0")));
  const d = deps({ relationships: rels });
  d.readScore = async () => {
    inFlight++; peak = Math.max(peak, inFlight);
    await new Promise((r) => setTimeout(r, 2));
    inFlight--;
    return null;
  };
  await call(d, { boardId: "alltime" });
  assert.ok(peak <= script._internal.CONFIG.concurrency, "peak " + peak);
});

test("'season' = the CURRENT season board (same schedule as submit_campaign_run); none before season 1", () => {
  const submit = require("../../../../Assets/_Game/UGS/CloudCode/submit_campaign_run.js");
  const { SCHEDULE, seasonBoardAt, validate } = script._internal;
  const S = submit._internal.SEASON;
  assert.deepEqual(SCHEDULE.schedules, S.schedules, "same server registry in both scripts");
  assert.deepEqual([SCHEDULE.lengthDays, SCHEDULE.boardPrefix], [S.lengthDays, S.boardPrefix]);
  const DAY = 86400000;
  for (const ms of [S.epochUtcMs, S.epochUtcMs + 27 * DAY, S.epochUtcMs + 28 * DAY, S.epochUtcMs + 70 * DAY]) {
    assert.equal(seasonBoardAt(ms), submit._internal.seasonFor(ms).boardId);
  }
  assert.equal(seasonBoardAt(S.epochUtcMs + 400 * DAY), null, "a season past the registry has NO board (never guessed)");
  assert.equal(seasonBoardAt(S.epochUtcMs + DAY, "production"), null, "production has no schedule yet");
  assert.equal(validate({ boardId: "season" }, S.epochUtcMs + DAY, "production").error, "no_active_season");
  assert.equal(validate({ boardId: "season" }, S.epochUtcMs + 30 * DAY).input.board, "galactic_season_s002");
  assert.equal(validate({ boardId: "season" }, S.epochUtcMs - 1).error, "no_active_season");
  assert.equal(validate({ boardId: "@current_season" }).error, "unknown_board", "internal sentinel is not a public key");
  assert.equal(validate({ boardId: "toString" }).error, "unknown_board");
});
