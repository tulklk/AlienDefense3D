/*
 * cloud_progress - GALACTIC IDENTITY 10 Phase 1 - DEVELOPMENT PROTOTYPE of cross-device progression.
 *
 * Owner     : ALWAYS context.playerId (the authenticated caller). No parameter can name another player.
 * Storage   : Cloud Save PROTECTED player item "galactic_progress_v1" (players cannot write it directly; only this
 *             script can), written with the Cloud Save writeLock of the read -> two devices cannot both win silently.
 * Revision  : the client sends expectedRevision; a different stored revision answers "conflict" (nothing written).
 * Payload   : PROGRESSION ONLY (whitelist, ranges, size limit). Coins, gems, energy, inventory, rewards and purchases
 *             are NOT accepted here: they have no server authority yet and are never synced by this prototype.
 *             A client value is only "what this device reports" - it is not anti-cheat; the leaderboard keeps its own
 *             server checks.
 * Environments: development only (answers "disabled" elsewhere). Production needs owner approval + a release.
 *
 * Params: action ("get" | "put"), expectedRevision (int), schemaVersion (int), payloadJson (string, put only).
 * Answer fields (strict client class): status, reason, exists, revision, serverUpdatedAt, schemaVersion, payloadJson.
 */
const CONFIG = {
  enabledEnvironments: ["development"],
  key: "galactic_progress_v1",
  schemaVersion: 1,
  maxPayloadBytes: 16384,
  maxLevels: 64,
  maxTowers: 64,
  maxXp: 100000000,
};

function answer(status, reason, extra) {
  return Object.assign({ status, reason: reason || "", exists: false, revision: 0, serverUpdatedAt: "", schemaVersion: CONFIG.schemaVersion, payloadJson: "" }, extra || {});
}

function isId(s, max) {
  return typeof s === "string" && s.length > 0 && s.length <= max && /^[A-Za-z0-9_.-]+$/.test(s);
}

function int(v, lo, hi) {
  return Number.isInteger(v) && v >= lo && v <= hi;
}

/** Returns the sanitized progression payload, or null when anything is outside the whitelist. */
function validate(raw) {
  if (typeof raw !== "string" || raw.length === 0 || raw.length > CONFIG.maxPayloadBytes) return null;
  let p;
  try { p = JSON.parse(raw); } catch (e) { return null; }
  if (!p || typeof p !== "object" || Array.isArray(p)) return null;
  const allowed = ["HighestUnlockedLevelId", "Levels", "PlayerExperience", "UnlockedTowerIds"];
  for (const k of Object.keys(p)) if (!allowed.includes(k)) return null; // economy fields are refused, not ignored
  if (p.HighestUnlockedLevelId !== undefined && p.HighestUnlockedLevelId !== "" && !isId(p.HighestUnlockedLevelId, 40)) return null;
  if (!int(p.PlayerExperience || 0, 0, CONFIG.maxXp)) return null;
  const levels = Array.isArray(p.Levels) ? p.Levels : [];
  if (levels.length > CONFIG.maxLevels) return null;
  const outLevels = [];
  for (const l of levels) {
    if (!l || !isId(l.LevelId, 40)) return null;
    if (!int(l.BestStars || 0, 0, 3) || !int(l.CompletionCount || 0, 0, 100000) || !int(l.BestRemainingHpPercent || 0, 0, 100)) return null;
    outLevels.push({ LevelId: l.LevelId, IsCompleted: l.IsCompleted === true, BestStars: l.BestStars || 0,
      CompletionCount: l.CompletionCount || 0, BestRemainingHpPercent: l.BestRemainingHpPercent || 0 });
  }
  const towers = Array.isArray(p.UnlockedTowerIds) ? p.UnlockedTowerIds : [];
  if (towers.length > CONFIG.maxTowers) return null;
  for (const t of towers) if (!isId(t, 40)) return null;
  return { HighestUnlockedLevelId: p.HighestUnlockedLevelId || "", Levels: outLevels, PlayerExperience: p.PlayerExperience || 0, UnlockedTowerIds: towers.slice() };
}

function createDeps(context) {
  const { DataApi } = require("@unity-services/cloud-save-1.4");
  const cloudSave = new DataApi(context);
  return {
    async read(projectId, playerId) {
      const res = await cloudSave.getProtectedItems(projectId, playerId, [CONFIG.key]);
      const results = res && res.data && Array.isArray(res.data.results) ? res.data.results : [];
      const item = results.find((r) => r && r.key === CONFIG.key);
      return item ? { value: item.value, writeLock: item.writeLock } : null;
    },
    async write(projectId, playerId, value, writeLock) {
      await cloudSave.setProtectedItem(projectId, playerId, writeLock ? { key: CONFIG.key, value, writeLock } : { key: CONFIG.key, value });
    },
  };
}

function statusOf(err) {
  return err && err.response ? err.response.status : 0;
}

module.exports = async ({ params, context, logger }) => {
  if (!context.playerId) return answer("rejected", "unauthenticated");
  if (!CONFIG.enabledEnvironments.includes(context.environmentName)) return answer("disabled", "environment_not_enabled");
  const p = params || {};
  const deps = module.exports._deps || createDeps(context);
  const projectId = context.projectId;
  const playerId = context.playerId; // the ONLY owner
  try {
    const item = await deps.read(projectId, playerId);
    const stored = item && item.value ? item.value : null;
    if (stored && stored.ownerPlayerId && stored.ownerPlayerId !== playerId) return answer("rejected", "owner_mismatch");
    const current = stored ? { exists: true, revision: stored.revision || 0, serverUpdatedAt: stored.serverUpdatedAt || "",
      schemaVersion: stored.schemaVersion || CONFIG.schemaVersion, payloadJson: JSON.stringify(stored.payload || {}) } : {};

    if (p.action === "get") return answer("ok", "", current);
    if (p.action !== "put") return answer("rejected", "unknown_action");

    if (!int(p.schemaVersion, 1, 1000) || p.schemaVersion > CONFIG.schemaVersion) return answer("rejected", "unsupported_schema", current);
    const expected = Number.isInteger(p.expectedRevision) ? p.expectedRevision : -1;
    const revision = stored ? stored.revision || 0 : 0;
    if (expected !== revision) return answer("conflict", "revision_changed", current);
    const payload = validate(p.payloadJson);
    if (!payload) return answer("rejected", "invalid_payload", current);

    const next = { schemaVersion: CONFIG.schemaVersion, ownerPlayerId: playerId, environment: context.environmentName,
      revision: revision + 1, serverUpdatedAt: new Date().toISOString(), migrationVersion: 1, payload };
    try {
      await deps.write(projectId, playerId, next, item ? item.writeLock : undefined);
    } catch (err) {
      if (statusOf(err) === 409) return answer("conflict", "write_lock", current); // another device wrote first
      throw err;
    }

    return answer("ok", "written", { exists: true, revision: next.revision, serverUpdatedAt: next.serverUpdatedAt,
      schemaVersion: next.schemaVersion, payloadJson: JSON.stringify(payload) });
  } catch (err) {
    logger.error("cloud_progress failed: " + statusOf(err));
    return answer("error", "server_error");
  }
};

module.exports._validate = validate;
