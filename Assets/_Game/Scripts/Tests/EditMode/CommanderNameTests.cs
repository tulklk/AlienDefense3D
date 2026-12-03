using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using AlienDefense.Online.Authentication;
using AlienDefense.Online.Identity;
using AlienDefense.Save;
using NUnit.Framework;

namespace AlienDefense.Tests.EditMode
{
    /// <summary>Commander name rules + PlayerDisplayNameService (one name for Account Center, Profile and Rankings),
    /// with an in-memory Player Names backend: no network.</summary>
    public class CommanderNameTests
    {
        private const string PlayerA = "9CfFFSEA9ZScbPyRLuuo66zCG4sj";
        private const string PlayerB = "BBBBBBBBBBBBBBBBBBBBBBBBB0001";

        private sealed class Auth : IPlayerAuthenticationService
        {
            public PlayerAuthState State { get; set; } = PlayerAuthState.AuthenticatedAnonymous;
            public string PlayerId { get; set; } = PlayerA;
            public bool IsAuthorized { get; set; } = true;
            public string EnvironmentName => "development";
            public bool HasCachedSession => true;
            public bool IsAnonymous => true;
            public bool IsBusy => false;
            public AuthError LastError => default;
            public float SecondsUntilAutoRetry => -1f;
            public event Action<PlayerAuthState> StateChanged;
            public event Action<string> PlayerIdChanged;

            public void Switch(string id)
            {
                PlayerId = id;
                PlayerIdChanged?.Invoke(id);
                StateChanged?.Invoke(State);
            }

            public Task InitializeAsync() => Task.CompletedTask;
            public Task<bool> SignInAnonymouslyAsync() => Task.FromResult(true);
            public Task<bool> RetryAsync() => Task.FromResult(true);
            public bool IsProviderAvailable(string providerKey) => false;
            public bool IsLinkedTo(string providerKey) => false;
            public Task<AccountLinkResult> LinkProviderAsync(string providerKey) => Task.FromResult(AccountLinkResult.ProviderUnavailable);
        }

        private sealed class Backend : IPlayerNameBackend
        {
            public readonly Dictionary<string, string> Names = new Dictionary<string, string>();
            public Func<string> CurrentPlayer;
            public PlayerNameErrorKind FailWith = PlayerNameErrorKind.None;
            public int Updates;

            public Task<string> GetNameAsync()
            {
                if (FailWith != PlayerNameErrorKind.None) return Task.FromException<string>(new PlayerNameException(FailWith, 0));
                Names.TryGetValue(CurrentPlayer(), out string name);
                return Task.FromResult(name ?? "AutoName#1000");
            }

            public Task<string> UpdateNameAsync(string baseName)
            {
                if (FailWith != PlayerNameErrorKind.None) return Task.FromException<string>(new PlayerNameException(FailWith, 0));
                Updates++;
                string full = baseName + "#4242";
                Names[CurrentPlayer()] = full;
                return Task.FromResult(full);
            }
        }

        private sealed class MemoryCache : IPlayerNameCache
        {
            public readonly Dictionary<string, string> Names = new Dictionary<string, string>();
            public readonly Dictionary<string, long[]> Renames = new Dictionary<string, long[]>();
            public string Load(string playerId) => playerId != null && Names.TryGetValue(playerId, out string n) ? n : null;
            public void Save(string playerId, string fullName) => Names[playerId] = fullName;
            public long[] LoadRenameHistory(string playerId) => playerId != null && Renames.TryGetValue(playerId, out long[] t) ? t : Array.Empty<long>();
            public void SaveRenameHistory(string playerId, long[] utcTicks) => Renames[playerId] = utcTicks;
            public string Mirrored;
            public string LoadMirroredLocalName() => Mirrored;
            public void SaveMirroredLocalName(string name) => Mirrored = name;
        }

        private string _dir;
        private PlayerProfileService _profile;
        private Auth _auth;
        private Backend _backend;
        private MemoryCache _cache;
        private DateTime _now;

