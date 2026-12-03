/*
 * galactic_wallet - SERVER-AUTHORITATIVE GEMS (Galactic Mail 4.0). Development only until a production release is approved.
 *
 * Identity  : the caller is ALWAYS context.playerId. No parameter names another player.
 * Storage   : Cloud Save PROTECTED player item "wallet_v1" (the owner can read it, only server scripts / the admin layer
 *             write it), compare-and-swap writes (writeLock), retried on conflict:
 *               { v, authoritative, gems, rev, updatedAt, migration{id,at,policy,by},
 *                 tx{ <txId>: {op,res,delta,before,after,rev,at,src,hash} }, txOrder[], seen[], daily{day,counts{}} }
 *             tx keeps the newest MAX_TX full records; trimmed ids move to "seen" (16-hex hashes, MAX_SEEN) so a replayed id is
 *             still recognised. Nothing that could be replayed is ever forgotten inside those bounds.
 * Authority : a wallet exists only after the ADMIN migration (Backend/UGS/MailAdmin core.walletMigrate) - a player cannot
 *             create or edit one. There is NO player grant action: Gems are added only by trusted server systems
 *             (galactic_mail claim, same schema + same tx rules, see applyWalletDelta there). Spend prices and daily limits
 *             live HERE (SPEND_OPS), never in the request.
 * Daily login (Mail 5.0): "daily_login" claims today's login reward on SERVER time (UTC day). The streak lives in the same
 *             wallet record ("login": { last, streak, grant }) so the day-7 Gems and the streak are written in ONE compare-and-swap
 *             write. The table equals DailyRewardCalculator (a test compares them). Coins are returned as a device grant (tx
 *             "dly:<YYYY-MM-DD>") that the client applies once through its reward ledger; a repeat on the same day returns
 *             the same grant (lost-answer recovery), never a second one. A changed phone clock changes nothing.
 * Energy    : (Mail 7.0) for accounts whose wallet carries "energy" (admin energy migration, QA only), the lobby Play Energy is
 *             server-authoritative in the SAME record: { amount, since } settled on SERVER time with the client's rules
 *             (PlayEnergyService). "energy_spend" debits a campaign / event entry (server price table, idempotent per txId,
 *             never below 0, concurrent writes by compare-and-swap). The Gem energy refill charges the Gems AND adds the
 *             energy in ONE write - a refill can never charge without delivering, or deliver twice.
 * Params    : action (STRING) "get" | "spend" | "daily_login" | "energy_spend", payloadJson (STRING). Answer { status, reason, dataJson }.
 */
const CONFIG = {
  enabledEnvironments: ["development"], // production needs owner approval + a release
  key: "wallet_v1",
  schema: 1,
  maxTx: 300,
  maxSeen: 3000,
  maxGems: 2000000000,
  limits: { read: { n: 60, ms: 60000 }, write: { n: 20, ms: 60000 } },
};

/** Server-side price table. Only owner-approved operations: the Gem energy refill (+30 Play Energy for 50 Gems, 3 per UTC
 *  day, approved 2026-11). The energy itself is applied by the client after the server confirmed the charge. */
const SPEND_OPS = {
  energy_refill: { gems: 50, dailyLimit: 3 },
};

/** = DailyRewardCalculator.CoinRewardByDay / Day7GemBonus (client) - existing table, NOT changed here (test compares). */
const DAILY_LOGIN = { coins: [20, 30, 40, 60, 80, 100, 150], day7Gems: 10 };

/** = PlayerProfileDefaults (max 60, regen 8 min, campaign entry 5), ResourceRefillConfig (+30) and galactic_events mode
 *  energyCost - existing values, NOT changed here (tests compare them). */
const ENERGY = {
  max: 60, regenMs: 8 * 60000, campaignEntry: 5, refillAmount: 30, maxTx: 200, maxSeen: 2000,
  eventEntry: { endless_survival: 5, zombie_invasion: 5, boss_hunt_overlord: 8, boss_hunt_farm: 8, daily_challenge_a: 5, daily_challenge_b: 5,
    daily_challenge_c: 5, gold_rush: 5, tower_challenge_a: 5, tower_challenge_b: 5, cosmic_treasure: 6 },
};
const TX_ENERGY = /^ent:[0-9A-Za-z_]{8,64}$/;

