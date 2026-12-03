/*
 * galactic_arena - ASYNCHRONOUS PVP ARENA, SEASONS and BATTLE PASS (Phase 5).
 *
 * PvP model : score-attack against a defender's SNAPSHOT (arena map + up to 5 tower types at their levels + the defender's recorded arena
 *             score). The challenger plays that map with the defender's lineup on the normal engine and wins by beating the score.
 *             The opponent never needs to be online. Combat is client-authoritative: results are plausibility-checked against the
 *             server clock only -> RANKED rating and PvP rewards are OFF (CONFIG.rankedEnabled = false); practice and Friends Challenge
 *             are unranked and pay no currency (no win trading / farming possible).
 * Season    : CONFIG season list (server time), Season XP in the protected item season_xp (shared helper, server-known sources credited by
 *             galactic_events / galactic_clans / this module; client-reported sources capped per UTC day), Battle Pass free track
 *             claims as pending grants (device ledger apply + ack). Premium track + purchase verification: foundation only, OFF.
 * Storage   : PROTECTED player items pvp_def, pvp_rating (indexed number, matchmaking), pvp_state, season_xp, bp_state, entitlements
 *             (written by nobody yet: reserved for server-verified purchases), arena_limits.
 * Params    : action (STRING), payloadJson (STRING). Answer: { status, reason, dataJson }.
 */
const CONFIG = {
  enabledEnvironments: ["development"],
  rankedEnabled: false, // client-authoritative combat: no rating changes until stronger validation exists (owner decision)
  premiumEnabled: false, // no IAP SDK / no verification backend in this project yet
  arena: {
    modeId: "arena_pvp", kind: 9, maps: ["level_02", "level_03"], maxTowers: 5, maxLevel: 10, attemptsPerDay: 5, friendChallengesPerDay: 10,
    maxMinutes: 20, minSeconds: 30, targetWaves: 20, minTarget: 4000, sessionGraceMs: 120000, historySize: 20,
    towers: ["tower_blaster", "tower_mortar", "tower_frost", "tower_cryo", "tower_gatling", "tower_arc_tesla", "tower_storm_coil",
      "tower_plasma_reactor", "tower_quantum_missile", "tower_singularity", "tower_bloom", "tower_pumpkin", "tower_omega"],
    ai: [{ name: "AI DRONE MK-I", map: "level_02", towers: [["tower_blaster", 2], ["tower_frost", 1]], target: 4000 },
      { name: "AI DRONE MK-II", map: "level_03", towers: [["tower_blaster", 3], ["tower_mortar", 2], ["tower_frost", 2]], target: 7000 },
      { name: "AI DRONE MK-III", map: "level_03", towers: [["tower_blaster", 4], ["tower_mortar", 3], ["tower_frost", 3]], target: 11000 }],
  },
  rating: { initial: 1000, k: 32, min: 0, max: 5000, window: 300,
    divisions: [{ id: "recruit", name: "RECRUIT", min: 0 }, { id: "scout", name: "SPACE SCOUT", min: 1100 }, { id: "commander", name: "ALIEN COMMANDER", min: 1300 },
      { id: "elite", name: "GALAXY ELITE", min: 1600 }, { id: "legend", name: "COSMIC LEGEND", min: 2000 }] },
  battlePass: { tiers: 30, firstTierXp: 300, stepXp: 50 },
  clientXp: { campaign_win: { xp: 80, perDay: 10 }, daily_mission: { xp: 30, perDay: 12 }, weekly_mission: { xp: 120, perDay: 6 } },
  limits: { read: { n: 60, ms: 60000 }, write: { n: 30, ms: 60000 } },
  maxPending: 30,
};

const KEY = { def: "pvp_def", rating: "pvp_rating", state: "pvp_state", bp: "bp_state", ent: "entitlements", limits: "arena_limits", profile: "soc_profile" };
const SESSION_ID = /^a[0-9a-f]{15}$/;
const TX_ID = /^bp_[0-9a-f]{16}$/;
const TOKEN = /^(o|ai)[0-9a-f]{12}$/;
const DAY_MS = 86400000;
const isInt = (v, lo, hi) => Number.isInteger(v) && v >= lo && v <= hi;
const isObj = (v) => !!v && typeof v === "object" && !Array.isArray(v);
const dayKey = (ms) => new Date(ms).toISOString().slice(0, 10);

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

