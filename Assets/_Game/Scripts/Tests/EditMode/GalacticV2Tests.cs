using System;
using System.Collections.Generic;
using AlienDefense.Leaderboards;
using AlienDefense.Meta;
using AlienDefense.Missions;
using AlienDefense.Save;
using AlienDefense.UI.Localization;
using AlienDefense.UI.Missions;
using NUnit.Framework;
using UnityEngine;
using static AlienDefense.Tests.EditMode.GalacticTestUtil;

namespace AlienDefense.Tests.EditMode
{
    public class GalacticV2Tests
    {
        private string _dir;
        private FakeMissionClock _clock;

        [SetUp]
        public void SetUp()
        {
            _dir = NewDirectory("GalacticV2Tests");
            _clock = new FakeMissionClock();
        }

        [TearDown]
        public void TearDown() => DeleteDirectory(_dir);

        private MissionService Missions(PlayerProfileService profile, List<MissionDefinition> list, List<MissionMilestone> milestones = null) =>
            new MissionService(profile, Catalog(list, milestones), LevelCatalog("level_01", "level_02"), null, _clock);

        private static MissionDefinition Campaign(string id, string level, MissionObjective objective, int param = 0)
        {
            MissionDefinition d = Mission(id, MissionCategory.Campaign, objective, 1, 0, 100);
            d.LevelId = level;
            d.UnlockLevelId = level;
            d.Param = param;
            return d;
        }

        [Test]
        public void ClaimAll_PaysEveryReadyMissionAndReachedMilestoneOnce()
        {
            PlayerProfileService profile = CreateProfile(_dir);
            var list = new List<MissionDefinition>
            {
                Mission("d_win", MissionCategory.Daily, MissionObjective.LevelsWon, 1, 20, 100),
                Mission("d_kills", MissionCategory.Daily, MissionObjective.ZombiesDefeated, 5, 20, 200),
                Mission("d_far", MissionCategory.Daily, MissionObjective.ZombiesDefeated, 999, 20, 999),
            };
            var milestones = new List<MissionMilestone>
            {
                new MissionMilestone { Id = "m40", Category = MissionCategory.Daily, PointsRequired = 40, Rewards = new List<ObjectiveRewardEntry> { new ObjectiveRewardEntry { Kind = ObjectiveRewardKind.Gems, Amount = 3 } } },
            };
            MissionService s = Missions(profile, list, milestones);
            s.ApplyVictory(Victory("r1", kills: 10));
            int coins = profile.MetaCurrency, gems = profile.Gems;
            var granted = new List<GrantedObjectiveReward>();
            Assert.AreEqual(3, s.TryClaimAll(MissionCategory.Daily, granted), "2 missions + the 40-point milestone");
            Assert.AreEqual(coins + 300, profile.MetaCurrency);
            Assert.AreEqual(gems + 3, profile.Gems);
            Assert.AreEqual(2, granted.Count, "merged into one coin line and one gem line");
            Assert.AreEqual(0, s.TryClaimAll(MissionCategory.Daily, granted), "nothing left to pay");
            Assert.AreEqual(coins + 300, profile.MetaCurrency);
        }

        [Test]
        public void Chapters_GroupCampaignMissionsAndDetectMastery()
        {
            PlayerProfileService profile = CreateProfile(_dir);
            var list = new List<MissionDefinition>
            {
                Campaign("c1_clear", "level_01", MissionObjective.LevelCleared),
                Campaign("c1_perfect", "level_01", MissionObjective.LevelCleared, 100),
                Campaign("c2_clear", "level_02", MissionObjective.LevelCleared),
            };
            MissionService s = Missions(profile, list);
            var ids = new List<string>();
            s.GetChapterLevelIds(ids);
            CollectionAssert.AreEqual(new[] { "level_01", "level_02" }, ids);
            Assert.IsTrue(s.GetChapter("level_02").Locked, "level 2 is locked until level 1 is cleared");
            profile.SetLevelCompleted(new LevelCompletedResult("level_01", 3, 100, 100));
            Assert.IsFalse(s.GetChapter("level_02").Locked);
            Assert.AreEqual(2, s.GetChapter("level_01").Ready);
            Assert.AreEqual("level_01", s.GetCurrentChapterLevelId());
            s.TryClaim("c1_clear", null);
            Assert.IsFalse(s.GetChapter("level_01").Mastered);
            s.TryClaim("c1_perfect", null);
            Assert.IsTrue(s.GetChapter("level_01").Mastered);
            Assert.AreEqual("level_02", s.GetCurrentChapterLevelId());
        }

