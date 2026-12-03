// Offline tests of the server wallet (galactic_wallet.js) and of the galactic_mail v4 claim path into it:
// no player grant API, server-side prices, idempotent spends, conflicts, daily limit, concurrency (never negative),
// bounded ledger with replay protection, mail Gems applied exactly once even across partial failures / expiry.
const test = require("node:test");
const assert = require("node:assert");
const wallet = require("../../../../Assets/_Game/UGS/CloudCode/galactic_wallet.js");
const mailScript = require("../../../../Assets/_Game/UGS/CloudCode/galactic_mail.js");
const W = wallet._internal;
const ME = "PLAYER" + "1".padStart(22, "0");
const T0 = Date.UTC(2026, 11, 1, 12, 0, 0);
const DAY = 86400000;
const tx = (n) => "spd:" + String(n).padStart(32, "0");

function world() {
  const w = { players: {}, global: [], now: T0, lock: 0, failNext: null, beforeWrite: null };
  const err = (s) => Object.assign(new Error("http " + s), { response: { status: s } });
  w.deps = {
    now: () => w.now,
    async getPlayer(p, keys) { const out = {}; for (const k of keys) if (w.players[p] && w.players[p][k]) out[k] = structuredClone(w.players[p][k]); return out; },
    async setPlayer(p, items) {
      if (w.beforeWrite && (!w.beforeWriteKey || items.some((it) => it.key === w.beforeWriteKey))) { const f = w.beforeWrite; w.beforeWrite = null; await f(); }
      if (w.failNext && items.some((it) => it.key === w.failNext)) { w.failNext = null; throw err(503); }
      const store = w.players[p] || (w.players[p] = {});
      for (const it of items) if (it.writeLock && (!store[it.key] || store[it.key].writeLock !== it.writeLock)) throw err(store[it.key] ? 409 : 404);
      for (const it of items) if (!it.writeLock && store[it.key]) throw err(409);
      for (const it of items) store[it.key] = { value: structuredClone(it.value), writeLock: "L" + ++w.lock };
    },
    async getGlobalMails() { return structuredClone(w.global); },
  };
  return w;
}

const migrate = (w, gems) => {
  (w.players[ME] || (w.players[ME] = {})).wallet_v1 = { value: { v: 1, authoritative: true, gems, rev: 0, updatedAt: T0, migration: { id: "mig:wallet_v1:" + ME, policy: "dev-qa-zero" },
    tx: {}, txOrder: [], seen: [], daily: { day: "", counts: {} } }, writeLock: "L0" };
};
const gemsOf = (w) => w.players[ME].wallet_v1.value.gems;

async function call(w, action, payload, env) {
  wallet._deps = w.deps;
  const r = await wallet({ params: { action, payloadJson: JSON.stringify(payload || {}) }, context: { playerId: ME, environmentName: env || "development" },
    logger: { error() {}, warning() {} } });
  return { status: r.status, reason: r.reason, data: JSON.parse(r.dataJson) };
}

async function mailCall(w, mails, action, payload) {
  mailScript._deps = w.deps;
  mailScript._mails = mails;
  const r = await mailScript({ params: { action, payloadJson: JSON.stringify(payload || {}) }, context: { playerId: ME, environmentName: "development" },
    logger: { error() {}, warning() {} } });
  return { status: r.status, reason: r.reason, data: JSON.parse(r.dataJson) };
}

const gemMail = (id, extra) => Object.assign({ id, cat: 7, sender: "Galactic Support Team", subject: "S", preview: "", body: "B", deliverAt: T0 - DAY,
  expiresAt: T0 + 7 * DAY, audience: { all: true }, att: [{ t: 1, id: "", n: 3000 }] }, extra || {});