/** Elo with bounds; deterministic. Only applied when CONFIG.rankedEnabled. */
function eloDelta(own, opp, won) {
  const expected = 1 / (1 + Math.pow(10, (opp - own) / 400));
  return Math.round(CONFIG.rating.k * ((won ? 1 : 0) - expected));
}

function divisionOf(rating) {
  let d = CONFIG.rating.divisions[0];
  for (const x of CONFIG.rating.divisions) if (rating >= x.min) d = x;
  return d;
}

function tierXp(tier) {
  // XP needed to REACH tier (1-based): sum of firstTierXp + stepXp * (k-1)
  let total = 0;
  for (let k = 1; k <= tier; k++) total += CONFIG.battlePass.firstTierXp + CONFIG.battlePass.stepXp * (k - 1);
  return total;
}

function tierOf(xp) {
  let t = 0;
  while (t < CONFIG.battlePass.tiers && xp >= tierXp(t + 1)) t++;
  return t;
}

/** Free + premium reward of a tier (deterministic table: coins every tier, gems every 5th, XP on even tiers). */
function tierReward(tier, track) {
  if (track === "premium") return { coins: 200 + tier * 20, gems: tier % 3 === 0 ? 10 : 0, xp: 100 };
  return { coins: 100 + tier * 15, gems: tier % 5 === 0 ? 10 : 0, xp: tier % 2 === 0 ? 80 : 0 };
}

function statusOf(err) {
  return err && err.response && err.response.status ? err.response.status : 0;
}

function createDeps(context) {
  const { DataApi } = require("@unity-services/cloud-save-1.4");
  const axios = require("axios");
  const cs = new DataApi(context);
  const project = context.projectId;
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
    async relationships(ownerId) {
      const res = await axios({ method: "GET", url: "https://social.services.api.unity.com/v1/relationships?limit=50&withPresence=false&withProfile=false", timeout: 6000,
        validateStatus: () => true, headers: { Authorization: "Bearer " + context.serviceToken, "impersonated-user-id": ownerId } });
      if (res.status !== 200 || !Array.isArray(res.data)) throw { response: { status: res.status } };
      return res.data;
    },
  };
}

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
    try { await deps.setPlayer(me, [lockItem(KEY.limits, b, item)]); return true; } catch (e) { if (!isConflict(e)) throw e; }
  }
  return false;
}

async function mutate(deps, me, key, init, fn) {
  for (let i = 0; i < 5; i++) {
    const item = (await deps.getPlayer(me, [key]))[key];
    const v = init(item ? JSON.parse(JSON.stringify(item.value)) : null);
    const out = fn(v, deps.now()) || {};
    if (out.error || out.skip) return out;
    try { await deps.setPlayer(me, [lockItem(key, v, item)]); return Object.assign({ value: v }, out); } catch (e) { if (!isConflict(e)) throw e; }
  }
  return { error: "conflict" };
}

function stateOf(raw, nowMs) {
  const s = isObj(raw) && raw.v === 1 ? raw : { v: 1 };
  s.active = isObj(s.active) && SESSION_ID.test(s.active.sid || "") ? s.active : null;
  s.history = Array.isArray(s.history) ? s.history.slice(-CONFIG.arena.historySize) : [];
  s.att = isObj(s.att) && s.att.day === dayKey(nowMs) ? s.att : { day: dayKey(nowMs), n: 0, friends: [] };
  s.offers = isObj(s.offers) ? s.offers : {};
  s.best = isInt(s.best, 0, 10000000) ? s.best : 0;
  s.done = Array.isArray(s.done) ? s.done.slice(-40) : [];
  s.rating = isInt(s.rating, CONFIG.rating.min, CONFIG.rating.max) ? s.rating : CONFIG.rating.initial;
  s.season = typeof s.season === "string" ? s.season : "";
  return s;
}

function bpOf(raw) {
  const b = isObj(raw) && raw.v === 1 ? raw : { v: 1 };
  b.claimed = isObj(b.claimed) ? b.claimed : {};
  b.pending = Array.isArray(b.pending) ? b.pending.filter((g) => isObj(g) && TX_ID.test(g.tx || "")) : [];
  b.sources = isObj(b.sources) ? b.sources : {};
  return b;
}

