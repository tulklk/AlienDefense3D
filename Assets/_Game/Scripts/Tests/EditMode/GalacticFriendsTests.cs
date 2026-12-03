using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AlienDefense.Leaderboards;
using AlienDefense.Online.Authentication;
using AlienDefense.Online.Friends;
using AlienDefense.Online.Identity;
using AlienDefense.Online.Leaderboards;
using NUnit.Framework;

namespace AlienDefense.Tests.EditMode
{
    /// <summary>Galactic Alliance: friend codes, spam guard, error mapping, lazy loading, account switch, and the
    /// friends ranking (real scores of real friends, ranked inside the alliance).</summary>
    public class GalacticFriendsTests
    {
        private sealed class Auth : IPlayerAuthenticationService
        {
            public PlayerAuthState State => PlayerAuthState.AuthenticatedAnonymous;
            public string PlayerId { get; set; } = "me-0001";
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
            public Task InitializeAsync() => Task.CompletedTask;
            public Task<bool> SignInAnonymouslyAsync() => Task.FromResult(true);
            public Task<bool> RetryAsync() => Task.FromResult(true);
            public bool IsProviderAvailable(string providerKey) => false;
            public bool IsLinkedTo(string providerKey) => false;
            public Task<AccountLinkResult> LinkProviderAsync(string providerKey) => Task.FromResult(AccountLinkResult.ProviderUnavailable);
        }

        private sealed class Names : IPlayerDisplayNameService
        {
            public string CommanderName => "Bongo";
            public string OnlineFullName => "Bongo#53239";
            public string NameTag => "53239";
            public NameSyncState SyncState => NameSyncState.Online;
            public bool IsRenaming => false;
            public bool HasUnpublishedLocalName => false;
            public event Action NameChanged { add { } remove { } }
            public Task RefreshAsync() => Task.CompletedTask;
            public Task<NameChangeResult> RenameAsync(string rawName) => Task.FromResult(new NameChangeResult(NameChangeStatus.Unchanged, null));
            public CommanderNameIssue Validate(string rawName, out string normalized) => CommanderNamePolicy.Validate(rawName, out normalized);
        }

        private sealed class Backend : IFriendsBackend
        {
            public readonly List<FriendEntry> F = new List<FriendEntry>(), In = new List<FriendEntry>(), Out = new List<FriendEntry>(), B = new List<FriendEntry>();
            public int Inits, Sends;
            public FriendsErrorKind FailWith = FriendsErrorKind.None;
            public bool IsInitialized { get; private set; }
            public IReadOnlyList<FriendEntry> Friends => F;
            public IReadOnlyList<FriendEntry> IncomingRequests => In;
            public IReadOnlyList<FriendEntry> OutgoingRequests => Out;
            public IReadOnlyList<FriendEntry> Blocked => B;
            public event Action Changed;

            private Task Do(Action a)
            {
                if (FailWith != FriendsErrorKind.None) return Task.FromException(new FriendsBackendException(FailWith));
                a();
                Changed?.Invoke();
                return Task.CompletedTask;
            }

            public Task InitializeAsync() => Do(() => { Inits++; IsInitialized = true; });
            public Task RefreshAsync() => Do(() => { });
            public Task SendRequestByNameAsync(string fullName) => Do(() => { Sends++; Out.Add(new FriendEntry("id-" + fullName, fullName)); });
            public Task AcceptAsync(string memberId) => Do(() => { var e = In.Find(x => x.MemberId == memberId); In.Remove(e); F.Add(e); });
            public Task DeclineAsync(string memberId) => Do(() => In.RemoveAll(x => x.MemberId == memberId));
            public Task CancelOutgoingAsync(string memberId) => Do(() => Out.RemoveAll(x => x.MemberId == memberId));
            public Task RemoveFriendAsync(string memberId) => Do(() => F.RemoveAll(x => x.MemberId == memberId));
            public Task BlockAsync(string memberId) => Do(() => { F.RemoveAll(x => x.MemberId == memberId); B.Add(new FriendEntry(memberId, "x")); });
            public Task UnblockAsync(string memberId) => Do(() => B.RemoveAll(x => x.MemberId == memberId));
        }

        private Auth _auth;
        private Backend _backend;
        private DateTime _now;
        private GalacticFriendsService _svc;

        [SetUp]
        public void SetUp()
        {
            _auth = new Auth();
            _backend = new Backend();
            _now = new DateTime(2026, 11, 23, 10, 0, 0, DateTimeKind.Utc);
            _svc = new GalacticFriendsService(_auth, _backend, new Names(), () => _now);
        }

        private T Run<T>(Task<T> t) => t.GetAwaiter().GetResult();

