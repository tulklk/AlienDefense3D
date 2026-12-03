// Prints the event economy of galactic_events.js (DEFAULTS + the development override) as JSON for the Editor economy tool:
// { modes: { id: { energyCost, attempts, coins, gems, xp } } } - coins / gems / xp = an AVERAGE per battle under stated
// assumptions (documented in PHASE_04_ECONOMY_BASELINE.md). Usage: node economy_export.js [override.json]
const fs = require("fs");
const path = require("path");
const I = require("../../../Assets/_Game/UGS/CloudCode/galactic_events.js")._internal;
let cfg = I.DEFAULTS;
if (process.argv[2] && fs.existsSync(process.argv[2])) cfg = I.buildConfig(JSON.parse(fs.readFileSync(path.resolve(process.argv[2]), "utf8")));
const out = {};
for (const [id, m] of Object.entries(cfg.modes)) {
  let r = { coins: 0, gems: 0, xp: 0 };
  switch (m.kind) {
    case 1: case 2: r = { coins: Math.round(m.completion.maxCoins * 0.5), gems: 0, xp: Math.round(m.completion.maxXp * 0.5) }; break; // half the wave cap
    case 3: r = { coins: Math.round(m.victory.normal.coins * 0.6), gems: Math.round(m.victory.normal.gems * 0.6), xp: Math.round(m.victory.normal.xp * 0.6) }; break; // 60 % wins
    case 4: r = { coins: Math.round(m.dailyWin.coins / m.attempts), gems: Math.round(m.dailyWin.gems / m.attempts), xp: Math.round(m.dailyWin.xp / m.attempts) }; break; // one paid win per day
    case 5: r = { coins: Math.min(Math.round(m.gold.perBattleCap * 0.7), Math.floor(cfg.rules.goldRushDailyCap / m.attempts)), gems: 0, xp: 0 }; break;
    case 6: r = { coins: Math.round(m.victoryReward.coins * 0.6), gems: 0, xp: Math.round(m.victoryReward.xp * 0.6) }; break;
    case 7: { const t = m.objectives.reduce((a, o) => ({ coins: a.coins + o.coins, gems: a.gems + o.gems, xp: a.xp + o.xp }), { coins: 0, gems: 0, xp: 0 });
      const battles = m.attempts * 14; r = { coins: Math.round(t.coins / battles), gems: Math.round(t.gems / battles), xp: Math.round(t.xp / battles) }; break; } // treasures once per 14-day event
    default: break;
  }
  out[id] = { energyCost: m.energyCost, attempts: m.attempts, coins: r.coins, gems: r.gems, xp: r.xp };
}
console.log(JSON.stringify({ version: cfg.version, modes: out }));
