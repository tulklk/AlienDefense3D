using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using AlienDefense.Online;
using AlienDefense.Online.Authentication;
using AlienDefense.Online.Friends;
using AlienDefense.Online.Identity;
using AlienDefense.Online.Social;
using NUnit.Framework;
using UnityEngine;

namespace AlienDefense.Tests.EditMode
{
    /// <summary>Social Phase 1 client: sessions and account isolation, registration and publishing, directory search,
    /// profile cache, relationships, badge, presence privacy, error mapping, offline behaviour and the feature gate.
    /// (The server rules are tested in Backend/UGS/CloudCode/tests/galactic_social.test.js and, live, in social_check.mjs.)</summary>
    public class SocialServiceTests
    {
        private sealed class Auth : IPlayerAuthenticationService
        {
            public PlayerAuthState State => PlayerAuthState.AuthenticatedAnonymous;
            public string PlayerId { get; set; } = "player-aaaa";
            public bool IsAuthorized { get; set; } = true;
            public string EnvironmentName => "development";
            public bool HasCachedSession => true;
            public bool IsAnonymous => true;
            public bool IsBusy => false;
            public AuthError LastError => default;
            public float SecondsUntilAutoRetry => -1f;
            public event Action<PlayerAuthState> StateChanged { add { } remove { } }
            public event Action<string> PlayerIdChanged;
            public void Switch(string id) { PlayerId = id; PlayerIdChanged?.Invoke(id); }
            public void RaiseSame() => PlayerIdChanged?.Invoke(PlayerId);
            public Task InitializeAsync() => Task.CompletedTask;
            public Task<bool> SignInAnonymouslyAsync() => Task.FromResult(true);
            public Task<bool> RetryAsync() => Task.FromResult(true);
            public bool IsProviderAvailable(string providerKey) => false;
            public bool IsLinkedTo(string providerKey) => false;
            public Task<AccountLinkResult> LinkProviderAsync(string providerKey) => Task.FromResult(AccountLinkResult.ProviderUnavailable);
        }

        private sealed class Backend : ISocialBackend
        {
            public readonly List<(string action, string json)> Calls = new List<(string, string)>();
            public Func<string, string, Task<SocialAnswer>> Handler;
            public int Count(string action) => Calls.FindAll(c => c.action == action).Count;

            public Task<SocialAnswer> CallAsync(string action, string payloadJson)
            {
                Calls.Add((action, payloadJson));
                return Handler(action, payloadJson);
            }
        }

        private sealed class Lists : IFriendsBackend, IPresenceBackend, IAccountScopedFriendsBackend
        {
            public readonly List<FriendEntry> F = new List<FriendEntry>(), In = new List<FriendEntry>(), Out = new List<FriendEntry>(), B = new List<FriendEntry>();
            public readonly Dictionary<string, PresenceRecord> Records = new Dictionary<string, PresenceRecord>();
            public readonly List<PresenceRecord> Published = new List<PresenceRecord>();
            public int Inits, Refreshes, Resets, DirectWrites;
            public FriendsErrorKind FailRefresh = FriendsErrorKind.None;
            public Exception FailPublish;
            public Action OnRefresh;
            public bool IsInitialized { get; private set; }
            public bool IsPresenceReady => IsInitialized;
            public IReadOnlyList<FriendEntry> Friends => F;
            public IReadOnlyList<FriendEntry> IncomingRequests => In;
            public IReadOnlyList<FriendEntry> OutgoingRequests => Out;
            public IReadOnlyList<FriendEntry> Blocked => B;
            public event Action Changed;
            public event Action PresenceChanged;
            public event Action Reconnected;
            public void Event() => Changed?.Invoke();
            public void PresenceEvent() => PresenceChanged?.Invoke();
            public void Reconnect() => Reconnected?.Invoke();

            public Task InitializeAsync() { Inits++; IsInitialized = true; Changed?.Invoke(); return Task.CompletedTask; }

            public Task RefreshAsync()
            {
                Refreshes++;
                if (FailRefresh != FriendsErrorKind.None) return Task.FromException(new FriendsBackendException(FailRefresh));
                OnRefresh?.Invoke();
                Changed?.Invoke();
                return Task.CompletedTask;
            }

            private Task Direct() { DirectWrites++; return Task.CompletedTask; }
            public Task SendRequestByNameAsync(string fullName) => Direct();
            public Task AcceptAsync(string memberId) => Direct();
            public Task DeclineAsync(string memberId) => Direct();
            public Task CancelOutgoingAsync(string memberId) => Direct();
            public Task RemoveFriendAsync(string memberId) => Direct();
            public Task BlockAsync(string memberId) => Direct();
            public Task UnblockAsync(string memberId) => Direct();

            public void ResetForAccount()
            {
                Resets++;
                IsInitialized = false;
                F.Clear(); In.Clear(); Out.Clear(); B.Clear();
                Records.Clear();
            }

            public Task PublishAsync(PresenceRecord record)
            {
                if (FailPublish != null) return Task.FromException(FailPublish);
                Published.Add(record);
                return Task.CompletedTask;
            }

            public void PublishBeforePause(PresenceRecord record) => Published.Add(record);
            public bool TryGetPresence(string memberId, out PresenceRecord record) => Records.TryGetValue(memberId, out record);
        }

        private sealed class Store : ISocialLocalStore
        {
            public readonly Dictionary<string, string> Data = new Dictionary<string, string>();
            public string Load(string playerId) => playerId != null && Data.TryGetValue(playerId, out string s) ? s : null;
            public void Save(string playerId, string json) => Data[playerId] = json;
        }

        private Auth _auth;
        private Backend _backend;
        private Lists _lists;
        private Store _store;
        private DateTime _now;
        private bool _network;
        private SocialSnapshot _snapshot;
        private string _saveOwner;
        private TaskCompletionSource<bool> _delayGate;
        private List<int> _delays;
        private SocialSessionCoordinator _sessions;
        private SocialGateway _gateway;
        private GalacticFriendsService _friends;
        private SocialService _social;
        private string _showOnline;
        private string _status;

        [SetUp]
        public void SetUp()
        {
            _auth = new Auth();
            _backend = new Backend { Handler = (a, j) => Task.FromResult(Answer(a)) };
            _lists = new Lists();
            _store = new Store();
            _now = new DateTime(2026, 11, 25, 12, 0, 0, DateTimeKind.Utc);
            _network = true;
            _snapshot = new SocialSnapshot { level = 7, power = 900, levelsCompleted = 4 };
            _saveOwner = "player-aaaa";
            _delayGate = null;
            _delays = new List<int>();
            _showOnline = "true";
            _status = "created";
            Build(true);
        }

