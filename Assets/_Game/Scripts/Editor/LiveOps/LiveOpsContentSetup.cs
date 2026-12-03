using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AlienDefense.Core;
using AlienDefense.Data;
using AlienDefense.Enemies;
using AlienDefense.LiveOps;
using AlienDefense.Meta;
using AlienDefense.Waves;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.EditorTools.LiveOps
{
    /// <summary>Builds the Phase 4 content from the EXISTING campaign content (no new combat assets, no invented art): 11 game
    /// modes (ids = galactic_events.js CONFIG.modes), 2 Boss Hunt encounters (the Level 1 Overlord and the Level 2 Farm Owner,
    /// with their own campaign escort formations), the GameModeCatalog (wired into MetaContentCatalog) and the Phase 4 mission
    /// list (GalacticDataSetup.UpdateMissionsOnly, insert-only). Enemy pools are read from each map's own waves / invasion, so a
    /// mode only uses enemies its map already pools. Idempotent: rerunning overwrites the generated assets in Data/LiveOps only.
    /// Run before LiveOps/5 (UI).</summary>
    public static class LiveOpsContentSetup
    {
        private const string Folder = "Assets/_Game/Data/LiveOps";
        private const string LevelCatalogPath = "Assets/_Game/Data/Levels/LevelCatalog.asset";
        private const string MetaPath = "Assets/_Game/Data/Meta/MetaContentCatalog.asset";
        public const string CatalogPath = Folder + "/GameModeCatalog.asset";

        [MenuItem("AlienDefense/LiveOps/1. Build Game Modes + Missions")]
        public static void BuildMenu() => Debug.Log(Build());

        public static string Build()
        {
            var levels = AssetDatabase.LoadAssetAtPath<LevelCatalog>(LevelCatalogPath);
            var meta = AssetDatabase.LoadAssetAtPath<MetaContentCatalog>(MetaPath);
            if (levels == null || meta == null) return "[LiveOpsContent] LevelCatalog / MetaContentCatalog missing";
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/_Game/Data", "LiveOps");

            LevelDefinition L(string id) => levels.TryResolve(id, out LevelCatalogEntry e) ? e.LevelDefinition : null;
            LevelDefinition l1 = L("level_01"), l2 = L("level_02"), l3 = L("level_03"), l4 = L("level_04"), l5 = L("level_05");
            if (l1 == null || l2 == null || l3 == null || l4 == null) return "[LiveOpsContent] campaign levels 1-4 not found";

            BossHuntEncounterDefinition overlord = BuildBossHunt("BossHunt_Overlord", "boss_overlord", "ALIEN OVERLORD", l1);
            BossHuntEncounterDefinition farm = BuildBossHunt("BossHunt_FarmOwner", "boss_farm_owner", "THE FARM OWNER", l2);

            var modes = new List<GameModeDefinition>
            {
                Mode("endless_survival", GameModeKind.EndlessSurvival, "ENDLESS SURVIVAL", "Hold the line against ever stronger zombie waves. How far can you go?",
                    "level_02", Template(l2, 8, 1.4f, 34, 40, 5), ModeVictoryCondition.SurviveWaves, 40, 0f,
                    rules: new[] { "Waves never stop - every wave is stronger.", "A milestone boss arrives every 5 waves.", "Your score: waves cleared and zombies defeated." }),
                Mode("zombie_invasion", GameModeKind.ZombieInvasion, "ZOMBIE INVASION", "A massive horde storms the city on three lanes.",
                    "level_04", Template(l4, 12, 1.8f, 40, 20, 5), ModeVictoryCondition.SurviveWaves, 20, 0f, hp: 1.1f,
                    rules: new[] { "20 heavy waves on every lane.", "Survive them all for the invasion bonus." }),
                Mode("boss_hunt_overlord", GameModeKind.BossHunt, "BOSS HUNT: OVERLORD", "Hunt down the Alien Overlord before time runs out.",
                    "level_01", null, ModeVictoryCondition.DefeatBoss, 0, 300f, boss: overlord,
                    rules: new[] { "Defeat the boss within 5 minutes.", "Watch the warnings: clear its minions before a BASE STRIKE lands.", "Shielded bosses take less damage - wait it out." }),
                Mode("boss_hunt_farm", GameModeKind.BossHunt, "BOSS HUNT: FARM OWNER", "The Farm Owner is back - and angrier.",
                    "level_02", null, ModeVictoryCondition.DefeatBoss, 0, 300f, boss: farm,
                    rules: new[] { "Defeat the boss within 5 minutes.", "Clear the summoned packs to weaken its strikes." }),
                Mode("daily_challenge_a", GameModeKind.DailyChallenge, "DAILY CHALLENGE", "Today's rules are the same for every commander.",
                    "level_01", Template(l2, 8, 1.2f, 26, 12, 6), ModeVictoryCondition.ClearAllWaves, 12, 0f,
                    rules: new[] { "Clear all 12 waves.", "Today's modifiers are shown on the event card." }),
                Mode("daily_challenge_b", GameModeKind.DailyChallenge, "DAILY CHALLENGE", "Today's rules are the same for every commander.",
                    "level_03", Template(l3, 9, 1.3f, 28, 10, 5), ModeVictoryCondition.ClearAllWaves, 10, 0f, maxTowers: 6,
                    rules: new[] { "Clear all 10 waves.", "Only 6 towers can be built." }),
                Mode("daily_challenge_c", GameModeKind.DailyChallenge, "DAILY CHALLENGE", "Survive the clock.",
                    "level_02", Template(l2, 8, 1.4f, 30, 30, 5), ModeVictoryCondition.SurviveTime, 30, 360f,
                    rules: new[] { "Keep the base standing for 6 minutes." }),
                Mode("gold_rush", GameModeKind.GoldRush, "GOLD RUSH", "Every zombie defeated pays gold. Grab as much as you can!",
                    "level_03", Template(l3, 10, 1.6f, 34, 15, 0), ModeVictoryCondition.SurviveTime, 15, 600f,
                    rules: new[] { "Gold for every zombie defeated and wave cleared.", "Gold is limited per battle and per day." }),
                Mode("tower_challenge_a", GameModeKind.TowerChallenge, "TOWER CHALLENGE: BASICS", "Only the basic arsenal. Make every tower count.",
                    "level_03", Template(l3, 8, 1.2f, 26, 12, 6), ModeVictoryCondition.ClearAllWaves, 12, 0f, maxTowers: 6, maxTowerLevel: 3,
                    towers: new[] { "tower_blaster", "tower_frost", "tower_mortar" },
                    rules: new[] { "Only Blaster, Frost and Mortar towers.", "At most 6 towers, upgrades up to level 3." }),
                Mode("tower_challenge_b", GameModeKind.TowerChallenge, "TOWER CHALLENGE: CONTROL", "Slow them, shock them, stop them.",
                    "level_02", Template(l2, 8, 1.2f, 26, 12, 6), ModeVictoryCondition.ClearAllWaves, 12, 0f, maxTowers: 7,
                    towers: new[] { "tower_blaster", "tower_cryo", "tower_frost", "tower_arc_tesla", "tower_storm_coil" },
                    rules: new[] { "Control towers only (plus the Blaster).", "At most 7 towers." }),
                Mode("cosmic_treasure", GameModeKind.CosmicTreasure, "COSMIC TREASURE", "Complete the treasure objectives - each one pays once per event.",
                    "level_03", Template(l3, 9, 1.3f, 30, 15, 5), ModeVictoryCondition.ClearAllWaves, 15, 0f,
                    objectives: new[]
                    {
                        Obj("ct_kill150", CosmicObjectiveKind.DefeatEnemies, 150, "Defeat 150 zombies"),
                        Obj("ct_wave10", CosmicObjectiveKind.ReachWave, 10, "Clear wave 10"),
                        Obj("ct_hp80", CosmicObjectiveKind.BaseHpAtLeast, 80, "Win with 80% base HP"),
                        Obj("ct_boss", CosmicObjectiveKind.DefeatBoss, 1, "Defeat a milestone boss"),
                        Obj("ct_upgrade6", CosmicObjectiveKind.UpgradeTowers, 6, "Upgrade towers 6 times"),
                    },
                    rules: new[] { "5 treasure objectives - see their rewards before you start.", "Each treasure is paid once per event." }),
                // Phase 5 (tickets issued by galactic_clans / galactic_arena, not by galactic_events)
                Mode("clan_boss_overlord", GameModeKind.ClanBoss, "CLAN BOSS: OVERLORD", "Every clan member chips away at the same weekly boss.",
                    "level_01", null, ModeVictoryCondition.DefeatBoss, 0, 300f, boss: overlord,
                    rules: new[] { "The damage you deal is added to your clan's shared boss health bar.", "2 tries per day; defeat it together before the week ends." }),
                Mode("arena_pvp", GameModeKind.Arena, "GALACTIC ARENA", "Beat the defender's score with their own tower lineup.",
                    "level_02", Template(l2, 9, 1.5f, 30, 20, 5), ModeVictoryCondition.ClearAllWaves, 20, 0f,
                    rules: new[] { "Only the defender's towers can be built.", "Win by scoring more than the defender's arena score.", "Practice season: no rating changes yet." }),
            };

            var catalog = AssetDatabase.LoadAssetAtPath<GameModeCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<GameModeCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }

            Set(catalog, "_modes", modes.ToArray());
            EditorUtility.SetDirty(catalog);
            Set(meta, "_gameModes", catalog);
            EditorUtility.SetDirty(meta);
            AssetDatabase.SaveAssets();

            List<string> problems = catalog.Validate(id => levels.TryResolve(id, out _));
            string missions = AlienDefense.EditorTools.Galactic.GalacticDataSetup.UpdateMissionsOnly();
            return "[LiveOpsContent] " + modes.Count + " modes, 2 boss hunts, catalog wired into MetaContentCatalog; " +
                (problems.Count == 0 ? "validate OK" : "VALIDATE: " + string.Join("; ", problems)) + "; " + missions + (l5 == null ? "" : "");
        }

        // ------------------------------------------------------------------ builders

        private static GameModeDefinition Mode(string id, GameModeKind kind, string title, string description, string map, EndlessWaveTemplate waves,
            ModeVictoryCondition victory, int targetWaves, float timeLimit, float hp = 1f, int maxTowers = 0, int maxTowerLevel = 0, string[] towers = null,
            BossHuntEncounterDefinition boss = null, CosmicObjective[] objectives = null, string[] rules = null)
        {
            GameModeDefinition m = LoadOrCreate<GameModeDefinition>(Folder + "/Mode_" + id + ".asset");
            Set(m, "_modeId", id);
            Set(m, "_kind", kind);
            Set(m, "_configurationVersion", 1);
            Set(m, "_title", title);
            Set(m, "_titleKey", "mode." + id + ".title");
            Set(m, "_description", description);
            Set(m, "_descriptionKey", "mode." + id + ".desc");
            Set(m, "_rules", rules ?? Array.Empty<string>());
            Set(m, "_ruleKeys", (rules ?? Array.Empty<string>()).Select((_, i) => "mode." + id + ".rule" + i).ToArray());
            Set(m, "_mapLevelId", map);
            Set(m, "_waveSource", ModeWaveSource.Generated);
            Set(m, "_waves", waves ?? new EndlessWaveTemplate());
            Set(m, "_bossHunt", boss);
            Set(m, "_victory", victory);
            Set(m, "_targetWaves", targetWaves);
            Set(m, "_timeLimitSeconds", timeLimit);
            Set(m, "_healthMultiplier", hp);
            Set(m, "_maxTowers", maxTowers);
            Set(m, "_maxTowerLevel", maxTowerLevel);
            Set(m, "_allowedTowerIds", towers ?? Array.Empty<string>());
            Set(m, "_objectives", objectives ?? Array.Empty<CosmicObjective>());
            Set(m, "_difficulties", kind == GameModeKind.BossHunt || kind == GameModeKind.ClanBoss ? Array.Empty<ModeDifficultyTier>() : new[] { new ModeDifficultyTier { Difficulty = ModeDifficulty.Normal } });
            Set(m, "_defaultEnergyCost", kind == GameModeKind.ClanBoss || kind == GameModeKind.Arena ? 0 : kind == GameModeKind.BossHunt ? 8 : kind == GameModeKind.CosmicTreasure ? 6 : 5);
            Set(m, "_defaultAttemptsPerDay", kind == GameModeKind.EndlessSurvival ? 5 : 3);
            Set(m, "_requiredLevelId", kind == GameModeKind.BossHunt || kind == GameModeKind.TowerChallenge ? "level_03" : "level_02");
            Set(m, "_leaderboardId", kind == GameModeKind.EndlessSurvival ? "galactic_survival_weekly" : string.Empty);
            Set(m, "_accent", AccentOf(kind));
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Color AccentOf(GameModeKind kind)
        {
            switch (kind)
            {
                case GameModeKind.BossHunt: return new Color(0.78f, 0.36f, 1f);
                case GameModeKind.GoldRush: return new Color(1f, 0.8f, 0.2f);
                case GameModeKind.DailyChallenge: return new Color(0.3f, 0.95f, 0.55f);
                case GameModeKind.ZombieInvasion: return new Color(1f, 0.42f, 0.3f);
                case GameModeKind.CosmicTreasure: return new Color(0.4f, 0.75f, 1f);
                case GameModeKind.TowerChallenge: return new Color(0.35f, 0.9f, 0.95f);
                default: return new Color(0.36f, 0.85f, 1f);
            }
        }

        private static CosmicObjective Obj(string id, CosmicObjectiveKind kind, int target, string label) =>
            new CosmicObjective { Id = id, Kind = kind, Target = target, Label = label, LabelKey = "mode.obj." + id };

        /// <summary>Wave template from the map's own regular enemies (weights favour the weak ones early), elites = the two
        /// toughest regulars, milestone bosses = the map's mini bosses (or its toughest regular when it has none).</summary>
        private static EndlessWaveTemplate Template(LevelDefinition map, int baseCount, float growth, int maxCount, int maxWaves, int milestoneEvery)
        {
            var regular = new HashSet<EnemyDefinition>();
            var minis = new HashSet<EnemyDefinition>();
            for (int w = 0; w < map.WaveCount; w++)
            {
                WaveDefinition wave = map.GetWave(w);
                if (wave == null) continue;
                for (int g = 0; g < wave.SpawnGroupCount; g++) wave.GetSpawnGroup(g)?.CollectDefinitions(regular);
            }

            ContinuousInvasionDefinition inv = map.ContinuousInvasion;
            if (inv != null)
            {
                for (int i = 0; i < inv.EnemyCount; i++) if (inv.GetEnemy(i) != null && inv.GetEnemy(i).Enemy != null) regular.Add(inv.GetEnemy(i).Enemy);
                for (int i = 0; i < inv.MiniBossCount; i++) if (inv.GetMiniBoss(i) != null && inv.GetMiniBoss(i).Enemy != null) minis.Add(inv.GetMiniBoss(i).Enemy);
            }

            if (map.BossEncounter != null)
            {
                regular.Remove(map.BossEncounter.BossDefinition);
            }

            List<EnemyDefinition> sorted = regular.Where(e => e != null).OrderBy(e => e.MaxHealth).ToList();
            var pool = new List<EndlessWaveTemplate.WeightedEnemy>();
            for (int i = 0; i < sorted.Count; i++)
            {
                float t = sorted.Count <= 1 ? 0f : (float)i / (sorted.Count - 1);
                pool.Add(new EndlessWaveTemplate.WeightedEnemy { Enemy = sorted[i], Weight = Mathf.Lerp(3f, 1f, t), UnlockWave = 1 + Mathf.RoundToInt(t * 6f) });
            }

            if (pool.Count > 0) pool[0].UnlockWave = 1;
            EnemyDefinition[] elites = sorted.Skip(Mathf.Max(0, sorted.Count - 2)).ToArray();
            EnemyDefinition[] bosses = minis.Count > 0 ? minis.ToArray() : elites.Skip(elites.Length - 1).ToArray();
            return new EndlessWaveTemplate
            {
                Pool = pool.ToArray(),
                BaseCount = baseCount,
                CountGrowthPerWave = growth,
                MaxCountPerWave = maxCount,
                SpawnInterval = 1.1f,
                MinSpawnInterval = 0.5f,
                IntervalDecayPerWave = 0.025f,
                PreparationSeconds = 4f,
                Elites = elites,
                EliteStartWave = 4,
                EliteEvery = 3,
                MaxElitesPerWave = 4,
                MilestoneBosses = milestoneEvery > 0 ? bosses : Array.Empty<EnemyDefinition>(),
                MilestoneEvery = milestoneEvery,
                MaxWaves = Mathf.Clamp(maxWaves, 1, EndlessWaveTemplate.MaxWavesCap),
                HealthStepPerWave = 0.12f,
                MaxHealthMultiplier = 6f,
            };
        }

        private static BossHuntEncounterDefinition BuildBossHunt(string asset, string bossId, string title, LevelDefinition map)
        {
            BossEncounterDefinition encounter = map.BossEncounter;
            var hunt = LoadOrCreate<BossHuntEncounterDefinition>(Folder + "/" + asset + ".asset");
            EnemyDefinition escort = null;
            var escorts = new List<EnemySpawnEntry>();
            if (encounter != null)
            {
                for (int i = 0; i < encounter.EscortEntryCount; i++)
                {
                    EnemySpawnEntry e = encounter.GetEscortEntry(i);
                    if (e != null && e.IsValid)
                    {
                        escorts.Add(e);
                        escort ??= e.EnemyDefinition;
                    }
                }
            }

            EndlessWaveTemplate warmup = Template(map, 6, 2f, 14, 2, 0);
            escort ??= warmup.Pool.Length > 0 ? warmup.Pool[0].Enemy : null;
            Set(hunt, "_bossId", bossId);
            Set(hunt, "_title", title);
            Set(hunt, "_titleKey", "bosshunt." + bossId + ".title");
            Set(hunt, "_boss", encounter != null ? encounter.BossDefinition : null);
            Set(hunt, "_formationTemplate", encounter);
            Set(hunt, "_escorts", escorts.ToArray());
            Set(hunt, "_warmupWaves", 2);
            Set(hunt, "_warmup", warmup);
            Set(hunt, "_timeLimitSeconds", 300f);
            Set(hunt, "_phases", new[]
            {
                new BossHuntPhase { HealthPercent = 100, Title = "PHASE 1", TitleKey = "bosshunt.phase1", Attacks = new[]
                {
                    new BossAttack { Kind = BossAttackKind.SummonPack, Enemy = escort, Count = 4, FirstDelay = 6f, Interval = 20f, TelegraphSeconds = 2.5f, Telegraph = "MINIONS INCOMING!", TelegraphKey = "bosshunt.tg.summon" },
                } },
                new BossHuntPhase { HealthPercent = 65, Title = "PHASE 2 - SHIELDED", TitleKey = "bosshunt.phase2", Attacks = new[]
                {
                    new BossAttack { Kind = BossAttackKind.SummonPack, Enemy = escort, Count = 5, FirstDelay = 3f, Interval = 22f, TelegraphSeconds = 2.5f, Telegraph = "MINIONS INCOMING!", TelegraphKey = "bosshunt.tg.summon" },
                    new BossAttack { Kind = BossAttackKind.BaseStrike, Amount = 10, FirstDelay = 12f, Interval = 22f, TelegraphSeconds = 5f, Telegraph = "BASE STRIKE CHARGING - CLEAR THE MINIONS!", TelegraphKey = "bosshunt.tg.strike" },
                    new BossAttack { Kind = BossAttackKind.ShieldPulse, Amount = 40, Duration = 5f, FirstDelay = 8f, Interval = 26f, TelegraphSeconds = 2f, Telegraph = "BOSS SHIELD UP!", TelegraphKey = "bosshunt.tg.shield" },
                } },
                new BossHuntPhase { HealthPercent = 30, Title = "PHASE 3 - ENRAGED", TitleKey = "bosshunt.phase3", Attacks = new[]
                {
                    new BossAttack { Kind = BossAttackKind.Enrage, Amount = 70, FirstDelay = 0.5f, Interval = 999f, TelegraphSeconds = 0f, Telegraph = "THE BOSS IS ENRAGED!", TelegraphKey = "bosshunt.tg.enrage" },
                    new BossAttack { Kind = BossAttackKind.SummonPack, Enemy = escort, Count = 6, FirstDelay = 2f, Interval = 18f, TelegraphSeconds = 2.5f, Telegraph = "MINIONS INCOMING!", TelegraphKey = "bosshunt.tg.summon" },
                    new BossAttack { Kind = BossAttackKind.BaseStrike, Amount = 14, FirstDelay = 10f, Interval = 18f, TelegraphSeconds = 4f, Telegraph = "BASE STRIKE CHARGING - CLEAR THE MINIONS!", TelegraphKey = "bosshunt.tg.strike" },
                } },
            });
            Set(hunt, "_tiers", new[]
            {
                new BossHuntTier { Difficulty = ModeDifficulty.Normal, BossHealthMultiplier = 1f, EnemyHealthMultiplier = 1f, AttackIntervalMultiplier = 1f, RecommendedPower = 0 },
                new BossHuntTier { Difficulty = ModeDifficulty.Hard, BossHealthMultiplier = 1.6f, EnemyHealthMultiplier = 1.3f, AttackIntervalMultiplier = 0.85f },
                new BossHuntTier { Difficulty = ModeDifficulty.Nightmare, BossHealthMultiplier = 2.4f, EnemyHealthMultiplier = 1.7f, AttackIntervalMultiplier = 0.7f },
            });
            EditorUtility.SetDirty(hunt);
            return hunt;
        }

        // ------------------------------------------------------------------ helpers

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        internal static void Set(object target, string field, object value)
        {
            FieldInfo f = target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (f == null) throw new MissingFieldException(target.GetType().Name, field);
            f.SetValue(target, value);
        }
    }
}
