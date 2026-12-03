// Validates a LiveOps override against galactic_events.js (the same validator the server runs) and prints the event schedule
// it produces for the next days. Usage: node Backend/UGS/LiveOps/validate.js Backend/UGS/LiveOps/liveops.development.json
// Exit code 0 = valid. Used by the Editor menu AlienDefense/LiveOps/2 + 3 before any deploy.
const fs = require("fs");
const path = require("path");
const script = require("../../../Assets/_Game/UGS/CloudCode/galactic_events.js");
const I = script._internal;
const file = process.argv[2];
if (!file) { console.error("usage: node validate.js <override.json>"); process.exit(2); }
let override;
try { override = JSON.parse(fs.readFileSync(path.resolve(file), "utf8")); } catch (e) { console.error("INVALID JSON: " + e.message); process.exit(1); }
const merged = Object.assign({}, I.DEFAULTS);
for (const k of ["version", "minAppVersion", "flags", "announcements", "maintenance", "unlocks", "modes", "events"]) if (override[k] !== undefined) merged[k] = override[k];
const problems = I.validateConfig(merged);
if (problems.length) { console.error("INVALID:\n- " + problems.join("\n- ")); process.exit(1); }
console.log("VALID LiveOps config v" + merged.version + " (" + merged.events.length + " event templates, " + Object.keys(merged.modes).length + " modes)");
const now = Date.now();
for (let day = 0; day < 7; day++) {
  const at = now + day * 86400000;
  const live = merged.events.map((t) => I.describe(t, I.instancesOf(t, at).current, merged)).filter((d) => d && d.start <= at && at < d.end && merged.flags[d.t.flag]);
  console.log(new Date(at).toISOString().slice(0, 10) + ": " + live.map((d) => d.instanceId + "=" + d.modeId).join(", "));
}
