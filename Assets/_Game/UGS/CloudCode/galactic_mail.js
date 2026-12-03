/*
 * galactic_mail - GALACTIC MAIL CENTER v4 (player side). v4: Gems of migrated accounts go to the server wallet (wallet_v1). Development only; production needs owner approval + a release.
 *
 * Identity  : the caller is ALWAYS context.playerId. No parameter names another player; every operation reads and writes
 *             only the caller's own state. There is NO admin action here: mail is created by the trusted admin layer
 *             (Backend/UGS/MailAdmin, service-account credentials, never on a device) which writes:
 *               - global / scheduled mail : Cloud Save PRIVATE custom items "galactic-mail" (server-only read + write),
 *                                           one item per mail, key = mail id
 *               - targeted mail           : the recipient's PROTECTED player item "mail_personal" (owner can read, only
 *                                           the server writes) - another player can never see it
 * Authority : delivery (audience + server time), expiry (server time), cancellation and every attachment are decided
 *             here from server data. The client sends only mail ids, never amounts.
 * Storage   : PROTECTED player items (compare-and-swap writes, retried on conflict):
 *               mail_state    { v, read:{id:at}, claimed:{id:{tx,at}}, deleted:{id:at}, pending:[grant] }
 *               mail_personal { v, mails:[mail] }   (written by the admin layer)
 *               mail_limits   rate-limit buckets
 * Rewards   : a claim writes claimed[id] AND the pending grant in ONE write. The device applies a pending grant once (its
 *             reward ledger, keyed by tx) and acknowledges it; "inbox" re-delivers unacknowledged grants.
 * Recovery  : (v3) the claim is BOUND to the claiming device (opaque device key, like season_rewards) and keeps its
 *             attachments. "inbox" returns the acknowledged grants of THIS device as "settled": a device whose save was
 *             restored to a copy without that transaction re-applies it once (no lost reward), another device never does
 *             (no duplicate). This protects honest devices only: Coins / Gems live in the device save, so an edited save
 *             is NOT prevented - see Docs/Mail/EconomyAuthorityAudit.md. tx is either the
 *             mail's source entitlement (mail.tx, e.g. the event's own "ev_..." id - so a reward already paid directly is
 *             never paid again by the device ledger) or "mail:" + hash(player|mailId). One tx per mail per player, ever.
 *
 * Params : action (STRING), payloadJson (STRING). Answer: { status, reason, dataJson } (client class SocialAnswer).
 */
const MAIL_OVERRIDE = null; /*MAIL_OVERRIDE*/

const CONFIG = {
  enabledEnvironments: ["development"], // production needs owner approval + a release
  globalCustomId: "galactic-mail",
  maxIdsPerCall: 20,
  maxPending: 30,
  maxStateEntries: 400,
  maxInbox: 100, // newest first; hasMore tells the client there is more
  maxSettled: 60, // newest acknowledged grants of the calling device returned for save-restore recovery
  limits: { read: { n: 60, ms: 60000 }, write: { n: 30, ms: 60000 } },
  // Items the server may grant: must mirror MetaItemCatalog ids of the client build (the admin layer validates too).
  // Every MetaItemCatalog id except Saucer Cards (saucer economy is blocked pending approval). Refresh from
  // Backend/UGS/MailAdmin/item_catalog.json (exported by the Unity mail builder) when the catalog changes.
  allowedItems: [
    "microcircuit", "volt_drip", "card_mortar", "card_ice_dagger", "card_turret", "card_tesla", "card_ufo", "research_resource",
    "rare_atom", "reactor_blueprint", "anti_gravity_blueprint", "wood", "resource_container", "zombie_dna", "mutant_dna",
    "boss_core", "bio_sample", "alien_tech", "scrap", "card_bloom", "card_cryo", "card_gatling", "card_omega",
    "card_plasma_reactor", "card_pumpkin", "card_quantum_missile", "card_singularity", "card_storm_coil", "key_equipment",
    "key_artifact_epic", "tower_wrench", "blue_mushroom", "speedup_5m", "speedup_1m"],
  // per attachment: 0 coins, 1 gems, 2 xp, 3 item, 4 play energy
  maxAmount: { 0: 1000000, 1: 100000, 2: 1000000, 3: 100000, 4: 1000 },
};

