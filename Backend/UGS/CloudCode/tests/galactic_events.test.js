// Offline tests of galactic_events.js (Phase 4): schedule on server time, attempts, sessions, plausibility, rewards, idempotency,
// claims, acknowledgements, config validation, and the client wire classes (LiveOpsWire.cs) against the answers.
const test = require("node:test");
const assert = require("node:assert");
const fs = require("node:fs");
const path = require("node:path");
const script = require("../../../../Assets/_Game/UGS/CloudCode/galactic_events.js");
const I = script._internal;
const ME = "PLAYER" + "1".padStart(22, "0");
const OTHER = "PLAYER" + "2".padStart(22, "0");
const DAY = 86400000;
// Thursday 2026-11-26 12:00 UTC (day index 20418 -> divisible by 3 -> zombie invasion active)
const T0 = Date.UTC(2026, 10, 26, 12, 0, 0);

function world(now) {
  const w = { players: {}, boards: [], now: now || T0, lock: 0, failBoard: false };
  const err = (s) => Object.assign(new Error("http " + s), { response: { status: s } });
  w.deps = {
    now: () => w.now,
    async getPlayer(p, keys) { const out = {}; for (const k of keys) if (w.players[p] && w.players[p][k]) out[k] = structuredClone(w.players[p][k]); return out; },
    async setPlayer(p, items) {
      const store = w.players[p] || (w.players[p] = {});
      for (const it of items) if (it.writeLock && (!store[it.key] || store[it.key].writeLock !== it.writeLock)) throw err(store[it.key] ? 409 : 404);
      for (const it of items) if (!it.writeLock && store[it.key]) throw err(409);
      for (const it of items) store[it.key] = { value: structuredClone(it.value), writeLock: "L" + ++w.lock };
    },
    async addScore(board, p, score) { if (w.failBoard) throw err(404); w.boards.push({ board, p, score }); },
  };
  return w;
}

async function call(w, action, payload, who) {
  script._deps = w.deps;
  script._config = null;
  const logs = [];
  const r = await script({ params: { action, payloadJson: JSON.stringify(payload || {}) }, context: { playerId: who || ME, environmentName: "development" },
    logger: { error: (m) => logs.push(m), warning: (m) => logs.push(m) } });
  return { status: r.status, reason: r.reason, data: JSON.parse(r.dataJson) };
}

const startPayload = (instanceId, extra) => Object.assign({ instanceId, difficulty: "normal", appVersion: "1.0.0", playerLevel: 10, levelsCompleted: 5 }, extra || {});
const finishPayload = (sessionId, extra) => Object.assign({ sessionId, outcome: "defeat", waves: 5, kills: 80, bosses: 0, bossHpPct: 0, seconds: 120, baseHpPct: 0,
  towersBuilt: 4, upgrades: 2, objectives: [] }, extra || {});

test("defaults pass the config validator", () => {
  assert.deepStrictEqual(I.validateConfig(I.DEFAULTS), []);
});

test("invalid override falls back to defaults; rankRewards cannot be switched on", () => {
  const logs = [];
  assert.strictEqual(I.buildConfig({ modes: { x: { kind: 99 } } }, (m) => logs.push(m)), I.DEFAULTS);
  const bad = Object.assign({}, I.DEFAULTS, { flags: Object.assign({}, I.DEFAULTS.flags, { rankRewards: true }) });
  assert.ok(I.validateConfig(bad).some((p) => p.includes("rankRewards")));
  const good = I.buildConfig({ version: 7, announcements: [{ id: "a1", title: "Hi", body: "Welcome", startsAt: 0, endsAt: 0, priority: 1 }] });
  assert.strictEqual(good.version, 7);
  assert.strictEqual(logs.length, 1);
});

test("unapproved modifier or unknown rotation mode is refused", () => {
  const ev = structuredClone(I.DEFAULTS.events);
  ev[0].modifierSets = [[{ id: "god_mode", value: 1 }]];
  assert.ok(I.validateConfig(Object.assign({}, I.DEFAULTS, { events: ev })).some((p) => p.includes("not approved")));
  const ev2 = structuredClone(I.DEFAULTS.events);
  ev2[1].rotation = ["missing_mode"];
  assert.ok(I.validateConfig(Object.assign({}, I.DEFAULTS, { events: ev2 })).some((p) => p.includes("unknown mode")));
});