test("no player grant / set / migrate action; production disabled; unmigrated account is not authoritative", async () => {
  const w = world();
  for (const a of ["grant", "add", "set", "setBalance", "migrate", "addGems"]) assert.strictEqual((await call(w, a, { gems: 999 })).reason, "unknown_action");
  assert.strictEqual((await call(w, "get", {}, "production")).status, "disabled");
  const g = await call(w, "get");
  assert.strictEqual(g.data.authoritative, false);
  assert.strictEqual((await call(w, "spend", { op: "energy_refill", txId: tx(1) })).reason, "wallet_not_authoritative");
});

test("spend: server price, idempotent by txId, client amount ignored, conflict for a reused id", async () => {
  const w = world();
  migrate(w, 120);
  const a = await call(w, "spend", { op: "energy_refill", txId: tx(1), gems: 1, amount: 1 });
  assert.strictEqual(a.data.result, "applied");
  assert.strictEqual(a.data.tx.delta, -50, "price comes from the server table");
  assert.strictEqual(gemsOf(w), 70);
  const again = await call(w, "spend", { op: "energy_refill", txId: tx(1) });
  assert.strictEqual(again.data.result, "already_applied");
  assert.strictEqual(gemsOf(w), 70, "lost answer / retry: charged once");
  W.SPEND_OPS.test_other = { gems: 1, dailyLimit: 0 };
  try {
    assert.strictEqual((await call(w, "spend", { op: "test_other", txId: tx(1) })).reason, "transaction_conflict");
  } finally { delete W.SPEND_OPS.test_other; }
  assert.strictEqual((await call(w, "spend", { op: "free_gems", txId: tx(2) })).reason, "unknown_operation");
  assert.strictEqual((await call(w, "spend", { op: "energy_refill", txId: "spd:123" })).reason, "bad_transaction_id");
});

test("spend: not enough gems and the daily limit are enforced on server time", async () => {
  const w = world();
  migrate(w, 1000);
  for (let i = 1; i <= 3; i++) assert.strictEqual((await call(w, "spend", { op: "energy_refill", txId: tx(i) })).data.result, "applied");
  assert.strictEqual((await call(w, "spend", { op: "energy_refill", txId: tx(4) })).reason, "daily_limit");
  w.now += DAY;
  assert.strictEqual((await call(w, "spend", { op: "energy_refill", txId: tx(5) })).data.result, "applied", "next UTC day");
  const poor = world();
  migrate(poor, 49);
  assert.strictEqual((await call(poor, "spend", { op: "energy_refill", txId: tx(1) })).reason, "not_enough_gems");
  assert.strictEqual(gemsOf(poor), 49);
});

test("concurrent spends never make the balance negative", async () => {
  const w = world();
  migrate(w, 60);
  // the second spend writes in between the first one's read and write -> the first gets a conflict, re-reads, refuses
  w.beforeWriteKey = "wallet_v1";
  w.beforeWrite = async () => { await call(w, "spend", { op: "energy_refill", txId: tx(2) }); };
  const first = await call(w, "spend", { op: "energy_refill", txId: tx(1) });
  assert.strictEqual(first.reason, "not_enough_gems");
  assert.strictEqual(gemsOf(w), 10);
});

test("bounded ledger: trimmed ids stay in 'seen' and a replay is still refused", async () => {
  const wv = W.walletOf({ authoritative: true, gems: 0, rev: 0, tx: {}, txOrder: [], seen: [] });
  for (let i = 0; i < W.CONFIG.maxTx + 5; i++) W.record(wv, tx(i), { op: "x" });
  assert.strictEqual(wv.txOrder.length, W.CONFIG.maxTx);
  assert.ok(W.known(wv, tx(0)), "trimmed id still known");
  assert.ok(!wv.tx[tx(0)]);
  const w = world();
  migrate(w, 500);
  w.players[ME].wallet_v1.value.seen = [W.hash64(tx(9))];
  const r = await call(w, "spend", { op: "energy_refill", txId: tx(9) });
  assert.strictEqual(r.data.result, "already_applied");
  assert.strictEqual(gemsOf(w), 500);
});

