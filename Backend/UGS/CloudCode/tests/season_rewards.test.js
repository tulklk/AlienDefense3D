// Run: node --test Backend/UGS/CloudCode/tests
// season_rewards: server-decided entitlements, exactly-once claim protocol (claim -> local apply -> ack).
const test = require("node:test");
const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const rewards = require("../../../../Assets/_Game/UGS/CloudCode/season_rewards.js");
const submit = require("../../../../Assets/_Game/UGS/CloudCode/submit_campaign_run.js");

const logger = { info() {}, warning() {}, error() {} };
const { CONFIG, SCHEDULE, TIERS, REWARDS, pointTier, placementTitle } = rewards._internal;
const DAY = 86400000;
const S1_START = SCHEDULE.schedules.development.epochUtcMs;
const S1_FINAL = S1_START + 28 * DAY + SCHEDULE.graceMs; // S001 finalized from here
let now = S1_FINAL + DAY;
Date.now = () => now;
const pause = () => new Promise((r) => setTimeout(r, Math.floor(Math.random() * 3)));

function makeDeps({ totals = {}, ranks = {}, board = null } = {}) {
  // board: sorted scores of the season board (desc) for the FINAL snapshot cuts; default = the ranked players above
  const finals = new Map();
  const items = new Map();
  let seq = 0;
  for (const [player, perSeason] of Object.entries(totals)) {
    for (const [sid, best] of Object.entries(perSeason)) items.set(player + "|galactic_season_" + sid, { value: { v: 1, season: sid, best }, lock: "s" + ++seq });
  }
  const d = {
    items,
    writes: 0,
    failWrites: 0,
    async readItem(p, player, key) {
      await pause();
      const e = items.get(player + "|" + key);
      return e ? { value: JSON.parse(JSON.stringify(e.value)), writeLock: e.lock } : null;
    },
    async writeItem(p, player, key, value, writeLock) {
      await pause();
      if (d.failWrites > 0) { d.failWrites--; throw Object.assign(new Error("down"), { response: { status: 503 } }); }
      const e = items.get(player + "|" + key);
      if (e && e.lock !== writeLock) throw Object.assign(new Error("conflict"), { response: { status: 409 } });
      if (!e && writeLock) throw Object.assign(new Error("conflict"), { response: { status: 409 } });
      d.writes++;
      items.set(player + "|" + key, { value: JSON.parse(JSON.stringify(value)), lock: "l" + ++seq });
    },
    async readRank(p, boardId, player) { return (ranks[player] && ranks[player][boardId]) || 0; },
    finals,
    finalReads: 0,
    async readFinal(p, customId, key) { d.finalReads++; return finals.has(customId + "|" + key) ? JSON.parse(JSON.stringify(finals.get(customId + "|" + key))) : null; },
    async writeFinal(p, customId, key, value) { if (!finals.has(customId + "|" + key)) finals.set(customId + "|" + key, JSON.parse(JSON.stringify(value))); },
    async readCut(p, boardId, position) {
      const scores = board || Object.values(ranks).filter((r) => r[boardId]).map(() => 1);
      return { score: scores.length >= position ? scores[position - 1] : 0, total: scores.length };
    },
  };
  return d;
}

const ctx = (p = "player-A", env = "development") => ({ projectId: "proj", playerId: p, environmentName: env });
const call = (deps, params, p, env) => {
  rewards._deps = deps;
  return rewards({ params, context: ctx(p, env), logger });
};
const list = (deps, p) => call(deps, { action: "list" }, p);
const claim = (deps, id, device = "device-A-0001", p) => call(deps, { action: "claim", entitlementId: id, deviceId: device }, p);
const ack = (deps, id, tx, device = "device-A-0001", p) => call(deps, { action: "ack", entitlementId: id, transactionId: tx, deviceId: device }, p);

// A: 10,050 pts (Platinum) and rank 7 -> tier + Cosmic Legend placement. B: 1,400 pts rank 2 -> Bronze only (score too low for a title).
const standard = () => makeDeps({
  totals: { "player-A": { S001: { level_01: 1750, level_02: 2450, level_03: 2850, level_04: 3000 } }, "player-B": { S001: { level_01: 1400 } } },
  ranks: { "player-A": { galactic_season_s001: 7 }, "player-B": { galactic_season_s001: 2 } },
});

test.beforeEach(() => { now = S1_FINAL + DAY; });

