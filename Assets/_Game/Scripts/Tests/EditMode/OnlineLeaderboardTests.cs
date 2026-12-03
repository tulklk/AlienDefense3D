using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using AlienDefense.Leaderboards;
using AlienDefense.Online.Authentication;
using AlienDefense.Online.Leaderboards;
using AlienDefense.Save;
using NUnit.Framework;
using Unity.Services.Leaderboards.Exceptions;
using UnityEngine;
using UnityEngine.TestTools;
using static AlienDefense.Tests.EditMode.GalacticTestUtil;

namespace AlienDefense.Tests.EditMode
{
    /// <summary>Online Galactic board (UgsLeaderboardAdapter + LeaderboardService) against fakes - no network.</summary>
    public class OnlineLeaderboardTests
    {
        private const string Board = "galactic_campaign_alltime";
        private const string Me = "PlayerIdMe0000000000000ABCD";

        private sealed class FakeAuth : IPlayerAuthenticationService
        {
            public PlayerAuthState State { get; set; } = PlayerAuthState.AuthenticatedAnonymous;
            public string PlayerId { get; set; } = Me;
            public bool IsAuthorized { get; set; } = true;
            public string EnvironmentName { get; set; } = "development";
            public bool HasCachedSession => true;
            public bool IsAnonymous => true;
            public bool IsBusy { get; set; }
            public AuthError LastError => default;
            public float SecondsUntilAutoRetry => 0f;
            public int SignInCalls;
            public event Action<PlayerAuthState> StateChanged;
            public event Action<string> PlayerIdChanged;

            public void ChangePlayer(string id)
            {
                PlayerId = id;
                PlayerIdChanged?.Invoke(id);
            }

            public void SetOffline()
            {
                IsAuthorized = false;
                State = PlayerAuthState.Offline;
                StateChanged?.Invoke(State);
            }

            public Task InitializeAsync() => Task.CompletedTask;

            public Task<bool> SignInAnonymouslyAsync()
            {
                SignInCalls++;
                return Task.FromResult(true);
            }

            public Task<bool> RetryAsync() => SignInAnonymouslyAsync();
            public bool IsProviderAvailable(string providerKey) => false;
            public bool IsLinkedTo(string providerKey) => false;
            public Task<AccountLinkResult> LinkProviderAsync(string providerKey) => Task.FromResult(AccountLinkResult.ProviderUnavailable);
        }

        private sealed class FakeBackend : ILeaderboardsBackend
        {
            public readonly List<RemoteScoreEntry> Board = new List<RemoteScoreEntry>();
            public RemoteScoreEntry? Mine;
            public readonly List<RemoteScoreEntry> Range = new List<RemoteScoreEntry>();
            public LeaderboardBackendException Error;
            public TaskCompletionSource<bool> Gate;
            public int ScoresCalls, MineCalls, RangeCalls;
            public bool OneBased;

            public async Task<RemoteScoresPage> GetScoresAsync(string boardId, int offset, int limit)
            {
                ScoresCalls++;
                if (Gate != null) await Gate.Task;
                if (Error != null) throw Error;
                var page = new RemoteScoresPage { Offset = offset, Total = Board.Count };
                for (int i = offset; i < Board.Count && i < offset + limit; i++) page.Entries.Add(Board[i]);
                return page;
            }

            public Task<RemoteScoreEntry?> GetPlayerScoreAsync(string boardId)
            {
                MineCalls++;
                return Task.FromResult(Mine);
            }

            public Task<IReadOnlyList<RemoteScoreEntry>> GetPlayerRangeAsync(string boardId, int rangeLimit)
            {
                RangeCalls++;
                return Task.FromResult((IReadOnlyList<RemoteScoreEntry>)Range);
            }

            /// <summary>n players, 0-based ranks (Unity convention) unless OneBased; scores descending.</summary>
            public void Fill(int n, string meAt = null, int meIndex = -1)
            {
                Board.Clear();
                for (int i = 0; i < n; i++)
                {
                    string id = i == meIndex ? meAt : "Other" + i.ToString("0000") + "zz" + i;
                    Board.Add(new RemoteScoreEntry(id, i + (OneBased ? 1 : 0), 100000 - i * 10, new DateTime(2026, 11, 20, 0, 0, 0, DateTimeKind.Utc)));
                }

                if (meIndex >= 0) Mine = Board[meIndex];
            }
        }

        private sealed class FakeSubmitter : ITrustedScoreSubmitter
        {
            public bool IsAvailable { get; set; } = true;
            public SubmissionOutcome Answer = SubmissionStatus.Accepted;
            public int Calls;

            public Task<SubmissionOutcome> SubmitAsync(ScoreSubmission submission)
            {
                Calls++;
                return Task.FromResult(Answer);
            }
        }

        private SynchronizationContext _context;
        private string _dir;
        private DateTime _now;
        private FakeAuth _auth;
        private FakeBackend _backend;

        [SetUp]
        public void SetUp()
        {
            _context = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null); // continuations run inline (no Unity frame pump in EditMode)
            _dir = NewDirectory("OnlineLeaderboardTests");
            _now = new DateTime(2026, 11, 21, 12, 0, 0, DateTimeKind.Utc);
            _auth = new FakeAuth();
            _backend = new FakeBackend();
        }

        [TearDown]
        public void TearDown()
        {
            SynchronizationContext.SetSynchronizationContext(_context);
            DeleteDirectory(_dir);
        }

        private UgsLeaderboardAdapter Adapter(ITrustedScoreSubmitter submitter = null) =>
            new UgsLeaderboardAdapter(_auth, _backend, submitter, Board, 100, 5f, () => _now);

