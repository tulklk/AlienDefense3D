/*
 * galactic_clans - GLOBAL ALIEN CLANS (Phase 5): clans, membership, roles, discovery, cooperative missions, Clan XP, Clan Boss, Clan rankings.
 *
 * Identity  : the caller is ALWAYS context.playerId. Members are addressed by an opaque per-clan reference (never another player's ID).
 * Storage   : clan record      PRIVATE custom item  clan-<clanId> / key "clan"   (server only, compare-and-swap with writeLock)
 *             membership       PROTECTED player item clan_member                  (one clan per player; written by the server only)
 *             invitations      PROTECTED player item clan_inv                      (<= CONFIG.maxInvites)
 *             directory        PROTECTED player items of the LEADER: clan_dir (summary), clan_dir_name (folded name, indexed),
 *                              clan_dir_xp (Clan XP, indexed), clan_dir_wk (week*1e7 + weekly XP, indexed) - discovery + rankings by
 *                              bounded indexed queries; a stale entry (leader changed) is filtered against the clan record and repaired.
 *             tag claims       PRIVATE custom item  clantag-<TAG> / key c_<clanId> (append-only; the earliest claim owns the tag)
 *             rate limits      PROTECTED player item clan_limits
 * Ordering  : join / create write the player's membership FIRST ("joining", CAS on an empty slot) and the clan SECOND (CAS); a failure
 *             rolls the membership back. A "joining" membership older than 2 minutes that the clan does not list is treated as none,
 *             and a clan member whose own membership points elsewhere is dropped on the next clan write (reconciliation).
 * Content   : names / tags validated + folded + block list; descriptions and announcements are APPROVED PRESETS only (no free text).
 * Trust     : contributions are read from the caller's own ev_state results (server-settled event battles); Clan Boss damage is
 *             client-reported and plausibility-checked against the server clock (NOT cheat-proof): boss rewards are small.
 * Params    : action (STRING), payloadJson (STRING). Answer (strict client class): { status, reason, dataJson }.
 */
const CONFIG = {
  enabledEnvironments: ["development"],
  maxMembers: 30,
  maxApps: 20,
  maxInvites: 10,
  nameMin: 3,
  nameMax: 20,
  createCost: 0, // coins; 0 = free (the cost would be spent on the device by transaction id - see report)
  minLevelMax: 200,
  pageSize: 20,
  maxOffset: 200,
  joiningStaleMs: 120000,
  tagSettleMs: 900,
  emblems: ["em_ufo", "em_planet", "em_skull", "em_star", "em_rocket", "em_shield", "em_comet", "em_crown"],
  descriptions: ["d_casual", "d_active", "d_competitive", "d_boss", "d_events", "d_friendly"],
  announcements: ["a_none", "a_welcome", "a_boss", "a_missions", "a_events", "a_active", "a_respect"],
  policies: ["open", "apply", "invite"],
  levels: [0, 500, 1500, 3000, 5000, 8000, 12000, 17000, 23000, 30000],
  xp: { eventBase: 10, eventPerKScore: 1, eventMax: 50, bossHuntWin: 30, clanBossPer100: 8, clanBossMax: 80, maxContributionAgeMs: 48 * 3600000 },
  missions: [
    { id: "cm_battles", obj: "battles", targets: [30, 80, 150], rewards: [{ coins: 300, gems: 0, xp: 100 }, { coins: 600, gems: 5, xp: 200 }, { coins: 1000, gems: 10, xp: 300 }] },
    { id: "cm_zombies", obj: "kills", targets: [3000, 8000, 15000], rewards: [{ coins: 300, gems: 0, xp: 100 }, { coins: 600, gems: 5, xp: 200 }, { coins: 1000, gems: 10, xp: 300 }] },
    { id: "cm_boss", obj: "bossPct", targets: [25, 60, 100], rewards: [{ coins: 400, gems: 0, xp: 150 }, { coins: 700, gems: 5, xp: 250 }, { coins: 1200, gems: 15, xp: 400 }] },
  ],
  boss: { modeId: "clan_boss_overlord", kind: 8, baseHp: 1000, hpPerMember: 150, attemptsPerDay: 2, maxMinutes: 12, minSeconds: 20, sessionGraceMs: 120000,
    unitsPerRun: 1000, shared: [{ pct: 25, coins: 150, gems: 0, xp: 50 }, { pct: 50, coins: 250, gems: 2, xp: 80 }, { pct: 75, coins: 350, gems: 3, xp: 120 }, { pct: 100, coins: 500, gems: 5, xp: 200 }],
    personal: [{ units: 300, coins: 100, gems: 0, xp: 50 }, { units: 800, coins: 200, gems: 2, xp: 100 }, { units: 1500, coins: 300, gems: 3, xp: 150 }] },
  shopEnabled: false, // Clan Shop: coins live in the device save, so a server price check is impossible -> OFF (see report)
  limits: { read: { n: 60, ms: 60000 }, write: { n: 30, ms: 60000 }, create: { n: 3, ms: 86400000 } },
  maxPending: 20,
};

const KEY = { member: "clan_member", inv: "clan_inv", dir: "clan_dir", dirName: "clan_dir_name", dirXp: "clan_dir_xp", dirWk: "clan_dir_wk", limits: "clan_limits",
  ev: "ev_state", profile: "soc_profile" };
const CLAN_ID = /^c[0-9a-f]{15}$/;
const REF = /^m[0-9a-f]{11}$/;
const TX_ID = /^cl_[0-9a-f]{16}$/;
const SESSION_ID = /^b[0-9a-f]{15}$/;
const BLOCKED = ["fuck", "shit", "bitch", "cunt", "dick", "pussy", "nigg", "fag", "nazi", "hitler", "porn", "sex", "whore", "slut", "penis", "vagina", "admin",
  "moderator", "official", "support", "staff", "developer", "gamemaster", "http", "www", "discord", "telegram", "paypal", "freegems"];
const DAY_MS = 86400000;
const isInt = (v, lo, hi) => Number.isInteger(v) && v >= lo && v <= hi;
const isObj = (v) => !!v && typeof v === "object" && !Array.isArray(v);
const dayKey = (ms) => new Date(ms).toISOString().slice(0, 10);
const weekIndex = (ms) => Math.floor((Math.floor(ms / DAY_MS) + 3) / 7);
const weekStart = (w) => (7 * w - 3) * DAY_MS;

function hash64(text) {
  let a = 0x811c9dc5, b = 0x01000193 ^ 0x5bd1e995;
  for (let i = 0; i < text.length; i++) {
    const c = text.charCodeAt(i);
    a = Math.imul(a ^ c, 0x01000193) >>> 0;
    b = Math.imul(b ^ c, 0x5bd1e995) >>> 0;
    b = (b ^ (b >>> 13)) >>> 0;
  }
  return a.toString(16).padStart(8, "0") + b.toString(16).padStart(8, "0");
}

/** "Trần  Nova" -> "trannova" (search form). */
function fold(raw) {
  return String(raw || "").replace(/đ/g, "d").replace(/Đ/g, "D").normalize("NFD").replace(/[̀-ͯ]/g, "").toLowerCase().replace(/[^a-z0-9]/g, "");
}

/** Display name: letters (any script), digits, spaces, - _ . ; 3-20 chars; no markup / control characters; not on the block list. */
function cleanName(raw) {
  if (typeof raw !== "string") return null;
  const s = raw.normalize("NFC").replace(/\s+/g, " ").trim();
  if (s.length < CONFIG.nameMin || s.length > CONFIG.nameMax) return null;
  if (!/^[\p{L}\p{N} _.\-]+$/u.test(s)) return null;
  const f = fold(s);
  if (f.length < CONFIG.nameMin || BLOCKED.some((w) => f.includes(w))) return null;
  return s;
}

function cleanTag(raw) {
  if (typeof raw !== "string") return null;
  const t = raw.trim().toUpperCase();
  if (!/^[A-Z0-9]{3,5}$/.test(t) || BLOCKED.some((w) => t.toLowerCase().includes(w))) return null;
  return t;
}

function levelOf(xp) {
  let lv = 1;
  for (let i = 0; i < CONFIG.levels.length; i++) if (xp >= CONFIG.levels[i]) lv = i + 1;
  return lv;
}

const refOf = (clan, pid) => "m" + hash64(clan.salt + "|" + pid).slice(0, 11);

function memberByRef(clan, ref) {
  if (typeof ref !== "string" || !REF.test(ref)) return null;
  for (const pid of Object.keys(clan.members)) if (refOf(clan, pid) === ref) return pid;
  return null;
}

// ---------------------------------------------------------------- deps

function statusOf(err) {
  return err && err.response && err.response.status ? err.response.status : 0;
}