/** Defense snapshot validation: approved map + tower ids, unique towers, level bounds. Ownership / levels are client-reported (range checked). */
function parseDefense(p) {
  if (!CONFIG.arena.maps.includes(p.map) || !Array.isArray(p.towers) || p.towers.length < 1 || p.towers.length > CONFIG.arena.maxTowers) return null;
  const seen = new Set();
  const towers = [];
  for (const t of p.towers) {
    if (!isObj(t) || !CONFIG.arena.towers.includes(t.id) || !isInt(t.lvl, 1, CONFIG.arena.maxLevel) || seen.has(t.id)) return null;
    seen.add(t.id);
    towers.push({ id: t.id, lvl: t.lvl });
  }
  return { map: p.map, towers };
}

const seasonState = (season, nowMs) => {
  if (!season) return "disabled";
  const start = Date.parse(season.startsAt), end = Date.parse(season.endsAt);
  if (nowMs < start) return "upcoming";
  if (nowMs < end) return "active";
  if (nowMs < end + season.claimDays * DAY_MS) return "claimable";
  return "archived";
};

// ---------------------------------------------------------------- arena

async function defenseGet(deps, me) {
  if (!(await consume(deps, me, "read"))) return fail("rate_limited");
  const now = deps.now();
  const got = await deps.getPlayer(me, [KEY.def, KEY.state]);
  const s = stateOf(got[KEY.state] ? got[KEY.state].value : null, now);
  const def = got[KEY.def] ? got[KEY.def].value : null;
  return ok({ hasDefense: !!def, defense: def || { map: "", towers: [], target: 0 }, rating: s.rating, division: divisionOf(s.rating), best: s.best,
    attemptsLeft: Math.max(0, CONFIG.arena.attemptsPerDay - s.att.n), attemptsPerDay: CONFIG.arena.attemptsPerDay, rankedEnabled: CONFIG.rankedEnabled,
    history: s.history.slice().reverse(), serverNow: now, approvedTowers: CONFIG.arena.towers, maps: CONFIG.arena.maps, maxTowers: CONFIG.arena.maxTowers });
}

async function defenseSave(deps, me, p) {
  const d = parseDefense(p);
  if (!d) return fail("invalid_defense");
  if (!(await consume(deps, me, "write"))) return fail("rate_limited");
  const now = deps.now();
  const got = await deps.getPlayer(me, [KEY.def, KEY.state, KEY.rating]);
  const s = stateOf(got[KEY.state] ? got[KEY.state].value : null, now);
  const def = { v: 1, id: "d" + hash64(me + "|" + now).slice(0, 11), map: d.map, towers: d.towers, target: Math.max(CONFIG.arena.minTarget, s.best), updatedAt: now };
  const items = [lockItem(KEY.def, def, got[KEY.def])];
  if (!got[KEY.rating]) items.push({ key: KEY.rating, value: s.rating });
  await deps.setPlayer(me, items);
  return ok({ hasDefense: true, defense: def }, "saved");
}

