// Offline tests of galactic_mail.js: identity, audience, server-time expiry, one grant per mail under retries / concurrency /
// lost answers, acknowledgement, delete eligibility, admin-free surface, config validation and the client wire classes.
const test = require("node:test");
const assert = require("node:assert");
const fs = require("node:fs");
const path = require("node:path");
const script = require("../../../../Assets/_Game/UGS/CloudCode/galactic_mail.js");
const I = script._internal;
const ME = "PLAYER" + "1".padStart(22, "0");
const OTHER = "PLAYER" + "2".padStart(22, "0");
const T0 = Date.UTC(2026, 10, 30, 12, 0, 0);
const DAY = 86400000;

const mail = (id, extra) => Object.assign({ id, cat: 5, sender: "Galactic Command", subject: "S " + id, preview: "", body: "Body",
  deliverAt: T0 - DAY, expiresAt: T0 + 7 * DAY, audience: { all: true }, att: [{ t: 1, id: "", n: 50 }] }, extra || {});

function world(now) {
  const w = { players: {}, global: [], now: now || T0, lock: 0, beforeWrite: null };
  const err = (s) => Object.assign(new Error("http " + s), { response: { status: s } });
  w.deps = {
    now: () => w.now,
    async getPlayer(p, keys) { const out = {}; for (const k of keys) if (w.players[p] && w.players[p][k]) out[k] = structuredClone(w.players[p][k]); return out; },
    async setPlayer(p, items) {
      if (w.beforeWrite) { const f = w.beforeWrite; w.beforeWrite = null; await f(); }
      const store = w.players[p] || (w.players[p] = {});
      for (const it of items) if (it.writeLock && (!store[it.key] || store[it.key].writeLock !== it.writeLock)) throw err(store[it.key] ? 409 : 404);
      for (const it of items) if (!it.writeLock && store[it.key]) throw err(409);
      for (const it of items) store[it.key] = { value: structuredClone(it.value), writeLock: "L" + ++w.lock };
    },
    async getGlobalMails() { return structuredClone(w.global); },
  };
  return w;
}

async function call(w, mails, action, payload, who, env) {
  script._deps = w.deps;
  script._mails = mails || null;
  const r = await script({ params: { action, payloadJson: JSON.stringify(payload || {}) },
    context: { playerId: who === undefined ? ME : who, environmentName: env || "development" }, logger: { error() {}, warning() {} } });
  return { status: r.status, reason: r.reason, data: JSON.parse(r.dataJson) };
}

test("unauthenticated, other environments and unknown / admin actions are refused", async () => {
  const w = world();
  assert.strictEqual((await call(w, [], "inbox", {}, "")).reason, "unauthenticated");
  assert.strictEqual((await call(w, [], "inbox", {}, ME, "production")).status, "disabled");
  for (const a of ["publish", "send", "create", "grant", "setReward"]) assert.strictEqual((await call(w, [], a, {})).reason, "unknown_action");
});

test("inbox shows delivered mail of my audience only; amounts come from the server", async () => {
  const w = world();
  const mails = [mail("m_all"), mail("m_me", { audience: { players: [ME] } }), mail("m_other", { audience: { players: [OTHER] } }),
    mail("m_future", { deliverAt: T0 + DAY, expiresAt: T0 + 9 * DAY })];
  const r = await call(w, mails, "inbox");
  assert.strictEqual(r.status, "ok");
  assert.deepStrictEqual(r.data.mails.map((m) => m.id).sort(), ["m_all", "m_me"]);
  assert.strictEqual(r.data.serverNow, T0);
  assert.strictEqual((await call(w, mails, "claim", { mailId: "m_other" })).reason, "not_found", "cannot claim another player's mail");
  assert.strictEqual((await call(w, mails, "claim", { mailId: "m_future" })).reason, "not_found", "not delivered yet");
});

test("one grant per mail: repeated claim returns the same pending grant, then already_claimed after ack", async () => {
  const w = world();
  const mails = [mail("m1")];
  const a = await call(w, mails, "claim", { mailId: "m1", amount: 999999 });
  assert.strictEqual(a.reason, "claimed");
  assert.deepStrictEqual(a.data.grant.att, [{ t: 1, id: "", n: 50 }], "client amount ignored");
  assert.match(a.data.grant.tx, /^mail:[0-9a-f]{16}$/);
  const b = await call(w, mails, "claim", { mailId: "m1" });
  assert.strictEqual(b.reason, "pending_grant", "lost answer: the retry gets the SAME grant");
  assert.strictEqual(b.data.grant.tx, a.data.grant.tx);
  const inbox = await call(w, mails, "inbox");
  assert.strictEqual(inbox.data.pending.length, 1, "unacknowledged grant is re-delivered by inbox");
  assert.strictEqual(inbox.data.states[0].claim, 2);
  assert.strictEqual((await call(w, mails, "ack", { txIds: [a.data.grant.tx] })).data.count, 1);
  assert.strictEqual((await call(w, mails, "claim", { mailId: "m1" })).reason, "already_claimed");
  assert.strictEqual((await call(w, mails, "ack", { txIds: [a.data.grant.tx] })).reason, "already_acknowledged");
});

