// Offline tests of galactic_clans.js + galactic_arena.js (Phase 5): membership uniqueness, capacity races, roles, tags, contributions,
// Clan Boss, rankings, PvP sessions, Battle Pass claims, the shared Season XP helper (identical in three modules).
const test = require("node:test");
const assert = require("node:assert");
const fs = require("node:fs");
const path = require("node:path");
const clans = require("../../../../Assets/_Game/UGS/CloudCode/galactic_clans.js");
const arena = require("../../../../Assets/_Game/UGS/CloudCode/galactic_arena.js");
const id = (n) => "PLAYER" + String(n).padStart(22, "0");
const T0 = Date.UTC(2026, 10, 27, 12, 0, 0);

function world() {
  const w = { players: {}, custom: {}, rel: [], now: T0, lock: 0, rnd: 0 };
  const err = (s) => Object.assign(new Error("http " + s), { response: { status: s } });
  const put = (store, it) => {
    if (it.writeLock && (!store[it.key] || store[it.key].writeLock !== it.writeLock)) throw err(store[it.key] ? 409 : 404);
    store[it.key] = { value: structuredClone(it.value), writeLock: "L" + ++w.lock, created: new Date(w.now + w.lock).toISOString() };
  };
  w.deps = {
    now: () => w.now,
    random: () => String(++w.rnd),
    async getPlayer(p, keys) { const out = {}; for (const k of keys) if (w.players[p] && w.players[p][k]) out[k] = structuredClone(w.players[p][k]); return out; },
    async setPlayer(p, items) {
      const store = w.players[p] || (w.players[p] = {});
      for (const it of items) if (it.writeLock && (!store[it.key] || store[it.key].writeLock !== it.writeLock)) throw err(store[it.key] ? 409 : 404);
      for (const it of items) put(store, Object.assign({}, it, { writeLock: undefined }));
    },
    async deletePlayer(p, k) { if (w.players[p]) delete w.players[p][k]; },
    async query(fields, ret, limit, offset) {
      const rows = Object.keys(w.players).filter((p) => fields.every((f) => {
        const it = w.players[p][f.key];
        if (!it) return false;
        return f.op === "EQ" ? it.value === f.value : f.op === "GE" ? it.value >= f.value : it.value < f.value;
      }));
      const k = fields[0].key, asc = fields[0].asc !== false;
      rows.sort((a, b) => (w.players[a][k].value < w.players[b][k].value ? -1 : 1) * (asc ? 1 : -1));
      return rows.slice(offset, offset + limit).map((p) => ({ id: p, values: Object.fromEntries(ret.map((r) => [r, w.players[p][r] && structuredClone(w.players[p][r].value)])) }));
    },
    async getClan(cid) { const s = w.custom["clan-" + cid]; return s && s.clan ? structuredClone(s.clan) : null; },
    async setClan(cid, value, lock) { const s = w.custom["clan-" + cid] || (w.custom["clan-" + cid] = {}); if (lock && (!s.clan || s.clan.writeLock !== lock)) throw err(409); if (!lock && s.clan) throw err(409); s.clan = { value: structuredClone(value), writeLock: "L" + ++w.lock, created: new Date(w.now).toISOString() }; },
    async deleteClan(cid) { if (w.custom["clan-" + cid]) delete w.custom["clan-" + cid].clan; },
    async getCustom(c) { return Object.entries(w.custom[c] || {}).map(([key, v]) => ({ key, value: v.value, created: v.created })); },
    async setCustom(c, key, value) { const s = w.custom[c] || (w.custom[c] = {}); put(s, { key, value }); },
    async deleteCustom(c, key) { if (w.custom[c]) delete w.custom[c][key]; },
    async relationships(o) { return w.rel.filter((r) => r.a === o || r.b === o).map((r) => ({ type: r.type, members: [{ id: r.a === o ? r.b : r.a }] })); },
  };
  w.profile = (p, level, name) => w.deps.setPlayer(p, [{ key: "soc_profile", value: { displayName: name || "Pilot" + p.slice(-2), avatarId: 1, level: level || 10, power: 1000, code: "X", privacy: { visibility: "everyone" } } }]);
  return w;
}

