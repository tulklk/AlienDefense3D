/*
 * get_galactic_season - the current Galactic Season as the SERVER defines it + the caller's standing and history.
 *
 * Schedule: fixed 28-day seasons from an epoch (UTC, server clock) - IDENTICAL to submit_campaign_run.js (a unit test
 * compares the two). One leaderboard per season (galactic_season_s001, ...): a closed season's board is its archive,
 * nothing is reset. Lifecycle as seen here: "upcoming" (before season 1) -> "active"; a season whose end + grace has
 * passed is "finalized" (no more writes are accepted by submit_campaign_run) and appears in `history`.
 *
 * The answer is deserialized STRICTLY by the client (GalacticSeasonAnswer / SeasonLevelBest / SeasonHistoryEntry):
 * every field below must exist there.
 */

const CONFIG = {
  enabledEnvironments: ["development"], // production: owner approval pending
  keyPrefix: "galactic_season_",
  historySeasons: 5,
  rewardsEnabled: false, // season rewards are a PROPOSAL until the owner approves the values
};

// Keep identical to submit_campaign_run.js SEASON (schedules registry + length + grace) - a unit test compares them.
const SCHEDULE = {
  schedules: {
    development: { epochUtcMs: Date.UTC(2026, 10, 9), boards: ["galactic_season_s001", "galactic_season_s002", "galactic_season_s003"] },
    // production PROPOSAL (NOT approved, NOT active): epoch Date.UTC(2026, 11, 1) = 2026-12-01T00:00Z, boards s001 only.
  },
  // QA series (development only, qaSeries param) - identical to submit_campaign_run.js SEASON.qaSchedules.
  qaSchedules: {
    development: { epochUtcMs: Date.UTC(2026, 10, 23), lengthMs: 4 * 60 * 1000, graceMs: 60 * 1000, boardPrefix: "galactic_qa_q",
      keyPrefix: "galactic_qa_season_", idPrefix: "Q", tagWidth: 6, boardPattern: "^galactic_qa_q\\d{6}$", ledgerKey: "galactic_qa_season_rewards" },
  },
  epochUtcMs: Date.UTC(2026, 10, 9),
  lengthDays: 28,
  graceMs: 6 * 3600 * 1000,
  boardPrefix: "galactic_season_",
};

// Keep in sync with submit_campaign_run.js (a unit test compares both tables).
const LEVELS = {
  level_01: { order: 1, base: 1000, minSeconds: 60 },
  level_02: { order: 2, base: 1400, minSeconds: 60 },
  level_03: { order: 3, base: 1800, minSeconds: 60 },
  level_04: { order: 4, base: 2300, minSeconds: 60 },
  level_05: { order: 5, base: 3000, minSeconds: 600 },
};

const DAY_MS = 24 * 3600 * 1000;

function lengthOf(schedule) {
  return schedule.lengthMs || SCHEDULE.lengthDays * DAY_MS;
}

function seasonFor(ms, schedule = SCHEDULE.schedules.development) {
  const epoch = schedule.epochUtcMs;
  const len = lengthOf(schedule);
  const n = ms < epoch ? 1 : Math.floor((ms - epoch) / len) + 1;
  const start = epoch + (n - 1) * len;
  const tag = String(n).padStart(schedule.tagWidth || 3, "0");
  const boardId = (schedule.boardPrefix || SCHEDULE.boardPrefix + "s") + tag;
  return { number: n, id: (schedule.idPrefix || "S") + tag, boardId, start, end: start + len, upcoming: ms < epoch,
    graceMs: schedule.graceMs || SCHEDULE.graceMs, keyPrefix: schedule.keyPrefix || CONFIG.keyPrefix,
    registered: Array.isArray(schedule.boards) ? schedule.boards.includes(boardId) : !!schedule.boardPattern && new RegExp(schedule.boardPattern).test(boardId) };
}

function seasonNumber(n, schedule = SCHEDULE.schedules.development) {
  return seasonFor(schedule.epochUtcMs + (n - 1) * lengthOf(schedule), schedule);
}

/** Validated per-level bests of one season value (anything malformed or of another season is ignored). */
function standing(value, seasonId) {
  const levels = [];
  let total = 0;
  if (value && value.season === seasonId && value.best && typeof value.best === "object") {
    for (const id of Object.keys(LEVELS)) {
      const s = value.best[id];
      if (Number.isSafeInteger(s) && s > 0) {
        levels.push({ id, best: s });
        total += s;
      }
    }
  }
  return { levels, total };
}

function statusOf(err) {
  return err && err.response ? err.response.status : 0;
}