test("schedule: daily, weekly (Monday), weekend upcoming on Thursday, every-3-days, window", () => {
  const byId = (id) => I.DEFAULTS.events.find((e) => e.id === id);
  const daily = I.instancesOf(byId("daily_challenge"), T0).current;
  assert.strictEqual(daily.start, Date.UTC(2026, 10, 26));
  const weekly = I.instancesOf(byId("endless_survival"), T0).current;
  assert.strictEqual(new Date(weekly.start).getUTCDay(), 1); // Monday
  assert.ok(weekly.start <= T0 && T0 < weekly.end);
  const weekend = I.instancesOf(byId("weekend_madness"), T0).current;
  assert.strictEqual(new Date(weekend.start).getUTCDay(), 6);
  assert.ok(weekend.start > T0); // upcoming
  const window = I.instancesOf(byId("cosmic_treasure"), T0).current;
  assert.ok(window.start <= T0 && T0 < window.end);
});

test("events list: states, attempts, deterministic rotation and seed", async () => {
  const w = world();
  const r = await call(w, "events");
  assert.strictEqual(r.status, "ok");
  const ids = r.data.events.map((e) => e.eventId);
  assert.ok(ids.includes("daily_challenge") && ids.includes("endless_survival") && ids.includes("weekend_madness"));
  const weekend = r.data.events.find((e) => e.eventId === "weekend_madness");
  assert.strictEqual(weekend.state, "upcoming");
  const daily = r.data.events.find((e) => e.eventId === "daily_challenge");
  assert.strictEqual(daily.state, "active");
  assert.strictEqual(daily.attemptsLeft, 3);
  const r2 = await call(world(), "events");
  assert.strictEqual(r2.data.events.find((e) => e.eventId === "daily_challenge").modeId, daily.modeId);
  assert.strictEqual(r2.data.weekKey, r.data.weekKey);
});

test("start consumes one attempt; attempts run out; requirements and update checks", async () => {
  const w = world();
  const list = (await call(w, "events")).data.events;
  const gold = list.find((e) => e.eventId === "gold_rush");
  for (let i = 0; i < 3; i++) {
    const s = await call(w, "start", startPayload(gold.instanceId));
    assert.strictEqual(s.status, "ok", s.reason);
    assert.strictEqual(s.data.ticket.energyCost, 5);
  }
  assert.strictEqual((await call(w, "start", startPayload(gold.instanceId))).reason, "no_attempts");
  const boss = list.find((e) => e.eventId === "boss_hunt");
  assert.strictEqual((await call(w, "start", startPayload(boss.instanceId, { levelsCompleted: 1 }))).reason, "requirements_not_met");
  assert.strictEqual((await call(w, "start", startPayload(boss.instanceId, { difficulty: "impossible" }))).reason, "difficulty_not_available");
  assert.strictEqual((await call(w, "start", startPayload("weekend_madness@wk9999"))).reason, "event_not_found");
  const weekend = list.find((e) => e.eventId === "weekend_madness");
  assert.strictEqual((await call(w, "start", startPayload(weekend.instanceId))).reason, "event_not_started");
});

test("attempts reset at 00:00 UTC (server clock)", async () => {
  const w = world();
  const id = (await call(w, "events")).data.events.find((e) => e.eventId === "endless_survival").instanceId;
  for (let i = 0; i < 5; i++) assert.strictEqual((await call(w, "start", startPayload(id))).status, "ok");
  assert.strictEqual((await call(w, "start", startPayload(id))).reason, "no_attempts");
  w.now += DAY;
  assert.strictEqual((await call(w, "start", startPayload(id))).status, "ok");
});