const TX_SPEND = /^spd:[0-9a-f]{32}$/;
const isObj = (x) => x !== null && typeof x === "object" && !Array.isArray(x);

function hash64(s) {
  let h = 0xcbf29ce484222325n;
  for (let i = 0; i < s.length; i++) {
    h ^= BigInt(s.charCodeAt(i));
    h = (h * 0x100000001b3n) & 0xffffffffffffffffn;
  }
  return h.toString(16).padStart(16, "0");
}

function statusOf(err) {
  return err && err.response && err.response.status ? err.response.status : 0;
}

function createDeps(context) {
  const { DataApi } = require("@unity-services/cloud-save-1.4");
  const cs = new DataApi(context);
  const project = context.projectId;
  return {
    now: () => Date.now(),
    async getPlayer(playerId, keys) {
      const res = await cs.getProtectedItems(project, playerId, keys);
      const map = {};
      for (const r of (res.data && res.data.results) || []) map[r.key] = { value: r.value, writeLock: r.writeLock };
      return map;
    },
    async setPlayer(playerId, items) {
      await cs.setProtectedItemBatch(project, playerId, { data: items });
    },
  };
}

const ok = (data, reason) => ({ status: "ok", reason: reason || "", dataJson: JSON.stringify(data || {}) });
const fail = (reason, data) => ({ status: "rejected", reason, dataJson: JSON.stringify(data || {}) });
const isConflict = (e) => [409, 404].includes(statusOf(e));
const lockItem = (key, value, item) => (item ? { key, value, writeLock: item.writeLock } : { key, value });
const dayOf = (ms) => new Date(ms).toISOString().slice(0, 10);

/** A wallet value as stored, or null when the account was never migrated (local economy). */
function walletOf(raw) {
  if (!isObj(raw) || raw.authoritative !== true || !Number.isSafeInteger(raw.gems)) return null;
  // Object.assign keeps every stored field (forward compatible: other scripts may add their own)
  return Object.assign({}, raw, {
    v: CONFIG.schema, authoritative: true, gems: raw.gems, rev: Number.isSafeInteger(raw.rev) ? raw.rev : 0,
    updatedAt: Number.isFinite(raw.updatedAt) ? raw.updatedAt : 0, migration: isObj(raw.migration) ? raw.migration : null,
    tx: isObj(raw.tx) ? raw.tx : {}, txOrder: Array.isArray(raw.txOrder) ? raw.txOrder : [], seen: Array.isArray(raw.seen) ? raw.seen : [],
    daily: isObj(raw.daily) ? raw.daily : { day: "", counts: {} },
    login: isObj(raw.login) ? raw.login : { last: -1, streak: 0, grant: null },
  });
}

/** Records a transaction and keeps the ledger bounded (oldest full records move to the compact "seen" list). */
function record(w, txId, rec) {
  w.tx[txId] = rec;
  w.txOrder.push(txId);
  while (w.txOrder.length > CONFIG.maxTx) {
    const old = w.txOrder.shift();
    delete w.tx[old];
    w.seen.push(hash64(old));
  }
  if (w.seen.length > CONFIG.maxSeen) w.seen.splice(0, w.seen.length - CONFIG.maxSeen);
}

/** The energy state of a migrated-energy account, or null (energy still lives in the device save). */
function energyOf(w) {
  const e = w && w.energy;
  return isObj(e) && Number.isSafeInteger(e.amount) && Number.isFinite(e.since) ? e : null;
}

/** = PlayEnergyService.Settle: points regained since 'since'; a full bar does not count; the clock never runs backwards. */
function settleEnergy(e, now) {
  let amount = Math.min(ENERGY.max, Math.max(0, e.amount));
  let since = e.since;
  const elapsed = now - since;
  if (elapsed < 0 || amount >= ENERGY.max) return { amount, since: now };
  const gained = Math.floor(elapsed / ENERGY.regenMs);
  if (gained <= 0) return { amount, since };
  if (amount + gained >= ENERGY.max) return { amount: ENERGY.max, since: now };
  return { amount: amount + gained, since: since + gained * ENERGY.regenMs };
}