        private void Build(bool enabled)
        {
            _sessions = new SocialSessionCoordinator(_auth);
            _gateway = new SocialGateway(_backend, _sessions, enabled, () => _network, () => _now, (ms, ct) =>
            {
                _delays.Add(ms);
                return _delayGate != null ? _delayGate.Task : Task.CompletedTask;
            }, new System.Random(1));
            _friends = new GalacticFriendsService(_auth, new ServerFriendsBackend(_lists, _gateway), null, () => _now);
            _social = new SocialService(_sessions, _gateway, _friends, _lists, _lists, id => id == _saveOwner ? Clone(_snapshot) : null, _store);
        }

        [TearDown]
        public void TearDown()
        {
            _social.Dispose();
            _friends.Dispose();
        }

        private static SocialSnapshot Clone(SocialSnapshot s) => s == null ? null : JsonUtility.FromJson<SocialSnapshot>(JsonUtility.ToJson(s));

        private static string Card(string code, string state = "none", string id = "", int level = 5, string extra = "") =>
            "{\"memberId\":\"" + id + "\",\"code\":\"" + code + "\",\"displayName\":\"Nova\",\"handle\":\"Nova#12345\",\"avatarId\":2,\"state\":\"" + state +
            "\",\"profileAvailable\":true,\"level\":" + level + ",\"power\":-1,\"highestLevel\":3,\"levelsCompleted\":3,\"victories\":-1,\"zombies\":10,\"achievements\":-1,\"showOnline\":true,\"updatedAt\":\"2026-11-25T12:00:00.000Z\"" + extra + "}";

        private string Own() => "{\"me\":" + Card("ALN-2222-3333", "self", "", 7) + ",\"privacy\":{\"requests\":\"everyone\",\"searchable\":true,\"showOnline\":" + _showOnline +
                                ",\"visibility\":\"everyone\"},\"createdAt\":\"2026-11-25T12:00:00.000Z\",\"limits\":{\"maxFriends\":50,\"maxOutgoing\":10,\"maxIncoming\":10,\"maxBlocks\":10,\"requestsPerHour\":10,\"requestsPerDay\":30,\"pageSize\":20,\"minName\":3}}";

        private SocialAnswer Answer(string action)
        {
            switch (action)
            {
                case "ensure":
                case "update": return Ok(Own(), action == "ensure" ? _status : "updated");
                case "privacy": return Ok(Own(), "updated");
                case "search": return Ok("{\"results\":[" + Card("ALN-4444-5555") + "],\"nextOffset\":-1,\"kind\":\"name\"}");
                case "profile": return Ok("{\"card\":" + Card("ALN-4444-5555") + ",\"campaignScore\":1490,\"leaderboardRank\":-1}");
                case "overview": return Ok("{\"friends\":[],\"incoming\":[],\"outgoing\":[],\"blocked\":[],\"cards\":[],\"hasProfile\":true}");
                case "cards": return Ok("{\"cards\":[]}");
                default: return Ok("{\"state\":\"none\"}");
            }
        }

        private static SocialAnswer Ok(string data, string reason = "") => new SocialAnswer { status = "ok", reason = reason, dataJson = data };
        private static SocialAnswer No(string reason) => new SocialAnswer { status = "rejected", reason = reason, dataJson = "{}" };
        private static T Run<T>(Task<T> t) { Assert.IsTrue(t.IsCompleted, "must not wait"); return t.GetAwaiter().GetResult(); }
        private static void Run(Task t) { Assert.IsTrue(t.IsCompleted, "must not wait"); t.GetAwaiter().GetResult(); }

        private void Advance(double seconds)
        {
            _now = _now.AddSeconds(seconds);
            _social.Tick();
        }

        private void SignedInAndLoaded()
        {
            _social.Tick(); // ensure
            _social.Tick(); // lists + warm-up
            Assert.IsTrue(_social.Profiles.IsRegistered);
            Assert.IsTrue(_social.Relationships.IsLoaded);
        }

        // ------------------------------------------------------------------ gate + errors

        [Test]
        public void Gate_IsOnOnlyInDevelopment()
        {
            Assert.IsTrue(SocialFeatureGates.IsEnabledFor("development"));
            Assert.IsFalse(SocialFeatureGates.IsEnabledFor("production"));
            Assert.IsFalse(SocialFeatureGates.IsEnabledFor(null));
            Assert.IsFalse(SocialFeatureGates.IsEnabledFor("staging"));
        }

        [Test]
        public void Disabled_NothingIsEverSent()
        {
            TearDown();
            Build(false);
            for (int i = 0; i < 5; i++) Advance(60);
            Assert.AreEqual(SocialErrorCode.FeatureDisabled, Run(_social.OpenAsync()).Error);
            Assert.AreEqual(SocialErrorCode.FeatureDisabled, Run(_social.Relationships.SendAsync("ALN-4444-5555")).Error);
            Assert.AreEqual(SocialServiceState.Disabled, _social.State);
            Assert.AreEqual(0, _backend.Calls.Count);
            Assert.AreEqual(0, _lists.Inits);
        }

        [TestCase("player_unavailable", SocialErrorCode.PlayerNotFound)]
        [TestCase("query_too_short", SocialErrorCode.InvalidSearchQuery)]
        [TestCase("already_friends", SocialErrorCode.AlreadyFriends)]
        [TestCase("request_already_sent", SocialErrorCode.RequestAlreadySent)]
        [TestCase("request_not_found", SocialErrorCode.RequestNotFound)]
        [TestCase("friend_limit", SocialErrorCode.FriendLimitReached)]
        [TestCase("target_friend_limit", SocialErrorCode.FriendLimitReached)]
        [TestCase("pending_limit", SocialErrorCode.PendingRequestLimitReached)]
        [TestCase("target_inbox_full", SocialErrorCode.PendingRequestLimitReached)]
        [TestCase("block_limit", SocialErrorCode.BlockLimitReached)]
        [TestCase("request_rate_limited", SocialErrorCode.RateLimited)]
        [TestCase("privacy_restricted", SocialErrorCode.PrivacyRestricted)]
        [TestCase("self", SocialErrorCode.SelfNotAllowed)]
        [TestCase("blocked_by_you", SocialErrorCode.BlockedByYou)]
        [TestCase("profile_required", SocialErrorCode.ProfileUnavailable)]
        [TestCase("service_unavailable", SocialErrorCode.ServiceUnavailable)]
        [TestCase("unauthenticated", SocialErrorCode.AuthenticationRequired)]
        [TestCase("something_new", SocialErrorCode.UnknownError)]
        public void ServerReasons_BecomeStructuredErrors(string reason, SocialErrorCode expected)
        {
            _backend.Handler = (a, j) => Task.FromResult(No(reason));
            SocialResult r = Run(_social.Relationships.SendAsync("ALN-4444-5555"));
            Assert.AreEqual(expected, r.Error);
            Assert.AreEqual(reason, r.Reason);
        }

