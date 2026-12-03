using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using AlienDefense.Online.Authentication;
using AlienDefense.Save;
using NUnit.Framework;
using Unity.Services.Authentication;
using Unity.Services.Core;
using static AlienDefense.Tests.EditMode.GalacticTestUtil;

namespace AlienDefense.Tests.EditMode
{
    /// <summary>PlayerAuthenticationService against a fake SDK backend: no network, deterministic. Covers the session
    /// rules (cached identity reuse, single initialization, no concurrent sign-in), failure handling (offline, bounded
    /// retry, expiry), account linking safety and that authentication never touches the local save.</summary>
    public sealed class PlayerAuthenticationTests
    {
        private static readonly float[] FastRetry = { 1f, 2f };
        private System.Threading.SynchronizationContext _context;

        // Unity's main-thread context would defer await continuations to the next editor tick, so a blocking Wait()
        // in a test could never finish. Without a context the fake's continuations run inline.
        [SetUp]
        public void SetUp()
        {
            _context = System.Threading.SynchronizationContext.Current;
            System.Threading.SynchronizationContext.SetSynchronizationContext(null);
        }

        [TearDown]
        public void TearDown() => System.Threading.SynchronizationContext.SetSynchronizationContext(_context);

        private static string ReadSave(string dir)
        {
            string[] files = Directory.GetFiles(dir, "*.json", SearchOption.AllDirectories);
            Array.Sort(files, StringComparer.Ordinal);
            var all = new System.Text.StringBuilder();
            foreach (string f in files) all.Append(Path.GetFileName(f)).Append('\n').Append(File.ReadAllText(f));
            return all.ToString();
        }

        // ------------------------------------------------------------------ sign-in

        [Test]
        public void FirstLaunch_SignsInAnonymously_PlayerIdAvailable()
        {
            var backend = new FakeAuthBackend();
            var auth = new PlayerAuthenticationService(backend, retryDelays: FastRetry);
            var states = new List<PlayerAuthState>();
            int idEvents = 0;
            auth.StateChanged += s => states.Add(s);
            auth.PlayerIdChanged += _ => idEvents++;

            auth.InitializeAsync().Wait();

            Assert.AreEqual(PlayerAuthState.AuthenticatedAnonymous, auth.State);
            Assert.IsTrue(auth.IsAuthorized);
            Assert.IsTrue(auth.IsAnonymous);
            Assert.AreEqual(backend.PlayerId, auth.PlayerId);
            Assert.IsFalse(string.IsNullOrEmpty(auth.PlayerId));
            Assert.AreEqual(1, idEvents);
            CollectionAssert.AreEqual(new[] { PlayerAuthState.Initializing, PlayerAuthState.SigningIn, PlayerAuthState.AuthenticatedAnonymous }, states);
            Assert.AreEqual(1, backend.AccountsCreated);
        }

        [Test]
        public void ReturningPlayer_CachedSession_KeepsSamePlayerId()
        {
            var firstLaunch = new FakeAuthBackend();
            var auth1 = new PlayerAuthenticationService(firstLaunch, retryDelays: FastRetry);
            auth1.InitializeAsync().Wait();
            string firstId = auth1.PlayerId;
            auth1.Dispose();

            // Relaunch: the SDK finds the cached session token and restores the same player.
            var secondLaunch = new FakeAuthBackend { CachedPlayerId = firstId };
            var auth2 = new PlayerAuthenticationService(secondLaunch, retryDelays: FastRetry);
            Assert.IsFalse(auth2.HasCachedSession, "not known before Unity Services initialize");
            auth2.InitializeAsync().Wait();

            Assert.AreEqual(firstId, auth2.PlayerId);
            Assert.IsTrue(auth2.HasCachedSession);
            Assert.AreEqual(0, secondLaunch.AccountsCreated, "no duplicate account");
        }

        [Test]
        public void RepeatedInitialize_InitializesAndSignsInOnce()
        {
            var backend = new FakeAuthBackend { HoldSignIn = true };
            var auth = new PlayerAuthenticationService(backend, retryDelays: FastRetry);

            Task first = auth.InitializeAsync();
            Task second = auth.InitializeAsync();
            Assert.AreSame(first, second);
            Assert.IsTrue(auth.IsBusy);
            backend.ReleaseSignIn();
            first.Wait();

            auth.InitializeAsync().Wait(); // already signed in: nothing new
            Assert.AreEqual(1, backend.InitCalls);
            Assert.AreEqual(1, backend.SignInCalls);
            Assert.AreEqual(PlayerAuthState.AuthenticatedAnonymous, auth.State);
        }

        [Test]
        public void ConcurrentSignInAndRetry_ShareOneRequest()
        {
            var backend = new FakeAuthBackend { HoldSignIn = true };
            var auth = new PlayerAuthenticationService(backend, retryDelays: FastRetry);

            Task<bool> a = auth.SignInAnonymouslyAsync();
            Task<bool> b = auth.SignInAnonymouslyAsync();
            Task<bool> c = auth.RetryAsync();
            Assert.AreSame(a, b);
            Assert.AreSame(a, c);
            backend.ReleaseSignIn();
            Assert.IsTrue(a.Result);
            Assert.AreEqual(1, backend.SignInCalls);
        }

        [Test]
        public void LinkedIdentityAtSignIn_ReportsLinkedState()
        {
            var backend = new FakeAuthBackend();
            backend.Linked.Add(AuthProviderKeys.GooglePlayGames);
            var auth = new PlayerAuthenticationService(backend, retryDelays: FastRetry);
            auth.InitializeAsync().Wait();
            Assert.AreEqual(PlayerAuthState.AuthenticatedLinked, auth.State);
            Assert.IsFalse(auth.IsAnonymous);
            Assert.IsTrue(auth.IsLinkedTo(AuthProviderKeys.GooglePlayGames));
        }

        // ------------------------------------------------------------------ network / failure

        [Test]
        public void OfflineStartup_IsOffline_SchedulesRetry_DoesNotThrow()
        {
            var backend = new FakeAuthBackend();
            backend.FailNextSignIns(AuthErrorKind.Network, 1);
            var auth = new PlayerAuthenticationService(backend, retryDelays: FastRetry);

            Assert.DoesNotThrow(() => auth.InitializeAsync().Wait());
            Assert.AreEqual(PlayerAuthState.Offline, auth.State);
            Assert.AreEqual(AuthErrorKind.Network, auth.LastError.Kind);
            Assert.IsFalse(auth.IsAuthorized);
            Assert.IsNull(auth.PlayerId);
            Assert.AreEqual(1f, auth.SecondsUntilAutoRetry, 1e-4f);
        }