const energyView = (e, now) => {
  const s = settleEnergy(e, now);
  return { authoritative: true, amount: s.amount, sinceMs: s.since, max: ENERGY.max, regenMs: ENERGY.regenMs, serverNow: now };
};

function energyCost(op) {
  if (op === "campaign_entry") return ENERGY.campaignEntry;
  if (typeof op === "string" && op.startsWith("event_entry:")) {
    const c = ENERGY.eventEntry[op.slice(12)];
    return Number.isSafeInteger(c) ? c : -1;
  }
  return -1;
}

/** Energy transactions keep their own bounded ledger (etx) so the Gems ledger chain stays Gems-only. */
function recordEnergy(w, txId, rec) {
  w.etx = isObj(w.etx) ? w.etx : {};
  w.etxOrder = Array.isArray(w.etxOrder) ? w.etxOrder : [];
  w.eseen = Array.isArray(w.eseen) ? w.eseen : [];
  w.etx[txId] = rec;
  w.etxOrder.push(txId);
  while (w.etxOrder.length > ENERGY.maxTx) { const old = w.etxOrder.shift(); delete w.etx[old]; w.eseen.push(hash64(old)); }
  if (w.eseen.length > ENERGY.maxSeen) w.eseen.splice(0, w.eseen.length - ENERGY.maxSeen);
}
const energyKnown = (w, txId) => (isObj(w.etx) && !!w.etx[txId]) || (Array.isArray(w.eseen) && w.eseen.includes(hash64(txId)));

/** Entry debit (campaign / event). Server price, idempotent per txId, never negative. */
async function energySpend(deps, me, p) {
  const cost = energyCost(p.op);
  if (cost < 0) return fail("unknown_operation");
  if (typeof p.txId !== "string" || !TX_ENERGY.test(p.txId)) return fail("bad_transaction_id");
  if (!(await consume(deps, me, "write"))) return fail("rate_limited");
  for (let i = 0; i < 5; i++) {
    const now = deps.now();
    const item = (await deps.getPlayer(me, [CONFIG.key]))[CONFIG.key];
    const w = walletOf(item && item.value);
    if (!w) return fail("wallet_not_authoritative");
    const e = energyOf(w);
    if (!e) return fail("energy_not_authoritative");
    if (energyKnown(w, p.txId)) {
      const prior = isObj(w.etx) ? w.etx[p.txId] : null;
      if (prior && prior.op !== p.op) return fail("transaction_conflict");
      return ok({ result: "already_applied", energy: energyView(e, now) }); // lost answer / double tap: charged once
    }
    const st = settleEnergy(e, now);
    if (st.amount < cost) return fail("not_enough_energy", { energy: energyView(e, now) });
    const next = { amount: st.amount - cost, since: st.amount >= ENERGY.max ? now : st.since };
    w.energy = next;
    w.updatedAt = now;
    recordEnergy(w, p.txId, { op: p.op, delta: -cost, before: st.amount, after: next.amount, at: now });
    try {
      await deps.setPlayer(me, [lockItem(CONFIG.key, w, item)]);
      return ok({ result: "applied", energy: energyView(next, now) });
    } catch (err) {
      if (!isConflict(err)) throw err; // a concurrent entry / refill won: decide again on fresh state
    }
  }
  return fail("conflict");
}

const known = (w, txId) => !!w.tx[txId] || w.seen.includes(hash64(txId));
const view = (w) => ({ authoritative: true, gems: w.gems, rev: w.rev, updatedAt: w.updatedAt, migrationId: w.migration ? w.migration.id : "",
  recent: w.txOrder.slice(-20).reverse().map((id) => Object.assign({ id }, w.tx[id])) });

