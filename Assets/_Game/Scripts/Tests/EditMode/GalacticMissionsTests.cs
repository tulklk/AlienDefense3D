using System;
using System.Collections.Generic;
using AlienDefense.Enemies;
using AlienDefense.Meta;
using AlienDefense.Missions;
using AlienDefense.Save;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using static AlienDefense.Tests.EditMode.GalacticTestUtil;

namespace AlienDefense.Tests.EditMode
{
    public class GalacticMissionsTests
    {
        private string _dir;
        private FakeMissionClock _clock;

        [SetUp]
        public void SetUp()
        {
            _dir = NewDirectory("GalacticMissionsTests");
            _clock = new FakeMissionClock();
        }

        [TearDown]
        public void TearDown() => DeleteDirectory(_dir);

        private static List<MissionDefinition> StandardMissions()
        {
            return new List<MissionDefinition>
            {
                Mission("d_kills", MissionCategory.Daily, MissionObjective.ZombiesDefeated, 50, 20, 300),
                Mission("d_energy", MissionCategory.Daily, MissionObjective.EnergyCollected, 100, 20),
                Mission("d_build", MissionCategory.Daily, MissionObjective.TowersBuilt, 3, 20),
                Mission("d_upgrade", MissionCategory.Daily, MissionObjective.TowersUpgraded, 2, 20),
                Mission("d_win", MissionCategory.Daily, MissionObjective.LevelsWon, 1, 20),
                Mission("d_boss", MissionCategory.Daily, MissionObjective.BossesDefeated, 1, 20),
                Mission("d_spec", MissionCategory.Daily, MissionObjective.DailyMissionsCompleted, 3, 20, 50),
                Mission("w_kills", MissionCategory.Weekly, MissionObjective.ZombiesDefeated, 200, 50),
                Mission("a_kills_1", MissionCategory.Achievement, MissionObjective.ZombiesDefeated, 20),
                Mission("a_kills_2", MissionCategory.Achievement, MissionObjective.ZombiesDefeated, 1000),
                Mission("c_l1_perfect", MissionCategory.Campaign, MissionObjective.LevelCleared, 1),
            };
        }

        private MissionService Create(PlayerProfileService profile, List<MissionDefinition> missions = null, List<MissionMilestone> milestones = null)
        {
            List<MissionDefinition> list = missions ?? StandardMissions();
            foreach (MissionDefinition d in list)
            {
                if (d.Id == "c_l1_perfect") { d.LevelId = "level_01"; d.Param = 100; }
                if (d.Id.StartsWith("a_kills")) { d.Group = "kills"; d.Tier = d.Target < 100 ? MissionTier.Bronze : MissionTier.Silver; }
            }

            return new MissionService(profile, Catalog(list, milestones), null, null, _clock);
        }

        private static MissionStatus Status(MissionService s, string id) => s.GetStatus(s.Catalog.Find(id));

        // 1, 9
        [Test]
        public void ZombieKills_AdvanceEveryMissionSharingTheObjective()
        {
            MissionService s = Create(CreateProfile(_dir));
            s.ApplyVictory(Victory("run1", kills: 12));
            Assert.AreEqual(12, Status(s, "d_kills").RawProgress);
            Assert.AreEqual(12, Status(s, "w_kills").RawProgress);
            Assert.AreEqual(12, Status(s, "a_kills_1").RawProgress, "achievement tiers read the lifetime counter");
        }

        // 2
        [Test]
        public void Tracker_RepeatedDeathCallbackInSameFrame_CountsOnce()
        {
            using (var tracker = new BattleMissionTracker(null, null, null, null, false))
            {
                Assert.IsTrue(tracker.RecordEnemyResolved(7, 100, EnemyRank.Normal, false, EnemyResolveReason.Defeated));
                Assert.IsFalse(tracker.RecordEnemyResolved(7, 100, EnemyRank.Normal, false, EnemyResolveReason.Defeated));
                Assert.IsTrue(tracker.RecordEnemyResolved(7, 220, EnemyRank.Normal, false, EnemyResolveReason.Captured), "a re-spawned pooled enemy counts again");
                Assert.IsFalse(tracker.RecordEnemyResolved(8, 230, EnemyRank.Normal, false, EnemyResolveReason.ReachedBase), "reaching the base is not a kill");
                Assert.IsFalse(tracker.RecordEnemyResolved(9, 230, EnemyRank.Normal, false, EnemyResolveReason.LevelEnded));
                Assert.AreEqual(2, tracker.ZombiesDefeated);
            }
        }