        [SetUp]
        public void SetUp()
        {
            _dir = GalacticTestUtil.NewDirectory("commander_names");
            Directory.CreateDirectory(_dir);
            _profile = GalacticTestUtil.CreateProfile(_dir);
            _auth = new Auth();
            _backend = new Backend();
            _backend.CurrentPlayer = () => _auth.PlayerId;
            _backend.Names[PlayerA] = "SoftWavingBongo#53239";
            _cache = new MemoryCache();
            _now = new DateTime(2026, 11, 23, 10, 0, 0, DateTimeKind.Utc);
        }

        [TearDown]
        public void TearDown()
        {
            try { Directory.Delete(_dir, true); } catch (Exception) { /* temp folder */ }
        }

        private PlayerDisplayNameService Create() => new PlayerDisplayNameService(_auth, _backend, _profile, _cache, () => _now);

        // ------------------------------------------------------------------ policy

        [TestCase("Bongo", CommanderNameIssue.None)]
        [TestCase("Alien_Tu_2026", CommanderNameIssue.None)]
        [TestCase("  Zork  ", CommanderNameIssue.None)]
        [TestCase("", CommanderNameIssue.Empty)]
        [TestCase("ab", CommanderNameIssue.TooShort)]
        [TestCase("ABCDEFGHIJKLMNOPQ", CommanderNameIssue.TooLong)]
        [TestCase("Commander Tu", CommanderNameIssue.InvalidCharacters)]
        [TestCase("Tùng_VN", CommanderNameIssue.InvalidCharacters)]
        [TestCase("12345", CommanderNameIssue.NeedsLetter)]
        [TestCase("Adm1n_Team", CommanderNameIssue.Reserved)]
        [TestCase("OfficialSupport", CommanderNameIssue.Reserved)]
        [TestCase("FreeGems4U", CommanderNameIssue.Inappropriate)]
        [TestCase("Community", CommanderNameIssue.None)]
        [TestCase("Skyscraper", CommanderNameIssue.None)]
        public void Policy_Validates(string raw, CommanderNameIssue expected)
        {
            Assert.AreEqual(expected, CommanderNamePolicy.Validate(raw, out _));
        }

        [Test]
        public void Policy_SplitsTag_AndFiltersUnsafeNamesForDisplay()
        {
            Assert.AreEqual("SoftWavingBongo", CommanderNamePolicy.BaseName("SoftWavingBongo#53239"));
            Assert.AreEqual("53239", CommanderNamePolicy.NameTag("SoftWavingBongo#53239"));
            Assert.AreEqual("SoftWavingBongo", CommanderNamePolicy.SafeDisplayName("SoftWavingBongo#53239", PlayerA));
            Assert.AreEqual("Commander-G4SJ", CommanderNamePolicy.SafeDisplayName("Admin#0001", PlayerA), "impersonation -> alias");
            Assert.AreEqual("Commander-G4SJ", CommanderNamePolicy.SafeDisplayName(null, PlayerA), "no name -> alias");
            Assert.AreEqual("Commander-G4SJ", CommanderNamePolicy.SafeDisplayName("<color=red>x</color>#1", PlayerA), "markup never reaches TMP");
        }

        // ------------------------------------------------------------------ service

        [Test]
        public void SignedIn_ReadsOnlineName_AndAdoptsItOverTheDefaultLocalName()
        {
            StringAssert.StartsWith("UFO_Pilot_", _profile.DisplayName);
            var names = Create();
            Assert.AreEqual(NameSyncState.Online, names.SyncState);
            Assert.AreEqual("SoftWavingBongo", names.CommanderName);
            Assert.AreEqual("53239", names.NameTag);
            Assert.AreEqual("SoftWavingBongo", _profile.DisplayName, "default local name mirrors the online one");
            Assert.AreEqual("SoftWavingBongo#53239", _cache.Load(PlayerA));
        }

        [Test]
        public void CustomLocalName_IsNeverOverwritten_AndReportedAsUnpublished()
        {
            Assert.IsTrue(_profile.TrySetDisplayName("My Custom Name", out _));
            var names = Create();
            Assert.AreEqual("My Custom Name", _profile.DisplayName);
            Assert.IsTrue(names.HasUnpublishedLocalName);
            Assert.AreEqual("My Custom Name", names.CommanderName, "the player's own choice is shown until they publish");
            Assert.AreEqual(0, _backend.Updates, "the online name is never changed without the player");
        }

