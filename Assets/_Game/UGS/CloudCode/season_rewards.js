/*
 * season_rewards - Galactic Season reward ENTITLEMENTS, decided by the server only.
 *
 * Params: { action: "list" | "claim" | "ack", entitlementId?, transactionId?, deviceId?, qaSeries? }
 *
 * Trust model
 *  - Eligibility comes from server data only: the player's protected season record (sum of per-level bests written by
 *    submit_campaign_run) and the player's rank on that season's REGISTERED board, read after the season is finalized
 *    (end + grace: submit_campaign_run accepts no more writes, so the board is final). Nothing from the client
 *    (rank, score, amount, season) is trusted; the client only names an entitlement id.
 *  - Two independent entitlements per season, each delivered at most once: "<S001>:tier" (point tier) and
 *    "<S001>:placement" (Galactic Elite / Cosmic Legend = top-N position AND a minimum score).
 *  - Entitlements are SNAPSHOT into the protected ledger the first time a finalized season is evaluated (rank, score,
 *    amounts, rewardConfigVersion). Later definition changes never alter an issued entitlement. Finalization is
 *    per player and idempotent (a season already in the ledger is never evaluated again), so no batch job over all
 *    players is needed and no invocation can time out on a large board.
 *
 * Delivery: AT MOST ONCE, bound to one device (3.0/3.5 used a 24 h device lease; its expiry let a second device
 * re-apply a grant the first one had already applied - that path is closed).
 *  claim: eligible -> claimed, BOUND for good to the claiming deviceId, canonical transaction id
 *         "gsr:v1:<entitlement>:<configVersion>:<playerId>". The bound device may claim again (crash / lost answer:
 *         same id, its local ledger turns a repeat into a no-op). Any other device: "pending_other_device", forever.
 *  ack:   only the bound device, only with that id: claimed -> delivered. Delivered is final: nothing is granted again.
 *  Server wallet (Mail 4.0 economy, development): when the player has an authoritative protected wallet_v1, the Gems of
 *  the entitlement are paid INTO THE WALLET by the claim itself (before the ledger write, once per transaction id) and the
 *  answer says so (walletGems / walletAfter / walletRev); the device applies only the rest (Coins). Accounts without a
 *  wallet are unchanged (walletGems 0).
 *  Honest limit: the currency lives in each device's local save. If the bound device is lost before it applied the
 *  grant, the entitlement stays "claimed" (never duplicated, possibly undelivered) until support re-binds it in the
 *  protected ledger. A server wallet (Unity Economy) would remove that limit - see SEASON_REWARDS_BALANCE.md.
 *
 * Environments: enabledEnvironments = where list works; claimEnvironments = where claims are possible. Production is in
 * neither. qaSeries (development only): short isolated QA seasons (own boards galactic_qa_q######, own Cloud Save keys,
 * own ledger) for end-to-end lifecycle tests; never mixed with the real seasons.
 * Answer (deserialized STRICTLY by the client - SeasonRewardsAnswer): every field below must exist there.
 */

const CONFIG = {
  enabledEnvironments: ["development"],
  claimEnvironments: ["development"], // production NEVER without owner approval (release tool refuses it)
  rewardConfigVersion: 2, // v2 = Balanced evaluation table (2026-11-23); v1 snapshots keep their v1 amounts
  evaluateSeasons: 5, // last N finished seasons (older ones are never evaluated again -> pruning them is safe)
  maxWriteAttempts: 5,
};

const DAY_MS = 24 * 3600 * 1000;

// Keep identical to submit_campaign_run.js SEASON (registry + length + grace) - unit tests compare them.
const SCHEDULE = {
  schedules: {
    development: { epochUtcMs: Date.UTC(2026, 10, 9), boards: ["galactic_season_s001", "galactic_season_s002", "galactic_season_s003"] },
    // production PROPOSAL (NOT approved, NOT active): epoch Date.UTC(2026, 11, 1) = 2026-12-01T00:00Z, boards s001 only.
  },
  qaSchedules: {
    development: { epochUtcMs: Date.UTC(2026, 10, 23), lengthMs: 4 * 60 * 1000, graceMs: 60 * 1000, boardPrefix: "galactic_qa_q",
      keyPrefix: "galactic_qa_season_", idPrefix: "Q", tagWidth: 6, boardPattern: "^galactic_qa_q\\d{6}$", ledgerKey: "galactic_qa_season_rewards" },
  },
  lengthDays: 28,
  graceMs: 6 * 3600 * 1000,
  boardPrefix: "galactic_season_",
  keyPrefix: "galactic_season_",
  ledgerKey: "galactic_season_rewards",
};