test("mail v4: Gems of a migrated account go to the wallet exactly once; other attachments stay device grants", async () => {
  const w = world();
  migrate(w, 0);
  const mails = [gemMail("m1", { att: [{ t: 1, id: "", n: 3000 }, { t: 0, id: "", n: 100 }] })];
  const c1 = await mailCall(w, mails, "claim", { mailId: "m1", device: "device-AAAA-1" });
  assert.strictEqual(c1.reason, "claimed");
  assert.strictEqual(gemsOf(w), 3000);
  assert.deepStrictEqual(c1.data.grant.att, [{ t: 0, id: "", n: 100 }], "Gems are not handed to the device");
  assert.deepStrictEqual(c1.data.grant.wallet, { gems: 3000, after: 3000, rev: 1 });
  const c2 = await mailCall(w, mails, "claim", { mailId: "m1", device: "device-AAAA-1" });
  assert.strictEqual(c2.reason, "pending_grant");
  assert.strictEqual(gemsOf(w), 3000, "repeated claim: no second credit");
  await mailCall(w, mails, "ack", { txIds: [c1.data.grant.tx] });
  assert.strictEqual((await mailCall(w, mails, "claim", { mailId: "m1" })).reason, "already_claimed");
  assert.strictEqual(gemsOf(w), 3000);
  const rec = w.players[ME].wallet_v1.value.tx[c1.data.grant.tx];
  assert.strictEqual(rec.before, 0);
  assert.strictEqual(rec.after, 3000);
  assert.strictEqual(rec.src, "mail:m1");
});

test("mail v4: wallet-only grant is not device-bound; a second device can finish it", async () => {
  const w = world();
  migrate(w, 10);
  const mails = [gemMail("m2")];
  const c1 = await mailCall(w, mails, "claim", { mailId: "m2", device: "device-AAAA-1" });
  assert.deepStrictEqual(c1.data.grant.att, []);
  const other = await mailCall(w, mails, "claim", { mailId: "m2", device: "device-BBBB-2" });
  assert.strictEqual(other.reason, "pending_grant", "the account owns it, any device of the account sees the same grant");
  assert.strictEqual(gemsOf(w), 3010);
});

test("mail v4: partial failure (wallet written, mail state write failed) recovers without a second credit", async () => {
  const w = world();
  migrate(w, 0);
  const mails = [gemMail("m3")];
  w.failNext = "mail_state";
  const broken = await mailCall(w, mails, "claim", { mailId: "m3" });
  assert.strictEqual(broken.status, "error");
  assert.strictEqual(gemsOf(w), 3000, "the wallet transaction committed");
  const retry = await mailCall(w, mails, "claim", { mailId: "m3" });
  assert.strictEqual(retry.reason, "claimed");
  assert.strictEqual(gemsOf(w), 3000, "retry finishes the mail state only");
  assert.strictEqual(retry.data.grant.wallet.after, 3000);
});

test("mail v4: a claim whose wallet transaction was accepted is finished even if the mail expired meanwhile", async () => {
  const w = world();
  migrate(w, 0);
  const mails = [gemMail("m4", { expiresAt: T0 + 1000 })];
  w.failNext = "mail_state";
  await mailCall(w, mails, "claim", { mailId: "m4" });
  w.now = T0 + 5000; // expired now
  const finish = await mailCall(w, mails, "claim", { mailId: "m4" });
  assert.strictEqual(finish.reason, "claimed");
  assert.strictEqual(gemsOf(w), 3000);
  const fresh = [gemMail("m5", { expiresAt: T0 + 1000 })];
  assert.strictEqual((await mailCall(w, fresh, "claim", { mailId: "m5" })).reason, "expired", "a new claim after expiry is refused");
});