        [Test]
        public void Rename_UpdatesOnlineName_Mirror_AndRaisesEvent()
        {
            var names = Create();
            int events = 0;
            names.NameChanged += () => events++;
            NameChangeResult r = names.RenameAsync("Zorgon_7").GetAwaiter().GetResult();
            Assert.AreEqual(NameChangeStatus.Changed, r.Status, r.Message);
            Assert.AreEqual("Zorgon_7", names.CommanderName);
            Assert.AreEqual("4242", names.NameTag);
            Assert.AreEqual("Zorgon_7", _profile.DisplayName);
            Assert.Greater(events, 0);
        }

        [Test]
        public void Rename_InvalidOrOffline_ChangesNothing()
        {
            var names = Create();
            Assert.AreEqual(NameChangeStatus.Invalid, names.RenameAsync("bad name").GetAwaiter().GetResult().Status);
            _auth.IsAuthorized = false;
            Assert.AreEqual(NameChangeStatus.Offline, names.RenameAsync("GoodName").GetAwaiter().GetResult().Status);
            Assert.AreEqual(0, _backend.Updates);
            Assert.AreEqual("SoftWavingBongo", names.CommanderName);
        }

        [Test]
        public void Rename_IsRateLimited_PerMinuteAndPerDay()
        {
            var names = Create();
            Assert.AreEqual(NameChangeStatus.Changed, names.RenameAsync("NameOne").GetAwaiter().GetResult().Status);
            Assert.AreEqual(NameChangeStatus.RateLimited, names.RenameAsync("NameTwo").GetAwaiter().GetResult().Status, "60 s gap");
            _now = _now.AddMinutes(2);
            Assert.AreEqual(NameChangeStatus.Changed, names.RenameAsync("NameTwo").GetAwaiter().GetResult().Status);
            _now = _now.AddMinutes(2);
            Assert.AreEqual(NameChangeStatus.Changed, names.RenameAsync("NameThree").GetAwaiter().GetResult().Status);
            _now = _now.AddMinutes(2);
            Assert.AreEqual(NameChangeStatus.RateLimited, names.RenameAsync("NameFour").GetAwaiter().GetResult().Status, "3 per day");
            _now = _now.AddDays(1);
            Assert.AreEqual(NameChangeStatus.Changed, names.RenameAsync("NameFour").GetAwaiter().GetResult().Status);
            Assert.AreEqual(4, _backend.Updates);
        }

        [Test]
        public void ServerErrors_AreReportedWithoutChangingTheName()
        {
            var names = Create();
            _backend.FailWith = PlayerNameErrorKind.Network;
            NameChangeResult r = names.RenameAsync("Offliner").GetAwaiter().GetResult();
            Assert.AreEqual(NameChangeStatus.Offline, r.Status);
            Assert.AreEqual("SoftWavingBongo", names.CommanderName);
            Assert.IsFalse(names.IsRenaming);
        }

        [Test]
        public void OfflineStart_ShowsThisAccountsCachedName_NeverAnotherAccounts()
        {
            _cache.Save(PlayerA, "SoftWavingBongo#53239");
            _cache.Save(PlayerB, "OtherCommander#1111");
            _auth.IsAuthorized = false;
            _auth.State = PlayerAuthState.Offline;
            var names = Create();
            Assert.AreEqual(NameSyncState.Cached, names.SyncState);
            Assert.AreEqual("SoftWavingBongo", names.CommanderName);

            _auth.IsAuthorized = true;
            _backend.Names[PlayerB] = "OtherCommander#1111";
            _auth.Switch(PlayerB);
            Assert.AreEqual("OtherCommander", names.CommanderName);
            Assert.AreEqual("1111", names.NameTag);
        }

        [Test]
        public void AccountSwitch_ReplacesAMirroredLocalName_ButNotATypedOne()
        {
            var names = Create();
            Assert.AreEqual("SoftWavingBongo", _profile.DisplayName, "A mirrored");
            _backend.Names[PlayerB] = "OtherCommander#1111";
            _auth.Switch(PlayerB);
            Assert.IsFalse(names.HasUnpublishedLocalName, "A's mirrored name is not B's typed name");
            Assert.AreEqual("OtherCommander", names.CommanderName);
            Assert.AreEqual("OtherCommander", _profile.DisplayName);
        }
    }
}