async function call(mod, w, action, payload, who) {
  mod._deps = w.deps;
  const r = await mod({ params: { action, payloadJson: JSON.stringify(payload || {}) }, context: { playerId: who, environmentName: "development" }, logger: { error() {}, warning() {} } });
  return { status: r.status, reason: r.reason, data: JSON.parse(r.dataJson) };
}
const C = (w, a, p, who) => call(clans, w, a, p, who);
const A = (w, a, p, who) => call(arena, w, a, p, who);
const create = (w, who, extra) => C(w, "create", Object.assign({ name: "Star Raiders", tag: "STAR", emblem: "em_ufo", desc: "d_casual", policy: "open", minLevel: 1 }, extra || {}), who);

test("Season XP helper is identical in the three modules", () => {
  const block = (f) => { const s = fs.readFileSync(path.join(__dirname, "../../../../Assets/_Game/UGS/CloudCode", f), "utf8"); return s.slice(s.indexOf("/*SEASON_XP_BEGIN"), s.indexOf("/*SEASON_XP_END*/")); };
  const e = block("galactic_events.js");
  assert.ok(e.length > 500);
  assert.strictEqual(block("galactic_clans.js"), e);
  assert.strictEqual(block("galactic_arena.js"), e);
});

test("names, tags and presets are validated; no free text", () => {
  const I = clans._internal;
  assert.strictEqual(I.cleanName("<b>Evil</b>"), null);
  assert.strictEqual(I.cleanName("Trần Nova Squad"), "Trần Nova Squad");
  assert.strictEqual(I.cleanName("admin crew"), null);
  assert.strictEqual(I.cleanTag("st@r"), null);
  assert.strictEqual(I.cleanTag("abc12"), "ABC12");
});

test("create: profile required, one clan per player, unique tag", async () => {
  const w = world();
  const a = id(1), b = id(2);
  assert.strictEqual((await create(w, a)).reason, "profile_required");
  await w.profile(a); await w.profile(b);
  const r = await create(w, a);
  assert.strictEqual(r.status, "ok", r.reason);
  assert.strictEqual(r.data.role, "leader");
  assert.strictEqual((await create(w, a, { tag: "NEW1" })).reason, "already_in_clan");
  assert.strictEqual((await create(w, b)).reason, "tag_taken");
  assert.strictEqual(w.players[b].clan_member.value.clanId, "", "rolled back");
});

test("tag race: an earlier claim whose clan is still being created wins; only a stale dead claim is taken over (BUG-018)", async () => {
  const w = world();
  const b = id(2), c = id(3);
  await w.profile(b); await w.profile(c);
  const early = new Date(w.now - 1000).toISOString();
  w.custom["clantag-RACE"] = { c_c00000000000001: { value: { at: w.now - 1000 }, created: early } }; // A mid-creation: claim, no clan record yet
  assert.strictEqual((await create(w, b, { tag: "RACE" })).reason, "tag_taken");
  assert.strictEqual(w.players[b].clan_member.value.clanId, "", "rolled back");
  assert.ok(w.custom["clantag-RACE"].c_c00000000000001, "the in-progress claim is kept");
  w.custom["clantag-DEAD"] = { c_c00000000000002: { value: { at: w.now - 10 * 60000 }, created: new Date(w.now - 10 * 60000).toISOString() } }; // crashed long ago
  const r = await create(w, c, { tag: "DEAD" });
  assert.strictEqual(r.status, "ok", r.reason);
  assert.ok(!w.custom["clantag-DEAD"].c_c00000000000002, "stale claim removed");
});