async function consume(deps, me, name) {
  for (let i = 0; i < 3; i++) {
    const now = deps.now();
    const items = await deps.getPlayer(me, ["wallet_limits"]);
    const item = items.wallet_limits;
    const b = isObj(item && item.value) ? Object.assign({}, item.value) : {};
    const lim = CONFIG.limits[name];
    const cur = isObj(b[name]) && now - b[name].t < lim.ms ? b[name] : { t: now, n: 0 };
    if (cur.n >= lim.n) return false;
    b[name] = { t: cur.t, n: cur.n + 1 };
    try {
      await deps.setPlayer(me, [lockItem("wallet_limits", b, item)]);
      return true;
    } catch (e) {
      if (!isConflict(e)) throw e;
    }
  }
  return false;
}

async function get(deps, me) {
  if (!(await consume(deps, me, "read"))) return fail("rate_limited");
  const item = (await deps.getPlayer(me, [CONFIG.key]))[CONFIG.key];
  const w = walletOf(item && item.value);
  return ok(w ? Object.assign(view(w), { serverNow: deps.now(), energy: energyOf(w) ? energyView(energyOf(w), deps.now()) : null }) : { authoritative: false, gems: 0, rev: 0, updatedAt: 0, migrationId: "", recent: [], serverNow: deps.now() });
}

async function spend(deps, me, p) {
  const op = SPEND_OPS[p.op];
  if (!op) return fail("unknown_operation");
  if (typeof p.txId !== "string" || !TX_SPEND.test(p.txId)) return fail("bad_transaction_id");
  if (!(await consume(deps, me, "write"))) return fail("rate_limited");
  for (let i = 0; i < 5; i++) {
    const now = deps.now();
    const item = (await deps.getPlayer(me, [CONFIG.key]))[CONFIG.key];
    const w = walletOf(item && item.value);
    if (!w) return fail("wallet_not_authoritative");
    const prior = w.tx[p.txId];
    if (prior) {
      // retry / lost answer: the same result, never a second charge; a reused id for another operation is refused
      return prior.op === p.op ? ok({ result: "already_applied", gems: w.gems, rev: w.rev, tx: Object.assign({ id: p.txId }, prior), energy: energyOf(w) ? energyView(energyOf(w), deps.now()) : null })
        : fail("transaction_conflict");
    }
    if (known(w, p.txId)) return ok({ result: "already_applied", gems: w.gems, rev: w.rev, tx: null, energy: energyOf(w) ? energyView(energyOf(w), deps.now()) : null });
    const day = dayOf(now);
    if (w.daily.day !== day) w.daily = { day, counts: {} };
    const used = w.daily.counts[p.op] || 0;
    if (op.dailyLimit && used >= op.dailyLimit) return fail("daily_limit");
    if (w.gems < op.gems) return fail("not_enough_gems", { gems: w.gems, rev: w.rev });
    // server energy: the refill delivers in THIS write; a full bar is refused BEFORE anything is charged
    const e = p.op === "energy_refill" ? energyOf(w) : null;
    let energyNext = null, added = 0, energyBefore = 0;
    if (e) {
      const st = settleEnergy(e, now);
      added = Math.min(ENERGY.max - st.amount, ENERGY.refillAmount);
      if (added <= 0) return fail("energy_full", { energy: energyView(e, now) });
      energyBefore = st.amount;
      const amount = st.amount + added;
      energyNext = { amount, since: amount >= ENERGY.max ? now : st.since };
    }
    const before = w.gems;
    w.gems -= op.gems;
    w.rev += 1;
    w.updatedAt = now;
    w.daily.counts[p.op] = used + 1;
    const rec = { op: p.op, res: "gems", delta: -op.gems, before, after: w.gems, rev: w.rev, at: now, src: "player:" + p.op };
    record(w, p.txId, rec);
    if (energyNext) {
      w.energy = energyNext;
      recordEnergy(w, p.txId, { op: p.op, delta: added, before: energyBefore, after: energyNext.amount, at: now });
    }
    try {
      await deps.setPlayer(me, [lockItem(CONFIG.key, w, item)]);
      return ok({ result: "applied", gems: w.gems, rev: w.rev, tx: Object.assign({ id: p.txId }, rec), energy: energyOf(w) ? energyView(energyOf(w), deps.now()) : null });
    } catch (e) {
      if (!isConflict(e)) throw e; // a concurrent spend won: re-read and decide again (never a negative balance)
    }
  }
  return fail("conflict");
}

