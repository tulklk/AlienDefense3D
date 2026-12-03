using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using AlienDefense.Online.Accounts;
using AlienDefense.Online.Authentication;
using AlienDefense.Online.Identity;
using AlienDefense.Save;
using NUnit.Framework;

namespace AlienDefense.Tests.EditMode
{
    /// <summary>GALACTIC IDENTITY 10 Phase 1: account-bound save (A/B + environment isolation, legacy migration rules,
    /// idempotency, owner mismatch, corruption), the coordinator (bind on Player ID change, epoch, gates, switch),
    /// Google display name rules, guest names and public-name consent. Temp folders only - never the real save.</summary>
    public sealed class GalacticIdentity10Tests
    {
        private string _dir;
        private SynchronizationContext _previous;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "ad_gi10_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _previous = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);
        }

        [TearDown]
        public void TearDown()
        {
            SynchronizationContext.SetSynchronizationContext(_previous);
            try { Directory.Delete(_dir, true); } catch (Exception) { /* temp */ }
        }

        private static PlayerProfileSaveData Fresh(int coins = 0)
        {
            var d = new PlayerProfileSaveData { SaveVersion = SaveConstants.CurrentSaveVersion, ProfileId = Guid.NewGuid().ToString("N"), DisplayName = "UFO_Pilot_ABC123", MetaCurrency = coins };
            SaveValidator.ValidateAndRepair(d);
            return d;
        }

        private static PlayerProfileSaveData Load(SaveService s)
        {
            Assert.IsTrue(s.TryLoadExisting(out PlayerProfileSaveData d));
            return d;
        }

        private void WriteLegacy(int coins, string pendingRunOwner = null)
        {
            PlayerProfileSaveData d = Fresh(coins);
            d.RewardTransactions.Add("gsr:v1:tier:2:legacy");
            if (pendingRunOwner != null) d.Leaderboard.PendingSubmissions.Add(new RunRecordSaveData { RunId = "run-legacy", OwnerPlayerId = pendingRunOwner });
            Assert.IsTrue(new SaveService(new SaveFileRepository(_dir)).RequestSave(d));
        }

        // ================================================================== account-bound save

        [Test]
        public void TwoAccounts_HaveSeparateSaves_AndSwitchingBackRestoresEach()
        {
            var store = new AccountSaveStore(_dir, "development");
            SaveService startup = store.OpenStartup();
            Assert.AreEqual(AccountSlotKind.Pending, store.CurrentKind);
            PlayerProfileSaveData pending = Fresh(100);
            startup.RequestSave(pending);

            Assert.AreEqual(AccountBindResult.ClaimedPending, store.Bind("player-A", pending, () => Fresh(), out SaveService sa, out PlayerProfileSaveData a));
            Assert.AreSame(pending, a);
            a.MetaCurrency = 777;
            a.Gems = 55;
            a.Inventory.Add(new MetaItemStackSaveData { ItemId = "mat_alloy", Amount = 9 });
            a.RewardTransactions.Add("tx-A");
            a.Leaderboard.PendingSubmissions.Add(new RunRecordSaveData { RunId = "run-A", OwnerPlayerId = "player-A" });
            sa.RequestSave(a);
            int savedPending = Load(sa).Leaderboard.PendingSubmissions.Count; // after the validator's own rules

            Assert.AreEqual(AccountBindResult.CreatedNew, store.Bind("player-B", a, () => Fresh(5), out SaveService sb, out PlayerProfileSaveData b));
            Assert.AreEqual(5, b.MetaCurrency, "B never inherits A's coins");
            Assert.AreEqual(0, b.Gems);
            Assert.AreEqual(0, b.Inventory.Count, "no inventory leakage");
            Assert.AreEqual(0, b.RewardTransactions.Count, "reward ledger is per account");
            Assert.AreEqual(0, b.Leaderboard.PendingSubmissions.Count, "pending scores are per account");
            Assert.AreEqual("player-B", b.Account.OwnerPlayerId);
            b.MetaCurrency = 42;
            sb.RequestSave(b);

            Assert.AreEqual(AccountBindResult.LoadedExisting, store.Bind("player-A", b, () => Fresh(), out _, out PlayerProfileSaveData a2));
            Assert.AreEqual(777, a2.MetaCurrency);
            Assert.AreEqual(55, a2.Gems);
            CollectionAssert.Contains(a2.RewardTransactions, "tx-A");
            Assert.AreEqual(savedPending, a2.Leaderboard.PendingSubmissions.Count, "A keeps exactly its own pending submissions");
            Assert.AreNotEqual(store.DirectoryFor("player-A"), store.DirectoryFor("player-B"));
            Assert.AreEqual(42, Load(new SaveService(new SaveFileRepository(store.DirectoryFor("player-B")))).MetaCurrency);
        }