test("tier + title rules: thresholds, top-N needs a minimum score, no score = nothing", () => {
  assert.deepEqual([pointTier(999), pointTier(1000), pointTier(9500), pointTier(16625)], ["", "bronze", "platinum", "diamond"]);
  assert.equal(placementTitle(1, 500), "", "a tiny board never gives Legend to a low score");
  assert.equal(placementTitle(10, 9500), "legend");
  assert.equal(placementTitle(11, 9500), "elite");
  assert.equal(placementTitle(100, 5999), "");
  assert.equal(placementTitle(0, 16000), "", "no rank = no title");
});

test("tier config is identical to the client LeaderboardConfig defaults", () => {
  const cs = fs.readFileSync(path.join(__dirname, "../../../../Assets/_Game/Scripts/Runtime/Leaderboard/LeaderboardConfig.cs"), "utf8");
  assert.match(cs, new RegExp("_seasonTierThresholds = \\{ " + TIERS.thresholds.join(", ") + " \\}"));
  assert.match(cs, new RegExp("_eliteMinScore = " + TIERS.eliteMinScore + ";"));
  assert.match(cs, new RegExp("_legendMinScore = " + TIERS.legendMinScore + ";"));
  assert.deepEqual(SCHEDULE.schedules, submit._internal.SEASON.schedules, "same season registry as submit");
  assert.equal(SCHEDULE.graceMs, submit._internal.SEASON.graceMs);
});

test("list: entitlements come from server data; separate tier + placement entitlements", async () => {
  const deps = standard();
  const a = await list(deps);
  assert.equal(a.status, "ok");
  assert.equal(a.seasons.length, 1);
  const s = a.seasons[0];
  assert.deepEqual([s.seasonId, s.rank, s.score], ["S001", 7, 10050]);
  assert.deepEqual(s.entitlements.map((e) => [e.entitlementId, e.tier, e.coins, e.gems, e.claimStatus]),
    [["S001:placement", "legend", 32000, 120, "eligible"], ["S001:tier", "platinum", 12000, 30, "eligible"]]);
  const b = await list(deps, "player-B");
  assert.deepEqual(b.seasons[0].entitlements.map((e) => e.entitlementId), ["S001:tier"]);
});

test("valid claim -> same transaction on retry -> ack -> delivered; never twice", async () => {
  const deps = standard();
  const c1 = await claim(deps, "S001:tier");
  assert.deepEqual([c1.status, c1.coins, c1.gems], ["claimed", 12000, 30]);
  assert.match(c1.transactionId, rewards._internal.TX);
  const c2 = await claim(deps, "S001:tier"); // response lost -> retry
  assert.equal(c2.transactionId, c1.transactionId, "retry returns the SAME transaction id");
  assert.equal((await ack(deps, "S001:tier", c1.transactionId)).status, "delivered");
  assert.equal((await ack(deps, "S001:tier", c1.transactionId)).status, "delivered", "ack is idempotent");
  const c3 = await claim(deps, "S001:tier");
  assert.deepEqual([c3.status, c3.coins], ["already_delivered", 0], "delivered = nothing more to grant");
  const p = await claim(deps, "S001:placement");
  assert.equal(p.status, "claimed", "claiming the tier never blocks the placement entitlement");
});

test("concurrent claims (two taps / two devices at once): one binding, one transaction id", async () => {
  const deps = standard();
  const results = await Promise.all([
    claim(deps, "S001:tier", "device-A-0001"), claim(deps, "S001:tier", "device-A-0001"),
    claim(deps, "S001:tier", "device-B-0002"), claim(deps, "S001:tier", "device-B-0002"),
  ]);
  const claimed = results.filter((r) => r.status === "claimed");
  const txs = new Set(claimed.map((r) => r.transactionId));
  assert.equal(txs.size, 1, "all successful claims share one transaction id");
  const devices = new Set(results.map((r) => r.status));
  assert.ok([...devices].every((s) => s === "claimed" || s === "pending_other_device"), JSON.stringify([...devices]));
});