        // 3, 4, 5, 8
        [Test]
        public void Tracker_CountsEnergyBuildsUpgradesAndBosses()
        {
            using (var tracker = new BattleMissionTracker(null, null, null, null, false))
            {
                tracker.RecordEnergyCollected(5);
                tracker.RecordEnergyCollected(0);
                tracker.RecordEnergyCollected(7);
                tracker.RecordTowerBuilt();
                tracker.RecordTowerUpgraded();
                tracker.RecordTowerUpgraded();
                tracker.RecordEnemyResolved(1, 1, EnemyRank.MiniBoss, false, EnemyResolveReason.Defeated);
                tracker.RecordEnemyResolved(2, 1, EnemyRank.FinalBoss, true, EnemyResolveReason.Defeated);
                BattleMissionReport r = tracker.BuildReport("level_01", "run", true, 80);
                Assert.AreEqual(12, r.EnergyCollected);
                Assert.AreEqual(1, r.TowersBuilt);
                Assert.AreEqual(2, r.TowersUpgraded);
                Assert.AreEqual(1, r.MiniBossesDefeated);
                Assert.AreEqual(1, r.FinalBossesDefeated);
                Assert.AreEqual(2, r.BossesDefeated);
                Assert.AreEqual(2, r.ZombiesDefeated);
            }
        }

        // 6
        [Test]
        public void Victory_CommitsBattleObjectives()
        {
            MissionService s = Create(CreateProfile(_dir));
            s.ApplyVictory(Victory("run1", energy: 40, built: 3, upgraded: 1));
            Assert.AreEqual(1, Status(s, "d_win").RawProgress);
            Assert.AreEqual(40, Status(s, "d_energy").RawProgress);
            Assert.AreEqual(MissionState.ReadyToClaim, Status(s, "d_build").State);
            Assert.AreEqual(1, Status(s, "d_upgrade").RawProgress);
            Assert.AreEqual(MissionState.ReadyToClaim, Status(s, "d_boss").State);
        }

        // 7
        [Test]
        public void Defeat_CommitsNothingAndGrantsNothing()
        {
            PlayerProfileService profile = CreateProfile(_dir);
            MissionService s = Create(profile);
            int coins = profile.MetaCurrency;
            var defeat = new BattleMissionReport("level_01", "run1", false, 0, 99, 1, 1, 500, 9, 9, 600);
            Assert.AreEqual(0, s.ApplyVictory(defeat).Count);
            Assert.AreEqual(0, Status(s, "d_kills").RawProgress);
            Assert.AreEqual(coins, profile.MetaCurrency);
            Assert.IsFalse(profile.HasProcessedMissionRun("run1"), "a defeat does not burn the run id either");
        }

        [Test]
        public void SameRunReportedTwice_CountsOnce()
        {
            MissionService s = Create(CreateProfile(_dir));
            s.ApplyVictory(Victory("run1", kills: 10));
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("already counted"));
            Assert.AreEqual(0, s.ApplyVictory(Victory("run1", kills: 10)).Count);
            Assert.AreEqual(10, Status(s, "d_kills").RawProgress);
        }

        // 10, 11
        [Test]
        public void Progress_ReachesTargetAndClamps()
        {
            MissionService s = Create(CreateProfile(_dir));
            s.ApplyVictory(Victory("run1", kills: 80));
            MissionStatus st = Status(s, "d_kills");
            Assert.AreEqual(MissionState.ReadyToClaim, st.State);
            Assert.AreEqual(80, st.RawProgress);
            Assert.AreEqual(50, st.ShownProgress);
            Assert.AreEqual(1f, st.Progress01);
        }