        [Test]
        public void SaveFolders_NeverContainThePlayerId_AndDifferPerEnvironment()
        {
            var dev = new AccountSaveStore(_dir, "development");
            var prod = new AccountSaveStore(_dir, "production");
            Assert.AreNotEqual(dev.DirectoryFor("player-A"), prod.DirectoryFor("player-A"), "same Player ID string, other environment = other save");
            StringAssert.DoesNotContain("player-A", dev.DirectoryFor("player-A"));
        }

        [Test]
        public void LegacySave_IsClaimedOnceByProduction_VerifiedBackedUpAndKept()
        {
            WriteLegacy(1490);
            var store = new AccountSaveStore(_dir, "production");
            SaveService startup = store.OpenStartup();
            Assert.AreEqual(AccountSlotKind.Legacy, store.CurrentKind, "offline start keeps playing the legacy save");
            PlayerProfileSaveData legacy = startup.LoadOrCreateDefault(null, "level_01");

            Assert.AreEqual(AccountBindResult.ClaimedLegacy, store.Bind("prod-P", legacy, () => Fresh(), out SaveService slot, out PlayerProfileSaveData claimed));
            Assert.AreEqual("prod-P", claimed.Account.OwnerPlayerId);
            PlayerProfileSaveData onDisk = Load(slot);
            Assert.AreEqual(1490, onDisk.MetaCurrency);
            Assert.AreEqual("prod-P", onDisk.Account.OwnerPlayerId);
            Assert.IsTrue(File.Exists(Path.Combine(_dir, SaveConstants.ProfileFileName)), "legacy file is never deleted");
            Assert.IsTrue(Directory.Exists(Path.Combine(store.EnvironmentDirectory, "legacy_backup")), "backup before migration");
            Assert.IsTrue(store.LegacyClaimed);
        }

        [Test]
        public void LegacyMigration_IsIdempotent_AndNeverCopiedToASecondPlayer()
        {
            WriteLegacy(1490);
            var first = new AccountSaveStore(_dir, "production");
            PlayerProfileSaveData legacy = first.OpenStartup().LoadOrCreateDefault(null, "level_01");
            first.Bind("prod-P", legacy, () => Fresh(), out _, out _);

            var restarted = new AccountSaveStore(_dir, "production"); // app restart reads the journal
            SaveService startup = restarted.OpenStartup();
            Assert.AreEqual(AccountSlotKind.Account, restarted.CurrentKind, "next start opens P's own save, not legacy");
            PlayerProfileSaveData p = startup.LoadOrCreateDefault(null, "level_01");
            Assert.AreEqual(AccountBindResult.AlreadyBound, restarted.Bind("prod-P", p, () => Fresh(), out _, out _));
            Assert.AreEqual(AccountBindResult.CreatedNew, restarted.Bind("prod-Q", p, () => Fresh(0), out _, out PlayerProfileSaveData q));
            Assert.AreEqual(0, q.MetaCurrency, "the legacy progress is not duplicated to another Player ID");
        }

        [Test]
        public void DevelopmentBuild_NeverClaimsTheLegacySave()
        {
            WriteLegacy(1490);
            var dev = new AccountSaveStore(_dir, "development");
            SaveService startup = dev.OpenStartup();
            Assert.AreEqual(AccountSlotKind.Pending, dev.CurrentKind, "legacy belongs to production only");
            PlayerProfileSaveData pending = startup.LoadOrCreateDefault(null, "level_01");
            Assert.AreNotEqual(1490, pending.MetaCurrency);
            Assert.AreEqual(AccountBindResult.ClaimedPending, dev.Bind("dev-D", pending, () => Fresh(), out _, out _));
            Assert.IsFalse(dev.LegacyClaimed);
            Assert.AreEqual(1490, Load(new SaveService(new SaveFileRepository(_dir))).MetaCurrency, "legacy untouched");
        }

