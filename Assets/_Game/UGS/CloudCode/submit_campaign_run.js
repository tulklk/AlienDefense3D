/*
 * submit_campaign_run - trusted Galactic campaign score submission (Cloud Code JavaScript).
 * Deployed from the Unity Editor (Deployment window) or the UGS CLI. Unit tests: node --test Backend/UGS/CloudCode/tests
 *
 * The client sends RAW run values only: runId, levelId, victory, hpPercent, combatSeconds, formulaVersion,
 * clientVersion. Any other field (playerId, score, leaderboardId...) is ignored. Identity = context.playerId.
 *
 * STATE MODEL (Cloud Save PROTECTED player data: the player can read it, only a server can write it)
 *   gcr_<runId>              one IMMUTABLE record per accepted improvement {v, f, level, score, hp, s, at}.
 *                            Source of truth. Concurrent requests write DIFFERENT keys, so nothing can be overwritten;
 *                            a resend of the same run writes the same key with the same facts (idempotent).
 *   galactic_campaign_state  DERIVED summary {v, f, best, total, boardScore, synced, updatedAt}; rebuilt from the
 *                            gcr_ records on every call, informational only (may lag, never trusted for decisions).
 *   best(level) = max score of its gcr_ records; campaign = sum of bests (only rises, cannot be farmed).
 *
 * LEADERBOARD SYNC (Cloud Save and Leaderboards are separate services - no shared transaction)
 *   Every call recomputes the campaign total from the records, reads the board entry and writes the ABSOLUTE total if
 *   the board is behind ("Best score" board: a stale lower write can never lower it). The answer says synced=true only
 *   when the board holds the total, so the client keeps the run queued until then; its resend is a "duplicate" that
 *   re-syncs. Covers: record saved but board write failed, board written but response lost, retries, app killed.
 *
 * Honest security level: input validation, server-side scoring, replay protection, API rate limiting, campaign order.
 * NOT server-authoritative: victory, HP and duration are still reported by the client.
 *
 * APIs (cloud-code-sdk-documentation.cloud.unity3d.com):
 *   leaderboards-2.0: getLeaderboardPlayerScore(projectId, leaderboardId, playerId, includeMetadata?),
 *                     addLeaderboardPlayerScore(projectId, leaderboardId, playerId, { score, metadata })
 *   cloud-save-1.4:   getProtectedItems(projectId, playerId, keys?, after?), setProtectedItem(projectId, playerId, { key, value, writeLock? })
 *   new XxxApi(context) authenticates with the service token.
 */

const CONFIG = {
  // Environments where this script writes. Add "production" only for the approved production release.
  enabledEnvironments: ["development", "production"], // production approved by the owner 2026-11-21
  boardId: "galactic_campaign_alltime",
  summaryKey: "galactic_campaign_state",
  recordPrefix: "gcr_",
  formulaVersion: 2,
  maxAcceptedPerHour: 30, // API protection only; offline batches of real wins fit easily
  maxCombatSeconds: 4 * 3600,
  maxPayloadChars: 1024,
  maxListPages: 50,
  // Run tickets (start_campaign_run). "enforce": an improvement needs a ticket of the same run + level and enough REAL
  // time since the server-timed start; "observe": checked and stamped on the record (t: 1/0) but never refused - for
  // clients that do not request tickets yet; "off": ignored. Production stays "observe" until the owner approves.
  ticketsKey: "galactic_run_tickets",
  ticketModes: { development: "enforce", production: "observe" },
  maxGameSpeed: 2, // combatSeconds is GAME time; the game runs at x1 / x2
  durationSlackSeconds: 30,
};

// Keep in sync with LeaderboardConfig.asset (LevelScoreRule). Add level_06+ here when they ship.
const LEVELS = {
  level_01: { order: 1, base: 1000, minSeconds: 60 },
  level_02: { order: 2, base: 1400, minSeconds: 60 },
  level_03: { order: 3, base: 1800, minSeconds: 60 },
  level_04: { order: 4, base: 2300, minSeconds: 60 },
  level_05: { order: 5, base: 3000, minSeconds: 600 },
};

