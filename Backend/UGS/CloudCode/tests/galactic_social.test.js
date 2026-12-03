// Offline tests of galactic_social.js. The fake world behaves like Unity Friends / Cloud Save as MEASURED on development
// (2026-11-25): requests to unknown ids and to blockers are accepted, BLOCK keeps FRIEND / FRIEND_REQUEST, limits 10/10/10/50.
const test = require("node:test");
const assert = require("node:assert");
const script = require("../../../../Assets/_Game/UGS/CloudCode/galactic_social.js");
const I = script._internal;
const id = (n) => "PLAYER" + String(n).padStart(22, "0");

function world() {
  const w = { players: {}, custom: {}, rel: [], names: {}, board: {}, boards: {}, missing: [], codes: {}, now: 1_800_000_000_000, lock: 0, relId: 0, calls: 0, jitter: 0, failCreate: null };
  const tick = async () => { for (let i = 0, n = w.jitter ? Math.floor(Math.random() * w.jitter) : 0; i < n; i++) await null; };
  const err = (s) => Object.assign(new Error("http " + s), { response: { status: s } });
  const between = (a, b, type) => w.rel.find((r) => r.type === type && ((r.s === a && r.t === b) || (type === "FRIEND" && r.s === b && r.t === a)));
  w.custom["soc-config"] = { salt: { value: "s".repeat(64), created: "2026-11-25T00:00:00Z" } };
  w.deps = {
    now: () => w.now,
    sleep: async (ms) => { w.now += ms; for (let i = 0; i < 50; i++) await null; },
    async getPlayer(p, keys) { await tick(); const out = {}; for (const k of keys) if (w.players[p] && w.players[p][k]) out[k] = structuredClone(w.players[p][k]); return out; },
    async setPlayer(p, items) {
      await tick();
      const store = w.players[p] || (w.players[p] = {});
      for (const it of items) if (it.writeLock && (!store[it.key] || store[it.key].writeLock !== it.writeLock)) throw err(store[it.key] ? 409 : 404);
      for (const it of items) store[it.key] = { value: structuredClone(it.value), writeLock: "L" + ++w.lock };
    },
    async deletePlayer(p, k) { if (w.players[p]) delete w.players[p][k]; },
    async query(fields, ret, limit, offset) {
      await tick();
      const rows = Object.keys(w.players).filter((p) => fields.every((f) => {
        const it = w.players[p][f.key];
        if (!it) return false;
        return f.op === "EQ" ? it.value === f.value : f.op === "GE" ? it.value >= f.value : it.value < f.value;
      }));
      rows.sort((a, b) => (w.players[a][fields[0].key].value < w.players[b][fields[0].key].value ? -1 : 1));
      return rows.slice(offset, offset + limit).map((p) => ({ id: p, values: Object.fromEntries(ret.map((k) => [k, w.players[p][k] && structuredClone(w.players[p][k].value)])) }));
    },
    async getCustom(c) { await tick(); return Object.entries(w.custom[c] || {}).map(([key, v]) => ({ key, value: v.value, created: v.created })); },
    async setCustom(c, key, value) {
      await tick();
      const s = w.custom[c] || (w.custom[c] = {});
      s[key] = { value, created: s[key] ? s[key].created : new Date(w.now).toISOString().slice(0, 19) + "Z" };
    },
    async deleteCustom(c, key) { if (w.custom[c]) delete w.custom[c][key]; },
    async relationships(o, prof) {
      await tick();
      return w.rel.filter((r) => r.s === o || (r.type !== "BLOCK" && r.t === o)).map((r) => {
        const other = r.s === o ? r.t : r.s;
        return { id: r.id, type: r.type, members: [{ id: other, role: r.type === "FRIEND" ? "NONE" : r.s === o ? "TARGET" : "SOURCE", profile: prof ? { name: w.names[other] || "Auto#1234" } : undefined }] };
      });
    },
    async createRelationship(a, type, t) {
      await tick();
      w.calls++;
      if (w.failCreate) return w.failCreate;
      const count = (f) => w.rel.filter(f).length;
      if (type === "BLOCK") {
        if (between(a, t, "BLOCK")) return { status: 409, type: "", id: "", code: 24003 };
        if (count((r) => r.type === "BLOCK" && r.s === a) >= 10) return { status: 409, type: "", id: "", code: 24047 };
      } else {
        if (between(a, t, "FRIEND")) return { status: 409, type: "", id: "", code: 24012 };
        if (between(a, t, "FRIEND_REQUEST")) return { status: 409, type: "", id: "", code: 24003 };
        const back = between(t, a, "FRIEND_REQUEST");
        if (back) {
          if (count((r) => r.type === "FRIEND" && (r.s === a || r.t === a)) >= 50) return { status: 409, type: "", id: "", code: 24044 };
          w.rel.splice(w.rel.indexOf(back), 1);
          const f = { id: "r" + ++w.relId, type: "FRIEND", s: a, t };
          w.rel.push(f);
          return { status: 200, type: "FRIEND", id: f.id, code: 0 };
        }
        if (count((r) => r.type === "FRIEND_REQUEST" && r.s === a) >= 10 || count((r) => r.type === "FRIEND_REQUEST" && r.t === t) >= 10) return { status: 409, type: "", id: "", code: 24045 };
      }
      const r = { id: "r" + ++w.relId, type, s: a, t };
      w.rel.push(r);
      return { status: 200, type, id: r.id, code: 0 };
    },
    async deleteRelationship(a, rid) {
      await tick();
      const i = w.rel.findIndex((r) => r.id === rid);
      if (i < 0) return 404;
      w.rel.splice(i, 1);
      return 204;
    },
    async playerName(p) { if (!w.names[p]) throw err(404); return w.names[p]; },
    async boardEntry(p, b) {
      if (!b) return w.board[p] || null;
      const s = w.boards[b];
      if (!s || s[p] === undefined) return null;
      return { score: s[p], rank: Object.entries(s).sort((x, y) => y[1] - x[1]).findIndex((e) => e[0] === p) + 1 };
    },
    async addScore(b, p, score) { if (w.missing.includes(b)) throw err(404); const s = w.boards[b] || (w.boards[b] = {}); s[p] = Math.max(s[p] === undefined ? -Infinity : s[p], score); },
    async boardPage(b, offset, limit) { return Object.entries(w.boards[b] || {}).sort((x, y) => y[1] - x[1]).slice(offset, offset + limit).map(([playerId, score], i) => ({ playerId, score, rank: offset + i })); },
  };
  w.call = async (n, action, payload, env) => {
    const a = await script({ params: { action, payloadJson: payload === undefined ? "" : typeof payload === "string" ? payload : JSON.stringify(payload) },
      context: { playerId: n === null ? null : id(n), environmentName: env || "development", projectId: "p" }, logger: { error: (m) => { w.lastError = m; } } });
    assert.deepStrictEqual(Object.keys(a).sort(), ["dataJson", "reason", "status"], "strict client answer");
    return { s: a.status, r: a.reason, d: JSON.parse(a.dataJson) };
  };
  w.snap = (extra) => Object.assign({ session: "session-0001", seq: 1, avatarId: 0, level: 5, power: 900, highestLevel: 3, levelsCompleted: 3, victories: 7, zombies: 120, achievements: 2 }, extra || {});
  w.join = async (n, name, extra) => {
    w.names[id(n)] = name || "Cmdr" + n + "#" + (10000 + n);
    const a = await w.call(n, "ensure", w.snap(extra));
    assert.strictEqual(a.s, "ok", a.r);
    w.codes[n] = a.d.me.code;
    return a.d.me.code;
  };
  script._deps = w.deps;
  return w;
}