// Keep identical to LeaderboardConfig (client) - a unit test reads the C# defaults.
const TIERS = {
  thresholds: [1000, 3000, 6000, 9500, 14000], // Bronze, Silver, Gold, Platinum, Diamond Commander
  names: ["", "bronze", "silver", "gold", "platinum", "diamond"],
  eliteRank: 100,
  eliteMinScore: 6000,
  legendRank: 10,
  legendMinScore: 9500,
};

// "Balanced" option of Backend/UGS/SEASON_REWARDS_BALANCE.md section 8 = the DEVELOPMENT EVALUATION config only.
// NOT approved for production (claimEnvironments excludes production; Release 3 stays BLOCKED).
const REWARDS = {
  tier: {
    bronze: { coins: 2000, gems: 0 },
    silver: { coins: 4000, gems: 10 },
    gold: { coins: 8000, gems: 20 },
    platinum: { coins: 12000, gems: 30 },
    diamond: { coins: 16000, gems: 50 },
  },
  placement: {
    elite: { coins: 24000, gems: 80 },
    legend: { coins: 32000, gems: 120 },
  },
};

const ENTITLEMENT = /^(S\d{3,4}|Q\d{6}):(tier|placement)$/;
const DEVICE = /^[A-Za-z0-9_-]{8,64}$/;
const TX = /^gsr:v1:(S\d{3,4}|Q\d{6}):(tier|placement):\d+:[A-Za-z0-9_-]{8,64}$/;

/** Schedule view with every field resolved (main seasons use the shared defaults). */
function resolve(schedule) {
  if (!schedule) return null;
  return {
    epochUtcMs: schedule.epochUtcMs,
    lengthMs: schedule.lengthMs || SCHEDULE.lengthDays * DAY_MS,
    graceMs: schedule.graceMs || SCHEDULE.graceMs,
    boardPrefix: schedule.boardPrefix || SCHEDULE.boardPrefix + "s",
    keyPrefix: schedule.keyPrefix || SCHEDULE.keyPrefix,
    idPrefix: schedule.idPrefix || "S",
    tagWidth: schedule.tagWidth || 3,
    ledgerKey: schedule.ledgerKey || SCHEDULE.ledgerKey,
    isRegistered: (boardId) => (Array.isArray(schedule.boards) ? schedule.boards.includes(boardId)
      : !!schedule.boardPattern && new RegExp(schedule.boardPattern).test(boardId)),
  };
}

function scheduleFor(environment, qa) {
  return resolve(qa ? SCHEDULE.qaSchedules[environment] : SCHEDULE.schedules[environment]);
}

function seasonByNumber(n, s) {
  const start = s.epochUtcMs + (n - 1) * s.lengthMs;
  const tag = String(n).padStart(s.tagWidth, "0");
  const boardId = s.boardPrefix + tag;
  return { number: n, id: s.idPrefix + tag, boardId, start, end: start + s.lengthMs, registered: s.isRegistered(boardId) };
}

function currentNumber(nowMs, s) {
  return nowMs < s.epochUtcMs ? 0 : Math.floor((nowMs - s.epochUtcMs) / s.lengthMs) + 1;
}

const finalized = (season, nowMs, s) => nowMs >= season.end + s.graceMs;

/** Pure: point tier name ("" = none) of a score. */
function pointTier(score) {
  let tier = 0;
  for (let i = 0; i < TIERS.thresholds.length; i++) if (score >= TIERS.thresholds[i]) tier = i + 1;
  return TIERS.names[tier];
}