const KEY = { state: "mail_state", personal: "mail_personal", limits: "mail_limits" };
const MAIL_ID = /^[A-Za-z0-9_-]{1,64}$/;
const TX_ID = /^(mail:[0-9a-f]{16}|ev_[0-9a-f]{16}|gsr:[A-Za-z0-9:_-]{6,80}|src:[A-Za-z0-9:_-]{6,80})$/;
const MAX_CATEGORY = 14;
const DEVICE_ID = /^[A-Za-z0-9_-]{8,64}$/;
const deviceOf = (p) => (typeof p.device === "string" && DEVICE_ID.test(p.device) ? p.device : "");

const isObj = (x) => x !== null && typeof x === "object" && !Array.isArray(x);

function hash64(s) {
  // FNV-1a 64-bit (BigInt): deterministic transaction ids
  let h = 0xcbf29ce484222325n;
  for (let i = 0; i < s.length; i++) {
    h ^= BigInt(s.charCodeAt(i));
    h = (h * 0x100000001b3n) & 0xffffffffffffffffn;
  }
  return h.toString(16).padStart(16, "0");
}

/** Shared schema check (also used by the admin layer). personal = targeted mail: no audience field needed. */
function validateMail(m, personal) {
  const p = [];
  if (!isObj(m)) return ["not an object"];
  if (typeof m.id !== "string" || !MAIL_ID.test(m.id)) p.push("bad id");
  if (!Number.isInteger(m.cat) || m.cat < 0 || m.cat > MAX_CATEGORY) p.push(m.id + ": bad category");
  for (const f of ["subject", "body"]) if (typeof m[f] !== "string" || m[f].length === 0) p.push(m.id + ": missing " + f);
  if (typeof m.subject === "string" && m.subject.length > 80) p.push(m.id + ": subject too long");
  if (typeof m.body === "string" && m.body.length > 8000) p.push(m.id + ": body too long");
  if (!Number.isFinite(m.deliverAt) || m.deliverAt < 0) p.push(m.id + ": bad deliverAt");
  if (!Number.isFinite(m.expiresAt) || m.expiresAt < 0 || (m.expiresAt > 0 && m.expiresAt <= m.deliverAt)) p.push(m.id + ": bad expiresAt");
  if (m.status !== undefined && !["published", "cancelled"].includes(m.status)) p.push(m.id + ": bad status");
  if (m.tx !== undefined && m.tx !== "" && (typeof m.tx !== "string" || !TX_ID.test(m.tx))) p.push(m.id + ": bad source transaction id");
  if (!personal) {
    const a = m.audience;
    if (!isObj(a) || (a.all !== true && !(Array.isArray(a.players) && a.players.length > 0 && a.players.length <= 500 &&
        a.players.every((x) => typeof x === "string" && x.length > 0 && x.length <= 64)))) p.push(m.id + ": bad audience");
  }
  if (!Array.isArray(m.att) || m.att.length > 12) p.push(m.id + ": bad attachments");
  else {
    const seen = new Set();
    for (const x of m.att) {
      if (!isObj(x) || !Number.isInteger(x.t) || x.t < 0 || x.t > 4) { p.push(m.id + ": bad attachment type"); continue; }
      if (!Number.isSafeInteger(x.n) || x.n <= 0 || x.n > CONFIG.maxAmount[x.t]) p.push(m.id + ": bad amount");
      if (x.t === 3 && !CONFIG.allowedItems.includes(x.id)) p.push(m.id + ": unknown item " + x.id);
      const k = x.t === 3 ? "i:" + x.id : "t:" + x.t;
      if (seen.has(k)) p.push(m.id + ": duplicate attachment " + k);
      seen.add(k);
    }
    if (m.att.length > 0 && !(m.expiresAt > 0)) p.push(m.id + ": reward mail needs an approved expiry");
  }
  return p;
}

/** Keeps only valid mail; logs the rest. Duplicate ids: the first wins. */
function cleanMails(list, personal, warn) {
  const ids = new Set();
  const out = [];
  for (const m of Array.isArray(list) ? list : []) {
    const problems = validateMail(m, personal);
    if (ids.has(m && m.id)) problems.push("duplicate id " + m.id);
    if (problems.length) { warn("galactic_mail: mail ignored: " + problems.join("; ")); continue; }
    ids.add(m.id);
    out.push(m);
  }
  return out;
}

