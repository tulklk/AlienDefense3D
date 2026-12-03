using System;
using System.Collections.Generic;
using AlienDefense.Leaderboards;
using AlienDefense.Meta;
using AlienDefense.Missions;
using AlienDefense.Save;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using static AlienDefense.Tests.EditMode.GalacticTestUtil;

namespace AlienDefense.Tests.EditMode
{
    public class GalacticLeaderboardTests
    {
        /// <summary>Test double for an online backend: answers immediately, never, or with a chosen status.</summary>
        private sealed class FakeRemote : ILeaderboardRemoteAdapter
        {
            public bool Configured = true;
            public bool Respond = true;
            public LeaderboardPageStatus Status = LeaderboardPageStatus.Ok;
            public int FetchCount;
            public Action<LeaderboardPage> Pending;

            public bool IsConfigured => Configured;

            public bool CanSubmitScores => Configured;

            public void FetchPage(LeaderboardQuery query, Action<LeaderboardPage> onDone)
            {
                FetchCount++;
                var page = new LeaderboardPage { Status = Status, Source = LeaderboardDataSource.Online, Query = query };
                if (Status == LeaderboardPageStatus.Ok)
                {
                    page.Entries.Add(new LeaderboardEntry { Rank = 1, PublicId = "a", DisplayName = "A", Score = 900 });
                    page.TotalCount = 1;
                }

                if (Respond) onDone(page);
                else Pending = onDone;
            }

            public void Submit(ScoreSubmission submission, Action<SubmissionOutcome> onDone) => onDone(SubmissionStatus.Accepted);

            public SubmissionOutcome? LastSubmissionOutcome => null;

            public void FetchSeasonResult(Action<VerifiedSeasonResult?> onDone) => onDone(null);

            public SeasonInfo? Season;
            public bool AckVisibility = true;
            public int VisibilityCalls;

            public void FetchCurrentSeason(Action<SeasonInfo?> onDone) => onDone(Season);

            public void SetVisibility(bool isPublic, Action<bool> onDone)
            {
                VisibilityCalls++;
                onDone(AckVisibility);
            }
        }

        private string _dir;

        [SetUp]
        public void SetUp() => _dir = NewDirectory("GalacticLeaderboardTests");

        [TearDown]
        public void TearDown() => DeleteDirectory(_dir);

        private LeaderboardService Create(PlayerProfileService profile, ILeaderboardRemoteAdapter remote = null)
        {
            return new LeaderboardService(profile, LeaderboardConfig(), LevelCatalog("level_01", "level_02", "level_05"), remote);
        }

        private static LeaderboardEntry E(string id, int score, int level = 1, int perfect = 0, long ticks = 0) =>
            new LeaderboardEntry { PublicId = id, Score = score, HighestLevelCleared = level, PerfectClears = perfect, AchievedUtcTicks = ticks };

        // 1
        [Test]
        public void RunScore_IsIntegerFormula()
        {
            LeaderboardConfig c = LeaderboardConfig();
            Assert.AreEqual(1000 + 75 * 10, LeaderboardScoring.RunScore(c, "level_01", 75));
            Assert.AreEqual(1000 + 1000 + 500, LeaderboardScoring.RunScore(c, "level_01", 100), "perfect bonus");
            Assert.AreEqual(1000 + 1000 + 500, LeaderboardScoring.RunScore(c, "level_01", 140), "HP clamped");
            Assert.AreEqual(0, LeaderboardScoring.RunScore(c, "level_99", 100), "unknown level scores nothing");
            Assert.AreEqual(4000, LeaderboardScoring.CampaignScore(new[] { 1500, 2500 }));
        }

        // 2, 3, 15
        [Test]
        public void Sorting_IsStrictAndIndependentOfInputOrder()
        {
            var a = new List<LeaderboardEntry> { E("b", 500, 2), E("a", 500, 2), E("c", 900), E("d", 500, 3), E("e", 500, 2, 1), E("f", 500, 2, 0, 5) };
            var b = new List<LeaderboardEntry>(a);
            b.Reverse();
            LeaderboardScoring.SortAndRank(a, LeaderboardScoring.ComparePlayers);
            LeaderboardScoring.SortAndRank(b, LeaderboardScoring.ComparePlayers);
            string order = string.Join(",", a.ConvertAll(x => x.PublicId));
            Assert.AreEqual("c,d,e,a,b,f", order, "score, level, perfect, earlier, id");
            Assert.AreEqual(order, string.Join(",", b.ConvertAll(x => x.PublicId)));
            for (int i = 0; i < a.Count; i++) Assert.AreEqual(i + 1, a[i].Rank);
        }

        // 4
        [Test]
        public void FindPlayer_ReturnsCurrentPlayersRow()
        {
            var list = new List<LeaderboardEntry> { E("x", 1), E("me", 2), E("y", 3) };
            list[1].IsCurrentPlayer = true;
            LeaderboardScoring.SortAndRank(list, LeaderboardScoring.ComparePlayers);
            int index = LeaderboardScoring.FindPlayer(list);
            Assert.AreEqual("me", list[index].PublicId);
            Assert.AreEqual(2, list[index].Rank);
        }