/** Pure: placement title ("" = none). A small board never gives a title to a low score.
 * With the season FINAL snapshot (cuts) the top-N test is score-based against that frozen snapshot: a player is in
 * the Top 10 when the board has <= 10 ranked players or their score >= the score AT position 10 - so players tied at
 * the cut all qualify (no API ordering decides a reward) and every player is judged against the SAME numbers. */
function placementTitle(rank, score, cuts) {
  if (!(rank > 0) || !(score > 0)) return "";
  const inTop = (n, cut) => (cuts ? cuts.ranked <= n || score >= cut : rank <= n);
  if (score >= TIERS.legendMinScore && inTop(TIERS.legendRank, cuts && cuts.legendCut)) return "legend";
  if (score >= TIERS.eliteMinScore && inTop(TIERS.eliteRank, cuts && cuts.eliteCut)) return "elite";
  return "";
}

/** Pure: season total from the protected season record (validated like get_galactic_season). */
function seasonTotal(value, seasonId) {
  if (!value || value.season !== seasonId || !value.best || typeof value.best !== "object") return 0;
  let total = 0;
  for (const k of Object.keys(value.best)) {
    const s = value.best[k];
    if (/^level_\d{2}$/.test(k) && Number.isSafeInteger(s) && s > 0) total += s;
  }
  return total;
}

/** Pure: the entitlement snapshot of one finalized season. */
function evaluate(seasonId, total, rank, nowMs, final) {
  const entitlements = {};
  const tier = pointTier(total);
  if (tier) entitlements[seasonId + ":tier"] = { kind: "tier", tier, ...REWARDS.tier[tier], status: "eligible" };
  const title = placementTitle(rank, total, final);
  if (title) entitlements[seasonId + ":placement"] = { kind: "placement", tier: title, ...REWARDS.placement[title], status: "eligible" };
  return { v: 3, total, rank, configVersion: CONFIG.rewardConfigVersion, evaluatedAt: nowMs, entitlements,
    finalVersion: final ? final.v : 0, finalizedAt: final ? final.finalizedAt : 0 };
}

/** Canonical transaction id: a composite key, not a hash - unique per (entitlement, config version, player) by
 * construction, readable in support tools. An idempotency key, not a credential: the server only ever accepts the id
 * it stored itself, for the device it bound. */
function transactionId(playerId, entitlementId, configVersion) {
  return "gsr:v1:" + entitlementId + ":" + configVersion + ":" + playerId;
}

function statusOf(err) {
  return err && err.response ? err.response.status : 0;
}

// ---- server wallet (same record as galactic_wallet.js / galactic_mail.js - keep identical) ----
const WALLET = { key: "wallet_v1", maxTx: 300, maxSeen: 3000, maxGems: 2000000000, attempts: 5 };
const isPlainObj = (v) => !!v && typeof v === "object" && !Array.isArray(v);

function hash64(str) {
  // FNV-1a 64-bit (BigInt): compact replay ids of pruned wallet transactions
  let h = 0xcbf29ce484222325n;
  for (let i = 0; i < str.length; i++) {
    h ^= BigInt(str.charCodeAt(i));
    h = (h * 0x100000001b3n) & 0xffffffffffffffffn;
  }
  return h.toString(16).padStart(16, "0");
}

function walletOf(raw) {
  if (!isPlainObj(raw) || raw.authoritative !== true || !Number.isSafeInteger(raw.gems)) return null;
  return Object.assign({}, raw, {
    rev: Number.isSafeInteger(raw.rev) ? raw.rev : 0,
    tx: isPlainObj(raw.tx) ? raw.tx : {}, txOrder: Array.isArray(raw.txOrder) ? raw.txOrder : [], seen: Array.isArray(raw.seen) ? raw.seen : [],
  });
}

/** Pays the Gems of one entitlement into the caller's wallet ONCE per transaction id (compare-and-swap). Returns null when
 *  the player has no authoritative wallet (device-save economy), else { walletGems, walletAfter, walletRev } with the
 *  CURRENT balance. Throws on storage failure: the caller must then write nothing (the entitlement stays as it was). */
