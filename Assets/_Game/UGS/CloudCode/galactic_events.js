/*
 * galactic_events - EVENTS, GAME MODES and LIVEOPS CONFIG (Phase 4).
 *
 * Identity  : the caller is ALWAYS context.playerId. No parameter can name another player.
 * Authority : this script owns the event schedule (recurring templates evaluated on SERVER time), attempts, battle sessions,
 *             score computation and every reward amount. The client only reports battle numbers; they are range-checked
 *             against the server clock and bounds (combat itself is client-side: NOT cheat-proof - competitive rewards stay OFF).
 * Storage   : Cloud Save PROTECTED player items (the owner can read, only the server writes):
 *               ev_state   { v, active, att, prog, results, done, pending, daily }  - one compare-and-swap write per mutation
 *               ev_limits  rate-limit buckets (compare-and-swap)
 * Wallet    : (Mail 4.0 economy, development) a player with an authoritative protected wallet_v1 gets the Gems of a grant paid
 *             INTO THE WALLET before the state write (once per wallet tx: per session for results, per milestone for claims);
 *             the grant then carries wallet { gems, after, rev } and the device applies only gems - wallet.gems.
 * Rewards   : a grant { tx, coins, gems, xp } is recorded in ev_state.pending in the SAME write that records the result / claim.
 *             The device adds it to its save once (transaction ledger) and acknowledges it ("ack"); every "events" answer
 *             returns unacknowledged grants (recovery). Separate services are never assumed atomic.
 * LiveOps   : DEFAULTS below; the Editor deploy tool (AlienDefense/LiveOps/3) may inject a validated override from
 *             Backend/UGS/LiveOps/liveops.development.json at the LIVEOPS_OVERRIDE marker. An invalid override is ignored.
 *
 * Params : action (STRING), payloadJson (STRING). Answer (strict client class SocialAnswer): { status, reason, dataJson }.
 */
const LIVEOPS_OVERRIDE = null; /*LIVEOPS_OVERRIDE*/

const DAY_MS = 86400000;
const MODE_KIND = { endless: 1, invasion: 2, boss: 3, daily: 4, gold: 5, tower: 6, cosmic: 7 };