function createDeps(context) {
  const { DataApi } = require("@unity-services/cloud-save-1.4");
  const { LeaderboardsApi } = require("@unity-services/leaderboards-2.0");
  const cloudSave = new DataApi(context);
  const leaderboards = new LeaderboardsApi(context);
  return {
    async readItems(projectId, playerId, keys) {
      const res = await cloudSave.getProtectedItems(projectId, playerId, keys);
      return res && res.data && Array.isArray(res.data.results) ? res.data.results : [];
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
    /** 1-based rank on a season board, 0 when absent / board missing. */
    async readRank(projectId, boardId, playerId) {
      try {
        const res = await leaderboards.getLeaderboardPlayerScore(projectId, boardId, playerId);
        return res && res.data && Number.isFinite(res.data.rank) ? res.data.rank + 1 : 0;
      } catch (err) {
        if (statusOf(err) === 404) return 0;
        throw err;
      }
    },
  };
}

module.exports = async ({ params, context, logger }) => {
  if (!context.playerId) return { status: "rejected", reason: "unauthenticated" };
  if (!CONFIG.enabledEnvironments.includes(context.environmentName)) return { status: "disabled", reason: "environment_not_enabled" };

  const qa = !!(params && params.qaSeries === true);
  const schedule = qa ? SCHEDULE.qaSchedules[context.environmentName] : SCHEDULE.schedules[context.environmentName];
  if (!schedule) return { status: "disabled", reason: "no_schedule" };
  const nowMs = Date.now();
  const current = seasonFor(nowMs, schedule);
  const deps = module.exports._deps || createDeps(context);

  // current + up to N finished seasons (newest first) - registered boards only
  const past = [];
  for (let n = current.number - 1; n >= 1 && past.length < CONFIG.historySeasons; n--) {
    const s = seasonNumber(n, schedule);
    if (s.registered) past.push(s);
  }
  const keys = [current.keyPrefix + current.id].concat(past.map((s) => s.keyPrefix + s.id));
  const items = await deps.readItems(context.projectId, context.playerId, keys);
  const valueOf = (id) => {
    const item = items.find((i) => i && i.key === current.keyPrefix + id);
    return item ? item.value : null;
  };

  const mine = standing(valueOf(current.id), current.id);
  // Reconciliation: Cloud Save (the season record) and the season board are two writes with no shared transaction.
  // If a board write failed after the record was saved, the board is brought up to the record here - for the current
  // season and for a closing season still inside its grace window (never after: an archived board is final).
  const open = [{ season: current, total: mine.total }];
  if (past.length > 0 && past[0].number === current.number - 1 && nowMs < past[0].end + past[0].graceMs) {
    open.push({ season: past[0], total: standing(valueOf(past[0].id), past[0].id).total });
  }
  for (const o of open) {
    if (!o.season.registered || o.season.upcoming || o.total <= 0) continue;
    try {
      const boardScore = await deps.readSeasonBoardScore(context.projectId, o.season.boardId, context.playerId);
      if (boardScore < o.total) {
        await deps.writeSeasonBoard(context.projectId, o.season.boardId, context.playerId, o.total, { v: 1, season: o.season.id });
        logger.info("season board reconciled", { season: o.season.id });
      }
    } catch (err) {
      logger.warning("season reconcile failed", { status: statusOf(err) });
    }
  }

  const history = [];
  for (const s of past) {
    const st = standing(valueOf(s.id), s.id);
    if (st.total <= 0) continue; // no participation: nothing invented
    let rank = 0;
    try {
      rank = await deps.readRank(context.projectId, s.boardId, context.playerId);
    } catch (err) {
      logger.warning("history rank failed", { status: statusOf(err) });
    }
    history.push({ seasonId: s.id, seasonNumber: s.number, score: st.total, rank, finalized: nowMs >= s.end + s.graceMs });
  }

  const previous = history.length > 0 && history[0].seasonNumber === current.number - 1 ? history[0] : null;
  return {
    status: "ok",
    reason: "",
    seasonId: current.id,
    seasonNumber: current.number,
    // "unavailable": the server has no registered board for this season - nothing is credited or shown.
    state: current.upcoming ? "upcoming" : current.registered ? "active" : "unavailable",
    startUtcMs: current.start,
    endUtcMs: current.end,
    graceEndUtcMs: current.end + current.graceMs,
    serverNowMs: nowMs,
    boardId: current.registered ? current.boardId : "",
    score: mine.total,
    levels: mine.levels,
    previousSeasonId: previous ? previous.seasonId : "",
    previousScore: previous ? previous.score : 0,
    previousRank: previous ? previous.rank : 0,
    history,
    rewardsEnabled: CONFIG.rewardsEnabled,
  };
};

module.exports.params = { qaSeries: { type: "Boolean", required: false } }; // development QA series only

module.exports._internal = { CONFIG, SCHEDULE, LEVELS, seasonFor, seasonNumber, standing };
module.exports._deps = null;