test("refuses unauthenticated, other environments, bad payloads and unknown actions", async () => {
  const w = world();
  assert.strictEqual((await w.call(null, "overview")).r, "unauthenticated");
  assert.strictEqual((await w.call(1, "overview", {}, "production")).s, "disabled");
  assert.strictEqual((await w.call(1, "overview", "{bad")).r, "bad_payload");
  assert.strictEqual((await w.call(1, "overview", "[]")).r, "bad_payload");
  assert.strictEqual((await w.call(1, "search", "x".repeat(5000))).r, "payload_too_large");
  assert.strictEqual((await w.call(1, "nope", {})).r, "unknown_action");
});

test("ensure is idempotent, keeps the code, and never takes identity from the payload", async () => {
  const w = world();
  const code = await w.join(1, "Nova#12345");
  assert.match(code, /^ALN-[2-9A-Z]{4}-[2-9A-Z]{4}$/);
  const again = await w.call(1, "ensure", w.snap({ seq: 2, level: 6 }));
  assert.strictEqual(again.d.me.code, code);
  assert.strictEqual(again.d.me.level, 6);
  assert.strictEqual((await w.call(1, "ensure", Object.assign(w.snap({ seq: 3 }), { playerId: id(9) }))).r, "invalid_snapshot");
  assert.strictEqual((await w.call(1, "ensure", w.snap({ seq: 4, coins: 5 }))).r, "invalid_snapshot", "private fields refused");
  assert.strictEqual((await w.call(1, "ensure", w.snap({ seq: 5, level: -5 }))).r, "invalid_snapshot");
});

test("without the server salt nothing is created", async () => {
  const w = world();
  delete w.custom["soc-config"];
  w.names[id(1)] = "Nova#12345";
  assert.strictEqual((await w.call(1, "ensure", w.snap())).r, "not_configured");
  assert.ok(!w.players[id(1)] || !w.players[id(1)].soc_profile);
});

test("concurrent creation on two devices yields one code and one claim", async () => {
  for (let i = 0; i < 25; i++) {
    const w = world();
    w.jitter = 12;
    w.names[id(1)] = "Nova#12345";
    const [a, b] = await Promise.all([w.call(1, "ensure", w.snap()), w.call(1, "ensure", w.snap({ session: "session-0002" }))]);
    assert.strictEqual(a.s + b.s, "okok");
    assert.strictEqual(a.d.me.code, b.d.me.code);
    assert.strictEqual(Object.keys(w.custom).filter((k) => k.startsWith("soccode-")).length, 1);
  }
});

test("a Friend Code collision: the later claim moves on, each code resolves to its owner", async () => {
  for (let i = 0; i < 25; i++) {
    const w = world();
    w.jitter = 10;
    const first = I.deriveCode("s".repeat(64), id(1), 0);
    w.names[id(1)] = "Nova#11111";
    const sleep = w.deps.sleep;
    let done = false;
    w.deps.sleep = async (ms) => { // a competing, earlier claim becomes visible while player 1 waits for the settle time
      if (!done) { done = true; w.custom["soccode-" + first]["c_" + id(0)] = { value: {}, created: "2020-01-01T00:00:00Z" }; }
      return sleep(ms);
    };
    const a = await w.call(1, "ensure", w.snap());
    assert.strictEqual(a.s, "ok");
    assert.notStrictEqual(a.d.me.code, I.formatCode(first), "the earlier claim wins");
    assert.ok(!w.custom["soccode-" + first]["c_" + id(1)], "the losing claim is removed");
    await w.join(2, "Vega#22222");
    const r = await w.call(2, "search", { query: a.d.me.code });
    assert.deepStrictEqual(r.d.results.map((x) => x.displayName), ["Nova"]);
  }
});

test("two different players racing for the SAME code: exactly one owner", async () => {
  for (let i = 0; i < 60; i++) {
    const w = world();
    w.jitter = 14;
    const code = "ABCD2345";
    // the claim protocol of claimCode, run concurrently by two players on one code
    const claim = async (n) => {
      const c = "soccode-" + code, me = id(n);
      const before = I.winningClaim(await w.deps.getCustom(c));
      if (before && before !== me) return false;
      if (!before) {
        await w.deps.setCustom(c, "c_" + me, { v: 1 });
        await w.deps.sleep(2200);
        if (I.winningClaim(await w.deps.getCustom(c)) !== me) { await w.deps.deleteCustom(c, "c_" + me); return false; }
      }
      return true;
    };
    const won = await Promise.all([claim(1), claim(2), claim(3)]);
    assert.strictEqual(won.filter(Boolean).length, 1);
  }
});

test("winner rule is deterministic for equal server times; an orphan claim resolves to nobody", async () => {
  const c = [{ key: "c_bbb", created: "t1" }, { key: "c_aaa", created: "t1" }, { key: "c_zzz", created: "t0" }];
  assert.strictEqual(I.winningClaim(c), "zzz");
  assert.strictEqual(I.winningClaim(c.slice(0, 2)), "aaa");
  const w = world();
  await w.join(1, "Nova#12345");
  w.custom["soccode-22222222"] = { ["c_" + id(1)]: { value: {}, created: "2026-01-01T00:00:00Z" } };
  assert.strictEqual((await w.call(1, "search", { query: "ALN-2222-2222" })).d.results.length, 0);
});

test("codes: no sequence, case-insensitive input, unique over many players", () => {
  const seen = new Set();
  for (let i = 0; i < 5000; i++) seen.add(I.deriveCode("k".repeat(64), id(i), 0));
  assert.strictEqual(seen.size, 5000);
  assert.strictEqual(I.parseCode(" aln 7k9x-2p4q "), "7K9X2P4Q");
  for (const bad of ["", "ALN-", "ALN-7K9X-2P4", "ALN-7K9X-2P40", "XYZ-7K9X-2P4Q", "7K9X2P4Q", null, "A".repeat(64)]) assert.strictEqual(I.parseCode(bad), null, String(bad));
});

test("search: code, handle, name prefix, duplicates, accents, self excluded, no private fields", async () => {
  const w = world();
  const a = await w.join(1, "Nova#11111");
  await w.join(2, "Nova#22222");
  await w.join(3, "NovaRanger#33333");
  await w.join(4, "TranNova#44444", { displayName: "Trần Nova" });
  const names = async (q) => (await w.call(1, "search", { query: q })).d.results.map((r) => r.displayName + "|" + r.handle);
  assert.deepStrictEqual(await names("  NOVA "), ["Nova|Nova#22222", "NovaRanger|NovaRanger#33333"], "duplicates told apart by the handle, self excluded");
  assert.deepStrictEqual(await names("nova#22222"), ["Nova|Nova#22222"]);
  assert.deepStrictEqual(await names("Trần Nova"), ["Trần Nova|TranNova#44444"]);
  assert.deepStrictEqual(await names("trannova"), ["Trần Nova|TranNova#44444"]);
  assert.deepStrictEqual((await w.call(2, "search", { query: a.toLowerCase() })).d.results.map((r) => r.handle), ["Nova#11111"]);
  const card = (await w.call(2, "search", { query: a })).d.results[0];
  assert.deepStrictEqual(Object.keys(card).sort(), ["achievements", "avatarId", "code", "displayName", "frame", "handle", "highestLevel", "level", "levelsCompleted", "memberId", "power",
    "profileAvailable", "showOnline", "showcase", "state", "title", "updatedAt", "victories", "zombies"].sort());
  assert.strictEqual(card.memberId, "", "no Player ID in search results");
  assert.match(card.updatedAt, /^[0-9]{4}-[0-9]{2}-[0-9]{2}$/, "others see a day, never a last-seen time");
  await w.call(1, "privacy", { visibility: "private" });
  assert.strictEqual((await w.call(2, "search", { query: a })).d.results[0].updatedAt, "", "private: nothing");
  await w.call(1, "privacy", { visibility: "everyone" });
  assert.ok(!JSON.stringify(card).includes(id(1)));
});

