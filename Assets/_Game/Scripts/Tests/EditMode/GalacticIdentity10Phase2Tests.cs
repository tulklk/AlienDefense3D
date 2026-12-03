using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using AlienDefense.Online.Authentication;
using AlienDefense.Online.Identity;
using AlienDefense.Save;
using NUnit.Framework;

namespace AlienDefense.Tests.EditMode
{
    /// <summary>GALACTIC IDENTITY 10 Phase 2 name flows used by the UI (Edit Name, Randomize, Use Google Name, public-name
    /// consent, Leaderboard name): the private Unicode name is kept, only its public form is published, a failed or
    /// offline publish never loses the private name, and a private Google name is never shown as the public one.
    /// Temp folders only.</summary>
    public sealed class GalacticIdentity10Phase2Tests
    {
        private string _dir;
        private SynchronizationContext _previous;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "ad_gi10p2_" + Guid.NewGuid().ToString("N"));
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

        // ------------------------------------------------------------------ fakes

        private sealed class Auth : IPlayerAuthenticationService, IPlayerAccountSwitcher
        {
            public PlayerAuthState State { get; set; } = PlayerAuthState.AuthenticatedLinked;
            public string PlayerId { get; set; } = "player-A";
            public bool Online = true;
            public bool IsAuthorized => Online && !string.IsNullOrEmpty(PlayerId);
            public string EnvironmentName => "development";
            public bool HasCachedSession => true;
            public bool IsAnonymous => false;
            public bool IsBusy => false;
            public AuthError LastError => AuthError.None;
            public float SecondsUntilAutoRetry => -1f;
#pragma warning disable 67
            public event Action<PlayerAuthState> StateChanged;
            public event Action<string> PlayerIdChanged;
#pragma warning restore 67
            public Task InitializeAsync() => Task.CompletedTask;
            public Task<bool> SignInAnonymouslyAsync() => Task.FromResult(true);
            public Task<bool> RetryAsync() => Task.FromResult(true);
            public bool IsProviderAvailable(string providerKey) => true;
            public bool IsLinkedTo(string providerKey) => true;
            public Task<AccountLinkResult> LinkProviderAsync(string providerKey) => Task.FromResult(AccountLinkResult.Failed);
            public bool IsExternalSession => false;
            public bool CanReturnToGuest => false;
            public Task<AccountSwitchResult> SignInWithProviderAsync(string providerKey) => Task.FromResult(AccountSwitchResult.Disabled);
            public Task<AccountSwitchResult> ReturnToGuestAsync() => Task.FromResult(AccountSwitchResult.Disabled);
            public Task<AccountSwitchResult> SignOutToGuestAsync() => Task.FromResult(AccountSwitchResult.Disabled);

            public ProviderProfileStatus RefreshStatus = ProviderProfileStatus.WrongAccount;
            public int Refreshes;

            public Task<ProviderProfileResult> RefreshProviderProfileAsync(string providerKey)
            {
                Refreshes++;
                return Task.FromResult(new ProviderProfileResult(RefreshStatus));
            }
        }

        private sealed class Backend : IPlayerNameBackend
        {
            public string Current = "SoftWavingBongo#1234";
            public string Published;
            public bool Refuse;
            public Task<string> GetNameAsync() => Task.FromResult(Current);

            public Task<string> UpdateNameAsync(string baseName)
            {
                if (Refuse) throw new PlayerNameException(PlayerNameErrorKind.InvalidName, 400);
                Published = baseName;
                Current = baseName + "#1234";
                return Task.FromResult(Current);
            }
        }

        private sealed class Cache : IPlayerNameCache
        {
            public string Load(string playerId) => null;
            public void Save(string playerId, string fullName) { }
            public long[] LoadRenameHistory(string playerId) => Array.Empty<long>();
            public void SaveRenameHistory(string playerId, long[] utcTicks) { }
            public string LoadMirroredLocalName() => null;
            public void SaveMirroredLocalName(string name) { }
        }