const DEFAULTS = {
  enabledEnvironments: ["development"], // production needs owner approval + a release
  schema: 1,
  version: 1,
  minAppVersion: "0.0.0",
  flags: { events: true, survival: true, zombieInvasion: true, bossHunt: true, dailyChallenge: true, goldRush: true, towerChallenge: true,
    cosmicTreasure: true, weekend: true, eventMissions: true, onboarding: true, analytics: false, rankRewards: false },
  announcements: [],
  maintenance: { active: false, title: "", body: "", endsAt: 0 },
  unlocks: { events: 2, friends: 1, missions: 1, bossHunt: 3 },
  rules: { sessionGraceMs: 120000, completionGraceMs: 600000, claimWindowMs: DAY_MS, entryCloseMs: 300000, maxPending: 20, maxResults: 10,
    maxDone: 40, maxKillsPerSec: 4, minSecondsPerWave: 6, minBattleSeconds: 20, clientClockSlackSec: 20, goldRushDailyCap: 2000 },
  limits: { read: { n: 60, ms: 60000 }, write: { n: 30, ms: 60000 } },
  approvedModifiers: { enemy_hp: [100, 250], enemy_speed: [100, 140], enemy_damage: [100, 200], start_energy: [40, 100], max_towers: [2, 12],
    max_tower_level: [1, 5], elite_surge: [0, 3], wave_count: [50, 150], time_limit: [60, 1800] },
  // Trusted per-mode parameters. The ids must exist as GameModeDefinition assets in the client build (validator checks).
  modes: {
    endless_survival: { kind: 1, energyCost: 5, attempts: 5, maxMinutes: 45, targetWaves: 40, timeLimitSec: 0, difficulties: ["normal"],
      completion: { coinsPerWave: 15, xpPerWave: 10, maxCoins: 600, maxXp: 400 }, firstClear: { coins: 0, gems: 50, xp: 300 },
      milestones: [{ id: "s5k", score: 5000, coins: 150, gems: 0, xp: 100 }, { id: "s15k", score: 15000, coins: 300, gems: 5, xp: 200 },
        { id: "s30k", score: 30000, coins: 0, gems: 15, xp: 300 }, { id: "s50k", score: 50000, coins: 500, gems: 30, xp: 500 }] },
    zombie_invasion: { kind: 2, energyCost: 5, attempts: 3, maxMinutes: 30, targetWaves: 20, timeLimitSec: 0, difficulties: ["normal"],
      completion: { coinsPerWave: 20, xpPerWave: 12, maxCoins: 400, maxXp: 240 }, firstClear: { coins: 300, gems: 20, xp: 200 },
      milestones: [{ id: "i8k", score: 8000, coins: 200, gems: 0, xp: 100 }, { id: "i20k", score: 20000, coins: 0, gems: 15, xp: 200 }] },
    boss_hunt_overlord: { kind: 3, energyCost: 8, attempts: 3, maxMinutes: 12, targetWaves: 0, timeLimitSec: 300, difficulties: ["normal", "hard", "nightmare"],
      victory: { normal: { coins: 300, gems: 0, xp: 200 }, hard: { coins: 500, gems: 5, xp: 350 }, nightmare: { coins: 800, gems: 15, xp: 500 } },
      firstClearBy: { normal: { coins: 0, gems: 30, xp: 0 }, hard: { coins: 0, gems: 60, xp: 0 }, nightmare: { coins: 0, gems: 100, xp: 0 } },
      milestones: [] },
    boss_hunt_farm: { kind: 3, energyCost: 8, attempts: 3, maxMinutes: 12, targetWaves: 0, timeLimitSec: 300, difficulties: ["normal", "hard", "nightmare"],
      victory: { normal: { coins: 300, gems: 0, xp: 200 }, hard: { coins: 500, gems: 5, xp: 350 }, nightmare: { coins: 800, gems: 15, xp: 500 } },
      firstClearBy: { normal: { coins: 0, gems: 30, xp: 0 }, hard: { coins: 0, gems: 60, xp: 0 }, nightmare: { coins: 0, gems: 100, xp: 0 } },
      milestones: [] },
    daily_challenge_a: { kind: 4, energyCost: 5, attempts: 3, maxMinutes: 25, targetWaves: 12, timeLimitSec: 0, difficulties: ["normal"],
      dailyWin: { coins: 250, gems: 5, xp: 150 }, milestones: [] },
    daily_challenge_b: { kind: 4, energyCost: 5, attempts: 3, maxMinutes: 25, targetWaves: 10, timeLimitSec: 0, difficulties: ["normal"],
      dailyWin: { coins: 250, gems: 5, xp: 150 }, milestones: [] },
    daily_challenge_c: { kind: 4, energyCost: 5, attempts: 3, maxMinutes: 15, targetWaves: 0, timeLimitSec: 360, difficulties: ["normal"],
      dailyWin: { coins: 250, gems: 5, xp: 150 }, milestones: [] },
    gold_rush: { kind: 5, energyCost: 5, attempts: 3, maxMinutes: 15, targetWaves: 15, timeLimitSec: 600, difficulties: ["normal"],
      gold: { perKill: 3, perWave: 40, perBattleCap: 800 }, milestones: [] },
    tower_challenge_a: { kind: 6, energyCost: 5, attempts: 3, maxMinutes: 25, targetWaves: 12, timeLimitSec: 0, difficulties: ["normal"],
      victoryReward: { coins: 300, gems: 0, xp: 200 }, firstClear: { coins: 0, gems: 30, xp: 0 }, milestones: [] },
    tower_challenge_b: { kind: 6, energyCost: 5, attempts: 3, maxMinutes: 25, targetWaves: 12, timeLimitSec: 0, difficulties: ["normal"],
      victoryReward: { coins: 300, gems: 0, xp: 200 }, firstClear: { coins: 0, gems: 30, xp: 0 }, milestones: [] },
    cosmic_treasure: { kind: 7, energyCost: 6, attempts: 3, maxMinutes: 50, targetWaves: 15, // 50 (was 30): Mail 7.0 audit - a real 15-wave battle took 31-41 game minutes = WALL minutes at x1 (owner-approved dev trial)
      timeLimitSec: 0, difficulties: ["normal"],
      objectives: [
        { id: "ct_kill150", kind: 0, target: 150, coins: 200, gems: 0, xp: 100 },
        { id: "ct_wave10", kind: 1, target: 10, coins: 300, gems: 5, xp: 150 },
        { id: "ct_hp80", kind: 2, target: 80, coins: 0, gems: 20, xp: 200 },
        { id: "ct_boss", kind: 3, target: 1, coins: 400, gems: 10, xp: 200 },
        { id: "ct_upgrade6", kind: 4, target: 6, coins: 200, gems: 0, xp: 100 }],
      milestones: [] },
  },
  // Recurring templates evaluated on server time. recur: daily | weekly | weekend | every3days | window.
  events: [
    { id: "daily_challenge", version: 1, title: "DAILY CHALLENGE", category: "daily", recur: "daily", flag: "dailyChallenge", priority: 90, featured: false,
      minLevel: 1, requiredLevels: 2, rotation: ["daily_challenge_a", "daily_challenge_b", "daily_challenge_c"],
      modifierSets: [[{ id: "enemy_speed", value: 115 }], [{ id: "max_towers", value: 5 }, { id: "max_tower_level", value: 3 }], [{ id: "start_energy", value: 70 }, { id: "enemy_hp", value: 120 }]] },
    { id: "gold_rush", version: 1, title: "GOLD RUSH", category: "daily", recur: "daily", flag: "goldRush", priority: 60, featured: false,
      minLevel: 1, requiredLevels: 2, rotation: ["gold_rush"], modifierSets: [] },
    { id: "endless_survival", version: 1, title: "ENDLESS SURVIVAL", category: "weekly", recur: "weekly", flag: "survival", priority: 80, featured: true,
      minLevel: 1, requiredLevels: 2, rotation: ["endless_survival"], modifierSets: [], leaderboard: "galactic_survival_weekly" },
    { id: "boss_hunt", version: 1, title: "ALIEN BOSS HUNT", category: "weekly", recur: "weekly", flag: "bossHunt", priority: 85, featured: true,
      minLevel: 1, requiredLevels: 3, rotation: ["boss_hunt_overlord", "boss_hunt_farm"], modifierSets: [] },
    { id: "tower_challenge", version: 1, title: "TOWER CHALLENGE", category: "weekly", recur: "weekly", flag: "towerChallenge", priority: 50, featured: false,
      minLevel: 1, requiredLevels: 3, rotation: ["tower_challenge_a", "tower_challenge_b"], modifierSets: [[{ id: "max_towers", value: 6 }]] },
    { id: "zombie_invasion", version: 1, title: "ZOMBIE INVASION", category: "special", recur: "every3days", flag: "zombieInvasion", priority: 70, featured: false,
      minLevel: 1, requiredLevels: 2, rotation: ["zombie_invasion"], modifierSets: [[{ id: "wave_count", value: 125 }]] },
    { id: "weekend_madness", version: 1, title: "WEEKEND MADNESS", category: "weekend", recur: "weekend", flag: "weekend", priority: 95, featured: true,
      minLevel: 1, requiredLevels: 2, rotation: ["endless_survival", "gold_rush", "zombie_invasion"],
      modifierSets: [[{ id: "enemy_hp", value: 130 }, { id: "wave_count", value: 120 }], [{ id: "enemy_speed", value: 120 }]] },
    { id: "cosmic_treasure", version: 1, title: "COSMIC TREASURE", category: "special", recur: "window", flag: "cosmicTreasure", priority: 75, featured: false,
      minLevel: 1, requiredLevels: 2, rotation: ["cosmic_treasure"], modifierSets: [], startsAt: "2026-11-26T00:00:00Z", endsAt: "2026-12-10T00:00:00Z" },
  ],
};

const KEY = { state: "ev_state", limits: "ev_limits" };
const SESSION_ID = /^s[0-9a-f]{16}$/;
const TX_ID = /^ev_[0-9a-f]{16}$/;
const INSTANCE_ID = /^[a-z_]{3,32}@[A-Za-z0-9-]{4,16}$/;

// ---------------------------------------------------------------- config validation + merge

const isInt = (v, lo, hi) => Number.isInteger(v) && v >= lo && v <= hi;
const isObj = (v) => !!v && typeof v === "object" && !Array.isArray(v);
const reward = (r) => isObj(r) && isInt(r.coins || 0, 0, 100000) && isInt(r.gems || 0, 0, 1000) && isInt(r.xp || 0, 0, 100000);