async function opponents(deps, me) {
  if (!(await consume(deps, me, "read"))) return fail("rate_limited");
  const now = deps.now();
  const got = await deps.getPlayer(me, [KEY.state, KEY.def]);
  const s = stateOf(got[KEY.state] ? got[KEY.state].value : null, now);
  const r = s.rating;
  const offset = (Math.floor(now / 3600000) % 5) * 10; // rotates hourly through the bracket, bounded
  let rows = await deps.query([{ key: KEY.rating, op: "GE", value: r - CONFIG.rating.window, asc: true }, { key: KEY.rating, op: "LT", value: r + CONFIG.rating.window, asc: true }],
    [KEY.def, KEY.profile, KEY.rating], 21, offset);
  if (rows.length < 3 && offset > 0) rows = rows.concat(await deps.query([{ key: KEY.rating, op: "GE", value: r - CONFIG.rating.window, asc: true },
    { key: KEY.rating, op: "LT", value: r + CONFIG.rating.window, asc: true }], [KEY.def, KEY.profile, KEY.rating], 21, 0));
  let blocks = new Set();
  try {
    const rel = await deps.relationships(me);
    blocks = new Set(rel.filter((x) => x.type === "BLOCK").flatMap((x) => (x.members || []).map((m) => m.id)));
  } catch (e) { /* no block info: blocked players may appear; they never see the caller's data beyond the public card */ }
  const recent = new Set(s.history.slice(-5).map((h) => h.opp));
  const seen = new Set();
  const cards = [];
  s.offers = {};
  for (const row of rows) {
    if (row.id === me || seen.has(row.id) || blocks.has(row.id) || recent.has(row.id)) continue;
    const def = row.values[KEY.def];
    const prof = row.values[KEY.profile];
    if (!isObj(def) || !CONFIG.arena.maps.includes(def.map) || !Array.isArray(def.towers)) continue;
    if (isObj(prof) && prof.privacy && prof.privacy.visibility === "nobody") continue;
    seen.add(row.id);
    const token = "o" + hash64(me + "|" + row.id + "|" + dayKey(now)).slice(0, 12);
    s.offers[token] = row.id;
    const rating = isInt(row.values[KEY.rating], 0, 5000) ? row.values[KEY.rating] : CONFIG.rating.initial;
    cards.push({ token, ai: false, name: isObj(prof) && typeof prof.displayName === "string" ? prof.displayName : "Commander", avatarId: isObj(prof) && isInt(prof.avatarId, 0, 1000) ? prof.avatarId : 0,
      frame: isObj(prof) && typeof prof.frame === "string" ? prof.frame : "f_basic", title: isObj(prof) && typeof prof.title === "string" ? prof.title : "",
      level: isObj(prof) && isInt(prof.level, 1, 500) ? prof.level : 1, rating, division: divisionOf(rating).name, map: def.map, towers: def.towers, target: def.target || CONFIG.arena.minTarget });
    if (cards.length >= 5) break;
  }
  // honest fallback: explicitly labelled AI practice opponents, never presented as players
  const ai = CONFIG.arena.ai.map((a, i) => ({ token: "ai" + hash64("ai|" + i).slice(0, 12), ai: true, name: a.name, avatarId: 0, frame: "f_basic", title: "", level: 1, rating: 0,
    division: "AI PRACTICE", map: a.map, towers: a.towers.map(([id, lvl]) => ({ id, lvl })), target: a.target }));
  await mutate(deps, me, KEY.state, (v) => stateOf(v, now), (st) => { st.offers = s.offers; });
  return ok({ opponents: cards, ai, rankedEnabled: CONFIG.rankedEnabled, insufficient: cards.length === 0, serverNow: now });
}