        [Test]
        public void EveryServerReason_IsMappedByTheClient()
        {
            string js = File.ReadAllText(Path.Combine(Application.dataPath, "_Game/UGS/CloudCode/galactic_social.js"));
            string[] generic = { "environment_not_enabled", "payload_too_large", "bad_payload", "unknown_action", "invalid_snapshot", "invalid_privacy", "confirmation_required" };
            foreach (Match m in Regex.Matches(js, "fail\\(\"([a-z_]+)\""))
            {
                string reason = m.Groups[1].Value;
                if (Array.IndexOf(generic, reason) >= 0) continue; // programming errors of the client: UnknownError is right
                TearDown();
                SetUp();
                _backend.Handler = (a, j) => Task.FromResult(No(reason));
                Assert.AreNotEqual(SocialErrorCode.UnknownError, Run(_social.Relationships.SendAsync("ALN-4444-5555")).Error, reason);
            }
        }

        [Test]
        public void Snapshot_HasExactlyTheFieldsTheServerAccepts_AndNothingPrivate()
        {
            string json = JsonUtility.ToJson(new SocialSnapshot { session = "s" });
            var fields = new List<string>();
            foreach (Match m in Regex.Matches(json, "\"([A-Za-z]+)\":")) fields.Add(m.Groups[1].Value);
            CollectionAssert.AreEquivalent(new[] { "session", "seq", "avatarId", "displayName", "level", "power", "highestLevel", "levelsCompleted", "victories", "zombies", "achievements" }, fields);
        }

        // ------------------------------------------------------------------ session + registration

        [Test]
        public void SignIn_RegistersOnce_AndLoadsTheBadge()
        {
            Assert.IsNull(_social.Notifications.PendingRequests, "unknown is not zero");
            _lists.In.Add(new FriendEntry("m1", "Zorg#11111"));
            SignedInAndLoaded();
            for (int i = 0; i < 10; i++) Advance(1);
            Assert.AreEqual(1, _backend.Count("ensure"));
            Assert.AreEqual(1, _lists.Inits);
            Assert.AreEqual("ALN-2222-3333", _social.Profiles.FriendCode);
            Assert.AreEqual(1, _social.Notifications.PendingRequests);
            Assert.AreEqual(SocialServiceState.Ready, _social.State);
        }

        [Test]
        public void NobodySignedIn_OrTokenExpired_NothingIsSent()
        {
            TearDown();
            _auth.PlayerId = null;
            _auth.IsAuthorized = false;
            Build(true);
            Advance(100);
            Assert.AreEqual(SocialErrorCode.AuthenticationRequired, Run(_social.Relationships.SendAsync("ALN-4444-5555")).Error);
            Assert.AreEqual(SocialServiceState.SignedOut, _social.State);
            _auth.Switch("player-aaaa"); // known id, token not valid yet
            Advance(100);
            Assert.AreEqual(SocialErrorCode.SessionExpired, Run(_social.Relationships.SendAsync("ALN-4444-5555")).Error);
            Assert.AreEqual(0, _backend.Calls.Count);
        }

        [Test]
        public void ASaveOfAnotherAccount_IsNeverPublished()
        {
            _saveOwner = "player-bbbb";
            for (int i = 0; i < 20; i++) Advance(3);
            Assert.AreEqual(0, _backend.Count("ensure"));
            _saveOwner = "player-aaaa";
            Advance(3);
            Assert.AreEqual(1, _backend.Count("ensure"));
        }

        [Test]
        public void GoogleLink_KeepsThePlayerId_AndTheSession()
        {
            SignedInAndLoaded();
            SocialSession before = _sessions.Current;
            _auth.RaiseSame();
            Assert.AreSame(before, _sessions.Current);
            Assert.AreEqual("ALN-2222-3333", _social.Profiles.FriendCode);
        }

        [Test]
        public void AccountSwitch_ForgetsEverything_AndRegistersTheNewAccount()
        {
            _lists.In.Add(new FriendEntry("m1", "Zorg#11111"));
            _lists.F.Add(new FriendEntry("m2", "Ally#22222"));
            SignedInAndLoaded();
            Run(_social.Profiles.GetAsync("ALN-4444-5555"));
            Run(_social.Directory.SearchAsync("nova", true));
            Assert.AreEqual(1, _social.Directory.Results.Count);
            _auth.Switch("player-bbbb");
            Assert.AreEqual(0, _social.Relationships.Friends.Count);
            Assert.AreEqual(0, _social.Relationships.Incoming.Count);
            Assert.AreEqual(RelationshipState.Unknown, _social.Relationships.StateOf("m2"));
            Assert.IsNull(_social.Notifications.PendingRequests);
            Assert.IsNull(_social.Profiles.Me);
            Assert.IsNull(_social.Profiles.Privacy);
            Assert.IsNull(_social.Profiles.Cache.Find("ALN-4444-5555"));
            Assert.AreEqual(0, _social.Directory.Results.Count);
            Assert.AreEqual(DirectoryState.Idle, _social.Directory.State);
            Assert.AreEqual(1, _lists.Resets);
            Advance(3);
            Assert.AreEqual(1, _backend.Count("ensure"), "the loaded save still belongs to the previous account");
            _saveOwner = "player-bbbb";
            Advance(3);
            Assert.AreEqual(2, _backend.Count("ensure"));
            _auth.Switch(null);
            Assert.AreEqual(SocialServiceState.SignedOut, _social.State);
        }

        [Test]
        public void LateAnswerOfThePreviousAccount_IsDropped()
        {
            var late = new TaskCompletionSource<SocialAnswer>();
            _backend.Handler = (a, j) => a == "ensure" ? late.Task : Task.FromResult(Answer(a));
            _social.Tick();
            _auth.Switch("player-bbbb");
            late.SetResult(Ok(Own(), "created"));
            Assert.IsNull(_social.Profiles.Me, "account A's code must not appear for account B");
            Assert.IsFalse(_social.Profiles.IsRegistered);
            Assert.IsFalse(_store.Data.ContainsKey("player-bbbb"));
        }

        [Test]
        public void FriendCode_IsAvailableOffline_FlaggedStale_PerAccount()
        {
            SignedInAndLoaded();
            _auth.Switch("player-bbbb");
            Assert.IsNull(_social.Profiles.FriendCode);
            _network = false;
            _auth.Switch("player-aaaa");
            Assert.AreEqual("ALN-2222-3333", _social.Profiles.FriendCode);
            Assert.IsTrue(_social.Profiles.Me.IsStale);
            StringAssert.DoesNotContain("player-aaaa", _store.Data["player-aaaa"]);
        }