/** Problems of a full config (empty = valid). Used for the defaults (tests) and any injected override. */
function validateConfig(c) {
  const p = [];
  if (!isObj(c)) return ["config is not an object"];
  if (c.schema !== 1) p.push("unsupported schema");
  if (!isInt(c.version, 0, 1e9)) p.push("bad version");
  if (typeof c.minAppVersion !== "string" || !/^\d{1,4}(\.\d{1,4}){0,2}$/.test(c.minAppVersion)) p.push("bad minAppVersion");
  if (!isObj(c.flags) || Object.values(c.flags).some((v) => typeof v !== "boolean")) p.push("bad flags");
  if (c.flags && c.flags.rankRewards === true) p.push("rankRewards cannot be enabled by config (needs server validation work + owner approval)");
  if (!isObj(c.unlocks) || ["events", "friends", "missions", "bossHunt"].some((k) => !isInt(c.unlocks[k], 0, 20))) p.push("bad unlocks");
  if (!Array.isArray(c.announcements) || c.announcements.length > 5) p.push("bad announcements");
  else for (const a of c.announcements) if (!isObj(a) || typeof a.id !== "string" || typeof a.title !== "string" || a.title.length > 300 || typeof a.body !== "string" || a.body.length > 300) p.push("bad announcement");
  if (!isObj(c.maintenance) || typeof c.maintenance.active !== "boolean") p.push("bad maintenance");
  if (!isObj(c.modes)) p.push("bad modes");
  else for (const [id, m] of Object.entries(c.modes)) {
    if (!/^[a-z0-9_]{3,40}$/.test(id)) p.push("bad mode id " + id);
    if (!isObj(m) || !isInt(m.kind, 1, 7)) { p.push(id + ": bad kind"); continue; }
    if (!isInt(m.energyCost, 0, 30) || !isInt(m.attempts, 1, 20) || !isInt(m.maxMinutes, 2, 90)) p.push(id + ": bad cost / attempts / duration");
    if (!isInt(m.targetWaves, 0, 100) || !isInt(m.timeLimitSec, 0, 1800)) p.push(id + ": bad waves / time limit");
    if (!Array.isArray(m.difficulties) || m.difficulties.length === 0 || m.difficulties.some((d) => !["normal", "hard", "nightmare"].includes(d))) p.push(id + ": bad difficulties");
    if (!Array.isArray(m.milestones)) p.push(id + ": milestones missing");
    else {
      let last = 0;
      for (const ms of m.milestones) {
        if (!isObj(ms) || typeof ms.id !== "string" || !isInt(ms.score, 1, 1e7) || ms.score <= last || !reward(ms)) p.push(id + ": bad milestone");
        else last = ms.score;
      }
    }
    for (const k of ["firstClear", "dailyWin", "victoryReward"]) if (m[k] !== undefined && !reward(m[k])) p.push(id + ": bad " + k);
    for (const k of ["victory", "firstClearBy"]) if (m[k] !== undefined && (!isObj(m[k]) || Object.values(m[k]).some((r) => !reward(r)))) p.push(id + ": bad " + k);
    if (m.kind === 7 && (!Array.isArray(m.objectives) || m.objectives.length === 0 || m.objectives.some((o) => !isObj(o) || typeof o.id !== "string" || !isInt(o.kind, 0, 4) || !isInt(o.target, 1, 100000) || !reward(o)))) p.push(id + ": bad objectives");
    if (m.kind === 5 && (!isObj(m.gold) || !isInt(m.gold.perKill, 0, 100) || !isInt(m.gold.perWave, 0, 1000) || !isInt(m.gold.perBattleCap, 0, 10000))) p.push(id + ": bad gold");
  }

  if (!Array.isArray(c.events)) p.push("bad events");
  else {
    const ids = new Set();
    for (const e of c.events) {
      if (!isObj(e) || !/^[a-z_]{3,32}$/.test(e.id || "")) { p.push("bad event id"); continue; }
      if (ids.has(e.id)) p.push("duplicate event " + e.id); // one template per id: instances of a template never overlap
      ids.add(e.id);
      if (!["daily", "weekly", "weekend", "every3days", "window"].includes(e.recur)) p.push(e.id + ": bad recur");
      if (!Array.isArray(e.rotation) || e.rotation.length === 0 || e.rotation.some((m) => !c.modes || !c.modes[m])) p.push(e.id + ": rotation references an unknown mode");
      if (!Array.isArray(e.modifierSets) || e.modifierSets.some((s) => !Array.isArray(s) || s.some((m) => !isObj(m) || !c.approvedModifiers[m.id] || !isInt(m.value, c.approvedModifiers[m.id][0], c.approvedModifiers[m.id][1])))) p.push(e.id + ": modifier not approved / out of range");
      if (!c.flags || typeof c.flags[e.flag] !== "boolean") p.push(e.id + ": unknown flag");
      if (!isInt(e.version, 1, 1e6) || !isInt(e.requiredLevels, 0, 50) || !isInt(e.minLevel, 1, 500)) p.push(e.id + ": bad version / requirements");
      if (e.recur === "window") {
        const s = Date.parse(e.startsAt), en = Date.parse(e.endsAt);
        if (!Number.isFinite(s) || !Number.isFinite(en) || en <= s || en - s > 60 * DAY_MS) p.push(e.id + ": bad window");
      }
    }
  }

  return p;
}

/** DEFAULTS with the override's whitelisted top-level sections; an invalid result falls back to DEFAULTS. */
function buildConfig(override, log) {
  if (!override) return DEFAULTS;
  if (!isObj(override)) { if (log) log("galactic_events: LiveOps override ignored (not an object)"); return DEFAULTS; }
  const merged = Object.assign({}, DEFAULTS);
  for (const k of ["version", "minAppVersion", "flags", "announcements", "maintenance", "unlocks", "modes", "events"]) if (override[k] !== undefined) merged[k] = override[k];
  const problems = validateConfig(merged);
  if (problems.length > 0) { if (log) log("galactic_events: LiveOps override ignored: " + problems.slice(0, 3).join("; ")); return DEFAULTS; }
  return merged;
}

// ---------------------------------------------------------------- schedule (server time)

const dayIndex = (ms) => Math.floor(ms / DAY_MS);
const dayKey = (ms) => new Date(ms).toISOString().slice(0, 10);
const weekIndex = (ms) => Math.floor((dayIndex(ms) + 3) / 7); // weeks start Monday 00:00 UTC
const weekStart = (w) => (7 * w - 3) * DAY_MS;

function hash64(text) {
  let a = 0x811c9dc5, b = 0x01000193 ^ 0x5bd1e995;
  for (let i = 0; i < text.length; i++) {
    const c = text.charCodeAt(i);
    a = Math.imul(a ^ c, 0x01000193) >>> 0;
    b = Math.imul(b ^ c, 0x5bd1e995) >>> 0;
    b = (b ^ (b >>> 13)) >>> 0;
  }
  return (a.toString(16).padStart(8, "0") + b.toString(16).padStart(8, "0"));
}