        // 5
        [Test]
        public void EmptyProfile_GivesEmptyPersonalBoards()
        {
            LeaderboardService s = Create(CreateProfile(_dir));
            Assert.AreEqual(LeaderboardPageStatus.Empty, s.BuildCampaignPage(new LeaderboardQuery(LeaderboardCategory.Campaign, null, 0, 50)).Status);
            Assert.AreEqual(LeaderboardPageStatus.Empty, s.BuildLevelPage(new LeaderboardQuery(LeaderboardCategory.LevelRecords, "level_01", 0, 50)).Status);
        }

        // 6, 13
        [Test]
        public void PersonalRecords_KeepTheBestAndCountWins()
        {
            LeaderboardService s = Create(CreateProfile(_dir));
            Assert.AreEqual(RunValidation.Valid, s.RecordVictory(Victory("r1", "level_01", hp: 60)));
            Assert.AreEqual(RunValidation.Valid, s.RecordVictory(Victory("r2", "level_01", hp: 90)));
            Assert.AreEqual(RunValidation.Valid, s.RecordVictory(Victory("r3", "level_01", hp: 40)));
            Assert.AreEqual(RunValidation.Valid, s.RecordVictory(Victory("r4", "level_02", hp: 100)));
            LeaderboardPage campaign = s.BuildCampaignPage(new LeaderboardQuery(LeaderboardCategory.Campaign, null, 0, 50));
            Assert.AreEqual(2, campaign.Entries.Count);
            Assert.AreEqual("level_02", campaign.Entries[0].LevelId, "highest score first");
            LeaderboardEntry l1 = campaign.Entries[1];
            Assert.AreEqual(1900, l1.Score, "best of the three runs");
            Assert.AreEqual(3, l1.Wins);
            Assert.AreEqual(1900 + 2900, campaign.PlayerEntry.Score);
            Assert.AreEqual(0, campaign.PlayerEntry.Rank, "offline = not ranked against anyone");
        }

        // 7
        [Test]
        public void LevelRecords_Paginate()
        {
            LeaderboardService s = Create(CreateProfile(_dir));
            for (int i = 0; i < 8; i++) s.RecordVictory(Victory("r" + i, "level_01", hp: 10 * i));
            LeaderboardPage page = s.BuildLevelPage(new LeaderboardQuery(LeaderboardCategory.LevelRecords, "level_01", 3, 2));
            Assert.AreEqual(2, page.Entries.Count);
            Assert.AreEqual(4, page.Entries[0].Rank);
            Assert.AreEqual(8, page.TotalCount);
            Assert.IsTrue(page.HasMore);
            Assert.AreEqual(1700, page.PlayerEntry.Score, "player's best is reported even outside the page");
        }

        // 8
        [Test]
        public void DuplicateRun_IsRecordedOnce()
        {
            PlayerProfileService profile = CreateProfile(_dir);
            LeaderboardService s = Create(profile);
            Assert.AreEqual(RunValidation.Valid, s.RecordVictory(Victory("r1", "level_01", hp: 50)));
            Assert.AreEqual(RunValidation.Duplicate, s.RecordVictory(Victory("r1", "level_01", hp: 50)));
            Assert.AreEqual(1, profile.GetLevelRecord("level_01").Wins);
        }

        // 14
        [Test]
        public void ImplausibleRuns_AreRejected()
        {
            LeaderboardService s = Create(CreateProfile(_dir));
            LogAssert.ignoreFailingMessages = true;
            Assert.AreEqual(RunValidation.TooFast, s.RecordVictory(Victory("r1", "level_05", hp: 100, seconds: 30)));
            Assert.AreEqual(RunValidation.UnknownLevel, s.RecordVictory(Victory("r2", "level_99")));
            Assert.AreEqual(RunValidation.NotAVictory, s.RecordVictory(new BattleMissionReport("level_01", "r3", false, 0, 0, 0, 0, 0, 0, 0, 600)));
            Assert.AreEqual(RunValidation.MissingRunId, s.RecordVictory(Victory("", "level_01")));
            LogAssert.ignoreFailingMessages = false;
            Assert.AreEqual(LeaderboardPageStatus.Empty, s.BuildCampaignPage(new LeaderboardQuery(LeaderboardCategory.Campaign, null, 0, 50)).Status);
        }

        // 12
        [Test]
        public void NoBackend_GlobalBoardIsNotConnected_AndNothingIsFaked()
        {
            LeaderboardService s = Create(CreateProfile(_dir));
            LeaderboardPage page = null;
            s.Request(new LeaderboardQuery(LeaderboardCategory.Global, null, 0, 50), false, p => page = p);
            Assert.AreEqual(LeaderboardPageStatus.NotConnected, page.Status);
            Assert.AreEqual(0, page.Entries.Count);
            Assert.IsFalse(s.IsOnline);
            s.Request(new LeaderboardQuery(LeaderboardCategory.Friends, null, 0, 50), false, p => page = p);
            Assert.AreEqual(LeaderboardPageStatus.Unsupported, page.Status);
        }