        // 12, 15, 18
        [Test]
        public void CompletedAndClaimedState_SurviveRestart()
        {
            PlayerProfileService profile = CreateProfile(_dir);
            MissionService s = Create(profile);
            s.ApplyVictory(Victory("run1", kills: 60, energy: 200));
            Assert.AreEqual(MissionClaimResult.Success, s.TryClaim("d_kills", new List<GrantedObjectiveReward>()));

            PlayerProfileService reloaded = Reload(profile, _dir);
            MissionService again = Create(reloaded);
            Assert.AreEqual(MissionState.Claimed, Status(again, "d_kills").State);
            Assert.AreEqual(MissionState.ReadyToClaim, Status(again, "d_energy").State);
            Assert.IsTrue(reloaded.HasProcessedMissionRun("run1"));
        }

        // 13, 14
        [Test]
        public void Claim_PaysOnce()
        {
            PlayerProfileService profile = CreateProfile(_dir);
            MissionService s = Create(profile);
            s.ApplyVictory(Victory("run1", kills: 60));
            int before = profile.MetaCurrency;
            var granted = new List<GrantedObjectiveReward>();
            Assert.AreEqual(MissionClaimResult.Success, s.TryClaim("d_kills", granted));
            Assert.AreEqual(before + 300, profile.MetaCurrency);
            Assert.AreEqual(1, granted.Count);
            Assert.AreEqual(MissionClaimResult.AlreadyClaimed, s.TryClaim("d_kills", granted));
            Assert.AreEqual(before + 300, profile.MetaCurrency);
            Assert.AreEqual(MissionClaimResult.NotReady, s.TryClaim("w_kills", granted));
            Assert.AreEqual(MissionClaimResult.NotFound, s.TryClaim("nope", granted));
        }

        // 16
        [Test]
        public void DailyReset_HappensOnceAtTheBoundary()
        {
            MissionService s = Create(CreateProfile(_dir));
            s.ApplyVictory(Victory("run1", kills: 30));
            int period = s.CurrentDailyPeriod;

            _clock.UtcNow = _clock.UtcNow.AddHours(2); // same UTC day
            s.EnsureCurrent();
            Assert.AreEqual(30, Status(s, "d_kills").RawProgress);

            _clock.UtcNow = new DateTime(2026, 11, 21, 0, 0, 1, DateTimeKind.Utc);
            s.EnsureCurrent();
            Assert.AreEqual(period + 1, s.CurrentDailyPeriod);
            Assert.AreEqual(0, Status(s, "d_kills").RawProgress);
            s.ApplyVictory(Victory("run2", kills: 5));
            s.EnsureCurrent();
            Assert.AreEqual(5, Status(s, "d_kills").RawProgress, "no second reset in the same day");
        }

        // 17
        [Test]
        public void WeeklyReset_OnMonday_KeepsLifetimeProgress()
        {
            MissionService s = Create(CreateProfile(_dir));
            s.ApplyVictory(Victory("run1", kills: 30));
            _clock.UtcNow = new DateTime(2026, 11, 22, 23, 0, 0, DateTimeKind.Utc); // Sunday
            s.EnsureCurrent();
            Assert.AreEqual(30, Status(s, "w_kills").RawProgress);
            _clock.UtcNow = new DateTime(2026, 11, 23, 0, 30, 0, DateTimeKind.Utc); // Monday
            s.EnsureCurrent();
            Assert.AreEqual(0, Status(s, "w_kills").RawProgress);
            Assert.AreEqual(30, Status(s, "a_kills_2").RawProgress, "achievements never reset");
        }

        // 19
        [Test]
        public void ClockTurnedBack_DoesNotReopenADayOrRepay()
        {
            PlayerProfileService profile = CreateProfile(_dir);
            MissionService s = Create(profile);
            _clock.UtcNow = new DateTime(2026, 11, 21, 10, 0, 0, DateTimeKind.Utc);
            s.ApplyVictory(Victory("run1", kills: 60));
            Assert.AreEqual(MissionClaimResult.Success, s.TryClaim("d_kills", null));
            int period = s.CurrentDailyPeriod;

            _clock.UtcNow = new DateTime(2026, 11, 20, 10, 0, 0, DateTimeKind.Utc); // a day back
            s.EnsureCurrent();
            Assert.IsTrue(s.ClockRollbackDetected);
            Assert.AreEqual(period, s.CurrentDailyPeriod);
            Assert.AreEqual(MissionState.Claimed, Status(s, "d_kills").State);
            Assert.AreEqual(MissionClaimResult.AlreadyClaimed, s.TryClaim("d_kills", null));
        }