/** The instance of a template that contains nowMs, or the next one (upcoming), plus the previous one (claim window). */
function instancesOf(t, nowMs) {
  const at = (start, end, period, n) => ({ start, end, period, n });
  switch (t.recur) {
    case "daily": { const d = dayIndex(nowMs); return { current: at(d * DAY_MS, (d + 1) * DAY_MS, dayKey(d * DAY_MS), d), previous: at((d - 1) * DAY_MS, d * DAY_MS, dayKey((d - 1) * DAY_MS), d - 1) }; }
    case "weekly": { const w = weekIndex(nowMs); return { current: at(weekStart(w), weekStart(w + 1), "w" + w, w), previous: at(weekStart(w - 1), weekStart(w), "w" + (w - 1), w - 1) }; }
    case "weekend": {
      const w = weekIndex(nowMs);
      const s = weekStart(w) + 5 * DAY_MS; // Saturday 00:00
      const cur = nowMs >= s ? at(s, s + 2 * DAY_MS, "wk" + w, w) : at(s, s + 2 * DAY_MS, "wk" + w, w); // this week's (upcoming before Sat)
      return { current: cur, previous: at(s - 7 * DAY_MS, s - 5 * DAY_MS, "wk" + (w - 1), w - 1) };
    }
    case "every3days": {
      const d = dayIndex(nowMs);
      const start = d - (((d % 3) + 3) % 3); // active on days divisible by 3, upcoming on the others
      const active = d === start;
      const next = active ? start : start + 3;
      return { current: at(next * DAY_MS, (next + 1) * DAY_MS, "d" + next, next), previous: at(start * DAY_MS, (start + 1) * DAY_MS, "d" + start, start) };
    }
    case "window": {
      const s = Date.parse(t.startsAt), e = Date.parse(t.endsAt);
      const key = "x" + dayKey(s).replace(/-/g, "");
      return { current: at(s, e, key, 0), previous: null };
    }
    default: return { current: null, previous: null };
  }
}

function describe(t, inst, cfg) {
  if (!inst) return null;
  const modeId = t.rotation[((inst.n % t.rotation.length) + t.rotation.length) % t.rotation.length];
  const sets = t.modifierSets || [];
  const modifiers = sets.length > 0 ? sets[((inst.n % sets.length) + sets.length) % sets.length] : [];
  const instanceId = t.id + "@" + inst.period;
  return { t, mode: cfg.modes[modeId], modeId, modifiers, instanceId, start: inst.start, end: inst.end,
    entryDeadline: inst.end - cfg.rules.entryCloseMs, claimDeadline: inst.end + cfg.rules.claimWindowMs,
    seed: parseInt(hash64(instanceId).slice(0, 8), 16) & 0x7fffffff };
}

function findInstance(cfg, instanceId, nowMs) {
  if (typeof instanceId !== "string" || !INSTANCE_ID.test(instanceId)) return null;
  const id = instanceId.slice(0, instanceId.indexOf("@"));
  const t = cfg.events.find((e) => e.id === id);
  if (!t) return null;
  const { current, previous } = instancesOf(t, nowMs);
  for (const inst of [current, previous]) {
    const d = describe(t, inst, cfg);
    if (d && d.instanceId === instanceId) return d;
  }
  return null;
}

// ---------------------------------------------------------------- player state

function stateOf(raw, nowMs, cfg) {
  const s = isObj(raw) && raw.v === 1 ? raw : { v: 1 };
  s.active = isObj(s.active) && SESSION_ID.test(s.active.sid || "") ? s.active : null;
  s.att = isObj(s.att) ? s.att : {};
  s.prog = isObj(s.prog) ? s.prog : {};
  s.results = isObj(s.results) ? s.results : {};
  s.done = Array.isArray(s.done) ? s.done : [];
  s.pending = Array.isArray(s.pending) ? s.pending.filter((g) => isObj(g) && TX_ID.test(g.tx || "")) : [];
  s.daily = isObj(s.daily) && s.daily.day === dayKey(nowMs) ? s.daily : { day: dayKey(nowMs), gold: 0 };
  // prune: attempts of other days, progress whose claim window ended a week ago, old results
  const today = dayKey(nowMs);
  for (const k of Object.keys(s.att)) if (!k.endsWith("|" + today)) delete s.att[k];
  for (const [k, pr] of Object.entries(s.prog)) if (!isObj(pr) || !Number.isFinite(pr.end) || pr.end + cfg.rules.claimWindowMs + 7 * DAY_MS < nowMs) delete s.prog[k];
  const ids = Object.keys(s.results);
  if (ids.length > cfg.rules.maxResults) {
    ids.sort((a, b) => (s.results[a].at || 0) - (s.results[b].at || 0));
    for (const k of ids.slice(0, ids.length - cfg.rules.maxResults)) delete s.results[k];
  }
  if (s.done.length > cfg.rules.maxDone) s.done = s.done.slice(-cfg.rules.maxDone);
  return s;
}

const progOf = (s, d) => s.prog[d.instanceId] || (s.prog[d.instanceId] = { best: 0, bestWave: 0, clears: 0, ms: [], fc: [], obj: [], end: d.end });

function addGrant(total, r, scale) {
  if (!r) return;
  const k = scale === undefined ? 1 : scale;
  total.coins += Math.max(0, Math.floor((r.coins || 0) * k));
  total.gems += Math.max(0, Math.floor((r.gems || 0) * k));
  total.xp += Math.max(0, Math.floor((r.xp || 0) * k));
}

// ---------------------------------------------------------------- scoring (same formula as GameModeRuntime.EstimateScore)

function scoreOf(kind, r, victory, timeLeft) {
  let score;
  switch (kind) {
    case 1: case 2: score = r.waves * 1000 + r.kills * 10 + (victory ? 5000 : 0); break;
    case 3: score = victory ? 10000 + Math.max(0, Math.floor(timeLeft)) * 10 : (100 - r.bossHpPct) * 60; break;
    case 5: score = r.kills * 10 + r.waves * 300; break;
    case 7: score = r.objectives * 2000 + r.kills * 5; break;
    default: score = victory ? 5000 + r.baseHpPct * 20 + r.kills * 5 : r.waves * 300 + r.kills * 5;
  }
  return Math.max(0, Math.min(score, 10000000));
}

function objectiveDone(o, r, victory) {
  switch (o.kind) {
    case 0: return r.kills >= o.target;
    case 1: return r.waves >= o.target;
    case 2: return victory && r.baseHpPct >= o.target;
    case 3: return r.bosses >= o.target;
    case 4: return r.upgrades >= o.target;
    default: return false;
  }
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

// ---------------------------------------------------------------- deps (Cloud Save + Leaderboards)

function statusOf(err) {
  return err && err.response && err.response.status ? err.response.status : 0;
}

function createDeps(context) {
  const { DataApi } = require("@unity-services/cloud-save-1.4");
  const { LeaderboardsApi } = require("@unity-services/leaderboards-2.0");
  const cs = new DataApi(context);
  const boards = new LeaderboardsApi(context);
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
    async addScore(boardId, playerId, score) {
      await boards.addLeaderboardPlayerScore(project, boardId, playerId, { score });
    },
    async deletePlayer(playerId, key) {
      try { await cs.deleteProtectedItem(key, project, playerId); } catch (e) { if (statusOf(e) !== 404) throw e; }
    },
  };
}