test("finish: server score, completion grant once, idempotent, board submit best effort", async () => {
  const w = world();
  const id = (await call(w, "events")).data.events.find((e) => e.eventId === "endless_survival").instanceId;
  const t = (await call(w, "start", startPayload(id))).data.ticket;
  w.now += 130000;
  const f = await call(w, "finish", finishPayload(t.sessionId));
  assert.strictEqual(f.status, "ok", f.reason);
  assert.strictEqual(f.data.result.score, 5 * 1000 + 80 * 10);
  assert.strictEqual(f.data.result.grant.coins, 75);
  assert.strictEqual(f.data.result.milestonesReached[0], "s5k");
  assert.strictEqual(f.data.pending.length, 1);
  assert.deepStrictEqual(w.boards, [{ board: "galactic_survival_weekly", p: ME, score: 5800 }]);
  const again = await call(w, "finish", finishPayload(t.sessionId, { waves: 40, kills: 999 }));
  assert.strictEqual(again.reason, "already_finished");
  assert.strictEqual(again.data.result.score, 5800); // the first result stands
  assert.strictEqual(again.data.pending.length, 1); // never a second grant
});

test("finish refuses numbers the server clock cannot explain", async () => {
  const w = world();
  const id = (await call(w, "events")).data.events.find((e) => e.eventId === "endless_survival").instanceId;
  let t = (await call(w, "start", startPayload(id))).data.ticket;
  w.now += 60000;
  assert.strictEqual((await call(w, "finish", finishPayload(t.sessionId, { seconds: 600 }))).reason, "invalid_result");
  t = (await call(w, "start", startPayload(id))).data.ticket;
  w.now += 60000;
  assert.strictEqual((await call(w, "finish", finishPayload(t.sessionId, { waves: 30, seconds: 60 }))).reason, "invalid_result");
  t = (await call(w, "start", startPayload(id))).data.ticket;
  w.now += 60000;
  assert.strictEqual((await call(w, "finish", finishPayload(t.sessionId, { kills: 5000, seconds: 60 }))).reason, "invalid_result");
  const state = w.players[ME].ev_state.value;
  assert.strictEqual(state.pending.length, 0);
});

test("expired session and unknown session get no reward", async () => {
  const w = world();
  const id = (await call(w, "events")).data.events.find((e) => e.eventId === "gold_rush").instanceId;
  const t = (await call(w, "start", startPayload(id))).data.ticket;
  w.now += 20 * 60000 + 200000;
  assert.strictEqual((await call(w, "finish", finishPayload(t.sessionId, { seconds: 100 }))).reason, "session_expired");
  assert.strictEqual((await call(w, "finish", finishPayload("s0123456789abcdef"))).reason, "session_not_found");
});

test("a session of another player cannot be finished", async () => {
  const w = world();
  const id = (await call(w, "events")).data.events.find((e) => e.eventId === "gold_rush").instanceId;
  const t = (await call(w, "start", startPayload(id))).data.ticket;
  w.now += 120000;
  assert.strictEqual((await call(w, "finish", finishPayload(t.sessionId), OTHER)).reason, "session_not_found");
});

test("gold rush: per-battle cap and daily cap", async () => {
  const w = world();
  const id = (await call(w, "events")).data.events.find((e) => e.eventId === "gold_rush").instanceId;
  let total = 0;
  for (let i = 0; i < 3; i++) {
    const t = (await call(w, "start", startPayload(id))).data.ticket;
    w.now += 600000;
    const f = await call(w, "finish", finishPayload(t.sessionId, { kills: 1000, waves: 15, seconds: 590 }));
    total += f.data.result.grant ? f.data.result.grant.coins : 0;
  }
  assert.strictEqual(total, 2000); // 800 + 800 + 400 (daily cap)
});

test("boss hunt: victory needs a dead boss; first clear per difficulty once", async () => {
  const w = world();
  const ev = (await call(w, "events")).data.events.find((e) => e.eventId === "boss_hunt");
  let t = (await call(w, "start", startPayload(ev.instanceId, { difficulty: "hard" }))).data.ticket;
  w.now += 200000;
  assert.strictEqual((await call(w, "finish", finishPayload(t.sessionId, { outcome: "victory", bossHpPct: 30, waves: 2, seconds: 190 }))).reason, "invalid_result");
  t = (await call(w, "start", startPayload(ev.instanceId, { difficulty: "hard" }))).data.ticket;
  w.now += 200000;
  const f = await call(w, "finish", finishPayload(t.sessionId, { outcome: "victory", bossHpPct: 0, waves: 2, bosses: 1, seconds: 190 }));
  assert.strictEqual(f.status, "ok", f.reason);
  assert.deepStrictEqual([f.data.result.grant.coins, f.data.result.grant.gems], [500, 65]);
  assert.strictEqual(f.data.result.score, 10000 + (300 - 190) * 10);
  t = (await call(w, "start", startPayload(ev.instanceId, { difficulty: "hard" }))).data.ticket;
  w.now += 200000;
  const g = await call(w, "finish", finishPayload(t.sessionId, { outcome: "victory", bossHpPct: 0, waves: 2, bosses: 1, seconds: 190 }));
  assert.strictEqual(g.data.result.grant.gems, 5); // repeat clear: no first-clear bonus
});