        // 9
        [Test]
        public void NetworkError_IsReported()
        {
            var remote = new FakeRemote { Status = LeaderboardPageStatus.NetworkError };
            LeaderboardService s = Create(CreateProfile(_dir), remote);
            LeaderboardPage page = null;
            s.Request(new LeaderboardQuery(LeaderboardCategory.Global, null, 0, 50), false, p => page = p);
            Assert.AreEqual(LeaderboardPageStatus.NetworkError, page.Status);
        }

        // 10
        [Test]
        public void SlowServer_TimesOut_AndTheLateAnswerIsDropped()
        {
            var remote = new FakeRemote { Respond = false };
            LeaderboardService s = Create(CreateProfile(_dir), remote);
            var pages = new List<LeaderboardPage>();
            s.Request(new LeaderboardQuery(LeaderboardCategory.Global, null, 0, 50), false, pages.Add);
            s.Tick(5f);
            Assert.AreEqual(0, pages.Count);
            s.Tick(6f);
            Assert.AreEqual(1, pages.Count);
            Assert.AreEqual(LeaderboardPageStatus.Timeout, pages[0].Status);
            remote.Pending(new LeaderboardPage { Status = LeaderboardPageStatus.Ok });
            Assert.AreEqual(1, pages.Count, "late answer ignored");
        }

        // 11
        [Test]
        public void RepeatedRefresh_UsesTheCacheWithinTheCooldown()
        {
            var remote = new FakeRemote();
            LeaderboardService s = Create(CreateProfile(_dir), remote);
            var q = new LeaderboardQuery(LeaderboardCategory.Global, null, 0, 50);
            LeaderboardPage page = null;
            s.Request(q, false, p => page = p);
            s.Request(q, false, p => page = p);
            s.Tick(1f);
            s.Request(q, false, p => page = p);
            Assert.AreEqual(1, remote.FetchCount);
            Assert.AreEqual(1, page.Entries.Count);
            s.Tick(20f);
            s.Request(q, false, p => page = p);
            Assert.AreEqual(2, remote.FetchCount, "refetched after the cooldown");
            s.Request(q, true, p => page = p);
            Assert.AreEqual(3, remote.FetchCount, "forced refresh bypasses the cache");
        }

        // 16
        [Test]
        public void SeasonReward_OnlyForVerifiedClosedSeason_AndOnlyOnce()
        {
            PlayerProfileService profile = CreateProfile(_dir);
            LeaderboardService s = Create(profile);
            int gems = profile.Gems;
            Assert.AreEqual(SeasonRewardClaimResult.NotVerified, s.TryClaimSeasonReward(new VerifiedSeasonResult("s1", 1, true, false), null, null));
            Assert.AreEqual(SeasonRewardClaimResult.SeasonNotClosed, s.TryClaimSeasonReward(new VerifiedSeasonResult("s1", 1, false, true), null, null));
            Assert.AreEqual(SeasonRewardClaimResult.NoRewardForRank, s.TryClaimSeasonReward(new VerifiedSeasonResult("s1", 7, true, true), null, null));
            var granted = new List<GrantedObjectiveReward>();
            Assert.AreEqual(SeasonRewardClaimResult.Success, s.TryClaimSeasonReward(new VerifiedSeasonResult("s1", 1, true, true), null, granted));
            Assert.AreEqual(gems + 300, profile.Gems);
            Assert.AreEqual(SeasonRewardClaimResult.AlreadyClaimed, s.TryClaimSeasonReward(new VerifiedSeasonResult("s1", 1, true, true), null, granted));
            Assert.AreEqual(gems + 300, profile.Gems);
        }

        [Test]
        public void EarlierCampaignProgress_IsBackfilledOnce()
        {
            PlayerProfileService profile = CreateProfile(_dir);
            profile.SetLevelCompleted(new LevelCompletedResult("level_01", 3, 100, 100));
            profile.SetLevelCompleted(new LevelCompletedResult("level_01", 2, 60, 60));
            LeaderboardService s = Create(profile);
            LeaderboardPage page = s.BuildCampaignPage(new LeaderboardQuery(LeaderboardCategory.Campaign, null, 0, 50));
            Assert.AreEqual(1, page.Entries.Count);
            Assert.AreEqual(2500, page.Entries[0].Score, "scored from the best saved HP");
            Assert.AreEqual(2, page.Entries[0].Wins);
            LeaderboardPage runs = s.BuildLevelPage(new LeaderboardQuery(LeaderboardCategory.LevelRecords, "level_01", 0, 50));
            Assert.IsTrue(LeaderboardService.IsLegacyRun(runs.Entries[0]));
            s.RecordVictory(Victory("r1", "level_01", hp: 50));
            Assert.AreEqual(3, profile.GetLevelRecord("level_01").Wins);
            Assert.AreEqual(2500, profile.GetLevelRecord("level_01").BestScore, "a worse new run never lowers the best");
            Assert.AreEqual(0, profile.PendingLeaderboardSubmissionCount, "offline: nothing queued for a server");
        }
    }
}