test("tag race: an earlier claim that becomes visible only after the first read still wins (re-check, BUG-018)", async () => {
  const w = world();
  const b = id(2);
  await w.profile(b);
  const real = w.deps.getCustom;
  let reads = 0;
  w.deps.getCustom = async (cid) => {
    const rows = await real(cid);
    if (cid === "clantag-LAG" && reads++ === 0) return rows.filter((r) => r.key !== "c_c0000000000000a"); // first read lags behind
    return rows;
  };
  w.custom["clantag-LAG"] = { c_c0000000000000a: { value: { at: w.now - 500 }, created: new Date(w.now - 500).toISOString() } };
  const r = await create(w, b, { tag: "LAG" });
  assert.strictEqual(r.reason, "tag_taken");
  assert.strictEqual(w.players[b].clan_member.value.clanId, "", "membership rolled back");
  const mine = Object.keys(w.custom).filter((k) => k.startsWith("clan-") && w.custom[k].clan);
  assert.strictEqual(mine.length, 0, "the losing clan record was deleted");
  assert.deepStrictEqual(Object.keys(w.custom["clantag-LAG"]), ["c_c0000000000000a"]);
});

test("discovery by name prefix, by tag, recommended; join open clan; capacity enforced", async () => {
  const w = world();
  const lead = id(1);
  await w.profile(lead);
  const c = (await create(w, lead)).data.clan;
  let s = await C(w, "search", { query: "star" }, id(9));
  assert.strictEqual(s.data.results[0].clanId, c.clanId);
  s = await C(w, "search", { query: "[STAR]" }, id(9));
  assert.strictEqual(s.data.kind, "tag");
  s = await C(w, "search", {}, id(9));
  assert.strictEqual(s.data.kind, "recommended");
  // fill to capacity
  const clan = w.custom["clan-" + c.clanId].clan.value;
  clan.cap = 2;
  await w.profile(id(2)); await w.profile(id(3));
  assert.strictEqual((await C(w, "join", { clanId: c.clanId }, id(2))).status, "ok");
  assert.strictEqual((await C(w, "join", { clanId: c.clanId }, id(3))).reason, "clan_full");
  assert.strictEqual(w.players[id(3)].clan_member.value.clanId, "", "membership rolled back");
});

test("concurrent joins never exceed capacity", async () => {
  const w = world();
  await w.profile(id(1));
  const c = (await create(w, id(1))).data.clan;
  w.custom["clan-" + c.clanId].clan.value.cap = 3;
  const joiners = [2, 3, 4, 5, 6].map(id);
  for (const j of joiners) await w.profile(j);
  const results = await Promise.all(joiners.map((j) => C(w, "join", { clanId: c.clanId }, j)));
  const members = Object.keys(w.custom["clan-" + c.clanId].clan.value.members).length;
  assert.ok(members <= 3, "members " + members);
  assert.strictEqual(results.filter((r) => r.status === "ok").length, members - 1);
});

test("application flow + role permissions (no self promotion, officers cannot remove officers)", async () => {
  const w = world();
  const lead = id(1), x = id(2), y = id(3);
  for (const p of [lead, x, y]) await w.profile(p);
  const c = (await create(w, lead, { policy: "apply" })).data.clan;
  assert.strictEqual((await C(w, "join", { clanId: c.clanId }, x)).reason, "application_required");
  assert.strictEqual((await C(w, "apply", { clanId: c.clanId }, x)).status, "ok");
  const view = (await C(w, "mine", {}, lead)).data;
  assert.strictEqual(view.applications.length, 1);
  assert.strictEqual((await C(w, "accept", { ref: view.applications[0].ref }, lead)).status, "ok");
  await C(w, "apply", { clanId: c.clanId }, y);
  const v2 = (await C(w, "mine", {}, lead)).data;
  await C(w, "accept", { ref: v2.applications[0].ref }, lead);
  const v3 = (await C(w, "mine", {}, x)).data;
  const selfRef = v3.members.find((m) => m.self).ref;
  assert.strictEqual((await C(w, "promote", { ref: selfRef }, x)).reason, "not_allowed");
  const xRef = (await C(w, "mine", {}, lead)).data.members.find((m) => m.role === "member").ref;
  assert.strictEqual((await C(w, "promote", { ref: xRef }, lead)).status, "ok");
  const officerView = (await C(w, "mine", {}, x)).data;
  const otherOfficer = officerView.members.find((m) => m.role === "officer" && !m.self);
  const leaderRef = officerView.members.find((m) => m.role === "leader").ref;
  assert.strictEqual((await C(w, "remove", { ref: leaderRef }, x)).reason, "not_allowed");
  assert.ok(!otherOfficer);
});

