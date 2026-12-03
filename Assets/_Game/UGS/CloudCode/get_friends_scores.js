/*
 * get_friends_scores - public board scores of the CALLER'S REAL FRIENDS, read server-side.
 *
 * Trust model (Phase A audit, 2026-11-23):
 *   - The friends list is NEVER taken from the client. The script asks the Unity Friends service for the caller's
 *     relationships with the caller's own access token (context.accessToken; GET social.services.api.unity.com/v1/
 *     relationships, type FRIEND + BLOCK, pages of 50). Only mutual FRIEND members are kept; anyone in a BLOCK
 *     relationship with the caller (either direction) is removed.
 *   - `playerIds` from the client is an optional FILTER: it can only narrow that verified set, never widen it.
 *   - The caller is always included (their own row in the alliance ranking).
 *   - Only public leaderboard fields are returned (name, score, update time) - never Cloud Save data.
 * Why a script at all: the client read (Leaderboards GetScoresByPlayerIds) is a POST that the Access Control
 * statement DenyPlayerLeaderboardWrites refuses, and a mid-path wildcard URN does NOT protect score writes.
 *
 * Params: { boardId: "alltime" | "season", playerIds?: [..] (max 200) }
 * Answer (deserialized STRICTLY by the client - FriendsScoresAnswer / FriendScoreDto):
 *   { status, reason, boardId, entries: [{ playerId, playerName, score, updatedUtcMs }] }
 */

const CONFIG = {
  enabledEnvironments: ["development"], // production: owner approval pending (Release 1)
  // "season" = the CURRENT season board (galactic_season_s###), resolved from the server clock at call time.
  boards: { alltime: "galactic_campaign_alltime", season: "@current_season" },
  friendsApi: "https://social.services.api.unity.com/v1/relationships",
  pageSize: 50, // Friends API maximum
  maxFriends: 200, // relationships read per call (4 pages); more friends are cut (documented limit)
  maxFilterIds: 200,
  concurrency: 8,
};

// Keep identical to submit_campaign_run.js SEASON (schedules registry + length) - a unit test compares them.
const SCHEDULE = {
  schedules: {
    development: { epochUtcMs: Date.UTC(2026, 10, 9), boards: ["galactic_season_s001", "galactic_season_s002", "galactic_season_s003"] },
    // production PROPOSAL (NOT approved, NOT active): epoch Date.UTC(2026, 11, 1) = 2026-12-01T00:00Z, boards s001 only.
  },
  lengthDays: 28,
  boardPrefix: "galactic_season_",
};

/** REGISTERED board of the season active at `ms` in an environment; null before season 1, without a schedule, or when
 * the board is not in the server registry. */
function seasonBoardAt(ms, environment = "development") {
  const schedule = SCHEDULE.schedules[environment];
  if (!schedule || ms < schedule.epochUtcMs) return null;
  const n = Math.floor((ms - schedule.epochUtcMs) / (SCHEDULE.lengthDays * 24 * 3600 * 1000)) + 1;
  const board = SCHEDULE.boardPrefix + "s" + String(n).padStart(3, "0");
  return schedule.boards.includes(board) ? board : null;
}

const ID_PATTERN = /^[A-Za-z0-9_-]{8,64}$/;

function validate(params, nowMs = Date.now(), environment = "development") {
  const p = params && typeof params === "object" ? params : {};
  let board = Object.prototype.hasOwnProperty.call(CONFIG.boards, p.boardId) ? CONFIG.boards[p.boardId] : null;
  if (!board) return { error: "unknown_board" };
  if (board === "@current_season") {
    board = seasonBoardAt(nowMs, environment);
    if (!board) return { error: "no_active_season" };
  }
  let filter = null;
  if (p.playerIds !== undefined && p.playerIds !== null) {
    if (!Array.isArray(p.playerIds)) return { error: "bad_player_ids" };
    if (p.playerIds.length > CONFIG.maxFilterIds) return { error: "too_many_players" };
    filter = new Set();
    for (const id of p.playerIds) {
      if (typeof id !== "string" || !ID_PATTERN.test(id)) return { error: "bad_player_id" };
      filter.add(id);
    }
  }
  return { input: { key: p.boardId, board, filter } };
}