        [Test]
        public void AchievementGroups_ListTiersInOrder()
        {
            var list = new List<MissionDefinition>
            {
                Mission("a_k2", MissionCategory.Achievement, MissionObjective.ZombiesDefeated, 50),
                Mission("a_k1", MissionCategory.Achievement, MissionObjective.ZombiesDefeated, 10),
                Mission("a_single", MissionCategory.Achievement, MissionObjective.LevelsWon, 1),
            };
            list[0].Group = list[1].Group = "kills";
            list[0].Tier = MissionTier.Silver;
            list[1].Tier = MissionTier.Bronze;
            MissionService s = Missions(CreateProfile(_dir), list);
            var groups = new List<string>();
            s.GetAchievementGroups(groups);
            CollectionAssert.AreEqual(new[] { "kills", "a_single" }, groups);
            var tiers = new List<MissionStatus>();
            s.GetGroupTiers("kills", tiers);
            Assert.AreEqual("a_k1", tiers[0].Definition.Id);
            s.ApplyVictory(Victory("r1", kills: 20));
            s.GetHonorsProgress(out int unlocked, out int total);
            Assert.AreEqual(2, unlocked, "bronze kills + first win");
            Assert.AreEqual(3, total);
        }

        [Test]
        public void LegacyQuest_CompletedBeforeTheUpdate_IsClaimableOnceThroughTheOriginalClaim()
        {
            var repo = new SaveFileRepository(_dir);
            var save = new SaveService(repo);
            PlayerProfileSaveData data = save.LoadOrCreateDefault(null, "level_01");
            var profile = new PlayerProfileService(save, data);
            profile.MarkDailyQuestCompleted(_clock.UtcNow);
            data.Missions.LegacyQuestCutoffUtcTicks = _clock.UtcNow.Ticks; // what MigrateV10ToV11 records
            MissionService s = Missions(profile, new List<MissionDefinition> { Mission("d_win", MissionCategory.Daily, MissionObjective.LevelsWon, 1) });
            Assert.IsTrue(s.IsLegacyQuestClaimable(out int coins));
            int before = profile.MetaCurrency;
            var granted = new List<GrantedObjectiveReward>();
            Assert.IsTrue(s.TryClaimLegacyQuest(granted));
            Assert.AreEqual(before + coins, profile.MetaCurrency);
            Assert.IsFalse(s.TryClaimLegacyQuest(granted), "never twice");
            Assert.AreEqual(before + coins, profile.MetaCurrency);
        }

        [Test]
        public void LegacyQuest_CompletedAfterTheUpdateDay_IsCoveredByMissionsOnly()
        {
            var repo = new SaveFileRepository(_dir);
            var save = new SaveService(repo);
            PlayerProfileSaveData data = save.LoadOrCreateDefault(null, "level_01");
            var profile = new PlayerProfileService(save, data);
            data.Missions.LegacyQuestCutoffUtcTicks = _clock.UtcNow.AddDays(-1).Ticks;
            profile.MarkDailyQuestCompleted(_clock.UtcNow);
            MissionService s = Missions(profile, new List<MissionDefinition>());
            Assert.IsFalse(s.IsLegacyQuestClaimable(out _));
            data.Missions.LegacyQuestCutoffUtcTicks = 0; // a brand-new profile has nothing to honour
            Assert.IsFalse(s.IsLegacyQuestClaimable(out _));
        }

        [Test]
        public void Migration_V10ToV11_KeepsDataAndSetsLegacyCutoffOnlyWhenTheOldQuestWasUsed()
        {
            var used = new PlayerProfileSaveData { SaveVersion = 10, ProfileId = "p", MetaCurrency = 50 };
            used.DailyQuest.DayResetUtcTicks = DateTime.UtcNow.Ticks;
            used.DailyQuest.CompletedToday = true;
            used.Leaderboard.SeasonHistory = null;
            (SaveMigrationPipeline.MigrationOutcome outcome, PlayerProfileSaveData result) = SaveMigrationPipeline.Migrate(used);
            Assert.AreEqual(SaveMigrationPipeline.MigrationOutcome.Migrated, outcome);
            Assert.AreEqual(SaveConstants.CurrentSaveVersion, result.SaveVersion, "the pipeline runs every step up to the current version (v12 since GALACTIC IDENTITY 10)");
            Assert.Greater(result.Missions.LegacyQuestCutoffUtcTicks, 0);
            Assert.IsTrue(result.DailyQuest.CompletedToday, "legacy data untouched");
            Assert.IsNotNull(result.Leaderboard.SeasonHistory);
            Assert.AreEqual(50, result.MetaCurrency);

            var fresh = new PlayerProfileSaveData { SaveVersion = 10, ProfileId = "q" };
            (_, PlayerProfileSaveData r2) = SaveMigrationPipeline.Migrate(fresh);
            Assert.AreEqual(0, r2.Missions.LegacyQuestCutoffUtcTicks);
        }