async function start(deps, me, p) {
  if (!(await consume(deps, me, "write"))) return fail("rate_limited");
  const now = deps.now();
  let snapshot = null, oppId = "", kind = "practice";
  if (typeof p.friendId === "string" && /^[A-Za-z0-9_-]{8,64}$/.test(p.friendId)) {
    let friends = false;
    try {
      const rel = await deps.relationships(me);
      friends = rel.some((x) => x.type === "FRIEND" && (x.members || []).some((m) => m.id === p.friendId));
    } catch (e) { return fail("service_unavailable"); }
    if (!friends) return fail("not_friends");
    const def = (await deps.getPlayer(p.friendId, [KEY.def]))[KEY.def];
    if (!def || !isObj(def.value)) return fail("no_defense");
    snapshot = def.value; oppId = p.friendId; kind = "friend";
  } else if (typeof p.token === "string" && TOKEN.test(p.token)) {
    if (p.token.startsWith("ai")) {
      const i = CONFIG.arena.ai.findIndex((_, k) => "ai" + hash64("ai|" + k).slice(0, 12) === p.token);
      if (i < 0) return fail("opponent_not_found");
      const a = CONFIG.arena.ai[i];
      snapshot = { map: a.map, towers: a.towers.map(([id, lvl]) => ({ id, lvl })), target: a.target, id: "ai" + i }; oppId = "ai:" + i; kind = "ai";
    } else {
      const st = (await deps.getPlayer(me, [KEY.state]))[KEY.state];
      const offers = st && isObj(st.value) && isObj(st.value.offers) ? st.value.offers : {};
      oppId = offers[p.token] || "";
      if (!oppId) return fail("opponent_not_found");
      const def = (await deps.getPlayer(oppId, [KEY.def]))[KEY.def];
      if (!def || !isObj(def.value)) return fail("no_defense");
      snapshot = def.value;
    }
  } else return fail("bad_payload");
  const ranked = CONFIG.rankedEnabled && kind === "practice";
  const sid = "a" + hash64(me + "|" + now + "|" + deps.random()).slice(0, 15);
  const res = await mutate(deps, me, KEY.state, (v) => stateOf(v, now), (s) => {
    if (kind === "friend") {
      if (s.att.friends.length >= CONFIG.arena.friendChallengesPerDay) return { error: "no_attempts" };
      s.att.friends.push(oppId.slice(0, 6));
    } else if (kind !== "ai") {
      if (s.att.n >= CONFIG.arena.attemptsPerDay) return { error: "no_attempts" };
      s.att.n += 1;
    }
    if (s.active) s.done.push({ sid: s.active.sid, r: "replaced" });
    s.active = { sid, opp: oppId, kind, ranked, at: now, exp: now + CONFIG.arena.maxMinutes * 60000 + CONFIG.arena.sessionGraceMs, target: Math.max(1, snapshot.target || CONFIG.arena.minTarget),
      map: snapshot.map, towers: snapshot.towers, oppRating: 0, season: (seasonAt(now) || {}).id || "" };
  });
  if (res.error) return fail(res.error);
  const a = res.value.active;
  return ok({ ticket: { sessionId: sid, modeId: CONFIG.arena.modeId, kind: CONFIG.arena.kind, startedAt: now, expiresAt: a.exp, seed: parseInt(hash64(sid).slice(0, 7), 16),
    difficulty: "normal", timeLimitSec: 0, targetWaves: CONFIG.arena.targetWaves, energyCost: 0, map: a.map, towers: a.towers, target: a.target, ranked: a.ranked, opponentKind: kind },
    serverNow: now }, "started");
}

async function finish(deps, me, p) {
  if (typeof p.sessionId !== "string" || !SESSION_ID.test(p.sessionId)) return fail("bad_payload");
  if (!["victory", "defeat", "timeout"].includes(p.outcome) || !isInt(p.waves, 0, 100) || !isInt(p.kills, 0, 100000) || !isInt(p.seconds, 0, 6000) || !isInt(p.baseHpPct, 0, 100)) return fail("bad_payload");
  if (!(await consume(deps, me, "write"))) return fail("rate_limited");
  const now = deps.now();
  let result = null, why = "";
  const res = await mutate(deps, me, KEY.state, (v) => stateOf(v, now), (s) => {
    const prior = s.done.find((d) => d.sid === p.sessionId && d.result);
    if (prior) { result = prior.result; return { skip: true }; }
    const a = s.active;
    if (!a || a.sid !== p.sessionId) return { error: "session_not_found" };
    const elapsed = (now - a.at) / 1000;
    if (now > a.exp) why = "session_expired";
    else if (p.seconds > elapsed * MAX_GAME_SPEED + 20) why = "seconds_exceed_server_clock"; // game time: x2 is a player choice
    else if (p.outcome === "victory" && elapsed < CONFIG.arena.minSeconds) why = "too_fast";
    else if (p.waves > CONFIG.arena.targetWaves || p.waves > Math.floor(elapsed * MAX_GAME_SPEED / 6) + 1) why = "waves_too_fast";
    else if (p.kills > Math.floor(elapsed * 4) + 30) why = "kills_too_fast";
    const victory = p.outcome === "victory";
    const score = why ? 0 : Math.max(0, Math.min(10000000, victory ? 5000 + p.baseHpPct * 20 + p.kills * 5 : p.waves * 300 + p.kills * 5));
    const won = !why && score > a.target;
    let delta = 0;
    if (a.ranked && !why) {
      delta = eloDelta(s.rating, a.oppRating || s.rating, won);
      s.rating = Math.max(CONFIG.rating.min, Math.min(CONFIG.rating.max, s.rating + delta));
    }
    if (!why && a.kind === "practice") s.best = Math.max(s.best, score); // only real-player practice scores become a defense target
    result = { sid: a.sid, kind: a.kind, score, target: a.target, won, ratingDelta: delta, rating: s.rating, division: divisionOf(s.rating).name, rejected: why, at: now };
    s.history.push({ at: now, kind: a.kind, score, target: a.target, won, delta, opp: a.opp.slice(0, 6) === "ai:" ? a.opp : a.opp.slice(0, 6) });
    s.done.push({ sid: a.sid, result });
    s.active = null;
  });
  if (res.error) return fail(res.error);
  if (result && !result.rejected && !res.skip) {
    const got = await deps.getPlayer(me, [KEY.def, KEY.rating]);
    if (got[KEY.def] && isObj(got[KEY.def].value)) {
      const def = got[KEY.def].value;
      def.target = Math.max(CONFIG.arena.minTarget, res.value.best);
      try { await deps.setPlayer(me, [lockItem(KEY.def, def, got[KEY.def]), { key: KEY.rating, value: res.value.rating }]); } catch (e) { /* target refresh is best effort */ }
    }
    if (result.kind !== "friend") await creditSeasonXp(deps, me, "pvp:" + result.sid, result.won ? 60 : 25, now).catch(() => false);
  }
  return result && result.rejected ? fail(result.rejected === "session_expired" ? "session_expired" : "invalid_result", { result }) : ok({ result }, res.skip ? "already_finished" : "finished");
}

