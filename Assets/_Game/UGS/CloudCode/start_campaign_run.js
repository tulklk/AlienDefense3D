/*
 * start_campaign_run - issues a server-timed RUN TICKET when a campaign level starts (Cloud Code JavaScript).
 * Deployed from the Unity Editor (Deployment window) or the UGS CLI. Unit tests: node --test Backend/UGS/CloudCode/tests
 *
 * The client sends: runId (its own random id for this attempt, the same id the victory is later submitted with),
 * levelId, clientVersion. Identity = context.playerId. The ticket records the SERVER time the level started.
 *
 * STATE (Cloud Save PROTECTED player data: player-readable, server-writable only)
 *   galactic_run_tickets  { v, list: [{ run, level, at, exp }] }  - one key per player, bounded (newest maxTickets),
 *                         written with Cloud Save writeLock (optimistic concurrency, retried on 409 conflict).
 *
 * What a ticket proves: this player asked to start this level at server time `at`. submit_campaign_run then checks
 * that the run id has a ticket of the same level and that enough REAL time passed for the reported combat time
 * (combat time is game time and the game runs at up to x2). What it does NOT prove: that the level was actually won,
 * or with that HP - the gameplay runs on the client.
 *
 * APIs: cloud-save-1.4 getProtectedItems(projectId, playerId, keys?, after?),
 *       setProtectedItem(projectId, playerId, { key, value, writeLock? })   (writeLock mismatch -> 409)
 */

const CONFIG = {
  // Environments where this script writes. Production approved by the owner on 2026-11-23 for OBSERVE mode only
  // (submit_campaign_run ticketModes.production = "observe"; enforce is NOT approved).
  enabledEnvironments: ["development", "production"],
  ticketsKey: "galactic_run_tickets",
  // Newest kept. A ticket is only needed while its run waits to be submitted; a run is queued unsent only while the
  // device is offline - and offline level starts create no tickets - so 100 newer ONLINE starts before that run is
  // sent would be needed to evict it (the client flushes its queue on every sign-in). Expired tickets go first.
  maxTickets: 100,
  ticketTtlMs: 30 * 24 * 3600 * 1000, // matches the client's 30-day submission queue expiry
  maxIssuedPerHour: 40,
  maxWriteAttempts: 8,
  conflictBackoffMs: 120,
  maxPayloadChars: 512,
  // First-creation race: Cloud Save has no "create only if absent" and writeLock applies to existing keys only, so two
  // requests that both read "no key" both write blind and the later one erases the other's ticket. While the key is
  // younger than freshKeyWindowMs, every writer waits settleMs, re-reads and re-adds its ticket (with the lock) if a
  // late blind write removed it. A loss now needs a request to stall more than settleMs between its read and its
  // write during the first seconds of a player's very first level start.
  freshKeyWindowMs: 15000,
  settleMs: 1500,
};

// Keep in sync with submit_campaign_run.js (a unit test compares both tables).
const LEVELS = {
  level_01: { order: 1, base: 1000, minSeconds: 60 },
  level_02: { order: 2, base: 1400, minSeconds: 60 },
  level_03: { order: 3, base: 1800, minSeconds: 60 },
  level_04: { order: 4, base: 2300, minSeconds: 60 },
  level_05: { order: 5, base: 3000, minSeconds: 600 },
};

const RUN_ID_PATTERN = /^[A-Za-z0-9_-]{8,64}$/;
const HOUR_MS = 3600 * 1000;
const has = (obj, key) => Object.prototype.hasOwnProperty.call(obj, key);

function validate(params) {
  const p = params && typeof params === "object" ? params : {};
  let size = 0;
  try {
    size = JSON.stringify(p).length;
  } catch (e) {
    size = Infinity;
  }
  if (size > CONFIG.maxPayloadChars) return { error: "payload_too_large" };
  if (typeof p.runId !== "string" || !RUN_ID_PATTERN.test(p.runId)) return { error: "bad_run_id" };
  if (typeof p.levelId !== "string" || !has(LEVELS, p.levelId)) return { error: "unknown_level" };
  return { input: { runId: p.runId, levelId: p.levelId } };
}

/** Validated ticket list (malformed entries dropped). */
function readTickets(value) {
  const list = value && Array.isArray(value.list) ? value.list : [];
  return list.filter((t) => t && typeof t.run === "string" && has(LEVELS, t.level) && Number.isFinite(t.at) && Number.isFinite(t.exp));
}