        [Test]
        public void SaveOfAnotherOwner_InTheSlot_IsRecoveryRequired_NotUsed()
        {
            var store = new AccountSaveStore(_dir, "development");
            string slot = store.DirectoryFor("player-A");
            PlayerProfileSaveData foreign = Fresh(999);
            foreign.Account.OwnerPlayerId = "player-X";
            new SaveService(new SaveFileRepository(slot)).RequestSave(foreign);
            store.OpenStartup();
            Assert.AreEqual(AccountBindResult.RecoveryRequired, store.Bind("player-A", Fresh(), () => Fresh(), out _, out PlayerProfileSaveData data));
            Assert.IsNull(data);
            Assert.AreEqual(999, Load(new SaveService(new SaveFileRepository(slot))).MetaCurrency, "nothing overwritten");
        }

        [Test]
        public void CorruptedAccountSave_FallsBackToBackup_OrRecovery()
        {
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true; // the corrupt main file is reported by SaveService on purpose
            var store = new AccountSaveStore(_dir, "development");
            string slot = store.DirectoryFor("player-A");
            Directory.CreateDirectory(slot);
            File.WriteAllText(Path.Combine(slot, SaveConstants.ProfileFileName), "{ broken");
            store.OpenStartup();
            Assert.AreEqual(AccountBindResult.RecoveryRequired, store.Bind("player-A", Fresh(), () => Fresh(), out _, out _));

            PlayerProfileSaveData good = Fresh(31);
            good.Account.OwnerPlayerId = "player-A";
            File.WriteAllText(Path.Combine(slot, SaveConstants.BackupFileName), UnityEngine.JsonUtility.ToJson(good));
            Assert.AreEqual(AccountBindResult.LoadedExisting, store.Bind("player-A", Fresh(), () => Fresh(), out _, out PlayerProfileSaveData restored));
            Assert.AreEqual(31, restored.MetaCurrency);
        }

        [Test]
        public void V11Save_MigratesToV12_WithoutAnOwner()
        {
            PlayerProfileSaveData d = Fresh(10);
            d.SaveVersion = 11;
            d.Account = null;
            (SaveMigrationPipeline.MigrationOutcome outcome, PlayerProfileSaveData m) = SaveMigrationPipeline.Migrate(d);
            Assert.AreNotEqual(SaveMigrationPipeline.MigrationOutcome.Unrecoverable, outcome);
            Assert.AreEqual(12, m.SaveVersion);
            Assert.IsNotNull(m.Account);
            Assert.IsTrue(string.IsNullOrEmpty(m.Account.OwnerPlayerId), "owners are assigned only by AccountSaveStore");
        }

        [Test]
        public void ReplaceAccountProfile_KeepsDevicePreferences_AndSuspendedSavesWriteNothing()
        {
            string dirA = Path.Combine(_dir, "a");
            string dirB = Path.Combine(_dir, "b");
            var a = Fresh(1);
            a.Settings.MusicVolume = 0.1f;
            a.Settings.ReducedMotion = true;
            var profile = new PlayerProfileService(new SaveService(new SaveFileRepository(dirA)), a);
            var b = Fresh(2);
            b.Settings.MusicVolume = 0.9f;
            var replaced = 0;
            profile.ProfileReplaced += () => replaced++;
            profile.ReplaceAccountProfile(new SaveService(new SaveFileRepository(dirB)), b);
            Assert.AreEqual(1, replaced);
            Assert.AreEqual(2, profile.MetaCurrency);
            Assert.AreEqual(0.1f, profile.CurrentSettings.MusicVolume, 0.0001f, "audio/quality/motion stay with the device");
            Assert.IsTrue(profile.CurrentSettings.ReducedMotion);

            profile.SuspendSaves(true);
            profile.SetHighestUnlockedLevel("level_09");
            Assert.AreNotEqual("level_09", Load(new SaveService(new SaveFileRepository(dirB))).HighestUnlockedLevelId, "no write while a switch is in progress");
        }

        // ================================================================== coordinator