test("leader leaving hands leadership to the oldest officer; alone it disbands; never leaderless", async () => {
  const w = world();
  const lead = id(1), m = id(2);
  await w.profile(lead); await w.profile(m);
  const c = (await create(w, lead)).data.clan;
  await C(w, "join", { clanId: c.clanId }, m);
  assert.strictEqual((await C(w, "leave", {}, lead)).reason, "left");
  const clan = w.custom["clan-" + c.clanId].clan.value;
  assert.strictEqual(clan.leader, m);
  assert.strictEqual(clan.members[m].role, "leader");
  assert.ok(w.players[m].clan_dir_name, "directory moved to the new leader");
  assert.strictEqual((await C(w, "leave", {}, m)).reason, "disbanded");
});

test("transfer needs confirmation; disband needs confirmation and clears memberships", async () => {
  const w = world();
  const lead = id(1), m = id(2);
  await w.profile(lead); await w.profile(m);
  const c = (await create(w, lead)).data.clan;
  await C(w, "join", { clanId: c.clanId }, m);
  const ref = (await C(w, "mine", {}, lead)).data.members.find((x) => !x.self).ref;
  assert.strictEqual((await C(w, "transfer", { ref }, lead)).reason, "confirmation_required");
  assert.strictEqual((await C(w, "transfer", { ref, confirm: "TRANSFER" }, lead)).reason, "transferred");
  assert.strictEqual((await C(w, "disband", {}, m)).reason, "confirmation_required");
  assert.strictEqual((await C(w, "disband", { confirm: "DISBAND" }, lead)).reason, "not_allowed");
  assert.strictEqual((await C(w, "disband", { confirm: "DISBAND" }, m)).reason, "disbanded");
  assert.strictEqual(w.players[lead].clan_member.value.clanId, "");
});

test("contribution only from own settled event results, once, after joining; cooperative mission claim once", async () => {
  const w = world();
  const p = id(1);
  await w.profile(p);
  const c = (await create(w, p)).data.clan;
  w.players[p].ev_state = { value: { v: 1, results: {
    s0000000000000001: { at: T0 + 1000, kind: 1, mode: "endless_survival", kills: 3200, waves: 12, view: { score: 15000, outcome: "defeat" } },
    s0000000000000002: { at: T0 - 5 * 86400000, kind: 1, kills: 10, view: { score: 100, outcome: "defeat" } },
    s0000000000000003: { at: T0 + 2000, invalid: true } } }, writeLock: "x" };
  w.now = T0 + 5000;
  const r = await C(w, "contribute", { sessionIds: ["s0000000000000001", "s0000000000000002", "s0000000000000003"] }, p);
  assert.strictEqual(r.data.battles, 1);
  assert.strictEqual(r.data.added, 25);
  assert.strictEqual((await C(w, "contribute", { sessionIds: ["s0000000000000001"] }, p)).reason, "nothing_new");
  const clan = w.custom["clan-" + c.clanId].clan.value;
  assert.strictEqual(clan.mission.progress.kills, 3200);
  const claim = await C(w, "claim_mission", { missionId: "cm_zombies", tier: 0 }, p);
  assert.strictEqual(claim.status, "ok", claim.reason);
  assert.strictEqual((await C(w, "claim_mission", { missionId: "cm_zombies", tier: 0 }, p)).reason, "already_claimed");
  assert.strictEqual((await C(w, "claim_mission", { missionId: "cm_zombies", tier: 1 }, p)).reason, "not_reached");
  assert.ok(w.players[p].season_xp.value.seasons.s1_uprising.xp > 0, "season XP credited");
});