test("concurrent claims of the same mail produce exactly one grant", async () => {
  const w = world();
  const mails = [mail("m1")];
  // the first request's write is overtaken by a second complete claim (another device)
  w.beforeWrite = async () => { await call(w, mails, "claim", { mailId: "m1" }); script._deps = w.deps; };
  const r = await call(w, mails, "claim", { mailId: "m1" });
  assert.ok(["claimed", "pending_grant"].includes(r.reason));
  const st = w.players[ME].mail_state.value;
  assert.strictEqual(st.pending.length, 1);
  assert.strictEqual(Object.keys(st.claimed).length, 1);
  assert.strictEqual(r.data.grant.tx, st.pending[0].tx);
});

test("expiry uses SERVER time; transaction ids differ per player and mail", async () => {
  const w = world(T0 + 8 * DAY);
  assert.strictEqual((await call(w, [mail("m1")], "claim", { mailId: "m1" })).reason, "expired");
  assert.notStrictEqual(I.hash64(ME + "|m1"), I.hash64(OTHER + "|m1"));
  assert.notStrictEqual(I.hash64(ME + "|m1"), I.hash64(ME + "|m2"));
});

test("delete keeps unclaimed or pending rewards; tombstones hide deleted mail", async () => {
  const w = world();
  const mails = [mail("reward"), mail("note", { att: [] })];
  assert.strictEqual((await call(w, mails, "delete", { ids: ["reward", "note"] })).data.count, 1, "only the note goes");
  const c = await call(w, mails, "claim", { mailId: "reward" });
  assert.strictEqual((await call(w, mails, "delete", { ids: ["reward"] })).data.count, 0, "grant still pending");
  await call(w, mails, "ack", { txIds: [c.data.grant.tx] });
  assert.strictEqual((await call(w, mails, "delete", { ids: ["reward"] })).data.count, 1);
  const inbox = await call(w, mails, "inbox");
  assert.strictEqual(inbox.data.mails.length, 0);
  assert.strictEqual((await call(w, mails, "claim", { mailId: "reward" })).reason, "not_found");
});

test("read marks only visible mail; payload limits", async () => {
  const w = world();
  const mails = [mail("a"), mail("b", { audience: { players: [OTHER] } })];
  assert.strictEqual((await call(w, mails, "read", { ids: ["a", "b"] })).data.count, 1);
  assert.strictEqual((await call(w, mails, "read", { ids: [] })).reason, "bad_payload");
  assert.strictEqual((await call(w, mails, "read", { ids: ["../x"] })).reason, "bad_payload");
  assert.strictEqual((await call(w, mails, "ack", { txIds: ["ev_123"] })).reason, "invalid_transaction");
});

test("rate limit applies per player", async () => {
  const w = world();
  const mails = [mail("a")];
  let last;
  for (let i = 0; i < 61; i++) last = await call(w, mails, "inbox");
  assert.strictEqual(last.reason, "rate_limited");
  assert.strictEqual((await call(w, mails, "inbox", {}, OTHER)).status, "ok");
});