        // ------------------------------------------------------------------ publishing

        [Test]
        public void Publishes_OnlyWhenSomethingChanged_WithIncreasingSequence()
        {
            SignedInAndLoaded();
            for (int i = 0; i < 10; i++) Advance(40);
            Assert.AreEqual(0, _backend.Count("update"), "unchanged");
            _snapshot.level = 8;
            Advance(40);
            Assert.AreEqual(1, _backend.Count("update"));
            _snapshot.level = 9;
            _social.Profiles.MarkDirty();
            Advance(1);
            Assert.AreEqual(1, _backend.Count("update"), "debounced / minimum gap");
            Advance(25);
            Assert.AreEqual(2, _backend.Count("update"));
            var seqs = new List<int>();
            var ids = new HashSet<string>();
            foreach ((string action, string json) in _backend.Calls)
            {
                if (action != "ensure" && action != "update") continue;
                SocialSnapshot s = JsonUtility.FromJson<SocialSnapshot>(json);
                seqs.Add(s.seq);
                ids.Add(s.session);
            }

            CollectionAssert.IsOrdered(seqs);
            CollectionAssert.AllItemsAreUnique(seqs);
            Assert.AreEqual(1, ids.Count);
        }

        [Test]
        public void InBattle_NothingIsPublished()
        {
            SignedInAndLoaded();
            _social.SetInBattle(true);
            _snapshot.level = 20;
            for (int i = 0; i < 10; i++) Advance(40);
            Assert.AreEqual(0, _backend.Count("update"));
            _social.SetInBattle(false);
            Advance(5);
            Assert.AreEqual(1, _backend.Count("update"));
        }

        [Test]
        public void Registration_BacksOffWhenTheServiceFails_ThenRecovers()
        {
            _backend.Handler = (a, j) => Task.FromException<SocialAnswer>(new SocialBackendException(SocialErrorCode.ServiceUnavailable));
            for (int i = 0; i < 600; i++) Advance(1);
            int tries = _backend.Count("ensure");
            Assert.Less(tries, 12, "10 minutes of outage must not hammer the service");
            Assert.Greater(tries, 3);
            Assert.AreEqual(SocialServiceState.Failed, _social.State);
            _backend.Handler = (a, j) => Task.FromResult(Answer(a));
            for (int i = 0; i < 400 && !_social.Profiles.IsRegistered; i++) Advance(1);
            Assert.IsTrue(_social.Profiles.IsRegistered);
        }

        [Test]
        public void Backoff_GrowsAndIsCapped_WithJitter()
        {
            Assert.AreEqual(3750, SocialGateway.BackoffMilliseconds(0, 5000, 300000, 0f));
            Assert.AreEqual(6250, SocialGateway.BackoffMilliseconds(0, 5000, 300000, 1f));
            Assert.AreEqual(40000, SocialGateway.BackoffMilliseconds(3, 5000, 300000, 0.5f));
            Assert.AreEqual(300000, SocialGateway.BackoffMilliseconds(50, 5000, 300000, 0.5f));
        }

        // ------------------------------------------------------------------ directory

        [TestCase("ALN-2222-3333", DirectoryQueryKind.FriendCode)]
        [TestCase("aln 2222 3333", DirectoryQueryKind.FriendCode)]
        [TestCase("Nova#12345", DirectoryQueryKind.Handle)]
        [TestCase("Nova#", DirectoryQueryKind.Invalid)]
        [TestCase("ab", DirectoryQueryKind.TooShort)]
        [TestCase("Trần", DirectoryQueryKind.Name)]
        [TestCase("đỗ a", DirectoryQueryKind.Name)]
        [TestCase("外星", DirectoryQueryKind.TooShort)]
        [TestCase("<b>x</b>", DirectoryQueryKind.Invalid)]
        [TestCase("", DirectoryQueryKind.Empty)]
        [TestCase("   ", DirectoryQueryKind.Empty)]
        public void Query_Classification(string query, DirectoryQueryKind kind) => Assert.AreEqual(kind, PlayerDirectoryService.Classify(query));

        [Test]
        public void Fold_MatchesTheServer()
        {
            Assert.AreEqual("trandinh", PlayerDirectoryService.Fold("Trần Đình"));
            Assert.AreEqual(PlayerDirectoryService.Fold("Trần"), PlayerDirectoryService.Fold("Trần"), "composed = decomposed");
        }

        [Test]
        public void Search_IsDebounced_AndANewerQueryWins()
        {
            _delayGate = new TaskCompletionSource<bool>();
            Task first = _social.Directory.SearchAsync("nov");
            Assert.AreEqual(DirectoryState.Typing, _social.Directory.State);
            Assert.AreEqual(0, _backend.Count("search"));
            CollectionAssert.Contains(_delays, PlayerDirectoryService.DebounceMilliseconds);
            TaskCompletionSource<bool> firstGate = _delayGate;
            _delayGate = new TaskCompletionSource<bool>();
            Task second = _social.Directory.SearchAsync("nova");
            firstGate.SetResult(true);
            Run(first);
            Assert.AreEqual(0, _backend.Count("search"), "superseded before it was sent");
            _delayGate.SetResult(true);
            Run(second);
            Assert.AreEqual(1, _backend.Count("search"));
            StringAssert.Contains("nova", _backend.Calls[_backend.Calls.Count - 1].json);
            Assert.AreEqual(DirectoryState.Results, _social.Directory.State);
        }

        [Test]
        public void Search_SlowOldAnswer_NeverReplacesTheNewOne()
        {
            var slow = new TaskCompletionSource<SocialAnswer>();
            _backend.Handler = (a, j) => j.Contains("oldname") ? slow.Task : Task.FromResult(Answer(a));
            Task first = _social.Directory.SearchAsync("oldname", true);
            Run(_social.Directory.SearchAsync("nova", true));
            slow.SetResult(Ok("{\"results\":[" + Card("ALN-9999-9999") + "],\"nextOffset\":-1,\"kind\":\"name\"}"));
            Run(first);
            Assert.AreEqual(1, _social.Directory.Results.Count);
            Assert.AreEqual("ALN-4444-5555", _social.Directory.Results[0].FriendCode);
            Assert.AreEqual("nova", _social.Directory.Query);
        }