test("search: malformed, short, oversized and deep paging are refused; pages are bounded", async () => {
  const w = world();
  await w.join(0, "Seeker#90000");
  for (const q of ["", "  ", "<b>", "x".repeat(41), "a#b", "\u0001abc", 5]) assert.strictEqual((await w.call(0, "search", { query: q })).r, "invalid_query", String(q));
  assert.strictEqual((await w.call(0, "search", { query: "ab" })).r, "query_too_short");
  assert.strictEqual((await w.call(0, "search", { query: "指挥官" })).r, "query_too_short", "no latin letters: unsupported, said so");
  assert.strictEqual((await w.call(0, "search", { query: "abc", offset: 10000 })).r, "invalid_query");
  for (let i = 1; i <= 25; i++) await w.join(i, "Zorg" + String(i).padStart(2, "0") + "#" + (20000 + i));
  const p1 = await w.call(0, "search", { query: "zorg" });
  assert.strictEqual(p1.d.results.length, 20);
  assert.strictEqual(p1.d.nextOffset, 20);
  const p2 = await w.call(0, "search", { query: "zorg", offset: 20 });
  assert.strictEqual(p2.d.results.length, 5);
  assert.strictEqual(p2.d.nextOffset, -1);
});

test("display name: only an accented spelling of the server-read handle; unsafe names hidden from the directory", async () => {
  assert.strictEqual(I.displayName("TranNova#1234", "Admin Nova"), "TranNova");
  assert.strictEqual(I.displayName("TranNova#1234", "<b>Tran Nova</b>"), "TranNova");
  assert.strictEqual(I.displayName("TranNova#1234", "Trần Nova‮"), "TranNova", "no direction overrides");
  assert.strictEqual(I.displayName("F4gzilla#1234", "x"), "Commander");
  const w = world();
  await w.join(1, "Official1#55555");
  await w.join(2, "Nova#22222");
  assert.strictEqual((await w.call(2, "search", { query: "official" })).d.results.length, 0);
  assert.strictEqual((await w.call(2, "search", { query: "Official1#55555" })).d.results.length, 0);
});

test("privacy: hidden from search (name, handle), requests nobody, visibility friends / private", async () => {
  const w = world();
  const a = await w.join(1, "Nova#11111");
  await w.join(2, "Vega#22222");
  assert.strictEqual((await w.call(1, "privacy", { searchable: "yes" })).r, "invalid_privacy");
  assert.strictEqual((await w.call(1, "privacy", { admin: true })).r, "invalid_privacy");
  const r = await w.call(1, "privacy", { searchable: false, visibility: "friends" });
  assert.strictEqual(r.d.privacy.searchable, false);
  assert.strictEqual(r.d.privacy.requests, "everyone", "other settings kept");
  assert.strictEqual((await w.call(2, "search", { query: "nova" })).d.results.length, 0);
  assert.strictEqual((await w.call(2, "search", { query: "Nova#11111" })).d.results.length, 0);
  const byCode = (await w.call(2, "search", { query: a })).d.results[0];
  assert.strictEqual(byCode.profileAvailable, false);
  assert.strictEqual(byCode.level, -1);
  assert.strictEqual(byCode.power, -1);
  assert.strictEqual((await w.call(2, "profile", { target: a })).d.card.level, -1);
  await w.call(1, "privacy", { requests: "nobody" });
  assert.strictEqual((await w.call(2, "send", { target: a })).r, "privacy_restricted");
  await w.call(1, "privacy", { requests: "everyone" });
  assert.strictEqual((await w.call(2, "send", { target: a })).r, "sent");
  assert.strictEqual((await w.call(1, "accept", { target: id(2) })).r, "accepted");
  assert.strictEqual((await w.call(2, "profile", { target: id(1) })).d.card.level, 5, "friends may see it");
  await w.call(1, "privacy", { visibility: "private" });
  assert.strictEqual((await w.call(2, "profile", { target: id(1) })).d.card.level, -1);
  await w.call(1, "update", w.snap({ seq: 9, level: 8 })); // a later stats update must not undo the privacy
  assert.strictEqual((await w.call(2, "profile", { target: id(1) })).d.card.level, -1);
  assert.strictEqual((await w.call(2, "search", { query: "nova" })).d.results.length, 0);
});

test("request life cycle: send, duplicate, self, accept, already friends, decline, cancel, remove", async () => {
  const w = world();
  const a = await w.join(1), b = await w.join(2);
  assert.strictEqual((await w.call(1, "send", { target: a })).r, "self");
  assert.strictEqual((await w.call(1, "send", { target: b })).r, "sent");
  assert.strictEqual((await w.call(1, "send", { target: b })).r, "request_already_sent");
  const o = (await w.call(2, "overview")).d;
  assert.deepStrictEqual(o.incoming, [id(1)]);
  assert.strictEqual(o.cards[0].state, "incoming");
  assert.strictEqual((await w.call(1, "accept", { target: id(2) })).r, "request_not_found", "the sender cannot accept");
  assert.strictEqual((await w.call(3, "accept", { target: id(1) })).r, "request_not_found");
  assert.strictEqual((await w.call(2, "accept", { target: a })).r, "accepted");
  assert.strictEqual((await w.call(2, "accept", { target: id(1) })).r, "already_friends");
  assert.strictEqual((await w.call(1, "send", { target: b })).r, "already_friends");
  assert.deepStrictEqual((await w.call(1, "overview")).d.friends, [id(2)]);
  assert.strictEqual((await w.call(1, "remove", { target: id(2) })).s, "ok");
  assert.deepStrictEqual((await w.call(2, "overview")).d.friends, []);
  assert.strictEqual((await w.call(1, "remove", { target: id(2) })).r, "not_friends");
  await w.call(1, "send", { target: b });
  assert.strictEqual((await w.call(2, "decline", { target: id(1) })).s, "ok");
  assert.deepStrictEqual((await w.call(1, "overview")).d.outgoing, []);
  await w.call(1, "send", { target: b });
  assert.strictEqual((await w.call(2, "cancel", { target: id(1) })).r, "request_not_found", "only the sender can cancel");
  assert.strictEqual((await w.call(1, "cancel", { target: b })).s, "ok");
  assert.deepStrictEqual((await w.call(2, "overview")).d.incoming, []);
  assert.ok(w.players[id(2)].soc_profile, "profiles survive every relationship change");
});

