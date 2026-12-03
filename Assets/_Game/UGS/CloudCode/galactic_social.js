/*
 * galactic_social - GLOBAL FRIENDS, PLAYER DIRECTORY and PUBLIC PROFILES (Social Phase 1).
 *
 * Identity  : the caller is ALWAYS context.playerId. No parameter can name another caller.
 * Authority : friendships, requests and blocks live in Unity Friends only. This script writes them with the SERVICE token
 *             ("impersonated-user-id"); on an environment where the Access Control statements of
 *             Backend/UGS/AccessControl/social-policy.json are active a player token cannot write relationships at all, so
 *             every rule below (privacy, blocks, limits) cannot be bypassed by calling the Friends API directly.
 *             (Measured 2026-11-25: Friends itself accepts requests to ids that do not exist and to players who blocked
 *             the sender, and keeps FRIEND / FRIEND_REQUEST after a BLOCK - all three are handled here.)
 * Directory : Cloud Save PROTECTED player items (owner can read their own, only the server writes):
 *               soc_profile  the versioned snapshot + owner privacy (never returned raw to anybody else)
 *               soc_name     folded searchable name  (indexed; "" = hidden from search)
 *               soc_handle   lower-case unique handle "name#12345" (indexed; "" = hidden)
 *               soc_limits   rate-limit counters (compare-and-swap with writeLock)
 *             PRIVATE custom items (server only):
 *               soc-config            key "salt"        random secret created by the deploy tool, never sent to clients
 *               soccode-<CODE>        key c_<playerId>  append-only claims of a Friend Code
 *               socblk-<playerId>     key b_<blocker>   derived "who blocked this player" list (search filter only;
 *                                                       sending always checks the target's real BLOCK list)
 * Friend Code: ALN-XXXX-XXXX, HMAC-SHA256(salt, playerId:attempt) in a 30-letter alphabet. The same player always derives the same
 *             code (concurrent creation is idempotent); a collision makes the later claim move to the next attempt. A code
 *             resolves to exactly one player: the earliest claim whose profile really carries that code.
 * Names     : the handle is read from Unity Player Names on the server (no impersonation). An accented display name is
 *             accepted only when it folds to that handle ("Trần Nova" -> "TranNova").
 * Stats     : client-reported snapshot, range-checked - NOT cheat-proof (trust: "reported"). Campaign score and rank are
 *             read from the server-checked leaderboard (trust: "verified").
 *
 * Phase 3  : Friend Energy Gifts (gift_inbox / gift_sent, protected), titles + avatar frames + achievement showcase (soc_cosmetics,
 *            equipped items inside soc_profile), Combat Power / Zombie Slayer boards (soc_rank keeps the period bases). Energy
 *            itself lives in the device save: a claim is recorded here first, the device adds it once by transaction id
 *            (idempotent ledger) and acknowledges it; unacknowledged claims are returned by every "gifts" call (recovery).
 *
 * Params : action (STRING), payloadJson (STRING). Answer (strict client class): { status, reason, dataJson }.
 */
const CONFIG = {
  enabledEnvironments: ["development"], // production needs owner approval + a release
  schemaVersion: 1,
  alphabet: "23456789ABCDEFGHJKMNPQRSTVWXYZ",
  codeLength: 8,
  codePrefix: "ALN",
  claimSettleMs: 2200, // claims carry second-resolution server times: wait until every claim of this second is visible
  maxCodeAttempts: 6,
  // Unity Friends service limits, measured on development 2026-11-25 (50 / 10 / 10 / 10). Higher values cannot work.
  maxFriends: 50,
  maxOutgoing: 10,
  maxIncoming: 10,
  maxBlocks: 10,
  pageSize: 20,
  maxOffset: 200, // 10 result pages: no directory scraping
  minName: 3,
  maxQuery: 40,
  maxCards: 20,
  concurrency: 8,
  relationshipPages: 4,
  boardId: "galactic_campaign_alltime",
  social: "https://social.services.api.unity.com/v1",
  limits: {
    search: { n: 30, ms: 60000 },
    searchDay: { n: 600, ms: 86400000 },
    profile: { n: 60, ms: 60000 },
    action: { n: 40, ms: 60000 },
    update: { n: 40, ms: 600000 },
    privacy: { n: 20, ms: 3600000 },
    sendHour: { n: 10, ms: 3600000 },
    sendDay: { n: 30, ms: 86400000 },
    gift: { n: 40, ms: 60000 },
    cosmetic: { n: 30, ms: 60000 },
    rank: { n: 40, ms: 60000 },
  },
  // Friend Energy Gifts - free, server-authoritative; reset 00:00 UTC. configVersion goes into every gift record.
  gifts: { amount: 2, maxSend: 10, maxClaim: 10, maxEnergy: 20, expiresMs: 72 * 3600000, configVersion: 1, maxPending: 100, maxHistory: 30, maxUnacked: 20 },
  showcaseSize: 3,
  // Rankings. Boards are created by the Editor tool (Social 6) on development; a missing board is skipped, never an error.
  boards: {
    power: { alltime: "galactic_power_alltime", weekly: "galactic_power_weekly", monthly: "galactic_power_monthly" },
    zombies: { alltime: "galactic_zombies_alltime", weekly: "galactic_zombies_weekly", monthly: "galactic_zombies_monthly" },
    campaign: { alltime: "galactic_campaign_alltime" }, // read only here: written by submit_campaign_run
  },
  rankPage: 20,
  rankMaxOffset: 200,
  rankRewardsEnabled: false, // period reward settlement for the new boards: OFF until the owner approves rewards
};

const KEY = { profile: "soc_profile", name: "soc_name", handle: "soc_handle", limits: "soc_limits", inbox: "gift_inbox", sent: "gift_sent",
  cosmetics: "soc_cosmetics", rank: "soc_rank" };
const ID_PATTERN = /^[A-Za-z0-9_-]{8,64}$/;
const HANDLE_PATTERN = /^[A-Za-z0-9_.-]{1,50}#[0-9]{3,8}$/;
const RESERVED = ["admin", "moderator", "official", "support", "staff", "developer", "devteam", "gamemaster", "unityteam", "googleplay", "aliendefense", "customerservice", "helpdesk"];
const BLOCKED = ["fuck", "shit", "bitch", "cunt", "dick", "pussy", "nigg", "fag", "nazi", "hitler", "porn", "sex", "whore", "slut", "penis", "vagina", "killyourself", "freegems", "freecoins", "giftcard", "paypal", "telegram", "whatsapp", "discordgg", "http", "www"];

// ---------------------------------------------------------------- pure helpers

/** SHA-256 of a byte array (the Cloud Code runtime has no crypto module). */
function sha256(bytes) {
  const K = sha256.K || (sha256.K = (() => {
    const out = [];
    const isPrime = (n) => { for (let f = 2; f * f <= n; f++) if (n % f === 0) return false; return true; };
    for (let n = 2; out.length < 64; n++) if (isPrime(n)) out.push((Math.pow(n, 1 / 3) * 4294967296) | 0);
    return out;
  })());
  let h = [0x6a09e667, 0xbb67ae85, 0x3c6ef372, 0xa54ff53a, 0x510e527f, 0x9b05688c, 0x1f83d9ab, 0x5be0cd19];
  const l = bytes.length;
  const msg = bytes.slice();
  msg.push(0x80);
  while (msg.length % 64 !== 56) msg.push(0);
  const bits = l * 8;
  for (let i = 7; i >= 0; i--) msg.push(i >= 4 ? Math.floor(bits / 4294967296) >>> ((i - 4) * 8) & 255 : (bits >>> (i * 8)) & 255);
  const w = new Array(64);
  for (let o = 0; o < msg.length; o += 64) {
    for (let i = 0; i < 16; i++) w[i] = (msg[o + i * 4] << 24) | (msg[o + i * 4 + 1] << 16) | (msg[o + i * 4 + 2] << 8) | msg[o + i * 4 + 3];
    for (let i = 16; i < 64; i++) {
      const a = w[i - 15], b = w[i - 2];
      const s0 = ((a >>> 7) | (a << 25)) ^ ((a >>> 18) | (a << 14)) ^ (a >>> 3);
      const s1 = ((b >>> 17) | (b << 15)) ^ ((b >>> 19) | (b << 13)) ^ (b >>> 10);
      w[i] = (w[i - 16] + s0 + w[i - 7] + s1) | 0;
    }
    let [a, b, c, d, e, f, g, hh] = h;
    for (let i = 0; i < 64; i++) {
      const S1 = ((e >>> 6) | (e << 26)) ^ ((e >>> 11) | (e << 21)) ^ ((e >>> 25) | (e << 7));
      const t1 = (hh + S1 + ((e & f) ^ (~e & g)) + K[i] + w[i]) | 0;
      const S0 = ((a >>> 2) | (a << 30)) ^ ((a >>> 13) | (a << 19)) ^ ((a >>> 22) | (a << 10));
      const t2 = (S0 + ((a & b) ^ (a & c) ^ (b & c))) | 0;
      hh = g; g = f; f = e; e = (d + t1) | 0; d = c; c = b; b = a; a = (t1 + t2) | 0;
    }
    h = [h[0] + a, h[1] + b, h[2] + c, h[3] + d, h[4] + e, h[5] + f, h[6] + g, h[7] + hh].map((x) => x | 0);
  }
  const out = [];
  for (const x of h) out.push((x >>> 24) & 255, (x >>> 16) & 255, (x >>> 8) & 255, x & 255);
  return out;
}

const bytesOf = (s) => Array.from(unescape(encodeURIComponent(s)), (c) => c.charCodeAt(0));

function hmac(key, text) {
  let k = bytesOf(key);
  if (k.length > 64) k = sha256(k);
  while (k.length < 64) k.push(0);
  return sha256(k.map((b) => b ^ 0x5c).concat(sha256(k.map((b) => b ^ 0x36).concat(bytesOf(text)))));
}

/** Code body (8 letters) of a player for one attempt: uniform over the alphabet (rejection sampling). */
function deriveCode(salt, playerId, attempt) {
  const n = CONFIG.alphabet.length;
  const ceiling = 256 - (256 % n);
  let body = "";
  for (let block = 0; body.length < CONFIG.codeLength && block < 8; block++) {
    for (const b of hmac(salt, playerId + ":" + attempt + ":" + block)) {
      if (b < ceiling && body.length < CONFIG.codeLength) body += CONFIG.alphabet[b % n];
    }
  }
  return body;
}

const formatCode = (body) => CONFIG.codePrefix + "-" + body.slice(0, 4) + "-" + body.slice(4);