// Integer formulas, identical to LeaderboardScoring.RunScore (v1) / RunScoreV2 (v2) in the Unity client.
const FORMULAS = {
  1: (base, hp) => base + hp * 10 + (hp === 100 ? 500 : 0),
  2: (base, hp) => base + Math.floor((base * hp) / 200) + (hp === 100 ? Math.floor(base / 4) : 0),
};

const RUN_ID_PATTERN = /^[A-Za-z0-9_-]{8,64}$/;
const HOUR_MS = 3600 * 1000;

const has = (obj, key) => Object.prototype.hasOwnProperty.call(obj, key);
const levelIdForOrder = (order) => Object.keys(LEVELS).find((id) => LEVELS[id].order === order);

function runScore(version, levelId, hp) {
  const f = FORMULAS[version];
  const rule = LEVELS[levelId];
  return f && rule ? f(rule.base, hp) : 0;
}

/** Validates the client params. Returns { input } or { error, status }. Never trusts types. */
function validate(params) {
  const p = params && typeof params === "object" ? params : {};
  let size = 0;
  try {
    size = JSON.stringify(p).length;
  } catch (e) {
    size = Infinity;
  }
  if (size > CONFIG.maxPayloadChars) return { status: "rejected", error: "payload_too_large" };
  if (p.formulaVersion !== CONFIG.formulaVersion) {
    return { status: "outdated_client", error: "formula_mismatch:" + typeof p.formulaVersion + ":" + String(p.formulaVersion).slice(0, 12) };
  }
  if (typeof p.runId !== "string" || !RUN_ID_PATTERN.test(p.runId)) return { status: "rejected", error: "bad_run_id" };
  if (typeof p.levelId !== "string" || !has(LEVELS, p.levelId)) return { status: "rejected", error: "unknown_level" };
  if (p.victory !== true) return { status: "rejected", error: "not_a_victory" };
  const rule = LEVELS[p.levelId];
  if (!Number.isInteger(p.hpPercent) || p.hpPercent < 0 || p.hpPercent > 100) return { status: "rejected", error: "bad_hp" };
  if (!Number.isInteger(p.combatSeconds) || p.combatSeconds < rule.minSeconds || p.combatSeconds > CONFIG.maxCombatSeconds) {
    return { status: "rejected", error: "implausible_duration" };
  }
  return { input: { runId: p.runId, levelId: p.levelId, hp: p.hpPercent, seconds: p.combatSeconds } };
}

/** Validated view of the stored records (anything malformed is ignored, never trusted). */
function readRecords(items) {
  const records = [];
  for (const item of items) {
    const r = item && item.value;
    if (!r || typeof r !== "object" || !has(LEVELS, r.level) || !Number.isSafeInteger(r.score)) continue;
    const max = runScore(r.f, r.level, 100);
    if (r.score <= 0 || (max > 0 && r.score > max)) continue;
    records.push({ key: item.key, level: r.level, score: r.score, f: r.f, at: Number.isFinite(r.at) ? r.at : 0 });
  }
  return records;
}

/** best per level (current formula only - a formula change starts a new season of records). */
function bestPerLevel(records, formulaVersion) {
  const best = {};
  for (const r of records) {
    if (r.f !== formulaVersion) continue;
    if (!best[r.level] || r.score > best[r.level]) best[r.level] = r.score;
  }
  return best;
}

function campaignTotal(best) {
  let total = 0;
  for (const id of Object.keys(best || {})) if (has(LEVELS, id)) total += Math.max(0, best[id] | 0);
  return total;
}