test("reciprocal request becomes a friendship; unknown and unregistered targets are refused before Friends is called", async () => {
  const w = world();
  const a = await w.join(1), b = await w.join(2);
  await w.call(1, "send", { target: b });
  assert.strictEqual((await w.call(2, "send", { target: a })).r, "accepted");
  const before = w.calls;
  for (const t of ["ALN-2222-2222", "Ghost#12345", id(77), "", null, "x".repeat(100)]) assert.strictEqual((await w.call(1, "send", { target: t })).r, "player_unavailable", String(t));
  assert.strictEqual(w.calls, before);
  w.names[id(5)] = "New#55555";
  assert.strictEqual((await w.call(5, "send", { target: a })).r, "profile_required");
});

test("block: ends friendship and requests, hides both ways, indistinguishable from unknown, unblock restores nothing", async () => {
  const w = world();
  const a = await w.join(1, "Nova#11111"), b = await w.join(2, "Vega#22222");
  await w.call(1, "send", { target: b });
  await w.call(2, "accept", { target: id(1) });
  assert.strictEqual((await w.call(2, "block", { target: id(1) })).s, "ok");
  assert.strictEqual(w.rel.filter((r) => r.type !== "BLOCK").length, 0);
  assert.strictEqual((await w.call(1, "search", { query: "vega" })).d.results.length, 0, "the blocker is hidden");
  assert.strictEqual((await w.call(1, "search", { query: b })).d.results.length, 0);
  assert.strictEqual((await w.call(2, "search", { query: "nova" })).d.results.length, 0);
  const unknown = await w.call(1, "send", { target: "ALN-2222-2222" }), blocked = await w.call(1, "send", { target: b });
  assert.deepStrictEqual(blocked, unknown);
  assert.deepStrictEqual(await w.call(1, "profile", { target: b }), await w.call(1, "profile", { target: "ALN-2222-2222" }));
  assert.strictEqual((await w.call(2, "send", { target: a })).r, "blocked_by_you");
  assert.deepStrictEqual((await w.call(2, "overview")).d.blocked, [id(1)]);
  assert.strictEqual((await w.call(1, "unblock", { target: id(2) })).r, "not_blocked", "nobody else can lift it");
  assert.strictEqual((await w.call(2, "unblock", { target: id(1) })).s, "ok");
  assert.deepStrictEqual((await w.call(2, "overview")).d.friends, []);
  assert.strictEqual((await w.call(1, "search", { query: "vega" })).d.results.length, 1);
  await w.call(1, "send", { target: b });
  assert.strictEqual((await w.call(2, "block", { target: a })).s, "ok", "blocking a pending requester");
  assert.deepStrictEqual((await w.call(1, "overview")).d.outgoing, []);
});

test("overview finishes an interrupted block and rebuilds the derived list", async () => {
  const w = world();
  await w.join(1);
  const b = await w.join(2);
  await w.call(1, "send", { target: b });
  await w.call(2, "accept", { target: id(1) });
  w.rel.push({ id: "x", type: "BLOCK", s: id(2), t: id(1) }); // block created, cleanup lost
  const o = (await w.call(2, "overview")).d;
  assert.deepStrictEqual(o.friends, []);
  assert.deepStrictEqual(o.blocked, [id(1)]);
  assert.ok(w.custom["socblk-" + id(1)]["b_" + id(2)]);
  assert.strictEqual(w.rel.filter((r) => r.type === "FRIEND").length, 0);
});

test("a block placed while a request is being sent wins", async () => {
  const w = world();
  await w.join(1);
  const b = await w.join(2);
  const create = w.deps.createRelationship;
  w.deps.createRelationship = async (x, type, t) => {
    const r = await create(x, type, t);
    if (type === "FRIEND_REQUEST") w.rel.push({ id: "late", type: "BLOCK", s: id(2), t: id(1) });
    return r;
  };
  assert.strictEqual((await w.call(1, "send", { target: b })).r, "player_unavailable");
  assert.strictEqual(w.rel.filter((r) => r.type === "FRIEND_REQUEST").length, 0);
});

test("accept racing a cancellation never leaves a surprise outgoing request", async () => {
  const w = world();
  await w.join(1);
  const b = await w.join(2);
  await w.call(1, "send", { target: b });
  const create = w.deps.createRelationship;
  w.deps.createRelationship = async (x, type, t) => { w.rel.length = 0; return create(x, type, t); }; // cancelled in between
  assert.strictEqual((await w.call(2, "accept", { target: id(1) })).r, "request_not_found");
  assert.strictEqual(w.rel.length, 0);
});

test("simultaneous cross requests and accept + cancel end in one consistent state", async () => {
  for (let i = 0; i < 40; i++) {
    const w = world();
    w.jitter = 8;
    const a = await w.join(1), b = await w.join(2);
    await Promise.all([w.call(1, "send", { target: b }), w.call(2, "send", { target: a })]);
    assert.strictEqual(w.rel.length, 1, "never a friendship AND a request");
    w.rel.length = 0;
    await w.call(1, "send", { target: b });
    const [x] = await Promise.all([w.call(2, "accept", { target: id(1) }), w.call(1, "cancel", { target: id(2) })]);
    const friends = w.rel.filter((r) => r.type === "FRIEND").length;
    assert.strictEqual(w.rel.filter((r) => r.type === "FRIEND_REQUEST").length, 0);
    assert.strictEqual(friends === 1, x.s === "ok", "the accept answer matches the state: " + JSON.stringify(x));
  }
});

test("limits: pending, friends, blocks, target inbox", async () => {
  const w = world();
  const a = await w.join(1);
  const codes = [];
  for (let i = 10; i < 23; i++) codes.push(await w.join(i));
  for (let i = 0; i < 10; i++) assert.strictEqual((await w.call(1, "send", { target: codes[i] })).r, "sent");
  w.now += 3700_000;
  assert.strictEqual((await w.call(1, "send", { target: codes[10] })).r, "pending_limit");
  w.rel.length = 0;
  for (let i = 10; i < 20; i++) await w.call(i, "send", { target: a });
  assert.strictEqual((await w.call(20, "send", { target: a })).r, "target_inbox_full");
  w.rel.length = 0;
  for (let i = 0; i < 50; i++) w.rel.push({ id: "f" + i, type: "FRIEND", s: id(1), t: id(500 + i) });
  assert.strictEqual((await w.call(1, "send", { target: codes[10] })).r, "friend_limit");
  assert.strictEqual((await w.call(21, "send", { target: a })).r, "target_friend_limit");
  w.rel.length = 0;
  w.now += 61_000;
  for (let i = 0; i < 10; i++) assert.strictEqual((await w.call(1, "block", { target: codes[i] })).s, "ok");
  assert.strictEqual((await w.call(1, "block", { target: codes[10] })).r, "block_limit");
});

test("rate limits are enforced on the server, also against parallel calls", async () => {
  const w = world();
  await w.join(1);
  await w.join(2);
  let limited = 0;
  for (let i = 0; i < 35; i++) if ((await w.call(1, "search", { query: "cmdr" })).r === "rate_limited") limited++;
  assert.strictEqual(limited, 5);
  w.now += 61_000;
  assert.strictEqual((await w.call(1, "search", { query: "cmdr" })).s, "ok", "the window reopens");
  const p = world();
  p.jitter = 6;
  await p.join(1);
  const answers = await Promise.all(Array.from({ length: 60 }, () => p.call(1, "search", { query: "cmdr" })));
  assert.ok(answers.filter((x) => x.s === "ok").length <= 30);
  const h = world();
  await h.join(1);
  const codes = [];
  for (let i = 10; i < 22; i++) codes.push(await h.join(i));
  let sent = 0, refused = 0;
  for (const c of codes) {
    const r = await h.call(1, "send", { target: c });
    if (r.r === "sent") { sent++; await h.call(1, "cancel", { target: c }); } else if (r.r === "request_rate_limited") refused++;
    h.now += 2000;
  }
  assert.strictEqual(sent, 10);
  assert.strictEqual(refused, 2, "10 per hour even when requests are cancelled");
});