test("BINDING: device A claims and crashes before ack; device B is refused after 24 h AND after a week; A finishes", async () => {
  const deps = standard();
  const a = await claim(deps, "S001:tier", "device-A-0001"); // A applied it locally, then crashed before the ack
  assert.equal(a.status, "claimed");
  for (const later of [1, 25, 24 * 7]) {
    now += later * 3600 * 1000;
    const b = await claim(deps, "S001:tier", "device-B-0002");
    assert.deepEqual([b.status, b.transactionId, b.coins], ["pending_other_device", "", 0], "B never receives the grant (" + later + " h)");
  }
  const bList = await list(deps);
  rewards._deps = deps;
  const bView = await rewards({ params: { action: "list", deviceId: "device-B-0002" }, context: ctx(), logger });
  assert.equal(bView.seasons[0].entitlements.find((e) => e.entitlementId === "S001:tier").claimStatus, "other_device", "B is told, never handed the id");
  assert.equal(bList.seasons.length, 1);
  const again = await claim(deps, "S001:tier", "device-A-0001"); // A reopens a week later
  assert.deepEqual([again.status, again.transactionId], ["claimed", a.transactionId], "bound device gets the SAME id (its local ledger skips it)");
  assert.equal((await ack(deps, "S001:tier", a.transactionId, "device-B-0002")).reason, "bad_transaction", "only the bound device can ack");
  assert.equal((await ack(deps, "S001:tier", a.transactionId, "device-A-0001")).status, "delivered");
  assert.equal((await claim(deps, "S001:tier", "device-B-0002")).status, "already_delivered");
  assert.equal((await claim(deps, "S001:tier", "device-A-0001")).status, "already_delivered");
});

test("canonical transaction ids: composite key, unique per player / entitlement / config version (no hash collisions possible)", () => {
  const { transactionId, TX } = rewards._internal;
  const seen = new Set();
  for (let p = 0; p < 500; p++) {
    for (const ent of ["S001:tier", "S001:placement", "S002:tier", "Q000123:placement"]) {
      for (const v of [1, 2]) {
        const id = transactionId("player-" + String(p).padStart(8, "0"), ent, v);
        assert.match(id, TX);
        assert.equal(seen.has(id), false, id);
        seen.add(id);
      }
    }
  }
  assert.equal(seen.size, 500 * 4 * 2);
  // a forged id for another player / entitlement never matches what the server stores for the caller
  assert.notEqual(transactionId("player-A", "S001:tier", 1), transactionId("player-B", "S001:tier", 1));
});

test("undelivered claims survive pruning; delivered ones of old seasons are pruned and never re-issued", async () => {
  const deps = standard();
  await claim(deps, "S001:tier", "device-A-0001"); // claimed, never acked
  await claim(deps, "S001:placement", "device-A-0001");
  await ack(deps, "S001:placement", (await claim(deps, "S001:placement", "device-A-0001")).transactionId, "device-A-0001");
  now = S1_START + 9 * 28 * DAY;
  const again = await claim(deps, "S001:tier", "device-A-0001");
  assert.equal(again.reason || again.status, "unknown_season", "outside the window nothing can be claimed again");
  const ledger = deps.items.get("player-A|galactic_season_rewards").value;
  assert.ok(ledger.seasons.S001, "the undelivered tier claim is kept for support (never re-evaluated)");
});

test("QA series: isolated ledger, keys and boards; never sees the real seasons", async () => {
  const deps = standard();
  rewards._deps = deps;
  const qa = await rewards({ params: { action: "list", qaSeries: true }, context: ctx(), logger });
  assert.equal(qa.status, "ok");
  assert.equal(qa.seasons.some((x) => x.seasonId.startsWith("S")), false);
  assert.equal(deps.items.has("player-A|galactic_season_rewards"), false, "the real ledger is not created by a QA call");
  const submit = require("../../../../Assets/_Game/UGS/CloudCode/submit_campaign_run.js");
  const season = require("../../../../Assets/_Game/UGS/CloudCode/get_galactic_season.js");
  assert.deepEqual(SCHEDULE.qaSchedules, submit._internal.SEASON.qaSchedules);
  assert.deepEqual(SCHEDULE.qaSchedules, season._internal.SCHEDULE.qaSchedules);
  assert.equal(SCHEDULE.qaSchedules.production, undefined, "no QA series on production");
});

test("fake / foreign transaction ids and other accounts are refused", async () => {
  const deps = standard();
  const a = await claim(deps, "S001:tier");
  assert.equal((await ack(deps, "S001:tier", "gsr:v1:S001:tier:1:player-B")).reason, "bad_transaction");
  assert.equal((await ack(deps, "S001:placement", a.transactionId)).reason, "bad_transaction", "tx of another entitlement");
  const b = await ack(deps, "S001:tier", a.transactionId, "device-B-0002", "player-B");
  assert.equal(b.reason, "bad_transaction", "B cannot ack A's transaction (ids are bound to the player)");
  assert.equal((await claim(deps, "S001:placement", "device-B-0002", "player-B")).reason, "not_eligible", "B has no placement");
});