        [Test]
        public void TransientFailure_AutoRetry_Succeeds()
        {
            var backend = new FakeAuthBackend();
            backend.FailNextSignIns(AuthErrorKind.ServiceUnavailable, 1);
            var auth = new PlayerAuthenticationService(backend, retryDelays: FastRetry);
            auth.InitializeAsync().Wait();
            Assert.AreEqual(PlayerAuthState.Offline, auth.State);

            auth.Tick(0.5f);
            Assert.AreEqual(1, backend.SignInCalls, "not due yet");
            auth.Tick(0.6f);
            Assert.AreEqual(2, backend.SignInCalls);
            Assert.AreEqual(PlayerAuthState.AuthenticatedAnonymous, auth.State);
            Assert.AreEqual(AuthErrorKind.None, auth.LastError.Kind);
            Assert.AreEqual(-1f, auth.SecondsUntilAutoRetry);
        }

        [Test]
        public void AutoRetry_IsBounded()
        {
            var backend = new FakeAuthBackend();
            backend.FailNextSignIns(AuthErrorKind.Network, 100);
            var auth = new PlayerAuthenticationService(backend, retryDelays: FastRetry);
            auth.InitializeAsync().Wait();
            for (int i = 0; i < 200; i++) auth.Tick(0.1f); // 20 s of frames

            Assert.AreEqual(1 + FastRetry.Length, backend.SignInCalls, "first try + one per configured delay, then stop");
            Assert.AreEqual(-1f, auth.SecondsUntilAutoRetry);
            Assert.AreEqual(PlayerAuthState.Offline, auth.State);
        }

        [Test]
        public void NonTransientFailure_WaitsForManualRetry()
        {
            var backend = new FakeAuthBackend();
            backend.FailNextSignIns(AuthErrorKind.InvalidSession, 1);
            var auth = new PlayerAuthenticationService(backend, retryDelays: FastRetry);
            auth.InitializeAsync().Wait();
            Assert.AreEqual(PlayerAuthState.Failed, auth.State);
            Assert.AreEqual(-1f, auth.SecondsUntilAutoRetry, "no automatic retry for a session problem");
            Assert.AreEqual(0, backend.ClearSessionCalls, "never clears the session token on its own");

            Assert.IsTrue(auth.RetryAsync().Result);
            Assert.AreEqual(PlayerAuthState.AuthenticatedAnonymous, auth.State);
        }

        [Test]
        public void ManualRetry_AfterExhaustedAutoRetries_Works()
        {
            var backend = new FakeAuthBackend();
            backend.FailNextSignIns(AuthErrorKind.Network, 3);
            var auth = new PlayerAuthenticationService(backend, retryDelays: FastRetry);
            auth.InitializeAsync().Wait();
            for (int i = 0; i < 50; i++) auth.Tick(0.1f);
            Assert.AreEqual(-1f, auth.SecondsUntilAutoRetry);

            Assert.IsTrue(auth.RetryAsync().Result);
            Assert.AreEqual(PlayerAuthState.AuthenticatedAnonymous, auth.State);
        }

        [Test]
        public void InitializationFailure_IsOffline_ThenRecovers()
        {
            var backend = new FakeAuthBackend { FailInitOnce = true };
            var auth = new PlayerAuthenticationService(backend, retryDelays: FastRetry);
            auth.InitializeAsync().Wait();
            Assert.AreEqual(PlayerAuthState.Offline, auth.State);
            Assert.AreEqual(AuthErrorKind.InitializationFailed, auth.LastError.Kind);

            auth.Tick(1.1f);
            Assert.AreEqual(2, backend.InitCalls);
            Assert.AreEqual(PlayerAuthState.AuthenticatedAnonymous, auth.State);
        }

        [Test]
        public void ExpiredSession_LosesAuthorization_ThenRestoresSamePlayer()
        {
            var backend = new FakeAuthBackend();
            var auth = new PlayerAuthenticationService(backend, retryDelays: FastRetry);
            auth.InitializeAsync().Wait();
            string id = auth.PlayerId;

            backend.RaiseExpired();
            Assert.AreEqual(PlayerAuthState.SessionExpired, auth.State);
            Assert.IsFalse(auth.IsAuthorized);
            Assert.Greater(auth.SecondsUntilAutoRetry, 0f);

            auth.Tick(1.1f);
            Assert.AreEqual(PlayerAuthState.AuthenticatedAnonymous, auth.State);
            Assert.IsTrue(auth.IsAuthorized);
            Assert.AreEqual(id, auth.PlayerId, "re-sign-in with the cached session keeps the identity");
            Assert.AreEqual(1, backend.AccountsCreated);
        }

        [Test]
        public void Resume_WhenOffline_ReconnectsOnce()
        {
            var backend = new FakeAuthBackend();
            backend.FailNextSignIns(AuthErrorKind.Network, 1);
            var auth = new PlayerAuthenticationService(backend, retryDelays: new[] { 60f });
            auth.InitializeAsync().Wait();
            auth.HandleApplicationResume();
            Assert.AreEqual(PlayerAuthState.AuthenticatedAnonymous, auth.State);
            auth.HandleApplicationResume(); // healthy: nothing to do
            Assert.AreEqual(2, backend.SignInCalls);
        }

        [Test]
        public void Dispose_StopsRetriesAndEvents()
        {
            var backend = new FakeAuthBackend();
            backend.FailNextSignIns(AuthErrorKind.Network, 5);
            var auth = new PlayerAuthenticationService(backend, retryDelays: FastRetry);
            auth.InitializeAsync().Wait();
            int events = 0;
            auth.StateChanged += _ => events++;
            auth.Dispose();
            auth.Tick(5f);
            backend.RaiseExpired();
            Assert.AreEqual(1, backend.SignInCalls);
            Assert.AreEqual(0, events);
            Assert.IsFalse(auth.RetryAsync().Result);
        }

        // ------------------------------------------------------------------ linking

        [Test]
        public void Link_UnavailableProvider_DoesNothing()
        {
            var backend = new FakeAuthBackend();
            var auth = new PlayerAuthenticationService(backend, new IExternalAuthProvider[] { new GooglePlayGamesAuthProvider() }, FastRetry);
            auth.InitializeAsync().Wait();
            Assert.IsFalse(auth.IsProviderAvailable(AuthProviderKeys.GooglePlayGames), "plugin not installed in this build");
            Assert.AreEqual(AccountLinkResult.ProviderUnavailable, auth.LinkProviderAsync(AuthProviderKeys.GooglePlayGames).Result);
            Assert.AreEqual(0, backend.LinkCalls);
        }