test("stale or out-of-order snapshots never overwrite newer ones", async () => {
  const w = world();
  await w.join(1, "Nova#11111", { seq: 5, level: 9 });
  const r = await w.call(1, "update", w.snap({ seq: 4, level: 2 }));
  assert.strictEqual(r.r, "stale_update");
  assert.strictEqual(r.d.me.level, 9);
  assert.strictEqual((await w.call(1, "update", w.snap({ session: "session-0002", seq: 1, level: 10 }))).d.me.level, 10, "a new session continues");
});

test("a failing Friends service is an error, never a fake success", async () => {
  const w = world();
  const a = await w.join(1);
  await w.join(2);
  w.failCreate = { status: 503, type: "", id: "", code: 0 };
  assert.strictEqual((await w.call(2, "send", { target: a })).r, "service_unavailable");
  w.failCreate = { status: 429, type: "", id: "", code: 0 };
  assert.strictEqual((await w.call(2, "send", { target: a })).r, "rate_limited");
  w.failCreate = null;
  w.deps.relationships = async () => { throw { response: { status: 500 } }; };
  const r = await w.call(2, "send", { target: a });
  assert.strictEqual(r.s, "error");
  assert.ok(!/Bearer|token|PLAYER/.test(w.lastError || ""));
});

test("cards only for people the caller is related to; profile shows server-checked rank", async () => {
  const w = world();
  const a = await w.join(1), b = await w.join(2);
  await w.join(3);
  assert.deepStrictEqual((await w.call(1, "cards", { targets: [id(2), id(3)] })).d.cards, []);
  assert.strictEqual((await w.call(1, "profile", { target: id(3) })).r, "player_unavailable", "a raw Player ID is not an address");
  await w.call(1, "send", { target: b });
  await w.call(2, "accept", { target: id(1) });
  assert.strictEqual((await w.call(1, "cards", { targets: [id(2), id(3)] })).d.cards.length, 1);
  w.board[id(2)] = { score: 1490, rank: 4 };
  const p = (await w.call(1, "profile", { target: b })).d;
  assert.strictEqual(p.campaignScore, 1490);
  assert.strictEqual(p.leaderboardRank, 4);
  assert.strictEqual((await w.call(2, "profile", { target: a })).d.leaderboardRank, -1, "unranked is unavailable, not zero");
  // friend count: a number for a visible profile, nothing for a private one
  assert.strictEqual((await w.call(3, "profile", { target: a })).d.friendCount, 1, "a stranger sees the number");
  assert.strictEqual((await w.call(2, "profile", { target: a })).d.friendCount, 1);
  assert.strictEqual((await w.call(2, "profile", { target: b })).d.friendCount, 1, "own profile");
  await w.call(1, "privacy", { visibility: "private" });
  assert.strictEqual((await w.call(2, "profile", { target: a })).d.friendCount, -1);
  delete w.players[id(2)].soc_profile; // deleted / never registered account
  const o = (await w.call(1, "overview")).d;
  assert.strictEqual(o.cards[0].profileAvailable, false);
});

test("erase removes every custom social record of the caller", async () => {
  const w = world();
  await w.join(1);
  const b = await w.join(2);
  const c = await w.join(3);
  await w.call(1, "send", { target: b });
  await w.call(1, "block", { target: c });
  assert.strictEqual((await w.call(1, "erase", {})).r, "confirmation_required");
  assert.strictEqual((await w.call(1, "erase", { confirm: "ERASE" })).r, "erased");
  assert.ok(!JSON.stringify(w.custom).includes(id(1)));
  assert.deepStrictEqual(Object.keys(w.players[id(1)]), []);
  assert.ok(!w.rel.some((r) => r.s === id(1) || r.t === id(1)));
  assert.strictEqual((await w.call(2, "overview")).d.incoming.length, 0);
});

// ================================================================ Social Phase 3: gifts, cosmetics, rankings

async function friendsWith(w, a, others) {
  for (const n of others) {
    await w.call(a, "send", { target: w.codes[n] });
    assert.strictEqual((await w.call(n, "accept", { target: id(a) })).s, "ok");
  }
}

test("gifts: only friends, once per friend per UTC day, amount set by the server", async () => {
  const w = world();
  await w.join(1, "Nova#11111");
  await w.join(2, "Vega#22222");
  await w.join(3, "Orion#33333");
  await friendsWith(w, 1, [2]);
  assert.strictEqual((await w.call(1, "gift_send", { targets: [id(3)] })).r, "not_friends", "a stranger gets nothing");
  assert.strictEqual((await w.call(1, "gift_send", { targets: [id(1)] })).r, "not_friends", "never to yourself");
  assert.strictEqual((await w.call(1, "gift_send", { targets: ["bad id"] })).r, "invalid_target");
  const s = await w.call(1, "gift_send", { targets: [id(2)], amount: 999 });
  assert.strictEqual(s.r, "sent");
  assert.deepStrictEqual(s.d.sent, [id(2)]);
  assert.strictEqual(s.d.state.sent, 1);
  assert.strictEqual((await w.call(1, "gift_send", { targets: [id(2)] })).r, "already_sent");
  const g = (await w.call(2, "gifts")).d;
  assert.strictEqual(g.claimable, 1);
  assert.strictEqual(g.inbox[0].amount, 2, "the payload amount is ignored");
  assert.strictEqual(g.inbox[0].name, "Nova");
  assert.strictEqual(g.inbox[0].from, id(1), "a friend's id is known to the recipient");
  assert.match(g.resetsAt, /T00:00:00\.000Z$/);
  assert.deepStrictEqual(g.config, { amount: 2, maxSend: 10, maxClaim: 10, maxEnergy: 20, expiresHours: 72, version: 1 });
  // next UTC day: allowed again, the same gift id is not reused
  w.now = I.nextWeekMs(w.now) + 3600000;
  assert.strictEqual((await w.call(1, "gift_send", { targets: [id(2)] })).r, "sent");
  assert.strictEqual((await w.call(2, "gifts")).d.claimable, 2);
});