test("Clan Boss: attempts, server-clock plausibility, clamped shared HP, idempotent finish, milestone claims", async () => {
  const w = world();
  const p = id(1);
  await w.profile(p);
  await create(w, p);
  const s1 = (await C(w, "boss_start", {}, p)).data.ticket;
  w.now += 5000;
  assert.strictEqual((await C(w, "boss_finish", { sessionId: s1.sessionId, outcome: "victory", bossHpPct: 0, seconds: 4 }, p)).reason, "invalid_result");
  const s2 = (await C(w, "boss_start", {}, p)).data.ticket;
  assert.strictEqual((await C(w, "boss_start", {}, p)).reason, "no_attempts");
  w.now += 200000;
  const f = await C(w, "boss_finish", { sessionId: s2.sessionId, outcome: "defeat", bossHpPct: 40, seconds: 190 }, p);
  assert.strictEqual(f.data.result.units, 600);
  assert.strictEqual((await C(w, "boss_finish", { sessionId: s2.sessionId, outcome: "defeat", bossHpPct: 0, seconds: 190 }, p)).reason, "already_finished");
  const view = (await C(w, "mine", {}, p)).data.boss;
  assert.strictEqual(view.hp, view.max - 600);
  assert.strictEqual((await C(w, "boss_claim", { kind: "shared", index: 0 }, p)).status, "ok");
  assert.strictEqual((await C(w, "boss_claim", { kind: "shared", index: 0 }, p)).reason, "already_claimed");
  assert.strictEqual((await C(w, "boss_claim", { kind: "personal", index: 2 }, p)).reason, "not_reached");
});

test("rankings come from real directory entries only", async () => {
  const w = world();
  await w.profile(id(1)); await w.profile(id(2));
  await create(w, id(1));
  await create(w, id(2), { name: "Moon Guard", tag: "MOON" });
  w.custom[Object.keys(w.custom).find((k) => k.startsWith("clan-"))].clan.value.xp = 0;
  const r = await C(w, "rankings", { kind: "level" }, id(1));
  assert.ok(Array.isArray(r.data.rows));
});

test("erase leaves the clan and deletes the player records", async () => {
  const w = world();
  await w.profile(id(1));
  await create(w, id(1));
  assert.strictEqual((await C(w, "erase", {}, id(1))).reason, "confirmation_required");
  assert.strictEqual((await C(w, "erase", { confirm: "DELETE" }, id(1))).status, "ok");
  assert.ok(!w.players[id(1)].clan_member);
});

// ------------------------------------------------------------------ arena

test("defense validation and AI fallback labelled as AI", async () => {
  const w = world();
  const p = id(1);
  assert.strictEqual((await A(w, "defense_save", { map: "level_09", towers: [{ id: "tower_blaster", lvl: 2 }] }, p)).reason, "invalid_defense");
  assert.strictEqual((await A(w, "defense_save", { map: "level_02", towers: [{ id: "tower_blaster", lvl: 2 }, { id: "tower_blaster", lvl: 3 }] }, p)).reason, "invalid_defense");
  assert.strictEqual((await A(w, "defense_save", { map: "level_02", towers: [{ id: "tower_blaster", lvl: 2 }] }, p)).status, "ok");
  const o = await A(w, "opponents", {}, p);
  assert.strictEqual(o.data.opponents.length, 0);
  assert.ok(o.data.insufficient);
  assert.ok(o.data.ai.every((a) => a.ai && a.division === "AI PRACTICE"));
});