        private sealed class FakeAuth : IPlayerAuthenticationService, IPlayerAccountSwitcher
        {
            public PlayerAuthState State { get; set; } = PlayerAuthState.AuthenticatedAnonymous;
            public string PlayerId { get; set; }
            public bool IsAuthorized => !string.IsNullOrEmpty(PlayerId);
            public string EnvironmentName => "development";
            public bool HasCachedSession => true;
            public bool IsAnonymous => true;
            public bool IsBusy => false;
            public AuthError LastError => AuthError.None;
            public float SecondsUntilAutoRetry => -1f;
            public event Action<PlayerAuthState> StateChanged;
            public event Action<string> PlayerIdChanged;
            public Task InitializeAsync() => Task.CompletedTask;
            public Task<bool> SignInAnonymouslyAsync() => Task.FromResult(true);
            public Task<bool> RetryAsync() => Task.FromResult(true);
            public bool IsProviderAvailable(string providerKey) => true;
            public bool IsLinkedTo(string providerKey) => false;
            public Task<AccountLinkResult> LinkProviderAsync(string providerKey) => Task.FromResult(AccountLinkResult.Failed);

            public void Become(string id)
            {
                PlayerId = id;
                PlayerIdChanged?.Invoke(id);
                StateChanged?.Invoke(State);
            }

            public string NextOnSignOut = "guest-G";
            public string NextOnSignIn = "player-A";
            public bool IsExternalSession => false;
            public bool CanReturnToGuest => true;

            public Task<AccountSwitchResult> SignInWithProviderAsync(string providerKey)
            {
                Become(NextOnSignIn);
                return Task.FromResult(AccountSwitchResult.Switched);
            }

            public Task<AccountSwitchResult> ReturnToGuestAsync() => Task.FromResult(AccountSwitchResult.AlreadyActive);

            public Task<AccountSwitchResult> SignOutToGuestAsync()
            {
                Become(NextOnSignOut);
                return Task.FromResult(AccountSwitchResult.Switched);
            }

            public Task<ProviderProfileResult> RefreshProviderProfileAsync(string providerKey) =>
                Task.FromResult(new ProviderProfileResult(ProviderProfileStatus.NotLinked));
        }

        private (FakeAuth auth, PlayerProfileService profile, AccountSessionCoordinator coordinator, AccountSaveStore store) Coordinator(AccountFeatureGates gates)
        {
            var store = new AccountSaveStore(_dir, "development");
            SaveService startup = store.OpenStartup();
            var profile = new PlayerProfileService(startup, Fresh(3));
            var auth = new FakeAuth();
            var coordinator = new AccountSessionCoordinator(auth, auth, profile, store, () => Fresh(0), gates);
            return (auth, profile, coordinator, store);
        }

        [Test]
        public void Coordinator_FirstSignIn_ClaimsThePendingSave_SameData()
        {
            var (auth, profile, coordinator, store) = Coordinator(AccountFeatureGates.AllOn());
            var changed = 0;
            coordinator.AccountChanged += () => changed++;
            auth.Become("player-A");
            Assert.AreEqual(AccountBindResult.ClaimedPending, coordinator.LastBind);
            Assert.AreEqual(3, profile.MetaCurrency, "the progress made before the first sign-in stays");
            Assert.AreEqual("player-A", profile.OwnerPlayerId);
            Assert.AreEqual(0, changed, "same data: no reload");
            Assert.AreEqual(AccountSlotKind.Account, store.CurrentKind);
        }

        [Test]
        public void Coordinator_SignOutAndSignInAgain_LoadsEachAccountsOwnData()
        {
            var (auth, profile, coordinator, _) = Coordinator(AccountFeatureGates.AllOn());
            auth.Become("player-A");
            profile.AddMetaCurrency(500);
            int coinsA = profile.MetaCurrency;
            var changed = 0;
            coordinator.AccountChanged += () => changed++;

            Assert.AreEqual(AccountSwitchResult.Switched, coordinator.SignOutAsync().Result);
            Assert.AreEqual("guest-G", profile.OwnerPlayerId);
            Assert.AreEqual(0, profile.MetaCurrency, "the guest starts with its own data");
            Assert.AreEqual(1, changed);
            Assert.AreEqual(1, coordinator.Epoch);

            Assert.AreEqual(AccountSwitchResult.Switched, coordinator.ReturningSignInAsync(AuthProviderKeys.Google).Result);
            Assert.AreEqual("player-A", profile.OwnerPlayerId);
            Assert.AreEqual(coinsA, profile.MetaCurrency, "Commander A restored");
            Assert.AreEqual(2, coordinator.Epoch);
        }