test("validation: bad entitlement, bad device, unknown / unregistered / unfinished season, bad action", async () => {
  const deps = standard();
  assert.equal((await claim(deps, "S001:everything")).reason, "bad_entitlement");
  assert.equal((await claim(deps, "S001:tier", "x")).reason, "bad_device");
  assert.equal((await claim(deps, "S009:tier")).reason, "unknown_season");
  assert.equal((await call(deps, { action: "grant" })).reason, "bad_action");
  now = S1_FINAL - 1; // grace not over
  assert.equal((await claim(deps, "S001:tier")).reason, "season_not_finalized");
  assert.equal((await list(deps)).seasons.length, 0, "nothing listed before finalization");
});

test("no participation = no entitlement (nothing invented)", async () => {
  const deps = standard();
  const c = await list(deps, "player-C");
  assert.deepEqual(c.seasons[0].entitlements, []);
  assert.equal((await claim(deps, "S001:tier", "device-C-0003", "player-C")).reason, "not_eligible");
});

test("reward definition change after issue: issued entitlements keep their snapshot", async () => {
  const deps = standard();
  await list(deps); // snapshot taken
  const before = REWARDS.tier.platinum.coins;
  REWARDS.tier.platinum.coins = 99999;
  const versionBefore = CONFIG.rewardConfigVersion;
  CONFIG.rewardConfigVersion = versionBefore + 1;
  try {
    const c = await claim(deps, "S001:tier");
    assert.equal(c.coins, before, "amount from the snapshot, not the new table");
    assert.equal((await list(deps)).seasons[0].configVersion, versionBefore);
  } finally {
    REWARDS.tier.platinum.coins = before;
    CONFIG.rewardConfigVersion = versionBefore;
  }
});

test("server errors: write failure answers error (nothing claimed); a retry then succeeds", async () => {
  const deps = standard();
  await list(deps);
  deps.failWrites = 1;
  const e = await claim(deps, "S001:tier");
  assert.deepEqual([e.status, e.transactionId], ["error", ""]);
  const ok = await claim(deps, "S001:tier");
  assert.equal(ok.status, "claimed");
});

test("ledger read failure -> error, no grant", async () => {
  const deps = standard();
  deps.readItem = async () => { throw Object.assign(new Error("down"), { response: { status: 500 } }); };
  const r = await claim(deps, "S001:tier");
  assert.deepEqual([r.status, r.coins], ["error", 0]);
});

test("environments: production disabled; unauthenticated rejected; answer shape fixed", async () => {
  const deps = standard();
  assert.equal((await call(deps, { action: "list" }, "player-A", "production")).status, "disabled");
  assert.deepEqual(CONFIG.claimEnvironments, ["development"]);
  rewards._deps = deps;
  assert.equal((await rewards({ params: { action: "list" }, context: { projectId: "p", environmentName: "development" }, logger })).reason, "unauthenticated");
  const a = await list(deps);
  assert.deepEqual(Object.keys(a).sort(), ["claimEnabled", "coins", "configVersion", "definitions", "entitlementId", "gems", "reason",
    "rewardsEnabled", "seasons", "status", "transactionId", "walletAfter", "walletGems", "walletRev"]);
  assert.deepEqual(Object.keys(a.seasons[0]).sort(), ["configVersion", "entitlements", "finalized", "rank", "score", "seasonId", "seasonNumber"]);
  assert.deepEqual(Object.keys(a.seasons[0].entitlements[0]).sort(), ["claimStatus", "coins", "entitlementId", "gems", "kind", "tier", "transactionId"]);
});

test("old seasons outside the window are pruned and never re-issued", async () => {
  const deps = standard();
  await claim(deps, "S001:tier");
  now = S1_START + 9 * 28 * DAY; // 8 seasons later: S001 left the evaluation window
  const l = await list(deps);
  assert.equal(l.seasons.some((s) => s.seasonId === "S001"), false);
  assert.equal((await claim(deps, "S001:tier")).reason, "unknown_season");
});