function createDeps(context) {
  const { DataApi } = require("@unity-services/cloud-save-1.4");
  const axios = require("axios");
  const cs = new DataApi(context);
  const project = context.projectId;
  const friendsUrl = "https://social.services.api.unity.com/v1";
  return {
    now: () => Date.now(),
    random: () => Math.random().toString(16).slice(2) + Date.now().toString(16),
    async getPlayer(playerId, keys) {
      const res = await cs.getProtectedItems(project, playerId, keys);
      const map = {};
      for (const r of (res.data && res.data.results) || []) map[r.key] = { value: r.value, writeLock: r.writeLock };
      return map;
    },
    async setPlayer(playerId, items) {
      await cs.setProtectedItemBatch(project, playerId, { data: items });
    },
    async deletePlayer(playerId, key) {
      try { await cs.deleteProtectedItem(key, project, playerId); } catch (e) { if (statusOf(e) !== 404) throw e; }
    },
    async query(fields, returnKeys, limit, offset) {
      const res = await cs.queryProtectedPlayerData(project, { fields, returnKeys, limit, offset });
      return ((res.data && res.data.results) || []).map((r) => {
        const values = {};
        for (const d of r.data || []) values[d.key] = d.value;
        return { id: r.id, values };
      });
    },
    async getClan(clanId) {
      const res = await cs.getPrivateCustomItems(project, "clan-" + clanId, ["clan"]);
      const r = ((res.data && res.data.results) || [])[0];
      return r ? { value: r.value, writeLock: r.writeLock } : null;
    },
    async setClan(clanId, value, writeLock) {
      await cs.setPrivateCustomItem(project, "clan-" + clanId, writeLock ? { key: "clan", value, writeLock } : { key: "clan", value });
    },
    async deleteClan(clanId) {
      try { await cs.deletePrivateCustomItem("clan", project, "clan-" + clanId); } catch (e) { if (statusOf(e) !== 404) throw e; }
    },
    sleep(ms) {
      return new Promise((resolve) => setTimeout(resolve, ms));
    },
    async getCustom(customId) {
      const res = await cs.getPrivateCustomItems(project, customId);
      return ((res.data && res.data.results) || []).map((r) => ({ key: r.key, value: r.value, created: r.created && r.created.date ? r.created.date : "" }));
    },
    async setCustom(customId, key, value) {
      await cs.setPrivateCustomItem(project, customId, { key, value });
    },
    async deleteCustom(customId, key) {
      try { await cs.deletePrivateCustomItem(key, project, customId); } catch (e) { if (statusOf(e) !== 404) throw e; }
    },
    /** Relationships of a player (BLOCK / FRIEND) through the service token - used for block rules and invitations. */
    async relationships(ownerId) {
      const res = await axios({ method: "GET", url: friendsUrl + "/relationships?limit=50&withPresence=false&withProfile=false", timeout: 6000, validateStatus: () => true,
        headers: { Authorization: "Bearer " + context.serviceToken, "impersonated-user-id": ownerId } });
      if (res.status !== 200 || !Array.isArray(res.data)) throw { response: { status: res.status } };
      return res.data;
    },
  };
}

// ---------------------------------------------------------------- helpers

const ok = (data, reason) => ({ status: "ok", reason: reason || "", dataJson: JSON.stringify(data || {}) });
const fail = (reason, data) => ({ status: "rejected", reason, dataJson: JSON.stringify(data || {}) });
const isConflict = (e) => [409, 404].includes(statusOf(e));

/** Highest battle speed a player can choose (GameSpeedController allowed speeds { 1, 2 }; a test compares them). Battle numbers
 *  are GAME time: at x2 a player legitimately reports up to 2 game seconds per real second - checks against the server clock
 *  allow exactly that and nothing more (Mail 6.0: real QA found every x2 event result refused as "seconds_exceed_server_clock"). */
const MAX_GAME_SPEED = 2;

const lockItem = (key, value, item) => (item ? { key, value, writeLock: item.writeLock } : { key, value });

// ---- server wallet (Mail 4.0 economy; same record as galactic_wallet.js - keep identical; replay ids use FNV-1a 64) ----
// A player with an authoritative protected wallet_v1 gets the Gems of a grant paid INTO THE WALLET before the grant is
// recorded; the grant then carries wallet { gems, after, rev } and the device applies only gems - wallet.gems.
const WALLET = { key: "wallet_v1", maxTx: 300, maxSeen: 3000, maxGems: 2000000000, attempts: 5 };

function walletHash64(str) {
  let h = 0xcbf29ce484222325n;
  for (let i = 0; i < str.length; i++) {
    h ^= BigInt(str.charCodeAt(i));
    h = (h * 0x100000001b3n) & 0xffffffffffffffffn;
  }
  return h.toString(16).padStart(16, "0");
}

function walletOf(raw) {
  if (!isObj(raw) || raw.authoritative !== true || !Number.isSafeInteger(raw.gems)) return null;
  return Object.assign({}, raw, { rev: Number.isSafeInteger(raw.rev) ? raw.rev : 0, tx: isObj(raw.tx) ? raw.tx : {},
    txOrder: Array.isArray(raw.txOrder) ? raw.txOrder : [], seen: Array.isArray(raw.seen) ? raw.seen : [] });
}

/** Pays Gems into the player's wallet, each part ONCE per wallet tx (compare-and-swap). parts = [{ tx, gems }].
 *  Returns null when the player has no authoritative wallet, else { gems, after, rev, paid: Set<tx> } (current balance).
 *  Throws on storage failure: the caller writes nothing (a retry pays only the parts still missing). */
async function payWallet(deps, pid, parts, src) {
  const due = parts.filter((x) => x.gems > 0);
  if (due.length === 0) return null;
  for (let i = 0; i < WALLET.attempts; i++) {
    const item = (await deps.getPlayer(pid, [WALLET.key]))[WALLET.key];
    const w = walletOf(item && item.value);
    if (!w) return null;
    const now = deps.now();
    let changed = false;
    for (const x of due) {
      if (w.tx[x.tx] || w.seen.includes(walletHash64(x.tx))) continue;
      if (w.gems + x.gems > WALLET.maxGems) throw Object.assign(new Error("wallet overflow"), { response: { status: 400 } });
      w.tx[x.tx] = { op: "grant", res: "gems", delta: x.gems, before: w.gems, after: w.gems + x.gems, rev: w.rev + 1, at: now, src };
      w.gems += x.gems;
      w.rev += 1;
      w.txOrder.push(x.tx);
      changed = true;
    }
    const result = { gems: due.reduce((n, x) => n + x.gems, 0), after: w.gems, rev: w.rev, paid: new Set(due.map((x) => x.tx)) };
    if (!changed) return result;
    w.updatedAt = now;
    while (w.txOrder.length > WALLET.maxTx) { const old = w.txOrder.shift(); delete w.tx[old]; w.seen.push(walletHash64(old)); }
    if (w.seen.length > WALLET.maxSeen) w.seen.splice(0, w.seen.length - WALLET.maxSeen);
    try {
      await deps.setPlayer(pid, [lockItem(WALLET.key, w, item)]);
      return result;
    } catch (e) {
      if (!isConflict(e)) throw e;
    }
  }
  throw Object.assign(new Error("wallet busy"), { response: { status: 409 } });
}
const walletView = (paid) => ({ gems: paid.gems, after: paid.after, rev: paid.rev });