        [Test]
        public void Search_Pages_Cache_NoResults_AndErrors()
        {
            _backend.Handler = (a, j) => Task.FromResult(j.Contains("\"offset\":20")
                ? Ok("{\"results\":[" + Card("ALN-6666-6666") + "," + Card("ALN-4444-5555") + "],\"nextOffset\":-1,\"kind\":\"name\"}")
                : j.Contains("ghost") ? Ok("{\"results\":[],\"nextOffset\":-1,\"kind\":\"name\"}")
                : j.Contains("limit") ? No("rate_limited")
                : Ok("{\"results\":[" + Card("ALN-4444-5555") + "],\"nextOffset\":20,\"kind\":\"name\"}"));
            Run(_social.Directory.SearchAsync("nova", true));
            Assert.IsTrue(_social.Directory.HasMore);
            Run(_social.Directory.LoadMoreAsync());
            Assert.AreEqual(2, _social.Directory.Results.Count, "no duplicates across pages");
            Assert.IsFalse(_social.Directory.HasMore);
            Run(_social.Directory.SearchAsync("ghost", true));
            Assert.AreEqual(DirectoryState.NoResults, _social.Directory.State);
            int calls = _backend.Calls.Count;
            Run(_social.Directory.SearchAsync("NOVA", true));
            Assert.AreEqual(2, _social.Directory.Results.Count);
            Assert.AreEqual(calls, _backend.Calls.Count, "45 s result cache");
            Run(_social.Directory.SearchAsync("limit", true));
            Assert.AreEqual(SocialErrorCode.RateLimited, _social.Directory.Error);
            calls = _backend.Calls.Count;
            Run(_social.Directory.SearchAsync("limits", true));
            Assert.AreEqual(calls, _backend.Calls.Count, "cooling down");
            Assert.AreNotEqual(SocialErrorCode.RateLimited, Run(_social.Relationships.AcceptAsync("m1")).Error, "a search limit does not stop other actions");
        }

        [Test]
        public void Search_TooShort_IsAHintWhileTyping_AnErrorOnSubmit_NeverSent()
        {
            Run(_social.Directory.SearchAsync("ab"));
            Assert.AreEqual(DirectoryState.Idle, _social.Directory.State);
            Run(_social.Directory.SearchAsync("ab", true));
            Assert.AreEqual(SocialErrorCode.InvalidSearchQuery, _social.Directory.Error);
            Assert.AreEqual(0, _backend.Count("search"));
        }

        [Test]
        public void IdenticalReads_AreJoined()
        {
            var slow = new TaskCompletionSource<SocialAnswer>();
            _backend.Handler = (a, j) => a == "profile" ? slow.Task : Task.FromResult(Answer(a));
            Task<SocialResult<PublicProfile>> x = _social.Profiles.GetAsync("ALN-4444-5555"), y = _social.Profiles.GetAsync("ALN-4444-5555");
            slow.SetResult(Answer("profile"));
            Assert.IsTrue(Run(x).Succeeded);
            Assert.IsTrue(Run(y).Succeeded);
            Assert.AreEqual(1, _backend.Count("profile"));
        }

        // ------------------------------------------------------------------ profiles

        [Test]
        public void Profile_UnavailableIsNull_NotZero()
        {
            PublicProfile p = Run(_social.Profiles.GetAsync("ALN-4444-5555")).Value;
            Assert.AreEqual(5, p.Level);
            Assert.IsNull(p.Power);
            Assert.IsNull(p.Victories);
            Assert.IsNull(p.CampaignRank);
            Assert.AreEqual(1490, p.CampaignScore);
            Assert.AreEqual("12345", p.Tag);
            Assert.IsNull(p.MemberId);
        }

        [Test]
        public void Profile_Cache_Stale_AndDefiniteAnswers()
        {
            Run(_social.Profiles.GetAsync("ALN-4444-5555"));
            Run(_social.Profiles.GetAsync("ALN-4444-5555"));
            Assert.AreEqual(1, _backend.Count("profile"));
            _now = _now.AddMinutes(5);
            _network = false;
            SocialResult<PublicProfile> r = Run(_social.Profiles.GetAsync("ALN-4444-5555"));
            Assert.IsTrue(r.Succeeded && r.IsStale && r.Value.IsStale);
            Assert.AreEqual(SocialErrorCode.NetworkUnavailable, Run(_social.Profiles.GetAsync("ALN-7777-7777")).Error, "nothing is invented");
            _network = true;
            _backend.Handler = (a, j) => Task.FromResult(No("player_unavailable"));
            Assert.AreEqual(SocialErrorCode.PlayerNotFound, Run(_social.Profiles.GetAsync("ALN-4444-5555")).Error, "a definite answer is not hidden by the cache");
            _network = false;
            Assert.AreEqual(SocialErrorCode.NetworkUnavailable, Run(_social.Profiles.GetAsync("ALN-4444-5555")).Error);
        }

        [Test]
        public void TransientReadErrors_AreRetried_MutationsNever()
        {
            int n = 0;
            _backend.Handler = (a, j) => ++n < 3 ? Task.FromException<SocialAnswer>(new SocialBackendException(SocialErrorCode.ServiceUnavailable)) : Task.FromResult(Answer(a));
            Assert.IsTrue(Run(_social.Profiles.GetAsync("ALN-4444-5555")).Succeeded);
            Assert.AreEqual(3, n);
            n = 0;
            Assert.AreEqual(SocialErrorCode.ServiceUnavailable, Run(_social.Relationships.SendAsync("ALN-4444-5555")).Error);
            Assert.AreEqual(1, n);
        }

        [Test]
        public void Cache_IsBounded()
        {
            var cache = new SocialProfileCache();
            for (int i = 0; i < 500; i++) cache.Put(new PublicProfile { FriendCode = "c" + i, MemberId = "m" + i, FetchedUtc = _now.AddSeconds(i) });
            Assert.AreEqual(SocialProfileCache.Capacity, cache.Count);
            Assert.IsNull(cache.Find("c0"));
            Assert.IsNotNull(cache.Find("c499"));
        }

        // ------------------------------------------------------------------ relationships

        [Test]
        public void StateMachine_ActionsPerState()
        {
            Assert.IsTrue(RelationshipRules.IsAllowed(RelationshipState.None, SocialAction.Send));
            Assert.IsFalse(RelationshipRules.IsAllowed(RelationshipState.Friends, SocialAction.Send));
            Assert.AreEqual(0, RelationshipRules.ActionsIn(RelationshipState.Unknown).Count, "unknown offers no buttons");
            Assert.AreEqual(0, RelationshipRules.ActionsIn(RelationshipState.Self).Count);
            CollectionAssert.AreEqual(new[] { SocialAction.Unblock }, RelationshipRules.ActionsIn(RelationshipState.Blocked));
            Assert.AreEqual(SocialErrorCode.None, RelationshipRules.Refusal(RelationshipState.IncomingPending, SocialAction.Send), "reciprocal request = accept");
            Assert.AreEqual(SocialErrorCode.BlockedByYou, RelationshipRules.Refusal(RelationshipState.Blocked, SocialAction.Send));
            foreach (RelationshipState s in Enum.GetValues(typeof(RelationshipState))) Assert.IsNotNull(RelationshipRules.ActionsIn(s));
        }