        [Test]
        public void Coordinator_GatesOff_SignOutIsDisabled_NothingChanges()
        {
            var (auth, profile, coordinator, _) = Coordinator(AccountFeatureGates.AllOff());
            auth.Become("player-A");
            Assert.AreEqual(AccountSwitchResult.Disabled, coordinator.SignOutAsync().Result);
            Assert.AreEqual("player-A", auth.PlayerId);
            Assert.AreEqual(3, profile.MetaCurrency);
        }

        [Test]
        public void Production_Gates_AreOff_UntilApproved()
        {
            AccountFeatureGates prod = AccountFeatureGates.For("production");
            Assert.IsFalse(prod.AccountBoundSave || prod.SignOut || prod.ReturningSignIn || prod.CloudProgress);
            AccountFeatureGates dev = AccountFeatureGates.For("development");
            Assert.IsTrue(dev.AccountBoundSave && dev.SignOut && dev.ReturningSignIn);
        }

        // ================================================================== names

        [TestCase("Phan Thanh Tú", "Phan Thanh Tú")]
        [TestCase("  Nguyễn   Văn   An  ", "Nguyễn Văn An")]
        [TestCase("Tú 🚀 Star", "Tú Star")]
        [TestCase("Commander With A Very Long Display Name Here", "Commander With A Very")]
        public void PrivateName_KeepsVietnamese_CleansWhitespace_CutsAtAWord(string raw, string expected)
        {
            Assert.IsTrue(CommanderNameText.TryNormalizePrivate(raw, out string n, out string error), error);
            Assert.AreEqual(expected, n);
            Assert.LessOrEqual(n.Length, CommanderNameText.PrivateMaxLength);
        }