        [Test]
        public void NothingLoads_UntilTheAllianceIsOpened_ThenOncePerPlayer()
        {
            Assert.AreEqual(FriendsState.Idle, _svc.State);
            Assert.AreEqual(0, _backend.Inits);
            _svc.EnsureLoadedAsync().GetAwaiter().GetResult();
            _svc.EnsureLoadedAsync().GetAwaiter().GetResult();
            Assert.AreEqual(FriendsState.Ready, _svc.State);
            Assert.AreEqual(1, _backend.Inits);
            _auth.Switch("other-0002");
            Assert.AreEqual(FriendsState.Idle, _svc.State, "another account reloads its own lists");
        }

        [TestCase("Zorg#12345", true)]
        [TestCase("Old_Name#1234", true)]
        [TestCase("Zorg", false)]
        [TestCase("#12345", false)]
        [TestCase("Zorg#12ab5", false)]
        [TestCase("has space#12345", false)]
        public void FriendCode_Format(string code, bool ok) => Assert.AreEqual(ok, GalacticFriendsService.IsValidCode(code));

        [Test]
        public void MyCode_IsThePublicNameWithTag_NeverThePlayerId()
        {
            Assert.AreEqual("Bongo#53239", _svc.MyFriendCode);
            StringAssert.DoesNotContain(_auth.PlayerId, _svc.MyFriendCode);
        }

        [Test]
        public void SendRequest_RefusesSelf_Invalid_Duplicates_AndSpam()
        {
            _svc.EnsureLoadedAsync().GetAwaiter().GetResult();
            Assert.AreEqual(FriendActionStatus.Self, Run(_svc.SendRequestAsync("bongo#53239")).Status);
            Assert.AreEqual(FriendActionStatus.InvalidCode, Run(_svc.SendRequestAsync("not a code")).Status);
            Assert.AreEqual(FriendActionStatus.Done, Run(_svc.SendRequestAsync("Zorg#12345")).Status);
            Assert.AreEqual(FriendActionStatus.AlreadyRequested, Run(_svc.SendRequestAsync("Zorg#12345")).Status);
            Assert.AreEqual(FriendActionStatus.RateLimited, Run(_svc.SendRequestAsync("Mira#11111")).Status, "3 s gap");
            for (int i = 0; i < GalacticFriendsService.MaxRequestsPerHour - 1; i++)
            {
                _now = _now.AddSeconds(5);
                Assert.AreEqual(FriendActionStatus.Done, Run(_svc.SendRequestAsync("Ally" + i + "#1000" + i)).Status);
            }

            _now = _now.AddSeconds(5);
            Assert.AreEqual(FriendActionStatus.RateLimited, Run(_svc.SendRequestAsync("Late#99999")).Status, "10 per hour");
            Assert.AreEqual(GalacticFriendsService.MaxRequestsPerHour, _backend.Sends);
        }

        [Test]
        public void AcceptDeclineRemoveBlock_UpdateTheLists()
        {
            _backend.In.Add(new FriendEntry("a1", "Ally#11111"));
            _backend.In.Add(new FriendEntry("a2", "Spam#22222"));
            _svc.EnsureLoadedAsync().GetAwaiter().GetResult();
            Assert.IsTrue(Run(_svc.AcceptAsync("a1")).Succeeded);
            Assert.IsTrue(Run(_svc.DeclineAsync("a2")).Succeeded);
            Assert.AreEqual(1, _svc.Friends.Count);
            Assert.AreEqual(0, _svc.IncomingRequests.Count);
            Assert.IsTrue(Run(_svc.BlockAsync("a1")).Succeeded);
            Assert.AreEqual(0, _svc.Friends.Count);
            Assert.AreEqual(1, _svc.Blocked.Count);
            Assert.IsTrue(Run(_svc.UnblockAsync("a1")).Succeeded);
            Assert.AreEqual(0, _svc.Blocked.Count);
        }

        [Test]
        public void ServerErrors_MapToClearMessages()
        {
            _svc.EnsureLoadedAsync().GetAwaiter().GetResult();
            _backend.FailWith = FriendsErrorKind.NotFound;
            Assert.AreEqual(FriendActionStatus.NotFound, Run(_svc.SendRequestAsync("Ghost#12345")).Status);
            _now = _now.AddMinutes(1);
            _backend.FailWith = FriendsErrorKind.Network;
            Assert.AreEqual(FriendActionStatus.Offline, Run(_svc.SendRequestAsync("Ghost#12346")).Status);
            Assert.IsFalse(_svc.IsBusy);
        }

