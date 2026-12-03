using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AlienDefense.Leaderboards;
using AlienDefense.Online.Authentication;
using AlienDefense.Online.Leaderboards;
using NUnit.Framework;

namespace AlienDefense.Tests.EditMode
{
    /// <summary>Galactic Season on the client: the season comes ONLY from the server (get_galactic_season, server clock),
    /// season pages read the season board, and a build where seasons are off never calls anything.</summary>
    public class SeasonClientTests
    {
        private sealed class Auth : IPlayerAuthenticationService
        {
            public PlayerAuthState State => PlayerAuthState.AuthenticatedAnonymous;
            public string PlayerId => "player-A-0001";
            public bool IsAuthorized { get; set; } = true;
            public string EnvironmentName => "development";
            public bool HasCachedSession => true;
            public bool IsAnonymous => true;
            public bool IsBusy => false;
            public AuthError LastError => default;
            public float SecondsUntilAutoRetry => -1f;
            public event Action<PlayerAuthState> StateChanged { add { } remove { } }
            public event Action<string> PlayerIdChanged { add { } remove { } }
            public Task InitializeAsync() => Task.CompletedTask;
            public Task<bool> SignInAnonymouslyAsync() => Task.FromResult(true);
            public Task<bool> RetryAsync() => Task.FromResult(true);
            public bool IsProviderAvailable(string providerKey) => false;
            public bool IsLinkedTo(string providerKey) => false;
            public Task<AccountLinkResult> LinkProviderAsync(string providerKey) => Task.FromResult(AccountLinkResult.ProviderUnavailable);
        }

        private sealed class Backend : ILeaderboardsBackend
        {
            public readonly List<string> Boards = new List<string>();

            public Task<RemoteScoresPage> GetScoresAsync(string boardId, int offset, int limit)
            {
                Boards.Add(boardId);
                var page = new RemoteScoresPage { Total = 1 };
                page.Entries.Add(new RemoteScoreEntry("player-B-0002", 0, 4200, DateTime.UtcNow, null, "Zorg#1234"));
                return Task.FromResult(page);
            }

            public Task<RemoteScoreEntry?> GetPlayerScoreAsync(string boardId)
            {
                Boards.Add(boardId);
                return Task.FromResult<RemoteScoreEntry?>(null);
            }

            public Task<IReadOnlyList<RemoteScoreEntry>> GetPlayerRangeAsync(string boardId, int rangeLimit) =>
                Task.FromResult<IReadOnlyList<RemoteScoreEntry>>(new List<RemoteScoreEntry>());
        }

        private sealed class Submitter : ITrustedScoreSubmitter
        {
            public GalacticSeasonAnswer Answer;
            public int SeasonCalls;
            public bool IsAvailable => true;
            public Task<SubmissionOutcome> SubmitAsync(ScoreSubmission submission) => Task.FromResult<SubmissionOutcome>(SubmissionStatus.Accepted);

            public Task<GalacticSeasonAnswer> GetSeasonAsync()
            {
                SeasonCalls++;
                return Task.FromResult(Answer);
            }
        }

        private static GalacticSeasonAnswer Ok(long serverNow) => new GalacticSeasonAnswer
        {
            status = "ok", seasonId = "S002", seasonNumber = 2, state = "active", startUtcMs = serverNow - 20L * 86400000,
            endUtcMs = serverNow + 8L * 86400000, graceEndUtcMs = serverNow + 8L * 86400000 + 6L * 3600000,
            serverNowMs = serverNow, boardId = "galactic_season_s002", score = 4250, previousSeasonId = "S001", previousScore = 1750,
            previousRank = 7,
            levels = new List<SeasonLevelBest> { new SeasonLevelBest { id = "level_01", best = 1750 } },
            history = new List<SeasonHistoryEntry> { new SeasonHistoryEntry { seasonId = "S001", seasonNumber = 1, score = 1750, rank = 7, finalized = true } },
        };

        [Test]
        public void SeasonAnswer_DeclaresEveryFieldTheScriptReturns()
        {
            // Same list as season.test.js "get_galactic_season answer shape is exactly what the client declares".
            foreach (string f in new[] { "status", "reason", "seasonId", "seasonNumber", "state", "startUtcMs", "endUtcMs", "graceEndUtcMs",
                         "serverNowMs", "boardId", "score", "levels", "previousSeasonId", "previousScore", "previousRank", "history", "rewardsEnabled" })
            {
                Assert.IsNotNull(typeof(GalacticSeasonAnswer).GetField(f), "GalacticSeasonAnswer." + f);
            }

            foreach (string f in new[] { "seasonId", "seasonNumber", "score", "rank", "finalized" })
            {
                Assert.IsNotNull(typeof(SeasonHistoryEntry).GetField(f), "SeasonHistoryEntry." + f);
            }
        }