        [TestCase("<b>Boss</b>")]
        [TestCase("<color=red>Red")]
        [TestCase("someone@gmail.com")]
        [TestCase("visit www.example")]
        [TestCase("http://x")]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("!!")]
        [TestCase("Official Support")]
        public void PrivateName_RefusesRichTextEmailUrlsEmptyAndReserved(string raw)
        {
            Assert.IsFalse(CommanderNameText.TryNormalizePrivate(raw, out _, out _));
        }

        [TestCase("Phan Thanh Tú", "PhanThanhTu")]
        [TestCase("Đặng Văn An", "DangVanAn")]
        [TestCase("tu phan", "TuPhan")]
        [TestCase("Commander With A Very Long Name", "CommanderWithAVe")]
        public void PublicCandidate_FitsUnityPlayerNameRules(string google, string expected)
        {
            string candidate = CommanderNameText.PublicCandidate(google);
            Assert.AreEqual(expected, candidate);
            Assert.AreEqual(CommanderNameIssue.None, CommanderNamePolicy.Validate(candidate, out _));
        }

        [Test]
        public void GuestNames_AreSafePublicNames_AndAvoidTheGoogleName()
        {
            var random = new Random(7);
            for (int i = 0; i < 200; i++)
            {
                string n = GuestNameGenerator.Generate(random, "NebulaPilot");
                Assert.AreNotEqual("NebulaPilot", n);
                Assert.AreEqual(CommanderNameIssue.None, CommanderNamePolicy.Validate(n, out _), n);
            }

            Assert.GreaterOrEqual(GuestNameGenerator.CombinationCount, 100);
        }

        private sealed class NoNames : IPlayerNameBackend
        {
            public string Published;
            public Task<string> GetNameAsync() => Task.FromResult("SoftWavingBongo#1234");
            public Task<string> UpdateNameAsync(string baseName)
            {
                Published = baseName;
                return Task.FromResult(baseName + "#1234");
            }
        }

        private sealed class MemoryCache : IPlayerNameCache
        {
            public string Load(string playerId) => null;
            public void Save(string playerId, string fullName) { }
            public long[] LoadRenameHistory(string playerId) => Array.Empty<long>();
            public void SaveRenameHistory(string playerId, long[] utcTicks) { }
            public string LoadMirroredLocalName() => null;
            public void SaveMirroredLocalName(string name) { }
        }

        private (FakeAuth auth, PlayerProfileService profile, PlayerDisplayNameService names, NoNames backend) Names(string owner = "player-A")
        {
            var auth = new FakeAuth { PlayerId = owner };
            PlayerProfileSaveData data = Fresh(0);
            data.Account.OwnerPlayerId = owner;
            var profile = new PlayerProfileService(new SaveService(new SaveFileRepository(Path.Combine(_dir, "n"))), data);
            var backend = new NoNames();
            var names = new PlayerDisplayNameService(null, backend, profile, new MemoryCache(), random: new Random(3));
            return (auth, profile, names, backend);
        }

        [Test]
        public void GoogleName_ReplacesTheDefaultName_ForTheVerifiedAccountOnly()
        {
            var (_, profile, names, _) = Names();
            Assert.IsFalse(names.ApplyGoogleName("player-OTHER", "Phan Thanh Tú", false), "never into another account's save");
            Assert.AreEqual("UFO_Pilot_ABC123", profile.DisplayName);
            Assert.IsTrue(names.ApplyGoogleName("player-A", "Phan Thanh Tú", false));
            Assert.AreEqual("Phan Thanh Tú", profile.DisplayName);
            Assert.AreEqual("Phan Thanh Tú", names.CommanderName, "shown immediately, no restart");
            Assert.AreEqual(CommanderNameSource.Google, profile.NameSource);
            Assert.IsTrue(names.NeedsPublicNameDecision, "public use is asked once");
        }

        [Test]
        public void MissingOrBadGoogleName_KeepsTheCurrentName()
        {
            var (_, profile, names, _) = Names();
            Assert.IsFalse(names.ApplyGoogleName("player-A", null, false));
            Assert.IsFalse(names.ApplyGoogleName("player-A", "<b>x</b>", false));
            Assert.AreEqual("UFO_Pilot_ABC123", profile.DisplayName);
        }

        [Test]
        public void CustomName_WinsOverGoogle_UntilThePlayerAsksForTheGoogleName()
        {
            var (_, profile, names, _) = Names();
            Assert.IsTrue(names.SetCustomPrivateName("Chỉ Huy Tú", out _));
            Assert.IsFalse(names.ApplyGoogleName("player-A", "Phan Thanh Tú", false));
            Assert.AreEqual("Chỉ Huy Tú", profile.DisplayName, "typed names are never replaced automatically");
            Assert.AreEqual("Phan Thanh Tú", profile.GoogleDisplayName, "but the Google name is remembered");
            Assert.IsTrue(names.UseStoredGoogleName(), "Use Google Name");
            Assert.AreEqual("Phan Thanh Tú", profile.DisplayName);
        }

        [Test]
        public void GuestName_IsGeneratedOnce_PersistedAndRerolledOnlyOnRequest()
        {
            var (_, profile, names, _) = Names();
            Assert.IsTrue(names.EnsureGuestName());
            string first = profile.DisplayName;
            Assert.AreEqual(CommanderNameSource.GuestRandom, profile.NameSource);
            Assert.IsFalse(names.EnsureGuestName(), "never re-rolled by itself");
            Assert.AreEqual(first, profile.DisplayName);
            Assert.IsTrue(names.EnsureGuestName(reroll: true));
            Assert.AreNotEqual(first, profile.DisplayName);
        }

        [Test]
        public void GuestName_NeverOverwritesAGoogleOrTypedName()
        {
            var (_, profile, names, _) = Names();
            names.ApplyGoogleName("player-A", "Phan Thanh Tú", false);
            Assert.IsFalse(names.EnsureGuestName(reroll: true));
            Assert.AreEqual("Phan Thanh Tú", profile.DisplayName);
        }

        [Test]
        public void PublicNameConsent_KeepCurrent_IsRememberedPerAccount()
        {
            var (_, profile, names, backend) = Names();
            names.ApplyGoogleName("player-A", "Phan Thanh Tú", false);
            NameChangeResult r = names.ResolvePublicNameAsync(PublicNameConsent.KeepCurrentName).Result;
            Assert.IsTrue(r.Succeeded);
            Assert.AreEqual(PublicNameConsent.KeepCurrentName, profile.PublicNameConsent);
            Assert.IsFalse(names.NeedsPublicNameDecision);
            Assert.IsNull(backend.Published, "nothing published without consent");
        }

        [Test]
        public void GoogleCandidate_IsTheAsciiPublicForm()
        {
            var (_, _, names, _) = Names();
            names.ApplyGoogleName("player-A", "Phan Thanh Tú", false);
            Assert.AreEqual("PhanThanhTu", names.GooglePublicCandidate);
        }
    }
}