        private (Auth auth, PlayerProfileService profile, PlayerDisplayNameService names, Backend backend) Make(bool online = true)
        {
            var auth = new Auth { Online = online };
            var data = new PlayerProfileSaveData { SaveVersion = SaveConstants.CurrentSaveVersion, ProfileId = Guid.NewGuid().ToString("N"), DisplayName = "UFO_Pilot_ABC123" };
            SaveValidator.ValidateAndRepair(data);
            data.Account.OwnerPlayerId = "player-A";
            var profile = new PlayerProfileService(new SaveService(new SaveFileRepository(Path.Combine(_dir, "s"))), data);
            var backend = new Backend();
            var names = new PlayerDisplayNameService(auth, backend, profile, new Cache(), random: new Random(5));
            return (auth, profile, names, backend);
        }

        // ------------------------------------------------------------------ Edit Name

        [Test]
        public void EditName_KeepsThePrivateUnicodeName_AndPublishesItsPublicForm()
        {
            var (_, profile, names, backend) = Make();
            NameEditOutcome o = CommanderNameEditFlow.SaveAsync(names, "Trần Nova", false).Result;
            Assert.IsTrue(o.Saved);
            Assert.IsFalse(o.PublicPending);
            Assert.AreEqual("TranNova", backend.Published, "only the Leaderboard-safe form goes online");
            Assert.AreEqual("Trần Nova", profile.DisplayName, "the published ASCII name never overwrites the private name");
            Assert.AreEqual("Trần Nova", names.CommanderName);
            Assert.AreEqual("TranNova", names.PublicCommanderName);
            Assert.AreEqual(CommanderNameSource.Custom, profile.NameSource);
            Assert.AreEqual(PublicNameConsent.EditedName, profile.PublicNameConsent, "typing + Save is the consent for that name");
        }

        [Test]
        public void EditName_Invalid_StaysInThePopup_NothingChanges()
        {
            var (_, profile, names, backend) = Make();
            string before = profile.DisplayName;
            NameEditOutcome o = CommanderNameEditFlow.SaveAsync(names, "<b>x</b>", false).Result;
            Assert.IsFalse(o.Saved);
            Assert.IsFalse(string.IsNullOrEmpty(o.Error));
            Assert.AreEqual(before, profile.DisplayName);
            Assert.IsNull(backend.Published);
        }

        [Test]
        public void EditName_Offline_SavesPrivately_AndSaysTheLeaderboardWaits()
        {
            var (_, profile, names, backend) = Make(online: false);
            NameEditOutcome o = CommanderNameEditFlow.SaveAsync(names, "Nova Ranger", false).Result;
            Assert.IsTrue(o.Saved);
            Assert.IsTrue(o.PublicPending);
            StringAssert.Contains("Connect", o.Notice);
            Assert.AreEqual("Nova Ranger", profile.DisplayName);
            Assert.IsNull(backend.Published);
        }

        [Test]
        public void EditName_ServerRefusesThePublicName_PrivateNameStays()
        {
            var (_, profile, names, backend) = Make();
            backend.Refuse = true;
            NameEditOutcome o = CommanderNameEditFlow.SaveAsync(names, "Nova Ranger", false).Result;
            Assert.IsTrue(o.Saved);
            Assert.IsTrue(o.PublicPending);
            StringAssert.Contains("Leaderboard name not changed", o.Notice);
            Assert.AreEqual("Nova Ranger", profile.DisplayName);
        }

        [Test]
        public void EditName_NoLatinLetters_IsSavedPrivately_PublicNameUnchanged()
        {
            var (_, profile, names, backend) = Make();
            NameEditOutcome o = CommanderNameEditFlow.SaveAsync(names, "指挥官", false).Result;
            Assert.IsTrue(o.Saved);
            Assert.IsTrue(o.PublicPending);
            Assert.IsNull(backend.Published);
            Assert.AreEqual("指挥官", profile.DisplayName);
        }

