using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using AlienDefense.Core;
using AlienDefense.Data;
using AlienDefense.LiveOps;
using AlienDefense.Meta;
using AlienDefense.Missions;
using AlienDefense.Progression;
using AlienDefense.Save;
using AlienDefense.Towers;
using AlienDefense.Waves;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace AlienDefense.EditorTools.LiveOps
{
    /// <summary>Phase 4 audits (read-only - they never change campaign data):
    /// 7. economy baseline: reads the real configuration (energy, campaign victory rewards, missions, daily login, tower upgrade
    ///    costs, event rewards from galactic_events via node) and writes Docs/Roadmap/PHASE_04_ECONOMY_BASELINE.md with the
    ///    EconomySimulator table for new / progressing / advanced x casual / active players at day 1 / 7 / 30;
    /// 8. campaign audit: every catalog level's references (scene in Build Settings, waves, spawn groups, boss, invasion, rewards,
    ///    preview art) and every game mode map, written to Docs/Roadmap/PHASE_04_CAMPAIGN_AUDIT.md.</summary>
    public static class LiveOpsAuditTools
    {
        private const string LevelCatalogPath = "Assets/_Game/Data/Levels/LevelCatalog.asset";
        private const string DefaultsPath = "Assets/_Game/Data/Save/PlayerProfileDefaults.asset";
        private const string TowersPath = "Assets/_Game/Data/Towers/TowerCatalog.asset";
        private const string MissionsPath = "Assets/_Game/Data/Meta/Missions/MissionCatalog.asset";

        [MenuItem("AlienDefense/LiveOps/7. Economy Baseline + Simulation Report")]
        public static void EconomyMenu() => Debug.Log(EconomyReport());

        [MenuItem("AlienDefense/LiveOps/8. Campaign Configuration Audit")]
        public static void CampaignMenu() => Debug.Log(CampaignAudit());

        public static EconomyModel CollectModel(StringBuilder notes)
        {
            var m = new EconomyModel();
            var defaults = AssetDatabase.LoadAssetAtPath<PlayerProfileDefaults>(DefaultsPath);
            if (defaults != null)
            {
                m.EnergyMax = defaults.MaxPlayEnergy;
                m.CampaignEnergyCost = defaults.PlayEnergyCostPerLevel;
                m.EnergyRegenMinutes = defaults.PlayEnergyRegenMinutes;
                m.TowersOwned = Mathf.Max(1, defaults.DefaultUnlockedTowerIds != null ? defaults.DefaultUnlockedTowerIds.Length : 3);
            }

            var levels = AssetDatabase.LoadAssetAtPath<LevelCatalog>(LevelCatalogPath);
            for (int i = 0; levels != null && i < levels.Count; i++)
            {
                LevelDefinition d = levels.GetEntry(i).LevelDefinition;
                int coins = 0, xp = 0, fCoins = 0, fXp = 0, gems = 0, fGems = 0;
                if (d != null)
                {
                    foreach (LevelRewardEntry r in d.VictoryRewards)
                    {
                        bool first = r.Grant == LevelRewardGrantRule.FirstClearOnly;
                        int amount = Mathf.Max(0, r.Amount);
                        if (r.Requirement != LevelRewardRequirement.AnyClear) amount /= 2; // HP-gated lines: assume half the wins reach them
                        if (r.Type == VictoryRewardType.Coins) { if (first) fCoins += amount; else coins += amount; }
                        else if (r.Type == VictoryRewardType.Experience) { if (first) fXp += amount; else xp += amount; }
                        else if (r.Type == VictoryRewardType.Gems) { if (first) fGems += amount; else gems += amount; }
                    }

                    if (d.VictoryRewards.Count == 0)
                    {
                        // LevelRewardService falls back to the star formula: average 2 stars, gem bonus on a 3-star first clear (half the time)
                        coins = AlienDefense.Economy.LevelRewardCalculator.CalculateCoinReward(2, 0f);
                        fGems = AlienDefense.Economy.LevelRewardCalculator.CalculateGemReward(3, true) / 2;
                        notes.Append("- ").Append(d.LevelId).Append(": no victory reward lines - star formula fallback (").Append(coins).Append(" coins per 2-star win)\n");
                    }
                }

                m.Levels.Add(new[] { coins, xp, fCoins, fXp, gems, fGems });
            }

            var missions = AssetDatabase.LoadAssetAtPath<MissionCatalog>(MissionsPath);
            if (missions != null)
            {
                foreach (MissionDefinition d in missions.Missions)
                {
                    if (d == null || (d.Category != MissionCategory.Daily && d.Category != MissionCategory.Weekly)) continue;
                    foreach (ObjectiveRewardEntry r in d.Rewards)
                    {
                        if (r == null) continue;
                        bool daily = d.Category == MissionCategory.Daily;
                        if (r.Kind == ObjectiveRewardKind.Coins) { if (daily) m.DailyMissionCoins += r.Amount; else m.WeeklyMissionCoins += r.Amount; }
                        if (r.Kind == ObjectiveRewardKind.Gems) { if (daily) m.DailyMissionGems += r.Amount; else m.WeeklyMissionGems += r.Amount; }
                    }
                }
            }

            m.DailyLoginCoins = (int[])DailyRewardCalculator.CoinRewardByDay.Clone();
            m.DailyLoginDay7Gems = DailyRewardCalculator.Day7GemBonus;
            var towers = AssetDatabase.LoadAssetAtPath<TowerCatalog>(TowersPath);
            DefenseMetaConfig defense = towers != null ? towers.DefenseConfig : null;
            for (int i = 0; defense != null && i < defense.TowerMaxLevelIndex; i++)
            {
                if (defense.TryGetTowerLevelCost(i, out DefenseMetaConfig.BaseLevelCost cost)) m.TowerUpgradeCoinCosts.Add(cost.Coins);
            }

            string json = RunNode("Backend/UGS/LiveOps/economy_export.js", "Backend/UGS/LiveOps/liveops.development.json");
            if (json != null)
            {
                foreach (string mode in new[] { "endless_survival", "daily_challenge_a", "gold_rush", "boss_hunt_overlord", "tower_challenge_a", "zombie_invasion", "cosmic_treasure" })
                {
                    int[] v = ReadMode(json, mode);
                    if (v != null) m.EventModes[mode] = v;
                }
            }
            else
            {
                notes.Append("- node not available: event rewards not modelled\n");
            }

            return m;
        }

        public static string EconomyReport()
        {
            var notes = new StringBuilder();
            EconomyModel m = CollectModel(notes);
            var sb = new StringBuilder(8192);
            sb.Append("# Phase 4 economy baseline (generated ").Append(DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm")).Append(" UTC by AlienDefense/LiveOps/7)\n\n");
            sb.Append("Read from the real configuration; nothing here changes balance. Event rewards = averages per battle from galactic_events (assumptions in\n");
            sb.Append("`Backend/UGS/LiveOps/economy_export.js`). This is a model, not measured data - empirical balancing is part of the final QA phase.\n\n");
            sb.Append("## Configuration\n");
            sb.Append("- Energy: max ").Append(m.EnergyMax).Append(", campaign entry ").Append(m.CampaignEnergyCost).Append(", regen 1 per ").Append(m.EnergyRegenMinutes)
                .Append(" min (").Append((int)(1440 / Math.Max(0.1f, m.EnergyRegenMinutes))).Append(" per day), friend gifts up to ").Append(m.GiftEnergyPerDayMax).Append(" per day\n");
            for (int i = 0; i < m.Levels.Count; i++)
            {
                int[] l = m.Levels[i];
                sb.Append("- Campaign level ").Append(i + 1).Append(": per win ").Append(l[0]).Append(" coins / ").Append(l[1]).Append(" XP / ").Append(l[4]).Append(" gems; first clear +")
                    .Append(l[2]).Append(" coins / +").Append(l[3]).Append(" XP / +").Append(l[5]).Append(" gems\n");
            }

            sb.Append("- Missions (all completed): daily ").Append(m.DailyMissionCoins).Append(" coins + ").Append(m.DailyMissionGems).Append(" gems; weekly ")
                .Append(m.WeeklyMissionCoins).Append(" coins + ").Append(m.WeeklyMissionGems).Append(" gems (item rewards not modelled)\n");
            sb.Append("- Daily login coins: ").Append(string.Join(", ", m.DailyLoginCoins)).Append("; day-7 gems ").Append(m.DailyLoginDay7Gems).Append('\n');
            sb.Append("- Tower upgrade coin ladder: ").Append(m.TowerUpgradeCoinCosts.Count == 0 ? "(none read)" : string.Join(", ", m.TowerUpgradeCoinCosts)).Append(" (x").Append(m.TowersOwned).Append(" towers)\n");
            foreach (var kv in m.EventModes)
            {
                sb.Append("- Event ").Append(kv.Key).Append(": ").Append(kv.Value[0]).Append(" energy, ").Append(kv.Value[1]).Append(" tries/day, avg ").Append(kv.Value[2]).Append(" coins / ")
                    .Append(kv.Value[3]).Append(" gems / ").Append(kv.Value[4]).Append(" XP per battle\n");
            }

            if (notes.Length > 0) sb.Append("\nNotes:\n").Append(notes);
            sb.Append("\n## Simulation (EconomySimulator, deterministic)\n\n");
            List<EconomyArchetype> archetypes = EconomySimulator.DefaultArchetypes();
            foreach (EconomyArchetype a in archetypes)
            {
                sb.Append("- ").Append(a.Name).Append(": ").Append(a.SessionsPerDay).Append(" sessions x ").Append(a.MaxBattlesPerSession).Append(" battles, win ").Append((int)(a.WinRate * 100))
                    .Append("%, ").Append(a.EventBattlesPerDay).Append(" event battles, ").Append(a.GiftsClaimedPerDay).Append(" gifts/day, missions ").Append((int)(a.DailyMissionCompletion * 100)).Append("% daily\n");
            }

            sb.Append('\n').Append(EconomySimulator.Report(m, archetypes));
            sb.Append("\n## Observations (PROPOSED, not applied)\n");
            if (m.Levels.Count > 1 && m.Levels[0][0] > 20 * Math.Max(1, m.Levels[m.Levels.Count - 1][0]))
            {
                sb.Append("- CAMPAIGN PACING: level 1 pays ").Append(m.Levels[0][0]).Append(" coins per win, later levels ").Append(m.Levels[m.Levels.Count - 1][0])
                    .Append(" (star formula). Replaying level 1 is the best coin source - consider reward lines for levels 2-5 (owner decision; not changed).\n");
            }

            sb.Append("- Energy is the binding constraint for active players: regen + gifts cap the battles per day, events add reward per energy but share the same bar.\n");
            sb.Append("- Event gold is capped server-side (Gold Rush 2,000 / day, per-battle caps) - inflation from events is bounded by attempts x caps.\n");
            sb.Append("- All Phase 4 reward amounts are PROPOSED and live in galactic_events CONFIG / the LiveOps override, so they can be tuned without a client release.\n");
            Directory.CreateDirectory("Docs/Roadmap");
            File.WriteAllText("Docs/Roadmap/PHASE_04_ECONOMY_BASELINE.md", sb.ToString());
            return "[LiveOpsAudit] economy baseline written (" + m.Levels.Count + " levels, " + m.EventModes.Count + " event modes)";
        }

        public static string CampaignAudit()
        {
            var levels = AssetDatabase.LoadAssetAtPath<LevelCatalog>(LevelCatalogPath);
            if (levels == null) return "[LiveOpsAudit] no LevelCatalog";
            var scenes = new HashSet<string>(EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => Path.GetFileNameWithoutExtension(s.path)));
            var sb = new StringBuilder(4096);
            sb.Append("# Phase 4 campaign configuration audit (generated ").Append(DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm")).Append(" UTC by AlienDefense/LiveOps/8)\n\n");
            sb.Append("Read-only check of every campaign level and every game-mode map. Earned progression is never touched.\n\n");
            sb.Append("| # | Level | Scene | Waves | Groups | Boss | Invasion | Reward lines | Preview | Problems |\n|---|---|---|---|---|---|---|---|---|---|\n");
            int problems = 0;
            for (int i = 0; i < levels.Count; i++)
            {
                LevelCatalogEntry e = levels.GetEntry(i);
                var p = new List<string>();
                LevelDefinition d = e != null ? e.LevelDefinition : null;
                if (d == null) p.Add("no LevelDefinition");
                if (e == null || string.IsNullOrEmpty(e.SceneName) || !scenes.Contains(e.SceneName)) p.Add("scene not in Build Settings");
                int waves = d != null ? d.WaveCount : 0, groups = 0;
                for (int w = 0; d != null && w < waves; w++)
                {
                    WaveDefinition wave = d.GetWave(w);
                    if (wave == null) { p.Add("null wave " + w); continue; }
                    for (int g = 0; g < wave.SpawnGroupCount; g++)
                    {
                        groups++;
                        if (wave.GetSpawnGroup(g) == null || !wave.GetSpawnGroup(g).IsValid) p.Add("invalid group w" + w + "g" + g);
                    }
                }

                if (d != null && waves == 0 && !d.HasContinuousInvasion) p.Add("no waves and no invasion");
                if (d != null && d.BossEncounter != null && !d.BossEncounter.IsValid) p.Add("boss encounter without boss");
                if (e != null && e.MenuPreviewSprite == null) p.Add("no preview art");
                foreach (LevelRewardEntry r in d != null ? d.VictoryRewards : Array.Empty<LevelRewardEntry>()) if (r.Amount < 0) p.Add("negative reward");
                problems += p.Count;
                sb.Append("| ").Append(i + 1).Append(" | ").Append(d != null ? d.LevelId : "?").Append(" | ").Append(e != null ? e.SceneName : "?").Append(" | ").Append(waves).Append(" | ").Append(groups)
                    .Append(" | ").Append(d != null && d.BossEncounter != null ? d.BossEncounter.BossDefinition != null ? d.BossEncounter.BossDefinition.name : "INVALID" : "-")
                    .Append(" | ").Append(d != null && d.HasContinuousInvasion ? d.ContinuousInvasion.BossCountdown.ToString("0") + " s" : "-")
                    .Append(" | ").Append(d != null ? d.VictoryRewards.Count : 0).Append(" | ").Append(e != null && e.MenuPreviewSprite != null ? "yes" : "NO")
                    .Append(" | ").Append(p.Count == 0 ? "none" : string.Join("; ", p)).Append(" |\n");
            }

            var modes = AssetDatabase.LoadAssetAtPath<GameModeCatalog>(LiveOpsContentSetup.CatalogPath);
            sb.Append("\n## Game mode maps\n");
            if (modes != null)
            {
                List<string> modeProblems = modes.Validate(id => levels.TryResolve(id, out _));
                problems += modeProblems.Count;
                foreach (GameModeDefinition m in modes.Modes)
                {
                    if (m == null) continue;
                    sb.Append("- ").Append(m.ModeId).Append(" -> ").Append(m.MapLevelId).Append(" (").Append(m.Kind).Append(", ")
                        .Append(m.Kind == GameModeKind.BossHunt ? "boss " + (m.BossHunt != null && m.BossHunt.Boss != null ? m.BossHunt.Boss.name : "MISSING") : m.Waves.Pool.Length + " enemy types, " + m.TargetWaves + " waves")
                        .Append(")\n");
                }

                foreach (string mp in modeProblems) sb.Append("- PROBLEM: ").Append(mp).Append('\n');
            }

            sb.Append("\nTotal problems: ").Append(problems).Append('\n');
            Directory.CreateDirectory("Docs/Roadmap");
            File.WriteAllText("Docs/Roadmap/PHASE_04_CAMPAIGN_AUDIT.md", sb.ToString());
            return "[LiveOpsAudit] campaign audit: " + levels.Count + " levels, " + problems + " problems";
        }

        private static int[] ReadMode(string json, string mode)
        {
            int at = json.IndexOf("\"" + mode + "\":{", StringComparison.Ordinal);
            if (at < 0) return null;
            int end = json.IndexOf('}', at);
            string body = json.Substring(at, end - at);
            int Field(string name)
            {
                int i = body.IndexOf("\"" + name + "\":", StringComparison.Ordinal);
                if (i < 0) return 0;
                i += name.Length + 3;
                int j = i;
                while (j < body.Length && (char.IsDigit(body[j]) || body[j] == '-')) j++;
                return int.TryParse(body.Substring(i, j - i), out int v) ? v : 0;
            }

            return new[] { Field("energyCost"), Field("attempts"), Field("coins"), Field("gems"), Field("xp") };
        }

        private static string RunNode(string script, string arg)
        {
            try
            {
                var info = new ProcessStartInfo("node", "\"" + script + "\" \"" + arg + "\"")
                {
                    UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true, WorkingDirectory = Directory.GetCurrentDirectory(),
                };
                using (Process p = Process.Start(info))
                {
                    string output = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(20000);
                    return p.HasExited && p.ExitCode == 0 ? output : null;
                }
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