async function consume(deps, me, name) {
  for (let i = 0; i < 4; i++) {
    const item = (await deps.getPlayer(me, [KEY.limits]))[KEY.limits];
    const b = item && isObj(item.value) ? Object.assign({}, item.value) : {};
    const lim = CONFIG.limits[name];
    const now = deps.now();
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

/** Membership of a player: { clanId, status: joining|member, at, seen[], pending[] } or a fresh empty record. */
function memberOf(raw) {
  const m = isObj(raw) && raw.v === 1 ? raw : { v: 1 };
  m.clanId = typeof m.clanId === "string" && CLAN_ID.test(m.clanId) ? m.clanId : "";
  m.status = m.clanId ? (m.status === "joining" ? "joining" : "member") : "";
  m.seen = Array.isArray(m.seen) ? m.seen.slice(-300) : [];
  m.pending = Array.isArray(m.pending) ? m.pending.filter((g) => isObj(g) && TX_ID.test(g.tx || "")) : [];
  m.claimed = Array.isArray(m.claimed) ? m.claimed.slice(-120) : [];
  m.boss = isObj(m.boss) ? m.boss : {};
  return m;
}

function clanOf(raw) {
  if (!isObj(raw) || raw.v !== 1 || !CLAN_ID.test(raw.id || "")) return null;
  raw.members = isObj(raw.members) ? raw.members : {};
  raw.apps = Array.isArray(raw.apps) ? raw.apps : [];
  raw.mission = isObj(raw.mission) ? raw.mission : {};
  raw.boss = isObj(raw.boss) ? raw.boss : {};
  return raw;
}

/** Weekly roll-over of cooperative missions + boss (server week, Monday 00:00 UTC). Old progress is dropped with the week. */
function rollWeek(clan, nowMs) {
  const w = weekIndex(nowMs);
  if (clan.mission.week !== w) clan.mission = { week: w, progress: { battles: 0, kills: 0, bossPct: 0 }, contributors: [] };
  if (clan.boss.week !== w) {
    const count = Math.max(1, Object.keys(clan.members).length);
    const max = CONFIG.boss.baseHp + CONFIG.boss.hpPerMember * count;
    clan.boss = { week: w, max, hp: max, done: false, contrib: {} };
  }
  for (const pid of Object.keys(clan.members)) {
    const mem = clan.members[pid];
    if (!isObj(mem.week) || mem.week.w !== w) mem.week = { w, xp: 0 };
  }
}

function dirItems(clan, nowMs, lockFor) {
  const w = weekIndex(nowMs);
  const weekXp = Object.values(clan.members).reduce((a, m) => a + (isObj(m.week) && m.week.w === w ? m.week.xp : 0), 0);
  const summary = { clanId: clan.id, name: clan.name, tag: clan.tag, emblem: clan.emblem, level: clan.level, members: Object.keys(clan.members).length,
    cap: clan.cap, policy: clan.policy, minLevel: clan.minLevel, desc: clan.desc };
  return [lockFor(KEY.dir, summary), { key: KEY.dirName, value: clan.folded }, { key: KEY.dirXp, value: clan.xp }, { key: KEY.dirWk, value: w * 10000000 + Math.min(9999999, weekXp) }];
}

/** Writes the leader's directory entry (best effort; discovery tolerates a stale entry until the next write). */
async function writeDirectory(deps, clan) {
  try {
    const item = (await deps.getPlayer(clan.leader, [KEY.dir]))[KEY.dir];
    await deps.setPlayer(clan.leader, dirItems(clan, deps.now(), (k, v) => lockItem(k, v, item)));
  } catch (e) { /* stale directory: repaired on the next clan write */ }
}

async function clearDirectory(deps, pid) {
  for (const k of [KEY.dir, KEY.dirName, KEY.dirXp, KEY.dirWk]) await deps.deletePlayer(pid, k);
}

/** Read-modify-write of a clan record with retries (compare-and-swap). fn(clan, now) returns { error } | { result } | undefined. */
async function mutateClan(deps, clanId, fn) {
  for (let i = 0; i < 5; i++) {
    const item = await deps.getClan(clanId);
    const clan = item ? clanOf(JSON.parse(JSON.stringify(item.value))) : null;
    if (!clan || clan.disbanded) return { error: "clan_not_found" };
    const now = deps.now();
    rollWeek(clan, now);
    const out = fn(clan, now) || {};
    if (out.error) return out;
    if (out.skip) return out; // nothing to write
    clan.level = levelOf(clan.xp);
    clan.rev = (clan.rev || 0) + 1;
    try {
      await deps.setClan(clanId, clan, item.writeLock);
      return Object.assign({ clan }, out);
    } catch (e) {
      if (!isConflict(e)) throw e;
    }
  }
  return { error: "conflict" };
}

async function mutateMember(deps, pid, fn) {
  for (let i = 0; i < 5; i++) {
    const item = (await deps.getPlayer(pid, [KEY.member]))[KEY.member];
    const m = memberOf(item ? JSON.parse(JSON.stringify(item.value)) : null);
    const out = fn(m, deps.now()) || {};
    if (out.error) return out;
    if (out.skip) return out;
    try {
      await deps.setPlayer(pid, [lockItem(KEY.member, m, item)]);
      return Object.assign({ member: m }, out);
    } catch (e) {
      if (!isConflict(e)) throw e;
    }
  }
  return { error: "conflict" };
}

function permission(role, action) {
  const matrix = {
    settings: ["leader"], promote: ["leader"], demote: ["leader"], transfer: ["leader"], disband: ["leader"],
    accept: ["leader", "officer"], decline: ["leader", "officer"], invite: ["leader", "officer"], remove: ["leader", "officer"],
  };
  return (matrix[action] || []).includes(role);
}

async function profileCard(deps, pid) {
  const p = (await deps.getPlayer(pid, [KEY.profile]))[KEY.profile];
  const v = p && isObj(p.value) ? p.value : null;
  const open = v && (!v.privacy || v.privacy.visibility === "everyone");
  return { name: v && typeof v.displayName === "string" ? v.displayName : "Commander", avatarId: v && isInt(v.avatarId, 0, 1000) ? v.avatarId : 0,
    title: v && typeof v.title === "string" ? v.title : "", frame: v && typeof v.frame === "string" ? v.frame : "f_basic",
    level: v && isInt(v.level, 1, 500) ? v.level : 1, power: open && isInt(v.power, 0, 50000000) ? v.power : -1, code: v && typeof v.code === "string" ? v.code : "" };
}

async function mapLimited(items, limit, fn) {
  const out = new Array(items.length);
  let i = 0;
  async function worker() { while (i < items.length) { const k = i++; out[k] = await fn(items[k]); } }
  await Promise.all(Array.from({ length: Math.min(limit, items.length) }, worker));
  return out;
}

function summaryOf(clan) {
  return { clanId: clan.id, name: clan.name, tag: clan.tag, emblem: clan.emblem, desc: clan.desc, announcement: clan.announcement || "a_none", level: clan.level,
    xp: clan.xp, nextLevelXp: CONFIG.levels[Math.min(clan.level, CONFIG.levels.length - 1)], members: Object.keys(clan.members).length, cap: clan.cap,
    policy: clan.policy, minLevel: clan.minLevel, createdAt: clan.created };
}

async function clanView(deps, clan, me, nowMs) {
  const mine = clan.members[me];
  const pids = Object.keys(clan.members);
  const cards = await mapLimited(pids, 8, (pid) => profileCard(deps, pid));
  const w = weekIndex(nowMs);
  const members = pids.map((pid, i) => {
    const m = clan.members[pid];
    return Object.assign({ ref: refOf(clan, pid), role: m.role, joinedAt: m.joined, weekXp: isObj(m.week) && m.week.w === w ? m.week.xp : 0, totalXp: m.xp || 0,
      bossUnits: clan.boss.contrib && clan.boss.contrib[pid] ? clan.boss.contrib[pid] : 0, self: pid === me }, cards[i]);
  });
  members.sort((a, b) => ["leader", "officer", "member"].indexOf(a.role) - ["leader", "officer", "member"].indexOf(b.role) || b.weekXp - a.weekXp);
  const manage = mine && (mine.role === "leader" || mine.role === "officer");
  const apps = manage ? clan.apps.map((a) => ({ ref: refOf(clan, a.pid), name: a.name, level: a.level, at: a.at })) : [];
  return { clan: summaryOf(clan), role: mine ? mine.role : "", members, applications: apps, missions: missionView(clan, me), boss: bossView(clan, me, nowMs),
    weekEndsAt: weekStart(w + 1), shopEnabled: CONFIG.shopEnabled };
}

function missionView(clan, me) {
  return CONFIG.missions.map((m) => {
    const progress = clan.mission.progress[m.obj] || 0;
    return { id: m.id, obj: m.obj, progress, targets: m.targets, rewards: m.rewards,
      claimed: m.targets.map((_, t) => (clan.mission.claims || []).includes(me + "|" + m.id + "|" + t)), eligible: (clan.mission.contributors || []).includes(me) };
  });
}

function bossView(clan, me, nowMs) {
  const b = clan.boss;
  const pct = b.max > 0 ? Math.floor(100 * (b.max - b.hp) / b.max) : 0;
  const mineUnits = b.contrib && b.contrib[me] ? b.contrib[me] : 0;
  const att = clan.members[me] && isObj(clan.members[me].att) && clan.members[me].att.day === dayKey(nowMs) ? clan.members[me].att.n : 0;
  const top = Object.entries(b.contrib || {}).sort((x, y) => y[1] - x[1]).slice(0, 10).map(([pid, u]) => ({ ref: refOf(clan, pid), units: u, self: pid === me }));
  return { modeId: CONFIG.boss.modeId, max: b.max, hp: b.hp, progressPct: pct, done: !!b.done, myUnits: mineUnits, attemptsLeft: Math.max(0, CONFIG.boss.attemptsPerDay - att),
    attemptsPerDay: CONFIG.boss.attemptsPerDay, endsAt: weekStart(weekIndex(nowMs) + 1), shared: CONFIG.boss.shared, personal: CONFIG.boss.personal,
    claimed: (b.claims || []).filter((c) => c.startsWith(me + "|")).map((c) => c.slice(me.length + 1)), top };
}

async function addGrant(deps, pid, grant) {
  if (grant.gems > 0) {
    // never pay a grant the member already has (pending, or delivered before a wallet existed)
    const item = (await deps.getPlayer(pid, [KEY.member]))[KEY.member];
    const cur = memberOf(item ? JSON.parse(JSON.stringify(item.value)) : null);
    if (cur.pending.some((g) => g.tx === grant.tx) || cur.claimed.includes(grant.tx)) return { skip: true };
    const paid = await payWallet(deps, pid, [{ tx: "clw:" + grant.tx, gems: grant.gems }], grant.source); // throws = transient, nothing recorded
    if (paid) grant.wallet = walletView(paid);
  }
  return mutateMember(deps, pid, (m) => {
    if (m.pending.some((g) => g.tx === grant.tx) || m.claimed.includes(grant.tx)) return { skip: true };
    m.pending.push(grant);
    m.claimed.push(grant.tx);
    if (m.pending.length > CONFIG.maxPending) m.pending = m.pending.slice(-CONFIG.maxPending);
  });
}

// ---------------------------------------------------------------- operations

async function mine(deps, me) {
  if (!(await consume(deps, me, "read"))) return fail("rate_limited");
  const now = deps.now();
  const got = await deps.getPlayer(me, [KEY.member, KEY.inv]);
  const m = memberOf(got[KEY.member] ? got[KEY.member].value : null);
  const inv = got[KEY.inv] && Array.isArray(got[KEY.inv].value) ? got[KEY.inv].value : [];
  const base = { pending: m.pending, invitations: inv.map((x) => ({ clanId: x.clanId, name: x.name, tag: x.tag, emblem: x.emblem, at: x.at })), serverNow: now, hasClan: false };
  if (!m.clanId) return ok(base);
  const item = await deps.getClan(m.clanId);
  const clan = item ? clanOf(item.value) : null;
  if (!clan || clan.disbanded || !clan.members[me]) {
    if (m.status === "joining" && now - (m.at || 0) < CONFIG.joiningStaleMs) return ok(Object.assign(base, { joining: true }));
    await mutateMember(deps, me, (x) => { x.clanId = ""; x.status = ""; }); // reconciliation: the clan does not list the caller
    return ok(base, "membership_repaired");
  }
  rollWeek(clan, now);
  return ok(Object.assign(base, { hasClan: true }, await clanView(deps, clan, me, now)));
}

async function create(deps, me, p) {
  const name = cleanName(p.name);
  const tag = cleanTag(p.tag);
  if (!name) return fail("invalid_name");
  if (!tag) return fail("invalid_tag");
  if (!CONFIG.emblems.includes(p.emblem) || !CONFIG.descriptions.includes(p.desc) || !CONFIG.policies.includes(p.policy) || !isInt(p.minLevel, 1, CONFIG.minLevelMax)) return fail("invalid_settings");
  if (!(await consume(deps, me, "create"))) return fail("rate_limited");
  const prof = (await deps.getPlayer(me, [KEY.profile]))[KEY.profile];
  if (!prof) return fail("profile_required");
  const now = deps.now();
  const clanId = "c" + hash64(me + "|" + tag + "|" + now + "|" + deps.random()).slice(0, 15);
  // 1. reserve the membership slot (fails when already in a clan)
  const slot = await mutateMember(deps, me, (m, t) => {
    if (m.clanId && !(m.status === "joining" && t - (m.at || 0) > CONFIG.joiningStaleMs)) return { error: "already_in_clan" };
    m.clanId = clanId; m.status = "joining"; m.at = t;
  });
  if (slot.error) return fail(slot.error);
  // 2. claim the tag (append-only; the earliest claim wins)
  await deps.setCustom("clantag-" + tag, "c_" + clanId, { at: now });
  const claims = await deps.getCustom("clantag-" + tag);
  const winner = winningClaim(claims, (id) => true);
  if (winner !== clanId) {
    const owner = winner ? await deps.getClan(winner) : null;
    // A winning claim with no clan record yet is a creation IN PROGRESS unless it is stale - never take it over (final QA BUG-018:
    // two simultaneous creates of one tag both succeeded because the later one deleted the earlier, still-running claim).
    const winnerClaim = (claims || []).find((c) => c && c.key === "c_" + winner);
    const inProgress = !owner && winnerClaim && winnerClaim.value && now - (winnerClaim.value.at || 0) < CONFIG.joiningStaleMs;
    if ((owner && clanOf(owner.value) && !owner.value.disbanded) || inProgress) {
      await deps.deleteCustom("clantag-" + tag, "c_" + clanId);
      await mutateMember(deps, me, (m) => { if (m.clanId === clanId) { m.clanId = ""; m.status = ""; } });
      return fail("tag_taken");
    }
    // the earlier claim belongs to a disbanded / never-created clan: take it over by removing the dead claim
    if (winner) await deps.deleteCustom("clantag-" + tag, "c_" + winner);
  }
  // 3. create the clan record (fresh id: no lock)
  const clan = { v: 1, id: clanId, name, folded: fold(name), tag, emblem: p.emblem, desc: p.desc, announcement: "a_welcome", level: 1, xp: 0, cap: CONFIG.maxMembers,
    leader: me, policy: p.policy, minLevel: p.minLevel, created: now, cfg: 1, salt: hash64(clanId + deps.random()), rev: 1,
    members: { [me]: { role: "leader", joined: now, xp: 0 } }, apps: [], mission: {}, boss: {} };
  rollWeek(clan, now);
  try {
    await deps.setClan(clanId, clan, null);
  } catch (e) {
    await mutateMember(deps, me, (m) => { if (m.clanId === clanId) { m.clanId = ""; m.status = ""; } });
    await deps.deleteCustom("clantag-" + tag, "c_" + clanId);
    throw e;
  }
  // 3b. re-check the tag now that our record exists: a concurrent claim that was not yet visible at step 2 may be earlier. Every
  // creator ends with the same deterministic order, so exactly one keeps the tag (final QA BUG-018, seen 1 in 3 live races).
  if (deps.sleep) await deps.sleep(CONFIG.tagSettleMs); // Cloud Save custom-item listings can lag a concurrent write by a moment
  const again = winningClaim(await deps.getCustom("clantag-" + tag));
  if (again && again !== clanId) {
    await deps.deleteClan(clanId);
    await deps.deleteCustom("clantag-" + tag, "c_" + clanId);
    await mutateMember(deps, me, (m) => { if (m.clanId === clanId) { m.clanId = ""; m.status = ""; } });
    return fail("tag_taken");
  }
  // 4. confirm membership + directory
  await mutateMember(deps, me, (m) => { if (m.clanId === clanId) { m.status = "member"; m.at = now; } });
  await writeDirectory(deps, clan);
  return ok(Object.assign({ hasClan: true }, await clanView(deps, clan, me, now)), "created");
}

function winningClaim(claims) {
  const valid = (claims || []).filter((c) => c && typeof c.key === "string" && c.key.startsWith("c_"));
  valid.sort((a, b) => (a.created < b.created ? -1 : a.created > b.created ? 1 : a.key < b.key ? -1 : a.key > b.key ? 1 : 0));
  return valid.length ? valid[0].key.slice(2) : null;
}

async function search(deps, me, p) {
  const offset = p.offset === undefined ? 0 : p.offset;
  if (!isInt(offset, 0, CONFIG.maxOffset)) return fail("invalid_query");
  if (!(await consume(deps, me, "read"))) return fail("rate_limited");
  const raw = typeof p.query === "string" ? p.query.trim() : "";
  if (raw.length > 30 || /[<>{}\\\u0000-\u001f]/.test(raw)) return fail("invalid_query");
  let rows;
  const tag = /^\[?[A-Za-z0-9]{3,5}\]?$/.test(raw) ? cleanTag(raw.replace(/[[\]]/g, "")) : null;
  if (tag) {
    const owner = winningClaim(await deps.getCustom("clantag-" + tag));
    const item = owner ? await deps.getClan(owner) : null;
    const clan = item ? clanOf(item.value) : null;
    rows = clan && !clan.disbanded ? [summaryOf(clan)] : [];
    if (rows.length > 0) return ok({ results: rows.map((r) => Object.assign(r, { full: r.members >= r.cap })), nextOffset: -1, kind: "tag" });
  }
  const key = fold(raw);
  const fields = key.length >= 2 ? [{ key: KEY.dirName, op: "GE", value: key, asc: true }, { key: KEY.dirName, op: "LT", value: key + "￿", asc: true }]
    : [{ key: KEY.dirXp, op: "GE", value: 0, asc: false }]; // no query: recommended = highest Clan XP first
  const found = await deps.query(fields, [KEY.dir], CONFIG.pageSize + 1, offset);
  const more = found.length > CONFIG.pageSize;
  const wantOpen = p.policy === "open" || p.policy === "apply" ? p.policy : "";
  const maxLevel = isInt(p.maxMinLevel, 1, CONFIG.minLevelMax) ? p.maxMinLevel : CONFIG.minLevelMax;
  rows = found.slice(0, CONFIG.pageSize).map((r) => r.values[KEY.dir]).filter((d) => isObj(d) && CLAN_ID.test(d.clanId || ""))
    .filter((d) => (!wantOpen || d.policy === wantOpen) && d.minLevel <= maxLevel && (!p.hasSpace || d.members < d.cap))
    .map((d) => ({ clanId: d.clanId, name: d.name, tag: d.tag, emblem: d.emblem, desc: d.desc, level: d.level, members: d.members, cap: d.cap, policy: d.policy,
      minLevel: d.minLevel, full: d.members >= d.cap }));
  return ok({ results: rows, nextOffset: more && offset + CONFIG.pageSize <= CONFIG.maxOffset ? offset + CONFIG.pageSize : -1, kind: key.length >= 2 ? "name" : "recommended" });
}

async function profile(deps, me, p) {
  if (typeof p.clanId !== "string" || !CLAN_ID.test(p.clanId)) return fail("invalid_clan");
  if (!(await consume(deps, me, "read"))) return fail("rate_limited");
  const item = await deps.getClan(p.clanId);
  const clan = item ? clanOf(item.value) : null;
  if (!clan || clan.disbanded) return fail("clan_not_found");
  const leader = await profileCard(deps, clan.leader);
  return ok({ clan: summaryOf(clan), leaderName: leader.name, isMember: !!clan.members[me], applied: clan.apps.some((a) => a.pid === me) });
}

async function playerLevelOf(deps, pid) {
  const p = (await deps.getPlayer(pid, [KEY.profile]))[KEY.profile];
  return p && isObj(p.value) && isInt(p.value.level, 1, 500) ? p.value.level : 1;
}

async function isBlockedBetween(deps, a, bList) {
  try {
    const rel = await deps.relationships(a);
    const blocks = new Set(rel.filter((r) => r.type === "BLOCK").flatMap((r) => (r.members || []).map((x) => x.id)));
    return bList.some((b) => blocks.has(b));
  } catch (e) {
    return false; // Friends unavailable: no block information (joining is still governed by policy + officers)
  }
}

/** Adds the caller to a clan (open policy, accepted application or invitation). Membership first, clan second, rollback on failure. */
async function enter(deps, me, clanId, via) {
  const level = await playerLevelOf(deps, me);
  const slot = await mutateMember(deps, me, (m, t) => {
    if (m.clanId && !(m.status === "joining" && t - (m.at || 0) > CONFIG.joiningStaleMs)) return { error: "already_in_clan" };
    m.clanId = clanId; m.status = "joining"; m.at = t;
  });
  if (slot.error) return { error: slot.error };
  const res = await mutateClan(deps, clanId, (clan, now) => {
    if (clan.members[me]) return { result: "already_member" };
    if (Object.keys(clan.members).length >= clan.cap) return { error: "clan_full" };
    if (via === "open" && clan.policy !== "open") return { error: "application_required" };
    if (level < clan.minLevel && via !== "invite") return { error: "level_too_low" };
    clan.members[me] = { role: "member", joined: now, xp: 0 };
    clan.apps = clan.apps.filter((a) => a.pid !== me);
  });
  if (res.error) {
    await mutateMember(deps, me, (m) => { if (m.clanId === clanId && m.status === "joining") { m.clanId = ""; m.status = ""; } });
    return { error: res.error };
  }
  await mutateMember(deps, me, (m) => { if (m.clanId === clanId) { m.status = "member"; m.at = deps.now(); } });
  await writeDirectory(deps, res.clan);
  return { clan: res.clan };
}

async function join(deps, me, p) {
  if (typeof p.clanId !== "string" || !CLAN_ID.test(p.clanId)) return fail("invalid_clan");
  if (!(await consume(deps, me, "write"))) return fail("rate_limited");
  const item = await deps.getClan(p.clanId);
  const clan = item ? clanOf(item.value) : null;
  if (!clan || clan.disbanded) return fail("clan_not_found");
  if (await isBlockedBetween(deps, clan.leader, [me])) return fail("clan_not_found"); // never reveal a block
  const r = await enter(deps, me, p.clanId, "open");
  if (r.error) return fail(r.error);
  return ok(Object.assign({ hasClan: true }, await clanView(deps, r.clan, me, deps.now())), "joined");
}

async function apply(deps, me, p) {
  if (typeof p.clanId !== "string" || !CLAN_ID.test(p.clanId)) return fail("invalid_clan");
  if (!(await consume(deps, me, "write"))) return fail("rate_limited");
  const m = memberOf(((await deps.getPlayer(me, [KEY.member]))[KEY.member] || {}).value);
  if (m.clanId && m.status === "member") return fail("already_in_clan");
  const card = await profileCard(deps, me);
  const res = await mutateClan(deps, p.clanId, (clan, now) => {
    if (clan.policy !== "apply") return { error: clan.policy === "open" ? "open_clan" : "invite_only" };
    if (clan.members[me]) return { error: "already_member" };
    if (card.level < clan.minLevel) return { error: "level_too_low" };
    if (clan.apps.some((a) => a.pid === me)) return { result: "already_applied" };
    if (clan.apps.length >= CONFIG.maxApps) return { error: "applications_full" };
    clan.apps.push({ pid: me, at: now, name: card.name, level: card.level });
  });
  return res.error ? fail(res.error) : ok({ applied: true }, res.result || "applied");
}

async function cancelApply(deps, me, p) {
  if (typeof p.clanId !== "string" || !CLAN_ID.test(p.clanId)) return fail("invalid_clan");
  if (!(await consume(deps, me, "write"))) return fail("rate_limited");
  const res = await mutateClan(deps, p.clanId, (clan) => { clan.apps = clan.apps.filter((a) => a.pid !== me); });
  return res.error ? fail(res.error) : ok({ cancelled: true });
}

async function myClan(deps, me) {
  const m = memberOf(((await deps.getPlayer(me, [KEY.member]))[KEY.member] || {}).value);
  return m.clanId && m.status === "member" ? m.clanId : "";
}

async function decide(deps, me, p, accept) {
  if (!(await consume(deps, me, "write"))) return fail("rate_limited");
  const clanId = await myClan(deps, me);
  if (!clanId) return fail("not_in_clan");
  const item = await deps.getClan(clanId);
  const clan = item ? clanOf(item.value) : null;
  if (!clan || !clan.members[me] || !permission(clan.members[me].role, accept ? "accept" : "decline")) return fail("not_allowed");
  const app = clan.apps.find((a) => refOf(clan, a.pid) === p.ref);
  if (!app) return fail("application_not_found");
  if (!accept) {
    const res = await mutateClan(deps, clanId, (c) => { c.apps = c.apps.filter((a) => a.pid !== app.pid); });
    return res.error ? fail(res.error) : ok(await clanView(deps, res.clan, me, deps.now()), "declined");
  }
  // the applicant's membership is written by the server on their behalf (same ordering + rollback as a join)
  const r = await enter(deps, app.pid, clanId, "apply");
  if (r.error) {
    if (r.error === "already_in_clan") await mutateClan(deps, clanId, (c) => { c.apps = c.apps.filter((a) => a.pid !== app.pid); });
    return fail(r.error);
  }
  return ok(await clanView(deps, r.clan, me, deps.now()), "accepted");
}

async function invite(deps, me, p) {
  if (!(await consume(deps, me, "write"))) return fail("rate_limited");
  const clanId = await myClan(deps, me);
  if (!clanId) return fail("not_in_clan");
  const item = await deps.getClan(clanId);
  const clan = item ? clanOf(item.value) : null;
  if (!clan || !clan.members[me] || !permission(clan.members[me].role, "invite")) return fail("not_allowed");
  // only FRIENDS of the inviter can be invited (the invitee is addressed by their Friends relationship, never a typed id)
  let target = null;
  try {
    const rel = await deps.relationships(me);
    for (const r of rel) {
      if (r.type !== "FRIEND") continue;
      for (const x of r.members || []) if (x.id && x.id !== me && "m" + hash64(clan.salt + "|" + x.id).slice(0, 11) === p.ref) target = x.id;
    }
    if (typeof p.friendId === "string" && rel.some((r) => r.type === "FRIEND" && (r.members || []).some((x) => x.id === p.friendId))) target = p.friendId;
  } catch (e) {
    return fail("service_unavailable");
  }
  if (!target) return fail("not_friends");
  if (clan.members[target]) return fail("already_member");
  const res = await (async () => {
    for (let i = 0; i < 4; i++) {
      const it = (await deps.getPlayer(target, [KEY.inv]))[KEY.inv];
      const list = it && Array.isArray(it.value) ? it.value.filter((x) => isObj(x) && x.clanId !== clanId) : [];
      if (list.length >= CONFIG.maxInvites) list.shift();
      list.push({ clanId, name: clan.name, tag: clan.tag, emblem: clan.emblem, at: deps.now() });
      try { await deps.setPlayer(target, [lockItem(KEY.inv, list, it)]); return { ok: true }; } catch (e) { if (!isConflict(e)) throw e; }
    }
    return { error: "conflict" };
  })();
  return res.error ? fail(res.error) : ok({ invited: true });
}

async function answerInvite(deps, me, p, accept) {
  if (typeof p.clanId !== "string" || !CLAN_ID.test(p.clanId)) return fail("invalid_clan");
  if (!(await consume(deps, me, "write"))) return fail("rate_limited");
  const it = (await deps.getPlayer(me, [KEY.inv]))[KEY.inv];
  const list = it && Array.isArray(it.value) ? it.value : [];
  if (!list.some((x) => x.clanId === p.clanId)) return fail("invitation_not_found");
  await deps.setPlayer(me, [lockItem(KEY.inv, list.filter((x) => x.clanId !== p.clanId), it)]);
  if (!accept) return ok({ declined: true });
  const r = await enter(deps, me, p.clanId, "invite");
  if (r.error) return fail(r.error);
  return ok(Object.assign({ hasClan: true }, await clanView(deps, r.clan, me, deps.now())), "joined");
}

/** Leader leaving: the oldest officer (else the oldest member) becomes leader; a leader alone disbands. Never leaderless. */
function successorOf(clan, leaving) {
  const rest = Object.entries(clan.members).filter(([pid]) => pid !== leaving);
  if (rest.length === 0) return null;
  rest.sort((a, b) => (a[1].role === "officer" ? 0 : 1) - (b[1].role === "officer" ? 0 : 1) || a[1].joined - b[1].joined);
  return rest[0][0];
}

async function removeFromClan(deps, clanId, pid, byRole) {
  let oldLeader = null;
  const res = await mutateClan(deps, clanId, (clan) => {
    const m = clan.members[pid];
    if (!m) return { result: "not_member" };
    if (byRole && byRole !== "self") {
      if (m.role === "leader" || (byRole === "officer" && m.role !== "member")) return { error: "not_allowed" };
    }
    if (m.role === "leader") {
      const next = successorOf(clan, pid);
      if (!next) { clan.disbanded = true; return { result: "disbanded" }; }
      clan.members[next].role = "leader";
      oldLeader = clan.leader;
      clan.leader = next;
    }
    delete clan.members[pid];
  });
  if (res.error) return res;
  await mutateMember(deps, pid, (m) => { if (m.clanId === clanId) { m.clanId = ""; m.status = ""; } });
  if (res.result === "disbanded") {
    await clearDirectory(deps, pid);
    await deps.deleteCustom("clantag-" + res.clan.tag, "c_" + clanId);
  } else {
    if (oldLeader) await clearDirectory(deps, oldLeader);
    await writeDirectory(deps, res.clan);
  }
  return res;
}

async function leave(deps, me) {
  if (!(await consume(deps, me, "write"))) return fail("rate_limited");
  const m = memberOf(((await deps.getPlayer(me, [KEY.member]))[KEY.member] || {}).value);
  if (!m.clanId) return fail("not_in_clan");
  const res = await removeFromClan(deps, m.clanId, me, "self");
  if (res.error && res.error !== "clan_not_found") return fail(res.error);
  if (res.error) await mutateMember(deps, me, (x) => { x.clanId = ""; x.status = ""; });
  return ok({ left: true }, res.result === "disbanded" ? "disbanded" : "left");
}

async function manage(deps, me, p, action) {
  if (!(await consume(deps, me, "write"))) return fail("rate_limited");
  const clanId = await myClan(deps, me);
  if (!clanId) return fail("not_in_clan");
  const item = await deps.getClan(clanId);
  const clan0 = item ? clanOf(item.value) : null;
  if (!clan0 || !clan0.members[me]) return fail("not_in_clan");
  const myRole = clan0.members[me].role;
  if (!permission(myRole, action)) return fail("not_allowed");
  const target = memberByRef(clan0, p.ref);
  if (!target || target === me) return fail(target === me ? "self" : "member_not_found");
  if (action === "remove") {
    const res = await removeFromClan(deps, clanId, target, myRole);
    return res.error ? fail(res.error) : ok(await clanView(deps, res.clan, me, deps.now()), "removed");
  }
  let oldLeader = null;
  const res = await mutateClan(deps, clanId, (clan) => {
    if (!clan.members[me] || clan.members[me].role !== "leader") return { error: "not_allowed" }; // re-checked under the lock
    const t = clan.members[target];
    if (!t) return { error: "member_not_found" };
    if (action === "promote") { if (t.role !== "member") return { error: "invalid_role" }; t.role = "officer"; }
    if (action === "demote") { if (t.role !== "officer") return { error: "invalid_role" }; t.role = "member"; }
    if (action === "transfer") {
      if (p.confirm !== "TRANSFER") return { error: "confirmation_required" };
      t.role = "leader"; clan.members[me].role = "officer"; oldLeader = clan.leader; clan.leader = target;
    }
  });
  if (res.error) return fail(res.error);
  if (oldLeader) { await clearDirectory(deps, oldLeader); await writeDirectory(deps, res.clan); }
  return ok(await clanView(deps, res.clan, me, deps.now()), action === "transfer" ? "transferred" : action + "d");
}

async function settings(deps, me, p) {
  if (!(await consume(deps, me, "write"))) return fail("rate_limited");
  const clanId = await myClan(deps, me);
  if (!clanId) return fail("not_in_clan");
  if ((p.emblem && !CONFIG.emblems.includes(p.emblem)) || (p.desc && !CONFIG.descriptions.includes(p.desc)) || (p.announcement && !CONFIG.announcements.includes(p.announcement)) ||
    (p.policy && !CONFIG.policies.includes(p.policy)) || (p.minLevel !== undefined && p.minLevel !== 0 && !isInt(p.minLevel, 1, CONFIG.minLevelMax))) return fail("invalid_settings");
  const res = await mutateClan(deps, clanId, (clan) => {
    if (!clan.members[me] || !permission(clan.members[me].role, "settings")) return { error: "not_allowed" };
    if (p.emblem) clan.emblem = p.emblem;
    if (p.desc) clan.desc = p.desc;
    if (p.announcement) clan.announcement = p.announcement;
    if (p.policy) clan.policy = p.policy;
    if (p.minLevel) clan.minLevel = p.minLevel;
  });
  if (res.error) return fail(res.error);
  await writeDirectory(deps, res.clan);
  return ok(await clanView(deps, res.clan, me, deps.now()), "updated");
}

async function disband(deps, me, p) {
  if (p.confirm !== "DISBAND") return fail("confirmation_required");
  if (!(await consume(deps, me, "write"))) return fail("rate_limited");
  const clanId = await myClan(deps, me);
  if (!clanId) return fail("not_in_clan");
  const res = await mutateClan(deps, clanId, (clan) => {
    if (!clan.members[me] || clan.members[me].role !== "leader") return { error: "not_allowed" };
    clan.disbanded = true;
  });
  if (res.error) return fail(res.error);
  await mapLimited(Object.keys(res.clan.members), 6, (pid) => mutateMember(deps, pid, (m) => { if (m.clanId === clanId) { m.clanId = ""; m.status = ""; } }));
  await clearDirectory(deps, res.clan.leader);
  await deps.deleteCustom("clantag-" + res.clan.tag, "c_" + clanId);
  return ok({ disbanded: true }, "disbanded");
}

/** Clan XP from the caller's OWN server-settled event battles (ev_state results), each counted once per player (leave / rejoin cannot
 * recount: the counted ids live on the player), only battles settled after joining and within 48 h. */
async function contribute(deps, me, p) {
  const ids = Array.isArray(p.sessionIds) ? p.sessionIds.filter((x) => typeof x === "string" && /^s[0-9a-f]{16}$/.test(x)).slice(0, 10) : [];
  if (ids.length === 0) return fail("nothing_to_contribute");
  if (!(await consume(deps, me, "write"))) return fail("rate_limited");
  const got = await deps.getPlayer(me, [KEY.member, KEY.ev]);
  const m = memberOf(got[KEY.member] ? got[KEY.member].value : null);
  if (!m.clanId || m.status !== "member") return fail("not_in_clan");
  const results = got[KEY.ev] && isObj(got[KEY.ev].value) && isObj(got[KEY.ev].value.results) ? got[KEY.ev].value.results : {};
  const now = deps.now();
  const fresh = [];
  for (const sid of ids) {
    const r = results[sid];
    if (!r || r.invalid || !isObj(r.view) || m.seen.includes("ev:" + sid) || r.at < (m.at || 0) || now - r.at > CONFIG.xp.maxContributionAgeMs) continue;
    const X = CONFIG.xp;
    const xp = Math.min(X.eventMax, X.eventBase + Math.floor((r.view.score || 0) / 1000) * X.eventPerKScore) + (r.kind === 3 && r.view.outcome === "victory" ? X.bossHuntWin : 0);
    fresh.push({ id: "ev:" + sid, xp, kills: isInt(r.kills, 0, 100000) ? r.kills : 0 });
  }
  if (fresh.length === 0) return ok({ added: 0 }, "nothing_new");
  // mark first (player record), then add to the clan: a crash in between loses this contribution, it can never double count
  const mark = await mutateMember(deps, me, (x) => {
    if (x.clanId !== m.clanId) return { error: "not_in_clan" };
    const todo = fresh.filter((f) => !x.seen.includes(f.id));
    if (todo.length === 0) return { skip: true };
    for (const f of todo) x.seen.push(f.id);
    if (x.seen.length > 300) x.seen = x.seen.slice(-300);
    return { todo };
  });
  if (mark.error) return fail(mark.error);
  if (mark.skip) return ok({ added: 0 }, "nothing_new");
  const todo = mark.todo;
  const xp = todo.reduce((a, f) => a + f.xp, 0), kills = todo.reduce((a, f) => a + f.kills, 0);
  const res = await mutateClan(deps, m.clanId, (clan) => {
    const mem = clan.members[me];
    if (!mem) return { error: "not_in_clan" };
    clan.xp += xp;
    mem.xp = (mem.xp || 0) + xp;
    mem.week.xp += xp;
    clan.mission.progress.battles += todo.length;
    clan.mission.progress.kills += kills;
    if (!clan.mission.contributors.includes(me)) clan.mission.contributors.push(me);
  });
  if (res.error) return fail(res.error);
  await writeDirectory(deps, res.clan);
  return ok({ added: xp, battles: todo.length }, "contributed");
}

async function claimMission(deps, me, p) {
  const def = CONFIG.missions.find((m) => m.id === p.missionId);
  if (!def || !isInt(p.tier, 0, def.targets.length - 1)) return fail("invalid_mission");
  if (!(await consume(deps, me, "write"))) return fail("rate_limited");
  const clanId = await myClan(deps, me);
  if (!clanId) return fail("not_in_clan");
  const key = me + "|" + def.id + "|" + p.tier;
  let week = 0;
  const res = await mutateClan(deps, clanId, (clan) => {
    if (!clan.members[me]) return { error: "not_in_clan" };
    if (!(clan.mission.contributors || []).includes(me)) return { error: "no_contribution" }; // members who did not take part this week
    if ((clan.mission.progress[def.obj] || 0) < def.targets[p.tier]) return { error: "not_reached" };
    clan.mission.claims = clan.mission.claims || [];
    week = clan.mission.week;
    // already recorded on the clan: no clan write, but the member grant below is (re)written if it is missing - a
    // claim interrupted between the two writes is finished on retry instead of being lost
    if (clan.mission.claims.includes(key)) return { skip: true, again: true };
    clan.mission.claims.push(key);
  });
  if (res.error) return fail(res.error);
  const r = def.rewards[p.tier];
  const grant = { tx: "cl_" + hash64(me + "|mission|" + week + "|" + def.id + "|" + p.tier), coins: r.coins, gems: r.gems, xp: r.xp, source: "clan:" + def.id, at: deps.now() };
  const g = await addGrant(deps, me, grant);
  if (g.error) return fail(g.error);
  if (g.skip) return fail("already_claimed");
  await creditSeasonXp(deps, me, "clanm:" + week + ":" + def.id + ":" + p.tier, 60, deps.now()).catch(() => false);
  return ok({ grant, pending: g.member ? g.member.pending : [] }, "claimed");
}

// ---------------------------------------------------------------- Clan Boss

async function bossStart(deps, me) {
  if (!(await consume(deps, me, "write"))) return fail("rate_limited");
  const clanId = await myClan(deps, me);
  if (!clanId) return fail("not_in_clan");
  const sid = "b" + hash64(me + "|" + deps.now() + "|" + deps.random()).slice(0, 15);
  const res = await mutateClan(deps, clanId, (clan, now) => {
    const mem = clan.members[me];
    if (!mem) return { error: "not_in_clan" };
    if (clan.boss.done) return { error: "boss_defeated" };
    const day = dayKey(now);
    const att = isObj(mem.att) && mem.att.day === day ? mem.att.n : 0;
    if (att >= CONFIG.boss.attemptsPerDay) return { error: "no_attempts" };
    mem.att = { day, n: att + 1 };
  });
  if (res.error) return fail(res.error);
  const now = deps.now();
  const session = { sid, clanId, week: res.clan.boss.week, at: now, exp: Math.min(now + CONFIG.boss.maxMinutes * 60000 + CONFIG.boss.sessionGraceMs, weekStart(res.clan.boss.week + 1) + 600000) };
  const w = await mutateMember(deps, me, (m) => { m.boss = { active: session, done: (m.boss && Array.isArray(m.boss.done) ? m.boss.done : []).slice(-30) }; });
  if (w.error) return fail(w.error);
  return ok({ ticket: { sessionId: sid, modeId: CONFIG.boss.modeId, kind: CONFIG.boss.kind, startedAt: now, expiresAt: session.exp, seed: parseInt(hash64(sid).slice(0, 7), 16),
    difficulty: "normal", timeLimitSec: 300, energyCost: 0 }, serverNow: now }, "started");
}

/** Contribution = the share of THIS run's boss health removed (client-reported, plausibility-checked), clamped to the shared HP left.
 * When another member finished the boss meanwhile, the run still counts for attempts but adds nothing. */
async function bossFinish(deps, me, p) {
  if (typeof p.sessionId !== "string" || !SESSION_ID.test(p.sessionId)) return fail("bad_payload");
  if (!isInt(p.bossHpPct, 0, 100) || !isInt(p.seconds, 0, 6000) || !["victory", "defeat", "timeout"].includes(p.outcome)) return fail("bad_payload");
  if (!(await consume(deps, me, "write"))) return fail("rate_limited");
  const now = deps.now();
  const m0 = memberOf(((await deps.getPlayer(me, [KEY.member]))[KEY.member] || {}).value);
  const a = m0.boss && m0.boss.active;
  if (Array.isArray(m0.boss.done) && m0.boss.done.some((d) => d.sid === p.sessionId)) return ok({ result: m0.boss.done.find((d) => d.sid === p.sessionId) }, "already_finished");
  if (!a || a.sid !== p.sessionId) return fail("session_not_found");
  const elapsed = (now - a.at) / 1000;
  let units = Math.floor((100 - p.bossHpPct) * CONFIG.boss.unitsPerRun / 100);
  let why = "";
  if (now > a.exp) why = "session_expired";
  else if (p.seconds > elapsed * MAX_GAME_SPEED + 20) why = "seconds_exceed_server_clock"; // game time: x2 is a player choice
  else if (elapsed < CONFIG.boss.minSeconds && units > 0) why = "too_fast";
  else if (p.outcome === "victory" && p.bossHpPct !== 0) why = "boss_alive";
  if (why) units = 0;
  let applied = 0, pct = 0, done = false;
  if (units > 0) {
    const res = await mutateClan(deps, a.clanId, (clan) => {
      if (!clan.members[me]) return { error: "not_in_clan" };
      if (clan.boss.week !== a.week || clan.boss.done) return { result: "nothing" };
      applied = Math.min(units, clan.boss.hp);
      clan.boss.hp -= applied;
      clan.boss.contrib[me] = (clan.boss.contrib[me] || 0) + applied;
      if (clan.boss.hp <= 0) clan.boss.done = true;
      const xp = Math.min(CONFIG.xp.clanBossMax, Math.floor(applied / 100) * CONFIG.xp.clanBossPer100);
      clan.xp += xp;
      clan.members[me].xp = (clan.members[me].xp || 0) + xp;
      clan.members[me].week.xp += xp;
      pct = Math.floor(100 * (clan.boss.max - clan.boss.hp) / clan.boss.max);
      clan.mission.progress.bossPct = Math.max(clan.mission.progress.bossPct || 0, pct);
      if (!clan.mission.contributors.includes(me)) clan.mission.contributors.push(me);
      done = clan.boss.done;
    });
    if (res.error === "not_in_clan") applied = 0;
    else if (res.error) return fail(res.error);
    else await writeDirectory(deps, res.clan);
  }
  const result = { sid: p.sessionId, units: applied, progressPct: pct, bossDefeated: done, rejected: why };
  await mutateMember(deps, me, (m) => {
    if (m.boss && m.boss.active && m.boss.active.sid === p.sessionId) m.boss.active = null;
    m.boss.done = (Array.isArray(m.boss.done) ? m.boss.done : []).concat([result]).slice(-30);
  });
  if (applied > 0) await creditSeasonXp(deps, me, "cb:" + p.sessionId, Math.min(150, 30 + Math.floor(applied / 10)), now).catch(() => false);
  return why ? fail(why === "session_expired" ? "session_expired" : "invalid_result", { result }) : ok({ result }, "finished");
}

async function bossClaim(deps, me, p) {
  const kind = p.kind === "personal" ? "personal" : "shared";
  const list = CONFIG.boss[kind];
  if (!isInt(p.index, 0, list.length - 1)) return fail("invalid_milestone");
  if (!(await consume(deps, me, "write"))) return fail("rate_limited");
  const clanId = await myClan(deps, me);
  if (!clanId) return fail("not_in_clan");
  let week = 0;
  const res = await mutateClan(deps, clanId, (clan) => {
    const units = clan.boss.contrib[me] || 0;
    if (units <= 0) return { error: "no_contribution" }; // shared rewards only for members who attacked this boss
    const pct = Math.floor(100 * (clan.boss.max - clan.boss.hp) / clan.boss.max);
    const ms = list[p.index];
    if ((kind === "shared" && pct < ms.pct) || (kind === "personal" && units < ms.units)) return { error: "not_reached" };
    const key = me + "|" + kind + ":" + p.index;
    clan.boss.claims = clan.boss.claims || [];
    week = clan.boss.week;
    if (clan.boss.claims.includes(key)) return { skip: true, again: true }; // finish an interrupted claim (see claimMission)
    clan.boss.claims.push(key);
  });
  if (res.error) return fail(res.error);
  const ms = list[p.index];
  const grant = { tx: "cl_" + hash64(me + "|boss|" + week + "|" + kind + "|" + p.index), coins: ms.coins, gems: ms.gems, xp: ms.xp, source: "clanboss:" + kind, at: deps.now() };
  const g = await addGrant(deps, me, grant);
  if (g.error) return fail(g.error);
  if (g.skip) return fail("already_claimed");
  return ok({ grant, pending: g.member ? g.member.pending : [] }, "claimed");
}

async function ack(deps, me, p) {
  const txs = Array.isArray(p.txIds) ? p.txIds.filter((x) => typeof x === "string" && TX_ID.test(x)) : [];
  if (txs.length === 0) return fail("invalid_transaction");
  if (!(await consume(deps, me, "write"))) return fail("rate_limited");
  const res = await mutateMember(deps, me, (m) => {
    const before = m.pending.length;
    m.pending = m.pending.filter((g) => !txs.includes(g.tx));
    if (m.pending.length === before) return { skip: true };
  });
  return res.error ? fail(res.error) : ok({ acknowledged: res.skip ? 0 : txs.length });
}

// ---------------------------------------------------------------- rankings (indexed directory, real clans only)

async function rankings(deps, me, p) {
  const kind = p.kind === "weekly" ? "weekly" : "level";
  const offset = p.offset === undefined ? 0 : p.offset;
  if (!isInt(offset, 0, CONFIG.maxOffset)) return fail("invalid_query");
  if (!(await consume(deps, me, "read"))) return fail("rate_limited");
  const now = deps.now();
  const w = weekIndex(now);
  const fields = kind === "weekly" ? [{ key: KEY.dirWk, op: "GE", value: w * 10000000 + 1, asc: false }] : [{ key: KEY.dirXp, op: "GE", value: 1, asc: false }];
  const found = await deps.query(fields, [KEY.dir, KEY.dirXp, KEY.dirWk], CONFIG.pageSize + 1, offset);
  const rows = found.slice(0, CONFIG.pageSize).filter((r) => isObj(r.values[KEY.dir])).map((r, i) => {
    const d = r.values[KEY.dir];
    const score = kind === "weekly" ? (r.values[KEY.dirWk] || 0) - w * 10000000 : r.values[KEY.dirXp] || 0;
    return { rank: offset + i + 1, clanId: d.clanId, name: d.name, tag: d.tag, emblem: d.emblem, level: d.level, members: d.members, score };
  });
  const myId = await myClan(deps, me);
  return ok({ kind, rows, nextOffset: found.length > CONFIG.pageSize && offset + CONFIG.pageSize <= CONFIG.maxOffset ? offset + CONFIG.pageSize : -1,
    myClanId: myId, resetsAt: kind === "weekly" ? weekStart(w + 1) : 0, serverNow: now });
}

/** Account deletion: leaves the clan (leader -> successor / disband), removes invitations, membership, directory and limits. */
async function erase(deps, me, p) {
  if (p.confirm !== "DELETE") return fail("confirmation_required");
  const m = memberOf(((await deps.getPlayer(me, [KEY.member]))[KEY.member] || {}).value);
  if (m.clanId) {
    const res = await removeFromClan(deps, m.clanId, me, "self");
    if (res.error && res.error !== "clan_not_found") return fail(res.error);
  }
  for (const k of [KEY.member, KEY.inv, KEY.limits]) await deps.deletePlayer(me, k);
  await clearDirectory(deps, me);
  return ok({ erased: true });
}

/*SEASON_XP_BEGIN - identical in galactic_events.js, galactic_clans.js and galactic_arena.js (a node test compares the three copies)*/
const SEASON_XP = {
  enabled: true,
  key: "season_xp",
  maxXp: 200000,
  maxPerCredit: 2000,
  keepSeasons: 6,
  seasons: [
    { id: "s1_uprising", name: "SEASON 1: ALIEN UPRISING", startsAt: "2026-11-26T00:00:00Z", endsAt: "2027-01-07T00:00:00Z", claimDays: 7 },
    { id: "s2_frontier", name: "SEASON 2: FROZEN FRONTIER", startsAt: "2027-01-07T00:00:00Z", endsAt: "2027-02-18T00:00:00Z", claimDays: 7 },
  ],
};

/** The season containing nowMs (server time), or null between seasons. */
function seasonAt(nowMs) {
  return SEASON_XP.seasons.find((s) => nowMs >= Date.parse(s.startsAt) && nowMs < Date.parse(s.endsAt)) || null;
}

/** Season XP once per source id (e.g. "ev:<session>"), compare-and-swap on the caller's protected season_xp item. Best effort: the
 * caller's main write already happened; a failure here never fails the caller (a later credit of the same id is still possible). */
async function creditSeasonXp(deps, me, id, amount, nowMs) {
  const season = SEASON_XP.enabled && amount > 0 && typeof id === "string" && id.length <= 80 ? seasonAt(nowMs) : null;
  if (!season) return false;
  for (let i = 0; i < 4; i++) {
    const item = (await deps.getPlayer(me, [SEASON_XP.key]))[SEASON_XP.key];
    const st = item && item.value && item.value.v === 1 && item.value.seasons && typeof item.value.seasons === "object" ? item.value : { v: 1, seasons: {} };
    const s = st.seasons[season.id] && Array.isArray(st.seasons[season.id].seen) ? st.seasons[season.id] : (st.seasons[season.id] = { xp: 0, seen: [], claimed: [], since: nowMs });
    if (s.seen.includes(id)) return false;
    s.xp = Math.min(SEASON_XP.maxXp, (Number.isInteger(s.xp) ? s.xp : 0) + Math.min(Math.floor(amount), SEASON_XP.maxPerCredit));
    s.seen.push(id);
    if (s.seen.length > 400) s.seen = s.seen.slice(-400);
    const ids = Object.keys(st.seasons);
    if (ids.length > SEASON_XP.keepSeasons) for (const old of ids.sort((a, b) => (st.seasons[a].since || 0) - (st.seasons[b].since || 0)).slice(0, ids.length - SEASON_XP.keepSeasons)) delete st.seasons[old];
    try {
      await deps.setPlayer(me, [item ? { key: SEASON_XP.key, value: st, writeLock: item.writeLock } : { key: SEASON_XP.key, value: st }]);
      return true;
    } catch (e) {
      const code = e && e.response ? e.response.status : 0;
      if (code !== 409 && code !== 404) throw e;
    }
  }
  return false;
}
/*SEASON_XP_END*/

function configView() {
  return { maxMembers: CONFIG.maxMembers, emblems: CONFIG.emblems, descriptions: CONFIG.descriptions, announcements: CONFIG.announcements, policies: CONFIG.policies,
    levels: CONFIG.levels, createCost: CONFIG.createCost, shopEnabled: CONFIG.shopEnabled, bossAttemptsPerDay: CONFIG.boss.attemptsPerDay, nameMin: CONFIG.nameMin, nameMax: CONFIG.nameMax };
}

module.exports = async ({ params, context, logger }) => {
  if (!context.playerId) return fail("unauthenticated");
  if (!CONFIG.enabledEnvironments.includes(context.environmentName)) return { status: "disabled", reason: "environment_not_enabled", dataJson: "{}" };
  const raw = params && typeof params.payloadJson === "string" ? params.payloadJson : "";
  if (raw.length > 2048) return fail("payload_too_large");
  let p;
  try { p = raw ? JSON.parse(raw) : {}; } catch (e) { return fail("bad_payload"); }
  if (!isObj(p)) return fail("bad_payload");
  const deps = module.exports._deps || createDeps(context);
  const me = context.playerId;
  try {
    switch (params.action) {
      case "config": return ok(configView());
      case "mine": return await mine(deps, me);
      case "create": return await create(deps, me, p);
      case "search": return await search(deps, me, p);
      case "profile": return await profile(deps, me, p);
      case "join": return await join(deps, me, p);
      case "apply": return await apply(deps, me, p);
      case "cancel_apply": return await cancelApply(deps, me, p);
      case "accept": return await decide(deps, me, p, true);
      case "decline": return await decide(deps, me, p, false);
      case "invite": return await invite(deps, me, p);
      case "accept_invite": return await answerInvite(deps, me, p, true);
      case "decline_invite": return await answerInvite(deps, me, p, false);
      case "leave": return await leave(deps, me);
      case "remove": return await manage(deps, me, p, "remove");
      case "promote": return await manage(deps, me, p, "promote");
      case "demote": return await manage(deps, me, p, "demote");
      case "transfer": return await manage(deps, me, p, "transfer");
      case "settings": return await settings(deps, me, p);
      case "disband": return await disband(deps, me, p);
      case "contribute": return await contribute(deps, me, p);
      case "claim_mission": return await claimMission(deps, me, p);
      case "boss_start": return await bossStart(deps, me);
      case "boss_finish": return await bossFinish(deps, me, p);
      case "boss_claim": return await bossClaim(deps, me, p);
      case "ack": return await ack(deps, me, p);
      case "rankings": return await rankings(deps, me, p);
      case "shop": return fail("shop_disabled");
      case "erase": return await erase(deps, me, p);
      default: return fail("unknown_action");
    }
  } catch (err) {
    const status = statusOf(err);
    logger.error("galactic_clans " + params.action + " failed: " + (status || (err && err.name) || "error"));
    return { status: "error", reason: status === 429 ? "rate_limited" : "service_unavailable", dataJson: "{}" };
  }
};

module.exports.params = { action: { type: "String", required: true }, payloadJson: { type: "String", required: false } };
module.exports._internal = { CONFIG, KEY, fold, cleanName, cleanTag, levelOf, permission, successorOf, rollWeek, winningClaim, refOf, hash64, weekIndex };
module.exports._deps = null;