test("gifts: send all respects 10 sends a day; claim all respects 10 claims, 20 energy and the device capacity", async () => {
  const w = world();
  await w.join(1, "Nova#11111");
  const others = [];
  for (let n = 10; n < 22; n++) { await w.join(n); others.push(n); }
  await friendsWith(w, 1, others.slice(0, 6));
  w.now += 3700_000; // friend request hourly limit
  await friendsWith(w, 1, others.slice(6));
  const all = await w.call(1, "gift_send", { all: true });
  assert.strictEqual(all.d.sent.length, 10);
  assert.strictEqual(all.r, "partial");
  assert.strictEqual(all.d.refused.filter((r) => r.reason === "daily_send_limit").length, 2);
  assert.strictEqual((await w.call(1, "gift_send", { all: true })).r, "daily_send_limit");
  // twelve friends send to player 1
  for (const n of others) assert.strictEqual((await w.call(n, "gift_send", { targets: [id(1)] })).r, "sent");
  assert.strictEqual((await w.call(1, "gifts")).d.claimable, 12);
  assert.strictEqual((await w.call(1, "gift_claim", { all: true, capacity: 0 })).r, "energy_full", "no room: nothing claimed");
  const c1 = await w.call(1, "gift_claim", { all: true, capacity: 5 });
  assert.strictEqual(c1.d.amount, 4, "only whole gifts that fit");
  assert.strictEqual(c1.r, "energy_full");
  const c2 = await w.call(1, "gift_claim", { all: true, capacity: 100 });
  assert.strictEqual(c2.d.amount, 16, "20 energy a day in total");
  assert.strictEqual(c2.r, "daily_claim_limit");
  assert.strictEqual(c2.d.state.claimed, 10);
  assert.strictEqual(c2.d.state.energyToday, 20);
  assert.strictEqual((await w.call(1, "gift_claim", { all: true, capacity: 100 })).r, "daily_claim_limit");
  assert.strictEqual(c2.d.state.claimable, 2, "the rest stays in the inbox");
});

test("gifts: claim is recorded once, recovered until acknowledged, and a double claim never pays twice", async () => {
  for (let i = 0; i < 20; i++) {
    const w = world();
    w.jitter = 10;
    await w.join(1);
    await w.join(2);
    await w.join(3);
    await friendsWith(w, 1, [2, 3]);
    await w.call(2, "gift_send", { targets: [id(1)] });
    await w.call(3, "gift_send", { targets: [id(1)] });
    const [a, b] = await Promise.all([w.call(1, "gift_claim", { all: true, capacity: 50 }), w.call(1, "gift_claim", { all: true, capacity: 50 })]);
    const paid = [a, b].filter((x) => x.s === "ok");
    assert.strictEqual(paid.reduce((t, x) => t + x.d.amount, 0), 4, "both gifts, once: " + JSON.stringify([a.r, b.r]));
    const g = (await w.call(1, "gifts")).d;
    assert.strictEqual(g.pending.reduce((t, x) => t + x.amount, 0), 4, "recovery list until the device confirms");
    assert.strictEqual((await w.call(1, "gift_ack", { txIds: g.pending.map((t) => t.tx) })).d.acknowledged, g.pending.length);
    assert.strictEqual((await w.call(1, "gift_ack", { txIds: g.pending.map((t) => t.tx) })).r, "already_acknowledged");
    assert.deepStrictEqual((await w.call(1, "gifts")).d.pending, []);
  }
  const w = world();
  assert.strictEqual((await w.call(1, "gift_ack", { txIds: ["gift_x"] })).r, "invalid_transaction");
  assert.strictEqual((await w.call(1, "gift_claim", { all: true })).r, "invalid_capacity");
  assert.strictEqual((await w.call(1, "gift_claim", { giftIds: ["nope"], capacity: 5 })).r, "invalid_gift");
});

test("gifts: expire after 72 hours, daily counters reset at 00:00 UTC, a full inbox releases the reservation", async () => {
  const w = world();
  await w.join(1);
  await w.join(2);
  await friendsWith(w, 1, [2]);
  await w.call(2, "gift_send", { targets: [id(1)] });
  w.now += 72 * 3600000 + 1;
  const g = (await w.call(1, "gifts")).d;
  assert.strictEqual(g.claimable, 0);
  assert.strictEqual(g.inbox[0].status, "expired");
  assert.strictEqual((await w.call(1, "gift_claim", { giftIds: [g.inbox[0].id], capacity: 10 })).r, "already_claimed_or_expired");
  // full inbox
  const box = w.players[id(1)].gift_inbox.value;
  box.gifts = [];
  for (let i = 0; i < 100; i++) box.gifts.push({ id: "g20270101" + String(i).padStart(16, "0"), from: id(9), amount: 2, created: w.now, expires: w.now + 1e9, status: "pending" });
  const r = await w.call(2, "gift_send", { targets: [id(1)] });
  assert.strictEqual(r.r, "target_inbox_full");
  assert.strictEqual(r.d.state.sent, 0, "reservation released");
  assert.strictEqual(r.d.state.totalSent, 1, "only the delivered gift counts");
});

test("gifts: a delivery lost after the reservation is repaired by the next overview", async () => {
  const w = world();
  await w.join(1);
  await w.join(2);
  await friendsWith(w, 1, [2]);
  const set = w.deps.setPlayer;
  w.deps.setPlayer = async (p, items) => { if (p === id(1) && items.some((x) => x.key === "gift_inbox")) throw Object.assign(new Error("x"), { response: { status: 503 } }); return set(p, items); };
  const r = await w.call(2, "gift_send", { targets: [id(1)] });
  assert.strictEqual(r.r, "delivery_pending");
  assert.strictEqual(r.d.state.sent, 1, "the reservation stays so the gift is not sent twice");
  w.deps.setPlayer = set;
  assert.strictEqual((await w.call(1, "gifts")).d.claimable, 0, "not delivered yet");
  await w.call(2, "gifts"); // the sender's next look repairs it
  assert.strictEqual((await w.call(1, "gifts")).d.claimable, 1);
  await w.call(2, "gifts");
  assert.strictEqual((await w.call(1, "gifts")).d.claimable, 1, "idempotent repair");
  assert.deepStrictEqual(w.players[id(2)].gift_sent.value.unconfirmed, []);
});

test("cosmetics: defaults owned, unlocks decided by the server, equip only what is owned, card carries title + frame", async () => {
  const w = world();
  await w.join(1, "Nova#11111", { zombies: 100, level: 2, levelsCompleted: 1 });
  await w.join(2, "Vega#22222");
  let c = (await w.call(1, "cosmetics")).d;
  assert.deepStrictEqual(c.owned.sort(), ["a_001", "a_002", "a_003", "a_004", "a_005", "f_basic", "f_gold", "f_hazard", "f_holo", "f_inferno", "t_recruit"]);
  assert.deepStrictEqual(c.equipped, { title: "t_recruit", frame: "f_basic", avatar: "a_001" });
  assert.strictEqual((await w.call(1, "equip", { title: "t_exterminator" })).r, "not_owned");
  assert.strictEqual((await w.call(1, "equip", { title: "t_made_up" })).r, "not_owned");
  assert.strictEqual((await w.call(1, "equip", { owned: ["t_overlord"] })).r, "invalid_equip");
  await w.call(1, "update", w.snap({ seq: 2, zombies: 12000, level: 5 }));
  c = (await w.call(1, "cosmetics")).d;
  assert.ok(c.owned.includes("t_exterminator") && c.owned.includes("t_zombie_hunter") && !c.owned.includes("f_silver"), "frames are free or bought, never stat-unlocked");
  assert.ok(c.newly.includes("t_exterminator"));
  assert.ok(c.badges.includes("a_zombie_exterminator_3") && !c.badges.includes("a_zombie_exterminator_4"));
  assert.strictEqual((await w.call(1, "equip", { title: "t_exterminator", frame: "f_holo", showcase: ["a_zombie_exterminator_3"] })).r, "equipped");
  assert.strictEqual((await w.call(1, "equip", { showcase: ["a_zombie_exterminator_4"] })).r, "not_unlocked");
  assert.strictEqual((await w.call(1, "equip", { showcase: ["a_first_victory", "a_first_victory"] })).r, "invalid_equip");
  const card = (await w.call(2, "search", { query: "nova" })).d.results[0];
  assert.strictEqual(card.title, "t_exterminator");
  assert.strictEqual(card.frame, "f_holo");
  assert.deepStrictEqual(card.showcase, ["a_zombie_exterminator_3"]);
  // a lower reported number later never takes ownership away
  await w.call(1, "update", w.snap({ session: "session-0002", seq: 1, zombies: 10 }));
  assert.ok((await w.call(1, "cosmetics")).d.owned.includes("t_exterminator"));
  await w.call(1, "privacy", { visibility: "private" });
  const hidden = (await w.call(2, "search", { query: (await w.call(1, "cosmetics")).d && "nova" })).d.results;
  assert.strictEqual(hidden.length, 1);
  assert.deepStrictEqual(hidden[0].showcase, [], "the showcase follows the statistics privacy");
  assert.strictEqual(hidden[0].title, "t_exterminator", "the title is public");
});