test("mail validator refuses bad payloads and unknown items; published list is empty by default", () => {
  assert.deepStrictEqual(I.validateMail(mail("ok")), []);
  assert.ok(I.validateMail(mail("x", { att: [{ t: 3, id: "free_money", n: 1 }] })).some((p) => p.includes("unknown item")));
  assert.ok(I.validateMail(mail("x", { att: [{ t: 1, id: "", n: 0 }] })).some((p) => p.includes("bad amount")));
  assert.ok(I.validateMail(mail("x", { att: [{ t: 1, id: "", n: 5 }, { t: 1, id: "", n: 5 }] })).some((p) => p.includes("duplicate")));
  assert.ok(I.validateMail(mail("x", { expiresAt: T0 - 2 * DAY })).some((p) => p.includes("expiresAt")));
  assert.ok(I.validateMail(mail("x", { audience: {} })).some((p) => p.includes("audience")));
  assert.ok(I.validateMail(mail("x", { expiresAt: 0 })).some((p) => p.includes("approved expiry")), "reward mail needs an expiry");
  assert.ok(I.validateMail(mail("x", { att: [{ t: 1, id: "", n: 2 ** 60 }] })).some((p) => p.includes("bad amount")), "overflow");
  assert.ok(I.validateMail(mail("x", { att: [{ t: 1, id: "", n: -5 }] })).some((p) => p.includes("bad amount")), "negative");
  assert.ok(I.validateMail(mail("x", { tx: "anything" })).some((p) => p.includes("source transaction")));
  const warn = [];
  assert.strictEqual(I.cleanMails([mail("a"), mail("a"), { id: "bad" }], false, (m) => warn.push(m)).length, 1);
  assert.strictEqual(warn.length, 2);
});

test("client wire classes (MailOnline.cs) carry every field the script sends", () => {
  const cs = fs.readFileSync(path.join(__dirname, "../../../../Assets/_Game/Scripts/Runtime/Mail/MailOnline.cs"), "utf8");
  const fieldsOf = (cls) => {
    const m = cs.match(new RegExp("class " + cls + "\\s*\\{([\\s\\S]*?)\\n    \\}"));
    return m ? [...m[1].matchAll(/public [\w<>]+ (\w+)/g)].map((x) => x[1]) : [];
  };
  for (const f of ["id", "cat", "sender", "subject", "preview", "body", "banner", "prio", "pinned", "deliverAt", "expiresAt", "srcType", "srcId", "att"])
    assert.ok(fieldsOf("MailDto").includes(f), "MailDto." + f);
  for (const f of ["tx", "mailId", "at", "att"]) assert.ok(fieldsOf("MailGrantDto").includes(f), "MailGrantDto." + f);
  for (const f of ["serverNow", "mails", "states", "pending"]) assert.ok(fieldsOf("MailInboxDataDto").includes(f), "MailInboxDataDto." + f);
  for (const f of ["hasGrant", "grant", "serverNow"]) assert.ok(fieldsOf("MailClaimDataDto").includes(f), "MailClaimDataDto." + f);
});

// ---------------------------------------------------------------- v2: global from storage, targeted, cancel, entitlements

const personal = (w, player, mails) => { (w.players[player] = w.players[player] || {}).mail_personal = { value: { v: 1, mails }, writeLock: "P" + ++w.lock }; };

test("targeted mail: only the recipient sees and claims it (A/B isolation)", async () => {
  const w = world();
  script._mails = null;
  personal(w, ME, [mail("adm_gift", { subject: "A Special Gift from Galactic Command", att: [{ t: 1, id: "", n: 3000 }], audience: undefined })]);
  const a = await call(w, null, "inbox", {}, ME);
  assert.deepStrictEqual(a.data.mails.map((m) => m.id), ["adm_gift"]);
  const b = await call(w, null, "inbox", {}, OTHER);
  assert.strictEqual(b.data.mails.length, 0, "B never sees A's mail");
  assert.strictEqual((await call(w, null, "claim", { mailId: "adm_gift" }, OTHER)).reason, "not_found");
  const c = await call(w, null, "claim", { mailId: "adm_gift" }, ME);
  assert.strictEqual(c.reason, "claimed");
  assert.deepStrictEqual(c.data.grant.att, [{ t: 1, id: "", n: 3000 }]);
  assert.strictEqual((await call(w, null, "claim", { mailId: "adm_gift" }, ME)).data.grant.tx, c.data.grant.tx, "retry = same grant");
});

test("global mail comes from admin storage (no redeploy); cancelled and scheduled mail are hidden", async () => {
  const w = world();
  w.global = [mail("g1"), mail("g_cancel", { status: "cancelled" }), mail("g_later", { deliverAt: T0 + DAY, expiresAt: T0 + 9 * DAY })];
  script._mails = null;
  const r = await call(w, null, "inbox");
  assert.deepStrictEqual(r.data.mails.map((m) => m.id), ["g1"]);
  w.now = T0 + DAY + 1;
  assert.deepStrictEqual((await call(w, null, "inbox")).data.mails.map((m) => m.id).sort(), ["g1", "g_later"], "lazy delivery on server time");
});