test("cosmic treasure: objectives re-checked on the server, each paid once per event", async () => {
  const w = world();
  const id = (await call(w, "events")).data.events.find((e) => e.eventId === "cosmic_treasure").instanceId;
  let t = (await call(w, "start", startPayload(id))).data.ticket;
  w.now += 300000;
  const f = await call(w, "finish", finishPayload(t.sessionId, { kills: 160, waves: 10, seconds: 290, objectives: ["ct_hp80", "fake"] }));
  assert.deepStrictEqual([f.data.result.grant.coins, f.data.result.grant.gems], [500, 5]); // kill150 + wave10 only (hp80 needs victory)
  t = (await call(w, "start", startPayload(id))).data.ticket;
  w.now += 300000;
  const g = await call(w, "finish", finishPayload(t.sessionId, { kills: 160, waves: 10, seconds: 290 }));
  assert.strictEqual(g.data.result.hasGrant, false);
});

test("milestone claim once; ack removes pending; replaying a claim gets nothing", async () => {
  const w = world();
  const id = (await call(w, "events")).data.events.find((e) => e.eventId === "endless_survival").instanceId;
  const t = (await call(w, "start", startPayload(id))).data.ticket;
  w.now += 400000;
  await call(w, "finish", finishPayload(t.sessionId, { waves: 15, kills: 200, seconds: 390 }));
  const c = await call(w, "claim", { instanceId: id });
  assert.strictEqual(c.status, "ok", c.reason);
  assert.strictEqual(c.data.grant.coins, 150 + 300);
  assert.strictEqual((await call(w, "claim", { instanceId: id })).reason, "nothing_to_claim");
  const txs = c.data.pending.map((g) => g.tx);
  assert.strictEqual((await call(w, "ack", { txIds: txs })).data.acknowledged, 2);
  assert.strictEqual((await call(w, "ack", { txIds: txs })).reason, "already_acknowledged");
  assert.strictEqual((await call(w, "events")).data.pending.length, 0);
});

test("abandon closes the session without refunding the attempt", async () => {
  const w = world();
  const id = (await call(w, "events")).data.events.find((e) => e.eventId === "gold_rush").instanceId;
  const t = (await call(w, "start", startPayload(id))).data.ticket;
  assert.strictEqual((await call(w, "abandon", { sessionId: t.sessionId })).reason, "abandoned");
  w.now += 60000;
  assert.strictEqual((await call(w, "finish", finishPayload(t.sessionId, { seconds: 50 }))).reason, "invalid_result");
  const ev = (await call(w, "events")).data.events.find((e) => e.eventId === "gold_rush");
  assert.strictEqual(ev.attemptsLeft, 2);
});

test("previous weekly event stays claimable for the claim window", async () => {
  const w = world();
  const id = (await call(w, "events")).data.events.find((e) => e.eventId === "endless_survival").instanceId;
  const t = (await call(w, "start", startPayload(id))).data.ticket;
  w.now += 400000;
  await call(w, "finish", finishPayload(t.sessionId, { waves: 15, kills: 200, seconds: 390 }));
  const weekEnd = I.instancesOf(I.DEFAULTS.events.find((e) => e.id === "endless_survival"), T0).current.end;
  w.now = weekEnd + 3600000;
  const prev = (await call(w, "events")).data.events.find((e) => e.instanceId === id);
  assert.ok(prev, "previous instance listed");
  assert.strictEqual(prev.state, "claimable");
  assert.strictEqual((await call(w, "claim", { instanceId: id })).status, "ok");
  w.now = weekEnd + DAY + 1;
  assert.strictEqual((await call(w, "claim", { instanceId: id })).reason, "claim_closed");
});