        [Test]
        public void Accept_GoesThroughTheServerOnly_ThenTheListsAreRead()
        {
            _lists.In.Add(new FriendEntry("m1", "Zorg#11111"));
            SignedInAndLoaded();
            _backend.Handler = (a, j) => Task.FromResult(a == "accept" ? Ok("{\"state\":\"friends\"}", "accepted") : Answer(a));
            _lists.OnRefresh = () => { _lists.In.Clear(); _lists.F.Clear(); _lists.F.Add(new FriendEntry("m1", "Zorg#11111")); };
            Assert.IsTrue(Run(_social.Relationships.AcceptAsync("m1")).Succeeded);
            Assert.AreEqual(0, _lists.DirectWrites);
            Assert.AreEqual(RelationshipState.Friends, _social.Relationships.StateOf("m1"));
            Assert.AreEqual(0, _social.Notifications.PendingRequests);
            StringAssert.DoesNotContain("player-aaaa", _backend.Calls.Find(c => c.action == "accept").json, "the caller id is never sent");
        }

        [Test]
        public void Send_UpdatesTheSearchResult_OnlyAfterTheServerConfirmed()
        {
            SignedInAndLoaded();
            Run(_social.Directory.SearchAsync("nova", true));
            var slow = new TaskCompletionSource<SocialAnswer>();
            _backend.Handler = (a, j) => a == "send" ? slow.Task : Task.FromResult(Answer(a));
            Task<SocialResult> t = _social.Relationships.SendAsync("ALN-4444-5555");
            Assert.IsTrue(_social.Relationships.IsBusy("ALN-4444-5555"));
            Assert.AreEqual(RelationshipState.None, _social.Directory.Results[0].Relationship, "not before the confirmation");
            Assert.AreEqual(SocialErrorCode.Busy, Run(_social.Relationships.SendAsync("ALN-4444-5555")).Error, "double tap");
            slow.SetResult(Ok("{\"state\":\"outgoing\"}", "sent"));
            Assert.IsTrue(Run(t).Succeeded);
            Assert.AreEqual(1, _backend.Count("send"));
            Assert.AreEqual(RelationshipState.OutgoingPending, _social.Directory.Results[0].Relationship);
        }

        [Test]
        public void ImpossibleActions_AreRefusedLocally_UnknownStateAsksTheServer()
        {
            _lists.F.Add(new FriendEntry("m1", "Zorg#11111"));
            Run(_social.Relationships.SendAsync("m1"));
            Assert.AreEqual(1, _backend.Count("send"), "lists not loaded: the server decides");
            SignedInAndLoaded();
            Assert.AreEqual(SocialErrorCode.AlreadyFriends, Run(_social.Relationships.SendAsync("m1")).Error);
            Assert.AreEqual(SocialErrorCode.SelfNotAllowed, Run(_social.Relationships.BlockAsync("player-aaaa")).Error);
            Assert.AreEqual(1, _backend.Count("send"));
        }

        [Test]
        public void Offline_MutationsAreRefused_ListsStay_FlaggedStale()
        {
            _lists.F.Add(new FriendEntry("m1", "Zorg#11111"));
            SignedInAndLoaded();
            _network = false;
            int calls = _backend.Calls.Count;
            Assert.AreEqual(SocialErrorCode.NetworkUnavailable, Run(_social.Relationships.RemoveAsync("m1")).Error);
            Assert.AreEqual(SocialErrorCode.NetworkUnavailable, Run(_social.Relationships.RefreshAsync()).Error);
            Assert.AreEqual(calls, _backend.Calls.Count);
            Assert.AreEqual(1, _social.Relationships.Friends.Count);
            Assert.IsTrue(_social.Relationships.IsStale);
            Assert.AreEqual(SocialServiceState.Offline, _social.State);
            _network = true;
            Assert.IsTrue(Run(_social.Relationships.RefreshAsync()).Succeeded);
            Assert.IsFalse(_social.Relationships.IsStale);
        }

        [Test]
        public void StaleLists_AreReadAgain_WhenTheNetworkReturns_ButNotHammered()
        {
            SignedInAndLoaded();
            _network = false;
            Run(_social.Relationships.RefreshAsync());
            Assert.IsTrue(_social.Relationships.IsStale);
            int before = _lists.Refreshes;
            for (int i = 0; i < 20; i++) Advance(1);
            Assert.AreEqual(before, _lists.Refreshes, "nothing while offline");
            _network = true;
            _lists.FailRefresh = FriendsErrorKind.Network;
            for (int i = 0; i < 30; i++) Advance(1);
            Assert.LessOrEqual(_lists.Refreshes - before, 4);
            _lists.FailRefresh = FriendsErrorKind.None;
            for (int i = 0; i < 12; i++) Advance(1);
            Assert.IsFalse(_social.Relationships.IsStale);
            Assert.AreEqual(SocialServiceState.Ready, _social.State);
        }

        [Test]
        public void ActionOfThePreviousAccount_IsCancelled()
        {
            SignedInAndLoaded();
            var slow = new TaskCompletionSource<SocialAnswer>();
            _backend.Handler = (a, j) => a == "send" ? slow.Task : Task.FromResult(Answer(a));
            Task<SocialResult> t = _social.Relationships.SendAsync("ALN-4444-5555");
            _auth.Switch("player-bbbb");
            slow.SetResult(Ok("{\"state\":\"outgoing\"}", "sent"));
            Assert.AreEqual(SocialErrorCode.OperationCancelled, Run(t).Error);
            Assert.IsFalse(_social.Relationships.IsBusy("ALN-4444-5555"));
        }

        [Test]
        public void ABlock_HidesEverythingElse_AndUnsafeNamesAreNeverShown()
        {
            _lists.B.Add(new FriendEntry("m1", "Zorg#11111"));
            _lists.F.Add(new FriendEntry("m1", "Zorg#11111"));
            _lists.In.Add(new FriendEntry("m1", "Zorg#11111"));
            _lists.F.Add(new FriendEntry("m2", "Admin#00001"));
            _lists.F.Add(new FriendEntry("m2", "Admin#00001"));
            SignedInAndLoaded();
            Assert.AreEqual(RelationshipState.Blocked, _social.Relationships.StateOf("m1"));
            Assert.AreEqual(1, _social.Relationships.Friends.Count);
            Assert.AreEqual(0, _social.Relationships.Incoming.Count);
            StringAssert.DoesNotContain("Admin", _social.Relationships.Friends[0].Name);
        }