        [Test]
        public void Link_Success_KeepsPlayerId()
        {
            var backend = new FakeAuthBackend();
            var auth = new PlayerAuthenticationService(backend, new IExternalAuthProvider[] { new FakeProvider(ExternalAuthStatus.Success) }, FastRetry);
            auth.InitializeAsync().Wait();
            string id = auth.PlayerId;

            Assert.AreEqual(AccountLinkResult.Linked, auth.LinkProviderAsync(AuthProviderKeys.GooglePlayGames).Result);
            Assert.AreEqual(id, auth.PlayerId);
            Assert.AreEqual(PlayerAuthState.AuthenticatedLinked, auth.State);
            Assert.AreEqual(AccountLinkResult.AlreadyLinkedToThisPlayer, auth.LinkProviderAsync(AuthProviderKeys.GooglePlayGames).Result);
        }

        [Test]
        public void Link_AccountOwnedByAnotherPlayer_ChangesNothing()
        {
            var backend = new FakeAuthBackend { LinkFailure = AuthErrorKind.AccountAlreadyLinked };
            var auth = new PlayerAuthenticationService(backend, new IExternalAuthProvider[] { new FakeProvider(ExternalAuthStatus.Success) }, FastRetry);
            auth.InitializeAsync().Wait();
            string id = auth.PlayerId;

            Assert.AreEqual(AccountLinkResult.AlreadyLinkedToAnotherPlayer, auth.LinkProviderAsync(AuthProviderKeys.GooglePlayGames).Result);
            Assert.AreEqual(id, auth.PlayerId, "no account switch");
            Assert.AreEqual(PlayerAuthState.AuthenticatedAnonymous, auth.State);
            Assert.AreEqual(0, backend.SignInWithProviderCalls);
        }

        [Test]
        public void Link_CancelledOrOffline_IsSafe()
        {
            var backend = new FakeAuthBackend();
            var cancelled = new PlayerAuthenticationService(backend, new IExternalAuthProvider[] { new FakeProvider(ExternalAuthStatus.Cancelled) }, FastRetry);
            cancelled.InitializeAsync().Wait();
            Assert.AreEqual(AccountLinkResult.Cancelled, cancelled.LinkProviderAsync(AuthProviderKeys.GooglePlayGames).Result);
            Assert.AreEqual(0, backend.LinkCalls);

            var offlineBackend = new FakeAuthBackend();
            offlineBackend.FailNextSignIns(AuthErrorKind.Network, 1);
            var offline = new PlayerAuthenticationService(offlineBackend, new IExternalAuthProvider[] { new FakeProvider(ExternalAuthStatus.Success) }, FastRetry);
            offline.InitializeAsync().Wait();
            Assert.AreEqual(AccountLinkResult.NotSignedIn, offline.LinkProviderAsync(AuthProviderKeys.GooglePlayGames).Result);
        }

        // ------------------------------------------------------------------ Galactic Identity 6.0: link verification

        private static (FakeAuthBackend backend, PlayerAuthenticationService auth, FakeProvider provider) Signed(
            ExternalAuthStatus status = ExternalAuthStatus.Success, float timeout = PlayerAuthenticationService.DefaultAuthCodeTimeoutSeconds)
        {
            var backend = new FakeAuthBackend();
            var provider = new FakeProvider(status);
            var auth = new PlayerAuthenticationService(backend, new IExternalAuthProvider[] { provider }, FastRetry, authCodeTimeoutSeconds: timeout);
            auth.InitializeAsync().Wait();
            return (backend, auth, provider);
        }

        [Test]
        public void Link_PlayerIdChangedByServer_IsMismatch_NeverSuccess()
        {
            var (backend, auth, _) = Signed();
            backend.LinkChangesPlayerId = true;
            Assert.AreEqual(AccountLinkResult.IdentityMismatch, auth.LinkProviderAsync(AuthProviderKeys.GooglePlayGames).Result);
            Assert.AreNotEqual(PlayerAuthState.NotInitialized, auth.State);
        }

        [Test]
        public void Link_Success_ReloadsIdentitiesFromServer()
        {
            var (backend, auth, _) = Signed();
            Assert.AreEqual(AccountLinkResult.Linked, auth.LinkProviderAsync(AuthProviderKeys.GooglePlayGames).Result);
            Assert.AreEqual(1, backend.ReloadCalls, "the linked identity is read back from the server");
        }

        [Test]
        public void Link_ProviderNeverAnswers_TimesOut_NothingChanged()
        {
            var (backend, auth, provider) = Signed(timeout: 0.05f);
            provider.Hold = true;
            string id = auth.PlayerId;
            Assert.AreEqual(AccountLinkResult.Timeout, auth.LinkProviderAsync(AuthProviderKeys.GooglePlayGames).Result);
            Assert.IsFalse(auth.IsBusy, "the screen is never stuck in CONNECTING");
            Assert.AreEqual(0, backend.LinkCalls);
            Assert.AreEqual(id, auth.PlayerId);
            provider.Release(); // a late answer is ignored
            Assert.AreEqual(0, backend.LinkCalls);
        }

        [Test]
        public void Link_DoubleTap_SecondRequestIsBusy_OneDialogOneLink()
        {
            var (backend, auth, provider) = Signed();
            provider.Hold = true;
            Task<AccountLinkResult> first = auth.LinkProviderAsync(AuthProviderKeys.GooglePlayGames);
            Assert.AreEqual(AccountLinkResult.Busy, auth.LinkProviderAsync(AuthProviderKeys.GooglePlayGames).Result);
            provider.Release();
            Assert.AreEqual(AccountLinkResult.Linked, first.Result);
            Assert.AreEqual(1, provider.Requests);
            Assert.AreEqual(1, backend.LinkCalls);
        }

        [Test]
        public void Link_ProviderSignInFails_ReportsProviderFailure()
        {
            var (backend, auth, _) = Signed(ExternalAuthStatus.Failed);
            Assert.AreEqual(AccountLinkResult.ProviderSignInFailed, auth.LinkProviderAsync(AuthProviderKeys.GooglePlayGames).Result);
            Assert.AreEqual(0, backend.LinkCalls);
        }

        [Test]
        public void Link_ProviderNotConfiguredOnServer_IsReported()
        {
            var (backend, auth, _) = Signed();
            backend.LinkFailure = AuthErrorKind.ProviderNotConfigured;
            Assert.AreEqual(AccountLinkResult.ProviderNotConfigured, auth.LinkProviderAsync(AuthProviderKeys.GooglePlayGames).Result);
            Assert.AreEqual(PlayerAuthState.AuthenticatedAnonymous, auth.State);
        }

        // ------------------------------------------------------------------ Galactic Identity 6.0: explicit account switch