/** Pure: verified friend ids from raw relationship pages (FRIEND members other than the caller, minus BLOCKs). */
function verifiedFriends(relationships, callerId) {
  const friends = new Set();
  const blocked = new Set();
  for (const r of relationships || []) {
    if (!r || !Array.isArray(r.members)) continue;
    const others = r.members.map((m) => m && m.id).filter((id) => typeof id === "string" && id !== callerId && ID_PATTERN.test(id));
    if (r.type === "FRIEND") others.forEach((id) => friends.add(id));
    else if (r.type === "BLOCK") others.forEach((id) => blocked.add(id));
  }
  for (const id of blocked) friends.delete(id);
  return friends;
}

function statusOf(err) {
  return err && err.response ? err.response.status : 0;
}

function createDeps(context) {
  const { LeaderboardsApi } = require("@unity-services/leaderboards-2.0");
  const axios = require("axios");
  const leaderboards = new LeaderboardsApi(context);
  return {
    async listRelationships(offset) {
      // No `type` filter: the array form was not honoured (only FRIEND came back, BLOCKs were lost - found on
      // development 2026-11-23). All types are returned and verifiedFriends() keeps FRIEND minus BLOCK.
      const res = await axios.get(CONFIG.friendsApi, {
        params: { limit: CONFIG.pageSize, offset, withPresence: false, withProfile: false },
        headers: { Authorization: "Bearer " + context.accessToken }, // the CALLER's token: their own relationships only
        timeout: 5000,
      });
      return Array.isArray(res.data) ? res.data : [];
    },
    async readScore(projectId, boardId, playerId) {
      try {
        const res = await leaderboards.getLeaderboardPlayerScore(projectId, boardId, playerId);
        const d = res && res.data;
        if (!d || !Number.isFinite(d.score)) return null;
        return { playerId, playerName: typeof d.playerName === "string" ? d.playerName : "", score: d.score,
          updatedUtcMs: d.updatedTime ? Date.parse(d.updatedTime) || 0 : 0 };
      } catch (err) {
        if (statusOf(err) === 404) return null; // no entry: not ranked yet
        throw err;
      }
    },
  };
}

async function mapLimited(items, limit, fn) {
  const out = new Array(items.length);
  let next = 0;
  const workers = Array.from({ length: Math.min(limit, items.length) }, async () => {
    while (next < items.length) {
      const i = next++;
      out[i] = await fn(items[i]);
    }
  });
  await Promise.all(workers);
  return out;
}

const answer = (status, reason, boardId, entries) => ({ status, reason, boardId, entries });

module.exports = async ({ params, context, logger }) => {
  if (!context.playerId) return answer("rejected", "unauthenticated", "", []);
  if (!CONFIG.enabledEnvironments.includes(context.environmentName)) return answer("disabled", "environment_not_enabled", "", []);
  const checked = validate(params, Date.now(), context.environmentName);
  if (checked.error) return answer("rejected", checked.error, "", []);
  const deps = module.exports._deps || createDeps(context);

  // 1) the caller's verified friends, from the Friends service
  let friends;
  try {
    const all = [];
    for (let offset = 0; offset < CONFIG.maxFriends; offset += CONFIG.pageSize) {
      const page = await deps.listRelationships(offset);
      all.push(...page);
      if (page.length < CONFIG.pageSize) break;
    }
    friends = verifiedFriends(all, context.playerId);
  } catch (err) {
    logger.warning("friends list failed", { status: statusOf(err) });
    return answer("error", "friends_unavailable", checked.input.key, []);
  }

  // 2) optional client filter can only narrow the verified set; the caller is always allowed
  const ids = [context.playerId];
  for (const id of friends) if (!checked.input.filter || checked.input.filter.has(id)) ids.push(id);

  // 3) public scores
  try {
    const rows = await mapLimited(ids, CONFIG.concurrency, (id) => deps.readScore(context.projectId, checked.input.board, id));
    return answer("ok", "", checked.input.key, rows.filter((r) => r));
  } catch (err) {
    logger.warning("friends scores failed", { status: statusOf(err) });
    return answer("error", "leaderboards_unavailable", checked.input.key, []);
  }
};

module.exports.params = {
  boardId: { type: "String", required: true },
  playerIds: { type: "JSON", required: false },
};

module.exports._internal = { CONFIG, SCHEDULE, validate, seasonBoardAt, verifiedFriends, mapLimited };
module.exports._deps = null;