test("config answer and disabled environment", async () => {
  const w = world();
  const c = await call(w, "config");
  assert.strictEqual(c.data.schema, 1);
  assert.strictEqual(c.data.flags.rankRewards, false);
  script._deps = w.deps;
  const r = await script({ params: { action: "config", payloadJson: "{}" }, context: { playerId: ME, environmentName: "production" }, logger: { error() {}, warning() {} } });
  assert.strictEqual(r.status, "disabled");
});

test("rate limit on writes", async () => {
  const w = world();
  let limited = false;
  for (let i = 0; i < 40 && !limited; i++) limited = (await call(w, "abandon", { sessionId: "s0123456789abcdef" })).reason === "rate_limited";
  assert.ok(limited);
});

test("client wire classes contain every field the script returns", () => {
  const cs = fs.readFileSync(path.join(__dirname, "../../../../Assets/_Game/Scripts/Runtime/LiveOps/LiveOpsWire.cs"), "utf8");
  const fieldsOf = (cls) => {
    const m = cs.match(new RegExp("class " + cls + "\\s*\\{([\\s\\S]*?)\\n    \\}"));
    assert.ok(m, cls);
    return new Set([...m[1].matchAll(/public [\w<>.\[\]]+ (\w+)( =|;)/g)].map((x) => x[1]));
  };
  const check = (cls, obj) => { const f = fieldsOf(cls); for (const k of Object.keys(obj)) assert.ok(f.has(k), cls + " misses " + k); };
  const w = world();
  return (async () => {
    const ev = await call(w, "events");
    check("EventsStateDto", ev.data);
    check("EventDto", ev.data.events[0]);
    check("MilestoneDto", ev.data.events.find((e) => e.milestones.length).milestones[0]);
    check("LiveOpsConfigDto", (await call(w, "config")).data);
    check("LiveOpsFlagsDto", I.DEFAULTS.flags);
    const id = ev.data.events.find((e) => e.eventId === "endless_survival").instanceId;
    const s = await call(w, "start", startPayload(id));
    check("StartDataDto", s.data);
    check("TicketDto", s.data.ticket);
    w.now += 130000;
    const f = await call(w, "finish", finishPayload(s.data.ticket.sessionId));
    check("FinishDataDto", f.data);
    check("BattleResultDto", f.data.result);
    check("GrantDto", f.data.result.grant);
    check("GrantWalletDto", { gems: 1, after: 1, rev: 1 }); // grant.wallet of a migrated account
  })();
});

// ---------------------------------------------------------------- Mail 4.0 economy: Gems paid into the server wallet
const giveWallet = (w, who = ME, gems = 3000) => {
  (w.players[who] || (w.players[who] = {})).wallet_v1 = { value: { v: 1, authoritative: true, gems, rev: 1, tx: {}, txOrder: [], seen: [] }, writeLock: "W0" };
};
const walletGems = (w, who = ME) => w.players[who].wallet_v1.value.gems;

async function bossWin(w, id) {
  const t = (await call(w, "start", startPayload(id, { difficulty: "hard" }))).data.ticket;
  w.now += 200000;
  return { t, f: await call(w, "finish", finishPayload(t.sessionId, { outcome: "victory", bossHpPct: 0, waves: 2, bosses: 1, seconds: 190 })) };
}

test("wallet: a migrated player's event result Gems go to the wallet once; a repeated finish pays nothing", async () => {
  const w = world();
  giveWallet(w);
  const id = (await call(w, "events")).data.events.find((e) => e.eventId === "boss_hunt").instanceId;
  const { t, f } = await bossWin(w, id);
  assert.strictEqual(f.status, "ok", f.reason);
  assert.deepStrictEqual(f.data.result.grant.wallet, { gems: 65, after: 3065, rev: 2 });
  assert.strictEqual(walletGems(w), 3065);
  assert.deepStrictEqual(f.data.pending[0].wallet, { gems: 65, after: 3065, rev: 2 }, "the pending entry carries the payment too");
  const again = await call(w, "finish", finishPayload(t.sessionId, { outcome: "victory", bossHpPct: 0, waves: 2, bosses: 1, seconds: 190 }));
  assert.strictEqual(again.reason, "already_finished");
  assert.strictEqual(again.data.result.grant.wallet.gems, 65);
  assert.strictEqual(walletGems(w), 3065);
});