        [Test]
        public void SignInWithPlayGames_SwitchesCommander_GuestSessionKept_CanReturn()
        {
            var (backend, auth, _) = Signed();
            string guest = auth.PlayerId;
            var ids = new List<string>();
            auth.PlayerIdChanged += ids.Add;

            Assert.AreEqual(AccountSwitchResult.Switched, auth.SignInWithProviderAsync(AuthProviderKeys.GooglePlayGames).Result);
            Assert.AreEqual(backend.ProviderPlayerId, auth.PlayerId);
            Assert.AreEqual(PlayerAuthState.AuthenticatedLinked, auth.State);
            Assert.IsTrue(auth.IsExternalSession);
            Assert.AreEqual(AuthProfiles.ExternalOf(AuthProfiles.DefaultGuest), backend.ActiveProfile, "Play Games runs in its own profile");
            Assert.IsTrue(backend.HasCachedSession(AuthProfiles.DefaultGuest), "the guest session was kept, not cleared");
            Assert.IsTrue(auth.CanReturnToGuest);
            CollectionAssert.AreEqual(new[] { backend.ProviderPlayerId }, ids, "online services are told about the new identity once");

            Assert.AreEqual(AccountSwitchResult.Switched, auth.ReturnToGuestAsync().Result);
            Assert.AreEqual(guest, auth.PlayerId, "the very same guest Player ID comes back");
            Assert.AreEqual(PlayerAuthState.AuthenticatedAnonymous, auth.State);
            Assert.IsFalse(auth.IsExternalSession);
        }

        [Test]
        public void SignInWithPlayGames_ServerFails_RestoresTheGuest()
        {
            var (backend, auth, _) = Signed();
            string guest = auth.PlayerId;
            backend.ProviderSignInFailure = AuthErrorKind.Network;
            Assert.AreEqual(AccountSwitchResult.NetworkError, auth.SignInWithProviderAsync(AuthProviderKeys.GooglePlayGames).Result);
            Assert.AreEqual(guest, auth.PlayerId);
            Assert.AreEqual(AuthProfiles.DefaultGuest, backend.ActiveProfile);
            Assert.AreEqual(PlayerAuthState.AuthenticatedAnonymous, auth.State);
            Assert.AreEqual(1, backend.RestoreCalls);
        }

        [Test]
        public void SignInWithPlayGames_RollbackOffline_ReconnectsToTheGuestLater()
        {
            var (backend, auth, _) = Signed();
            string guest = auth.PlayerId;
            backend.ProviderSignInFailure = AuthErrorKind.Network;
            backend.RestoreFailureOnce = AuthErrorKind.Network;
            Assert.AreEqual(AccountSwitchResult.NetworkError, auth.SignInWithProviderAsync(AuthProviderKeys.GooglePlayGames).Result);
            Assert.AreEqual(AuthProfiles.DefaultGuest, backend.ActiveProfile, "already back in the guest profile");
            Assert.AreEqual(PlayerAuthState.Offline, auth.State);
            auth.Tick(1.1f); // bounded retry signs in with the guest's cached session
            Assert.AreEqual(guest, auth.PlayerId);
            Assert.AreEqual(1, backend.AccountsCreated, "no replacement identity was created");
        }

        [Test]
        public void SignInWithPlayGames_CancelledOrTimedOut_TouchesNothing()
        {
            var (backend, auth, _) = Signed(ExternalAuthStatus.Cancelled);
            Assert.AreEqual(AccountSwitchResult.Cancelled, auth.SignInWithProviderAsync(AuthProviderKeys.GooglePlayGames).Result);
            Assert.AreEqual(0, backend.SignInWithProviderCalls);
            Assert.AreEqual(0, backend.SignOutsKeepingSession);

            var (backend2, auth2, provider2) = Signed(timeout: 0.05f);
            provider2.Hold = true;
            Assert.AreEqual(AccountSwitchResult.Timeout, auth2.SignInWithProviderAsync(AuthProviderKeys.GooglePlayGames).Result);
            Assert.AreEqual(0, backend2.SignInWithProviderCalls);
            Assert.IsFalse(auth2.IsBusy);
        }

        [Test]
        public void ReturnToGuest_WithoutSwitch_OrWithoutSession_IsSafe()
        {
            var (backend, auth, _) = Signed();
            Assert.AreEqual(AccountSwitchResult.AlreadyActive, auth.ReturnToGuestAsync().Result);
            Assert.AreEqual(0, backend.RestoreCalls);
            Assert.IsFalse(auth.CanReturnToGuest);
        }

        [Test]
        public void AccountSwitch_NeverTouchesTheLocalSave()
        {
            string dir = NewDirectory("AuthSwitchSaveSafety");
            try
            {
                PlayerProfileService profile = CreateProfile(dir);
                profile.AddGems(21);
                profile.FlushPendingSave();
                string before = ReadSave(dir);

                var (backend, auth, _) = Signed();
                _ = auth.SignInWithProviderAsync(AuthProviderKeys.GooglePlayGames).Result;
                _ = auth.ReturnToGuestAsync().Result;
                backend.ProviderSignInFailure = AuthErrorKind.Unknown;
                _ = auth.SignInWithProviderAsync(AuthProviderKeys.GooglePlayGames).Result;
                profile.FlushPendingSave();

                Assert.AreEqual(before, ReadSave(dir), "profile save files are byte-identical");
                Assert.AreEqual(21, profile.Gems);
            }
            finally
            {
                DeleteDirectory(dir);
            }
        }

        [Test]
        public void Google_Link_KeepsPlayerId_AndIsReadBackAsGoogleCom()
        {
            var backend = new FakeAuthBackend();
            var auth = new PlayerAuthenticationService(backend, new IExternalAuthProvider[]
            {
                new FakeProvider(ExternalAuthStatus.Success),
                new FakeProvider(ExternalAuthStatus.Success, AuthProviderKeys.Google)
            }, FastRetry);
            auth.InitializeAsync().Wait();
            string id = auth.PlayerId;

            Assert.AreEqual(AccountLinkResult.Linked, auth.LinkProviderAsync(AuthProviderKeys.Google).Result);
            Assert.AreEqual(id, auth.PlayerId, "Player ID before == after");
            Assert.IsTrue(auth.IsLinkedTo(AuthProviderKeys.Google));
            Assert.IsFalse(auth.IsLinkedTo(AuthProviderKeys.GooglePlayGames), "Google and Play Games are separate identities");
            Assert.AreEqual("google.com", AuthProviderKeys.Google);
        }