        [Test]
        public void StaleList_ServerDisagrees_ListsAreReadAgain()
        {
            _lists.In.Add(new FriendEntry("m1", "Zorg#11111"));
            SignedInAndLoaded();
            _backend.Handler = (a, j) => Task.FromResult(a == "accept" ? No("request_not_found") : Answer(a));
            _lists.OnRefresh = () => _lists.In.Clear();
            Assert.AreEqual(SocialErrorCode.RequestNotFound, Run(_social.Relationships.AcceptAsync("m1")).Error);
            Assert.AreEqual(0, _social.Relationships.Incoming.Count);
            Assert.AreEqual(0, _social.Notifications.PendingRequests);
        }

        [Test]
        public void Cards_AreLoadedInBatchesOf20_AndOnlyOnce()
        {
            for (int i = 0; i < 45; i++) _lists.F.Add(new FriendEntry("m" + i, "Ally#1000" + i));
            SignedInAndLoaded();
            _backend.Handler = (a, j) =>
            {
                if (a != "cards") return Task.FromResult(Answer(a));
                var cards = new List<string>();
                foreach (Match m in Regex.Matches(j, "\"(m[0-9]+)\"")) cards.Add(Card("ALN-" + m.Groups[1].Value, "friends", m.Groups[1].Value));
                return Task.FromResult(Ok("{\"cards\":[" + string.Join(",", cards) + "]}"));
            };
            Run(_social.Relationships.LoadCardsAsync(_social.Relationships.Friends));
            Assert.AreEqual(3, _backend.Count("cards"));
            Assert.IsNotNull(_social.Relationships.Friends[44].Profile);
            Run(_social.Relationships.LoadCardsAsync(_social.Relationships.Friends));
            Assert.AreEqual(3, _backend.Count("cards"));
        }

        [Test]
        public void Alliance_WritesGoThroughTheServer_WithItsOwnErrors()
        {
            SignedInAndLoaded();
            _backend.Handler = (a, j) => Task.FromResult(a == "send" ? No("player_unavailable") : Answer(a));
            Assert.AreEqual(FriendActionStatus.NotFound, _friends.SendRequestAsync("Ghost#12345").GetAwaiter().GetResult().Status);
            Assert.AreEqual(0, _lists.DirectWrites);
            _now = _now.AddMinutes(1);
            _backend.Handler = (a, j) => Task.FromResult(a == "send" ? Ok("{\"state\":\"outgoing\"}", "sent") : Answer(a));
            Assert.IsTrue(_friends.SendRequestAsync("Nova#12345").GetAwaiter().GetResult().Succeeded);
            StringAssert.Contains("Nova#12345", _backend.Calls.Find(c => c.action == "send" && c.json.Contains("Nova")).json);
        }

        // ------------------------------------------------------------------ badge + events

        [Test]
        public void Badge_FollowsLiveEvents_WithoutDoubleCounting()
        {
            var events = new List<SocialEvent>();
            _social.Notifications.Raised += events.Add;
            _lists.In.Add(new FriendEntry("m1", "Zorg#11111"));
            SignedInAndLoaded();
            Assert.AreEqual(0, events.Count, "the first load is not news");
            _lists.In.Add(new FriendEntry("m2", "Mira#22222"));
            _lists.Event();
            _lists.Event(); // duplicate delivery
            Assert.AreEqual(2, _social.Notifications.PendingRequests);
            Assert.AreEqual(1, events.Count);
            Assert.AreEqual(SocialEventKind.RequestReceived, events[0].Kind);
            Assert.AreEqual("m2", events[0].Person.MemberId);
            _lists.In.RemoveAt(0);
            _lists.Event();
            Assert.AreEqual(1, _social.Notifications.PendingRequests);
        }

        [Test]
        public void LiveEventWithoutAName_CountsAtOnce_AnnouncedWhenTheNameIsKnown()
        {
            var events = new List<SocialEvent>();
            _social.Notifications.Raised += events.Add;
            SignedInAndLoaded();
            _lists.In.Add(new FriendEntry("m1", null));
            _lists.Event();
            Assert.AreEqual(1, _social.Notifications.PendingRequests);
            Assert.AreEqual(0, events.Count);
            _lists.In[0] = new FriendEntry("m1", "Zorg#11111");
            _lists.Event();
            _lists.Event();
            Assert.AreEqual(1, events.Count);
            Assert.AreEqual("Zorg", events[0].Person.Name);
        }

        [Test]
        public void Events_RequestAccepted_AfterTheNameIsKnown_RemovalIsSilent()
        {
            var events = new List<SocialEvent>();
            _social.Notifications.Raised += events.Add;
            _lists.Out.Add(new FriendEntry("m1", "Zorg#11111"));
            SignedInAndLoaded();
            _lists.Out.Clear();
            _lists.F.Add(new FriendEntry("m1", null)); // live events carry no profile
            _lists.Event();
            Assert.AreEqual(0, events.Count);
            Assert.AreEqual(RelationshipState.Friends, _social.Relationships.StateOf("m1"));
            _lists.F[0] = new FriendEntry("m1", "Zorg#11111");
            _lists.Event();
            Assert.AreEqual(1, events.Count);
            Assert.AreEqual(SocialEventKind.RequestAccepted, events[0].Kind);
            Assert.AreEqual("Zorg", events[0].Person.Name);
            _lists.F.Clear();
            _lists.Event();
            Assert.AreEqual(1, events.Count);
        }

        [Test]
        public void Reconnect_ReconcilesTheLists()
        {
            SignedInAndLoaded();
            int refreshes = _lists.Refreshes;
            _lists.OnRefresh = () => _lists.In.Add(new FriendEntry("m9", "Late#99999")); // missed while disconnected
            _now = _now.AddMinutes(1);
            _lists.Reconnect();
            Assert.AreEqual(refreshes + 1, _lists.Refreshes);
            Assert.AreEqual(1, _social.Notifications.PendingRequests);
        }

        // ------------------------------------------------------------------ presence