/** Pure decision. Returns { status, reason?, requiredLevelId?, retryAfterSeconds?, record? }. */
function decide(records, input, nowMs, formulaVersion) {
  const key = CONFIG.recordPrefix + input.runId;
  if (records.some((r) => r.key === key)) return { status: "duplicate" };

  const best = bestPerLevel(records, formulaVersion);
  const rule = LEVELS[input.levelId];
  if (rule.order > 1) {
    const previous = levelIdForOrder(rule.order - 1);
    if (!best[previous]) return { status: "needs_replay", reason: "campaign_order", requiredLevelId: previous };
  }

  const score = runScore(formulaVersion, input.levelId, input.hp);
  if (!Number.isSafeInteger(score) || score <= 0 || score > runScore(formulaVersion, input.levelId, 100)) {
    return { status: "rejected", reason: "score_bounds" };
  }
  if (score <= (best[input.levelId] || 0)) return { status: "not_improved" };

  const recent = records.filter((r) => nowMs - r.at < HOUR_MS);
  if (recent.length >= CONFIG.maxAcceptedPerHour) {
    const oldest = Math.min(...recent.map((r) => r.at));
    return { status: "throttled", reason: "hourly_limit", retryAfterSeconds: Math.max(60, Math.ceil((HOUR_MS - (nowMs - oldest)) / 1000)) };
  }

  return {
    status: "accepted",
    record: { key, value: { v: 1, f: formulaVersion, level: input.levelId, score, hp: input.hp, s: input.seconds, at: nowMs } },
  };
}

// ------------------------------------------------------------------ Galactic Season (separate from All-Time)
// Season = 28-day window from an epoch (UTC, server clock). Season score = sum over levels of the best run score THIS
// season (same integer formula; per-level best, so replaying Level 1 cannot farm points; nothing comes from purchases).
// State: protected `galactic_season_<S001>` { v, season, best: {level: score}, total, updatedAt } (writeLock) and one
// board per season `galactic_season_s001` (keepBest, NO reset: a closed season's board is its archive). Season work
// never changes the answer of this script: installed clients deserialize the answer strictly.
// Schedule (keep identical in get_galactic_season.js - a unit test compares them): fixed-length seasons from an
// epoch, decided by the SERVER clock. Development test schedule; the production epoch needs the owner's approval.
const SEASON = {
  enabledEnvironments: ["development"], // production: owner approval pending (Backend/UGS/ONLINE_2_0.md)
  // SERVER-SIDE REGISTRY, per environment: the schedule epoch and the ONLY boards a run may be credited to. A season
  // whose board is not listed here is "unavailable" (nothing credited, nothing shown) - the board id format alone is
  // never trusted, a future or foreign board can never be written. Keep identical in get_galactic_season.js and
  // get_friends_scores.js (unit tests compare all three) and Editor SeasonBoardTools.
  schedules: {
    development: { epochUtcMs: Date.UTC(2026, 10, 9), boards: ["galactic_season_s001", "galactic_season_s002", "galactic_season_s003"] },
    // production PROPOSAL (NOT approved, NOT active): epoch Date.UTC(2026, 11, 1) = 2026-12-01T00:00Z, boards s001 only.
  },
  // QA series (development ONLY, selected by the qaSeries param): 4-minute seasons + 1-minute grace on their own boards
  // (galactic_qa_q######, created by the lifecycle test), own Cloud Save keys and reward ledger - lets a live test run a
  // whole season lifecycle (active -> grace -> finalized -> rewards) without touching the real seasons or the clock.
  qaSchedules: {
    development: { epochUtcMs: Date.UTC(2026, 10, 23), lengthMs: 4 * 60 * 1000, graceMs: 60 * 1000, boardPrefix: "galactic_qa_q",
      keyPrefix: "galactic_qa_season_", idPrefix: "Q", tagWidth: 6, boardPattern: "^galactic_qa_q\\d{6}$", ledgerKey: "galactic_qa_season_rewards" },
  },
  epochUtcMs: Date.UTC(2026, 10, 9), // = schedules.development.epochUtcMs (kept for tests / tools)
  lengthDays: 28,
  // A run whose SERVER-timed start (run ticket) was before the season end still counts for that season when it is
  // submitted within the grace window (long Level 5 battles, short connection loss). Without a ticket the server
  // receive time decides. After the grace window the season is closed for good.
  graceMs: 6 * 3600 * 1000,
  boardPrefix: "galactic_season_", // one board per season: galactic_season_s001, _s002... (created ahead by the admin tool)
  keyPrefix: "galactic_season_",
  maxWriteAttempts: 5,
  settleMs: 800,
};