/** "aln-7k9x 2p4q" -> "7K9X2P4Q"; null when it is not a well-formed code. */
function parseCode(raw) {
  if (typeof raw !== "string" || raw.length > 32) return null;
  let s = raw.toUpperCase().replace(/[\s\-_.]/g, "");
  if (s.length === CONFIG.codePrefix.length + CONFIG.codeLength && s.startsWith(CONFIG.codePrefix)) s = s.slice(CONFIG.codePrefix.length);
  else return null;
  for (const c of s) if (!CONFIG.alphabet.includes(c)) return null;
  return s;
}

/** Searchable form: no accents, no spaces, lower case ("Trần  Nova" -> "trannova"). */
function fold(raw) {
  return String(raw || "").replace(/đ/g, "d").replace(/Đ/g, "D").normalize("NFD").replace(/[̀-ͯ]/g, "").toLowerCase().replace(/[^a-z0-9_]/g, "");
}

function isUnsafe(raw) {
  const s = fold(raw).replace(/0/g, "o").replace(/1/g, "i").replace(/3/g, "e").replace(/4/g, "a").replace(/5/g, "s").replace(/7/g, "t").replace(/_/g, "");
  return RESERVED.some((t) => s.includes(t)) || BLOCKED.some((t) => s.includes(t));
}

const baseOf = (handle) => { const i = handle.lastIndexOf("#"); return i > 0 ? handle.slice(0, i) : handle; };