        // 20, 21
        [Test]
        public void CampaignAndAchievements_DoNotResetDaily()
        {
            PlayerProfileService profile = CreateProfile(_dir);
            MissionService s = Create(profile);
            profile.SetLevelCompleted(new LevelCompletedResult("level_01", 3, 100, 100));
            s.ApplyVictory(Victory("run1", kills: 25));
            Assert.AreEqual(MissionState.ReadyToClaim, Status(s, "c_l1_perfect").State);
            Assert.AreEqual(MissionState.ReadyToClaim, Status(s, "a_kills_1").State);
            _clock.UtcNow = _clock.UtcNow.AddDays(3);
            s.EnsureCurrent();
            Assert.AreEqual(MissionState.ReadyToClaim, Status(s, "c_l1_perfect").State);
            Assert.AreEqual(MissionState.ReadyToClaim, Status(s, "a_kills_1").State);
            Assert.AreEqual(25, Status(s, "a_kills_2").RawProgress);
        }

        [Test]
        public void AchievementGroup_ShowsLowestUnclaimedTier()
        {
            MissionService s = Create(CreateProfile(_dir));
            s.ApplyVictory(Victory("run1", kills: 25));
            var list = new List<MissionStatus>();
            s.GetMissions(MissionCategory.Achievement, list);
            Assert.AreEqual(1, list.Count, "one card per group");
            Assert.AreEqual("a_kills_1", list[0].Definition.Id);
            s.TryClaim("a_kills_1", null);
            s.GetMissions(MissionCategory.Achievement, list);
            Assert.AreEqual("a_kills_2", list[0].Definition.Id);
        }

        // 22
        [Test]
        public void InvalidDefinitions_AreSkipped()
        {
            var missions = new List<MissionDefinition>
            {
                Mission("ok", MissionCategory.Daily, MissionObjective.LevelsWon, 1),
                Mission("", MissionCategory.Daily, MissionObjective.LevelsWon, 1),
                Mission("zero", MissionCategory.Daily, MissionObjective.LevelsWon, 0),
                Mission("ok", MissionCategory.Weekly, MissionObjective.LevelsWon, 1),
                Mission("boss_no_level", MissionCategory.Campaign, MissionObjective.LevelBossDefeated, 1),
                null,
            };
            LogAssert.ignoreFailingMessages = true;
            MissionService s = new MissionService(CreateProfile(_dir), Catalog(missions), null, null, _clock);
            LogAssert.ignoreFailingMessages = false;
            var list = new List<MissionStatus>();
            s.GetMissions(MissionCategory.Daily, list);
            Assert.AreEqual(1, list.Count);
            s.GetMissions(MissionCategory.Weekly, list);
            Assert.AreEqual(0, list.Count, "duplicate id skipped");
            s.GetMissions(MissionCategory.Campaign, list);
            Assert.AreEqual(0, list.Count);
        }