async function rankings(deps, me) {
  if (!(await consume(deps, me, "read"))) return fail("rate_limited");
  if (!CONFIG.rankedEnabled) return ok({ rankedEnabled: false, rows: [] }, "ranked_disabled");
  const rows = await deps.query([{ key: KEY.rating, op: "GE", value: CONFIG.rating.initial + 1, asc: false }], [KEY.rating, KEY.profile], 20, 0);
  return ok({ rankedEnabled: true, rows: rows.map((r, i) => ({ rank: i + 1, name: isObj(r.values[KEY.profile]) ? r.values[KEY.profile].displayName : "Commander", rating: r.values[KEY.rating],
    division: divisionOf(r.values[KEY.rating]).name, self: r.id === me })) });
}

// ---------------------------------------------------------------- season + battle pass

async function season(deps, me) {
  if (!(await consume(deps, me, "read"))) return fail("rate_limited");
  const now = deps.now();
  const got = await deps.getPlayer(me, [SEASON_XP.key, KEY.bp, KEY.ent]);
  const xpState = got[SEASON_XP.key] && isObj(got[SEASON_XP.key].value) && isObj(got[SEASON_XP.key].value.seasons) ? got[SEASON_XP.key].value.seasons : {};
  const bp = bpOf(got[KEY.bp] ? got[KEY.bp].value : null);
  const ent = got[KEY.ent] && isObj(got[KEY.ent].value) ? got[KEY.ent].value : {};
  const seasons = SEASON_XP.seasons.map((s) => {
    const xp = xpState[s.id] && isInt(xpState[s.id].xp, 0, SEASON_XP.maxXp) ? xpState[s.id].xp : 0;
    const claimed = Array.isArray(bp.claimed[s.id]) ? bp.claimed[s.id] : [];
    const premiumOwned = CONFIG.premiumEnabled && Array.isArray(ent.seasonPasses) && ent.seasonPasses.includes(s.id);
    return { id: s.id, name: s.name, startsAt: Date.parse(s.startsAt), endsAt: Date.parse(s.endsAt), claimDeadline: Date.parse(s.endsAt) + s.claimDays * DAY_MS,
      state: seasonState(s, now), xp, tier: tierOf(xp), tiers: CONFIG.battlePass.tiers, nextTierXp: tierXp(Math.min(CONFIG.battlePass.tiers, tierOf(xp) + 1)),
      tierStartXp: tierXp(tierOf(xp)), premiumEnabled: CONFIG.premiumEnabled, premiumOwned,
      track: Array.from({ length: CONFIG.battlePass.tiers }, (_, i) => ({ tier: i + 1, xp: tierXp(i + 1), free: tierReward(i + 1, "free"), premium: tierReward(i + 1, "premium"),
        freeClaimed: claimed.includes((i + 1) + ":free"), premiumClaimed: claimed.includes((i + 1) + ":premium") })) };
  }).filter((s) => s.state !== "archived" || (xpState[s.id] && xpState[s.id].xp > 0));
  return ok({ seasons, pending: bp.pending, sources: Object.keys(CONFIG.clientXp), serverNow: now });
}