async function payWallet(deps, projectId, playerId, tx, gems, src, nowMs) {
  if (!(gems > 0)) return null;
  for (let i = 0; i < WALLET.attempts; i++) {
    const item = await deps.readItem(projectId, playerId, WALLET.key);
    const w = walletOf(item && item.value);
    if (!w) return null;
    if (w.tx[tx] || w.seen.includes(hash64(tx))) return { walletGems: gems, walletAfter: w.gems, walletRev: w.rev };
    if (w.gems + gems > WALLET.maxGems) throw Object.assign(new Error("wallet overflow"), { response: { status: 400 } });
    w.tx[tx] = { op: "grant", res: "gems", delta: gems, before: w.gems, after: w.gems + gems, rev: w.rev + 1, at: nowMs, src };
    w.gems += gems;
    w.rev += 1;
    w.updatedAt = nowMs;
    w.txOrder.push(tx);
    while (w.txOrder.length > WALLET.maxTx) { const old = w.txOrder.shift(); delete w.tx[old]; w.seen.push(hash64(old)); }
    if (w.seen.length > WALLET.maxSeen) w.seen.splice(0, w.seen.length - WALLET.maxSeen);
    try {
      await deps.writeItem(projectId, playerId, WALLET.key, w, item.writeLock);
      return { walletGems: gems, walletAfter: w.gems, walletRev: w.rev };
    } catch (err) {
      if (statusOf(err) !== 409) throw err;
    }
  }
  throw Object.assign(new Error("wallet busy"), { response: { status: 409 } });
}