        // 23
        [Test]
        public void UnknownRewardItem_IsRejectedAndNothingIsPaid()
        {
            PlayerProfileService profile = CreateProfile(_dir);
            MissionDefinition d = Mission("d_win", MissionCategory.Daily, MissionObjective.LevelsWon, 1);
            d.Rewards.Add(new ObjectiveRewardEntry { Kind = ObjectiveRewardKind.MetaItem, ItemId = "no_such_item", Amount = 3 });
            var items = ScriptableObject.CreateInstance<MetaItemCatalog>();
            var s = new MissionService(profile, Catalog(new List<MissionDefinition> { d }), null, items, _clock);
            s.ApplyVictory(Victory("run1"));
            int coins = profile.MetaCurrency;
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("unknown item id"));
            Assert.AreEqual(MissionClaimResult.InvalidReward, s.TryClaim("d_win", null));
            Assert.AreEqual(coins, profile.MetaCurrency);
            Assert.AreEqual(MissionState.ReadyToClaim, Status(s, "d_win").State, "still claimable once the data is fixed");
        }

        [Test]
        public void MissionSpecialist_CountsEachOtherDailyCompletionOnce()
        {
            MissionService s = Create(CreateProfile(_dir));
            s.ApplyVictory(Victory("run1", kills: 60, energy: 0, built: 3, upgraded: 0, bosses: 1));
            // completed: d_kills, d_build, d_win, d_boss = 4 >= 3
            Assert.AreEqual(4, Status(s, "d_spec").RawProgress);
            Assert.AreEqual(MissionState.ReadyToClaim, Status(s, "d_spec").State);
            s.ApplyVictory(Victory("run2", kills: 60, energy: 0, built: 3, upgraded: 0, bosses: 1));
            Assert.AreEqual(4, Status(s, "d_spec").RawProgress, "already-complete missions are not counted again");
        }

        [Test]
        public void Milestone_NeedsPointsAndPaysOnce()
        {
            PlayerProfileService profile = CreateProfile(_dir);
            var milestones = new List<MissionMilestone>
            {
                new MissionMilestone { Id = "m1", Category = MissionCategory.Daily, PointsRequired = 40, Rewards = new List<ObjectiveRewardEntry> { new ObjectiveRewardEntry { Kind = ObjectiveRewardKind.Gems, Amount = 2 } } },
            };
            MissionService s = Create(profile, null, milestones);
            Assert.AreEqual(MissionClaimResult.NotReady, s.TryClaimMilestone("m1", null));
            s.ApplyVictory(Victory("run1", kills: 60));
            s.TryClaim("d_kills", null);
            Assert.AreEqual(MissionClaimResult.NotReady, s.TryClaimMilestone("m1", null), "20 points so far");
            s.TryClaim("d_win", null);
            int gems = profile.Gems;
            Assert.AreEqual(MissionClaimResult.Success, s.TryClaimMilestone("m1", null));
            Assert.AreEqual(gems + 2, profile.Gems);
            Assert.AreEqual(MissionClaimResult.AlreadyClaimed, s.TryClaimMilestone("m1", null));
        }

        [Test]
        public void LifetimeCounters_AreBackfilledFromCareerStatisticsOnce()
        {
            PlayerProfileService profile = CreateProfile(_dir);
            for (int i = 0; i < 30; i++) profile.RegisterZombieKill(i == 0);
            MissionService s = Create(profile);
            s.EnsureCurrent();
            Assert.AreEqual(30, Status(s, "a_kills_2").RawProgress);
            Assert.AreEqual(0, Status(s, "d_kills").RawProgress, "daily missions start empty");
            var toasts = new List<MissionDefinition>();
            s.TakeUnannounced(toasts);
            Assert.AreEqual(0, toasts.Count, "the back-fill does not spam completion toasts");
            s.EnsureCurrent();
            Assert.AreEqual(30, Status(s, "a_kills_2").RawProgress, "seeded once");
        }

        [Test]
        public void CompletionsDuringALevel_AreAnnouncedOnceLater()
        {
            MissionService s = Create(CreateProfile(_dir));
            s.ApplyVictory(Victory("run1", kills: 60));
            var toasts = new List<MissionDefinition>();
            s.TakeUnannounced(toasts);
            Assert.IsTrue(toasts.Exists(d => d.Id == "d_kills"));
            s.TakeUnannounced(toasts);
            Assert.AreEqual(0, toasts.Count);
        }

        [Test]
        public void MetaAction_CountsImmediately()
        {
            var missions = new List<MissionDefinition> { Mission("w_research", MissionCategory.Weekly, MissionObjective.ResearchLevels, 2) };
            MissionService s = Create(CreateProfile(_dir), missions);
            s.RecordMetaAction(MissionObjective.ResearchLevels);
            s.RecordMetaAction(MissionObjective.ResearchLevels);
            Assert.AreEqual(MissionState.ReadyToClaim, Status(s, "w_research").State);
        }

        // 24
        [Test]
        public void MigrationV9ToV10_AddsEmptyRecordsAndKeepsCampaign()
        {
            var data = new PlayerProfileSaveData
            {
                SaveVersion = 9,
                ProfileId = "p",
                HighestUnlockedLevelId = "level_03",
                MetaCurrency = 1234,
                Missions = null,
                Leaderboard = null,
            };
            data.LevelProgress.Add(new LevelProgressSaveData { LevelId = "level_01", IsCompleted = true, BestRemainingHpPercent = 80, CompletionCount = 2 });

            (SaveMigrationPipeline.MigrationOutcome outcome, PlayerProfileSaveData result) = SaveMigrationPipeline.Migrate(data);

            Assert.AreEqual(SaveMigrationPipeline.MigrationOutcome.Migrated, outcome);
            Assert.AreEqual(SaveConstants.CurrentSaveVersion, result.SaveVersion);
            Assert.IsNotNull(result.Missions);
            Assert.IsNotNull(result.Missions.Claimed);
            Assert.IsFalse(result.Missions.LifetimeSeeded);
            Assert.IsNotNull(result.Leaderboard);
            Assert.IsNotNull(result.Leaderboard.TopRuns);
            Assert.AreEqual("level_03", result.HighestUnlockedLevelId);
            Assert.AreEqual(1234, result.MetaCurrency);
            Assert.AreEqual(1, result.LevelProgress.Count);
            Assert.IsTrue(SaveValidator.ValidateAndRepair(result));
        }

        [Test]
        public void Validator_RepairsCorruptMissionRecords()
        {
            var data = new PlayerProfileSaveData { ProfileId = "p" };
            data.Missions.DailyCounters = null;
            data.Missions.LifetimeCounters.Add(new MissionCounterSaveData { Key = "ZombiesDefeated", Value = -5 });
            data.Missions.LifetimeCounters.Add(new MissionCounterSaveData { Key = "ZombiesDefeated", Value = 40 });
            data.Missions.Claimed.Add("a:x");
            data.Missions.Claimed.Add("a:x");
            data.Missions.Claimed.Add(null);
            data.Leaderboard.Levels.Add(new LevelRecordSaveData { LevelId = "level_01", BestHpPercent = 300, Wins = 1, PerfectClears = 5 });
            Assert.IsTrue(SaveValidator.ValidateAndRepair(data));
            Assert.IsNotNull(data.Missions.DailyCounters);
            Assert.AreEqual(1, data.Missions.LifetimeCounters.Count);
            Assert.AreEqual(40, data.Missions.LifetimeCounters[0].Value);
            Assert.AreEqual(1, data.Missions.Claimed.Count);
            Assert.AreEqual(100, data.Leaderboard.Levels[0].BestHpPercent);
            Assert.AreEqual(1, data.Leaderboard.Levels[0].PerfectClears);
        }

        [Test]
        public void Schedule_PeriodsAreUtcAndWeekStartsMonday()
        {
            var schedule = new MissionSchedule { DailyResetHourUtc = 0, WeeklyResetDay = DayOfWeek.Monday };
            var sunday = new DateTime(2026, 11, 22, 23, 59, 0, DateTimeKind.Utc);
            var monday = new DateTime(2026, 11, 23, 0, 0, 0, DateTimeKind.Utc);
            Assert.AreEqual(schedule.DailyPeriodAt(sunday) + 1, schedule.DailyPeriodAt(monday));
            Assert.AreEqual(schedule.WeeklyPeriodAt(sunday) + 1, schedule.WeeklyPeriodAt(monday));
            Assert.AreEqual(monday, schedule.WeeklyPeriodEndUtc(schedule.WeeklyPeriodAt(sunday)));
            Assert.AreEqual(monday, schedule.DailyPeriodEndUtc(schedule.DailyPeriodAt(sunday)));
            // the same instant expressed in local time gives the same period (timezone change safe)
            Assert.AreEqual(schedule.DailyPeriodAt(sunday), schedule.DailyPeriodAt(sunday.ToLocalTime()));
        }
    }
}