// ---------------------------------------------------------------- 5.0: global final snapshot, ties, recovery, spoofing
const twelve = () => {
  // 12 ranked players; positions 10 and 11 are TIED at 9,600 (both >= Legend minimum 9,500)
  const board = [16000, 15000, 14000, 13000, 12000, 11000, 10500, 10200, 10000, 9600, 9600, 9000];
  const best = (score) => ({ level_01: score }); // totals only matter; level ids validated loosely by seasonTotal
  return makeDeps({
    totals: { "player-T10": { S001: best(9600) }, "player-T11": { S001: best(9600) }, "player-T12": { S001: best(9000) } },
    ranks: { "player-T10": { galactic_season_s001: 10 }, "player-T11": { galactic_season_s001: 11 }, "player-T12": { galactic_season_s001: 12 } },
    board,
  });
};

test("ties at the Top-10 cut share the placement (score rule, not API order); below the cut = no title", async () => {
  const deps = twelve();
  const at = async (p) => (await list(deps, p)).seasons[0].entitlements.filter((e) => e.kind === "placement").map((e) => e.tier);
  assert.deepEqual(await at("player-T10"), ["legend"]);
  assert.deepEqual(await at("player-T11"), ["legend"], "rank 11 but tied with rank 10 -> same reward");
  assert.deepEqual(await at("player-T12"), ["elite"], "below the Top-10 cut, inside Top 100 and >= 6,000");
});

test("GLOBAL final snapshot is written once; later evaluations use the stored cuts even if a recomputation would differ", async () => {
  const deps = twelve();
  await list(deps, "player-T10");
  const stored = deps.finals.get("galactic_season_final|S001");
  assert.deepEqual([stored.v, stored.ranked, stored.legendCut, stored.tieRule], [1, 12, 9600, "score_at_cut_inclusive"]);
  deps.finals.set("galactic_season_final|S001", { ...stored, legendCut: 9700 }); // snapshot is the source of truth
  const t11 = (await list(deps, "player-T11")).seasons[0].entitlements.filter((e) => e.kind === "placement").map((e) => e.tier);
  assert.deepEqual(t11, ["elite"], "evaluated against the STORED snapshot, not a fresh board read");
  const snapT10 = deps.items.get("player-T10|galactic_season_rewards").value.seasons.S001;
  assert.equal(snapT10.finalVersion, 1, "the player snapshot records which final version it used");
});

test("lost device: recovery request is audited and idempotent, never re-binds automatically, even after 30 days", async () => {
  const deps = standard();
  const a = await claim(deps, "S001:tier", "device-A-0001"); // phone A claimed (maybe applied) then was lost
  const r1 = await call(deps, { action: "recover", entitlementId: "S001:tier", deviceId: "device-N-0009" });
  assert.equal(r1.status, "recovery_requested");
  assert.equal((await call(deps, { action: "recover", entitlementId: "S001:tier", deviceId: "device-N-0009" })).status, "recovery_requested", "idempotent");
  rewards._deps = deps;
  const view = await rewards({ params: { action: "list", deviceId: "device-N-0009" }, context: ctx(), logger });
  assert.equal(view.seasons[0].entitlements.find((e) => e.entitlementId === "S001:tier").claimStatus, "recovery_pending");
  now += 30 * DAY;
  const n = await claim(deps, "S001:tier", "device-N-0009");
  assert.deepEqual([n.status, n.transactionId, n.coins], ["pending_other_device", "", 0], "no automatic takeover after 30 days");
  const e = deps.items.get("player-A|galactic_season_rewards").value.seasons.S001.entitlements["S001:tier"];
  assert.equal(e.device, "device-A-0001");
  assert.equal(e.recovery.length, 1, "audit record kept once");
  assert.equal((await call(deps, { action: "recover", entitlementId: "S001:tier", deviceId: "device-A-0001" })).reason, "nothing_to_recover");
  await ack(deps, "S001:tier", a.transactionId, "device-A-0001");
  assert.equal((await call(deps, { action: "recover", entitlementId: "S001:tier", deviceId: "device-N-0009" })).reason, "nothing_to_recover", "delivered = nothing to recover");
});

test("LIMIT documented: a client that sends another device's id is indistinguishable from that device", async () => {
  // device ids are client-supplied (hashed platform id); the server cannot authenticate a device. This only matters
  // for a player duplicating onto his OWN second local save - the local economy is client-authoritative anyway.
  const deps = standard();
  const a = await claim(deps, "S001:tier", "device-A-0001");
  const spoof = await claim(deps, "S001:tier", "device-A-0001");
  assert.equal(spoof.transactionId, a.transactionId, "same id -> treated as the bound device (known limit)");
});