function createDeps(context) {
  const { DataApi } = require("@unity-services/cloud-save-1.4");
  const { LeaderboardsApi } = require("@unity-services/leaderboards-2.0");
  const cloudSave = new DataApi(context);
  const leaderboards = new LeaderboardsApi(context);
  return {
    async readItem(projectId, playerId, key) {
      const res = await cloudSave.getProtectedItems(projectId, playerId, [key]);
      const results = res && res.data && Array.isArray(res.data.results) ? res.data.results : [];
      const item = results.find((r) => r && r.key === key);
      return item ? { value: item.value, writeLock: item.writeLock } : null;
    },
    async writeItem(projectId, playerId, key, value, writeLock) {
      await cloudSave.setProtectedItem(projectId, playerId, writeLock ? { key, value, writeLock } : { key, value });
    },
    /** Season FINAL snapshot (Cloud Save custom item, server-only, one per season). */
    async readFinal(projectId, customId, key) {
      try {
        const res = await cloudSave.getCustomItems(projectId, customId, [key]);
        const results = res && res.data && Array.isArray(res.data.results) ? res.data.results : [];
        const item = results.find((r) => r && r.key === key);
        return item ? item.value : null;
      } catch (err) {
        if (statusOf(err) === 404) return null;
        throw err;
      }
    },
    async writeFinal(projectId, customId, key, value) {
      await cloudSave.setCustomItem(projectId, customId, { key, value });
    },
    /** Score at a 1-based board position (0 when the board is shorter) and the number of ranked players. */
    async readCut(projectId, boardId, position) {
      try {
        // REST with the script's service token (the SDK getLeaderboardScores offset/limit call answered 400 on development).
        const axios = require("axios");
        const res = await axios.get("https://leaderboards.services.api.unity.com/v1/projects/" + projectId + "/environments/" + context.environmentId +
          "/leaderboards/" + encodeURIComponent(boardId) + "/scores", { params: { offset: position - 1, limit: 1 },
          headers: { Authorization: "Bearer " + context.serviceToken }, timeout: 5000 });
        const data = res && res.data ? res.data : {};
        const first = Array.isArray(data.results) && data.results.length > 0 ? data.results[0] : null;
        return { score: first && Number.isFinite(first.score) ? first.score : 0, total: Number.isFinite(data.total) ? data.total : 0 };
      } catch (err) {
        if (statusOf(err) === 404) return { score: 0, total: 0 };
        throw err;
      }
    },
    /** 1-based rank, 0 when the player has no entry or the board is missing. */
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

/** GLOBAL finalization checkpoint of one season: written once (first evaluation after end + grace) from the frozen
 * board - number of ranked players and the scores at positions 10 and 100 - then read by every player evaluation, so
 * all placement entitlements of the season use the same numbers. Idempotent: the board cannot change after the grace
 * window (submit refuses, reconciliation stops at the grace end), so a concurrent first write stores identical values;
 * the stored snapshot always wins over a recomputation. */
async function seasonFinal(deps, projectId, s, season, nowMs) {
  const customId = s.keyPrefix + "final";
  const step = async (name, fn) => {
    try {
      return await fn();
    } catch (err) {
      if (err && typeof err.message === "string") err.message = name + " " + err.message;
      throw err;
    }
  };
  const existing = await step("finalRead", () => deps.readFinal(projectId, customId, season.id));
  if (existing && existing.v === 1 && existing.seasonId === season.id) return existing;
  const legend = await step("cut10", () => deps.readCut(projectId, season.boardId, TIERS.legendRank));
  const elite = await step("cut100", () => deps.readCut(projectId, season.boardId, TIERS.eliteRank));
  const snapshot = { v: 1, seasonId: season.id, boardId: season.boardId, finalizedAt: nowMs, ranked: Math.max(legend.total, elite.total),
    legendCut: legend.score, eliteCut: elite.score, legendRank: TIERS.legendRank, eliteRank: TIERS.eliteRank, scoreFormula: 2,
    rewardConfigVersion: CONFIG.rewardConfigVersion, tieRule: "score_at_cut_inclusive" };
  await step("finalWrite", () => deps.writeFinal(projectId, customId, season.id, snapshot));
  const stored = await deps.readFinal(projectId, customId, season.id);
  return stored && stored.v === 1 ? stored : snapshot;
}

/** Reads the ledger, snapshots any finalized registered season not evaluated yet, writes back (writeLock). */
async function loadLedger(deps, context, s, nowMs) {
  const { projectId, playerId } = context;
  for (let attempt = 0; attempt < CONFIG.maxWriteAttempts; attempt++) {
    const item = await deps.readItem(projectId, playerId, s.ledgerKey);
    const ledger = item && item.value && typeof item.value === "object" && item.value.seasons ? item.value : { v: 2, seasons: {} };
    const now = currentNumber(nowMs, s);
    const window = [];
    for (let n = now; n >= 1 && window.length < CONFIG.evaluateSeasons + 1; n--) window.push(seasonByNumber(n, s));
    let changed = false;
    for (const season of window) {
      if (!season.registered || !finalized(season, nowMs, s) || ledger.seasons[season.id]) continue;
      const record = await deps.readItem(projectId, playerId, s.keyPrefix + season.id);
      const total = seasonTotal(record && record.value, season.id);
      const rank = total > 0 ? await deps.readRank(projectId, season.boardId, playerId) : 0;
      const final = await seasonFinal(deps, projectId, s, season, nowMs);
      ledger.seasons[season.id] = evaluate(season.id, total, rank, nowMs, final);
      changed = true;
    }
    // prune seasons that can never be evaluated again (outside the window) - except undelivered claims, which stay
    // so the bound device can still finish its delivery
    const keep = new Set(window.map((x) => x.id));
    for (const id of Object.keys(ledger.seasons)) {
      const pending = Object.values(ledger.seasons[id].entitlements || {}).some((e) => e && e.status === "claimed");
      if (!keep.has(id) && !pending) { delete ledger.seasons[id]; changed = true; }
    }
    if (!changed) return { ledger, writeLock: item ? item.writeLock : undefined, window };
    try {
      await deps.writeItem(projectId, playerId, s.ledgerKey, ledger, item ? item.writeLock : undefined);
      const again = await deps.readItem(projectId, playerId, s.ledgerKey);
      return { ledger: again ? again.value : ledger, writeLock: again ? again.writeLock : undefined, window };
    } catch (err) {
      if (statusOf(err) === 409) continue;
      throw err;
    }
  }
  throw Object.assign(new Error("ledger busy"), { busy: true });
}

function view(ledger, window, nowMs, s, deviceId) {
  const seasons = [];
  for (const season of window) {
    if (!season.registered || !finalized(season, nowMs, s)) continue;
    const snap = ledger.seasons[season.id];
    if (!snap) continue;
    const entitlements = Object.keys(snap.entitlements).sort().map((id) => {
      const e = snap.entitlements[id];
      // "claimed" seen from another device = delivered elsewhere / pending there; this device must never apply it
      const requested = Array.isArray(e.recovery) && e.recovery.some((r) => r && r.device === deviceId);
      const status = e.status === "claimed" && deviceId && e.device && e.device !== deviceId ? (requested ? "recovery_pending" : "other_device") : e.status;
      return { entitlementId: id, kind: e.kind, tier: e.tier, coins: e.coins, gems: e.gems, claimStatus: status,
        transactionId: status === "claimed" || status === "delivered" ? e.tx : "" };
    });
    seasons.push({ seasonId: season.id, seasonNumber: season.number, finalized: true, rank: snap.rank, score: snap.total,
      configVersion: snap.configVersion, entitlements });
  }
  return seasons;
}

function definitions() {
  const out = [];
  for (const t of Object.keys(REWARDS.tier)) out.push({ kind: "tier", tier: t, coins: REWARDS.tier[t].coins, gems: REWARDS.tier[t].gems });
  for (const t of Object.keys(REWARDS.placement)) out.push({ kind: "placement", tier: t, coins: REWARDS.placement[t].coins, gems: REWARDS.placement[t].gems });
  return out;
}

function answer(status, reason, extra) {
  return Object.assign({ status, reason, rewardsEnabled: false, claimEnabled: false, configVersion: CONFIG.rewardConfigVersion,
    definitions: [], seasons: [], entitlementId: "", transactionId: "", coins: 0, gems: 0, walletGems: 0, walletAfter: 0, walletRev: 0 }, extra || {});
}

module.exports = async ({ params, context, logger }) => {
  if (!context.playerId) return answer("rejected", "unauthenticated");
  if (!CONFIG.enabledEnvironments.includes(context.environmentName)) return answer("disabled", "environment_not_enabled");
  const p = params && typeof params === "object" ? params : {};
  const s = scheduleFor(context.environmentName, p.qaSeries === true);
  if (!s) return answer("disabled", "no_schedule");
  const action = p.action || "list";
  if (!["list", "claim", "ack", "recover"].includes(action)) return answer("rejected", "bad_action");
  const device = typeof p.deviceId === "string" && DEVICE.test(p.deviceId) ? p.deviceId : "";

  const claimEnabled = CONFIG.claimEnvironments.includes(context.environmentName);
  const flags = { rewardsEnabled: claimEnabled, claimEnabled, definitions: definitions() };
  const deps = module.exports._deps || createDeps(context);
  const nowMs = Date.now();
  const { projectId, playerId } = context;

  let loaded;
  try {
    loaded = await loadLedger(deps, context, s, nowMs);
  } catch (err) {
    logger.error("reward ledger unavailable", { status: statusOf(err), busy: !!err.busy });
    // Development only: a short diagnostic (HTTP status + error class) - never on production, never data.
    const diag = context.environmentName === "development" ? ":" + statusOf(err) + ":" + String((err && err.message) || "").slice(0, 60).replace(/[^A-Za-z0-9 _.-]/g, "") : "";
    return answer("error", (err.busy ? "busy_retry" : "ledger_unavailable") + diag, flags);
  }

  if (action === "list") return answer("ok", "", { ...flags, seasons: view(loaded.ledger, loaded.window, nowMs, s, device) });

  if (typeof p.entitlementId !== "string" || !ENTITLEMENT.test(p.entitlementId)) return answer("rejected", "bad_entitlement", flags);
  if (!device) return answer("rejected", "bad_device", flags);
  const seasonId = p.entitlementId.split(":")[0];
  const season = loaded.window.find((x) => x.id === seasonId);
  if (!season || !season.registered) return answer("rejected", "unknown_season", flags);
  if (!finalized(season, nowMs, s)) return answer("rejected", "season_not_finalized", flags);
  if (!claimEnabled) return answer("disabled", "claims_disabled", flags);

  let { ledger, writeLock } = loaded;
  for (let attempt = 0; attempt < CONFIG.maxWriteAttempts; attempt++) {
    const snap = ledger.seasons[seasonId];
    const e = snap && snap.entitlements[p.entitlementId];
    if (!e) return answer("rejected", "not_eligible", flags);
    const tx = transactionId(playerId, p.entitlementId, snap.configVersion);
    const grant = { entitlementId: p.entitlementId, transactionId: tx, coins: e.coins, gems: e.gems };
    let paid = null; // wallet payment of this claim (claim action only)
    const pay = async () => {
      try {
        paid = await payWallet(deps, projectId, playerId, tx, e.gems, "season:" + p.entitlementId, nowMs);
        return true;
      } catch (err) {
        logger.error("season reward wallet payment failed", { status: statusOf(err) });
        return false;
      }
    };

    if (action === "recover") {
      // Lost device: record a recovery REQUEST (audited, idempotent). Nothing is re-bound automatically - the server
      // cannot prove the old device never applied the grant to its local save; support re-binds after checking.
      if (e.status !== "claimed" || e.device === device) return answer("rejected", "nothing_to_recover", flags);
      const reqs = Array.isArray(e.recovery) ? e.recovery : [];
      if (reqs.some((r) => r && r.device === device)) return answer("recovery_requested", "", { ...flags, entitlementId: p.entitlementId });
      e.recovery = reqs.concat([{ device, requestedAt: nowMs }]).slice(-5);
    } else if (action === "ack") {
      if (e.status === "eligible" || p.transactionId !== tx || e.device !== device) return answer("rejected", "bad_transaction", flags);
      if (e.status === "delivered") return answer("delivered", "", { ...flags, ...grant });
      e.status = "delivered";
      e.deliveredAt = nowMs;
    } else {
      if (e.status === "delivered") return answer("already_delivered", "", { ...flags, entitlementId: p.entitlementId, transactionId: tx });
      if (e.status === "claimed") {
        if (e.device !== device) return answer("pending_other_device", "", { ...flags, entitlementId: p.entitlementId });
        // bound device retrying: same id; the wallet payment is idempotent (also finishes a claim made before migration)
        if (!(await pay())) return answer("error", "wallet_unavailable", flags);
        if (paid && !e.wallet) {
          e.wallet = { gems: paid.walletGems, at: nowMs };
          try { await deps.writeItem(projectId, playerId, s.ledgerKey, ledger, writeLock); } catch (err) { /* marker only: retried next time */ }
        }
        return answer("claimed", "", { ...flags, ...grant, ...(paid || {}) });
      }
      // wallet FIRST: if the ledger write below fails, the retry finds the transaction in the wallet (paid once)
      if (!(await pay())) return answer("error", "wallet_unavailable", flags);
      if (paid) e.wallet = { gems: paid.walletGems, at: nowMs };
      e.status = "claimed";
      e.tx = tx;
      e.device = device; // bound for good: no lease, no takeover
      e.claimedAt = nowMs;
    }

    try {
      await deps.writeItem(projectId, playerId, s.ledgerKey, ledger, writeLock);
      logger.info("season reward " + action, { entitlement: p.entitlementId });
      if (action === "recover") return answer("recovery_requested", "", { ...flags, entitlementId: p.entitlementId });
      return answer(action === "ack" ? "delivered" : "claimed", "", { ...flags, ...grant, ...(paid || {}) });
    } catch (err) {
      if (statusOf(err) !== 409) {
        logger.error("reward ledger write failed", { status: statusOf(err) });
        return answer("error", "ledger_unavailable", flags);
      }
      const item = await deps.readItem(projectId, playerId, s.ledgerKey); // concurrent claim: decide again on fresh state
      ledger = item && item.value && item.value.seasons ? item.value : ledger;
      writeLock = item ? item.writeLock : undefined;
    }
  }

  return answer("error", "busy_retry", flags);
};

module.exports.params = {
  action: { type: "String", required: true },
  entitlementId: { type: "String", required: false },
  transactionId: { type: "String", required: false },
  deviceId: { type: "String", required: false },
  qaSeries: { type: "Boolean", required: false },
};

module.exports._internal = { CONFIG, SCHEDULE, TIERS, REWARDS, pointTier, placementTitle, seasonTotal, evaluate, transactionId, seasonFinal,
  seasonByNumber, scheduleFor, TX, WALLET, payWallet, hash64 };
module.exports._deps = null;