const live = (m) => m.status !== "cancelled";
const visibleGlobal = (m, me, now) => live(m) && now >= m.deliverAt && (m.audience.all === true || m.audience.players.includes(me));
const visiblePersonal = (m, now) => live(m) && now >= m.deliverAt;
const expired = (m, now) => m.expiresAt > 0 && now >= m.expiresAt;

function view(m) {
  return { id: m.id, cat: m.cat, sender: m.sender || "", subject: m.subject, preview: m.preview || "", body: m.body, banner: m.banner || "",
    prio: m.prio || 0, pinned: !!m.pinned, deliverAt: m.deliverAt, expiresAt: m.expiresAt, srcType: m.srcType || "", srcId: m.srcId || "",
    att: m.att.map((x) => ({ t: x.t, id: x.id || "", n: x.n })) };
}

// ---------------------------------------------------------------- storage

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
    async getGlobalMails() {
      const out = [];
      let after;
      for (let page = 0; page < 10; page++) {
        const res = await cs.getPrivateCustomItems(project, CONFIG.globalCustomId, undefined, after);
        const rows = (res.data && res.data.results) || [];
        for (const r of rows) out.push(r.value);
        if (!res.data || !res.data.links || !res.data.links.next || rows.length === 0) break;
        after = rows[rows.length - 1].key;
      }
      return out;
    },
  };
}

const ok = (data, reason) => ({ status: "ok", reason: reason || "", dataJson: JSON.stringify(data || {}) });
const fail = (reason, data) => ({ status: "rejected", reason, dataJson: JSON.stringify(data || {}) });
const isConflict = (e) => [409, 404].includes(statusOf(e));
const lockItem = (key, value, item) => (item ? { key, value, writeLock: item.writeLock } : { key, value });

function stateOf(raw) {
  const s = isObj(raw) ? raw : {};
  return { v: 1, read: isObj(s.read) ? s.read : {}, claimed: isObj(s.claimed) ? s.claimed : {}, deleted: isObj(s.deleted) ? s.deleted : {},
    pending: Array.isArray(s.pending) ? s.pending : [] };
}

async function readState(deps, me) {
  const items = await deps.getPlayer(me, [KEY.state]);
  const item = items[KEY.state];
  return { item, s: stateOf(item && item.value) };
}

/** Every mail this player can see right now: global (audience + time) and personal (time), newest first. */
async function myMails(deps, me, now, warn) {
  const globalList = module.exports._mails || cleanMails(MAIL_OVERRIDE || (await deps.getGlobalMails()), false, warn);
  const personalItem = (await deps.getPlayer(me, [KEY.personal]))[KEY.personal];
  const personal = cleanMails(personalItem && isObj(personalItem.value) ? personalItem.value.mails : [], true, warn);
  const out = [];
  const ids = new Set();
  for (const m of personal) if (visiblePersonal(m, now) && !ids.has(m.id)) { ids.add(m.id); out.push(m); }
  for (const m of globalList) if (visibleGlobal(m, me, now) && !ids.has(m.id)) { ids.add(m.id); out.push(m); }
  out.sort((a, b) => (b.pinned ? 1 : 0) - (a.pinned ? 1 : 0) || (b.prio || 0) - (a.prio || 0) || b.deliverAt - a.deliverAt || (a.id < b.id ? -1 : 1));
  return out;
}

async function consume(deps, me, name) {
  for (let i = 0; i < 3; i++) {
    const now = deps.now();
    const items = await deps.getPlayer(me, [KEY.limits]);
    const item = items[KEY.limits];
    const b = isObj(item && item.value) ? Object.assign({}, item.value) : {};
    const lim = CONFIG.limits[name];
    const cur = isObj(b[name]) && now - b[name].t < lim.ms ? b[name] : { t: now, n: 0 };
    if (cur.n >= lim.n) return false;
    b[name] = { t: cur.t, n: cur.n + 1 };
    try {
      await deps.setPlayer(me, [lockItem(KEY.limits, b, item)]);
      return true;
    } catch (e) {
      if (!isConflict(e)) throw e;
    }
  }
  return false;
}

function trim(s) {
  for (const k of ["read", "deleted"]) {
    const keys = Object.keys(s[k]);
    if (keys.length > CONFIG.maxStateEntries) {
      keys.sort((a, b) => s[k][a] - s[k][b]);
      for (const x of keys.slice(0, keys.length - CONFIG.maxStateEntries)) delete s[k][x];
    }
  }
  // claimed records are NEVER trimmed: they are what prevents a second grant
}