test("cosmetics: social and ranking unlocks use server-known numbers only", async () => {
  const w = world();
  await w.join(1);
  for (let n = 2; n <= 6; n++) await w.join(n);
  await friendsWith(w, 1, [2, 3, 4, 5, 6]);
  for (let n = 2; n <= 6; n++) await w.call(1, "gift_send", { targets: [id(n)] });
  w.board[id(1)] = { score: 9000, rank: 1 };
  const c = (await w.call(1, "cosmetics")).d;
  assert.strictEqual(c.stats.friends, 5);
  assert.strictEqual(c.stats.giftsSent, 5);
  assert.ok(c.owned.includes("t_overlord") && c.owned.includes("t_legend"), "titles still follow server-known numbers");
  assert.ok(!c.owned.includes("f_alliance") && !c.owned.includes("f_champion"), "collection frames are free or bought (purchase-only since v2)");
  assert.ok(c.badges.includes("a_social_commander_2") && c.badges.includes("a_generous_commander_1"));
  w.board[id(1)] = { score: 9000, rank: 40 };
  assert.ok((await w.call(1, "cosmetics")).d.owned.includes("t_overlord"), "earned stays earned");
});

test("rankings: profile updates feed power and zombie boards; weekly and monthly count from the period start", async () => {
  const w = world();
  w.now = Date.UTC(2027, 0, 13, 12); // Wednesday
  await w.join(1, "Nova#11111", { zombies: 1000, power: 900 });
  assert.strictEqual(w.boards.galactic_zombies_alltime[id(1)], 1000);
  assert.strictEqual(w.boards.galactic_power_alltime[id(1)], 900);
  assert.ok(!w.boards.galactic_zombies_weekly, "no weekly score before anything was killed this week");
  await w.call(1, "update", w.snap({ seq: 2, zombies: 1300, power: 950 }));
  assert.strictEqual(w.boards.galactic_zombies_weekly[id(1)], 300);
  assert.strictEqual(w.boards.galactic_zombies_monthly[id(1)], 300);
  w.now = Date.UTC(2027, 0, 18, 1); // next Monday: the weekly board was reset by the service
  delete w.boards.galactic_zombies_weekly;
  delete w.boards.galactic_power_weekly;
  await w.call(1, "update", w.snap({ seq: 3, zombies: 1350, power: 950 }));
  assert.strictEqual(w.boards.galactic_zombies_weekly[id(1)], 50);
  assert.strictEqual(w.boards.galactic_power_weekly[id(1)], 950, "unchanged power is sent again in a new period");
  assert.strictEqual(w.boards.galactic_zombies_monthly[id(1)], 350);
  await w.call(1, "update", w.snap({ session: "session-0002", seq: 1, zombies: 20, power: 950 })); // new device, older save
  assert.strictEqual(w.boards.galactic_zombies_alltime[id(1)], 1350, "best kept");
  assert.ok(w.boards.galactic_zombies_weekly[id(1)] >= 0);
  // private commanders are not submitted
  await w.join(2, "Vega#22222", { zombies: 10 });
  await w.call(2, "privacy", { visibility: "private" });
  await w.call(2, "update", w.snap({ seq: 2, zombies: 5000 }));
  assert.strictEqual(w.boards.galactic_zombies_alltime[id(2)], 10);
  // a missing board never fails the update
  w.missing = ["galactic_power_alltime"];
  assert.strictEqual((await w.call(1, "update", w.snap({ session: "session-0002", seq: 2, zombies: 25, power: 990 }))).s, "ok");
});

test("rankings: global page, hidden identities, friends with tied ranks, own rank and reset time", async () => {
  const w = world();
  w.now = Date.UTC(2027, 0, 13, 12);
  await w.join(1, "Nova#11111", { zombies: 500 });
  await w.join(2, "Vega#22222", { zombies: 900 });
  await w.join(3, "Orion#33333", { zombies: 500 });
  await w.join(4, "Lyra#44444", { zombies: 700 });
  await friendsWith(w, 1, [2, 3]);
  w.boards.galactic_zombies_alltime[id(9)] = 5000; // on the board, no social profile
  await w.call(4, "privacy", { visibility: "private" });
  const g = (await w.call(1, "ranking", { category: "zombies", period: "alltime", scope: "global" })).d;
  assert.deepStrictEqual(g.entries.map((e) => e.rank), [1, 2, 3, 4, 5]);
  assert.strictEqual(g.entries[0].hidden, true);
  assert.strictEqual(g.entries[0].displayName, "Commander");
  assert.strictEqual(g.entries[2].hidden, true, "a private commander keeps the place, not the name");
  assert.strictEqual(g.entries[1].displayName, "Vega");
  assert.strictEqual(g.entries[1].memberId, id(2), "friends are addressable");
  assert.match(g.entries[1].code, /^ALN-/);
  assert.strictEqual(g.me.ranked, true);
  assert.strictEqual(g.resetsAt, "");
  assert.ok(!JSON.stringify(g).includes(id(9)), "no Player ID of strangers");
  const f = (await w.call(1, "ranking", { category: "zombies", period: "alltime", scope: "friends" })).d;
  assert.deepStrictEqual(f.entries.map((e) => [e.displayName, e.rank]), [["Vega", 1], ["Nova", 2], ["Orion", 2]], "ties share a rank");
  assert.strictEqual(f.me.rank, 2);
  const wk = (await w.call(1, "ranking", { category: "power", period: "weekly", scope: "global" })).d;
  assert.strictEqual(wk.resetsAt, "2027-01-18T00:00:00.000Z", "Monday 00:00 UTC");
  assert.strictEqual(wk.me.ranked, true);
  assert.strictEqual((await w.call(1, "ranking", { category: "zombies", period: "monthly" })).d.resetsAt, "2027-02-01T00:00:00.000Z");
  assert.strictEqual((await w.call(5, "ranking", { category: "power", scope: "global" })).d.me.ranked, false, "unranked");
  assert.strictEqual((await w.call(1, "ranking", { category: "campaign", period: "weekly" })).r, "unsupported_board");
  assert.strictEqual((await w.call(1, "ranking", { category: "coins" })).r, "unsupported_board");
  assert.strictEqual((await w.call(1, "ranking", { category: "power", offset: 7 })).r, "invalid_query");
  assert.strictEqual((await w.call(1, "ranking", { category: "power", offset: 400 })).r, "invalid_query");
  assert.strictEqual(g.rewardsEnabled, false, "period rewards stay off");
});