test("a source entitlement tx is used once: two mails carrying the same entitlement pay once", async () => {
  const w = world();
  const tx = "ev_" + "a".repeat(16);
  w.global = [mail("ent1", { tx }), mail("ent2", { tx })];
  script._mails = null;
  const first = await call(w, null, "claim", { mailId: "ent1" });
  assert.strictEqual(first.data.grant.tx, tx, "the device ledger dedups against the event's own grant id");
  assert.strictEqual((await call(w, null, "claim", { mailId: "ent2" })).reason, "already_claimed");
});

test("play energy attachments are accepted within their own limit", () => {
  assert.deepStrictEqual(I.validateMail(mail("e", { att: [{ t: 4, id: "", n: 30 }] })), []);
  assert.ok(I.validateMail(mail("e", { att: [{ t: 4, id: "", n: 5000 }] })).some((p) => p.includes("bad amount")));
  assert.ok(I.validateMail(mail("e", { att: [{ t: 5, id: "", n: 1 }] })).some((p) => p.includes("attachment type")));
});

test("invalid stored mail is ignored, never shown or paid", async () => {
  const w = world();
  w.global = [mail("good"), mail("evil", { att: [{ t: 3, id: "free_money", n: 1 }] })];
  personal(w, ME, [{ id: "broken" }]);
  script._mails = null;
  const r = await call(w, null, "inbox");
  assert.deepStrictEqual(r.data.mails.map((m) => m.id), ["good"]);
  assert.strictEqual((await call(w, null, "claim", { mailId: "evil" })).reason, "not_found");
});

test("v3 device binding: only the claiming device finishes a pending grant", async () => {
  const w = world();
  const mails = [mail("m_dev")];
  const a = await call(w, mails, "claim", { mailId: "m_dev", device: "device-AAAA-1" });
  assert.strictEqual(a.reason, "claimed");
  const b = await call(w, mails, "claim", { mailId: "m_dev", device: "device-BBBB-2" });
  assert.strictEqual(b.reason, "other_device", "a second device never receives the same grant");
  const inboxB = await call(w, mails, "inbox", { device: "device-BBBB-2" });
  assert.strictEqual(inboxB.data.pending.length, 0, "device B does not see A's pending grant");
  assert.strictEqual(inboxB.data.settled.length, 0);
  const inboxA = await call(w, mails, "inbox", { device: "device-AAAA-1" });
  assert.strictEqual(inboxA.data.pending.length, 1, "device A finishes it");
  const again = await call(w, mails, "claim", { mailId: "m_dev", device: "device-AAAA-1" });
  assert.strictEqual(again.reason, "pending_grant");
  assert.deepStrictEqual(again.data.grant, a.data.grant, "same grant, never a new one");
});

test("v3 settled grants: returned only to the claiming device after ack, with the original attachments", async () => {
  const w = world();
  const mails = [mail("m_set", { att: [{ t: 1, id: "", n: 3000 }] })];
  const a = await call(w, mails, "claim", { mailId: "m_set", device: "device-AAAA-1" });
  let inboxA = await call(w, mails, "inbox", { device: "device-AAAA-1" });
  assert.strictEqual(inboxA.data.settled.length, 0, "not settled while pending");
  assert.strictEqual((await call(w, mails, "ack", { txIds: [a.data.grant.tx] })).status, "ok");
  inboxA = await call(w, mails, "inbox", { device: "device-AAAA-1" });
  assert.strictEqual(inboxA.data.pending.length, 0);
  assert.strictEqual(inboxA.data.settled.length, 1);
  assert.strictEqual(inboxA.data.settled[0].tx, a.data.grant.tx);
  assert.deepStrictEqual(inboxA.data.settled[0].att, [{ t: 1, id: "", n: 3000 }]);
  const inboxB = await call(w, mails, "inbox", { device: "device-BBBB-2" });
  assert.strictEqual(inboxB.data.settled.length, 0, "another device never gets it");
  const noDevice = await call(w, mails, "inbox", {});
  assert.strictEqual(noDevice.data.settled.length, 0, "no device key, no recovery list");
  assert.strictEqual((await call(w, mails, "claim", { mailId: "m_set", device: "device-AAAA-1" })).reason, "already_claimed");
});

test("v3 bad device keys are ignored (claim still works, nothing is bound)", async () => {
  const w = world();
  const mails = [mail("m_bad")];
  const a = await call(w, mails, "claim", { mailId: "m_bad", device: "x" });
  assert.strictEqual(a.reason, "claimed");
  const st = w.players[ME].mail_state.value.claimed.m_bad;
  assert.strictEqual(st.dev, "");
  assert.ok(I.DEVICE_ID.test("d-0123456789abcdef"));
  assert.ok(!I.DEVICE_ID.test("../etc"));
});