const parseIds = (p) => (Array.isArray(p.ids) && p.ids.length > 0 && p.ids.length <= CONFIG.maxIdsPerCall &&
  p.ids.every((x) => typeof x === "string" && MAIL_ID.test(x)) ? [...new Set(p.ids)] : null);

// ---------------------------------------------------------------- operations

/** Acknowledged grants bound to this device (newest first), for re-applying after the device's save was restored. */
function settledFor(s, device) {
  if (!device) return [];
  const pendingTx = new Set(s.pending.map((g) => g.tx));
  return Object.entries(s.claimed)
    .filter(([, c]) => isObj(c) && c.dev === device && Array.isArray(c.att) && !pendingTx.has(c.tx))
    .sort((a, b) => b[1].at - a[1].at)
    .slice(0, CONFIG.maxSettled)
    .map(([mailId, c]) => ({ tx: c.tx, mailId, at: c.at, att: c.att }));
}

async function inbox(deps, me, p, warn) {
  if (!(await consume(deps, me, "read"))) return fail("rate_limited");
  const now = deps.now();
  const { s } = await readState(deps, me);
  const all = (await myMails(deps, me, now, warn)).filter((m) => !s.deleted[m.id]);
  const visible = all.slice(0, CONFIG.maxInbox);
  const states = visible.map((m) => ({ id: m.id, read: s.read[m.id] || 0, claim: s.claimed[m.id] ? 2 : 0, deleted: 0,
    tx: s.claimed[m.id] ? s.claimed[m.id].tx : "" }));
  const device = deviceOf(p);
  // pending grants of ANOTHER device are not handed out here: that device finishes them (no double application)
  const pending = s.pending.filter((g) => { const c = s.claimed[g.mailId]; return !c || !c.dev || !device || c.dev === device; });
  return ok({ serverNow: now, mails: visible.map(view), states, pending, settled: settledFor(s, device), hasMore: all.length > visible.length });
}

async function markRead(deps, me, p, warn) {
  const ids = parseIds(p);
  if (!ids) return fail("bad_payload");
  if (!(await consume(deps, me, "write"))) return fail("rate_limited");
  for (let i = 0; i < 5; i++) {
    const now = deps.now();
    const mine = new Set((await myMails(deps, me, now, warn)).map((m) => m.id));
    const { item, s } = await readState(deps, me);
    let n = 0;
    for (const id of ids) {
      if (!mine.has(id) || s.read[id]) continue;
      s.read[id] = now;
      n++;
    }
    if (n === 0) return ok({ count: 0 }, "unchanged");
    trim(s);
    try {
      await deps.setPlayer(me, [lockItem(KEY.state, s, item)]);
      return ok({ count: n });
    } catch (e) {
      if (!isConflict(e)) throw e;
    }
  }
  return fail("conflict");
}

// ---------------------------------------------------------------- server wallet (same schema + rules as galactic_wallet.js)

const WALLET = { key: "wallet_v1", schema: 1, maxTx: 300, maxSeen: 3000, maxGems: 2000000000 };

function walletOf(raw) {
  if (!isObj(raw) || raw.authoritative !== true || !Number.isSafeInteger(raw.gems)) return null;
  // Object.assign keeps every stored field (e.g. "login", owned by galactic_wallet): a fixed field list would erase it
  return Object.assign({}, raw, {
    v: WALLET.schema, authoritative: true, gems: raw.gems, rev: Number.isSafeInteger(raw.rev) ? raw.rev : 0,
    updatedAt: Number.isFinite(raw.updatedAt) ? raw.updatedAt : 0, migration: isObj(raw.migration) ? raw.migration : null,
    tx: isObj(raw.tx) ? raw.tx : {}, txOrder: Array.isArray(raw.txOrder) ? raw.txOrder : [], seen: Array.isArray(raw.seen) ? raw.seen : [],
    daily: isObj(raw.daily) ? raw.daily : { day: "", counts: {} },
  });
}

const walletKnows = (w, tx) => !!w.tx[tx] || w.seen.includes(hash64(tx));

/** Applies a Gems delta to the caller's wallet ONCE per tx (compare-and-swap). Returns the wallet result record.
 *  The wallet write happens BEFORE the mail state write: if the mail write then fails, the next claim finds the tx in the
 *  wallet ledger and only finishes the mail state - the Gems are never added twice and never lost. */