/** Public display name: the client's accented spelling when it folds to the server-read handle, otherwise the handle's base. */
function displayName(handle, wanted) {
  const base = baseOf(handle);
  if (isUnsafe(base)) return "Commander";
  if (typeof wanted !== "string") return base;
  const s = wanted.normalize("NFC").replace(/\s+/g, " ").trim();
  if (s.length < 3 || s.length > 24 || fold(s) !== fold(base) || isUnsafe(s)) return base;
  return /^[\p{L}\p{M}\p{N} _.'-]+$/u.test(s) ? s : base;
}

const isInt = (v, lo, hi) => Number.isInteger(v) && v >= lo && v <= hi;
const STATS = { level: 500, power: 50000000, highestLevel: 500, levelsCompleted: 500, victories: 10000000, zombies: 2000000000, achievements: 100000 };

/** Sanitized snapshot or null. A stat the game cannot source is -1 (shown as unavailable, never as 0). */
function parseSnapshot(raw) {
  if (!raw || typeof raw !== "object" || Array.isArray(raw)) return null;
  const allowed = ["displayName", "avatarId", "session", "seq"].concat(Object.keys(STATS));
  for (const k of Object.keys(raw)) if (!allowed.includes(k)) return null;
  const out = { avatarId: raw.avatarId === undefined ? 0 : raw.avatarId, displayName: raw.displayName };
  if (!isInt(out.avatarId, 0, 1000)) return null;
  if (typeof raw.session !== "string" || !/^[A-Za-z0-9-]{8,40}$/.test(raw.session) || !isInt(raw.seq, 1, 2000000000)) return null;
  if (raw.displayName !== undefined && (typeof raw.displayName !== "string" || raw.displayName.length > 64)) return null;
  out.session = raw.session;
  out.seq = raw.seq;
  for (const k of Object.keys(STATS)) {
    const v = raw[k] === undefined ? -1 : raw[k];
    if (!isInt(v, -1, STATS[k])) return null;
    out[k] = v;
  }
  return out;
}

const DEFAULT_PRIVACY = { requests: "everyone", searchable: true, showOnline: true, visibility: "everyone" };

function parsePrivacy(raw, current) {
  if (!raw || typeof raw !== "object" || Array.isArray(raw)) return null;
  const p = Object.assign({}, DEFAULT_PRIVACY, current || {});
  for (const k of Object.keys(raw)) {
    if (k === "requests" && ["everyone", "nobody"].includes(raw[k])) p.requests = raw[k];
    else if (k === "visibility" && ["everyone", "friends", "private"].includes(raw[k])) p.visibility = raw[k];
    else if ((k === "searchable" || k === "showOnline") && typeof raw[k] === "boolean") p[k] = raw[k];
    else return null;
  }
  return p;
}

/** Relationship sets of `ownerId` from raw Friends pages. FRIEND_REQUEST member role: SOURCE = they asked, otherwise we did. */
function relationSets(raw, ownerId) {
  const sets = { friends: new Map(), incoming: new Map(), outgoing: new Map(), blocks: new Map(), names: new Map() };
  for (const r of raw || []) {
    if (!r || !Array.isArray(r.members)) continue;
    const m = r.members.find((x) => x && typeof x.id === "string" && x.id !== ownerId && ID_PATTERN.test(x.id));
    if (!m) continue;
    if (m.profile && typeof m.profile.name === "string") sets.names.set(m.id, m.profile.name);
    if (r.type === "FRIEND") sets.friends.set(m.id, r.id);
    else if (r.type === "BLOCK") sets.blocks.set(m.id, r.id);
    else if (r.type === "FRIEND_REQUEST") (m.role === "SOURCE" ? sets.incoming : sets.outgoing).set(m.id, r.id);
  }
  return sets;
}

/** Owner-visible relationship state; a player who blocked the caller is never distinguishable here. */
function stateOf(sets, id, me) {
  if (id === me) return "self";
  if (sets.blocks.has(id)) return "blocked";
  if (sets.friends.has(id)) return "friends";
  if (sets.incoming.has(id)) return "incoming";
  if (sets.outgoing.has(id)) return "outgoing";
  return "none";
}

const isRelated = (sets, id) => sets.friends.has(id) || sets.incoming.has(id) || sets.outgoing.has(id) || sets.blocks.has(id);

/** Does the target's privacy let this viewer see the statistics? */
function statsVisible(profile, state) {
  if (state === "self") return true;
  if (state === "blocked") return false;
  const v = (profile.privacy || DEFAULT_PRIVACY).visibility;
  return v === "everyone" || (v === "friends" && state === "friends");
}

/** Allowlisted public card. Nothing else of a stored profile ever leaves the server. */
function cardOf(id, profile, state) {
  const open = statsVisible(profile, state);
  const card = {
    memberId: state === "none" ? "" : id, // the raw Player ID only for people the caller already has a relationship with
    code: formatCode(profile.code), displayName: profile.displayName, handle: profile.displayName === "Commander" ? "" : profile.handle, avatarId: profile.avatarId,
    state, profileAvailable: open, level: -1, power: -1, highestLevel: -1, levelsCompleted: -1, victories: -1, zombies: -1, achievements: -1,
    showOnline: state === "friends" && (profile.privacy || DEFAULT_PRIVACY).showOnline === true,
    // others: only the day, and only with a visible profile (an exact time would be a "last seen")
    updatedAt: state === "self" ? profile.updatedAt || "" : open ? (profile.updatedAt || "").slice(0, 10) : "",
    // cosmetics are public; the showcase follows the statistics visibility
    title: state === "blocked" ? "" : catalogId(profile.title, "title"), frame: state === "blocked" ? "" : catalogId(profile.frame, "frame") || DEFAULT_FRAME,
    showcase: open && Array.isArray(profile.showcase) ? profile.showcase.filter((b) => typeof b === "string" && /^a_[a-z_]+(_[1-4])?$/.test(b)).slice(0, CONFIG.showcaseSize) : [],
  };
  if (open) for (const k of Object.keys(STATS)) card[k] = isInt(profile[k], -1, STATS[k]) ? profile[k] : -1;
  return card;
}

/** The earliest claim wins (server time, then key): every reader of the same list picks the same winner. */
function winningClaim(claims) {
  const valid = (claims || []).filter((c) => c && typeof c.key === "string" && c.key.startsWith("c_"));
  valid.sort((a, b) => (a.created < b.created ? -1 : a.created > b.created ? 1 : a.key < b.key ? -1 : a.key > b.key ? 1 : 0));
  return valid.length ? valid[0].key.slice(2) : null;
}

/** Counters after consuming one unit of each bucket, or null when a bucket is full (nothing is consumed then). */
function consumeBuckets(stored, names, nowMs) {
  const next = Object.assign({}, stored || {});
  for (const name of names) {
    const rule = CONFIG.limits[name];
    const b = next[name];
    const alive = b && isInt(b.n, 0, 1000000) && Number.isFinite(b.s) && nowMs - b.s < rule.ms && b.s <= nowMs + 60000;
    const n = alive ? b.n : 0;
    if (n >= rule.n) return null;
    next[name] = { s: alive ? b.s : nowMs, n: n + 1 };
  }
  return next;
}

function statusOf(err) {
  return err && err.response ? err.response.status : 0;
}

async function mapLimited(items, limit, fn) {
  const out = new Array(items.length);
  let next = 0;
  await Promise.all(Array.from({ length: Math.min(limit, items.length) }, async () => {
    while (next < items.length) {
      const i = next++;
      out[i] = await fn(items[i]);
    }
  }));
  return out;
}

// ---------------------------------------------------------------- services

function createDeps(context) {
  const { DataApi } = require("@unity-services/cloud-save-1.4");
  const { LeaderboardsApi } = require("@unity-services/leaderboards-2.0");
  const axios = require("axios");
  const cs = new DataApi(context);
  const boards = new LeaderboardsApi(context);
  const project = context.projectId;
  const friends = (asId, method, path, data) => axios({
    method, url: CONFIG.social + path, data, timeout: 6000, validateStatus: () => true,
    headers: { Authorization: "Bearer " + context.serviceToken, "impersonated-user-id": asId, "Content-Type": "application/json" },
  });
  return {
    now: () => Date.now(),
    sleep: (ms) => new Promise((r) => setTimeout(r, ms)),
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
    async getCustom(customId) {
      const out = [];
      let after;
      for (let page = 0; page < 10; page++) {
        const res = await cs.getPrivateCustomItems(project, customId, undefined, after);
        const rows = (res.data && res.data.results) || [];
        for (const r of rows) out.push({ key: r.key, value: r.value, created: r.created && r.created.date ? r.created.date : "" });
        if (!res.data || !res.data.links || !res.data.links.next || rows.length === 0) break;
        after = rows[rows.length - 1].key;
      }
      return out;
    },
    async setCustom(customId, key, value) {
      await cs.setPrivateCustomItem(project, customId, { key, value });
    },
    async deleteCustom(customId, key) {
      try { await cs.deletePrivateCustomItem(key, project, customId); } catch (e) { if (statusOf(e) !== 404) throw e; }
    },
    async relationships(ownerId, withProfile) {
      const all = [];
      for (let p = 0; p < CONFIG.relationshipPages; p++) {
        const res = await friends(ownerId, "GET", "/relationships?limit=50&offset=" + p * 50 + "&withPresence=false&withProfile=" + (withProfile ? "true" : "false"));
        if (res.status !== 200 || !Array.isArray(res.data)) throw { response: { status: res.status } };
        all.push(...res.data);
        if (res.data.length < 50) break;
      }
      return all;
    },
    /** { status, type, id, code } */
    async createRelationship(asId, type, targetId) {
      const res = await friends(asId, "POST", "/relationships?withPresence=false&withProfile=false", { type, members: [{ id: targetId, role: "TARGET" }] });
      const d = res.data || {};
      return { status: res.status, type: d.type || "", id: res.status === 200 ? d.id : "", code: res.status === 200 ? 0 : d.code || 0 };
    },
    async deleteRelationship(asId, relationshipId) {
      const res = await friends(asId, "DELETE", "/relationships/" + relationshipId);
      return res.status;
    },
    async playerName(playerId) {
      const res = await axios({ method: "GET", url: CONFIG.social + "/names/" + playerId, timeout: 5000, validateStatus: () => true,
        headers: { Authorization: "Bearer " + context.serviceToken } });
      if (res.status !== 200 || !res.data || typeof res.data.name !== "string") throw { response: { status: res.status } };
      return res.data.name;
    },
    async boardEntry(playerId, boardId) {
      try {
        const res = await boards.getLeaderboardPlayerScore(project, boardId || CONFIG.boardId, playerId);
        const d = res && res.data;
        return d && Number.isFinite(d.score) ? { score: Math.round(d.score), rank: Number.isInteger(d.rank) ? d.rank + 1 : -1 } : null;
      } catch (e) {
        if (statusOf(e) === 404) return null;
        return undefined; // unknown right now: shown as unavailable
      }
    },
    async addScore(boardId, playerId, score) {
      await boards.addLeaderboardPlayerScore(project, boardId, playerId, { score });
    },
    /** One page of a board (rank 0-based), [] for a missing board, undefined when unreadable. REST with the service token: the SDK
     * getLeaderboardScores offset/limit call answered 400 on development (season_rewards.js). */
    async boardPage(boardId, offset, limit) {
      try {
        const res = await axios.get("https://leaderboards.services.api.unity.com/v1/projects/" + project + "/environments/" + context.environmentId +
          "/leaderboards/" + encodeURIComponent(boardId) + "/scores", { params: { offset, limit }, headers: { Authorization: "Bearer " + context.serviceToken }, timeout: 6000 });
        return res && res.data && Array.isArray(res.data.results) ? res.data.results : [];
      } catch (e) {
        return statusOf(e) === 404 ? [] : undefined;
      }
    },
  };
}

// ---------------------------------------------------------------- operations

const ok = (data, reason) => ({ status: "ok", reason: reason || "", dataJson: JSON.stringify(data || {}) });
const fail = (reason, data) => ({ status: "rejected", reason, dataJson: JSON.stringify(data || {}) });
const validProfile = (p) => !!(p && typeof p === "object" && typeof p.code === "string" && p.code.length === CONFIG.codeLength && typeof p.handle === "string");

/** Atomic per player: compare-and-swap on soc_limits; losing every retry counts as "limited" (fails closed). */
async function consume(deps, me, names) {
  for (let i = 0; i < 4; i++) {
    const item = (await deps.getPlayer(me, [KEY.limits]))[KEY.limits];
    const next = consumeBuckets(item ? item.value : null, names, deps.now());
    if (!next) return false;
    try {
      await deps.setPlayer(me, [item ? { key: KEY.limits, value: next, writeLock: item.writeLock } : { key: KEY.limits, value: next }]);
      return true;
    } catch (e) {
      if (![409, 404].includes(statusOf(e))) throw e;
    }
  }
  return false;
}

async function claimCode(deps, me) {
  const config = await deps.getCustom("soc-config");
  const salt = (config.find((c) => c.key === "salt") || {}).value;
  if (typeof salt !== "string" || salt.length < 32) return null;
  for (let attempt = 0; attempt < CONFIG.maxCodeAttempts; attempt++) {
    const code = deriveCode(salt, me, attempt);
    const before = winningClaim(await deps.getCustom("soccode-" + code));
    if (before && before !== me) continue; // taken
    if (!before) {
      await deps.setCustom("soccode-" + code, "c_" + me, { v: 1 });
      await deps.sleep(CONFIG.claimSettleMs);
      if (winningClaim(await deps.getCustom("soccode-" + code)) !== me) {
        await deps.deleteCustom("soccode-" + code, "c_" + me);
        continue;
      }
    }
    return code;
  }
  return null;
}

function ownView(me, profile) {
  const card = cardOf(me, profile, "self");
  return { me: card, privacy: Object.assign({}, DEFAULT_PRIVACY, profile.privacy || {}), createdAt: profile.createdAt || "",
    limits: { maxFriends: CONFIG.maxFriends, maxOutgoing: CONFIG.maxOutgoing, maxIncoming: CONFIG.maxIncoming, maxBlocks: CONFIG.maxBlocks,
      requestsPerHour: CONFIG.limits.sendHour.n, requestsPerDay: CONFIG.limits.sendDay.n, pageSize: CONFIG.pageSize, minName: CONFIG.minName } };
}

function indexItems(profile) {
  const searchable = (profile.privacy || DEFAULT_PRIVACY).searchable === true && profile.displayName !== "Commander";
  return [{ key: KEY.name, value: searchable ? fold(baseOf(profile.handle)).slice(0, 60) : "" },
    { key: KEY.handle, value: searchable ? profile.handle.toLowerCase().slice(0, 100) : "" }];
}

/** Creates (idempotent) or updates the caller's social profile from a sanitized snapshot. */
async function saveProfile(deps, me, snapshot, privacyPatch) {
  for (let i = 0; i < 4; i++) {
    const item = (await deps.getPlayer(me, [KEY.profile]))[KEY.profile];
    const old = item && validProfile(item.value) ? item.value : null;
    if (!old && !snapshot) return { error: "profile_required" };
    let code = old ? old.code : null;
    if (!code) {
      code = await claimCode(deps, me);
      if (!code) return { error: "not_configured" };
    }
    const iso = new Date(deps.now()).toISOString();
    let profile = old ? Object.assign({}, old) : { v: CONFIG.schemaVersion, owner: me, code, createdAt: iso, rev: 0, privacy: Object.assign({}, DEFAULT_PRIVACY) };
    let stale = false;
    if (privacyPatch) profile.privacy = Object.assign({}, privacyPatch);
    if (snapshot) {
      stale = !!old && old.session === snapshot.session && snapshot.seq <= old.seq;
      const handle = await deps.playerName(me);
      if (!HANDLE_PATTERN.test(handle)) return { error: "name_unavailable" };
      if (!stale) {
        profile.handle = handle;
        profile.displayName = displayName(handle, snapshot.displayName);
        // never the client value: the integer avatar always follows the server-validated equipped avatar
        profile.avatarId = avatarIndex(catalogId(profile.avatar, "avatar") || DEFAULT_AVATAR);
        profile.session = snapshot.session;
        profile.seq = snapshot.seq;
        for (const k of Object.keys(STATS)) profile[k] = snapshot[k];
      }
    }
    if (stale && !privacyPatch) return { profile, stale: true };
    profile.rev = (profile.rev || 0) + 1;
    profile.updatedAt = iso;
    try {
      await deps.setPlayer(me, [item ? { key: KEY.profile, value: profile, writeLock: item.writeLock } : { key: KEY.profile, value: profile }].concat(indexItems(profile)));
      return { profile, created: !old };
    } catch (e) {
      if (![409, 404].includes(statusOf(e))) throw e; // another device wrote first: read again
    }
  }
  return { error: "conflict" };
}

async function readProfile(deps, id) {
  const item = (await deps.getPlayer(id, [KEY.profile]))[KEY.profile];
  return item && validProfile(item.value) ? item.value : null;
}

/** Player behind a code: earliest claim, and only when that player's profile really carries the code. */
async function resolveCode(deps, body) {
  const id = winningClaim(await deps.getCustom("soccode-" + body));
  if (!id) return null;
  const profile = await readProfile(deps, id);
  return profile && profile.code === body ? { id, profile } : null;
}

/** target = Friend Code, unique handle, or the id of somebody the caller already has a relationship with. */
async function resolveTarget(deps, me, target, sets) {
  if (typeof target !== "string" || target.length === 0 || target.length > 64) return null;
  const code = parseCode(target);
  if (code) return resolveCode(deps, code);
  if (HANDLE_PATTERN.test(target)) {
    const rows = await deps.query([{ key: KEY.handle, op: "EQ", value: target.toLowerCase(), asc: true }], [KEY.profile], 2, 0);
    const row = rows.find((r) => validProfile(r.values[KEY.profile]) && r.values[KEY.profile].handle.toLowerCase() === target.toLowerCase());
    return row ? { id: row.id, profile: row.values[KEY.profile] } : null;
  }
  if (ID_PATTERN.test(target) && (target === me || (sets && isRelated(sets, target)))) {
    const profile = await readProfile(deps, target);
    return profile ? { id: target, profile } : { id: target, profile: null };
  }
  return null;
}

async function search(deps, me, p) {
  const raw = typeof p.query === "string" ? p.query.normalize("NFC").trim() : "";
  const offset = p.offset === undefined ? 0 : p.offset;
  if (raw.length === 0 || raw.length > CONFIG.maxQuery || /[<>{}\\\u0000-\u001f]/.test(raw)) return fail("invalid_query");
  if (!isInt(offset, 0, CONFIG.maxOffset)) return fail("invalid_query");
  const code = parseCode(raw);
  const isHandle = !code && raw.includes("#");
  if (isHandle && !HANDLE_PATTERN.test(raw)) return fail("invalid_query");
  const key = fold(raw);
  if (!code && !isHandle && key.length < CONFIG.minName) return fail("query_too_short");
  if (!(await consume(deps, me, ["search", "searchDay"]))) return fail("rate_limited");

  let rows;
  let more = false;
  if (code) {
    const hit = await resolveCode(deps, code);
    rows = hit ? [hit] : [];
  } else {
    const fields = isHandle ? [{ key: KEY.handle, op: "EQ", value: raw.toLowerCase(), asc: true }]
      : [{ key: KEY.name, op: "GE", value: key, asc: true }, { key: KEY.name, op: "LT", value: key + "￿", asc: true }];
    const found = await deps.query(fields, [KEY.profile, KEY.name], CONFIG.pageSize + 1, offset);
    more = found.length > CONFIG.pageSize;
    rows = found.slice(0, CONFIG.pageSize).filter((r) => r.values[KEY.name] && validProfile(r.values[KEY.profile])).map((r) => ({ id: r.id, profile: r.values[KEY.profile] }));
  }

  const [relations, blockers] = await Promise.all([deps.relationships(me, false), deps.getCustom("socblk-" + me)]);
  const sets = relationSets(relations, me);
  const hidden = new Set(blockers.map((b) => b.key.slice(2)));
  const results = rows.filter((r) => r.id !== me && !sets.blocks.has(r.id) && !hidden.has(r.id)).map((r) => {
    const card = cardOf(r.id, r.profile, stateOf(sets, r.id, me));
    card.memberId = ""; // search results address people by their code
    return card;
  });
  const next = more && offset + CONFIG.pageSize <= CONFIG.maxOffset ? offset + CONFIG.pageSize : -1;
  return ok({ results, nextOffset: next, kind: code ? "code" : isHandle ? "handle" : "name" });
}

async function getProfile(deps, me, p) {
  if (!(await consume(deps, me, ["profile"]))) return fail("rate_limited");
  const sets = relationSets(await deps.relationships(me, false), me);
  const t = await resolveTarget(deps, me, p.target, sets);
  if (!t || !t.profile) return fail("player_unavailable");
  const state = stateOf(sets, t.id, me);
  let theirs = state === "self" ? sets : null;
  if (state !== "self" && state !== "friends") {
    theirs = relationSets(await deps.relationships(t.id, false), t.id);
    if (theirs.blocks.has(me)) return fail("player_unavailable"); // same answer as "does not exist"
  }
  const card = cardOf(t.id, t.profile, state);
  let verified = { campaignScore: -1, rank: -1 };
  let friendCount = -1; // a number only, and only with a visible profile - never who
  if (card.profileAvailable) {
    const [entry, list] = await Promise.all([deps.boardEntry(t.id), theirs ? theirs : deps.relationships(t.id, false).then((r) => relationSets(r, t.id))]);
    if (entry) verified = { campaignScore: entry.score, rank: entry.rank };
    friendCount = list.friends.size;
  }
  return ok({ card, campaignScore: verified.campaignScore, leaderboardRank: verified.rank, friendCount, clan: await clanBadge(deps, t.id) });
}

/** Phase 5: the clan a player belongs to (clans are public groups): name, tag, emblem preset, role. Never an id of anybody. */
async function clanBadge(deps, id) {
  const none = { name: "", tag: "", emblem: "", role: "" };
  try {
    const m = (await deps.getPlayer(id, ["clan_member"]))["clan_member"];
    const clanId = m && m.value && m.value.status === "member" && typeof m.value.clanId === "string" && /^c[0-9a-f]{15}$/.test(m.value.clanId) ? m.value.clanId : "";
    if (!clanId) return none;
    const rec = (await deps.getCustom("clan-" + clanId)).find((r) => r.key === "clan");
    const c = rec && rec.value;
    if (!c || c.disbanded || !c.members || !c.members[id]) return none;
    return { name: String(c.name || "").slice(0, 20), tag: String(c.tag || "").slice(0, 5), emblem: String(c.emblem || "").slice(0, 16), role: c.members[id].role || "member" };
  } catch (e) {
    return none; // clan data is decoration: the profile still answers
  }
}

async function befriend(deps, me, t, sets) {
  // the other side already asked: a reciprocal request IS the acceptance
  if (sets.friends.size >= CONFIG.maxFriends) return fail("friend_limit");
  const theirs = relationSets(await deps.relationships(t.id, false), t.id);
  if (theirs.blocks.has(me)) return fail("player_unavailable");
  if (theirs.friends.size >= CONFIG.maxFriends) return fail("target_friend_limit");
  const r = await deps.createRelationship(me, "FRIEND_REQUEST", t.id);
  if (r.status === 200 && r.type === "FRIEND") return ok({ state: "friends" }, "accepted");
  if (r.status === 200) {
    // the request vanished between the check and the call: never leave a surprise outgoing request behind
    await deps.deleteRelationship(me, r.id);
    return fail("request_not_found");
  }
  return fail(createReason(r));
}

function createReason(r) {
  switch (r.code) {
    case 24003: case 24012: return "request_already_sent";
    case 24044: return "friend_limit";
    case 24045: return "pending_limit";
    case 24046: return "target_friend_limit";
    case 24047: return "block_limit";
    case 24008: case 24032: return "self";
    case 24011: return "player_unavailable";
    default: return r.status === 429 ? "rate_limited" : "service_unavailable";
  }
}

async function send(deps, me, p) {
  if (!(await consume(deps, me, ["action"]))) return fail("rate_limited");
  if (!(await readProfile(deps, me))) return fail("profile_required");
  const sets = relationSets(await deps.relationships(me, false), me);
  const t = await resolveTarget(deps, me, p.target, sets);
  if (!t || !t.profile) return fail("player_unavailable");
  if (t.id === me) return fail("self");
  const state = stateOf(sets, t.id, me);
  if (state === "blocked") return fail("blocked_by_you");
  if (state === "friends") return fail("already_friends");
  if (state === "outgoing") return fail("request_already_sent");
  if (state === "incoming") return befriend(deps, me, t, sets);
  const theirs = relationSets(await deps.relationships(t.id, false), t.id);
  if (theirs.blocks.has(me)) return fail("player_unavailable");
  if ((t.profile.privacy || DEFAULT_PRIVACY).requests === "nobody") return fail("privacy_restricted");
  if (sets.friends.size >= CONFIG.maxFriends) return fail("friend_limit");
  if (sets.outgoing.size >= CONFIG.maxOutgoing) return fail("pending_limit");
  if (theirs.friends.size >= CONFIG.maxFriends) return fail("target_friend_limit");
  if (theirs.incoming.size >= CONFIG.maxIncoming) return fail("target_inbox_full");
  if (!(await consume(deps, me, ["sendHour", "sendDay"]))) return fail("request_rate_limited");
  const r = await deps.createRelationship(me, "FRIEND_REQUEST", t.id);
  if (r.status === 200) {
    // A block placed while this ran wins: take the request back.
    const again = relationSets(await deps.relationships(t.id, false), t.id);
    if (again.blocks.has(me)) {
      await deps.deleteRelationship(me, r.id);
      return fail("player_unavailable");
    }
    return ok({ state: r.type === "FRIEND" ? "friends" : "outgoing" }, r.type === "FRIEND" ? "accepted" : "sent");
  }
  return fail(createReason(r));
}

/** accept / decline / cancel / remove: the relationship must exist in the caller's OWN list. */
async function resolveMine(deps, me, p, pick) {
  if (!(await consume(deps, me, ["action"]))) return { answer: fail("rate_limited") };
  const sets = relationSets(await deps.relationships(me, false), me);
  let id = typeof p.target === "string" && pick(sets).has(p.target) ? p.target : null;
  if (!id) {
    const t = await resolveTarget(deps, me, p.target, sets);
    if (t && pick(sets).has(t.id)) id = t.id;
  }
  return { sets, id };
}

async function accept(deps, me, p) {
  const { sets, id, answer } = await resolveMine(deps, me, p, (s) => s.incoming);
  if (answer) return answer;
  if (!id) return sets.friends.has(p.target) ? ok({ state: "friends" }, "already_friends") : fail("request_not_found");
  return befriend(deps, me, { id }, sets);
}

async function drop(deps, me, p, pick, missing) {
  const { sets, id, answer } = await resolveMine(deps, me, p, pick);
  if (answer) return answer;
  if (!id) return fail(missing);
  const status = await deps.deleteRelationship(me, pick(sets).get(id));
  if (status === 204 || status === 200) return ok({ state: "none" });
  if (status === 404) {
    // resolved meanwhile (accepted, cancelled or removed by the other side): report what is true now
    const now = relationSets(await deps.relationships(me, false), me);
    const state = stateOf(now, id, me);
    return state === "none" ? ok({ state }, "already_resolved") : fail(state === "friends" ? "already_friends" : missing, { state });
  }
  return fail(status === 429 ? "rate_limited" : "service_unavailable");
}

async function block(deps, me, p) {
  if (!(await consume(deps, me, ["action"]))) return fail("rate_limited");
  const sets = relationSets(await deps.relationships(me, false), me);
  const t = await resolveTarget(deps, me, p.target, sets);
  if (!t) return fail("player_unavailable");
  if (t.id === me) return fail("self");
  if (!sets.blocks.has(t.id)) {
    if (sets.blocks.size >= CONFIG.maxBlocks) return fail("block_limit");
    const r = await deps.createRelationship(me, "BLOCK", t.id);
    if (r.status !== 200 && r.code !== 24003) return fail(createReason(r));
  }
  await deps.setCustom("socblk-" + t.id, "b_" + me, { v: 1 });
  // Friends keeps the friendship and pending requests after a block: end them (both directions are in the caller's list).
  let cleaned = true;
  for (const m of [sets.friends, sets.incoming, sets.outgoing]) {
    if (!m.has(t.id)) continue;
    const s = await deps.deleteRelationship(me, m.get(t.id));
    if (![200, 204, 404].includes(s)) cleaned = false;
  }
  return ok({ state: "blocked" }, cleaned ? "" : "cleanup_pending"); // overview finishes a pending cleanup
}

async function unblock(deps, me, p) {
  const { sets, id, answer } = await resolveMine(deps, me, p, (s) => s.blocks);
  if (answer) return answer;
  if (!id) return fail("not_blocked");
  const status = await deps.deleteRelationship(me, sets.blocks.get(id));
  if (![200, 204, 404].includes(status)) return fail("service_unavailable");
  await deps.deleteCustom("socblk-" + id, "b_" + me);
  return ok({ state: "none" }); // a previous friendship is never restored
}

async function cards(deps, me, p, presetSets) {
  const ids = Array.isArray(p.targets) ? p.targets.filter((x) => typeof x === "string" && ID_PATTERN.test(x)).slice(0, CONFIG.maxCards) : [];
  const sets = presetSets || relationSets(await deps.relationships(me, false), me);
  const allowed = ids.filter((id) => isRelated(sets, id));
  return mapLimited(allowed, CONFIG.concurrency, async (id) => {
    const profile = await readProfile(deps, id);
    if (profile) return cardOf(id, profile, stateOf(sets, id, me));
    const handle = sets.names.get(id) || "";
    return { memberId: id, code: "", displayName: handle ? displayName(handle) : "Commander", handle, avatarId: 0, state: stateOf(sets, id, me), profileAvailable: false,
      level: -1, power: -1, highestLevel: -1, levelsCompleted: -1, victories: -1, zombies: -1, achievements: -1, showOnline: false, updatedAt: "",
      title: "", frame: DEFAULT_FRAME, showcase: [] };
  });
}

async function overview(deps, me, p) {
  if (!(await consume(deps, me, ["profile"]))) return fail("rate_limited");
  const sets = relationSets(await deps.relationships(me, true), me);
  // finish blocks whose cleanup was interrupted, and rebuild the derived list
  for (const id of sets.blocks.keys()) {
    await deps.setCustom("socblk-" + id, "b_" + me, { v: 1 });
    for (const m of [sets.friends, sets.incoming, sets.outgoing]) {
      if (!m.has(id)) continue;
      await deps.deleteRelationship(me, m.get(id));
      m.delete(id);
    }
  }
  const list = (m) => Array.from(m.keys());
  const order = [...list(sets.incoming), ...list(sets.friends), ...list(sets.outgoing), ...list(sets.blocks)];
  const profile = await readProfile(deps, me);
  return ok({ friends: list(sets.friends), incoming: list(sets.incoming), outgoing: list(sets.outgoing), blocked: list(sets.blocks),
    cards: await cards(deps, me, { targets: order }, sets), hasProfile: !!profile });
}

/** Account deletion support: every custom social record of the caller. Not called by the game UI. */
async function erase(deps, me, p) {
  if (p.confirm !== "ERASE") return fail("confirmation_required");
  const sets = relationSets(await deps.relationships(me, false), me);
  for (const m of [sets.incoming, sets.outgoing, sets.friends, sets.blocks]) for (const rel of m.values()) await deps.deleteRelationship(me, rel);
  for (const id of sets.blocks.keys()) await deps.deleteCustom("socblk-" + id, "b_" + me);
  for (const b of await deps.getCustom("socblk-" + me)) await deps.deleteCustom("socblk-" + me, b.key);
  const profile = await readProfile(deps, me);
  if (profile) await deps.deleteCustom("soccode-" + profile.code, "c_" + me);
  for (const k of [KEY.name, KEY.handle, KEY.profile, KEY.limits, KEY.inbox, KEY.sent, KEY.cosmetics, KEY.rank]) await deps.deletePlayer(me, k);
  return ok({}, "erased");
}

// ================================================================ SOCIAL PHASE 3
// Friend Energy Gifts, titles / avatar frames / achievement showcase, and the extra rankings. Same caller rule as above: the
// caller is context.playerId; amounts, limits, ownership and ranks are decided here, never taken from the payload.

const DAY_MS = 86400000;
const dayOf = (ms) => new Date(ms).toISOString().slice(0, 10);
const nextDayMs = (ms) => (Math.floor(ms / DAY_MS) + 1) * DAY_MS;
/** Weeks start on Monday 00:00 UTC (1970-01-05 was a Monday: day 4). */
const weekIndex = (ms) => Math.floor((Math.floor(ms / DAY_MS) + 3) / 7);
const nextWeekMs = (ms) => (7 * (weekIndex(ms) + 1) - 3) * DAY_MS;
const monthOf = (ms) => new Date(ms).toISOString().slice(0, 7);
const nextMonthMs = (ms) => { const d = new Date(ms); return Date.UTC(d.getUTCFullYear(), d.getUTCMonth() + 1, 1); };
const iso = (ms) => new Date(ms).toISOString();
const hex = (bytes) => bytes.map((b) => (b < 16 ? "0" : "") + b.toString(16)).join("");
const isConflict = (e) => [409, 404].includes(statusOf(e));
const lockItem = (key, value, item) => (item ? { key, value, writeLock: item.writeLock } : { key, value });
const GIFT_ID = /^g[0-9]{8}[0-9a-f]{16}$/;
const TX_ID = /^gift_[0-9a-f]{24}$/;

// ---------------------------------------------------------------- gifts

/** Deterministic: one gift per sender, recipient and UTC day, so a repeated delivery is a no-op. */
const giftId = (from, to, day) => "g" + day.replace(/-/g, "") + hex(sha256(bytesOf(from + ">" + to + "@" + day))).slice(0, 16);

function validGift(g) {
  return !!g && typeof g === "object" && typeof g.id === "string" && GIFT_ID.test(g.id) && typeof g.from === "string" && ID_PATTERN.test(g.from)
    && isInt(g.amount, 1, 100) && Number.isFinite(g.created) && Number.isFinite(g.expires) && ["pending", "claimed", "expired"].includes(g.status);
}

const validTx = (t) => !!t && typeof t === "object" && typeof t.tx === "string" && TX_ID.test(t.tx) && isInt(t.amount, 1, 10000) && Array.isArray(t.gifts);

/** Recipient record (gift_inbox): gifts, today's claim counters and the claims the device has not confirmed yet. One key, so a
 * claim (gift status + counters + pending transaction) is ONE compare-and-swap write. Expiry is resolved on every read. */
function inboxOf(raw, nowMs) {
  const v = raw && typeof raw === "object" && !Array.isArray(raw) ? raw : {};
  const day = dayOf(nowMs);
  const same = v.day === day;
  const box = {
    v: 1, day,
    claimed: same && isInt(v.claimed, 0, 1000000) ? v.claimed : 0,
    energy: same && isInt(v.energy, 0, 1000000) ? v.energy : 0,
    totalClaimed: isInt(v.totalClaimed, 0, 1000000000) ? v.totalClaimed : 0,
    gifts: Array.isArray(v.gifts) ? v.gifts.filter(validGift).map((g) => Object.assign({}, g)) : [],
    pending: Array.isArray(v.pending) ? v.pending.filter(validTx) : [],
  };
  for (const g of box.gifts) if (g.status === "pending" && g.expires <= nowMs) g.status = "expired";
  return box;
}

/** Bounded retention: every open gift, the newest finished ones. */
function trimInbox(box) {
  const open = box.gifts.filter((g) => g.status === "pending");
  const done = box.gifts.filter((g) => g.status !== "pending").sort((a, b) => b.created - a.created).slice(0, CONFIG.gifts.maxHistory);
  box.gifts = open.concat(done).sort((a, b) => a.created - b.created);
  return box;
}

/** Sender record (gift_sent): who got a gift today, deliveries not confirmed yet (repaired later), lifetime total. */
function sentOf(raw, nowMs) {
  const v = raw && typeof raw === "object" && !Array.isArray(raw) ? raw : {};
  const day = dayOf(nowMs);
  const same = v.day === day;
  const oldest = nowMs - CONFIG.gifts.expiresMs;
  return {
    v: 1, day,
    sentTo: same && Array.isArray(v.sentTo) ? v.sentTo.filter((x) => typeof x === "string" && ID_PATTERN.test(x)).slice(0, CONFIG.gifts.maxSend) : [],
    unconfirmed: Array.isArray(v.unconfirmed) ? v.unconfirmed.filter((u) => u && typeof u.to === "string" && ID_PATTERN.test(u.to)
      && typeof u.day === "string" && /^[0-9]{4}-[0-9]{2}-[0-9]{2}$/.test(u.day) && Number.isFinite(u.at) && u.at > oldest).slice(0, 2 * CONFIG.gifts.maxSend) : [],
    totalSent: isInt(v.totalSent, 0, 1000000000) ? v.totalSent : 0,
  };
}

/** Appends one gift to the recipient (idempotent). "ok" | "full" | "conflict". */
async function deliverGift(deps, from, sender, to, day, at) {
  const id = giftId(from, to, day);
  for (let i = 0; i < 5; i++) {
    const item = (await deps.getPlayer(to, [KEY.inbox]))[KEY.inbox];
    const box = inboxOf(item ? item.value : null, deps.now());
    if (box.gifts.some((g) => g.id === id)) return "ok";
    if (box.gifts.filter((g) => g.status === "pending").length >= CONFIG.gifts.maxPending) return "full";
    box.gifts.push({ id, from, name: sender.displayName || "Commander", avatar: isInt(sender.avatarId, 0, 1000) ? sender.avatarId : 0, frame: catalogId(sender.frame, "frame"),
      amount: CONFIG.gifts.amount, created: at, expires: at + CONFIG.gifts.expiresMs, status: "pending", cv: CONFIG.gifts.configVersion });
    try {
      await deps.setPlayer(to, [lockItem(KEY.inbox, trimInbox(box), item)]);
      return "ok";
    } catch (e) {
      if (!isConflict(e)) throw e;
    }
  }
  return "conflict";
}

/** Delivers every reserved, unconfirmed gift; a recipient whose inbox is full gets nothing and the reservation is released. */
async function repairDeliveries(deps, me, sender) {
  const now = deps.now();
  const item = (await deps.getPlayer(me, [KEY.sent]))[KEY.sent];
  const st = sentOf(item ? item.value : null, now);
  if (st.unconfirmed.length === 0) return { outcome: new Map(), st };
  const outcome = new Map();
  for (const u of st.unconfirmed) {
    try { outcome.set(u.to + "@" + u.day, await deliverGift(deps, me, sender, u.to, u.day, u.at)); } catch (e) { outcome.set(u.to + "@" + u.day, "error"); }
  }
  for (let i = 0; i < 4; i++) {
    const again = (await deps.getPlayer(me, [KEY.sent]))[KEY.sent];
    const next = sentOf(again ? again.value : null, deps.now());
    const keep = [];
    for (const u of next.unconfirmed) {
      const r = outcome.get(u.to + "@" + u.day);
      if (r === "ok") continue;
      if (r === "full") {
        if (u.day === next.day) next.sentTo = next.sentTo.filter((x) => x !== u.to);
        next.totalSent = Math.max(0, next.totalSent - 1);
        continue;
      }
      keep.push(u); // not tried in this call, or failed: the next overview tries again
    }
    next.unconfirmed = keep;
    try {
      await deps.setPlayer(me, [lockItem(KEY.sent, next, again)]);
      return { outcome, st: next };
    } catch (e) {
      if (!isConflict(e)) throw e;
    }
  }
  return { outcome, st };
}

function giftView(g, sets) {
  return { id: g.id, from: isRelated(sets, g.from) ? g.from : "", name: typeof g.name === "string" ? g.name.slice(0, 64) : "Commander",
    avatarId: isInt(g.avatar, 0, 1000) ? g.avatar : 0, frame: catalogId(g.frame, "frame"), amount: g.amount, status: g.status,
    createdAt: iso(g.created), expiresAt: iso(g.expires), claimedAt: Number.isFinite(g.claimedAt) ? iso(g.claimedAt) : "" };
}

function giftState(box, st, sets, nowMs) {
  const G = CONFIG.gifts;
  const friends = Array.from(sets.friends.keys());
  const open = box.gifts.filter((g) => g.status === "pending").sort((a, b) => a.expires - b.expires);
  const done = box.gifts.filter((g) => g.status !== "pending").sort((a, b) => b.created - a.created);
  return {
    day: box.day, serverTime: iso(nowMs), resetsAt: iso(nextDayMs(nowMs)),
    config: { amount: G.amount, maxSend: G.maxSend, maxClaim: G.maxClaim, maxEnergy: G.maxEnergy, expiresHours: Math.round(G.expiresMs / 3600000), version: G.configVersion },
    sent: st.sentTo.length, claimed: box.claimed, energyToday: box.energy,
    sentTo: st.sentTo.filter((id) => sets.friends.has(id)),
    eligible: friends.filter((id) => !st.sentTo.includes(id)),
    claimable: open.length,
    inbox: open.concat(done).map((g) => giftView(g, sets)),
    pending: box.pending.map((t) => ({ tx: t.tx, amount: t.amount, gifts: t.gifts.slice(0, 20) })),
    totalSent: st.totalSent, totalClaimed: box.totalClaimed,
  };
}

async function gifts(deps, me, p) {
  if (!(await consume(deps, me, ["gift"]))) return fail("rate_limited");
  const sets = relationSets(await deps.relationships(me, false), me);
  const profile = await readProfile(deps, me);
  let st = null;
  if (profile) st = (await repairDeliveries(deps, me, profile)).st;
  const got = await deps.getPlayer(me, [KEY.inbox, KEY.sent]);
  const now = deps.now();
  if (!st) st = sentOf(got[KEY.sent] ? got[KEY.sent].value : null, now);
  return ok(giftState(inboxOf(got[KEY.inbox] ? got[KEY.inbox].value : null, now), st, sets, now));
}

async function giftSend(deps, me, p) {
  const all = p.all === true;
  const asked = all ? [] : Array.isArray(p.targets) ? p.targets : [];
  if (!all && (asked.length === 0 || asked.length > CONFIG.gifts.maxSend || asked.some((x) => typeof x !== "string" || !ID_PATTERN.test(x)))) return fail("invalid_target");
  if (!(await consume(deps, me, ["gift"]))) return fail("rate_limited");
  const sender = await readProfile(deps, me);
  if (!sender) return fail("profile_required");
  const sets = relationSets(await deps.relationships(me, false), me);
  const wanted = all ? Array.from(sets.friends.keys()) : Array.from(new Set(asked));
  const refused = [];
  let fresh = null;
  for (let i = 0; i < 4 && !fresh; i++) {
    const now = deps.now();
    const item = (await deps.getPlayer(me, [KEY.sent]))[KEY.sent];
    const st = sentOf(item ? item.value : null, now);
    const added = [];
    refused.length = 0;
    for (const t of wanted) {
      if (t === me || !sets.friends.has(t)) refused.push({ id: t, reason: "not_friends" });
      else if (st.sentTo.includes(t)) { if (!all) refused.push({ id: t, reason: "already_sent" }); }
      else if (st.sentTo.length >= CONFIG.gifts.maxSend) refused.push({ id: t, reason: "daily_send_limit" });
      else {
        st.sentTo.push(t);
        st.unconfirmed.push({ to: t, day: st.day, at: now });
        st.totalSent++;
        added.push(t);
      }
    }
    if (added.length === 0) { fresh = added; break; }
    try {
      await deps.setPlayer(me, [lockItem(KEY.sent, st, item)]);
      fresh = added;
    } catch (e) {
      if (!isConflict(e)) throw e;
    }
  }
  if (!fresh) return fail("conflict");
  const { outcome, st } = await repairDeliveries(deps, me, sender);
  const day = st.day;
  const sent = [];
  for (const t of fresh) {
    const r = outcome.get(t + "@" + day);
    if (r === "ok") sent.push(t);
    else refused.push({ id: t, reason: r === "full" ? "target_inbox_full" : "delivery_pending" });
  }
  const got = await deps.getPlayer(me, [KEY.inbox]);
  const now = deps.now();
  const data = { sent, refused, state: giftState(inboxOf(got[KEY.inbox] ? got[KEY.inbox].value : null, now), st, sets, now) };
  if (sent.length > 0) return ok(data, refused.length ? "partial" : "sent");
  const reasons = refused.map((r) => r.reason);
  if (all && refused.length === 0) return fail("nothing_to_send", data);
  return fail(reasons.includes("daily_send_limit") ? "daily_send_limit" : reasons.includes("delivery_pending") ? "delivery_pending"
    : reasons[0] || "nothing_to_send", data);
}

async function giftClaim(deps, me, p) {
  const ids = p.all === true ? null : Array.isArray(p.giftIds) ? p.giftIds : [];
  if (ids && (ids.length === 0 || ids.length > 50 || ids.some((x) => typeof x !== "string" || !GIFT_ID.test(x)))) return fail("invalid_gift");
  // Energy lives in the device save: the device says how much room it has. It can only LOWER what is claimed.
  if (!isInt(p.capacity, 0, 100000)) return fail("invalid_capacity");
  if (!(await consume(deps, me, ["gift"]))) return fail("rate_limited");
  const G = CONFIG.gifts;
  const sets = relationSets(await deps.relationships(me, false), me);
  for (let i = 0; i < 5; i++) {
    const now = deps.now();
    const got = await deps.getPlayer(me, [KEY.inbox, KEY.sent]);
    const item = got[KEY.inbox];
    const box = inboxOf(item ? item.value : null, now);
    const st = sentOf(got[KEY.sent] ? got[KEY.sent].value : null, now);
    if (box.pending.length >= G.maxUnacked) return fail("recovery_required", { state: giftState(box, st, sets, now) });
    const candidates = box.gifts.filter((g) => g.status === "pending" && (!ids || ids.includes(g.id))).sort((a, b) => a.created - b.created);
    const picked = [];
    let energy = 0;
    let reason = "";
    for (const g of candidates) {
      if (box.claimed + picked.length >= G.maxClaim) { reason = "daily_claim_limit"; break; }
      if (box.energy + energy + g.amount > G.maxEnergy) { reason = "daily_energy_limit"; break; }
      if (energy + g.amount > p.capacity) { reason = "energy_full"; break; }
      picked.push(g);
      energy += g.amount;
    }
    if (picked.length === 0) {
      const any = box.gifts.some((g) => ids && ids.includes(g.id));
      return fail(reason || (ids && any ? "already_claimed_or_expired" : "nothing_to_claim"), { state: giftState(box, st, sets, now) });
    }
    const tx = "gift_" + hex(sha256(bytesOf(me + "|" + picked.map((g) => g.id).sort().join(",")))).slice(0, 24);
    for (const g of picked) { g.status = "claimed"; g.claimedAt = now; g.tx = tx; }
    box.claimed += picked.length;
    box.energy += energy;
    box.totalClaimed += picked.length;
    box.pending.push({ tx, amount: energy, gifts: picked.map((g) => g.id), at: now });
    try {
      await deps.setPlayer(me, [lockItem(KEY.inbox, trimInbox(box), item)]);
      return ok({ tx, amount: energy, claimed: picked.map((g) => g.id), state: giftState(box, st, sets, now) }, reason || "claimed");
    } catch (e) {
      if (!isConflict(e)) throw e;
    }
  }
  return fail("conflict");
}

/** The device has added the energy of these claims (its ledger is idempotent): forget them. */
async function giftAck(deps, me, p) {
  const txs = Array.isArray(p.txIds) ? p.txIds : [];
  if (txs.length === 0 || txs.length > CONFIG.gifts.maxUnacked || txs.some((x) => typeof x !== "string" || !TX_ID.test(x))) return fail("invalid_transaction");
  if (!(await consume(deps, me, ["gift"]))) return fail("rate_limited");
  for (let i = 0; i < 5; i++) {
    const item = (await deps.getPlayer(me, [KEY.inbox]))[KEY.inbox];
    const box = inboxOf(item ? item.value : null, deps.now());
    const before = box.pending.length;
    box.pending = box.pending.filter((t) => !txs.includes(t.tx));
    if (box.pending.length === before) return ok({ acknowledged: 0 }, "already_acknowledged");
    try {
      await deps.setPlayer(me, [lockItem(KEY.inbox, box, item)]);
      return ok({ acknowledged: before - box.pending.length });
    } catch (e) {
      if (!isConflict(e)) throw e;
    }
  }
  return fail("conflict");
}

// ---------------------------------------------------------------- titles, avatar frames, achievement showcase

/** Catalog mirrored by the client (CosmeticCatalog.cs; a node test compares both). need = every [stat, minimum] must hold;
 * "rank" means a VERIFIED campaign board rank 1..n. Ownership is decided here only and is never taken away. */
const COSMETICS = {
  title: [
    { id: "t_recruit", rarity: "common", need: [] },
    { id: "t_zombie_hunter", rarity: "common", need: [["zombies", 500]] },
    { id: "t_earth_defender", rarity: "rare", need: [["levelsCompleted", 3]] },
    { id: "t_exterminator", rarity: "rare", need: [["zombies", 10000]] },
    { id: "t_generous", rarity: "rare", need: [["giftsSent", 25]] },
    { id: "t_ambassador", rarity: "epic", need: [["friends", 15]] },
    { id: "t_warlord", rarity: "epic", need: [["power", 5000]] },
    { id: "t_atlantis", rarity: "epic", need: [["levelsCompleted", 5]] },
    { id: "t_annihilator", rarity: "legendary", need: [["zombies", 40000]] },
    { id: "t_legend", rarity: "legendary", need: [["rank", 10]] },
    { id: "t_overlord", rarity: "mythic", need: [["rank", 1]] },
  ],
  // Galactic Commanders Collection v2 (2026-11-27): the owner's supplied art. slot = collection order (art file number). Slots 1-5 are
  // free (need []), slots 6-10 cost coins, 11-20 diamonds (price). need null = never auto-granted: only a purchase settles it. Ownership
  // earned earlier is never removed. The 8 legacy + 12 later frame ids are kept and mapped onto the 20 slots.
  frame: [
    { id: "f_gold", slot: 1, rarity: "common", need: [], price: ["free", 0] },
    { id: "f_basic", slot: 2, rarity: "common", need: [], price: ["free", 0] },
    { id: "f_holo", slot: 3, rarity: "common", need: [], price: ["free", 0] },
    { id: "f_hazard", slot: 4, rarity: "common", need: [], price: ["free", 0] },
    { id: "f_inferno", slot: 5, rarity: "common", need: [], price: ["free", 0] },
    { id: "f_frost", slot: 6, rarity: "rare", need: null, price: ["coin", 400] },
    { id: "f_toxic", slot: 7, rarity: "rare", need: null, price: ["coin", 750] },
    { id: "f_desert", slot: 8, rarity: "rare", need: null, price: ["coin", 1200] },
    { id: "f_jungle", slot: 9, rarity: "rare", need: null, price: ["coin", 1800] },
    { id: "f_bronze", slot: 10, rarity: "rare", need: null, price: ["coin", 2800] },
    { id: "f_phantom", slot: 11, rarity: "epic", need: null, price: ["diamond", 50] },
    { id: "f_dragon", slot: 12, rarity: "epic", need: null, price: ["diamond", 75] },
    { id: "f_nebula", slot: 13, rarity: "epic", need: null, price: ["diamond", 110] },
    { id: "f_champion", slot: 14, rarity: "epic", need: null, price: ["diamond", 150] },
    { id: "f_shadow", slot: 15, rarity: "epic", need: null, price: ["diamond", 210] },
    { id: "f_silver", slot: 16, rarity: "legendary", need: null, price: ["diamond", 290] },
    { id: "f_giver", slot: 17, rarity: "legendary", need: null, price: ["diamond", 390] },
    { id: "f_alliance", slot: 18, rarity: "legendary", need: null, price: ["diamond", 530] },
    { id: "f_genesis", slot: 19, rarity: "mythic", need: null, price: ["diamond", 700] },
    { id: "f_celestial", slot: 20, rarity: "mythic", need: null, price: ["diamond", 950] },
  ],
  // Avatars: index in this list = slot - 1 = the legacy integer avatarId (a_001 = 0). The server derives soc_profile.avatarId from the
  // equipped avatar; a client-sent avatarId is never trusted.
  avatar: [
    { id: "a_001", slot: 1, rarity: "common", need: [], price: ["free", 0] },
    { id: "a_002", slot: 2, rarity: "common", need: [], price: ["free", 0] },
    { id: "a_003", slot: 3, rarity: "common", need: [], price: ["free", 0] },
    { id: "a_004", slot: 4, rarity: "common", need: [], price: ["free", 0] },
    { id: "a_005", slot: 5, rarity: "common", need: [], price: ["free", 0] },
    { id: "a_006", slot: 6, rarity: "rare", need: null, price: ["coin", 500] },
    { id: "a_007", slot: 7, rarity: "rare", need: null, price: ["coin", 900] },
    { id: "a_008", slot: 8, rarity: "rare", need: null, price: ["coin", 1500] },
    { id: "a_009", slot: 9, rarity: "rare", need: null, price: ["coin", 2300] },
    { id: "a_010", slot: 10, rarity: "rare", need: null, price: ["coin", 3500] },
    { id: "a_011", slot: 11, rarity: "epic", need: null, price: ["diamond", 60] },
    { id: "a_012", slot: 12, rarity: "epic", need: null, price: ["diamond", 90] },
    { id: "a_013", slot: 13, rarity: "epic", need: null, price: ["diamond", 130] },
    { id: "a_014", slot: 14, rarity: "epic", need: null, price: ["diamond", 180] },
    { id: "a_015", slot: 15, rarity: "epic", need: null, price: ["diamond", 250] },
    { id: "a_016", slot: 16, rarity: "legendary", need: null, price: ["diamond", 340] },
    { id: "a_017", slot: 17, rarity: "legendary", need: null, price: ["diamond", 460] },
    { id: "a_018", slot: 18, rarity: "legendary", need: null, price: ["diamond", 620] },
    { id: "a_019", slot: 19, rarity: "mythic", need: null, price: ["diamond", 820] },
    { id: "a_020", slot: 20, rarity: "mythic", need: null, price: ["diamond", 1100] },
  ],
};
const DEFAULT_TITLE = "t_recruit";
const DEFAULT_FRAME = "f_basic";
const DEFAULT_AVATAR = "a_001";
const COSMETIC_KINDS = ["title", "frame", "avatar"];

/** Legacy integer avatar id of an avatar cosmetic (a_001 -> 0); unknown -> 0. */
function avatarIndex(id) {
  const i = COSMETICS.avatar.findIndex((c) => c.id === id);
  return i < 0 ? 0 : i;
}

/** Achievements the server can check itself (ids = the game's mission ids). Only these can be pinned to the showcase. */
const BADGES = {
  zombie_exterminator: ["zombies", [500, 2500, 10000, 40000]],
  earth_defender: ["levelsCompleted", [1, 2, 3, 5]],
  elite_commander: ["level", [3, 5, 8, 12]],
  galactic_warrior: ["power", [1000, 2500, 5000, 8000]],
  social_commander: ["friends", [1, 5, 15, 30]],
  generous_commander: ["giftsSent", [5, 25, 100, 300]],
};

function catalogId(id, kind) {
  return typeof id === "string" && COSMETICS[kind].some((c) => c.id === id) ? id : "";
}

const meets = (need, stats) => Array.isArray(need) && need.every(([k, v]) => (k === "rank" ? stats.rank > 0 && stats.rank <= v : Number.isFinite(stats[k]) && stats[k] >= v));

function earnedBadges(stats) {
  const out = [];
  if (stats.victories >= 1) out.push("a_first_victory");
  for (const group of Object.keys(BADGES)) {
    const [k, tiers] = BADGES[group];
    tiers.forEach((v, i) => { if (stats[k] >= v) out.push("a_" + group + "_" + (i + 1)); });
  }
  return out;
}

async function cosmeticStats(deps, me, profile, sets) {
  const [entry, sent] = await Promise.all([deps.boardEntry(me), deps.getPlayer(me, [KEY.sent])]);
  const st = sentOf(sent[KEY.sent] ? sent[KEY.sent].value : null, deps.now());
  const n = (k) => (isInt(profile[k], 0, STATS[k]) ? profile[k] : -1);
  return { zombies: n("zombies"), levelsCompleted: n("levelsCompleted"), level: n("level"), power: n("power"), victories: n("victories"),
    friends: sets.friends.size, giftsSent: st.totalSent, rank: entry && entry.rank > 0 ? entry.rank : -1 };
}

/** Owned = everything earned before plus everything earned now (written back when it grew). */
async function syncCosmetics(deps, me, profile, sets) {
  const stats = await cosmeticStats(deps, me, profile, sets);
  for (let i = 0; i < 4; i++) {
    const item = (await deps.getPlayer(me, [KEY.cosmetics]))[KEY.cosmetics];
    const v = item && item.value && typeof item.value === "object" ? item.value : {};
    const valid = (id) => COSMETIC_KINDS.some((k) => catalogId(id, k));
    const owned = Array.isArray(v.owned) ? v.owned.filter(valid) : [];
    const unlockedAt = v.unlockedAt && typeof v.unlockedAt === "object" ? Object.assign({}, v.unlockedAt) : {};
    const newly = [];
    for (const kind of COSMETIC_KINDS) {
      for (const c of COSMETICS[kind]) {
        if (owned.includes(c.id) || !meets(c.need, stats)) continue; // need null (purchase-only) never auto-grants
        owned.push(c.id);
        if (c.need.length) newly.push(c.id);
        unlockedAt[c.id] = iso(deps.now());
      }
    }
    const result = { owned, unlockedAt, newly, stats, badges: earnedBadges(stats) };
    if (item && owned.length === (Array.isArray(v.owned) ? v.owned.length : -1)) return result;
    try {
      await deps.setPlayer(me, [lockItem(KEY.cosmetics, { v: 1, owned, unlockedAt }, item)]);
      return result;
    } catch (e) {
      if (!isConflict(e)) throw e;
    }
  }
  return null;
}

/** Compare-and-swap edit of the caller's own soc_profile. */
async function patchProfile(deps, me, edit) {
  for (let i = 0; i < 4; i++) {
    const item = (await deps.getPlayer(me, [KEY.profile]))[KEY.profile];
    if (!item || !validProfile(item.value)) return null;
    const profile = Object.assign({}, item.value);
    edit(profile);
    profile.rev = (profile.rev || 0) + 1;
    try {
      await deps.setPlayer(me, [{ key: KEY.profile, value: profile, writeLock: item.writeLock }]);
      return profile;
    } catch (e) {
      if (!isConflict(e)) throw e;
    }
  }
  return null;
}

function cosmeticView(profile, sync) {
  return { owned: sync.owned, unlockedAt: sync.unlockedAt, newly: sync.newly, badges: sync.badges, stats: sync.stats,
    equipped: { title: catalogId(profile.title, "title") || DEFAULT_TITLE, frame: catalogId(profile.frame, "frame") || DEFAULT_FRAME,
      avatar: catalogId(profile.avatar, "avatar") || DEFAULT_AVATAR },
    showcase: Array.isArray(profile.showcase) ? profile.showcase.filter((b) => sync.badges.includes(b)) : [] };
}

async function cosmetics(deps, me, p) {
  if (!(await consume(deps, me, ["cosmetic"]))) return fail("rate_limited");
  const profile = await readProfile(deps, me);
  if (!profile) return fail("profile_required");
  const sync = await syncCosmetics(deps, me, profile, relationSets(await deps.relationships(me, false), me));
  return sync ? ok(cosmeticView(profile, sync)) : fail("conflict");
}

/** Server-side cosmetic purchase. Coins and diamonds are device-authoritative in this build, so the server cannot debit a trusted balance:
 * it refuses rather than grant on a client claim of payment (see Docs/Cosmetics/PREMIUM_COSMETICS_IMPLEMENTATION_REPORT.md). */
async function cosmeticBuy(deps, me, p) {
  const id = p && typeof p.id === "string" ? p.id : "";
  const item = COSMETICS.avatar.concat(COSMETICS.frame).find((c) => c.id === id);
  if (!item) return fail("invalid_cosmetic");
  return fail("wallet_not_trusted");
}

async function equip(deps, me, p) {
  const keys = Object.keys(p);
  if (keys.length === 0 || keys.some((k) => !["title", "frame", "avatar", "showcase"].includes(k))) return fail("invalid_equip");
  if (p.avatar !== undefined && typeof p.avatar !== "string") return fail("invalid_equip");
  if (p.title !== undefined && typeof p.title !== "string") return fail("invalid_equip");
  if (p.frame !== undefined && typeof p.frame !== "string") return fail("invalid_equip");
  if (p.showcase !== undefined && (!Array.isArray(p.showcase) || p.showcase.length > CONFIG.showcaseSize || p.showcase.some((x) => typeof x !== "string")
    || new Set(p.showcase).size !== p.showcase.length)) return fail("invalid_equip");
  if (!(await consume(deps, me, ["cosmetic"]))) return fail("rate_limited");
  const profile = await readProfile(deps, me);
  if (!profile) return fail("profile_required");
  const sync = await syncCosmetics(deps, me, profile, relationSets(await deps.relationships(me, false), me));
  if (!sync) return fail("conflict");
  if (p.title !== undefined && (!catalogId(p.title, "title") || !sync.owned.includes(p.title))) return fail("not_owned");
  if (p.frame !== undefined && (!catalogId(p.frame, "frame") || !sync.owned.includes(p.frame))) return fail("not_owned");
  if (p.avatar !== undefined && (!catalogId(p.avatar, "avatar") || !sync.owned.includes(p.avatar))) return fail("not_owned");
  if (p.showcase !== undefined && p.showcase.some((b) => !sync.badges.includes(b))) return fail("not_unlocked");
  const saved = await patchProfile(deps, me, (x) => {
    if (p.title !== undefined) x.title = p.title;
    if (p.frame !== undefined) x.frame = p.frame;
    if (p.avatar !== undefined) { x.avatar = p.avatar; x.avatarId = avatarIndex(p.avatar); }
    if (p.showcase !== undefined) x.showcase = p.showcase.slice();
  });
  return saved ? ok(cosmeticView(saved, sync), "equipped") : fail("conflict");
}

// ---------------------------------------------------------------- rankings

function rankStateOf(raw, nowMs) {
  const v = raw && typeof raw === "object" && !Array.isArray(raw) ? raw : {};
  return { v: 1, last: isInt(v.last, 0, STATS.zombies) ? v.last : -1, wk: isInt(v.wk, 0, 100000) ? v.wk : -1, wBase: isInt(v.wBase, 0, STATS.zombies) ? v.wBase : 0,
    mo: typeof v.mo === "string" ? v.mo : "", mBase: isInt(v.mBase, 0, STATS.zombies) ? v.mBase : 0,
    sub: v.sub && typeof v.sub === "object" && !Array.isArray(v.sub) ? Object.assign({}, v.sub) : {} };
}

/** Scores of one profile update. Weekly / monthly zombies = total minus the total last seen before that period began. */
function rankScores(profile, r, nowMs) {
  const B = CONFIG.boards;
  const out = [];
  const week = weekIndex(nowMs), month = monthOf(nowMs);
  const z = isInt(profile.zombies, 0, STATS.zombies) ? profile.zombies : -1;
  if (z >= 0) {
    if (r.wk !== week) { r.wBase = r.last >= 0 && r.last <= z ? r.last : z; r.wk = week; }
    if (r.mo !== month) { r.mBase = r.last >= 0 && r.last <= z ? r.last : z; r.mo = month; }
    if (r.wBase > z) r.wBase = z; // the device save went back (new device): never a negative period score
    if (r.mBase > z) r.mBase = z;
    r.last = z;
    out.push([B.zombies.alltime, "a", z], [B.zombies.weekly, "w" + week, z - r.wBase], [B.zombies.monthly, month, z - r.mBase]);
  }
  const pw = isInt(profile.power, 0, STATS.power) ? profile.power : -1;
  if (pw >= 0) out.push([B.power.alltime, "a", pw], [B.power.weekly, "w" + week, pw], [B.power.monthly, month, pw]);
  return out.filter(([, , score]) => score > 0);
}

/** Best effort after a profile update: a missing board or a failed write never fails the update itself. */
async function submitRanks(deps, me, profile) {
  if ((profile.privacy || DEFAULT_PRIVACY).visibility === "private" || profile.displayName === "Commander") return 0;
  const now = deps.now();
  const item = (await deps.getPlayer(me, [KEY.rank]))[KEY.rank];
  const r = rankStateOf(item ? item.value : null, now);
  let written = 0;
  for (const [board, period, score] of rankScores(profile, r, now)) {
    if (r.sub[board] === period + ":" + score) continue;
    try {
      await deps.addScore(board, me, score);
      r.sub[board] = period + ":" + score;
      written++;
    } catch (e) {
      if (statusOf(e) !== 404) r.sub[board] = ""; // retried with the next update
    }
  }
  try { await deps.setPlayer(me, [lockItem(KEY.rank, r, item)]); } catch (e) { if (!isConflict(e)) throw e; }
  return written;
}

function resetsAt(period, nowMs) {
  if (period === "weekly") return iso(nextWeekMs(nowMs));
  if (period === "monthly") return iso(nextMonthMs(nowMs));
  return "";
}

/** One row. A private, unsafe or unregistered commander keeps the place but shows no identity. */
async function rankRow(deps, me, sets, row) {
  const profile = await readProfile(deps, row.id);
  const state = stateOf(sets, row.id, me);
  const hidden = !profile || state === "blocked" || profile.displayName === "Commander"
    || (state !== "self" && (profile.privacy || DEFAULT_PRIVACY).visibility === "private");
  if (hidden) return { rank: row.rank, score: row.score, self: state === "self", hidden: true, displayName: "Commander", handle: "", code: "", memberId: "",
    avatarId: 0, level: -1, title: "", frame: "", state: state === "self" ? "self" : "none" };
  return { rank: row.rank, score: row.score, self: state === "self", hidden: false, displayName: profile.displayName, handle: profile.handle, code: formatCode(profile.code),
    memberId: state === "none" ? "" : row.id, avatarId: profile.avatarId, level: statsVisible(profile, state) && isInt(profile.level, 0, STATS.level) ? profile.level : -1,
    title: catalogId(profile.title, "title"), frame: catalogId(profile.frame, "frame") || DEFAULT_FRAME, state };
}

/** Standard competition ranking (1, 2, 2, 4) for the friends list. */
function competitionRank(rows) {
  rows.sort((a, b) => b.score - a.score);
  rows.forEach((r, i) => { r.rank = i > 0 && rows[i - 1].score === r.score ? rows[i - 1].rank : i + 1; });
  return rows;
}

async function ranking(deps, me, p) {
  const category = p.category, period = p.period === undefined ? "alltime" : p.period, scope = p.scope === undefined ? "global" : p.scope;
  const offset = p.offset === undefined ? 0 : p.offset;
  const board = CONFIG.boards[category] && typeof period === "string" ? CONFIG.boards[category][period] : undefined;
  if (typeof board !== "string") return fail("unsupported_board");
  if (!["global", "friends"].includes(scope) || !isInt(offset, 0, CONFIG.rankMaxOffset) || offset % CONFIG.rankPage !== 0) return fail("invalid_query");
  if (!(await consume(deps, me, ["rank"]))) return fail("rate_limited");
  const now = deps.now();
  const sets = relationSets(await deps.relationships(me, false), me);
  let rows;
  let next = -1;
  if (scope === "global") {
    const page = await deps.boardPage(board, offset, CONFIG.rankPage + 1);
    if (!Array.isArray(page)) return fail("service_unavailable");
    if (page.length > CONFIG.rankPage && offset + CONFIG.rankPage <= CONFIG.rankMaxOffset) next = offset + CONFIG.rankPage;
    rows = page.slice(0, CONFIG.rankPage).filter((r) => r && typeof r.playerId === "string" && Number.isFinite(r.score))
      .map((r) => ({ id: r.playerId, rank: Number.isInteger(r.rank) ? r.rank + 1 : -1, score: Math.round(r.score) }));
  } else {
    const ids = [me].concat(Array.from(sets.friends.keys()));
    const found = await mapLimited(ids, CONFIG.concurrency, async (id) => { const e = await deps.boardEntry(id, board); return e ? { id, score: e.score } : null; });
    rows = competitionRank(found.filter(Boolean));
  }
  const mine = await deps.boardEntry(me, board);
  const entries = await mapLimited(rows, CONFIG.concurrency, (row) => rankRow(deps, me, sets, row));
  const friendsMine = scope === "friends" ? rows.find((r) => r.id === me) : null;
  return ok({ category, period, scope, entries, nextOffset: next, serverTime: iso(now), resetsAt: resetsAt(period, now),
    me: { ranked: !!mine, known: mine !== undefined, rank: friendsMine ? friendsMine.rank : mine ? mine.rank : -1, score: mine ? mine.score : -1,
      globalRank: mine ? mine.rank : -1 },
    rewardsEnabled: CONFIG.rankRewardsEnabled === true });
}

module.exports = async ({ params, context, logger }) => {
  if (!context.playerId) return fail("unauthenticated");
  if (!CONFIG.enabledEnvironments.includes(context.environmentName)) return { status: "disabled", reason: "environment_not_enabled", dataJson: "{}" };
  const raw = params && typeof params.payloadJson === "string" ? params.payloadJson : "";
  if (raw.length > 4096) return fail("payload_too_large");
  let p;
  try { p = raw ? JSON.parse(raw) : {}; } catch (e) { return fail("bad_payload"); }
  if (!p || typeof p !== "object" || Array.isArray(p)) return fail("bad_payload");
  const deps = module.exports._deps || createDeps(context);
  const me = context.playerId;
  try {
    switch (params.action) {
      case "ensure":
      case "update": {
        const snapshot = parseSnapshot(p);
        if (!snapshot) return fail("invalid_snapshot");
        if (!(await consume(deps, me, ["update"]))) return fail("rate_limited");
        const r = await saveProfile(deps, me, snapshot, null);
        if (r.error) return fail(r.error);
        if (!r.stale) { try { await submitRanks(deps, me, r.profile); } catch (e) { logger.error("galactic_social rank submit failed: " + (statusOf(e) || "error")); } }
        return ok(ownView(me, r.profile), r.stale ? "stale_update" : r.created ? "created" : "updated");
      }
      case "privacy": {
        if (!(await consume(deps, me, ["privacy"]))) return fail("rate_limited");
        const mine = await readProfile(deps, me);
        if (!mine) return fail("profile_required");
        const privacy = parsePrivacy(p, mine.privacy);
        if (!privacy) return fail("invalid_privacy");
        const r = await saveProfile(deps, me, null, privacy);
        return r.error ? fail(r.error) : ok(ownView(me, r.profile), "updated");
      }
      case "search": return await search(deps, me, p);
      case "profile": return await getProfile(deps, me, p);
      case "send": return await send(deps, me, p);
      case "accept": return await accept(deps, me, p);
      case "decline": return await drop(deps, me, p, (s) => s.incoming, "request_not_found");
      case "cancel": return await drop(deps, me, p, (s) => s.outgoing, "request_not_found");
      case "remove": return await drop(deps, me, p, (s) => s.friends, "not_friends");
      case "block": return await block(deps, me, p);
      case "unblock": return await unblock(deps, me, p);
      case "overview": return await overview(deps, me, p);
      case "cards":
        if (!(await consume(deps, me, ["profile"]))) return fail("rate_limited");
        return ok({ cards: await cards(deps, me, p) });
      case "erase": return await erase(deps, me, p);
      case "gifts": return await gifts(deps, me, p);
      case "gift_send": return await giftSend(deps, me, p);
      case "gift_claim": return await giftClaim(deps, me, p);
      case "gift_ack": return await giftAck(deps, me, p);
      case "cosmetics": return await cosmetics(deps, me, p);
      case "equip": return await equip(deps, me, p);
      case "cosmetic_buy": return await cosmeticBuy(deps, me, p);
      case "ranking": return await ranking(deps, me, p);
      default: return fail("unknown_action");
    }
  } catch (err) {
    const status = statusOf(err);
    logger.error("galactic_social " + params.action + " failed: " + (status || (err && err.name) || "error"));
    return { status: "error", reason: status === 429 ? "rate_limited" : "service_unavailable", dataJson: "{}" };
  }
};

module.exports.params = { action: { type: "String", required: true }, payloadJson: { type: "String", required: false } };
module.exports._internal = { CONFIG, KEY, sha256, hmac, deriveCode, formatCode, parseCode, fold, displayName, parseSnapshot, parsePrivacy, relationSets, stateOf, cardOf,
  statsVisible, winningClaim, consumeBuckets, isUnsafe, DEFAULT_PRIVACY, dayOf, weekIndex, nextWeekMs, nextMonthMs, giftId, inboxOf, sentOf, trimInbox,
  COSMETICS, BADGES, meets, earnedBadges, rankScores, rankStateOf, competitionRank };
module.exports._deps = null;