        [Test]
        public void Randomize_KeepsTheGuestRandomSource_SoGoogleMayReplaceItLater()
        {
            var (_, profile, names, _) = Make();
            string generated = names.GenerateGuestName();
            Assert.IsTrue(CommanderNameEditFlow.SaveAsync(names, generated, true).Result.Saved);
            Assert.AreEqual(CommanderNameSource.GuestRandom, profile.NameSource);
            Assert.IsTrue(names.ApplyGoogleName("player-A", "Phan Thanh Tú", false), "a random guest name is not a typed name");
            Assert.AreEqual("Phan Thanh Tú", profile.DisplayName);
        }

        [Test]
        public void Counter_CountsCharactersNotBytes()
        {
            Assert.AreEqual("9/24", CommanderNameEditFlow.CounterText("Trần Nova"));
            Assert.AreEqual("0/24", CommanderNameEditFlow.CounterText(null));
        }

        // ------------------------------------------------------------------ Use Google Name / consent

        [Test]
        public void UseGoogleName_StoredName_AppliesPrivately_AndAsksAboutPublicUse()
        {
            var (auth, profile, names, backend) = Make();
            names.SetCustomPrivateName("Nova Ranger", out _);
            names.ApplyGoogleName("player-A", "Phan Thanh Tú", false); // stored, custom name wins
            NameEditOutcome o = CommanderNameEditFlow.UseGoogleNameAsync(names, profile, auth).Result;
            Assert.IsTrue(o.Saved);
            Assert.IsTrue(o.AskPublic);
            Assert.AreEqual("Phan Thanh Tú", profile.DisplayName);
            Assert.AreEqual(0, auth.Refreshes, "no Google sheet when the name is already stored");
            Assert.IsNull(backend.Published, "private until the player answers");
        }

        [Test]
        public void UseGoogleName_WrongGoogleAccount_ChangesNothing()
        {
            var (auth, profile, names, _) = Make();
            names.SetCustomPrivateName("Nova Ranger", out _);
            auth.RefreshStatus = ProviderProfileStatus.WrongAccount;
            NameEditOutcome o = CommanderNameEditFlow.UseGoogleNameAsync(names, profile, auth).Result;
            Assert.IsFalse(o.Saved);
            StringAssert.Contains("not the one linked", o.Error);
            Assert.AreEqual("Nova Ranger", profile.DisplayName);
        }

        [Test]
        public void PublicName_PrivateGoogleName_IsNeverShownAsPublic_UntilConsent()
        {
            var (_, profile, names, backend) = Make();
            names.ApplyGoogleName("player-A", "Phan Thanh Tú", false);
            Assert.AreEqual("Phan Thanh Tú", names.CommanderName, "own screens show the Google name");
            Assert.AreEqual("SoftWavingBongo", names.PublicCommanderName, "the Leaderboard keeps the published name");
            Assert.IsTrue(names.NeedsPublicNameDecision);

            NameChangeResult r = names.ResolvePublicNameAsync(PublicNameConsent.UseGoogleName).Result;
            Assert.IsTrue(r.Succeeded);
            Assert.AreEqual("PhanThanhTu", backend.Published);
            Assert.AreEqual("Phan Thanh Tú", profile.DisplayName, "private accented name stays");
            Assert.AreEqual("PhanThanhTu", names.PublicCommanderName);
            Assert.IsFalse(names.NeedsPublicNameDecision);
        }

        [Test]
        public void PublicName_KeepCurrent_PublishesNothing()
        {
            var (_, profile, names, backend) = Make();
            names.ApplyGoogleName("player-A", "Phan Thanh Tú", false);
            names.ResolvePublicNameAsync(PublicNameConsent.KeepCurrentName).Wait();
            Assert.IsNull(backend.Published);
            Assert.AreEqual(PublicNameConsent.KeepCurrentName, profile.PublicNameConsent);
            Assert.AreEqual("SoftWavingBongo", names.PublicCommanderName);
        }
    }
}