        [Test]
        public void SeasonBoardId_OnlyPrefixPlusThreeDigits()
        {
            Assert.IsTrue(UgsLeaderboardAdapter.IsSeasonBoardId("galactic_season_s001", "galactic_season_"));
            Assert.IsTrue(UgsLeaderboardAdapter.IsSeasonBoardId("galactic_season_s120", "galactic_season_"));
            foreach (string bad in new[] { null, "", "galactic_campaign_alltime", "galactic_season", "galactic_season_s01", "galactic_season_s0011",
                         "galactic_season_x001", "galactic_season_s00a", "other_season_s001" })
            {
                Assert.IsFalse(UgsLeaderboardAdapter.IsSeasonBoardId(bad, "galactic_season_"), bad ?? "null");
            }
        }

        [Test]
        public void SeasonInfo_CarriesNumberGraceHistory_AndPhases()
        {
            var deviceNow = new DateTime(2026, 11, 23, 12, 0, 0, DateTimeKind.Utc);
            var adapter = new UgsLeaderboardAdapter(new Auth(), new Backend(), new Submitter { Answer = Ok(1795000000000L) }, "galactic_campaign_alltime",
                utcNow: () => deviceNow, seasonBoardId: "galactic_season_", seasonEnabled: true);
            SeasonInfo? got = null;
            adapter.FetchCurrentSeason(s => got = s);
            SeasonInfo s2 = got.Value;
            Assert.AreEqual(2, s2.SeasonNumber);
            Assert.AreEqual(7, s2.PreviousRank);
            Assert.AreEqual(1, s2.History.Count);
            Assert.AreEqual("S001", s2.History[0].SeasonId);
            Assert.AreEqual(s2.EndUtc.AddHours(6), s2.GraceEndUtc);
            Assert.AreEqual(SeasonPhase.Active, s2.PhaseAt(deviceNow));
            Assert.AreEqual(SeasonPhase.Closing, s2.PhaseAt(s2.EndUtc.AddHours(-2)));
            Assert.AreEqual(SeasonPhase.Finalizing, s2.PhaseAt(s2.EndUtc.AddHours(1)));
            Assert.AreEqual(SeasonPhase.Archived, s2.PhaseAt(s2.GraceEndUtc));
            Assert.AreEqual(SeasonPhase.Upcoming, s2.PhaseAt(s2.StartUtc.AddSeconds(-1)));
            adapter.Dispose();
        }

        [Test]
        public void TamperedOrUpcomingSeason_NeverRedirectsReads()
        {
            foreach (GalacticSeasonAnswer a in new[]
                     {
                         Mutate(Ok(1795000000000L), x => x.boardId = "galactic_campaign_alltime"),
                         Mutate(Ok(1795000000000L), x => x.state = "upcoming"),
                     })
            {
                var backend = new Backend();
                var adapter = new UgsLeaderboardAdapter(new Auth(), backend, new Submitter { Answer = a }, "galactic_campaign_alltime",
                    seasonBoardId: "galactic_season_", seasonEnabled: true, minRefreshSeconds: 0f);
                SeasonInfo? got = null;
                adapter.FetchCurrentSeason(s => got = s);
                LeaderboardPage page = null;
                adapter.FetchPage(new LeaderboardQuery(LeaderboardCategory.Seasonal, null, 0, 10), p => page = p);
                Assert.IsFalse(got.HasValue);
                Assert.AreEqual(LeaderboardPageStatus.Unsupported, page.Status);
                Assert.AreEqual(0, backend.Boards.Count, "no board is read when the server names none valid");
                adapter.Dispose();
            }
        }

        [Test]
        public void FriendsFilter_OnlyTwoPublicKeys_AndSeparateCache()
        {
            var season = new LeaderboardQuery(LeaderboardCategory.Friends, AlienDefense.Online.Friends.FriendsLeaderboardProvider.SeasonFilter, 0, 50);
            var allTime = new LeaderboardQuery(LeaderboardCategory.Friends, null, 0, 50);
            var forged = new LeaderboardQuery(LeaderboardCategory.Friends, "galactic_season_s001", 0, 50);
            Assert.AreEqual("season", AlienDefense.Online.Friends.FriendsLeaderboardProvider.BoardKeyFor(season, "alltime"));
            Assert.AreEqual("alltime", AlienDefense.Online.Friends.FriendsLeaderboardProvider.BoardKeyFor(allTime, "alltime"));
            Assert.AreEqual("alltime", AlienDefense.Online.Friends.FriendsLeaderboardProvider.BoardKeyFor(forged, "alltime"), "no raw board id leaves the client");
            Assert.AreNotEqual(season.CacheKey, allTime.CacheKey, "All-Time and Season pages never share a cache slot");
        }