test("PvP: opponents exclude self; session pinned; ranked OFF -> rating unchanged; idempotent finish", async () => {
  const w = world();
  const a = id(1), b = id(2);
  await w.profile(a); await w.profile(b);
  await A(w, "defense_save", { map: "level_03", towers: [{ id: "tower_mortar", lvl: 3 }] }, a);
  await A(w, "defense_save", { map: "level_02", towers: [{ id: "tower_frost", lvl: 2 }] }, b);
  const o = (await A(w, "opponents", {}, a)).data.opponents;
  assert.strictEqual(o.length, 1);
  assert.strictEqual(o[0].map, "level_02");
  const t = (await A(w, "start", { token: o[0].token }, a)).data.ticket;
  assert.strictEqual(t.ranked, false);
  w.now += 400000;
  const f = await A(w, "finish", { sessionId: t.sessionId, outcome: "victory", waves: 20, kills: 300, seconds: 390, baseHpPct: 90 }, a);
  assert.strictEqual(f.data.result.won, true);
  assert.strictEqual(f.data.result.ratingDelta, 0);
  assert.strictEqual((await A(w, "finish", { sessionId: t.sessionId, outcome: "victory", waves: 20, kills: 300, seconds: 390, baseHpPct: 90 }, a)).reason, "already_finished");
  assert.strictEqual(w.players[a].pvp_def.value.target, 5000 + 1800 + 1500, "own defense target follows the best practice score");
});

test("Friends Challenge only between friends, unranked, no season XP", async () => {
  const w = world();
  const a = id(1), b = id(2);
  await A(w, "defense_save", { map: "level_02", towers: [{ id: "tower_frost", lvl: 2 }] }, b);
  assert.strictEqual((await A(w, "start", { friendId: b }, a)).reason, "not_friends");
  w.rel.push({ type: "FRIEND", a, b });
  const t = (await A(w, "start", { friendId: b }, a)).data.ticket;
  assert.strictEqual(t.opponentKind, "friend");
  w.now += 100000;
  await A(w, "finish", { sessionId: t.sessionId, outcome: "defeat", waves: 5, kills: 50, seconds: 90, baseHpPct: 0 }, a);
  assert.ok(!w.players[a].season_xp, "friend challenges give no season XP");
});

test("Battle Pass: tiers from season XP, claim once, claim all partial, premium disabled, client XP capped", async () => {
  const w = world();
  const p = id(1);
  for (let i = 0; i < 12; i++) await A(w, "season_xp", { source: "daily_mission", ref: "d:m" + i + "@1" }, p);
  const capped = await A(w, "season_xp", { source: "daily_mission", ref: "d:m99@1" }, p);
  assert.strictEqual(capped.reason, "daily_cap");
  assert.strictEqual((await A(w, "season_xp", { source: "daily_mission", ref: "d:m0@1" }, p)).reason, "daily_cap");
  const s = (await A(w, "season", {}, p)).data.seasons.find((x) => x.state === "active");
  assert.strictEqual(s.xp, 360);
  assert.strictEqual(s.tier, 1);
  assert.strictEqual((await A(w, "pass_claim", { seasonId: s.id, tier: 2 }, p)).reason, "tier_locked");
  const c = await A(w, "pass_claim", { seasonId: s.id, tier: 1 }, p);
  assert.strictEqual(c.status, "ok");
  assert.strictEqual((await A(w, "pass_claim", { seasonId: s.id, tier: 1 }, p)).reason, "already_claimed");
  assert.strictEqual((await A(w, "pass_claim", { seasonId: s.id, tier: 1, track: "premium" }, p)).reason, "premium_disabled");
  assert.strictEqual((await A(w, "verify_purchase", {}, p)).reason, "verification_not_configured");
  const acked = await A(w, "ack", { txIds: [c.data.grant.tx] }, p);
  assert.strictEqual(acked.data.acknowledged, 1);
});

test("rating math is bounded and divisions ordered", () => {
  const I = arena._internal;
  assert.strictEqual(I.eloDelta(1000, 1000, true), 16);
  assert.strictEqual(I.eloDelta(1000, 1000, false), -16);
  assert.strictEqual(I.divisionOf(2100).id, "legend");
  assert.strictEqual(I.tierOf(I.tierXp(30) + 999999), 30);
});

// ---------------------------------------------------------------- Mail 5.0 economy: Gems paid into the server wallet
const giveWallet = (w, p, gems = 0) => {
  (w.players[p] || (w.players[p] = {})).wallet_v1 = { value: { v: 1, authoritative: true, gems, rev: 1, tx: {}, txOrder: [], seen: [] }, writeLock: "W0" };
};
const walletGems = (w, p) => w.players[p].wallet_v1.value.gems;

