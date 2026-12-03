using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using AlienDefense.Core;
using AlienDefense.Data;
using AlienDefense.Leaderboards;
using AlienDefense.Meta;
using AlienDefense.Missions;
using AlienDefense.Save;
using UnityEngine;

namespace AlienDefense.Tests.EditMode
{
    /// <summary>Shared fixtures for the Galactic Missions / Leaderboard tests: a disk-backed profile in a temp folder,
    /// a controllable clock, small catalogs built in code.</summary>
    internal sealed class FakeMissionClock : IMissionClock
    {
        public DateTime UtcNow { get; set; } = new DateTime(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc); // a Friday
    }

    internal static class GalacticTestUtil
    {
        public static PlayerProfileService CreateProfile(string directory)
        {
            var repository = new SaveFileRepository(directory);
            var saveService = new SaveService(repository);
            PlayerProfileSaveData data = saveService.LoadOrCreateDefault(null, "level_01");
            return new PlayerProfileService(saveService, data);
        }

        /// <summary>Reloads the profile from disk (what an app restart does).</summary>
        public static PlayerProfileService Reload(PlayerProfileService profile, string directory)
        {
            profile.FlushPendingSave();
            return CreateProfile(directory);
        }

        public static string NewDirectory(string name) =>
            Path.Combine(Application.temporaryCachePath, name + "_" + Guid.NewGuid().ToString("N"));

        public static void DeleteDirectory(string directory)
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }

        public static MissionDefinition Mission(string id, MissionCategory category, MissionObjective objective, long target, int points = 0, int coins = 100)
        {
            return new MissionDefinition
            {
                Id = id,
                Category = category,
                Title = id,
                Description = "{0}",
                Objective = objective,
                Target = target,
                MissionPoints = points,
                Rewards = new List<ObjectiveRewardEntry> { new ObjectiveRewardEntry { Kind = ObjectiveRewardKind.Coins, Amount = coins } },
            };
        }

        public static MissionCatalog Catalog(List<MissionDefinition> missions, List<MissionMilestone> milestones = null)
        {
            var catalog = ScriptableObject.CreateInstance<MissionCatalog>();
            catalog.EditorSet(missions, milestones ?? new List<MissionMilestone>(), new MissionSchedule(), "test");
            return catalog;
        }

        public static BattleMissionReport Victory(string runId, string levelId = "level_01", int hp = 100, int kills = 10, int minis = 0, int bosses = 1,
            int energy = 50, int built = 3, int upgraded = 2, int seconds = 600)
        {
            return new BattleMissionReport(levelId, runId, true, hp, kills, minis, bosses, energy, built, upgraded, seconds);
        }

        public static LeaderboardConfig LeaderboardConfig()
        {
            var config = ScriptableObject.CreateInstance<LeaderboardConfig>();
            config.EditorSet(new List<LevelScoreRule>
            {
                new LevelScoreRule { LevelId = "level_01", BasePoints = 1000, MinCombatSeconds = 60 },
                new LevelScoreRule { LevelId = "level_02", BasePoints = 1400, MinCombatSeconds = 60 },
                new LevelScoreRule { LevelId = "level_05", BasePoints = 3000, MinCombatSeconds = 600 },
            }, 10, 500, new List<RankRewardTier>
            {
                new RankRewardTier { Id = "top1", MinRank = 1, MaxRank = 1, Rewards = new List<ObjectiveRewardEntry> { new ObjectiveRewardEntry { Kind = ObjectiveRewardKind.Gems, Amount = 300 } } },
            }, "test");
            config.EditorSetFormulaVersion(1); // legacy tests pin v1; OnlineLeaderboardTests cover v2
            return config;
        }

        public static LevelCatalog LevelCatalog(params string[] levelIds)
        {
            bool log = Debug.unityLogger.logEnabled;
            Debug.unityLogger.logEnabled = false;
            var entries = new LevelCatalogEntry[levelIds.Length];
            for (int i = 0; i < levelIds.Length; i++)
            {
                var definition = ScriptableObject.CreateInstance<LevelDefinition>();
                SetPrivate(definition, "_levelId", levelIds[i]);
                var entry = new LevelCatalogEntry();
                SetPrivate(entry, "_levelDefinition", definition);
                SetPrivate(entry, "_sceneName", "Scene_" + levelIds[i]);
                entries[i] = entry;
            }

            var catalog = ScriptableObject.CreateInstance<LevelCatalog>();
            SetPrivate(catalog, "_entries", entries);
            Debug.unityLogger.logEnabled = log;
            return catalog;
        }

        public static void SetPrivate(object target, string field, object value)
        {
            FieldInfo f = target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance);
            if (f == null) throw new InvalidOperationException(target.GetType().Name + " has no field " + field);
            f.SetValue(target, value);
        }
    }
}