test("period helpers: Monday weeks, month ends, UTC days", () => {
  const mon = Date.UTC(2027, 0, 18), sun = Date.UTC(2027, 0, 17, 23, 59);
  assert.strictEqual(I.weekIndex(mon), I.weekIndex(sun) + 1);
  assert.strictEqual(I.nextWeekMs(sun), mon);
  assert.strictEqual(new Date(I.nextMonthMs(Date.UTC(2027, 11, 31, 23))).toISOString(), "2028-01-01T00:00:00.000Z");
  assert.strictEqual(I.dayOf(Date.UTC(2027, 0, 1, 23, 59, 59)), "2027-01-01");
  assert.match(I.giftId(id(1), id(2), "2027-01-01"), /^g20270101[0-9a-f]{16}$/);
  assert.notStrictEqual(I.giftId(id(1), id(2), "2027-01-01"), I.giftId(id(2), id(1), "2027-01-01"));
});

test("avatars: 20 ids, starters owned, equip only owned, the integer avatarId follows the server and never the client", async () => {
  const w = world();
  assert.strictEqual(I.COSMETICS.avatar.length, 20);
  assert.strictEqual(I.COSMETICS.frame.length, 20);
  const tiers = ["common", "rare", "epic", "legendary", "mythic"];
  assert.deepStrictEqual(tiers.map((r) => I.COSMETICS.avatar.filter((c) => c.rarity === r).length), [5, 5, 5, 3, 2]);
  assert.deepStrictEqual(tiers.map((r) => I.COSMETICS.frame.filter((c) => c.rarity === r).length), [5, 5, 5, 3, 2]);
  for (const legacy of ["f_basic", "f_bronze", "f_silver", "f_alliance", "f_gold", "f_giver", "f_champion", "f_nebula"]) {
    assert.ok(I.COSMETICS.frame.some((c) => c.id === legacy), legacy + " kept");
  }
  await w.join(1, "Nova#11111", { zombies: 100, level: 2, levelsCompleted: 1 });
  await w.join(2, "Vega#22222");
  assert.strictEqual((await w.call(1, "equip", { avatar: "a_016" })).r, "not_owned");
  assert.strictEqual((await w.call(1, "equip", { avatar: "a_999" })).r, "not_owned");
  assert.strictEqual((await w.call(1, "equip", { avatar: 15 })).r, "invalid_equip");
  // bypass attempt: an old client / forged update sends an avatar integer it does not own
  await w.call(1, "update", w.snap({ seq: 2, avatarId: 15 }));
  let card = (await w.call(2, "search", { query: "nova" })).d.results[0];
  assert.strictEqual(card.avatarId, 0, "client-sent avatarId ignored");
  const eq = await w.call(1, "equip", { avatar: "a_003" });
  assert.strictEqual(eq.r, "equipped");
  assert.strictEqual(eq.d.equipped.avatar, "a_003");
  assert.strictEqual(eq.d.equipped.frame, "f_basic", "equipping an avatar keeps the frame");
  card = (await w.call(2, "search", { query: "nova" })).d.results[0];
  assert.strictEqual(card.avatarId, 2, "a_003 -> legacy integer 2");
  await w.call(1, "update", w.snap({ seq: 3, avatarId: 0 }));
  card = (await w.call(2, "search", { query: "nova" })).d.results[0];
  assert.strictEqual(card.avatarId, 2, "a later snapshot cannot change the equipped avatar either");
  await w.call(1, "update", w.snap({ seq: 4, levelsCompleted: 5, victories: 12, zombies: 90000, power: 20000 }));
  let c = (await w.call(1, "cosmetics")).d;
  assert.ok(!c.owned.includes("a_013") && !c.owned.includes("a_020") && !c.owned.includes("f_celestial"), "paid slots are never stat-unlocked");
  assert.strictEqual((await w.call(1, "cosmetic_buy", { id: "a_020" })).r, "wallet_not_trusted", "no server sale without a trusted wallet");
  assert.strictEqual((await w.call(1, "cosmetic_buy", { id: "zz" })).r, "invalid_cosmetic");
  assert.strictEqual((await w.call(1, "equip", { avatar: "a_013" })).r, "not_owned");
  // legacy entitlement earned under the old rules stays owned and equippable
  const key = Object.keys(w.players).find((k) => w.players[k].soc_cosmetics && w.players[k].soc_profile && w.players[k].soc_profile.value.displayName.startsWith("Nova"));
  const item = w.players[key].soc_cosmetics;
  item.value = Object.assign({}, item.value, { owned: item.value.owned.concat(["f_silver", "a_013"]) });
  c = (await w.call(1, "cosmetics")).d;
  assert.ok(c.owned.includes("f_silver") && c.owned.includes("a_013"), "earlier ownership is never removed");
  assert.strictEqual((await w.call(1, "equip", { avatar: "a_013", frame: "f_silver" })).r, "equipped");
  assert.strictEqual((await w.call(2, "equip", { avatar: "a_013" })).r, "not_owned", "another account does not share ownership");
});

test("the client catalog mirrors the server catalog (ids, rarity, conditions)", () => {
  const fs = require("node:fs");
  const src = fs.readFileSync(require.resolve("../../../../Assets/_Game/Scripts/Runtime/Online/Social/CosmeticCatalog.cs"), "utf8");
  const rows = [...src.matchAll(/C\("([a-z0-9_]+)",\s*CosmeticKind\.(\w+),\s*CosmeticRarity\.(\w+),\s*"[^"]*",\s*"[^"]*",\s*"([^"]*)"\)/g)]
    .map((m) => [m[1], m[2].toLowerCase(), m[3].toLowerCase(), m[4]]);
  const server = [];
  for (const c of I.COSMETICS.title) server.push([c.id, "title", c.rarity, c.need.map(([k, v]) => k + ">=" + v).join("&")]);
  assert.deepStrictEqual(rows, server);
  const coll = [...src.matchAll(/S\("([a-z0-9_]+)",\s*CosmeticKind\.(\w+),\s*(\d+),\s*CosmeticRarity\.(\w+),\s*"[^"]*",\s*CosmeticCurrency\.(\w+),\s*(\d+)\)/g)]
    .map((m) => [m[1], m[2].toLowerCase(), Number(m[3]), m[4].toLowerCase(), m[5].toLowerCase(), Number(m[6])]);
  const serverColl = [];
  for (const kind of ["frame", "avatar"]) for (const c of I.COSMETICS[kind]) serverColl.push([c.id, kind, c.slot, c.rarity, c.price[0], c.price[1]]);
  assert.deepStrictEqual(coll, serverColl, "collection ids, slots, rarity, currency and prices are one catalog");
  for (const kind of ["frame", "avatar"]) {
    const slots = I.COSMETICS[kind].map((c) => c.slot);
    assert.deepStrictEqual(slots, Array.from({ length: 20 }, (_, i) => i + 1), kind + " slots 1..20");
    for (const c of I.COSMETICS[kind]) assert.strictEqual(c.need === null, c.slot > 5, c.id + ": slots 1-5 free, the rest purchase-only");
  }
  const badges = [...src.matchAll(/B\("([a-z_]+)",\s*"(\w+)",\s*([0-9, ]+)\)/g)].map((m) => [m[1], m[2], m[3].split(",").map((x) => Number(x.trim()))]);
  assert.deepStrictEqual(badges, Object.entries(I.BADGES).map(([g, [k, t]]) => [g, k, t]));
});