        private static LeaderboardQuery Q(int offset = 0, int count = 50) => new LeaderboardQuery(LeaderboardCategory.Global, null, offset, count);

        private static LeaderboardPage Fetch(ILeaderboardRemoteAdapter adapter, LeaderboardQuery query)
        {
            LeaderboardPage result = null;
            adapter.FetchPage(query, p => result = p);
            return result;
        }

        private LeaderboardService Service(ILeaderboardRemoteAdapter remote, PlayerProfileService profile = null, bool approved = false)
        {
            LeaderboardConfig config = LeaderboardConfig();
            config.EditorSetFormulaApproved(approved);

            return new LeaderboardService(profile ?? CreateProfile(_dir), config, LevelCatalog("level_01", "level_02", "level_05"), remote,
                onlinePlayerId: () => _auth.IsAuthorized ? _auth.PlayerId : null);
        }

        // 1
        [Test]
        public void AuthNotReady_NothingRequested()
        {
            _auth.IsAuthorized = false;
            _auth.State = PlayerAuthState.SigningIn;
            LeaderboardPage page = Fetch(Adapter(), Q());
            Assert.AreEqual(LeaderboardPageStatus.NotSignedIn, page.Status);
            Assert.AreEqual(0, _backend.ScoresCalls + _backend.MineCalls, "no network call before sign-in");
            Assert.AreEqual(0, _auth.SignInCalls, "the board never signs in by itself");
        }

        // 2
        [Test]
        public void AuthReady_RealEntries_OneBasedRanks_AliasOnly()
        {
            _backend.Fill(3, Me, 1);
            LeaderboardPage page = Fetch(Adapter(), Q());
            Assert.AreEqual(LeaderboardPageStatus.Ok, page.Status);
            Assert.AreEqual(3, page.Entries.Count);
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, page.Entries.ConvertAll(e => e.Rank));
            Assert.IsTrue(page.Entries[1].IsCurrentPlayer);
            Assert.AreEqual("Commander-ABCD", page.Entries[1].DisplayName);
            foreach (LeaderboardEntry e in page.Entries)
            {
                StringAssert.StartsWith("Commander-", e.DisplayName);
                Assert.LessOrEqual(e.PublicId.Length, 4, "the full player id never reaches the UI model");
            }