/** Client-reported Season XP sources (campaign wins, mission claims): each reference once, capped per UTC day. NOT verified beyond that. */
async function seasonXp(deps, me, p) {
  const rule = CONFIG.clientXp[p.source];
  if (!rule || typeof p.ref !== "string" || p.ref.length < 4 || p.ref.length > 60 || !/^[A-Za-z0-9_:@.-]+$/.test(p.ref)) return fail("bad_payload");
  if (!(await consume(deps, me, "write"))) return fail("rate_limited");
  const now = deps.now();
  const day = dayKey(now);
  const cap = await mutate(deps, me, KEY.bp, bpOf, (b) => {
    const c = isObj(b.sources[p.source]) && b.sources[p.source].day === day ? b.sources[p.source] : { day, n: 0 };
    if (c.n >= rule.perDay) return { error: "daily_cap" };
    c.n += 1;
    b.sources[p.source] = c;
  });
  if (cap.error) return fail(cap.error);
  const added = await creditSeasonXp(deps, me, p.source + ":" + p.ref, rule.xp, now);
  return ok({ added: added ? rule.xp : 0 }, added ? "credited" : "already_counted");
}

async function claimTiers(deps, me, p) {
  const now = deps.now();
  const season = SEASON_XP.seasons.find((s) => s.id === p.seasonId);
  if (!season) return fail("season_not_found");
  const st = seasonState(season, now);
  if (st !== "active" && st !== "claimable") return fail("claim_closed");
  const track = p.track === "premium" ? "premium" : "free";
  if (track === "premium") {
    if (!CONFIG.premiumEnabled) return fail("premium_disabled");
    const ent = (await deps.getPlayer(me, [KEY.ent]))[KEY.ent];
    if (!ent || !isObj(ent.value) || !Array.isArray(ent.value.seasonPasses) || !ent.value.seasonPasses.includes(season.id)) return fail("not_entitled");
  }
  if (!(await consume(deps, me, "write"))) return fail("rate_limited");
  const xpItem = (await deps.getPlayer(me, [SEASON_XP.key]))[SEASON_XP.key];
  const xp = xpItem && isObj(xpItem.value) && isObj(xpItem.value.seasons) && xpItem.value.seasons[season.id] ? xpItem.value.seasons[season.id].xp || 0 : 0;
  const reached = tierOf(xp);
  const wanted = p.all === true ? Array.from({ length: reached }, (_, i) => i + 1) : isInt(p.tier, 1, CONFIG.battlePass.tiers) ? [p.tier] : [];
  if (wanted.length === 0) return fail(p.all ? "nothing_to_claim" : "bad_payload");
  // Server wallet: the Gems of each tier are paid ONCE per tier (wallet tx "bpw:<season>:<track>:<tier>") BEFORE the claim is
  // recorded, so a different grouping of the same tiers (single / all / concurrent) can never pay twice. Only tiers paid
  // here are recorded by this call; a tier that became claimable in between waits for the next claim (partial: true).
  const walletTx = (t) => "bpw:" + season.id + ":" + track + ":" + t;
  const bpItem = (await deps.getPlayer(me, [KEY.bp]))[KEY.bp];
  const pre = bpOf(bpItem ? JSON.parse(JSON.stringify(bpItem.value)) : null);
  const preClaimed = Array.isArray(pre.claimed[season.id]) ? pre.claimed[season.id] : [];
  const preTodo = wanted.filter((t) => t <= reached && !preClaimed.includes(t + ":" + track));
  const paid = await payWallet(deps, me, preTodo.map((t) => ({ tx: walletTx(t), gems: tierReward(t, track).gems })), "pass:" + season.id); // throws = transient
  let grant = null;
  const res = await mutate(deps, me, KEY.bp, bpOf, (b) => {
    const claimed = Array.isArray(b.claimed[season.id]) ? b.claimed[season.id] : [];
    const todo = wanted.filter((t) => t <= reached && !claimed.includes(t + ":" + track) && (!paid || tierReward(t, track).gems === 0 || paid.paid.has(walletTx(t))));
    if (todo.length === 0) return { error: wanted.some((t) => t > reached) ? "tier_locked" : "already_claimed" };
    const total = { coins: 0, gems: 0, xp: 0 };
    for (const t of todo) { const r = tierReward(t, track); total.coins += r.coins; total.gems += r.gems; total.xp += r.xp; claimed.push(t + ":" + track); }
    b.claimed[season.id] = claimed;
    grant = { tx: "bp_" + hash64(me + "|" + season.id + "|" + track + "|" + todo.join(",")), coins: total.coins, gems: total.gems, xp: total.xp, source: "pass:" + season.id, at: now, tiers: todo };
    if (paid && total.gems > 0) grant.wallet = { gems: total.gems, after: paid.after, rev: paid.rev };
    b.pending.push(grant);
    if (b.pending.length > CONFIG.maxPending) b.pending = b.pending.slice(-CONFIG.maxPending);
  });
  if (res.error) return fail(res.error);
  return ok({ grant, pending: res.value.pending, claimedTiers: grant.tiers, partial: grant.tiers.length < wanted.length }, "claimed");
}