        [Test]
        public void PersonalRecord_TracksPreviousBestImprovementAndLastWin()
        {
            PlayerProfileService profile = CreateProfile(_dir);
            var lb = new LeaderboardService(profile, LeaderboardConfig(), LevelCatalog("level_01"));
            lb.RecordVictory(Victory("r1", hp: 50));
            Assert.IsTrue(lb.LastVictoryWasNewBest(out int first));
            Assert.AreEqual(1500, first);
            lb.RecordVictory(Victory("r2", hp: 40));
            Assert.IsFalse(lb.LastVictoryWasNewBest(out _));
            lb.RecordVictory(Victory("r3", hp: 80));
            Assert.IsTrue(lb.LastVictoryWasNewBest(out int imp));
            Assert.AreEqual(300, imp);
            LevelRecordSnapshot rec = profile.GetLevelRecord("level_01");
            Assert.AreEqual(1500, rec.PreviousBestScore);
            Assert.AreEqual(1800, rec.BestScore);
            Assert.Greater(rec.LastWinUtcTicks, 0);
            Assert.IsTrue(lb.TakePendingPersonalBest(out string level, out _));
            Assert.AreEqual("level_01", level);
            Assert.IsFalse(lb.TakePendingPersonalBest(out _, out _), "one-shot");
            Assert.AreEqual("level_01", lb.RecentPersonalBestLevelId);
        }

        /// <summary>Regression: ApplicationServices (and its LeaderboardService) is rebuilt on every scene load. The
        /// level's note and the "open Missions" intent must survive into the MainMenu bundle.</summary>
        [Test]
        public void SceneHandOff_SurvivesServicesRebuild()
        {
            PlayerProfileService profile = CreateProfile(_dir);
            var note = new PersonalBestNote();
            var intent = new AlienDefense.Core.PendingMenuIntent();
            var levelBundle = new LeaderboardService(profile, LeaderboardConfig(), LevelCatalog("level_01"), null, null, note);
            levelBundle.RecordVictory(Victory("r1", hp: 50));
            intent.Set(AlienDefense.Core.PendingMenuIntent.Target.Missions);

            var menuBundle = new LeaderboardService(profile, LeaderboardConfig(), LevelCatalog("level_01"), null, null, note);
            Assert.IsTrue(menuBundle.TakePendingPersonalBest(out string level, out int improvement));
            Assert.AreEqual("level_01", level);
            Assert.AreEqual(1500, improvement);
            Assert.AreEqual("level_01", menuBundle.RecentPersonalBestLevelId);
            Assert.AreEqual(AlienDefense.Core.PendingMenuIntent.Target.Missions, intent.Consume());
            Assert.AreEqual(AlienDefense.Core.PendingMenuIntent.Target.None, intent.Consume(), "one-shot");
        }

        [Test]
        public void Privacy_Offline_IsSavedButReportedAsNotSynced()
        {
            PlayerProfileService profile = CreateProfile(_dir);
            var lb = new LeaderboardService(profile, LeaderboardConfig(), LevelCatalog("level_01"));
            Assert.IsTrue(lb.IsPublic);
            Assert.AreEqual(VisibilityChangeResult.SavedLocallyPendingSync, lb.SetPublicVisibility(false));
            Assert.IsFalse(lb.IsPublic);
            Assert.IsTrue(lb.VisibilitySyncPending, "never claimed as synced while offline");
            PlayerProfileService reloaded = Reload(profile, _dir);
            Assert.IsTrue(reloaded.LeaderboardHideFromPublic, "persisted");
            Assert.IsTrue(reloaded.LeaderboardVisibilitySyncPending);
            Assert.IsTrue(lb.RecordVictory(Victory("r1")) == RunValidation.Valid, "personal records keep working while private");
        }

        [Test]
        public void NoBackend_NoSeasonNoFriendsNoFakeData()
        {
            var lb = new LeaderboardService(CreateProfile(_dir), LeaderboardConfig(), LevelCatalog("level_01"));
            SeasonInfo? season = new SeasonInfo("x", DateTime.UtcNow, DateTime.UtcNow, 0);
            lb.RequestCurrentSeason(s => season = s);
            Assert.IsFalse(season.HasValue, "no season without a server");
            Assert.IsFalse(lb.FriendsAvailable);
            LeaderboardPage page = null;
            new UnavailableFriendsProvider().FetchFriendsBoard(new LeaderboardQuery(LeaderboardCategory.Friends, null, 0, 10), p => page = p);
            Assert.AreEqual(LeaderboardPageStatus.Unsupported, page.Status);
            Assert.AreEqual(0, page.Entries.Count);
        }