        [Test]
        public void Presence_Menu_Battle_Heartbeat_AndPause()
        {
            SignedInAndLoaded();
            Advance(3);
            Assert.AreEqual(1, _lists.Published.Count);
            Assert.AreEqual(PresenceAvailability.Online, _lists.Published[0].Availability);
            Assert.AreEqual("menu", _lists.Published[0].Activity);
            _social.SetInBattle(true);
            Advance(3);
            Assert.AreEqual("battle", _lists.Published[1].Activity);
            Advance(30);
            Assert.AreEqual(2, _lists.Published.Count, "no traffic without a change");
            Advance(121);
            Assert.AreEqual(3, _lists.Published.Count, "heartbeat");
            Assert.Greater(_lists.Published[2].AtUnixSeconds, _lists.Published[1].AtUnixSeconds);
            _social.SetForeground(false);
            Assert.AreEqual(PresenceAvailability.Offline, _lists.Published[3].Availability, "published at once");
            _social.SetForeground(true);
            Advance(3);
            Assert.AreEqual(PresenceAvailability.Online, _lists.Published[4].Availability);
        }

        [Test]
        public void Presence_Hidden_LeavesNoTrail()
        {
            _showOnline = "false";
            SignedInAndLoaded();
            for (int i = 0; i < 20; i++) Advance(130);
            _social.SetInBattle(true);
            Advance(3);
            _social.SetForeground(false);
            Assert.AreEqual(0, _lists.Published.Count);
        }

        [Test]
        public void Presence_SwitchedOff_PublishesInvisibleOnce()
        {
            SignedInAndLoaded();
            Advance(3);
            _showOnline = "false";
            Run(_social.Profiles.SetPrivacyAsync(new SocialPrivacy(RequestPolicy.Everyone, true, false, ProfileVisibility.Everyone)));
            for (int i = 0; i < 10; i++) Advance(130);
            Assert.AreEqual(2, _lists.Published.Count);
            Assert.AreEqual(PresenceAvailability.Invisible, _lists.Published[1].Availability);
            Assert.AreEqual(string.Empty, _lists.Published[1].Activity);
        }

        [Test]
        public void Presence_NothingBeforeThePreferenceIsKnown()
        {
            _backend.Handler = (a, j) => Task.FromException<SocialAnswer>(new SocialBackendException(SocialErrorCode.ServiceUnavailable));
            Run(_friends.EnsureLoadedAsync());
            for (int i = 0; i < 10; i++) Advance(60);
            Assert.AreEqual(0, _lists.Published.Count);
        }

        [Test]
        public void FriendPresence_OldHeartbeat_IsUnknown_NotOnline()
        {
            _lists.F.Add(new FriendEntry("m1", "Zorg#11111"));
            SignedInAndLoaded();
            long at = new DateTimeOffset(_now).ToUnixTimeSeconds();
            _lists.Records["m1"] = new PresenceRecord(PresenceAvailability.Online, "battle", at);
            _lists.PresenceEvent();
            Assert.AreEqual(SocialPresence.InBattle, _social.Relationships.Friends[0].Presence);
            _now = _now.AddMinutes(6);
            Assert.AreEqual(SocialPresence.Unknown, _social.Presence.Of("m1"), "a killed app stays ONLINE on the service");
            _lists.Records["m1"] = new PresenceRecord(PresenceAvailability.Online, null, 0);
            Assert.AreEqual(SocialPresence.Unknown, _social.Presence.Of("m1"));
            _lists.Records["m1"] = new PresenceRecord(PresenceAvailability.Offline, null, 0);
            Assert.AreEqual(SocialPresence.Offline, _social.Presence.Of("m1"));
            Assert.AreEqual(SocialPresence.Unknown, _social.Presence.Of("stranger"));
            // Friends Premium V2: "Show Online Status" off publishes Invisible - never shown as Offline
            _lists.Records["m1"] = new PresenceRecord(PresenceAvailability.Invisible, null, 0);
            Assert.AreEqual(SocialPresence.Unknown, _social.Presence.Of("m1"));
        }

        [Test]
        public void Presence_AccountSwitch_PublishesForTheNewAccountOnlyAfterItsPreference()
        {
            SignedInAndLoaded();
            Advance(3);
            Assert.AreEqual(1, _lists.Published.Count);
            _auth.Switch("player-bbbb");
            Advance(3);
            Advance(3);
            Assert.AreEqual(1, _lists.Published.Count, "B's save and preference are not known yet");
            _saveOwner = "player-bbbb";
            Advance(3);
            Advance(3);
            Advance(3);
            Assert.AreEqual(2, _lists.Published.Count);
        }

        [Test]
        public void FriendPresence_AgesWithoutAnyEvent_AndIsUnknownWhileOffline()
        {
            _lists.F.Add(new FriendEntry("m1", "Zorg#11111"));
            SignedInAndLoaded();
            _lists.Records["m1"] = new PresenceRecord(PresenceAvailability.Online, "menu", new DateTimeOffset(_now).ToUnixTimeSeconds());
            _lists.PresenceEvent();
            int changes = 0;
            _social.Relationships.Changed += () => changes++;
            Advance(20);
            Assert.AreEqual(0, changes, "no noise while nothing changes");
            Advance(301);
            Assert.AreEqual(SocialPresence.Unknown, _social.Relationships.Friends[0].Presence);
            Assert.AreEqual(1, changes);
            _lists.Records["m1"] = new PresenceRecord(PresenceAvailability.Offline, null, 0);
            Assert.AreEqual(SocialPresence.Offline, _social.Presence.Of("m1"));
            _network = false;
            Assert.AreEqual(SocialPresence.Unknown, _social.Presence.Of("m1"));
        }

        [Test]
        public void SwitchStarting_PublishesOffline_OnlyForAVisiblePlayer()
        {
            SignedInAndLoaded();
            Advance(3);
            _social.Presence.PublishOfflineNow();
            Assert.AreEqual(PresenceAvailability.Offline, _lists.Published[_lists.Published.Count - 1].Availability);
            int n = _lists.Published.Count;
            _social.Presence.PublishOfflineNow();
            Assert.AreEqual(n, _lists.Published.Count, "once");
            Advance(3);
            Assert.AreEqual(PresenceAvailability.Online, _lists.Published[_lists.Published.Count - 1].Availability, "the switch was cancelled");
            TearDown();
            SetUp();
            _showOnline = "false";
            SignedInAndLoaded();
            _social.Presence.PublishOfflineNow();
            Assert.AreEqual(0, _lists.Published.Count);
        }

        [Test]
        public void Presence_FailedPublish_BacksOff()
        {
            _lists.FailPublish = new FriendsBackendException(FriendsErrorKind.Network);
            SignedInAndLoaded();
            for (int i = 0; i < 30; i++) Advance(1);
            _lists.FailPublish = null;
            Assert.AreEqual(0, _lists.Published.Count);
            for (int i = 0; i < 60; i++) Advance(1);
            Assert.AreEqual(1, _lists.Published.Count);
        }
    }
}