const DAY_MS = 24 * 3600 * 1000;

/** Season containing ms (number >= 1), or season 1 marked upcoming when ms is before the epoch. Seasons are
 * contiguous, fixed-length and never overlap: exactly one season contains any instant. */
function seasonFor(ms, schedule = SEASON.schedules.development) {
  const epoch = schedule.epochUtcMs;
  const len = schedule.lengthMs || SEASON.lengthDays * DAY_MS;
  const n = ms < epoch ? 1 : Math.floor((ms - epoch) / len) + 1;
  const start = epoch + (n - 1) * len;
  const tag = String(n).padStart(schedule.tagWidth || 3, "0");
  const boardId = (schedule.boardPrefix || SEASON.boardPrefix + "s") + tag;
  return { number: n, id: (schedule.idPrefix || "S") + tag, boardId, start, end: start + len, upcoming: ms < epoch,
    graceMs: schedule.graceMs || SEASON.graceMs, keyPrefix: schedule.keyPrefix || SEASON.keyPrefix,
    registered: Array.isArray(schedule.boards) ? schedule.boards.includes(boardId) : !!schedule.boardPattern && new RegExp(schedule.boardPattern).test(boardId) };
}

/** Real schedule of the environment, or (development only, qaSeries param) the isolated QA series. */
function scheduleFor(environment, qa) {
  return qa ? SEASON.qaSchedules[environment] : SEASON.schedules[environment];
}

/** Pure: the season a run is credited to, or null. startedAt = server ticket time (0 = unknown). The season is a
 * function of SERVER times only (protected ticket issue time, server clock) - no client field can move it. */
function creditSeason(startedAt, nowMs, schedule = SEASON.schedules.development) {
  if (!schedule) return null;
  const s = seasonFor(startedAt > 0 ? startedAt : nowMs, schedule);
  if (s.upcoming) return null;
  if (!s.registered) return null; // board not in the server registry: never written
  if (nowMs >= s.end + s.graceMs) return null; // that season is closed (finalized)
  if (startedAt > 0 && startedAt >= s.end) return null; // defensive
  return s;
}

/** Pure: the season value after this run, or null when it does not raise the season best of its level. */
function applySeasonRun(value, seasonId, levelId, score) {
  const current = value && value.season === seasonId && value.best && typeof value.best === "object" ? value.best : {};
  const best = {};
  for (const id of Object.keys(current)) if (has(LEVELS, id) && Number.isSafeInteger(current[id]) && current[id] > 0) best[id] = current[id];
  if (score <= (best[levelId] || 0)) return null;
  best[levelId] = score;
  return { v: 1, season: seasonId, best, total: campaignTotal(best) };
}