        private static GalacticSeasonAnswer Mutate(GalacticSeasonAnswer a, Action<GalacticSeasonAnswer> change)
        {
            change(a);
            return a;
        }

        [Test]
        public void Season_ComesFromTheServer_AndIsRebasedOnTheServerClock()
        {
            var deviceNow = new DateTime(2026, 11, 23, 12, 0, 0, DateTimeKind.Utc);
            var submitter = new Submitter { Answer = Ok(1795000000000L) }; // server clock differs from the device
            var adapter = new UgsLeaderboardAdapter(new Auth(), new Backend(), submitter, "galactic_campaign_alltime", utcNow: () => deviceNow,
                submissionEnvironment: "development", seasonBoardId: "galactic_season_", seasonEnabled: true);
            SeasonInfo? got = null;
            adapter.FetchCurrentSeason(s => got = s);
            Assert.IsTrue(got.HasValue);
            Assert.AreEqual("S002", got.Value.SeasonId);
            Assert.AreEqual(deviceNow.AddDays(8), got.Value.EndUtc, "8 days left by the SERVER clock, whatever the device clock says");
            Assert.AreEqual(4250, got.Value.Score);
            Assert.AreEqual(1750, got.Value.PreviousScore);
            Assert.IsFalse(got.Value.RewardsEnabled);
            Assert.IsTrue(got.Value.IsActiveAt(deviceNow));
            adapter.Dispose();
        }

        [Test]
        public void SeasonOff_OrDisabledAnswer_MeansNoSeason_AndNoCall()
        {
            var submitter = new Submitter { Answer = Ok(1795000000000L) };
            var off = new UgsLeaderboardAdapter(new Auth(), new Backend(), submitter, "galactic_campaign_alltime", seasonBoardId: "galactic_season_", seasonEnabled: false);
            SeasonInfo? got = new SeasonInfo("x", DateTime.MinValue, DateTime.MaxValue, 0);
            off.FetchCurrentSeason(s => got = s);
            Assert.IsFalse(got.HasValue);
            Assert.AreEqual(0, submitter.SeasonCalls, "production builds (season off) never call the season endpoint");
            Assert.IsFalse(off.HasSeasonBoard);

            submitter.Answer = new GalacticSeasonAnswer { status = "disabled" };
            var on = new UgsLeaderboardAdapter(new Auth(), new Backend(), submitter, "galactic_campaign_alltime", seasonBoardId: "galactic_season_", seasonEnabled: true);
            on.FetchCurrentSeason(s => got = s);
            Assert.IsFalse(got.HasValue, "server says disabled -> no season, no countdown");
            off.Dispose();
            on.Dispose();
        }

        [Test]
        public void SeasonalPages_ReadTheSeasonBoard_GlobalStaysOnAllTime()
        {
            var backend = new Backend();
            var adapter = new UgsLeaderboardAdapter(new Auth(), backend, new Submitter { Answer = Ok(1795000000000L) }, "galactic_campaign_alltime",
                seasonBoardId: "galactic_season_", seasonEnabled: true, minRefreshSeconds: 0f);
            LeaderboardPage season = null, global = null;
            adapter.FetchPage(new LeaderboardQuery(LeaderboardCategory.Seasonal, null, 0, 10), p => season = p);
            adapter.FetchPage(new LeaderboardQuery(LeaderboardCategory.Global, null, 0, 10), p => global = p);
            Assert.AreEqual(LeaderboardPageStatus.Ok, season.Status);
            Assert.AreEqual(LeaderboardPageStatus.Ok, global.Status);
            CollectionAssert.Contains(backend.Boards, "galactic_season_s002", "the board the SERVER named for the current season");
            CollectionAssert.Contains(backend.Boards, "galactic_campaign_alltime");
            Assert.AreEqual("Zorg", season.Entries[0].DisplayName, "public Player Name, filtered");
            adapter.Dispose();
        }

        [Test]
        public void SeasonalPages_WhenSeasonsAreOff_AreUnsupported()
        {
            var backend = new Backend();
            var adapter = new UgsLeaderboardAdapter(new Auth(), backend, new Submitter(), "galactic_campaign_alltime");
            LeaderboardPage page = null;
            adapter.FetchPage(new LeaderboardQuery(LeaderboardCategory.Seasonal, null, 0, 10), p => page = p);
            Assert.AreEqual(LeaderboardPageStatus.Unsupported, page.Status);
            Assert.AreEqual(0, backend.Boards.Count);
            adapter.Dispose();
        }
    }
}