test("wallet: no wallet = unchanged; wallet failure writes nothing and the finish can be retried", async () => {
  const plain = world();
  const pid = (await call(plain, "events")).data.events.find((e) => e.eventId === "boss_hunt").instanceId;
  const p = (await bossWin(plain, pid)).f;
  assert.strictEqual(p.data.result.grant.wallet, undefined);
  const w = world();
  giveWallet(w);
  const id = (await call(w, "events")).data.events.find((e) => e.eventId === "boss_hunt").instanceId;
  const set = w.deps.setPlayer;
  w.deps.setPlayer = async (who, items) => { if (items.some((x) => x.key === "wallet_v1")) throw Object.assign(new Error("down"), { response: { status: 503 } }); return set(who, items); };
  const { t, f } = await bossWin(w, id);
  assert.deepStrictEqual([f.status, f.reason], ["error", "service_unavailable"], "transient: the client keeps the finish and re-sends it");
  assert.strictEqual(walletGems(w), 3000);
  w.deps.setPlayer = set;
  const ok2 = await call(w, "finish", finishPayload(t.sessionId, { outcome: "victory", bossHpPct: 0, waves: 2, bosses: 1, seconds: 190 }));
  assert.strictEqual(ok2.status, "ok", ok2.reason);
  assert.strictEqual(walletGems(w), 3065);
});

test("wallet: milestone Gems are paid per milestone - concurrent claims pay once", async () => {
  const w = world();
  giveWallet(w);
  const id = (await call(w, "events")).data.events.find((e) => e.eventId === "endless_survival").instanceId;
  const t = (await call(w, "start", startPayload(id))).data.ticket;
  w.now += 400000;
  await call(w, "finish", finishPayload(t.sessionId, { waves: 15, kills: 200, seconds: 390 }));
  const before = walletGems(w);
  const all = await Promise.all([1, 2, 3].map(() => call(w, "claim", { instanceId: id })));
  const won = all.filter((x) => x.status === "ok");
  assert.strictEqual(won.length, 1);
  assert.strictEqual(won[0].data.grant.wallet.gems, won[0].data.grant.gems);
  assert.strictEqual(walletGems(w), before + won[0].data.grant.gems);
  assert.ok(Object.keys(w.players[ME].wallet_v1.value.tx).some((k) => k.startsWith("evm:" + id + ":")));
});

// ---------------------------------------------------------------- Mail 6.0: x2 battle speed (found by real QA)
test("x2 speed: game-time seconds up to 2x the server clock are accepted, beyond that refused; equals the client speed set", async () => {
  const cs = fs.readFileSync(path.join(__dirname, "../../../../Assets/_Game/Scripts/Runtime/Core/GameSpeedController.cs"), "utf8");
  const speeds = cs.match(/DefaultAllowedSpeeds = \{([^}]*)\}/)[1].split(",").map((x) => parseInt(x, 10));
  assert.strictEqual(I.MAX_GAME_SPEED, Math.max(...speeds), "server bound = the fastest speed a player can pick");
  const w = world();
  const id = (await call(w, "events")).data.events.find((e) => e.eventId === "cosmic_treasure").instanceId;
  // the real QA battle: 15 waves at x2 = about 2,458 game seconds in 1,229 real seconds, victory
  let t = (await call(w, "start", startPayload(id))).data.ticket;
  w.now += 1229000;
  const ok = await call(w, "finish", finishPayload(t.sessionId, { outcome: "victory", waves: 15, kills: 400, seconds: 2440, baseHpPct: 92 }));
  assert.strictEqual(ok.status, "ok", ok.reason);
  assert.ok(ok.data.result.grant && ok.data.result.grant.gems > 0, "earned objectives are paid");
  // stretched beyond x2 is still refused
  t = (await call(w, "start", startPayload(id))).data.ticket;
  w.now += 600000;
  assert.strictEqual((await call(w, "finish", finishPayload(t.sessionId, { seconds: 1250 }))).reason, "invalid_result");
});