/** Never throws: season problems are logged and must not affect the All-Time answer. */
async function updateSeason(deps, context, input, ticketCheck, nowMs, logger) {
  if (!SEASON.enabledEnvironments.includes(context.environmentName)) return;
  const { projectId, playerId } = context;
  try {
    const season = creditSeason(ticketCheck.startedAt || 0, nowMs, scheduleFor(context.environmentName, context.qaSeries === true));
    if (!season) return; // before season 1, the run's season closed (grace over), or its board is not registered
    const score = runScore(CONFIG.formulaVersion, input.levelId, input.hp);
    const key = season.keyPrefix + season.id;
    let total = 0;
    for (let attempt = 0; attempt < SEASON.maxWriteAttempts; attempt++) {
      const item = await deps.readItem(projectId, playerId, key);
      const next = applySeasonRun(item && item.value, season.id, input.levelId, score);
      if (!next) {
        total = item && item.value && item.value.season === season.id && Number.isSafeInteger(item.value.total) ? item.value.total : 0;
        break;
      }
      if (ticketCheck.mode === "enforce" && !ticketCheck.verified) {
        logger.warning("season improvement refused", { reason: ticketCheck.reason });
        return;
      }
      try {
        await deps.writeItem(projectId, playerId, key, { ...next, updatedAt: nowMs }, item ? item.writeLock : undefined);
      } catch (err) {
        if (statusOf(err) === 409) continue;
        throw err;
      }
      if (!item) {
        // Blind first write of the month: a concurrent first write may land after ours - re-check once settled.
        await deps.sleep(SEASON.settleMs);
        const check = await deps.readItem(projectId, playerId, key);
        if (!check || !check.value || !check.value.best || (check.value.best[input.levelId] || 0) < score) continue;
      }
      total = next.total;
      break;
    }

    if (total > 0) {
      const boardScore = await deps.readSeasonBoardScore(projectId, season.boardId, playerId);
      if (boardScore < total) {
        await deps.writeSeasonBoard(projectId, season.boardId, playerId, total, { v: 1, season: season.id });
      }
    }
  } catch (err) {
    logger.error("season update failed", { status: statusOf(err) });
  }
}

/** Ticket check for an improvement. Returns { ok, verified, reason }. Pure. */
function checkTicket(ticketsValue, input, nowMs, mode) {
  if (mode === "off") return { ok: true, verified: false, reason: "tickets_off" };
  const list = ticketsValue && Array.isArray(ticketsValue.list) ? ticketsValue.list : [];
  const ticket = list.find((t) => t && t.run === input.runId);
  let reason = null;
  if (!ticket) reason = "ticket_required";
  else if (ticket.level !== input.levelId) reason = "ticket_level_mismatch";
  else if (!Number.isFinite(ticket.at) || !Number.isFinite(ticket.exp) || ticket.exp <= nowMs) reason = "ticket_expired";
  else {
    const elapsedSeconds = Math.max(0, (nowMs - ticket.at) / 1000);
    const possibleGameSeconds = elapsedSeconds * CONFIG.maxGameSpeed + CONFIG.durationSlackSeconds;
    if (input.seconds > possibleGameSeconds) reason = "duration_exceeds_ticket";
  }

  if (!reason) return { ok: true, verified: true, reason: null };
  return { ok: mode !== "enforce", verified: false, reason };
}

function mirror(best, formulaVersion) {
  return { v: 1, f: formulaVersion, levels: Object.keys(best).map((id) => ({ id, best: best[id] })) };
}

function statusOf(err) {
  return err && err.response ? err.response.status : 0;
}