        [Test]
        public void Google_NoAccountOnDevice_IsReported_NothingChanged()
        {
            var backend = new FakeAuthBackend();
            var auth = new PlayerAuthenticationService(backend, new IExternalAuthProvider[] { new FakeProvider(ExternalAuthStatus.NoAccount, AuthProviderKeys.Google) }, FastRetry);
            auth.InitializeAsync().Wait();
            Assert.AreEqual(AccountLinkResult.NoProviderAccount, auth.LinkProviderAsync(AuthProviderKeys.Google).Result);
            Assert.AreEqual(AccountSwitchResult.NoProviderAccount, auth.SignInWithProviderAsync(AuthProviderKeys.Google).Result);
            Assert.AreEqual(0, backend.LinkCalls);
            Assert.AreEqual(0, backend.SignInWithProviderCalls);
        }

        [TestCase(ExternalAuthStatus.NetworkError, AccountLinkResult.NetworkError, AccountSwitchResult.NetworkError)]
        [TestCase(ExternalAuthStatus.ConfigurationError, AccountLinkResult.ProviderNotConfigured, AccountSwitchResult.ProviderNotConfigured)]
        [TestCase(ExternalAuthStatus.Failed, AccountLinkResult.ProviderSignInFailed, AccountSwitchResult.ProviderSignInFailed)]
        public void Google_ProviderFailures_AreTyped_NothingChanged(ExternalAuthStatus status, AccountLinkResult link, AccountSwitchResult sw)
        {
            var backend = new FakeAuthBackend();
            var auth = new PlayerAuthenticationService(backend, new IExternalAuthProvider[] { new FakeProvider(status, AuthProviderKeys.Google) }, FastRetry);
            auth.InitializeAsync().Wait();
            string before = auth.PlayerId;
            Assert.AreEqual(link, auth.LinkProviderAsync(AuthProviderKeys.Google).Result);
            Assert.AreEqual(sw, auth.SignInWithProviderAsync(AuthProviderKeys.Google).Result);
            Assert.AreEqual(0, backend.LinkCalls, "no link without a token");
            Assert.AreEqual(0, backend.SignInWithProviderCalls);
            Assert.AreEqual(before, auth.PlayerId);
        }

        [Test]
        public void Google_UnityRejectsTheToken_IsAConfigurationError_NotAnExpiredSession()
        {
            var backend = new FakeAuthBackend { LinkFailure = AuthErrorKind.ProviderTokenRejected };
            var auth = new PlayerAuthenticationService(backend, new IExternalAuthProvider[] { new FakeProvider(ExternalAuthStatus.Success, AuthProviderKeys.Google) }, FastRetry);
            auth.InitializeAsync().Wait();
            string before = auth.PlayerId;
            Assert.AreEqual(AccountLinkResult.ProviderTokenRejected, auth.LinkProviderAsync(AuthProviderKeys.Google).Result);
            Assert.AreEqual(before, auth.PlayerId);
            Assert.IsTrue(auth.IsAuthorized, "the guest session stays signed in");
        }

        [Test]
        public void UnityBackend_InvalidAudience_MapsToProviderTokenRejected()
        {
            var e = new Unity.Services.Core.RequestFailedException(Unity.Services.Core.CommonErrorCodes.InvalidToken, "invalid audience");
            Assert.AreEqual(AuthErrorKind.ProviderTokenRejected, UnityAuthenticationBackend.MapProviderCall(e).Error.Kind);
            var linked = new Unity.Services.Core.RequestFailedException(Unity.Services.Authentication.AuthenticationErrorCodes.AccountAlreadyLinked, "already linked");
            Assert.AreEqual(AuthErrorKind.AccountAlreadyLinked, UnityAuthenticationBackend.MapProviderCall(linked).Error.Kind);
            var network = new Unity.Services.Core.RequestFailedException(Unity.Services.Core.CommonErrorCodes.TransportError, "transport");
            Assert.AreEqual(AuthErrorKind.Network, UnityAuthenticationBackend.MapProviderCall(network).Error.Kind);
        }

        // ------------------------------------------------------------------ GALACTIC IDENTITY 10

        private static (FakeAuthBackend backend, PlayerAuthenticationService auth, FakeProvider google) GoogleSetup()
        {
            var backend = new FakeAuthBackend();
            var google = new FakeProvider(ExternalAuthStatus.Success, AuthProviderKeys.Google);
            var auth = new PlayerAuthenticationService(backend, new IExternalAuthProvider[] { google }, FastRetry);
            auth.InitializeAsync().Wait();
            return (backend, auth, google);
        }

        [Test]
        public void Link_RaisesTheGoogleDisplayName_OnlyAfterTheServerConfirmed_SamePlayer()
        {
            var (backend, auth, _) = GoogleSetup();
            string before = auth.PlayerId;
            ProviderIdentity? seen = null;
            auth.ProviderIdentityConfirmed += id => seen = id;
            Assert.AreEqual(AccountLinkResult.Linked, auth.LinkProviderAsync(AuthProviderKeys.Google).Result);
            Assert.IsTrue(seen.HasValue);
            Assert.AreEqual(before, seen.Value.PlayerId);
            Assert.AreEqual("Phan Thanh Tú", seen.Value.DisplayName);
            Assert.AreEqual(ProviderIdentityKind.Linked, seen.Value.Kind);

            var failing = GoogleSetup();
            failing.backend.LinkFailure = AuthErrorKind.AccountAlreadyLinked;
            ProviderIdentity? none = null;
            failing.auth.ProviderIdentityConfirmed += id => none = id;
            Assert.AreEqual(AccountLinkResult.AlreadyLinkedToAnotherPlayer, failing.auth.LinkProviderAsync(AuthProviderKeys.Google).Result);
            Assert.IsFalse(none.HasValue, "no name is applied when the link failed");
        }

        [Test]
        public void ReturningSignIn_NeverCreatesACommander_AndRestoresTheGuestWhenNotLinked()
        {
            var (backend, auth, _) = GoogleSetup();
            string guest = auth.PlayerId;
            backend.ProviderAccountExists = false;
            Assert.AreEqual(AccountSwitchResult.AccountNotFound, auth.SignInWithProviderAsync(AuthProviderKeys.Google).Result);
            Assert.AreEqual(false, backend.LastCreateAccount, "CreateAccount=false for a returning player");
            Assert.AreEqual(guest, auth.PlayerId, "the previous Commander is restored");
        }

        [Test]
        public void SignOut_FromAnExternalCommander_RestoresTheIndependentGuest()
        {
            var (backend, auth, _) = GoogleSetup();
            string guest = auth.PlayerId;
            Assert.AreEqual(AccountSwitchResult.Switched, auth.SignInWithProviderAsync(AuthProviderKeys.Google).Result);
            Assert.AreNotEqual(guest, auth.PlayerId);
            Assert.AreEqual(AccountSwitchResult.Switched, auth.SignOutToGuestAsync().Result);
            Assert.AreEqual(guest, auth.PlayerId);
            Assert.AreEqual(0, backend.ClearSessionCalls, "no session is ever cleared");
        }