// ---------------------------------------------------------------- operations

const ok = (data, reason) => ({ status: "ok", reason: reason || "", dataJson: JSON.stringify(data || {}) });
const fail = (reason, data) => ({ status: "rejected", reason, dataJson: JSON.stringify(data || {}) });
const isConflict = (e) => [409, 404].includes(statusOf(e));

// ---- server wallet (same record as galactic_wallet.js / galactic_mail.js - keep identical; its replay ids use FNV-1a 64) ----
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

/** Pays Gems into the caller's wallet, each part ONCE per wallet tx (compare-and-swap). parts = [{ tx, gems }].
 *  Returns null when the player has no authoritative wallet, else { gems, after, rev } (total of the parts + CURRENT balance).
 *  Throws on storage failure: the caller must then write nothing (a retry pays only the parts still missing). */
async function payWallet(deps, me, parts, src) {
  const due = parts.filter((x) => x.gems > 0);
  if (due.length === 0) return null;
  for (let i = 0; i < WALLET.attempts; i++) {
    const item = (await deps.getPlayer(me, [WALLET.key]))[WALLET.key];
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
    const total = due.reduce((n, x) => n + x.gems, 0);
    if (!changed) return { gems: total, after: w.gems, rev: w.rev };
    w.updatedAt = now;
    while (w.txOrder.length > WALLET.maxTx) { const old = w.txOrder.shift(); delete w.tx[old]; w.seen.push(walletHash64(old)); }
    if (w.seen.length > WALLET.maxSeen) w.seen.splice(0, w.seen.length - WALLET.maxSeen);
    try {
      await deps.setPlayer(me, [lockItem(WALLET.key, w, item)]);
      return { gems: total, after: w.gems, rev: w.rev };
    } catch (e) {
      if (!isConflict(e)) throw e;
    }
  }
  throw Object.assign(new Error("wallet busy"), { response: { status: 409 } });
}
const lockItem = (key, value, item) => (item ? { key, value, writeLock: item.writeLock } : { key, value });

function consumeBuckets(stored, name, nowMs, limits) {
  const b = isObj(stored) ? Object.assign({}, stored) : {};
  const lim = limits[name];
  const cur = isObj(b[name]) && nowMs - b[name].t < lim.ms ? b[name] : { t: nowMs, n: 0 };
  if (cur.n >= lim.n) return null;
  b[name] = { t: cur.t, n: cur.n + 1 };
  return b;
}

async function consume(deps, me, name, cfg) {
  for (let i = 0; i < 4; i++) {
    const item = (await deps.getPlayer(me, [KEY.limits]))[KEY.limits];
    const next = consumeBuckets(item ? item.value : null, name, deps.now(), cfg.limits);
    if (!next) return false;
    try {
      await deps.setPlayer(me, [lockItem(KEY.limits, next, item)]);
      return true;
    } catch (e) {
      if (!isConflict(e)) throw e;
    }
  }
  return false;
}

function configView(cfg, nowMs) {
  return { schema: cfg.schema, version: cfg.version, serverNow: nowMs, minAppVersion: cfg.minAppVersion, flags: cfg.flags,
    announcements: cfg.announcements, maintenance: cfg.maintenance, unlocks: cfg.unlocks };
}

function rewardView(r) {
  return { coins: (r && r.coins) || 0, gems: (r && r.gems) || 0, xp: (r && r.xp) || 0 };
}

function completionPreview(m) {
  switch (m.kind) {
    case 1: case 2: return { coins: m.completion.maxCoins, gems: 0, xp: m.completion.maxXp };
    case 3: return rewardView(m.victory.normal);
    case 4: return rewardView(m.dailyWin);
    case 5: return { coins: m.gold.perBattleCap, gems: 0, xp: 0 };
    case 6: return rewardView(m.victoryReward);
    case 7: { const t = { coins: 0, gems: 0, xp: 0 }; for (const o of m.objectives) addGrant(t, o); return t; }
    default: return { coins: 0, gems: 0, xp: 0 };
  }
}

function eventView(d, s, cfg, nowMs) {
  const m = d.mode;
  const pr = s.prog[d.instanceId] || { best: 0, bestWave: 0, clears: 0, ms: [], fc: [] };
  const flagOn = cfg.flags.events === true && cfg.flags[d.t.flag] === true;
  const reachedUnclaimed = m.milestones.some((x) => pr.best >= x.score && !pr.ms.includes(x.id));
  let state;
  if (!flagOn) state = "disabled";
  else if (nowMs < d.start) state = "upcoming";
  else if (nowMs < d.end) state = "active";
  else if (reachedUnclaimed && nowMs < d.claimDeadline) state = "claimable";
  else if (pr.clears > 0 || pr.best > 0) state = "completed";
  else state = "expired";
  const used = s.att[d.instanceId + "|" + dayKey(nowMs)] || 0;
  const fcReward = m.firstClear || (m.firstClearBy ? m.firstClearBy.normal : null);
  return {
    instanceId: d.instanceId, eventId: d.t.id, eventVersion: d.t.version, modeId: d.modeId, kind: m.kind, category: d.t.category, title: d.t.title,
    startsAt: d.start, endsAt: d.end, entryDeadline: d.entryDeadline, claimDeadline: d.claimDeadline, state, priority: d.t.priority, featured: d.t.featured === true,
    minLevel: d.t.minLevel, requiredLevels: d.t.requiredLevels, locked: false, lockReason: "", energyCost: m.energyCost, attemptsPerDay: m.attempts,
    attemptsUsed: used, attemptsLeft: Math.max(0, m.attempts - used), difficulties: m.difficulties, modifiers: d.modifiers,
    milestones: m.milestones.map((x) => ({ id: x.id, score: x.score, coins: x.coins, gems: x.gems, xp: x.xp, reached: pr.best >= x.score, claimed: pr.ms.includes(x.id) })),
    firstClear: rewardView(fcReward), firstClearDone: pr.fc.length > 0, completion: completionPreview(m), best: pr.best, bestWave: pr.bestWave, clears: pr.clears,
    leaderboardId: d.t.leaderboard || "", configVersion: cfg.version,
  };
}