async function applyWalletDelta(deps, me, tx, gems, src) {
  for (let i = 0; i < 5; i++) {
    const item = (await deps.getPlayer(me, [WALLET.key]))[WALLET.key];
    const w = walletOf(item && item.value);
    if (!w) return null;
    if (w.tx[tx]) return Object.assign({ id: tx, already: true }, w.tx[tx]);
    if (w.seen.includes(hash64(tx))) return { id: tx, already: true, res: "gems", delta: gems, after: w.gems, rev: w.rev };
    if (w.gems + gems > WALLET.maxGems) throw Object.assign(new Error("wallet overflow"), { response: { status: 400 } });
    const now = deps.now();
    const rec = { op: "grant", res: "gems", delta: gems, before: w.gems, after: w.gems + gems, rev: w.rev + 1, at: now, src };
    w.gems += gems;
    w.rev += 1;
    w.updatedAt = now;
    w.tx[tx] = rec;
    w.txOrder.push(tx);
    while (w.txOrder.length > WALLET.maxTx) { const old = w.txOrder.shift(); delete w.tx[old]; w.seen.push(hash64(old)); }
    if (w.seen.length > WALLET.maxSeen) w.seen.splice(0, w.seen.length - WALLET.maxSeen);
    try {
      await deps.setPlayer(me, [lockItem(WALLET.key, w, item)]);
      return Object.assign({ id: tx, already: false }, rec);
    } catch (e) {
      if (!isConflict(e)) throw e;
    }
  }
  throw Object.assign(new Error("wallet conflict"), { response: { status: 409 } });
}

async function claim(deps, me, p, warn) {
  if (typeof p.mailId !== "string" || !MAIL_ID.test(p.mailId)) return fail("bad_payload");
  if (!(await consume(deps, me, "write"))) return fail("rate_limited");
  for (let i = 0; i < 5; i++) {
    const now = deps.now();
    const m = (await myMails(deps, me, now, warn)).find((x) => x.id === p.mailId);
    if (!m) return fail("not_found");
    const { item, s } = await readState(deps, me);
    if (s.deleted[m.id]) return fail("not_found");
    const done = s.claimed[m.id];
    if (done) {
      // repeated / concurrent / retried claim: hand back the SAME grant while it is unacknowledged, never a new one
      const g = s.pending.find((x) => x.tx === done.tx);
      if (g && done.dev && deviceOf(p) && done.dev !== deviceOf(p)) return fail("other_device"); // bound to the claiming device
      return g ? ok({ hasGrant: true, grant: g, serverNow: now }, "pending_grant") : fail("already_claimed");
    }
    if (m.att.length === 0) return fail("nothing_to_claim");
    const tx = m.tx || "mail:" + hash64(me + "|" + m.id);
    if (Object.values(s.claimed).some((c) => c && c.tx === tx)) return fail("already_claimed"); // one entitlement, one grant
    // Server wallet (migrated accounts): Gems go to the authoritative wallet, never to the device save.
    const walletItem = (await deps.getPlayer(me, [WALLET.key]))[WALLET.key];
    const w = walletOf(walletItem && walletItem.value);
    const walletGems = w ? m.att.filter((x) => x.t === 1).reduce((n, x) => n + x.n, 0) : 0;
    const startedInWallet = !!w && walletGems > 0 && walletKnows(w, tx);
    // expiry on server time - except a claim whose wallet transaction was already accepted (finish it, never lose it)
    if (expired(m, now) && !startedInWallet) return fail("expired");
    if (s.pending.length >= CONFIG.maxPending) return fail("too_many_pending");
    let walletResult = null;
    if (walletGems > 0) walletResult = await applyWalletDelta(deps, me, tx, walletGems, "mail:" + m.id);
    const deviceAtt = m.att.filter((x) => !(walletResult && x.t === 1)).map((x) => ({ t: x.t, id: x.id || "", n: x.n }));
    const grant = { tx, mailId: m.id, at: now, att: deviceAtt };
    if (walletResult) grant.wallet = { gems: walletGems, after: walletResult.after, rev: walletResult.rev };
    // device binding only for what the device applies itself; a wallet-only grant belongs to the account
    s.claimed[m.id] = { tx, at: now, dev: deviceAtt.length > 0 ? deviceOf(p) : "", att: grant.att, wallet: grant.wallet || null };
    s.read[m.id] = s.read[m.id] || now;
    s.pending.push(grant);
    try {
      await deps.setPlayer(me, [lockItem(KEY.state, s, item)]); // claim + grant in ONE write
      return ok({ hasGrant: true, grant, serverNow: now }, "claimed");
    } catch (e) {
      if (!isConflict(e)) throw e; // a concurrent request won the write: re-read and answer from its result
    }
  }
  return fail("conflict");
}