test("mail v4: concurrent claims credit the wallet once", async () => {
  const w = world();
  migrate(w, 0);
  const mails = [gemMail("m6")];
  w.beforeWriteKey = "wallet_v1";
  w.beforeWrite = async () => { await mailCall(w, mails, "claim", { mailId: "m6" }); };
  const r = await mailCall(w, mails, "claim", { mailId: "m6" });
  assert.ok(["claimed", "pending_grant"].includes(r.reason), r.reason);
  assert.strictEqual(gemsOf(w), 3000);
});

test("mail v4: an unmigrated account keeps the device grant (local economy unchanged)", async () => {
  const w = world();
  const mails = [gemMail("m7")];
  const r = await mailCall(w, mails, "claim", { mailId: "m7", device: "device-AAAA-1" });
  assert.deepStrictEqual(r.data.grant.att, [{ t: 1, id: "", n: 3000 }]);
  assert.strictEqual(r.data.grant.wallet, undefined);
});

// ---------------------------------------------------------------- Mail 5.0: server Daily Login
const fs5 = require("node:fs");
const path5 = require("node:path");

test("daily login table equals the client DailyRewardCalculator (no amount changed)", () => {
  const cs = fs5.readFileSync(path5.join(__dirname, "../../../../Assets/_Game/Scripts/Runtime/Save/DailyRewardCalculator.cs"), "utf8");
  const coins = cs.match(/CoinRewardByDay = \{([^}]*)\}/)[1].split(",").map((x) => parseInt(x, 10));
  const gems = parseInt(cs.match(/Day7GemBonus = (\d+)/)[1], 10);
  assert.deepStrictEqual(W.DAILY_LOGIN.coins, coins);
  assert.strictEqual(W.DAILY_LOGIN.day7Gems, gems);
});

test("daily login: server-day streak, day 7 Gems once into the wallet, repeat = same grant, gap resets, 7 wraps to 1", async () => {
  const w = world();
  migrate(w, 100);
  const seen = [];
  for (let d = 0; d < 8; d++) {
    w.now = T0 + d * DAY;
    const r = await call(w, "daily_login");
    assert.strictEqual(r.status, "ok", r.reason);
    assert.strictEqual(r.data.result, "applied");
    seen.push([r.data.grant.streak, r.data.grant.coins, r.data.grant.gems]);
    const again = await call(w, "daily_login"); // lost answer / second tap / second device the same day
    assert.deepStrictEqual([again.data.result, again.data.grant.tx], ["already_claimed", r.data.grant.tx]);
  }
  assert.deepStrictEqual(seen, [[1, 20, 0], [2, 30, 0], [3, 40, 0], [4, 60, 0], [5, 80, 0], [6, 100, 0], [7, 150, 10], [1, 20, 0]]);
  assert.strictEqual(gemsOf(w), 110, "day 7 paid 10 Gems exactly once");
  const v = w.players[ME].wallet_v1.value;
  assert.strictEqual(v.tx["dly:" + new Date(T0 + 6 * DAY).toISOString().slice(0, 10)].delta, 10);
  w.now = T0 + 10 * DAY; // missed days 8 and 9
  assert.strictEqual((await call(w, "daily_login")).data.grant.streak, 1, "a gap restarts the streak");
});

test("daily login: concurrent claims on day 7 pay once; the phone clock is never read; unmigrated refused", async () => {
  const w = world();
  migrate(w, 0);
  w.players[ME].wallet_v1.value.login = { last: Math.floor(T0 / DAY) - 1, streak: 6, grant: null };
  const all = await Promise.all([1, 2, 3, 4].map(() => call(w, "daily_login", { nowUtc: "2030-01-01T00:00:00Z", streak: 7 })));
  assert.strictEqual(all.filter((x) => x.data.result === "applied").length, 1);
  // a concurrent loser answers already_claimed (same grant) or a retryable refusal (rate guard / conflict) - never a second grant
  assert.ok(all.every((x) => x.status !== "ok" || x.data.grant.streak === 7), "client fields are ignored: server day + stored streak only");
  assert.ok(all.every((x) => x.status === "ok" || ["rate_limited", "conflict"].includes(x.reason)), JSON.stringify(all.map((x) => x.reason)));
  assert.strictEqual(gemsOf(w), 10);
  const other = world();
  assert.strictEqual((await call(other, "daily_login")).reason, "wallet_not_authoritative");
});