function createDeps(context) {
  // Required lazily so the unit tests run without the Cloud Code runtime modules.
  const { LeaderboardsApi } = require("@unity-services/leaderboards-2.0");
  const { DataApi } = require("@unity-services/cloud-save-1.4");
  const leaderboards = new LeaderboardsApi(context); // service token
  const cloudSave = new DataApi(context); // service token
  return {
    async listItems(projectId, playerId) {
      const all = [];
      let after;
      for (let page = 0; page < CONFIG.maxListPages; page++) {
        const res = await cloudSave.getProtectedItems(projectId, playerId, undefined, after);
        const results = res && res.data && Array.isArray(res.data.results) ? res.data.results : [];
        all.push(...results);
        const next = res && res.data && res.data.links ? res.data.links.next : null;
        if (!next || results.length === 0) break;
        after = results[results.length - 1].key;
      }
      return all;
    },
    async putItem(projectId, playerId, key, value) {
      await cloudSave.setProtectedItem(projectId, playerId, { key, value });
    },
    async readBoardScore(projectId, playerId) {
      try {
        const res = await leaderboards.getLeaderboardPlayerScore(projectId, CONFIG.boardId, playerId);
        return res && res.data && Number.isFinite(res.data.score) ? res.data.score : 0;
      } catch (err) {
        if (statusOf(err) === 404) return 0; // no entry yet
        throw err;
      }
    },
    async writeBoard(projectId, playerId, score, metadata) {
      await leaderboards.addLeaderboardPlayerScore(projectId, CONFIG.boardId, playerId, { score, metadata });
    },
    // --- season (single key, writeLock)
    async readItem(projectId, playerId, key) {
      const res = await cloudSave.getProtectedItems(projectId, playerId, [key]);
      const results = res && res.data && Array.isArray(res.data.results) ? res.data.results : [];
      const item = results.find((r) => r && r.key === key);
      return item ? { value: item.value, writeLock: item.writeLock } : null;
    },
    async writeItem(projectId, playerId, key, value, writeLock) {
      await cloudSave.setProtectedItem(projectId, playerId, writeLock ? { key, value, writeLock } : { key, value });
    },
    sleep(ms) {
      return new Promise((resolve) => setTimeout(resolve, ms));
    },
    async readSeasonBoardScore(projectId, boardId, playerId) {
      try {
        const res = await leaderboards.getLeaderboardPlayerScore(projectId, boardId, playerId);
        return res && res.data && Number.isFinite(res.data.score) ? res.data.score : 0;
      } catch (err) {
        if (statusOf(err) === 404) return 0;
        throw err;
      }
    },
    async writeSeasonBoard(projectId, boardId, playerId, score, metadata) {
      await leaderboards.addLeaderboardPlayerScore(projectId, boardId, playerId, { score, metadata });
    },
  };
}

/** Brings the board up to the records' total. Returns { synced, total, boardScore }. Never throws. */
async function syncBoard(deps, projectId, playerId, records, formulaVersion, logger) {
  const best = bestPerLevel(records, formulaVersion);
  const total = campaignTotal(best);
  try {
    let boardScore = await deps.readBoardScore(projectId, playerId);
    if (total > 0 && boardScore < total) {
      await deps.writeBoard(projectId, playerId, total, mirror(best, formulaVersion));
      boardScore = total;
    }
    return { synced: boardScore >= total, total, boardScore, best };
  } catch (err) {
    logger.error("leaderboard sync failed", { status: statusOf(err) });
    return { synced: false, total, boardScore: -1, best };
  }
}

async function writeSummary(deps, projectId, playerId, sync, formulaVersion, nowMs) {
  try {
    await deps.putItem(projectId, playerId, CONFIG.summaryKey, {
      v: 1,
      f: formulaVersion,
      best: sync.best,
      total: sync.total,
      boardScore: sync.boardScore,
      synced: sync.synced,
      updatedAt: nowMs,
    });
  } catch (err) {
    // informational only
  }
}