        [Test]
        public void SeasonTiers_FromThresholds()
        {
            int[] t = { 1000, 3000, 6000, 9000, 11000, 12500, 13500 };
            Assert.AreEqual(SeasonRankTier.Unranked, SeasonRules.TierForScore(999, t));
            Assert.AreEqual(SeasonRankTier.Bronze, SeasonRules.TierForScore(1000, t));
            Assert.AreEqual(SeasonRankTier.Platinum, SeasonRules.TierForScore(9500, t));
            // Points stop at Diamond (2026-11-23 rule): Galactic Elite / Cosmic Legend are season-board POSITIONS.
            Assert.AreEqual(SeasonRankTier.Diamond, SeasonRules.TierForScore(20000, t));
            Assert.AreEqual(SeasonRankTier.CosmicLegend, SeasonRules.PositionTitle(1));
            Assert.AreEqual(SeasonRankTier.CosmicLegend, SeasonRules.PositionTitle(10));
            Assert.AreEqual(SeasonRankTier.GalacticElite, SeasonRules.PositionTitle(11));
            Assert.AreEqual(SeasonRankTier.GalacticElite, SeasonRules.PositionTitle(100));
            Assert.AreEqual(SeasonRankTier.Unranked, SeasonRules.PositionTitle(101));
            Assert.AreEqual(SeasonRankTier.Unranked, SeasonRules.PositionTitle(0));
            Assert.AreEqual(500, SeasonRules.PointsToNextTier(2500, t));
            Assert.AreEqual(0, SeasonRules.PointsToNextTier(20000, t));
            var info = new SeasonInfo("s1", new DateTime(2026, 1, 1), new DateTime(2026, 2, 1), 1);
            Assert.IsTrue(info.IsActiveAt(new DateTime(2026, 1, 15)));
            Assert.IsTrue(info.HasEndedAt(new DateTime(2026, 2, 1)));
        }

        [Test]
        public void NotificationQueue_PrioritisesDeduplicatesAndCaps()
        {
            var q = new NotificationQueue(3);
            GalacticNotification N(string key, int p) => new GalacticNotification(NotificationKind.MissionCompleted, key, key, key, null, p);
            Assert.IsTrue(q.Enqueue(N("a", 20)));
            Assert.IsFalse(q.Enqueue(N("a", 20)), "same key only once");
            Assert.IsTrue(q.Enqueue(N("b", 40)));
            Assert.IsTrue(q.Enqueue(N("c", 10)));
            Assert.IsFalse(q.Enqueue(N("d", 5)), "full of more important items");
            Assert.IsTrue(q.Enqueue(N("e", 50)), "pushes out the least important");
            q.TryDequeue(out GalacticNotification first);
            Assert.AreEqual("e", first.Key);
            q.TryDequeue(out GalacticNotification second);
            Assert.AreEqual("b", second.Key);
            Assert.AreEqual(1, q.Count);
        }

        [Test]
        public void Localization_UsesVietnameseWithEnglishAndCallerFallbacks()
        {
            var table = ScriptableObject.CreateInstance<LocalizationTable>();
            table.EditorSet(new List<LocalizationTable.Entry>
            {
                new LocalizationTable.Entry { Key = "a", En = "Daily Missions", Vi = "Nhiệm vụ hằng ngày" },
                new LocalizationTable.Entry { Key = "b", En = "Rewards Claimed", Vi = "" },
                new LocalizationTable.Entry { Key = "c", En = "Done {0}/{1}", Vi = "Xong {0}/{1}" },
            });
            string lang = "vi";
            var loc = new TextLocalizer(table, () => lang);
            Assert.AreEqual("Nhiệm vụ hằng ngày", loc.Get("a", "x"));
            Assert.AreEqual("Rewards Claimed", loc.Get("b", "x"), "missing Vietnamese falls back to English");
            Assert.AreEqual("fallback", loc.Get("missing", "fallback"));
            Assert.AreEqual("Xong 2/5", loc.Format("c", "Done {0}/{1}", 2, 5));
            lang = "en";
            Assert.AreEqual("Daily Missions", loc.Get("a", "x"));
            Assert.AreEqual("y", new TextLocalizer(null, null).Get("a", "y"));
        }

        [Test]
        public void Nickname_ValidationRejectsTooShortTooLongAndAcceptsValid()
        {
            PlayerProfileService profile = CreateProfile(_dir);
            Assert.IsFalse(profile.TrySetDisplayName("ab", out _));
            Assert.IsFalse(profile.TrySetDisplayName(new string('x', 40), out _));
            Assert.IsTrue(profile.TrySetDisplayName("Commander Tu", out _));
            Assert.AreEqual("Commander Tu", profile.DisplayName);
        }
    }
}
