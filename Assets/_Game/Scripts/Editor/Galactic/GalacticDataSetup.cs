using System.Collections.Generic;
using AlienDefense.Leaderboards;
using AlienDefense.Meta;
using AlienDefense.Missions;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.EditorTools.Galactic
{
    /// <summary>Creates / rewrites the Galactic Missions catalog and the Leaderboard config with the PROPOSED balance
    /// (pending the designer's approval - both assets carry an "approved" flag that stays false) and plugs them into
    /// MetaContentCatalog. Re-runnable: it overwrites the two assets' content, never the player's save.</summary>
    public static partial class GalacticDataSetup
    {
        public const string MissionsPath = "Assets/_Game/Data/Meta/Missions/MissionCatalog.asset";
        public const string LeaderboardPath = "Assets/_Game/Data/Meta/Leaderboard/LeaderboardConfig.asset";
        private const string MetaContentPath = "Assets/_Game/Data/Meta/MetaContentCatalog.asset";

        private static readonly string[] LevelIds = { "level_01", "level_02", "level_03", "level_04", "level_05" };
        private static readonly string[] LevelNames = { "First Contact", "Farm Guardian", "Tropical Defender", "City Protector", "Atlantis Guardian" };

        [MenuItem("AlienDefense/Galactic/1. Setup Missions + Leaderboard Data (Proposed Balance)")]
        public static void SetupMenu()
        {
            Debug.Log(Setup());
        }

        /// <summary>Social Phase 3: regenerates ONLY the mission list (adds the new achievement groups); milestones, schedule,
        /// balance note and the leaderboard config are left exactly as they are. Existing ids keep their definitions.</summary>
        [MenuItem("AlienDefense/Galactic/1c. Update Mission List Only (keeps milestones + leaderboard)")]
        public static void UpdateMissionsMenu() => Debug.Log(UpdateMissionsOnly());

        public static string UpdateMissionsOnly()
        {
            var missions = AssetDatabase.LoadAssetAtPath<MissionCatalog>(MissionsPath);
            if (missions == null) return "[GalacticDataSetup] no MissionCatalog - run menu 1 first";
            int before = missions.Missions.Count;
            missions.EditorSet(BuildMissions(), new List<MissionMilestone>(missions.Milestones), missions.Schedule, missions.BalanceNote);
            EditorUtility.SetDirty(missions);
            AssetDatabase.SaveAssets();
            return "[GalacticDataSetup] mission list " + before + " -> " + missions.Missions.Count + " (milestones, schedule, leaderboard untouched)";
        }

        public static string Setup()
        {
            EnsureFolder("Assets/_Game/Data/Meta/Missions");
            EnsureFolder("Assets/_Game/Data/Meta/Leaderboard");

            var missions = LoadOrCreate<MissionCatalog>(MissionsPath);
            missions.EditorSet(BuildMissions(), BuildMilestones(), new MissionSchedule { DailyResetHourUtc = 0, WeeklyResetDay = System.DayOfWeek.Monday },
                "PROPOSED balance (2026-11-20) - pending approval. Daily: 8 missions x 20 pts, milestones 40/80/120/160. " +
                "Weekly: 8 missions x 50 pts, milestones 100/200/300/400. Gem ceiling ~5/day + ~20/week + one-time campaign/achievement gems.");
            EditorUtility.SetDirty(missions);

            var leaderboard = LoadOrCreate<LeaderboardConfig>(LeaderboardPath);
            leaderboard.EditorSet(BuildScoreRules(), 10, 500, BuildSeasonRewards(),
                "OFFICIAL formula v2 (approved 2026-11-21): RunScore = Base + floor(Base x HP% / 200) + (HP 100 ? floor(Base / 4) : 0). " +
                "CampaignScore = sum of each level's best RunScore. Server (Cloud Code) is authoritative. Season rewards NOT active.");
            leaderboard.EditorSetFormulaVersion(2);
            leaderboard.EditorSetFormulaApproved(true);
            EditorUtility.SetDirty(leaderboard);

            var meta = AssetDatabase.LoadAssetAtPath<MetaContentCatalog>(MetaContentPath);
            string wired = "MetaContentCatalog not found";
            if (meta != null)
            {
                var so = new SerializedObject(meta);
                so.FindProperty("_missions").objectReferenceValue = missions;
                so.FindProperty("_leaderboard").objectReferenceValue = leaderboard;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(meta);
                wired = "wired into MetaContentCatalog";
            }

            AssetDatabase.SaveAssets();
            return "[GalacticDataSetup] " + missions.Missions.Count + " missions, " + missions.Milestones.Count + " milestones, " +
                   leaderboard.Levels.Count + " level score rules, " + leaderboard.SeasonRewards.Count + " season bands; " + wired;
        }

        // ------------------------------------------------------------------ missions

        private static List<MissionDefinition> BuildMissions()
        {
            var list = new List<MissionDefinition>();

            // DAILY - 20 points each
            list.Add(M("d_zombie_hunter", MissionCategory.Daily, "Zombie Hunter", "Defeat {0} zombies", MissionIcon.Zombie, MissionObjective.ZombiesDefeated, 150, 20, Coins(300)));
            list.Add(M("d_energy_collector", MissionCategory.Daily, "Energy Collector", "Absorb {0} Energy with the beam", MissionIcon.Energy, MissionObjective.EnergyCollected, 200, 20, Coins(300)));
            list.Add(M("d_tower_engineer", MissionCategory.Daily, "Tower Engineer", "Build {0} towers in battle", MissionIcon.TowerBuild, MissionObjective.TowersBuilt, 6, 20, Coins(250)));
            list.Add(M("d_tower_upgrader", MissionCategory.Daily, "Tower Upgrader", "Upgrade towers {0} times in battle", MissionIcon.TowerUpgrade, MissionObjective.TowersUpgraded, 4, 20, Coins(250), Item(MetaItemIds.Scrap, 5)));
            list.Add(M("d_alien_defender", MissionCategory.Daily, "Alien Defender", "Win {0} campaign level", MissionIcon.Victory, MissionObjective.LevelsWon, 1, 20, Coins(400)));
            list.Add(M("d_boss_slayer", MissionCategory.Daily, "Boss Slayer", "Defeat {0} boss or mini boss", MissionIcon.Boss, MissionObjective.BossesDefeated, 1, 20, Item(MetaItemIds.ZombieDna, 15)));
            MissionDefinition guardian = M("d_perfect_guardian", MissionCategory.Daily, "Perfect Guardian", "Win a level with {1}%+ base HP", MissionIcon.Shield, MissionObjective.HighHpWins, 1, 20, Coins(300), Item(MetaItemIds.BioSample, 2));
            guardian.Param = 80;
            list.Add(guardian);
            list.Add(M("d_mission_specialist", MissionCategory.Daily, "Mission Specialist", "Complete {0} other daily missions", MissionIcon.Checklist, MissionObjective.DailyMissionsCompleted, 5, 20, Gems(2)));

            // WEEKLY - 50 points each
            list.Add(M("w_zombie_extermination", MissionCategory.Weekly, "Zombie Extermination", "Defeat {0} zombies this week", MissionIcon.Zombie, MissionObjective.ZombiesDefeated, 1500, 50, Coins(1500)));
            list.Add(M("w_tower_mastery", MissionCategory.Weekly, "Tower Mastery", "Build {0} towers this week", MissionIcon.TowerBuild, MissionObjective.TowersBuilt, 40, 50, Coins(1200), Item(MetaItemIds.Scrap, 10)));
            list.Add(M("w_tower_tuning", MissionCategory.Weekly, "Tower Tuning", "Upgrade towers {0} times this week", MissionIcon.TowerUpgrade, MissionObjective.TowersUpgraded, 30, 50, Coins(1200), Item(MetaItemIds.AlienTech, 3)));
            list.Add(M("w_campaign_defender", MissionCategory.Weekly, "Campaign Defender", "Win {0} campaign levels this week", MissionIcon.Victory, MissionObjective.LevelsWon, 7, 50, Coins(2000)));
            list.Add(M("w_boss_hunter", MissionCategory.Weekly, "Boss Hunter", "Defeat {0} bosses or mini bosses", MissionIcon.Boss, MissionObjective.BossesDefeated, 8, 50, Item(MetaItemIds.BossCore, 2)));
            list.Add(M("w_perfect_defense", MissionCategory.Weekly, "Perfect Defense", "Win {0} levels with the base untouched", MissionIcon.Shield, MissionObjective.PerfectClears, 3, 50, Gems(5)));
            list.Add(M("w_energy_specialist", MissionCategory.Weekly, "Energy Specialist", "Absorb {0} Energy this week", MissionIcon.Energy, MissionObjective.EnergyCollected, 2000, 50, Coins(1500)));
            list.Add(M("w_base_development", MissionCategory.Weekly, "Base Development", "Complete {0} research levels", MissionIcon.Research, MissionObjective.ResearchLevels, 3, 50, Coins(1000), Item(MetaItemIds.AlienTech, 3)));

            // CAMPAIGN - one-time per level, on top of (never instead of) the Completion Reward chests
            for (int i = 0; i < LevelIds.Length; i++)
            {
                int n = i + 1;
                string id = LevelIds[i];
                string name = LevelNames[i];

                MissionDefinition clear = M("c_l" + n + "_clear", MissionCategory.Campaign, name, "Level " + n + ": defend the Alien Base and win", MissionIcon.Campaign, MissionObjective.LevelCleared, 1, 0, Coins(500 * n));
                clear.LevelId = id;
                clear.UnlockLevelId = id;
                list.Add(clear);

                MissionDefinition boss = M("c_l" + n + "_boss", MissionCategory.Campaign, name + ": Boss Defeated", "Level " + n + ": defeat the final boss in a winning run", MissionIcon.Boss, MissionObjective.LevelBossDefeated, 1, 0, Item(MetaItemIds.BossCore, 1), Coins(300 * n));
                boss.LevelId = id;
                boss.UnlockLevelId = id;
                list.Add(boss);

                MissionDefinition strategy = M("c_l" + n + "_strategy", MissionCategory.Campaign, name + ": Tower Strategy", "Level " + n + ": win after {1}+ tower upgrades in one run", MissionIcon.TowerUpgrade, MissionObjective.LevelTowerStrategy, 1, 0, Item(MetaItemIds.Scrap, 10 * n));
                strategy.LevelId = id;
                strategy.UnlockLevelId = id;
                strategy.Param = 6 + 2 * n;
                list.Add(strategy);

                MissionDefinition perfect = M("c_l" + n + "_perfect", MissionCategory.Campaign, name + ": Perfect Clear", "Level " + n + ": win with the base untouched", MissionIcon.Shield, MissionObjective.LevelCleared, 1, 0, Gems(5));
                perfect.LevelId = id;
                perfect.UnlockLevelId = id;
                perfect.Param = 100;
                list.Add(perfect);
            }

            // ACHIEVEMENTS - tiers per group (Bronze -> Legendary)
            MissionDefinition first = M("a_first_victory", MissionCategory.Achievement, "First Victory", "Win your first battle", MissionIcon.Victory, MissionObjective.LevelsWon, 1, 0, Coins(500), Gems(5));
            first.Tier = MissionTier.Bronze;
            list.Add(first);
            Tiers(list, "zombie_exterminator", "Zombie Exterminator", "Defeat {0} zombies", MissionIcon.Zombie, MissionObjective.ZombiesDefeated, 500, 2500, 10000, 40000);
            Tiers(list, "master_builder", "Master Builder", "Build {0} towers in battle", MissionIcon.TowerBuild, MissionObjective.TowersBuilt, 50, 250, 1000, 4000);
            Tiers(list, "perfect_commander", "Perfect Commander", "Win {0} levels with the base untouched", MissionIcon.Shield, MissionObjective.PerfectClears, 1, 5, 15, 40);
            Tiers(list, "boss_destroyer", "Boss Destroyer", "Defeat {0} bosses or mini bosses", MissionIcon.Boss, MissionObjective.BossesDefeated, 5, 25, 100, 300);
            Tiers(list, "galactic_collector", "Galactic Collector", "Absorb {0} Energy", MissionIcon.Energy, MissionObjective.EnergyCollected, 2000, 10000, 50000, 200000);
            Tiers(list, "ufo_engineer", "UFO Engineer", "Upgrade or craft UFO equipment {0} times", MissionIcon.Equipment, MissionObjective.EquipmentUpgrades, 1, 5, 15, 40);
            Tiers(list, "alien_scientist", "Alien Scientist", "Complete {0} research levels", MissionIcon.Research, MissionObjective.ResearchLevels, 1, 10, 30, 80);
            Tiers(list, "base_commander", "Base Commander", "Complete {0} base constructions", MissionIcon.Base, MissionObjective.BaseBuildingsCompleted, 1, 5, 15, 40);
            // Social Phase 3. Thresholds = BADGES of galactic_social.js (server-verifiable, pinnable to the public showcase) and the
            // requirements of the titles / frames they unlock (CosmeticCatalog). Social groups are hidden where Social is off.
            Tiers(list, "earth_defender", "Earth Defender", "Clear {0} campaign levels", MissionIcon.Campaign, MissionObjective.CampaignLevelsCleared, 1, 2, 3, 5);
            Tiers(list, "elite_commander", "Elite Commander", "Reach commander level {0}", MissionIcon.Star, MissionObjective.PlayerLevelReached, 3, 5, 8, 12);
            Tiers(list, "galactic_warrior", "Galactic Warrior", "Reach {0} Combat Power", MissionIcon.TowerUpgrade, MissionObjective.CombatPowerReached, 1000, 2500, 5000, 8000);
            Tiers(list, "social_commander", "Social Commander", "Have {0} friends in your alliance", MissionIcon.Trophy, MissionObjective.FriendsMade, 1, 5, 15, 30);
            Tiers(list, "generous_commander", "Generous Commander", "Send {0} energy gifts to friends", MissionIcon.Energy, MissionObjective.GiftsSent, 5, 25, 100, 300);
            MissionDefinition atlantis = M("a_atlantis_conqueror", MissionCategory.Achievement, "Atlantis Conqueror", "Win Level 5 - The Lost Atlantis", MissionIcon.Trophy, MissionObjective.LevelCleared, 1, 0, Gems(20), Item(MetaItemIds.BossCore, 3));
            atlantis.LevelId = "level_05";
            atlantis.Tier = MissionTier.Legendary;
            atlantis.Secret = true;
            list.Add(atlantis);
            AddPhase4Missions(list); // insert-only: Phase 4 event / mode missions (GalacticDataSetup.Phase4.cs)
            return list;
        }

        private static void Tiers(List<MissionDefinition> list, string group, string title, string description, MissionIcon icon, MissionObjective objective,
            long bronze, long silver, long gold, long legendary)
        {
            long[] targets = { bronze, silver, gold, legendary };
            MissionTier[] tiers = { MissionTier.Bronze, MissionTier.Silver, MissionTier.Gold, MissionTier.Legendary };
            for (int i = 0; i < 4; i++)
            {
                ObjectiveRewardEntry[] rewards;
                switch (i)
                {
                    case 0: rewards = new[] { Coins(500) }; break;
                    case 1: rewards = new[] { Coins(1500), Gems(3) }; break;
                    case 2: rewards = new[] { Coins(4000), Gems(8) }; break;
                    default: rewards = new[] { Coins(10000), Gems(15), Item(MetaItemIds.BossCore, 2) }; break;
                }

                MissionDefinition d = M("a_" + group + "_" + (i + 1), MissionCategory.Achievement, title, description, icon, objective, targets[i], 0, rewards);
                d.Group = group;
                d.Tier = tiers[i];
                list.Add(d);
            }
        }

        private static List<MissionMilestone> BuildMilestones()
        {
            return new List<MissionMilestone>
            {
                Ms("daily_1", MissionCategory.Daily, 40, Coins(400)),
                Ms("daily_2", MissionCategory.Daily, 80, Item(MetaItemIds.ZombieDna, 20), Item(MetaItemIds.Scrap, 5)),
                Ms("daily_3", MissionCategory.Daily, 120, Gems(2), Coins(300)),
                Ms("daily_4", MissionCategory.Daily, 160, Gems(3), Item(MetaItemIds.MutantDna, 1)),
                Ms("weekly_1", MissionCategory.Weekly, 100, Coins(2000)),
                Ms("weekly_2", MissionCategory.Weekly, 200, Gems(5), Item(MetaItemIds.ZombieDna, 30)),
                Ms("weekly_3", MissionCategory.Weekly, 300, Item(MetaItemIds.BossCore, 2), Item(MetaItemIds.MutantDna, 3)),
                Ms("weekly_4", MissionCategory.Weekly, 400, Gems(10), Item(MetaItemIds.BioSample, 3)),
            };
        }

        // ------------------------------------------------------------------ leaderboard

        private static List<LevelScoreRule> BuildScoreRules()
        {
            int[] basePoints = { 1000, 1400, 1800, 2300, 3000 };
            int[] minSeconds = { 60, 60, 60, 60, 600 };
            var rules = new List<LevelScoreRule>();
            for (int i = 0; i < LevelIds.Length; i++)
            {
                rules.Add(new LevelScoreRule { LevelId = LevelIds[i], BasePoints = basePoints[i], MinCombatSeconds = minSeconds[i] });
            }

            return rules;
        }

        private static List<RankRewardTier> BuildSeasonRewards()
        {
            return new List<RankRewardTier>
            {
                Band("top1", 1, 1, Gems(300), Coins(20000)),
                Band("top2_3", 2, 3, Gems(200), Coins(12000)),
                Band("top4_10", 4, 10, Gems(120), Coins(8000)),
                Band("top11_50", 11, 50, Gems(60), Coins(5000)),
                Band("top51_100", 51, 100, Gems(30), Coins(3000)),
                Band("participation", 101, 1000000, Coins(2000)),
            };
        }

        // ------------------------------------------------------------------ helpers

        private static MissionDefinition M(string id, MissionCategory category, string title, string description, MissionIcon icon,
            MissionObjective objective, long target, int points, params ObjectiveRewardEntry[] rewards)
        {
            return new MissionDefinition
            {
                Id = id,
                Category = category,
                Title = title,
                Description = description,
                Icon = icon,
                Objective = objective,
                Target = target,
                MissionPoints = points,
                Rewards = new List<ObjectiveRewardEntry>(rewards),
            };
        }

        private static MissionMilestone Ms(string id, MissionCategory category, int points, params ObjectiveRewardEntry[] rewards)
        {
            return new MissionMilestone { Id = id, Category = category, PointsRequired = points, Rewards = new List<ObjectiveRewardEntry>(rewards) };
        }

        private static RankRewardTier Band(string id, int min, int max, params ObjectiveRewardEntry[] rewards)
        {
            return new RankRewardTier { Id = id, MinRank = min, MaxRank = max, Rewards = new List<ObjectiveRewardEntry>(rewards) };
        }

        private static ObjectiveRewardEntry Coins(int amount) => new ObjectiveRewardEntry { Kind = ObjectiveRewardKind.Coins, Amount = amount };
        private static ObjectiveRewardEntry Gems(int amount) => new ObjectiveRewardEntry { Kind = ObjectiveRewardKind.Gems, Amount = amount };
        private static ObjectiveRewardEntry Item(string id, int amount) => new ObjectiveRewardEntry { Kind = ObjectiveRewardKind.MetaItem, ItemId = id, Amount = amount };

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }

            return asset;
        }

        public static void EnsureFolder(string path)
        {
            string[] parts = path.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }
    }
}