async function ack(deps, me, p) {
  const txs = Array.isArray(p.txIds) ? p.txIds : [];
  if (txs.length === 0 || txs.length > CONFIG.maxPending || txs.some((x) => typeof x !== "string" || !TX_ID.test(x))) return fail("invalid_transaction");
  if (!(await consume(deps, me, "write"))) return fail("rate_limited");
  for (let i = 0; i < 5; i++) {
    const { item, s } = await readState(deps, me);
    const before = s.pending.length;
    s.pending = s.pending.filter((g) => !txs.includes(g.tx)); // the claimed record stays: it still blocks a second grant
    if (s.pending.length === before) return ok({ count: 0 }, "already_acknowledged");
    try {
      await deps.setPlayer(me, [lockItem(KEY.state, s, item)]);
      return ok({ count: before - s.pending.length });
    } catch (e) {
      if (!isConflict(e)) throw e;
    }
  }
  return fail("conflict");
}

async function remove(deps, me, p, warn) {
  const ids = parseIds(p);
  if (!ids) return fail("bad_payload");
  if (!(await consume(deps, me, "write"))) return fail("rate_limited");
  for (let i = 0; i < 5; i++) {
    const now = deps.now();
    const mine = await myMails(deps, me, now, warn);
    const { item, s } = await readState(deps, me);
    let n = 0;
    for (const id of ids) {
      const m = mine.find((x) => x.id === id);
      if (!m || s.deleted[id]) continue;
      const unclaimed = m.att.length > 0 && !s.claimed[id] && !expired(m, now);
      const pending = s.claimed[id] && s.pending.some((g) => g.tx === s.claimed[id].tx);
      if (unclaimed || pending) continue; // never delete what can still be paid
      s.deleted[id] = now; // tombstone: the mail does not come back on the next sync
      n++;
    }
    if (n === 0) return ok({ count: 0 }, "unchanged");
    trim(s);
    try {
      await deps.setPlayer(me, [lockItem(KEY.state, s, item)]);
      return ok({ count: n });
    } catch (e) {
      if (!isConflict(e)) throw e;
    }
  }
  return fail("conflict");
}

module.exports = async ({ params, context, logger }) => {
  if (!context.playerId) return fail("unauthenticated");
  if (!CONFIG.enabledEnvironments.includes(context.environmentName)) return { status: "disabled", reason: "environment_not_enabled", dataJson: "{}" };
  const raw = params && typeof params.payloadJson === "string" ? params.payloadJson : "";
  if (raw.length > 4096) return fail("payload_too_large");
  let p;
  try { p = raw ? JSON.parse(raw) : {}; } catch (e) { return fail("bad_payload"); }
  if (!isObj(p)) return fail("bad_payload");
  const deps = module.exports._deps || createDeps(context);
  const me = context.playerId;
  const warn = (m) => logger.warning(m);
  try {
    switch (params.action) {
      case "inbox": return await inbox(deps, me, p, warn);
      case "read": return await markRead(deps, me, p, warn);
      case "claim": return await claim(deps, me, p, warn);
      case "ack": return await ack(deps, me, p);
      case "delete": return await remove(deps, me, p, warn);
      default: return fail("unknown_action"); // no admin action exists for players
    }
  } catch (err) {
    const status = statusOf(err);
    logger.error("galactic_mail " + params.action + " failed: " + (status || (err && err.name) || "error"));
    return { status: "error", reason: status === 429 ? "rate_limited" : "service_unavailable", dataJson: "{}" };
  }
};

module.exports.params = { action: { type: "String", required: true }, payloadJson: { type: "String", required: false } };
module.exports._internal = { WALLET, walletOf, applyWalletDelta, CONFIG, KEY, TX_ID, DEVICE_ID, validateMail, cleanMails, hash64, visibleGlobal, visiblePersonal, expired, stateOf, view, settledFor };
module.exports._deps = null;
module.exports._mails = null;