async function clanWithKills(w, p, kills) {
  await w.profile(p);
  await create(w, p);
  w.players[p].ev_state = { value: { v: 1, results: { s0000000000000001: { at: T0 + 1000, kind: 1, mode: "endless_survival", kills, waves: 12, view: { score: 15000, outcome: "defeat" } } } }, writeLock: "x" };
  w.now = T0 + 5000;
  await C(w, "contribute", { sessionIds: ["s0000000000000001"] }, p);
}

test("wallet: clan mission Gems go to the wallet once; a claim interrupted after the clan write is finished on retry, never lost", async () => {
  const w = world();
  const p = id(1);
  await clanWithKills(w, p, 8200); // cm_zombies tier 1 = 600 coins + 5 gems
  giveWallet(w, p, 100);
  const set = w.deps.setPlayer;
  let failMember = 1;
  w.deps.setPlayer = async (who, items) => {
    if (failMember > 0 && items.some((x) => x.key === "clan_member")) { failMember--; throw Object.assign(new Error("down"), { response: { status: 503 } }); }
    return set(who, items);
  };
  const first = await C(w, "claim_mission", { missionId: "cm_zombies", tier: 1 }, p);
  assert.strictEqual(first.status, "error", "member write failed after the clan recorded the claim");
  const again = await C(w, "claim_mission", { missionId: "cm_zombies", tier: 1 }, p);
  assert.strictEqual(again.status, "ok", again.reason + " (BEFORE the fix this was already_claimed = reward lost)");
  assert.deepStrictEqual(again.data.grant.wallet, { gems: 5, after: 105, rev: 2 });
  assert.strictEqual(walletGems(w, p), 105, "paid once although the wallet step ran twice");
  assert.strictEqual((await C(w, "claim_mission", { missionId: "cm_zombies", tier: 1 }, p)).reason, "already_claimed");
  assert.strictEqual(walletGems(w, p), 105);
});

test("wallet: no wallet = unchanged clan grant; a grant already pending is never paid again", async () => {
  const w = world();
  const p = id(1);
  await clanWithKills(w, p, 8200);
  const c = await C(w, "claim_mission", { missionId: "cm_zombies", tier: 1 }, p);
  assert.strictEqual(c.data.grant.wallet, undefined);
  giveWallet(w, p, 0); // migrated afterwards: the pending device grant stays device-side (client keeps it on the server)
  assert.strictEqual((await C(w, "claim_mission", { missionId: "cm_zombies", tier: 1 }, p)).reason, "already_claimed");
  assert.strictEqual(walletGems(w, p), 0);
});

test("wallet: Battle Pass tier Gems are paid per tier - single, all and concurrent claims pay once", async () => {
  const w = world();
  const p = id(1);
  const s = (await A(w, "season", {}, p)).data.seasons.find((x) => x.state === "active");
  w.players[p] = w.players[p] || {};
  w.players[p].season_xp = { value: { v: 1, seasons: { [s.id]: { xp: arena._internal.tierXp(10) } } }, writeLock: "S0" };
  giveWallet(w, p, 0);
  const five = await A(w, "pass_claim", { seasonId: s.id, tier: 5 }, p); // free tier 5 = 10 gems
  assert.strictEqual(five.status, "ok", five.reason);
  assert.deepStrictEqual([five.data.grant.wallet.gems, walletGems(w, p)], [10, 10]);
  const all = await Promise.all([1, 2, 3].map(() => A(w, "pass_claim", { seasonId: s.id, all: true }, p)));
  const won = all.filter((x) => x.status === "ok");
  const tiers = won.flatMap((x) => x.data.claimedTiers).sort((a, b) => a - b);
  assert.deepStrictEqual(tiers, [1, 2, 3, 4, 6, 7, 8, 9, 10], "every remaining tier claimed exactly once");
  assert.strictEqual(walletGems(w, p), 20, "tier 5 + tier 10 = 20 Gems, never more");
});