        [Test]
        public void SignOut_OfALinkedCommanderInTheGuestProfile_CreatesOneNewGuest()
        {
            var (backend, auth, _) = GoogleSetup();
            Assert.AreEqual(AccountLinkResult.Linked, auth.LinkProviderAsync(AuthProviderKeys.Google).Result);
            string commander = auth.PlayerId;
            int created = backend.AccountsCreated;
            Assert.AreEqual(AccountSwitchResult.Switched, auth.SignOutToGuestAsync().Result);
            Assert.AreNotEqual(commander, auth.PlayerId, "a separate guest");
            Assert.AreEqual(created + 1, backend.AccountsCreated, "exactly one new guest");
            Assert.AreEqual("default_g1", backend.GuestProfile, "remembered as this install's guest profile");
            Assert.IsFalse(auth.IsLinkedTo(AuthProviderKeys.Google));
            Assert.IsTrue(backend.HasCachedSession(AuthProfiles.DefaultGuest), "the linked Commander's session is kept");
        }

        [Test]
        public void SignOut_NewGuestFailure_RollsBackToTheCommander()
        {
            var (backend, auth, _) = GoogleSetup();
            auth.LinkProviderAsync(AuthProviderKeys.Google).Wait();
            string commander = auth.PlayerId;
            backend.GuestCreationFailure = AuthErrorKind.Network;
            Assert.AreEqual(AccountSwitchResult.NetworkError, auth.SignOutToGuestAsync().Result);
            Assert.AreEqual(commander, auth.PlayerId, "rolled back, never a stray account");
        }

        [Test]
        public void SignOut_WhileOffline_IsRefused()
        {
            var backend = new FakeAuthBackend();
            backend.FailNextSignIns(AuthErrorKind.Network, 10);
            var auth = new PlayerAuthenticationService(backend, new IExternalAuthProvider[0], FastRetry);
            auth.InitializeAsync().Wait();
            Assert.AreEqual(AccountSwitchResult.NotSignedIn, auth.SignOutToGuestAsync().Result);
        }

        [Test]
        public void GoogleProfileRefresh_AcceptsOnlyTheLinkedIdentity()
        {
            var (backend, auth, google) = GoogleSetup();
            Assert.AreEqual(ProviderProfileStatus.NotLinked, auth.RefreshProviderProfileAsync(AuthProviderKeys.Google).Result.Status);
            auth.LinkProviderAsync(AuthProviderKeys.Google).Wait();
            int events = 0;
            auth.ProviderIdentityConfirmed += _ => events++;

            google.Subject = "sub-someone-else";
            Assert.AreEqual(ProviderProfileStatus.WrongAccount, auth.RefreshProviderProfileAsync(AuthProviderKeys.Google).Result.Status);
            Assert.AreEqual(0, events, "a different Google account never renames this Commander");

            google.Subject = null;
            Assert.AreEqual(ProviderProfileStatus.CannotVerify, auth.RefreshProviderProfileAsync(AuthProviderKeys.Google).Result.Status);

            google.Subject = backend.LinkedGoogleSubject;
            ProviderProfileResult ok = auth.RefreshProviderProfileAsync(AuthProviderKeys.Google).Result;
            Assert.AreEqual(ProviderProfileStatus.Refreshed, ok.Status);
            Assert.AreEqual("Phan Thanh Tú", ok.DisplayName);
            Assert.AreEqual(1, events);
        }

        [TestCase("cancelled", ExternalAuthStatus.Cancelled)]
        [TestCase("no_account", ExternalAuthStatus.NoAccount)]
        [TestCase("network", ExternalAuthStatus.NetworkError)]
        [TestCase("failed:oauth_config", ExternalAuthStatus.ConfigurationError)]
        [TestCase("failed:provider_config", ExternalAuthStatus.ConfigurationError)]
        [TestCase("interrupted", ExternalAuthStatus.Failed)]
        [TestCase("failed:TYPE_UNKNOWN", ExternalAuthStatus.Failed)]
        public void GoogleBridgeReasons_MapToTypedStatuses(string reason, ExternalAuthStatus expected)
        {
            Assert.AreEqual(expected, GoogleAccountAuthProvider.StatusOfBridgeReason(reason));
        }

        [Test]
        public void Google_ReturningPlayer_SwitchesCommander_GuestKept()
        {
            var backend = new FakeAuthBackend();
            var auth = new PlayerAuthenticationService(backend, new IExternalAuthProvider[] { new FakeProvider(ExternalAuthStatus.Success, AuthProviderKeys.Google) }, FastRetry);
            auth.InitializeAsync().Wait();
            string guest = auth.PlayerId;
            Assert.AreEqual(AccountSwitchResult.Switched, auth.SignInWithProviderAsync(AuthProviderKeys.Google).Result);
            Assert.AreNotEqual(guest, auth.PlayerId);
            Assert.IsTrue(auth.IsLinkedTo(AuthProviderKeys.Google));
            Assert.IsTrue(auth.IsExternalSession);
            Assert.IsTrue(backend.HasCachedSession(AuthProfiles.DefaultGuest), "the guest session was kept");
            Assert.AreEqual(AccountSwitchResult.Switched, auth.ReturnToGuestAsync().Result);
            Assert.AreEqual(guest, auth.PlayerId);
        }

        [Test]
        public void ProviderDirectory_FindsConfiguredProvidersOnly()
        {
            var google = new FakeProvider(ExternalAuthStatus.Success, AuthProviderKeys.Google);
            var auth = new PlayerAuthenticationService(new FakeAuthBackend(), new IExternalAuthProvider[] { google }, FastRetry);
            Assert.AreSame(google, auth.FindProvider(AuthProviderKeys.Google));
            Assert.IsNull(auth.FindProvider(AuthProviderKeys.GooglePlayGames));
            Assert.IsNull(auth.FindProvider(null));
        }

        [Test]
        public void PlayGamesPlatform_InTheEditor_IsNotAvailable_AndStartsNothing()
        {
            var playGames = new GooglePlayGamesAuthProvider();
            int changes = 0;
            playGames.PlatformStateChanged += () => changes++;
            playGames.StartAutomaticSignIn();
            playGames.StartAutomaticSignIn();
            Assert.AreEqual(PlatformSignInState.NotAvailable, playGames.PlatformState, "no simulated Play Games sign-in");
            Assert.AreEqual(0, changes);
            Assert.IsFalse(playGames.IsAvailable);
            Assert.IsFalse(new GoogleAccountAuthProvider().IsAvailable, "no simulated Google sign-in in the Editor");
        }