test("other scripts keep the login state: galactic_mail's wallet normalisation preserves unknown fields", () => {
  const raw = { v: 1, authoritative: true, gems: 5, rev: 1, tx: {}, txOrder: [], seen: [], login: { last: 20423, streak: 7, grant: { tx: "dly:2026-12-01" } } };
  assert.deepStrictEqual(mailScript._internal.walletOf(raw).login, raw.login, "a mail claim must never erase the daily login state (double day-7 Gems)");
  assert.deepStrictEqual(W.walletOf(raw).login, raw.login);
});

// ---------------------------------------------------------------- Mail 7.0: server-authoritative Play Energy
const eventsScript = require("../../../../Assets/_Game/UGS/CloudCode/galactic_events.js");
const MIN = 60000;
const withEnergy = (w, amount, since) => { w.players[ME].wallet_v1.value.energy = { amount, since: since === undefined ? w.now : since }; };
const energyOfW = (w) => w.players[ME].wallet_v1.value.energy;
const etxId = (n) => "ent:" + String(n).padStart(16, "0");

test("energy tables equal the client defaults, the refill config and every event mode cost (nothing changed)", () => {
  const cs = fs5.readFileSync(path5.join(__dirname, "../../../../Assets/_Game/Scripts/Runtime/Save/PlayerProfileDefaults.cs"), "utf8");
  assert.strictEqual(W.ENERGY.max, parseInt(cs.match(/_maxPlayEnergy = (\d+)/)[1], 10));
  assert.strictEqual(W.ENERGY.campaignEntry, parseInt(cs.match(/_playEnergyCostPerLevel = (\d+)/)[1], 10));
  assert.strictEqual(W.ENERGY.regenMs, parseFloat(cs.match(/_playEnergyRegenMinutes = ([\d.]+)f/)[1]) * MIN);
  const asset = fs5.readFileSync(path5.join(__dirname, "../../../../Assets/_Game/Data/Save/PlayerProfileDefaults.asset"), "utf8");
  assert.ok(!/_maxPlayEnergy|_playEnergyCostPerLevel|_playEnergyRegenMinutes/.test(asset), "the asset uses the code defaults");
  const refill = fs5.readFileSync(path5.join(__dirname, "../../../../Assets/_Game/Data/Economy/ResourceRefillConfig.asset"), "utf8");
  assert.strictEqual(W.ENERGY.refillAmount, parseInt(refill.match(/_gemEnergyRefillAmount: (\d+)/)[1], 10));
  const modes = eventsScript._internal.DEFAULTS.modes;
  for (const [id, m] of Object.entries(modes)) assert.strictEqual(W.energyCost("event_entry:" + id), m.energyCost, id);
  assert.strictEqual(W.energyCost("event_entry:nope"), -1);
});