function eventsList(cfg, s, nowMs) {
  const out = [];
  for (const t of cfg.events) {
    const { current, previous } = instancesOf(t, nowMs);
    const cur = describe(t, current, cfg);
    if (cur && nowMs < cur.claimDeadline) out.push(eventView(cur, s, cfg, nowMs));
    const prev = describe(t, previous, cfg);
    if (prev && prev.instanceId !== (cur && cur.instanceId) && nowMs >= prev.end && nowMs < prev.claimDeadline && s.prog[prev.instanceId]) {
      const v = eventView(prev, s, cfg, nowMs);
      if (v.state === "claimable") out.push(v);
    }
  }
  out.sort((a, b) => b.priority - a.priority);
  return out;
}

function ticketView(a) {
  return { sessionId: a.sid, instanceId: a.inst, eventId: a.ev, eventVersion: a.evv, modeId: a.mode, kind: a.kind, configVersion: a.cfg, difficulty: a.diff,
    seed: a.seed, modifiers: a.mods, timeLimitSec: a.tl, targetWaves: a.tw, energyCost: a.cost, startedAt: a.at, expiresAt: a.exp };
}

async function readState(deps, me, cfg) {
  const item = (await deps.getPlayer(me, [KEY.state]))[KEY.state];
  return { item, s: stateOf(item ? structuredCloneSafe(item.value) : null, deps.now(), cfg) };
}

function structuredCloneSafe(v) {
  return v === undefined || v === null ? v : JSON.parse(JSON.stringify(v));
}

async function events(deps, me, cfg) {
  if (!(await consume(deps, me, "read", cfg))) return fail("rate_limited");
  const now = deps.now();
  const { s } = await readState(deps, me, cfg);
  return ok({ serverNow: now, dayKey: dayKey(now), weekKey: "w" + weekIndex(now), events: cfg.flags.events ? eventsList(cfg, s, now) : [],
    pending: s.pending, active: s.active ? ticketView(s.active) : null, hasActive: !!s.active });
}

const versionLess = (a, b) => {
  const x = String(a || "0").split(".").map((n) => parseInt(n, 10) || 0), y = String(b || "0").split(".").map((n) => parseInt(n, 10) || 0);
  for (let i = 0; i < 3; i++) if ((x[i] || 0) !== (y[i] || 0)) return (x[i] || 0) < (y[i] || 0);
  return false;
};

async function start(deps, me, p, cfg) {
  if (!cfg.flags.events) return fail("events_disabled");
  if (typeof p.appVersion !== "string" || p.appVersion.length > 16) return fail("bad_payload");
  if (versionLess(p.appVersion, cfg.minAppVersion)) return fail("update_required");
  if (cfg.maintenance.active && (!cfg.maintenance.endsAt || cfg.maintenance.endsAt > deps.now())) return fail("maintenance");
  if (!isInt(p.playerLevel, 1, 500) || !isInt(p.levelsCompleted, 0, 500)) return fail("bad_payload");
  if (!(await consume(deps, me, "write", cfg))) return fail("rate_limited");
  for (let i = 0; i < 5; i++) {
    const now = deps.now();
    const d = findInstance(cfg, p.instanceId, now);
    if (!d || !d.mode) return fail("event_not_found");
    if (cfg.flags[d.t.flag] !== true) return fail("event_disabled");
    if (now < d.start) return fail("event_not_started");
    if (now >= d.entryDeadline) return fail("entry_closed");
    const diff = typeof p.difficulty === "string" ? p.difficulty : "normal";
    if (!d.mode.difficulties.includes(diff)) return fail("difficulty_not_available");
    // requirements: client-reported numbers (range-checked) - see the trust notes in the header
    if (p.levelsCompleted < d.t.requiredLevels || p.playerLevel < d.t.minLevel) return fail("requirements_not_met");
    const { item, s } = await readState(deps, me, cfg);
    const attKey = d.instanceId + "|" + dayKey(now);
    const used = s.att[attKey] || 0;
    if (used >= d.mode.attempts) return fail("no_attempts");
    if (s.active) { s.done.push({ sid: s.active.sid, r: "replaced", at: now }); s.active = null; } // one battle at a time
    s.att[attKey] = used + 1;
    const sid = "s" + hash64(me + "|" + d.instanceId + "|" + now + "|" + used + "|" + s.done.length);
    const tl = d.modifiers.find((m) => m.id === "time_limit");
    const exp = Math.min(now + d.mode.maxMinutes * 60000 + cfg.rules.sessionGraceMs, d.end + cfg.rules.completionGraceMs);
    s.active = { sid, inst: d.instanceId, ev: d.t.id, evv: d.t.version, mode: d.modeId, kind: d.mode.kind, cfg: cfg.version, diff, seed: d.seed,
      mods: d.modifiers, tl: tl ? tl.value : d.mode.timeLimitSec, tw: d.mode.targetWaves, cost: d.mode.energyCost, at: now, exp, end: d.end };
    progOf(s, d);
    try {
      await deps.setPlayer(me, [lockItem(KEY.state, s, item)]);
      return ok({ ticket: ticketView(s.active), serverNow: now }, "started");
    } catch (e) {
      if (!isConflict(e)) throw e;
    }
  }
  return fail("conflict");
}

function parseReport(p) {
  const r = { waves: p.waves, kills: p.kills, bosses: p.bosses, bossHpPct: p.bossHpPct, seconds: p.seconds, baseHpPct: p.baseHpPct, towersBuilt: p.towersBuilt, upgrades: p.upgrades };
  if (!isInt(r.waves, 0, 100) || !isInt(r.kills, 0, 100000) || !isInt(r.bosses, 0, 100) || !isInt(r.bossHpPct, 0, 100) || !isInt(r.seconds, 0, 6000) ||
    !isInt(r.baseHpPct, 0, 100) || !isInt(r.towersBuilt, 0, 500) || !isInt(r.upgrades, 0, 2000)) return null;
  if (!["victory", "defeat", "timeout"].includes(p.outcome)) return null;
  if (!Array.isArray(p.objectives) || p.objectives.length > 10 || p.objectives.some((o) => typeof o !== "string" || o.length > 40)) return null;
  r.outcome = p.outcome;
  return r;
}


/** Highest battle speed a player can choose (GameSpeedController allowed speeds { 1, 2 }; a test compares them). Battle numbers
 *  are GAME time: at x2 a player legitimately reports up to 2 game seconds per real second - checks against the server clock
 *  allow exactly that and nothing more (Mail 6.0: real QA found every x2 event result refused as "seconds_exceed_server_clock"). */
const MAX_GAME_SPEED = 2;

/** Plausibility against the SERVER clock (the client cannot stretch time): seconds, waves and kills per second. Game-time
 *  quantities are bounded by real elapsed time x MAX_GAME_SPEED (x2 is a normal player choice). */