        [Test]
        public void ServiceDisabled_OrOffline_IsAState_NotACrash()
        {
            _backend.FailWith = FriendsErrorKind.ServiceDisabled;
            _svc.EnsureLoadedAsync().GetAwaiter().GetResult();
            Assert.AreEqual(FriendsState.Disabled, _svc.State);
            var offline = new GalacticFriendsService(new Auth { IsAuthorized = false }, new Backend(), new Names());
            offline.EnsureLoadedAsync().GetAwaiter().GetResult();
            Assert.AreEqual(FriendsState.Offline, offline.State);
            Assert.AreEqual(FriendActionStatus.Offline, Run(offline.SendRequestAsync("Zorg#12345")).Status);
        }

        [Test]
        public void PendingOutgoingRequests_AreCapped()
        {
            _svc.EnsureLoadedAsync().GetAwaiter().GetResult();
            for (int i = 0; i < GalacticFriendsService.MaxPendingOutgoing; i++) _backend.Out.Add(new FriendEntry("p" + i, "Pending" + i + "#1000" + (i % 10)));
            Assert.AreEqual(FriendActionStatus.RateLimited, Run(_svc.SendRequestAsync("Fresh#12345")).Status);
            Assert.AreEqual(0, _backend.Sends);
        }

        private sealed class SwitchingBackend : IFriendsBackend
        {
            public Auth AuthToSwitch;
            public bool IsInitialized => true;
            public IReadOnlyList<FriendEntry> Friends => new List<FriendEntry>();
            public IReadOnlyList<FriendEntry> IncomingRequests => new List<FriendEntry> { new FriendEntry("a1", "Ally#11111") };
            public IReadOnlyList<FriendEntry> OutgoingRequests => new List<FriendEntry>();
            public IReadOnlyList<FriendEntry> Blocked => new List<FriendEntry>();
            public event Action Changed { add { } remove { } }
            public Task InitializeAsync() => Task.CompletedTask;
            public Task RefreshAsync() => Task.CompletedTask;
            public Task SendRequestByNameAsync(string fullName) => Task.CompletedTask;
            public Task AcceptAsync(string memberId)
            {
                AuthToSwitch.Switch("other-0002"); // the account changes while the request is in flight
                return Task.CompletedTask;
            }

            public Task DeclineAsync(string memberId) => Task.CompletedTask;
            public Task CancelOutgoingAsync(string memberId) => Task.CompletedTask;
            public Task RemoveFriendAsync(string memberId) => Task.CompletedTask;
            public Task BlockAsync(string memberId) => Task.CompletedTask;
            public Task UnblockAsync(string memberId) => Task.CompletedTask;
        }

        [Test]
        public void AccountSwitchDuringAnAction_ResultIsNotReportedAsSuccess_AndStateResets()
        {
            var backend = new SwitchingBackend { AuthToSwitch = _auth };
            var svc = new GalacticFriendsService(_auth, backend, new Names(), () => _now);
            svc.EnsureLoadedAsync().GetAwaiter().GetResult();
            FriendActionResult r = Run(svc.AcceptAsync("a1"));
            Assert.AreEqual(FriendActionStatus.Failed, r.Status);
            Assert.AreEqual(FriendsState.Idle, svc.State, "the new account reloads its own alliance");
        }

        [Test]
        public void FriendsRanking_RanksInsideTheAlliance_FriendsWithoutScoreLast()
        {
            var page = new LeaderboardPage();
            var scored = new List<RemoteScoreEntry>
            {
                new RemoteScoreEntry("a1", 7, 1400, DateTime.UtcNow, null, "Ally#11111"),
                new RemoteScoreEntry("me-0001", 0, 1490, DateTime.UtcNow, null, "Bongo#53239"),
                new RemoteScoreEntry("bad", 3, 3000, DateTime.UtcNow, null, "Admin#00001"),
            };
            var friends = new List<FriendEntry> { new FriendEntry("a1", "Ally#11111"), new FriendEntry("bad", "Admin#00001"), new FriendEntry("new1", "Rookie#44444") };
            FriendsLeaderboardProvider.Build(page, scored, friends, "me-0001");
            Assert.AreEqual(4, page.Entries.Count);
            Assert.AreEqual(1, page.Entries[0].Rank);
            Assert.AreEqual(3000, page.Entries[0].Score);
            StringAssert.StartsWith("Commander-", page.Entries[0].DisplayName, "unsafe names never shown");
            Assert.AreEqual("Bongo", page.Entries[1].DisplayName);
            Assert.IsTrue(page.Entries[1].IsCurrentPlayer);
            Assert.AreSame(page.Entries[1], page.PlayerEntry);
            Assert.AreEqual(3, page.Entries[2].Rank, "alliance position, not the global rank 7");
            Assert.AreEqual(0, page.Entries[3].Rank, "friend with no score yet: listed last, unranked");
            Assert.AreEqual("Rookie", page.Entries[3].DisplayName);
        }
    }
}