async function ack(deps, me, p) {
  const txs = Array.isArray(p.txIds) ? p.txIds.filter((x) => typeof x === "string" && TX_ID.test(x)) : [];
  if (txs.length === 0) return fail("invalid_transaction");
  if (!(await consume(deps, me, "write"))) return fail("rate_limited");
  const res = await mutate(deps, me, KEY.bp, bpOf, (b) => {
    const before = b.pending.length;
    b.pending = b.pending.filter((g) => !txs.includes(g.tx));
    if (b.pending.length === before) return { skip: true };
  });
  return res.error ? fail(res.error) : ok({ acknowledged: res.skip ? 0 : txs.length });
}

/** Premium entitlement verification: NOT CONFIGURED (needs the Google Play Developer API service account + product setup + owner
 * approval). Refuses every request so no client callback can ever grant a paid entitlement. */
async function verifyPurchase() {
  return fail("verification_not_configured");
}

async function erase(deps, me, p) {
  if (p.confirm !== "DELETE") return fail("confirmation_required");
  for (const k of [KEY.def, KEY.rating, KEY.state, KEY.bp, KEY.limits, SEASON_XP.key]) await deps.deletePlayer(me, k);
  return ok({ erased: true }); // entitlements are kept: purchase records may be subject to retention obligations (see runbook)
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

function configView(nowMs) {
  return { rankedEnabled: CONFIG.rankedEnabled, premiumEnabled: CONFIG.premiumEnabled, arena: { modeId: CONFIG.arena.modeId, maps: CONFIG.arena.maps, towers: CONFIG.arena.towers,
    maxTowers: CONFIG.arena.maxTowers, maxLevel: CONFIG.arena.maxLevel, attemptsPerDay: CONFIG.arena.attemptsPerDay }, divisions: CONFIG.rating.divisions,
    battlePassTiers: CONFIG.battlePass.tiers, season: seasonAt(nowMs), serverNow: nowMs };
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
      case "config": return ok(configView(deps.now()));
      case "defense": return await defenseGet(deps, me);
      case "defense_save": return await defenseSave(deps, me, p);
      case "opponents": return await opponents(deps, me);
      case "start": return await start(deps, me, p);
      case "finish": return await finish(deps, me, p);
      case "rankings": return await rankings(deps, me);
      case "season": return await season(deps, me);
      case "season_xp": return await seasonXp(deps, me, p);
      case "pass_claim": return await claimTiers(deps, me, p);
      case "ack": return await ack(deps, me, p);
      case "verify_purchase": return await verifyPurchase();
      case "erase": return await erase(deps, me, p);
      default: return fail("unknown_action");
    }
  } catch (err) {
    const status = statusOf(err);
    logger.error("galactic_arena " + params.action + " failed: " + (status || (err && err.name) || "error"));
    return { status: "error", reason: status === 429 ? "rate_limited" : "service_unavailable", dataJson: "{}" };
  }
};

module.exports.params = { action: { type: "String", required: true }, payloadJson: { type: "String", required: false } };
module.exports._internal = { WALLET, payWallet, CONFIG, KEY, eloDelta, divisionOf, tierXp, tierOf, tierReward, parseDefense, seasonState, hash64 };
module.exports._deps = null;