// ---------------------------------------------------------------- Mail 4.0 economy: Gems paid into the server wallet
const withWallet = (deps, player = "player-A", gems = 3000) => {
  deps.items.set(player + "|wallet_v1", { value: { v: 1, authoritative: true, gems, rev: 1, tx: {}, txOrder: [], seen: [] }, lock: "w0" });
  return deps;
};
const walletOf = (deps, player = "player-A") => deps.items.get(player + "|wallet_v1").value;

test("wallet: a migrated player's season Gems go to the wallet once; coins stay device-applied; repeats change nothing", async () => {
  const deps = withWallet(standard());
  const r = await claim(deps, "S001:tier");
  assert.equal(r.status, "claimed");
  assert.ok(r.gems > 0);
  assert.deepEqual([r.walletGems, r.walletAfter, r.walletRev], [r.gems, 3000 + r.gems, 2]);
  const w = walletOf(deps);
  assert.equal(w.gems, 3000 + r.gems);
  assert.deepEqual(w.tx[r.transactionId].src, "season:S001:tier");
  const again = await claim(deps, "S001:tier"); // bound device retry (lost answer)
  assert.deepEqual([again.status, again.transactionId, again.walletGems, again.walletAfter], ["claimed", r.transactionId, r.gems, 3000 + r.gems]);
  assert.equal(walletOf(deps).gems, 3000 + r.gems, "retry paid nothing");
  assert.equal((await ack(deps, "S001:tier", r.transactionId)).status, "delivered");
  assert.equal((await claim(deps, "S001:tier")).status, "already_delivered");
  assert.equal(walletOf(deps).gems, 3000 + r.gems);
});

test("wallet: concurrent claims from one device and from two devices pay the Gems exactly once", async () => {
  const deps = withWallet(standard());
  const same = await Promise.all([1, 2, 3, 4, 5].map(() => claim(deps, "S001:tier")));
  const gems = same.find((x) => x.status === "claimed").gems;
  assert.equal(walletOf(deps).gems, 3000 + gems);
  assert.equal(walletOf(deps).txOrder.length, 1);
  const d2 = withWallet(standard());
  const both = await Promise.all([claim(d2, "S001:placement", "device-A-0001"), claim(d2, "S001:placement", "device-B-0002")]);
  const winners = both.filter((x) => x.status === "claimed");
  assert.equal(winners.length, 1, "one device holds the entitlement");
  assert.equal(walletOf(d2).gems, 3000 + winners[0].gems, "Gems paid once whichever device won");
});

test("wallet: a player without a wallet is unchanged (walletGems 0); a wallet write failure writes nothing", async () => {
  const plain = standard();
  const r = await claim(plain, "S001:tier");
  assert.deepEqual([r.status, r.walletGems, r.walletAfter, r.walletRev], ["claimed", 0, 0, 0]);
  const deps = withWallet(standard());
  const write = deps.writeItem;
  deps.writeItem = async (p, player, key, value, lock) => {
    if (key === "wallet_v1") throw Object.assign(new Error("down"), { response: { status: 503 } });
    return write(p, player, key, value, lock);
  };
  const f = await claim(deps, "S001:tier");
  assert.deepEqual([f.status, f.reason, f.coins, f.gems], ["error", "wallet_unavailable", 0, 0]);
  assert.equal(walletOf(deps).gems, 3000);
  deps.writeItem = write;
  const l = await list(deps);
  assert.equal(l.seasons[0].entitlements.find((e) => e.entitlementId === "S001:tier").claimStatus, "eligible", "nothing bound by a failed claim");
});

test("wallet: a claim bound BEFORE migration is paid into the wallet on the bound device's retry, once", async () => {
  const deps = standard();
  const first = await claim(deps, "S001:tier"); // device save economy, not acknowledged
  assert.equal(first.walletGems, 0);
  withWallet(deps); // migrated afterwards
  const r = await claim(deps, "S001:tier");
  assert.deepEqual([r.transactionId, r.walletGems], [first.transactionId, first.gems]);
  await claim(deps, "S001:tier");
  assert.equal(walletOf(deps).gems, 3000 + first.gems);
  assert.equal((await claim(deps, "S001:tier", "device-B-0002")).status, "pending_other_device", "other devices still get nothing");
});