module.exports = async ({ params, context, logger }) => {
  const projectId = context.projectId;
  const playerId = context.playerId;
  const formulaVersion = CONFIG.formulaVersion;
  if (!playerId) return { status: "rejected", reason: "unauthenticated", synced: false };
  if (!CONFIG.enabledEnvironments.includes(context.environmentName)) {
    return { status: "disabled", reason: "environment_not_enabled", synced: false, formulaVersion };
  }

  const checked = validate(params);
  if (checked.error) {
    logger.warning("submission refused", { reason: checked.error });
    return { status: checked.status, reason: checked.error, synced: false, formulaVersion };
  }

  const deps = module.exports._deps || createDeps(context);
  const nowMs = Date.now();
  let items = await deps.listItems(projectId, playerId); // a failure throws -> 422 -> client keeps the run (retryable)
  let records = readRecords(items.filter((i) => i && typeof i.key === "string" && i.key.startsWith(CONFIG.recordPrefix)));
  const decision = decide(records, checked.input, nowMs, formulaVersion);

  // Ticket check (pure, computed once): gates an All-Time improvement here and a Season improvement below.
  const mode = CONFIG.ticketModes[context.environmentName] || "observe";
  const ticketsItem = items.find((i) => i && i.key === CONFIG.ticketsKey);
  const ticketsValue = ticketsItem ? ticketsItem.value : null;
  const ticket = checkTicket(ticketsValue, checked.input, nowMs, mode);
  const ticketEntry = ticketsValue && Array.isArray(ticketsValue.list) ? ticketsValue.list.find((t) => t && t.run === checked.input.runId) : null;
  const ticketForSeason = { ...ticket, mode, startedAt: ticketEntry && Number.isFinite(ticketEntry.at) ? ticketEntry.at : 0 };

  if (decision.status === "accepted") {
    // Only an improvement writes anything, so only an improvement needs a ticket (resends stay idempotent).
    if (!ticket.ok) {
      logger.warning("submission refused", { reason: ticket.reason, level: checked.input.levelId });
      return { status: "rejected", reason: ticket.reason, synced: false, formulaVersion };
    }
    if (!ticket.verified && mode !== "off") logger.info("unverified run accepted (observe mode)", { reason: ticket.reason });
    decision.record.value.t = ticket.verified ? 1 : 0;
  }

  if (decision.status === "accepted") {
    await deps.putItem(projectId, playerId, decision.record.key, decision.record.value); // unique key: no overwrite possible
    // Re-read AFTER our write: every concurrent request writes its record before its own re-read, so the request that
    // re-reads last sees all records and pushes the full total (the "Best score" board keeps the maximum).
    items = await deps.listItems(projectId, playerId);
    records = readRecords(items.filter((i) => i && typeof i.key === "string" && i.key.startsWith(CONFIG.recordPrefix)));
    if (!records.some((r) => r.key === decision.record.key)) records = records.concat(readRecords([decision.record]));
  }

  if (decision.status === "needs_replay" || decision.status === "throttled") {
    return { status: decision.status, reason: decision.reason, requiredLevelId: decision.requiredLevelId,
      retryAfterSeconds: decision.retryAfterSeconds, synced: false, formulaVersion,
      campaignScore: campaignTotal(bestPerLevel(records, formulaVersion)) };
  }

  if (decision.status === "rejected") {
    return { status: "rejected", reason: decision.reason, synced: false, formulaVersion };
  }

  // accepted / duplicate / not_improved: reconcile the board with the records (absolute total, never a delta)
  const sync = await syncBoard(deps, projectId, playerId, records, formulaVersion, logger);
  await writeSummary(deps, projectId, playerId, sync, formulaVersion, nowMs);
  // Season: every valid victory may raise this month's best of its level (also runs that do not beat All-Time).
  await updateSeason(deps, { projectId, playerId, environmentName: context.environmentName, qaSeries: params && params.qaSeries === true },
    checked.input, ticketForSeason, nowMs, logger);
  if (decision.status === "accepted") logger.info("campaign record accepted", { level: checked.input.levelId, total: sync.total, synced: sync.synced });
  return { status: decision.status, synced: sync.synced, campaignScore: sync.total, formulaVersion };
};

module.exports.params = {
  runId: { type: "String", required: true },
  levelId: { type: "String", required: true },
  victory: { type: "Boolean", required: true },
  hpPercent: { type: "Numeric", required: true },
  combatSeconds: { type: "Numeric", required: true },
  formulaVersion: { type: "Numeric", required: true },
  clientVersion: { type: "String", required: false },
  qaSeries: { type: "Boolean", required: false }, // development QA season series only (never sent by the game client)
};

// Test hooks (unused by Cloud Code): unit tests set _deps to in-memory fakes.
module.exports._internal = { CONFIG, LEVELS, FORMULAS, validate, decide, readRecords, bestPerLevel, campaignTotal, runScore, checkTicket,
  SEASON, seasonFor, creditSeason, applySeasonRun, scheduleFor };
module.exports._deps = null;