/** Today's login reward (server UTC day). Same streak rule as DailyRewardCalculator.ComputeNextStreakDay: claimed exactly
 *  yesterday -> previous + 1 (7 wraps to 1), otherwise 1. */
async function dailyLogin(deps, me) {
  if (!(await consume(deps, me, "write"))) return fail("rate_limited");
  for (let i = 0; i < 5; i++) {
    const now = deps.now();
    const today = Math.floor(now / 86400000);
    const item = (await deps.getPlayer(me, [CONFIG.key]))[CONFIG.key];
    const w = walletOf(item && item.value);
    if (!w) return fail("wallet_not_authoritative");
    const L = w.login;
    if (L.last === today && isObj(L.grant)) {
      return ok({ result: "already_claimed", grant: L.grant, gems: w.gems, rev: w.rev, serverNow: now }); // same grant, nothing new
    }
    const streak = L.last === today - 1 && Number.isSafeInteger(L.streak) ? (L.streak % 7) + 1 : 1;
    const coins = DAILY_LOGIN.coins[streak - 1];
    const gems = streak === 7 ? DAILY_LOGIN.day7Gems : 0;
    const tx = "dly:" + dayOf(now);
    const grant = { tx, day: dayOf(now), streak, coins, gems, at: now };
    if (gems > 0) {
      if (w.gems + gems > CONFIG.maxGems) return fail("wallet_overflow");
      const before = w.gems;
      w.gems += gems;
      w.rev += 1;
      record(w, tx, { op: "grant", res: "gems", delta: gems, before, after: w.gems, rev: w.rev, at: now, src: "daily_login:day" + streak });
    }
    w.login = { last: today, streak, grant };
    w.updatedAt = now;
    try {
      await deps.setPlayer(me, [lockItem(CONFIG.key, w, item)]); // Gems + streak in ONE compare-and-swap write
      return ok({ result: "applied", grant, gems: w.gems, rev: w.rev, serverNow: now });
    } catch (e) {
      if (!isConflict(e)) throw e; // concurrent claim / other wallet write: decide again on fresh state
    }
  }
  return fail("conflict");
}

module.exports = async ({ params, context, logger }) => {
  if (!context.playerId) return fail("unauthenticated");
  if (!CONFIG.enabledEnvironments.includes(context.environmentName)) return { status: "disabled", reason: "environment_not_enabled", dataJson: "{}" };
  const raw = params && typeof params.payloadJson === "string" ? params.payloadJson : "";
  if (raw.length > 1024) return fail("payload_too_large");
  let p;
  try { p = raw ? JSON.parse(raw) : {}; } catch (e) { return fail("bad_payload"); }
  if (!isObj(p)) return fail("bad_payload");
  const deps = module.exports._deps || createDeps(context);
  try {
    switch (params.action) {
      case "get": return await get(deps, context.playerId);
      case "spend": return await spend(deps, context.playerId, p);
      case "daily_login": return await dailyLogin(deps, context.playerId);
      case "energy_spend": return await energySpend(deps, context.playerId, p);
      default: return fail("unknown_action"); // no grant / set / migrate action exists for players
    }
  } catch (err) {
    const status = statusOf(err);
    logger.error("galactic_wallet " + params.action + " failed: " + (status || (err && err.name) || "error"));
    return { status: "error", reason: status === 429 ? "rate_limited" : "service_unavailable", dataJson: "{}" };
  }
};

module.exports.params = { action: { type: "String", required: true }, payloadJson: { type: "String", required: false } };
module.exports._internal = { ENERGY, settleEnergy, energyCost, CONFIG, SPEND_OPS, DAILY_LOGIN, TX_SPEND, walletOf, record, known, hash64, view };
module.exports._deps = null;