/** Pure decision: returns { status, ticket?, list?, retryAfterSeconds? }. */
function issue(list, input, nowMs) {
  const live = list.filter((t) => t.exp > nowMs);
  const existing = live.find((t) => t.run === input.runId);
  if (existing) {
    // Idempotent: a resend (lost answer) gets the SAME ticket and start time. A different level for the same run id
    // is refused - one run id is one attempt at one level.
    if (existing.level !== input.levelId) return { status: "rejected", reason: "run_id_reused" };
    return { status: "issued", ticket: existing, list: null };
  }

  const recent = live.filter((t) => nowMs - t.at < HOUR_MS);
  if (recent.length >= CONFIG.maxIssuedPerHour) {
    const oldest = Math.min(...recent.map((t) => t.at));
    return { status: "throttled", retryAfterSeconds: Math.max(60, Math.ceil((HOUR_MS - (nowMs - oldest)) / 1000)) };
  }

  const ticket = { run: input.runId, level: input.levelId, at: nowMs, exp: nowMs + CONFIG.ticketTtlMs };
  const next = live.concat([ticket]).sort((a, b) => a.at - b.at);
  return { status: "issued", ticket, list: next.slice(Math.max(0, next.length - CONFIG.maxTickets)) };
}

function statusOf(err) {
  return err && err.response ? err.response.status : 0;
}

function createDeps(context) {
  const { DataApi } = require("@unity-services/cloud-save-1.4");
  const cloudSave = new DataApi(context); // service token
  return {
    async readItem(projectId, playerId, key) {
      const res = await cloudSave.getProtectedItems(projectId, playerId, [key]);
      const results = res && res.data && Array.isArray(res.data.results) ? res.data.results : [];
      const item = results.find((r) => r && r.key === key);
      return item ? { value: item.value, writeLock: item.writeLock } : null;
    },
    async writeItem(projectId, playerId, key, value, writeLock) {
      const body = writeLock ? { key, value, writeLock } : { key, value };
      await cloudSave.setProtectedItem(projectId, playerId, body);
    },
    sleep(ms) {
      return new Promise((resolve) => setTimeout(resolve, ms));
    },
  };
}

const hasTicket = (value, runId) => readTickets(value).some((t) => t.run === runId);

module.exports = async ({ params, context, logger }) => {
  const projectId = context.projectId;
  const playerId = context.playerId;
  if (!playerId) return { status: "rejected", reason: "unauthenticated" };
  if (!CONFIG.enabledEnvironments.includes(context.environmentName)) return { status: "disabled", reason: "environment_not_enabled" };

  const checked = validate(params);
  if (checked.error) {
    logger.warning("ticket refused", { reason: checked.error });
    return { status: "rejected", reason: checked.error };
  }

  const deps = module.exports._deps || createDeps(context);
  for (let attempt = 0; attempt < CONFIG.maxWriteAttempts; attempt++) {
    const nowMs = Date.now();
    const item = await deps.readItem(projectId, playerId, CONFIG.ticketsKey); // failure throws -> 422 -> client plays on
    const value = item ? item.value : null;
    const decision = issue(readTickets(value), checked.input, nowMs);
    if (decision.status !== "issued") {
      return { status: decision.status, reason: decision.reason, retryAfterSeconds: decision.retryAfterSeconds };
    }

    // c = when the key was created (0 for keys written before this field existed: treated as old).
    const createdAt = item ? (value && Number.isFinite(value.c) ? value.c : 0) : nowMs;
    if (decision.list) {
      try {
        await deps.writeItem(projectId, playerId, CONFIG.ticketsKey, { v: 1, c: createdAt, list: decision.list }, item ? item.writeLock : undefined);
      } catch (err) {
        if (statusOf(err) === 409) {
          // Another request changed the list first: back off a random, growing delay (so concurrent writers spread
          // out instead of colliding again), then re-read and decide again.
          await deps.sleep(Math.floor(Math.random() * CONFIG.conflictBackoffMs * (attempt + 1)));
          continue;
        }
        throw err;
      }
    }

    if (nowMs - createdAt < CONFIG.freshKeyWindowMs) {
      // Young key: a request that read "no key" before it existed may still land a blind write. Wait, re-check, and
      // re-add through the locked path if our ticket was erased.
      await deps.sleep(CONFIG.settleMs);
      const check = await deps.readItem(projectId, playerId, CONFIG.ticketsKey);
      if (!hasTicket(check && check.value, checked.input.runId)) {
        logger.info("ticket erased by a concurrent first write - re-adding", { attempt });
        continue;
      }
    }

    return { status: "issued", runId: decision.ticket.run, levelId: decision.ticket.level, issuedAt: decision.ticket.at, expiresAt: decision.ticket.exp };
  }

  logger.warning("ticket write conflicts", { attempts: CONFIG.maxWriteAttempts });
  return { status: "busy", reason: "write_conflict" };
};

module.exports.params = {
  runId: { type: "String", required: true },
  levelId: { type: "String", required: true },
  clientVersion: { type: "String", required: false },
};

// Test hooks (unused by Cloud Code).
module.exports._internal = { CONFIG, LEVELS, validate, readTickets, issue };
module.exports._deps = null;