function plausible(r, a, nowMs, cfg) {
  const elapsed = (nowMs - a.at) / 1000;
  const gameElapsed = elapsed * MAX_GAME_SPEED;
  const R = cfg.rules;
  if (r.seconds > gameElapsed + R.clientClockSlackSec) return "seconds_exceed_server_clock";
  if (r.outcome === "victory" && elapsed < R.minBattleSeconds) return "too_fast";
  if (a.tw > 0 && r.waves > a.tw) return "too_many_waves";
  if (r.waves > Math.floor(gameElapsed / R.minSecondsPerWave) + 1) return "waves_too_fast";
  if (r.kills > Math.floor(gameElapsed * R.maxKillsPerSec) + 30) return "kills_too_fast";
  if (a.kind === 3 && r.outcome === "victory" && r.bossHpPct !== 0) return "boss_alive";
  return "";
}

async function finish(deps, me, p, cfg) {
  if (typeof p.sessionId !== "string" || !SESSION_ID.test(p.sessionId)) return fail("bad_payload");
  const r = parseReport(p);
  if (!r) return fail("bad_payload");
  if (!(await consume(deps, me, "write", cfg))) return fail("rate_limited");
  for (let i = 0; i < 5; i++) {
    const now = deps.now();
    const { item, s } = await readState(deps, me, cfg);
    const stored = s.results[p.sessionId];
    if (stored) return stored.invalid ? fail("invalid_result") : ok({ result: stored.view, pending: s.pending, serverNow: now }, "already_finished");
    const a = s.active;
    if (!a || a.sid !== p.sessionId) return fail("session_not_found");
    const mode = cfg.modes[a.mode];
    const d = findInstance(cfg, a.inst, Math.min(now, a.end - 1)) || findInstance(cfg, a.inst, a.at);
    s.active = null;
    s.done.push({ sid: a.sid, r: "finished", at: now });
    let answer;
    if (!mode || !d || now > a.exp) {
      s.results[a.sid] = { at: now, invalid: true, why: "expired" };
      answer = fail("session_expired");
    } else {
      const why = plausible(r, a, now, cfg);
      if (why) {
        s.results[a.sid] = { at: now, invalid: true, why };
        answer = fail("invalid_result");
      } else {
        answer = settle(s, a, d, mode, r, p, now, cfg, me);
      }
    }

    const g = answer.status === "ok" ? answer.view.grant : null;
    if (g && g.gems > 0) {
      // a wallet failure throws = TRANSIENT (status error / service_unavailable): nothing written, the session stays active,
      // the client keeps the finish and re-sends it
      const paid = await payWallet(deps, me, [{ tx: "evw:" + g.tx, gems: g.gems }], "event:" + a.mode);
      if (paid) g.wallet = paid; // same object as the pending entry
    }

    try {
      await deps.setPlayer(me, [lockItem(KEY.state, s, item)]);
    } catch (e) {
      if (!isConflict(e)) throw e;
      continue;
    }

    if (answer.status === "ok" && answer.board && answer.board.id) {
      try { await deps.addScore(answer.board.id, me, answer.board.score); } catch (e) { /* missing board / transient: best effort, never fails the finish */ }
    }

    if (answer.status === "ok") {
      try { await creditSeasonXp(deps, me, "ev:" + a.sid, seasonXpFor(mode.kind, r.outcome === "victory", r.waves), now); } catch (e) { /* best effort */ }
    }

    return answer.status === "ok" ? ok({ result: answer.view, pending: s.pending, serverNow: now }, "finished") : answer;
  }
  return fail("conflict");
}

/** Score, best, milestones reached and the completion grant (recorded as pending in the same write). */
function settle(s, a, d, mode, r, p, now, cfg, me) {
  const victory = r.outcome === "victory";
  const pr = progOf(s, d);
  const objectives = mode.kind === 7 ? mode.objectives.filter((o) => objectiveDone(o, r, victory)) : [];
  const timeLeft = a.tl > 0 ? a.tl - r.seconds : 0;
  const score = scoreOf(mode.kind, Object.assign({ objectives: objectives.length }, r), victory, timeLeft);
  const before = pr.best;
  const firstClear = victory && pr.clears === 0;
  pr.best = Math.max(pr.best, score);
  pr.bestWave = Math.max(pr.bestWave, r.waves);
  if (victory) pr.clears += 1;
  const total = { coins: 0, gems: 0, xp: 0 };
  switch (mode.kind) {
    case 1: case 2:
      total.coins += Math.min(mode.completion.maxCoins, r.waves * mode.completion.coinsPerWave);
      total.xp += Math.min(mode.completion.maxXp, r.waves * mode.completion.xpPerWave);
      if (victory && !pr.fc.includes("normal")) { addGrant(total, mode.firstClear); pr.fc.push("normal"); }
      break;
    case 3:
      if (victory) {
        addGrant(total, mode.victory[a.diff]);
        if (!pr.fc.includes(a.diff)) { addGrant(total, mode.firstClearBy[a.diff]); pr.fc.push(a.diff); }
      }
      break;
    case 4:
      if (victory && !pr.fc.includes("daily")) { addGrant(total, mode.dailyWin); pr.fc.push("daily"); } // first win of this challenge only
      break;
    case 5: {
      const g = mode.gold;
      const earned = Math.min(g.perBattleCap, r.kills * g.perKill + r.waves * g.perWave);
      const room = Math.max(0, cfg.rules.goldRushDailyCap - s.daily.gold);
      const coins = Math.min(earned, room);
      s.daily.gold += coins;
      total.coins += coins;
      break;
    }
    case 6:
      if (victory) {
        addGrant(total, mode.victoryReward);
        if (!pr.fc.includes("normal")) { addGrant(total, mode.firstClear); pr.fc.push("normal"); }
      }
      break;
    case 7:
      for (const o of objectives) if (!pr.obj.includes(o.id)) { addGrant(total, o); pr.obj.push(o.id); } // each treasure once per event
      break;
    default: break;
  }

  const view = { sessionId: a.sid, outcome: r.outcome, score, best: pr.best, newBest: score > before, firstClear,
    milestonesReached: mode.milestones.filter((x) => before < x.score && pr.best >= x.score).map((x) => x.id), grant: null, hasGrant: false,
    attemptsLeft: Math.max(0, mode.attempts - (s.att[a.inst + "|" + dayKey(now)] || 0)) };
  if (total.coins + total.gems + total.xp > 0) {
    const grant = { tx: "ev_" + hash64(me + "|" + a.sid), coins: total.coins, gems: total.gems, xp: total.xp, source: a.mode, at: now };
    if (!s.pending.some((g) => g.tx === grant.tx)) s.pending.push(grant);
    if (s.pending.length > cfg.rules.maxPending) s.pending = s.pending.slice(-cfg.rules.maxPending);
    view.grant = grant;
    view.hasGrant = true;
  }

  // kind / mode / kills / waves let galactic_clans verify a contribution from this record (never from client numbers)
  s.results[a.sid] = { at: now, view, kind: mode.kind, mode: a.mode, kills: r.kills, waves: r.waves };
  const board = d.t.leaderboard && score > 0 ? { id: d.t.leaderboard, score } : null;
  return { status: "ok", view, board };
}