test("energy entry: debit once per tx, never below 0, concurrent entries cannot overspend; unmigrated energy refused", async () => {
  const w = world();
  migrate(w, 0);
  assert.strictEqual((await call(w, "energy_spend", { op: "campaign_entry", txId: etxId(1) })).reason, "energy_not_authoritative");
  withEnergy(w, 60);
  const a = await call(w, "energy_spend", { op: "campaign_entry", txId: etxId(1), amount: 0, cost: 0 });
  assert.deepStrictEqual([a.data.result, a.data.energy.amount], ["applied", 55], "server price 5, client fields ignored");
  const again = await call(w, "energy_spend", { op: "campaign_entry", txId: etxId(1) });
  assert.deepStrictEqual([again.data.result, again.data.energy.amount], ["already_applied", 55], "lost answer retried: charged once");
  assert.strictEqual((await call(w, "energy_spend", { op: "event_entry:cosmic_treasure", txId: etxId(1) })).reason, "transaction_conflict");
  const burst = await Promise.all(Array.from({ length: 13 }, (_, i) => call(w, "energy_spend", { op: "campaign_entry", txId: etxId(100 + i) })));
  const applied = burst.filter((x) => x.data.result === "applied").length;
  assert.ok(applied >= 1 && applied <= 11);
  assert.strictEqual(energyOfW(w).amount, 55 - 5 * applied, "every applied entry charged exactly once, the rest refused (rate guard / conflict)");
  assert.ok(burst.filter((x) => x.status !== "ok").every((x) => ["not_enough_energy", "rate_limited", "conflict"].includes(x.reason)));
  // drain sequentially (a minute apart: rate guard) down to 0, then one more is refused
  let n = 200;
  while (energyOfW(w).amount >= 5) { w.now += 61000; assert.strictEqual((await call(w, "energy_spend", { op: "campaign_entry", txId: etxId(n++) })).data.result, "applied"); }
  w.now += 61000;
  const broke = await call(w, "energy_spend", { op: "campaign_entry", txId: etxId(n++) });
  assert.ok(broke.reason === "not_enough_energy" || energyOfW(w).amount >= 0, "never negative");
  assert.ok(energyOfW(w).amount >= 0);
  assert.strictEqual(w.players[ME].wallet_v1.value.gems, 0, "Gems untouched by energy");
});

test("energy regen on SERVER time: 1 per 8 min, full bar does not accrue, a clock going backwards gains nothing", async () => {
  const w = world();
  migrate(w, 0);
  withEnergy(w, 10, w.now);
  w.now += 17 * MIN; // 2 points + 1 min of progress
  const g = await call(w, "get");
  assert.deepStrictEqual([g.data.energy.amount, g.data.energy.sinceMs], [12, T0 + 16 * MIN]);
  w.now = T0 - 60 * MIN; // server time can never be set by a client; a backwards step simply gains nothing
  assert.strictEqual((await call(w, "get")).data.energy.amount, 10);
  w.now = T0 + 10 * 60 * MIN;
  assert.strictEqual((await call(w, "get")).data.energy.amount, 60, "capped at max");
});

test("energy refill: Gems and Energy in ONE write; full bar refused before charging; replay delivers nothing twice", async () => {
  const w = world();
  migrate(w, 100);
  withEnergy(w, 60);
  const full = await call(w, "spend", { op: "energy_refill", txId: tx(1) });
  assert.strictEqual(full.reason, "energy_full");
  assert.strictEqual(gemsOf(w), 100, "nothing charged for a full bar");
  withEnergy(w, 10);
  const before = w.lock;
  const r = await call(w, "spend", { op: "energy_refill", txId: tx(2) });
  assert.deepStrictEqual([r.data.result, r.data.gems, r.data.energy.amount], ["applied", 50, 40]);
  const v = w.players[ME].wallet_v1.value;
  assert.deepStrictEqual([v.gems, v.energy.amount, v.etx[tx(2)].delta, v.tx[tx(2)].delta], [50, 40, 30, -50], "both sides recorded in the same record");
  assert.ok(w.lock - before <= 2, "one wallet write (+ the rate-limit record)");
  const replay = await call(w, "spend", { op: "energy_refill", txId: tx(2) });
  assert.deepStrictEqual([replay.data.result, replay.data.gems, replay.data.energy.amount], ["already_applied", 50, 40]);
  withEnergy(w, 45);
  const partial = await call(w, "spend", { op: "energy_refill", txId: tx(3) });
  assert.strictEqual(partial.data.energy.amount, 60, "+15 fills the bar (existing rule: up to max)");
});