            Assert.AreEqual(2, page.PlayerEntry.Rank);
            Assert.AreEqual(0, _auth.SignInCalls);
        }

        [Test]
        public void RankBase_DetectedWhenBackendIsOneBased()
        {
            _backend.OneBased = true;
            _backend.Fill(2);
            LeaderboardPage page = Fetch(Adapter(), Q());
            CollectionAssert.AreEqual(new[] { 1, 2 }, page.Entries.ConvertAll(e => e.Rank));
        }

        // 3, 6
        [Test]
        public void EmptyBoard_IsEmptyAndPlayerUnranked()
        {
            LeaderboardPage page = Fetch(Adapter(), Q());
            Assert.AreEqual(LeaderboardPageStatus.Empty, page.Status);
            Assert.IsNull(page.PlayerEntry, "UNRANKED");
            Assert.AreEqual(0, _backend.RangeCalls);
        }

        // 4
        [Test]
        public void Top100_PagesStopAtTheDisplayLimit()
        {
            _backend.Fill(250);
            UgsLeaderboardAdapter adapter = Adapter();
            LeaderboardPage first = Fetch(adapter, Q(0));
            Assert.AreEqual(50, first.Entries.Count);
            Assert.IsTrue(first.HasMore);
            LeaderboardPage second = Fetch(adapter, Q(50));
            Assert.AreEqual(50, second.Entries.Count);
            Assert.AreEqual(100, second.Entries[49].Rank);
            Assert.IsFalse(second.HasMore, "Top 100 only");
            int calls = _backend.ScoresCalls;
            LeaderboardPage beyond = Fetch(adapter, Q(100));
            Assert.AreEqual(0, beyond.Entries.Count);
            Assert.AreEqual(calls, _backend.ScoresCalls, "nothing past the top 100 is requested");
        }

        // 5
        [Test]
        public void CurrentPlayer_RankedInsideTop_NoRangeCall()
        {
            _backend.Fill(10, Me, 4);
            LeaderboardPage page = Fetch(Adapter(), Q());
            Assert.AreEqual(5, page.PlayerEntry.Rank);
            Assert.IsTrue(page.PlayerEntry.IsCurrentPlayer);
            Assert.AreEqual(0, page.AroundPlayer.Count);
            Assert.AreEqual(0, _backend.RangeCalls);
        }

        [Test]
        public void CurrentPlayer_OutsideTop_GetsNeighbours()
        {
            _backend.Fill(200, Me, 149);
            for (int i = 147; i <= 151; i++) _backend.Range.Add(_backend.Board[i]);
            LeaderboardPage page = Fetch(Adapter(), Q());
            Assert.AreEqual(150, page.PlayerEntry.Rank);
            Assert.AreEqual(5, page.AroundPlayer.Count);
            Assert.IsTrue(page.AroundPlayer[2].IsCurrentPlayer);
            Assert.AreEqual(1, _backend.RangeCalls);
        }

        // 7
        [Test]
        public void PlayerIdChanged_DropsOldAnswer_AndClearsCache()
        {
            _backend.Fill(3, Me, 0);
            UgsLeaderboardAdapter adapter = Adapter();
            Assert.AreEqual(LeaderboardPageStatus.Ok, Fetch(adapter, Q()).Status);
            Assert.IsTrue(adapter.TryGetCachedPage(Q(), out _));

            _backend.Gate = new TaskCompletionSource<bool>();
            _now = _now.AddSeconds(30);
            LeaderboardPage late = null;
            adapter.FetchPage(Q(), p => late = p);
            _auth.ChangePlayer("SecondAccount00000000WXYZ");
            Assert.IsFalse(adapter.TryGetCachedPage(Q(), out _), "cache of the previous id is gone");
            _backend.Gate.SetResult(true);
            Assert.AreEqual(LeaderboardPageStatus.Cancelled, late.Status, "answer started for the old id is never shown");

            _backend.Gate = null;
            LeaderboardPage fresh = Fetch(adapter, Q());
            Assert.AreEqual(LeaderboardPageStatus.Ok, fresh.Status);
            Assert.IsFalse(fresh.Entries[0].IsCurrentPlayer, "the new id is not the old player's row");
        }

        // 8
        [Test]
        public void Offline_ServesLastSyncMarkedAsCached_WithoutNetwork()
        {
            _backend.Fill(3);
            UgsLeaderboardAdapter adapter = Adapter();
            Fetch(adapter, Q());
            int calls = _backend.ScoresCalls;
            _auth.SetOffline();
            LeaderboardPage page = Fetch(adapter, Q());
            Assert.AreEqual(LeaderboardPageStatus.Ok, page.Status);
            Assert.IsTrue(page.IsCached);
            Assert.AreEqual(LeaderboardPageStatus.NotSignedIn, page.CachedReason);
            Assert.AreEqual(3, page.Entries.Count);
            Assert.AreEqual(calls, _backend.ScoresCalls);
        }

        // 9
        [Test]
        public void Timeout_ReportedOnce_LateAnswerDropped()
        {
            _backend.Fill(3);
            _backend.Gate = new TaskCompletionSource<bool>();
            LeaderboardService service = Service(Adapter());
            int calls = 0;
            LeaderboardPage last = null;
            service.Request(Q(), true, p => { calls++; last = p; });
            service.Tick(11f);
            Assert.AreEqual(LeaderboardPageStatus.Timeout, last.Status);
            _backend.Gate.SetResult(true);
            Assert.AreEqual(1, calls, "late answer after the timeout is dropped");
        }

        // 10
        [Test]
        public void Unauthorized_IsReportedAndNeverSignsOut()
        {
            _backend.Error = new LeaderboardBackendException(LeaderboardBackendError.Unauthorized);
            LeaderboardPage page = Fetch(Adapter(), Q());
            Assert.AreEqual(LeaderboardPageStatus.Unauthorized, page.Status);
            Assert.AreEqual(Me, _auth.PlayerId);
        }

        // 11
        [Test]
        public void RateLimited_BacksOff_ThenAllowsAgain()
        {
            _backend.Error = new LeaderboardBackendException(LeaderboardBackendError.RateLimited, 10f);
            UgsLeaderboardAdapter adapter = Adapter();
            Assert.AreEqual(LeaderboardPageStatus.RateLimited, Fetch(adapter, Q()).Status);
            Assert.AreEqual(1, _backend.ScoresCalls);
            Assert.AreEqual(LeaderboardPageStatus.RateLimited, Fetch(adapter, Q()).Status);
            Assert.AreEqual(1, _backend.ScoresCalls, "no request during the back-off");
            Assert.Greater(adapter.SecondsUntilNextAttempt, 9f);

            _backend.Error = null;
            _backend.Fill(1);
            _now = _now.AddSeconds(11);
            Assert.AreEqual(LeaderboardPageStatus.Ok, Fetch(adapter, Q()).Status);
            Assert.AreEqual(2, _backend.ScoresCalls);
        }

        [Test]
        public void NetworkFailures_BackOffExponentially_Capped()
        {
            _backend.Error = new LeaderboardBackendException(LeaderboardBackendError.Network);
            UgsLeaderboardAdapter adapter = Adapter();
            float[] expected = { 2f, 4f, 8f, 16f, 32f, 60f, 60f };
            for (int i = 0; i < expected.Length; i++)
            {
                Assert.AreEqual(LeaderboardPageStatus.NetworkError, Fetch(adapter, Q()).Status);
                Assert.AreEqual(expected[i], adapter.SecondsUntilNextAttempt, 0.01f, "attempt " + (i + 1));
                _now = _now.AddSeconds(expected[i] + 0.1);
            }

            Assert.AreEqual(expected.Length, _backend.ScoresCalls, "one call per allowed attempt, no hidden retry loop");
        }

        // 12
        [Test]
        public void RapidRefresh_SharesOneRequest_ThenServesCache()
        {
            _backend.Fill(3);
            _backend.Gate = new TaskCompletionSource<bool>();
            UgsLeaderboardAdapter adapter = Adapter();
            int answers = 0;
            for (int i = 0; i < 5; i++) adapter.FetchPage(Q(), _ => answers++);
            Assert.AreEqual(1, _backend.ScoresCalls, "five taps, one request");
            _backend.Gate.SetResult(true);
            Assert.AreEqual(5, answers);

            _backend.Gate = null;
            _now = _now.AddSeconds(2);
            Fetch(adapter, Q());
            Assert.AreEqual(1, _backend.ScoresCalls, "refresh within 5 s is served from the cache");
            _now = _now.AddSeconds(5);
            Fetch(adapter, Q());
            Assert.AreEqual(2, _backend.ScoresCalls);
        }

        // 13, 14
        [Test]
        public void SameRunTwice_SubmittedOnce()
        {
            var submitter = new FakeSubmitter();
            PlayerProfileService profile = CreateProfile(_dir);
            LeaderboardService service = Service(Adapter(submitter), profile, approved: true);
            Assert.IsTrue(service.IsOnline);
            Assert.AreEqual(RunValidation.Valid, service.RecordVictory(Victory("run-0001", "level_01", 80)));
            Assert.AreEqual(RunValidation.Duplicate, service.RecordVictory(Victory("run-0001", "level_01", 80)));
            Assert.AreEqual(1, submitter.Calls);
            Assert.AreEqual(0, profile.PendingLeaderboardSubmissionCount, "accepted = removed from the queue");
        }

        [Test]
        public void ServerSaysDuplicate_DroppedNotRetried()
        {
            var submitter = new FakeSubmitter { Answer = SubmissionStatus.Duplicate };
            PlayerProfileService profile = CreateProfile(_dir);
            LeaderboardService service = Service(Adapter(submitter), profile, approved: true);
            service.RecordVictory(Victory("run-0002", "level_01", 80));
            service.FlushSubmissions();
            Assert.AreEqual(1, submitter.Calls);
            Assert.AreEqual(0, profile.PendingLeaderboardSubmissionCount);
        }

        [Test]
        public void NetworkFailureOnSubmit_StaysPending()
        {
            var submitter = new FakeSubmitter { Answer = SubmissionStatus.RetryLater };
            PlayerProfileService profile = CreateProfile(_dir);
            LeaderboardService service = Service(Adapter(submitter), profile, approved: true);
            service.RecordVictory(Victory("run-0003", "level_01", 80));
            Assert.AreEqual(1, profile.PendingLeaderboardSubmissionCount, "kept locally for a later attempt");
        }

        // 15
        [Test]
        public void BestScore_NeverDecreases()
        {
            LeaderboardService service = Service(Adapter());
            service.RecordVictory(Victory("run-a", "level_01", 100));
            int best = service.GetCampaignScore();
            service.RecordVictory(Victory("run-b", "level_01", 40));
            Assert.AreEqual(best, service.GetCampaignScore());
            Assert.AreEqual(2500, best);
        }

        // 16
        [Test]
        public void Defeat_IsNeverRecordedOrSubmitted()
        {
            var submitter = new FakeSubmitter();
            PlayerProfileService profile = CreateProfile(_dir);
            LeaderboardService service = Service(Adapter(submitter), profile, approved: true);
            var loss = new AlienDefense.Missions.BattleMissionReport("level_01", "run-loss", false, 0, 5, 0, 0, 0, 0, 0, 300);
            LogAssert.ignoreFailingMessages = true;
            Assert.AreEqual(RunValidation.NotAVictory, service.RecordVictory(loss));
            LogAssert.ignoreFailingMessages = false;
            Assert.AreEqual(0, submitter.Calls);
            Assert.AreEqual(0, profile.PendingLeaderboardSubmissionCount);
            Assert.AreEqual(0, service.GetCampaignScore());
        }

        // 17
        [Test]
        public void HistoricalLocalVictories_AreNeverUploaded()
        {
            PlayerProfileService profile = CreateProfile(_dir);
            LeaderboardService readOnly = Service(Adapter(), profile, approved: true);
            Assert.IsFalse(readOnly.IsOnline, "read-only adapter: no submission");
            readOnly.RecordVictory(Victory("old-run-1", "level_01", 90));
            readOnly.RecordVictory(Victory("old-run-2", "level_02", 70));
            Assert.AreEqual(0, profile.PendingLeaderboardSubmissionCount);

            var submitter = new FakeSubmitter();
            LeaderboardService later = Service(Adapter(submitter), profile, approved: true);
            later.FlushSubmissions();
            Assert.AreEqual(0, submitter.Calls, "history from before trusted submission stays local");
            Assert.Greater(later.GetCampaignScore(), 0, "but it still counts in Personal Records");
        }

        [Test]
        public void UnapprovedFormula_NeverQueues()
        {
            var submitter = new FakeSubmitter();
            PlayerProfileService profile = CreateProfile(_dir);
            LeaderboardService service = Service(Adapter(submitter), profile, approved: false);
            Assert.IsFalse(service.IsOnline);
            Assert.IsTrue(service.IsOnlineReadAvailable);
            service.RecordVictory(Victory("run-9", "level_01", 90));
            Assert.AreEqual(0, submitter.Calls);
            Assert.AreEqual(0, profile.PendingLeaderboardSubmissionCount);
        }

        // 18
        [Test]
        public void ClosingThePanel_CancelsTheCallback()
        {
            _backend.Fill(3);
            _backend.Gate = new TaskCompletionSource<bool>();
            LeaderboardService service = Service(Adapter());
            int calls = 0;
            service.Request(Q(), true, _ => calls++);
            Assert.IsTrue(service.IsRequestPending);
            service.CancelPending();
            _backend.Gate.SetResult(true);
            Assert.AreEqual(0, calls);
        }

        // 19
        [Test]
        public void SceneChange_MidRequest_NextSceneGetsTheCachedAnswer()
        {
            _backend.Fill(3);
            _backend.Gate = new TaskCompletionSource<bool>();
            UgsLeaderboardAdapter adapter = Adapter(); // app-lifetime (root-owned)
            LeaderboardService oldScene = Service(adapter);
            int oldCalls = 0;
            oldScene.Request(Q(), false, _ => oldCalls++);
            oldScene.CancelPending(); // presenter OnDestroy
            _backend.Gate.SetResult(true);
            Assert.AreEqual(0, oldCalls, "destroyed UI is never called");

            LeaderboardService newScene = Service(adapter);
            Assert.IsTrue(newScene.TryGetCachedOnlinePage(Q(), out LeaderboardPage cached));
            Assert.AreEqual(3, cached.Entries.Count);
        }

        // 20
        [Test]
        public void ReadingTheBoard_NeverChangesTheSave()
        {
            PlayerProfileService profile = CreateProfile(_dir);
            LeaderboardService service = Service(Adapter(), profile);
            service.RecordVictory(Victory("run-s", "level_01", 90));
            profile.FlushPendingSave();
            string file = Path.Combine(_dir, SaveConstants.ProfileFileName);
            byte[] before = File.ReadAllBytes(file);

            _backend.Fill(5, Me, 2);
            service.Request(Q(), true, _ => { });
            _backend.Error = new LeaderboardBackendException(LeaderboardBackendError.Network);
            _now = _now.AddMinutes(1);
            service.Request(Q(), true, _ => { });
            _auth.SetOffline();
            service.Request(Q(), true, _ => { });
            service.InvalidateOnlineCache();
            profile.FlushPendingSave();

            CollectionAssert.AreEqual(before, File.ReadAllBytes(file), "online reads, errors and offline never touch the save");
        }

        [Test]
        public void Season_IsNeverQueriedOnline()
        {
            _backend.Fill(3);
            LeaderboardService service = Service(Adapter());
            LeaderboardPage page = null;
            service.Request(new LeaderboardQuery(LeaderboardCategory.Seasonal, null, 0, 50), true, p => page = p);
            Assert.AreEqual(LeaderboardPageStatus.Unsupported, page.Status);
            Assert.AreEqual(0, _backend.ScoresCalls, "no request for a board that was not created");
        }

        [Test]
        public void InvalidScores_AreClampedNotShownAsHuge()
        {
            _backend.Board.Add(new RemoteScoreEntry("NaNPlayer000", 0, double.NaN, default));
            _backend.Board.Add(new RemoteScoreEntry("NegPlayer000", 1, -50, default));
            _backend.Board.Add(new RemoteScoreEntry("BigPlayer000", 2, 1e12, default));
            LeaderboardPage page = Fetch(Adapter(), Q());
            Assert.AreEqual(0, page.Entries[0].Score);
            Assert.AreEqual(0, page.Entries[1].Score);
            Assert.AreEqual(int.MaxValue, page.Entries[2].Score);
        }

        [Test]
        public void SdkReasons_MapToErrorKinds()
        {
            Assert.AreEqual(LeaderboardBackendError.Network, UnityLeaderboardsBackend.MapReason(LeaderboardsExceptionReason.NoInternetConnection));
            Assert.AreEqual(LeaderboardBackendError.Unauthorized, UnityLeaderboardsBackend.MapReason(LeaderboardsExceptionReason.Unauthorized));
            Assert.AreEqual(LeaderboardBackendError.BoardNotFound, UnityLeaderboardsBackend.MapReason(LeaderboardsExceptionReason.LeaderboardNotFound));
            Assert.AreEqual(LeaderboardBackendError.EntryNotFound, UnityLeaderboardsBackend.MapReason(LeaderboardsExceptionReason.EntryNotFound));
            Assert.AreEqual(LeaderboardBackendError.RateLimited, UnityLeaderboardsBackend.MapReason(LeaderboardsExceptionReason.TooManyRequests));
            Assert.AreEqual(LeaderboardBackendError.ServiceUnavailable, UnityLeaderboardsBackend.MapReason(LeaderboardsExceptionReason.ServiceUnavailable));
            Assert.AreEqual(LeaderboardBackendError.Timeout, UnityLeaderboardsBackend.Map(new TimeoutException()).Error);
        }

        [Test]
        public void CommanderAlias_ShowsOnlyFourCharacters()
        {
            Assert.AreEqual("Commander-XYZ9", CommanderAlias.For("abcdef-xyz9"));
            Assert.AreEqual("Commander", CommanderAlias.For(null));
            Assert.AreEqual("Commander-AB", CommanderAlias.For("ab"));
        }

        [Test]
        public void Dispose_UnhooksIdentityEvents()
        {
            _backend.Fill(2);
            UgsLeaderboardAdapter adapter = Adapter();
            Fetch(adapter, Q());
            adapter.Dispose();
            Assert.DoesNotThrow(() => _auth.ChangePlayer("Another000000"));
            Assert.AreEqual(LeaderboardPageStatus.Unsupported, Fetch(adapter, Q()).Status);
        }

        // ------------------------------------------------------------------ trusted submission pipeline

        [Test]
        public void SubmissionSwitchOff_NeverQueues_EvenWithApprovedFormula()
        {
            var submitter = new FakeSubmitter();
            PlayerProfileService profile = CreateProfile(_dir);
            LeaderboardService service = Service(Adapter(new UnavailableTrustedScoreSubmitter()), profile, approved: true);
            Assert.IsFalse(service.IsOnline);
            service.RecordVictory(Victory("run-off-01", "level_01", 90));
            Assert.AreEqual(0, submitter.Calls);
            Assert.AreEqual(0, profile.PendingLeaderboardSubmissionCount);
        }

        [Test]
        public void VictoryWhileSignedOut_StaysPending_ThenSentOnSignIn()
        {
            var submitter = new FakeSubmitter();
            PlayerProfileService profile = CreateProfile(_dir);
            LeaderboardService service = Service(Adapter(submitter), profile, approved: true);
            _auth.IsAuthorized = false;
            service.RecordVictory(Victory("run-offline-1", "level_01", 70));
            Assert.AreEqual(0, submitter.Calls);
            Assert.AreEqual(1, profile.PendingLeaderboardSubmissionCount, "Pending Sync");

            _auth.IsAuthorized = true; // root calls FlushSubmissions on the auth state change
            Assert.AreEqual(1, service.PendingSubmissionCount);
            service.FlushSubmissions();
            Assert.AreEqual(1, submitter.Calls);
            Assert.AreEqual(0, profile.PendingLeaderboardSubmissionCount);
        }

        [Test]
        public void PendingVictory_IsNeverSentForAnotherAccount()
        {
            var submitter = new FakeSubmitter();
            PlayerProfileService profile = CreateProfile(_dir);
            // A victory of account A (Me) queued while A was the signed-in account.
            profile.TryRecordLeaderboardRun(new RunRecordSnapshot("level_01", "run-owner-A1", 1350, 70, 300, DateTime.UtcNow.Ticks, true), 10, true, Me);
            LeaderboardService service = Service(Adapter(submitter), profile, approved: true);

            _auth.ChangePlayer("SecondAccount00000000WXYZ");
            service.FlushSubmissions();
            Assert.AreEqual(0, submitter.Calls, "account B never sends account A's victory");
            Assert.AreEqual(0, service.PendingSubmissionCount, "nothing pending for B");
            Assert.AreEqual(1, profile.PendingLeaderboardSubmissionCount, "A's victory kept for A");

            _auth.ChangePlayer(Me);
            service.FlushSubmissions();
            Assert.AreEqual(1, submitter.Calls);
            Assert.AreEqual(0, profile.PendingLeaderboardSubmissionCount);
        }

        [Test]
        public void ExpiredPendingVictories_AreDropped()
        {
            PlayerProfileService profile = CreateProfile(_dir);
            long old = DateTime.UtcNow.AddDays(-(LeaderboardService.MaxPendingAgeDays + 1)).Ticks;
            profile.TryRecordLeaderboardRun(new RunRecordSnapshot("level_01", "run-old-0001", 1500, 50, 300, old, true), 10, true, Me);
            Assert.AreEqual(1, profile.PendingLeaderboardSubmissionCount);
            var submitter = new FakeSubmitter();
            LeaderboardService service = Service(Adapter(submitter), profile, approved: true);
            service.FlushSubmissions();
            Assert.AreEqual(0, submitter.Calls);
            Assert.AreEqual(0, profile.PendingLeaderboardSubmissionCount);
        }

        [Test]
        public void UnknownEnvironment_NoWrite_RunKept()
        {
            var submitter = new FakeSubmitter();
            _auth.EnvironmentName = null; // Unity Services initialized by someone else: environment not guaranteed
            PlayerProfileService profile = CreateProfile(_dir);
            LeaderboardService service = Service(Adapter(submitter), profile, approved: true);
            service.RecordVictory(Victory("run-env-0001", "level_01", 70));
            Assert.AreEqual(0, submitter.Calls);
            Assert.AreEqual(1, profile.PendingLeaderboardSubmissionCount);
        }

        [Test]
        public void SubmitterThrows_RunKept()
        {
            var submitter = new CloudCodeScoreSubmitter(1, (endpoint, args) => throw new InvalidOperationException("boom"));
            PlayerProfileService profile = CreateProfile(_dir);
            LeaderboardService service = Service(Adapter(submitter), profile, approved: true);
            service.RecordVictory(Victory("run-throw-001", "level_01", 70));
            Assert.AreEqual(1, profile.PendingLeaderboardSubmissionCount);
        }

        [Test]
        public void CloudCodeSubmitter_SendsRawValuesOnly_AndMapsAnswers()
        {
            Dictionary<string, object> sent = null;
            string endpoint = null;
            var submitter = new CloudCodeScoreSubmitter(2, (e, args) =>
            {
                endpoint = e;
                sent = args;
                return Task.FromResult(new CampaignRunAnswer { status = "accepted", synced = true, campaignScore = 1750, formulaVersion = 2 });
            });
            SubmissionOutcome outcome = submitter.SubmitAsync(new ScoreSubmission("run-raw-0001", "level_01", 100, 300, 999999, 1)).Result;
            Assert.AreEqual(SubmissionStatus.Accepted, outcome.Status);
            Assert.AreEqual(1750, outcome.CampaignScore);
            Assert.AreEqual("submit_campaign_run", endpoint);
            Assert.IsFalse(sent.ContainsKey("playerId"), "identity comes from the server context");
            Assert.IsFalse(sent.ContainsKey("score"), "the server computes the score");
            Assert.AreEqual(true, sent["victory"]);
            Assert.AreEqual(100, sent["hpPercent"]);
            Assert.AreEqual(2, sent["formulaVersion"]);
            Assert.AreEqual(1750, submitter.LastAnswer.campaignScore);

            SubmissionStatus M(string s, bool synced = true, string level = null) => CloudCodeScoreSubmitter.Map(new CampaignRunAnswer { status = s, synced = synced, requiredLevelId = level }).Status;
            Assert.AreEqual(SubmissionStatus.RetryLater, M("accepted", false), "state saved but board not synced: keep it");
            Assert.AreEqual(SubmissionStatus.Duplicate, M("duplicate"));
            Assert.AreEqual(SubmissionStatus.RetryLater, M("duplicate", false), "already processed but board behind: resend to re-sync");
            Assert.AreEqual(SubmissionStatus.Duplicate, M("not_improved"));
            Assert.AreEqual(SubmissionStatus.Rejected, M("rejected", false));
            Assert.AreEqual(SubmissionStatus.NeedsReplay, M("needs_replay", false, "level_02"));
            Assert.AreEqual("level_02", CloudCodeScoreSubmitter.Map(new CampaignRunAnswer { status = "needs_replay", requiredLevelId = "level_02" }).RequiredLevelId);
            Assert.AreEqual(SubmissionStatus.OutdatedClient, M("outdated_client", false));
            Assert.AreEqual(SubmissionStatus.RetryLater, M("throttled", false));
            Assert.AreEqual(SubmissionStatus.RetryLater, M("busy", false));
            Assert.AreEqual(SubmissionStatus.RetryLater, M("disabled", false));
            Assert.AreEqual(SubmissionStatus.RetryLater, CloudCodeScoreSubmitter.Map(null).Status);
        }

        [Test]
        public void FormulaV2_IsProportional_AndBounded()
        {
            var l1 = new LevelScoreRule { LevelId = "level_01", BasePoints = 1000 };
            var l5 = new LevelScoreRule { LevelId = "level_05", BasePoints = 3000 };
            Assert.AreEqual(1000, LeaderboardScoring.RunScoreV2(l1, 0));
            Assert.AreEqual(1750, LeaderboardScoring.RunScoreV2(l1, 100));
            Assert.AreEqual(1750, LeaderboardScoring.RunScoreV2(l1, 250), "HP clamped");
            Assert.AreEqual(1000, LeaderboardScoring.RunScoreV2(l1, -40), "never below base");
            Assert.AreEqual(5250, LeaderboardScoring.RunScoreV2(l5, 100));
            Assert.Less(LeaderboardScoring.RunScoreV2(l1, 100), LeaderboardScoring.RunScoreV2(new LevelScoreRule { BasePoints = 1800 }, 0),
                "a perfect Level 1 is worth less than any Level 3 win");
            Assert.AreEqual(int.MaxValue, LeaderboardScoring.RunScoreV2(new LevelScoreRule { BasePoints = int.MaxValue }, 100), "no overflow");

            Assert.AreEqual(2, ScriptableObject.CreateInstance<LeaderboardConfig>().FormulaVersion, "v2 is the official default");
            LeaderboardConfig config = LeaderboardConfig(); // pinned to v1 for the legacy tests
            Assert.AreEqual(2500, LeaderboardScoring.RunScore(config, "level_01", 100));
            config.EditorSetFormulaVersion(2);
            Assert.AreEqual(1750, LeaderboardScoring.RunScore(config, "level_01", 100));
            Assert.AreEqual(1000 + 410, LeaderboardScoring.RunScore(config, "level_01", 82), "floor(1000*82/200)=410");
            Assert.AreEqual(1400 + 693, LeaderboardScoring.RunScore(config, "level_02", 99), "floor(1400*99/200)=693, no perfect bonus at 99");
        }

        [Test]
        public void ServerMetadata_ParsedIntoOwnEntry_InvalidIgnored()
        {
            _backend.Fill(3, Me, 1);
            RemoteScoreEntry mine = _backend.Mine.Value;
            _backend.Mine = new RemoteScoreEntry(mine.PlayerId, mine.RawRank, mine.Score, mine.UpdatedUtc,
                "{\"v\":1,\"f\":1,\"levels\":[{\"id\":\"level_01\",\"best\":2300},{\"id\":\"level_02\",\"best\":-5}]}");
            LeaderboardPage page = Fetch(Adapter(), Q());
            Assert.AreEqual(2300, page.PlayerEntry.ServerLevelBests["level_01"]);
            Assert.AreEqual(0, page.PlayerEntry.ServerLevelBests["level_02"], "negative clamped");
            Assert.AreEqual(1, page.PlayerEntry.ServerFormulaVersion);

            Assert.IsFalse(ServerBoardMetadata.TryParse("not json", out _, out _));
            Assert.IsFalse(ServerBoardMetadata.TryParse("{\"v\":7,\"levels\":[]}", out _, out _), "unknown mirror version");
            Assert.IsFalse(ServerBoardMetadata.TryParse(null, out _, out _));
        }

        // ------------------------------------------------------------------ queue states (production pipeline)

        private (PlayerProfileService profile, LeaderboardService service, FakeSubmitter submitter) Pipeline()
        {
            var submitter = new FakeSubmitter();
            PlayerProfileService profile = CreateProfile(_dir);
            LeaderboardService service = Service(Adapter(submitter), profile, approved: true);
            return (profile, service, submitter);
        }

        [Test]
        public void NeedsReplay_Blocks_ThenAnAcceptUnblocks()
        {
            var (profile, service, submitter) = Pipeline();
            submitter.Answer = new SubmissionOutcome(SubmissionStatus.NeedsReplay, "campaign_order", "level_01");
            service.RecordVictory(Victory("run-l2-00001", "level_02", 80));
            Assert.AreEqual(1, submitter.Calls);
            Assert.AreEqual("replay:level_01", service.FirstBlockedReason, "kept, not silently dropped");
            service.FlushSubmissions();
            Assert.AreEqual(1, submitter.Calls, "blocked runs are not retried automatically");

            submitter.Answer = SubmissionStatus.Accepted; // the player wins level 1 again -> accepted -> level 2 unblocked
            service.RecordVictory(Victory("run-l1-00001", "level_01", 60));
            Assert.AreEqual(3, submitter.Calls, "level 1 sent, then the unblocked level 2 resent");
            Assert.AreEqual(0, profile.PendingLeaderboardSubmissionCount);
            Assert.IsNull(service.FirstBlockedReason);
        }

        [Test]
        public void OutdatedClient_Blocks()
        {
            var (profile, service, submitter) = Pipeline();
            submitter.Answer = SubmissionStatus.OutdatedClient;
            service.RecordVictory(Victory("run-old-client", "level_01", 80));
            Assert.AreEqual("outdated", service.FirstBlockedReason);
            Assert.AreEqual(1, profile.PendingLeaderboardSubmissionCount);
        }

        [Test]
        public void Rejected_IsRemoved_AndReported()
        {
            var (profile, service, submitter) = Pipeline();
            submitter.Answer = new SubmissionOutcome(SubmissionStatus.Rejected, "implausible_duration");
            service.RecordVictory(Victory("run-bad-00001", "level_01", 80));
            Assert.AreEqual(0, profile.PendingLeaderboardSubmissionCount);
            Assert.AreEqual(SubmissionStatus.Rejected, service.LastSubmissionOutcome.Value.Status);
        }

        [Test]
        public void RetryLater_BacksOff_NoImmediateResend()
        {
            var (profile, service, submitter) = Pipeline();
            submitter.Answer = new SubmissionOutcome(SubmissionStatus.RetryLater, "network");
            service.RecordVictory(Victory("run-net-00001", "level_01", 80));
            for (int i = 0; i < 5; i++) service.FlushSubmissions(); // menu opens, sign-ins...
            Assert.AreEqual(1, submitter.Calls, "next attempt only after the backoff delay");
            Assert.AreEqual(1, profile.PendingLeaderboardSubmissionCount);
        }

        [Test]
        public void Backoff_GrowsExponentially_AndGivesUpAfterMaxAttempts()
        {
            PlayerProfileService profile = CreateProfile(_dir);
            long t0 = DateTime.UtcNow.Ticks;
            profile.TryRecordLeaderboardRun(new RunRecordSnapshot("level_01", "run-boff-0001", 1400, 80, 300, t0, true), 10, true, Me);
            Assert.IsTrue(profile.DeferLeaderboardSubmission("run-boff-0001", t0, 0, 30, 3600, 5));
            Assert.IsFalse(profile.TryPeekLeaderboardSubmission(Me, out _, t0 + TimeSpan.TicksPerSecond * 29));
            Assert.IsTrue(profile.TryPeekLeaderboardSubmission(Me, out _, t0 + TimeSpan.TicksPerSecond * 31));
            Assert.IsTrue(profile.DeferLeaderboardSubmission("run-boff-0001", t0, 0, 30, 3600, 5)); // 60 s
            Assert.IsFalse(profile.TryPeekLeaderboardSubmission(Me, out _, t0 + TimeSpan.TicksPerSecond * 59));
            Assert.IsTrue(profile.DeferLeaderboardSubmission("run-boff-0001", t0, 600, 30, 3600, 5)); // server retry-after wins
            Assert.IsFalse(profile.TryPeekLeaderboardSubmission(Me, out _, t0 + TimeSpan.TicksPerSecond * 599));
            Assert.IsTrue(profile.DeferLeaderboardSubmission("run-boff-0001", t0, 0, 30, 3600, 5));
            Assert.IsFalse(profile.DeferLeaderboardSubmission("run-boff-0001", t0, 0, 30, 3600, 5), "5th failure: given up");
            Assert.AreEqual(0, profile.PendingLeaderboardSubmissionCount);
        }

        [Test]
        public void EnvironmentMismatch_NeverWrites()
        {
            var submitter = new FakeSubmitter();
            var adapter = new UgsLeaderboardAdapter(_auth, _backend, submitter, Board, 100, 5f, () => _now, submissionEnvironment: "production");
            _auth.EnvironmentName = "development"; // build configured for production, services came up on development
            PlayerProfileService profile = CreateProfile(_dir);
            LeaderboardService service = Service(adapter, profile, approved: true);
            service.RecordVictory(Victory("run-envmm-001", "level_01", 70));
            Assert.AreEqual(0, submitter.Calls);
            Assert.AreEqual(1, profile.PendingLeaderboardSubmissionCount, "kept, never sent to the wrong environment");
        }

        [Test]
        public void PersonalRecords_MigrateFromV1ToV2_Once()
        {
            PlayerProfileService profile = CreateProfile(_dir);
            LeaderboardConfig v1 = LeaderboardConfig();
            var legacy = new LeaderboardService(profile, v1, LevelCatalog("level_01", "level_02", "level_05"));
            legacy.RecordVictory(Victory("run-mig-00001", "level_01", 30)); // v1 1300
            legacy.RecordVictory(Victory("run-mig-00002", "level_01", 50)); // v1 1500 (previous best 1300)
            Assert.AreEqual(1500, profile.GetLevelRecord("level_01").BestScore);

            LeaderboardConfig v2 = LeaderboardConfig();
            v2.EditorSetFormulaVersion(2);
            var current = new LeaderboardService(profile, v2, LevelCatalog("level_01", "level_02", "level_05"));
            Assert.AreEqual(1250, current.GetCampaignScore() == 0 ? -1 : current.BuildCampaignPage(new LeaderboardQuery(LeaderboardCategory.Campaign, null, 0, 10)).Entries[0].Score);
            LevelRecordSnapshot rec = profile.GetLevelRecord("level_01");
            Assert.AreEqual(1250, rec.BestScore, "1000 + floor(1000*50/200)");
            Assert.AreEqual(1150, rec.PreviousBestScore, "previous v1 1300 -> hp 30 -> v2 1150");
            Assert.AreEqual(2, profile.LeaderboardScoreFormulaVersion);

            var again = new LeaderboardService(profile, v2, LevelCatalog("level_01", "level_02", "level_05"));
            again.EnsureBackfill();
            Assert.AreEqual(1250, profile.GetLevelRecord("level_01").BestScore, "idempotent");
        }
    }
}