        [TestCase("devbuild_g1_ext", "devbuild_g1_ext")] // signed back in after a Sign Out (the device bug)
        [TestCase("devbuild_g1", "devbuild_g1")]
        [TestCase("devbuild_ext", "devbuild_ext")]
        [TestCase("devbuild", "devbuild")]
        [TestCase("devbuild_g12_ext", "devbuild_g1")]    // its session is gone: the guest
        [TestCase("default", "devbuild_g1")]             // production's profile is never opened by a development build
        [TestCase("default_ext", "devbuild_g1")]
        [TestCase("devbuild_gX", "devbuild_g1")]
        [TestCase("", "devbuild_g1")]
        public void StartupProfile_ResumesTheLastCommander_OnlyWithinThisInstall(string lastUsed, string expected)
        {
            var sessions = new System.Collections.Generic.HashSet<string> { "devbuild", "devbuild_ext", "devbuild_g1", "devbuild_g1_ext", "default", "default_ext", "devbuild_gX" };
            Assert.AreEqual(expected, AuthProfiles.ResumeProfile(lastUsed, "devbuild", "devbuild_g1", sessions.Contains));
        }

        [Test]
        public void AuthProfiles_NamesAreStableAndReversible()
        {
            Assert.AreEqual("default_ext", AuthProfiles.ExternalOf("default"));
            Assert.AreEqual("devbuild_ext", AuthProfiles.ExternalOf("devbuild"));
            Assert.IsTrue(AuthProfiles.IsExternal("devbuild_ext"));
            Assert.IsFalse(AuthProfiles.IsExternal("default"));
            Assert.AreEqual("devbuild", AuthProfiles.GuestOf("devbuild_ext"));
            Assert.AreEqual("default", AuthProfiles.GuestOf("default"));
        }

        // ------------------------------------------------------------------ save safety + SDK mapping

        [Test]
        public void AuthenticationFlows_NeverTouchTheLocalSave()
        {
            string dir = NewDirectory("AuthSaveSafety");
            try
            {
                PlayerProfileService profile = CreateProfile(dir);
                profile.AddGems(37);
                profile.FlushPendingSave();
                string before = ReadSave(dir);
                Assert.IsNotEmpty(before);

                var backend = new FakeAuthBackend { LinkFailure = AuthErrorKind.AccountAlreadyLinked };
                backend.FailNextSignIns(AuthErrorKind.Network, 1);
                var auth = new PlayerAuthenticationService(backend, new IExternalAuthProvider[] { new FakeProvider(ExternalAuthStatus.Success) }, FastRetry);
                auth.InitializeAsync().Wait();       // offline
                auth.Tick(1.1f);                     // signs in (a brand-new anonymous ID)
                backend.RaiseExpired();
                auth.Tick(1.1f);
                _ = auth.LinkProviderAsync(AuthProviderKeys.GooglePlayGames).Result; // collision
                profile.FlushPendingSave();

                Assert.AreEqual(before, ReadSave(dir), "profile save files are byte-identical");
                Assert.AreEqual(37, profile.Gems);
            }
            finally
            {
                DeleteDirectory(dir);
            }
        }

        [Test]
        public void SdkErrorCodes_MapToTypedKinds()
        {
            Assert.AreEqual(AuthErrorKind.Network, UnityAuthenticationBackend.Map(new RequestFailedException(CommonErrorCodes.TransportError, "x")).Error.Kind);
            Assert.AreEqual(AuthErrorKind.Network, UnityAuthenticationBackend.Map(new RequestFailedException(CommonErrorCodes.Timeout, "x")).Error.Kind);
            Assert.AreEqual(AuthErrorKind.ServiceUnavailable, UnityAuthenticationBackend.Map(new RequestFailedException(CommonErrorCodes.ServiceUnavailable, "x")).Error.Kind);
            Assert.AreEqual(AuthErrorKind.InvalidSession, UnityAuthenticationBackend.Map(new RequestFailedException(AuthenticationErrorCodes.InvalidSessionToken, "x")).Error.Kind);
            Assert.AreEqual(AuthErrorKind.AccountAlreadyLinked, UnityAuthenticationBackend.Map(new RequestFailedException(AuthenticationErrorCodes.AccountAlreadyLinked, "x")).Error.Kind);
            Assert.IsTrue(UnityAuthenticationBackend.Map(new RequestFailedException(CommonErrorCodes.TransportError, "x")).Error.IsTransient);
            Assert.IsFalse(UnityAuthenticationBackend.Map(new RequestFailedException(AuthenticationErrorCodes.InvalidSessionToken, "x")).Error.IsTransient);
        }

        // ------------------------------------------------------------------ fakes

        private sealed class FakeAuthBackend : IAuthenticationBackend
        {
            private readonly Queue<AuthErrorKind> _signInFailures = new Queue<AuthErrorKind>();
            private TaskCompletionSource<bool> _held;
            private static int _nextId;

            public string CachedPlayerId;
            public bool HoldSignIn;
            public bool FailInitOnce;
            public AuthErrorKind LinkFailure = AuthErrorKind.None;
            public readonly List<string> Linked = new List<string>();
            public int InitCalls, SignInCalls, LinkCalls, AccountsCreated, ClearSessionCalls, SignInWithProviderCalls;

            public bool IsInitialized { get; private set; }
            public bool IsSignedIn { get; private set; }
            public bool IsAuthorized { get; private set; }
            public string EnvironmentName => IsInitialized ? "development" : null;
            public bool IsExpired { get; private set; }
            public bool SessionTokenExists => IsInitialized && CachedPlayerId != null;
            public string PlayerId { get; private set; }
            public IReadOnlyList<string> LinkedProviderKeys => Linked;

            public event Action SignedIn;
            public event Action SignedOut;
            public event Action Expired;
            public event Action<AuthBackendException> SignInFailed;

            public void FailNextSignIns(AuthErrorKind kind, int count)
            {
                for (int i = 0; i < count; i++) _signInFailures.Enqueue(kind);
            }

            public Task InitializeAsync()
            {
                InitCalls++;
                if (FailInitOnce)
                {
                    FailInitOnce = false;
                    throw new AuthBackendException(AuthErrorKind.InitializationFailed, 0);
                }

                IsInitialized = true;
                return Task.CompletedTask;
            }