/** Season XP of a settled event battle (server-known numbers only). */
function seasonXpFor(kind, victory, waves) {
  return Math.min(300, 40 + (victory ? 60 : 0) + Math.min(100, waves * 5) + (kind === 3 && victory ? 100 : 0));
}

/** Account deletion: removes this module's records of the caller (nothing else). */
async function erase(deps, me) {
  await deps.deletePlayer(me, KEY.state);
  await deps.deletePlayer(me, KEY.limits);
  return ok({ erased: true });
}

async function claim(deps, me, p, cfg) {
  if (!(await consume(deps, me, "write", cfg))) return fail("rate_limited");
  for (let i = 0; i < 5; i++) {
    const now = deps.now();
    const d = findInstance(cfg, p.instanceId, now);
    if (!d || !d.mode) return fail("event_not_found");
    if (now >= d.claimDeadline) return fail("claim_closed");
    const { item, s } = await readState(deps, me, cfg);
    const pr = s.prog[d.instanceId];
    if (!pr) return fail("nothing_to_claim");
    const due = d.mode.milestones.filter((x) => pr.best >= x.score && !pr.ms.includes(x.id));
    if (due.length === 0) return fail("nothing_to_claim");
    const total = { coins: 0, gems: 0, xp: 0 };
    for (const x of due) { addGrant(total, x); pr.ms.push(x.id); }
    const grant = { tx: "ev_" + hash64(me + "|" + d.instanceId + "|" + due.map((x) => x.id).join(",")), coins: total.coins, gems: total.gems, xp: total.xp,
      source: "milestone:" + d.t.id, at: now };
    if (grant.gems > 0) {
      // wallet failure throws = TRANSIENT: nothing written, the milestones stay claimable
      const paid = await payWallet(deps, me, due.map((x) => ({ tx: "evm:" + d.instanceId + ":" + x.id, gems: x.gems || 0 })), "event_milestone:" + d.t.id);
      if (paid) grant.wallet = paid;
    }
    s.pending.push(grant);
    if (s.pending.length > cfg.rules.maxPending) s.pending = s.pending.slice(-cfg.rules.maxPending);
    try {
      await deps.setPlayer(me, [lockItem(KEY.state, s, item)]);
      return ok({ grant, hasGrant: true, pending: s.pending, serverNow: now }, "claimed");
    } catch (e) {
      if (!isConflict(e)) throw e;
    }
  }
  return fail("conflict");
}

async function ack(deps, me, p, cfg) {
  const txs = Array.isArray(p.txIds) ? p.txIds : [];
  if (txs.length === 0 || txs.length > cfg.rules.maxPending || txs.some((x) => typeof x !== "string" || !TX_ID.test(x))) return fail("invalid_transaction");
  if (!(await consume(deps, me, "write", cfg))) return fail("rate_limited");
  for (let i = 0; i < 5; i++) {
    const { item, s } = await readState(deps, me, cfg);
    const before = s.pending.length;
    s.pending = s.pending.filter((g) => !txs.includes(g.tx));
    if (s.pending.length === before) return ok({ acknowledged: 0 }, "already_acknowledged");
    try {
      await deps.setPlayer(me, [lockItem(KEY.state, s, item)]);
      return ok({ acknowledged: before - s.pending.length });
    } catch (e) {
      if (!isConflict(e)) throw e;
    }
  }
  return fail("conflict");
}

async function abandon(deps, me, p, cfg) {
  if (typeof p.sessionId !== "string" || !SESSION_ID.test(p.sessionId)) return fail("bad_payload");
  if (!(await consume(deps, me, "write", cfg))) return fail("rate_limited");
  for (let i = 0; i < 5; i++) {
    const now = deps.now();
    const { item, s } = await readState(deps, me, cfg);
    if (!s.active || s.active.sid !== p.sessionId) return ok({ acknowledged: 0 }, "not_active");
    s.done.push({ sid: s.active.sid, r: "abandoned", at: now }); // the attempt is NOT refunded
    s.results[s.active.sid] = { at: now, invalid: true, why: "abandoned" };
    s.active = null;
    try {
      await deps.setPlayer(me, [lockItem(KEY.state, s, item)]);
      return ok({ acknowledged: 1 }, "abandoned");
    } catch (e) {
      if (!isConflict(e)) throw e;
    }
  }
  return fail("conflict");
}

module.exports = async ({ params, context, logger }) => {
  if (!context.playerId) return fail("unauthenticated");
  const cfg = module.exports._config || buildConfig(LIVEOPS_OVERRIDE, (m) => logger.warning(m));
  if (!cfg.enabledEnvironments.includes(context.environmentName)) return { status: "disabled", reason: "environment_not_enabled", dataJson: "{}" };
  const raw = params && typeof params.payloadJson === "string" ? params.payloadJson : "";
  if (raw.length > 2048) return fail("payload_too_large");
  let p;
  try { p = raw ? JSON.parse(raw) : {}; } catch (e) { return fail("bad_payload"); }
  if (!isObj(p)) return fail("bad_payload");
  const deps = module.exports._deps || createDeps(context);
  const me = context.playerId;
  try {
    switch (params.action) {
      case "config": return ok(configView(cfg, deps.now()));
      case "events": return await events(deps, me, cfg);
      case "start": return await start(deps, me, p, cfg);
      case "finish": return await finish(deps, me, p, cfg);
      case "claim": return await claim(deps, me, p, cfg);
      case "ack": return await ack(deps, me, p, cfg);
      case "abandon": return await abandon(deps, me, p, cfg);
      case "erase": return p.confirm === "DELETE" ? await erase(deps, me) : fail("confirmation_required");
      default: return fail("unknown_action");
    }
  } catch (err) {
    const status = statusOf(err);
    logger.error("galactic_events " + params.action + " failed: " + (status || (err && err.name) || "error"));
    return { status: "error", reason: status === 429 ? "rate_limited" : "service_unavailable", dataJson: "{}" };
  }
};

module.exports.params = { action: { type: "String", required: true }, payloadJson: { type: "String", required: false } };
module.exports._internal = { MAX_GAME_SPEED, WALLET, payWallet, walletHash64, DEFAULTS, KEY, validateConfig, buildConfig, instancesOf, describe, findInstance, stateOf, scoreOf, objectiveDone, plausible,
  parseReport, hash64, dayKey, weekIndex, weekStart, eventsList, settle, SEASON_XP, seasonAt, creditSeasonXp, seasonXpFor };
module.exports._deps = null;
module.exports._config = null;