            public async Task SignInAnonymouslyAsync()
            {
                SignInCalls++;
                if (HoldSignIn)
                {
                    _held = new TaskCompletionSource<bool>();
                    await _held.Task;
                }

                if (_signInFailures.Count > 0)
                {
                    var e = new AuthBackendException(_signInFailures.Dequeue(), 1);
                    SignInFailed?.Invoke(e);
                    throw e;
                }

                if (CachedPlayerId == null)
                {
                    CachedPlayerId = "player-" + (++_nextId).ToString("D4");
                    AccountsCreated++;
                }

                PlayerId = CachedPlayerId;
                IsSignedIn = IsAuthorized = true;
                IsExpired = false;
                SignedIn?.Invoke();
            }

            public void ReleaseSignIn()
            {
                HoldSignIn = false;
                _held?.TrySetResult(true);
            }

            public Task RefreshPlayerInfoAsync() => Task.CompletedTask;

            public Task LinkAsync(string providerKey, string authCode)
            {
                LinkCalls++;
                if (LinkFailure != AuthErrorKind.None) throw new AuthBackendException(LinkFailure, 10003);
                if (LinkChangesPlayerId) PlayerId = "player-unexpected";
                Linked.Add(providerKey);
                return Task.CompletedTask;
            }

            // ---- profiles (account switch). The active profile's session is CachedPlayerId; the others are kept here.
            private readonly Dictionary<string, string> _profileSessions = new Dictionary<string, string>();
            private readonly Dictionary<string, List<string>> _linksByPlayer = new Dictionary<string, List<string>>();
            public bool LinkChangesPlayerId;
            public string ProviderPlayerId = "player-playgames";
            public AuthErrorKind ProviderSignInFailure = AuthErrorKind.None;
            public AuthErrorKind RestoreFailureOnce = AuthErrorKind.None;
            public int ReloadCalls, RestoreCalls, SignOutsKeepingSession;

            public string GuestProfileValue = AuthProfiles.DefaultGuest;
            public string GuestProfile => GuestProfileValue;
            public void SetGuestProfile(string profile) => GuestProfileValue = profile;
            public bool ProviderAccountExists = true;
            public bool? LastCreateAccount;
            public AuthErrorKind GuestCreationFailure = AuthErrorKind.None;
            public string LinkedGoogleSubject = "sub-linked";

            public string LinkedUserId(string providerKey) => Linked.Contains(providerKey) ? LinkedGoogleSubject : null;

            public Task CreateGuestInProfileAsync(string profile)
            {
                if (HasCachedSession(profile)) throw new AuthBackendException(AuthErrorKind.InvalidState, 0);
                MoveTo(profile);
                if (GuestCreationFailure != AuthErrorKind.None) throw new AuthBackendException(GuestCreationFailure, 1);
                string id = "player-guest-" + (++_nextId).ToString("D4");
                AccountsCreated++;
                _linksByPlayer[id] = new List<string>();
                Become(id);
                return Task.CompletedTask;
            }
            public string ActiveProfile { get; private set; } = AuthProfiles.DefaultGuest;

            public bool HasCachedSession(string profile) =>
                profile == ActiveProfile ? CachedPlayerId != null : _profileSessions.TryGetValue(profile, out string id) && id != null;

            public Task ReloadPlayerInfoAsync()
            {
                ReloadCalls++;
                return Task.CompletedTask;
            }

            private void MoveTo(string profile)
            {
                // SignOut(false): the current profile keeps its cached session
                _profileSessions[ActiveProfile] = CachedPlayerId;
                if (PlayerId != null) _linksByPlayer[PlayerId] = new List<string>(Linked);
                SignOutsKeepingSession++;
                IsSignedIn = IsAuthorized = false;
                ActiveProfile = profile;
                _profileSessions.TryGetValue(profile, out CachedPlayerId);
            }

            private void Become(string playerId)
            {
                PlayerId = CachedPlayerId = playerId;
                Linked.Clear();
                if (_linksByPlayer.TryGetValue(playerId, out List<string> links)) Linked.AddRange(links);
                IsSignedIn = IsAuthorized = true;
                IsExpired = false;
            }

            public Task SignInWithProviderAsync(string profile, string providerKey, string authCode, bool createAccount)
            {
                SignInWithProviderCalls++;
                LastCreateAccount = createAccount;
                MoveTo(profile);
                if (ProviderSignInFailure != AuthErrorKind.None) throw new AuthBackendException(ProviderSignInFailure, 0);
                if (!createAccount && !ProviderAccountExists) throw new AuthBackendException(AuthErrorKind.AccountNotFound, 54);
                _linksByPlayer[ProviderPlayerId] = new List<string> { providerKey };
                Become(ProviderPlayerId);
                return Task.CompletedTask;
            }

            public Task RestoreProfileSessionAsync(string profile)
            {
                RestoreCalls++;
                if (!HasCachedSession(profile)) throw new AuthBackendException(AuthErrorKind.InvalidState, 0);
                MoveTo(profile);
                if (RestoreFailureOnce != AuthErrorKind.None)
                {
                    AuthErrorKind kind = RestoreFailureOnce;
                    RestoreFailureOnce = AuthErrorKind.None;
                    throw new AuthBackendException(kind, 0);
                }

                Become(CachedPlayerId);
                return Task.CompletedTask;
            }

            public void RaiseExpired()
            {
                IsAuthorized = false;
                IsExpired = true;
                Expired?.Invoke();
            }

            public void RaiseSignedOut() => SignedOut?.Invoke();
        }

        private sealed class FakeProvider : IExternalAuthProvider
        {
            private readonly ExternalAuthStatus _status;
            private TaskCompletionSource<ExternalAuthCodeResult> _held;
            private readonly string _key;
            public FakeProvider(ExternalAuthStatus status, string key = AuthProviderKeys.GooglePlayGames)
            {
                _status = status;
                _key = key;
            }

            public string ProviderKey => _key;
            public string DisplayName => "Fake Play Games";
            public bool IsAvailable => true;
            public string UnavailableReason => null;
            /// <summary>Hold = the Play Games dialog stays open until Release (or forever: timeout tests).</summary>
            public bool Hold;
            public int Requests;
            public string ProfileName = "Phan Thanh Tú";
            public string Subject = "sub-linked";

            public Task<ExternalAuthCodeResult> RequestAuthCodeAsync()
            {
                Requests++;
                var result = new ExternalAuthCodeResult(_status, _status == ExternalAuthStatus.Success ? "one-time-code" : null,
                    _status == ExternalAuthStatus.Success ? ProfileName : null, _status == ExternalAuthStatus.Success ? Subject : null);
                if (!Hold) return Task.FromResult(result);
                _held = new TaskCompletionSource<ExternalAuthCodeResult>();
                return _held.Task;
            }

            public void Release() =>
                _held?.TrySetResult(new ExternalAuthCodeResult(_status, _status == ExternalAuthStatus.Success ? "one-time-code" : null));
        }
    }
}
