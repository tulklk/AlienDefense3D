using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;

namespace AlienDefense.Online.Authentication
{
    /// <summary>IAuthenticationBackend over the real Unity Services Core + Authentication SDK (3.9.0). Maps SDK
    /// exceptions to AuthBackendException with a kind and error code only - SDK messages are not forwarded because they
    /// are not meant for players and must never leak request data into logs.</summary>
    public sealed class UnityAuthenticationBackend : IAuthenticationBackend, IDisposable
    {
        /// <summary>Auth profile of ALIEN_UGS_DEV player builds (production builds and the Editor keep "default").</summary>
        public const string DevelopmentBuildProfile = "devbuild";

        /// <summary>PlayerPrefs key (per UGS environment) remembering which profile the player chose (guest or Play Games).</summary>
        public const string ActiveProfilePrefPrefix = "AlienDefense.Auth.ActiveProfile.";

        private readonly List<string> _linkedKeys = new List<string>();
        private bool _hooked;

        /// <summary>Base guest profile of this install: "devbuild" for ALIEN_UGS_DEV player builds, otherwise "default".</summary>
        public string BaseGuestProfile =>
#if ALIEN_UGS_DEV && !UNITY_EDITOR
            DevelopmentBuildProfile;
#else
            AuthProfiles.DefaultGuest;
#endif

        private const string GuestProfilePrefPrefix = "AlienDefense.Auth.GuestProfile.";

        /// <summary>Profile holding the INDEPENDENT guest of this install: the base profile, or the newer guest profile
        /// created when the player signed out of a Commander that lives in the base profile (it was linked to Google).</summary>
        public string GuestProfile
        {
            get
            {
                string env = EnvironmentName ?? AlienDefense.Online.UgsEnvironment.Selected;
                string stored = UnityEngine.PlayerPrefs.GetString(GuestProfilePrefPrefix + env, null);
                return !string.IsNullOrEmpty(stored) && HasCachedSession(stored) ? stored : BaseGuestProfile;
            }
        }

        public void SetGuestProfile(string profile)
        {
            if (string.IsNullOrEmpty(profile)) return;
            string env = EnvironmentName ?? AlienDefense.Online.UgsEnvironment.Selected;
            UnityEngine.PlayerPrefs.SetString(GuestProfilePrefPrefix + env, profile);
            UnityEngine.PlayerPrefs.Save();
        }

        public string LinkedUserId(string providerKey)
        {
            if (!IsInitialized || string.IsNullOrEmpty(providerKey)) return null;
            PlayerInfo info = AuthenticationService.Instance.PlayerInfo;
            if (info?.Identities == null) return null;
            for (int i = 0; i < info.Identities.Count; i++)
            {
                if (info.Identities[i] != null && info.Identities[i].TypeId == providerKey) return info.Identities[i].UserId;
            }

            return null;
        }

        public async Task CreateGuestInProfileAsync(string profile)
        {
            RequireInitialized();
            if (string.IsNullOrEmpty(profile) || HasCachedSession(profile))
            {
                throw new AuthBackendException(AuthErrorKind.InvalidState, 0, "That profile already holds a session.");
            }

            try
            {
                IAuthenticationService auth = AuthenticationService.Instance;
                if (auth.IsSignedIn) auth.SignOut(false); // keeps the current Commander's cached session
                SwitchProfileTo(profile);
                await auth.SignInAnonymouslyAsync(); // a NEW independent guest player in its own profile
                Remember(profile);
            }
            catch (RequestFailedException e)
            {
                throw Map(e);
            }
        }

        public string ActiveProfile { get; private set; }

        /// <summary>The SDK caches the session under "&lt;cloudProjectId&gt;.&lt;profile&gt;.unity.services.authentication.session_token"
        /// (Authentication 3.9.0 AuthenticationCache). Read-only check used before switching, never written here.</summary>
        public bool HasCachedSession(string profile) =>
            !string.IsNullOrEmpty(profile)
            && UnityEngine.PlayerPrefs.HasKey(UnityEngine.Application.cloudProjectId + "." + profile + ".unity.services.authentication.session_token");

        public bool IsInitialized => UnityServices.State == ServicesInitializationState.Initialized;
        public bool IsSignedIn => IsInitialized && AuthenticationService.Instance.IsSignedIn;
        public bool IsAuthorized => IsInitialized && AuthenticationService.Instance.IsAuthorized;
        public bool IsExpired => IsInitialized && AuthenticationService.Instance.IsExpired;
        public bool SessionTokenExists => IsInitialized && AuthenticationService.Instance.SessionTokenExists;
        public string PlayerId => IsInitialized ? AuthenticationService.Instance.PlayerId : null;

        public IReadOnlyList<string> LinkedProviderKeys
        {
            get
            {
                _linkedKeys.Clear();
                if (!IsInitialized) return _linkedKeys;
                PlayerInfo info = AuthenticationService.Instance.PlayerInfo;
                if (info?.Identities == null) return _linkedKeys;
                for (int i = 0; i < info.Identities.Count; i++)
                {
                    string typeId = info.Identities[i]?.TypeId;
                    if (!string.IsNullOrEmpty(typeId)) _linkedKeys.Add(typeId);
                }

                return _linkedKeys;
            }
        }

        private event Action SignedInInternal;
        private event Action SignedOutInternal;
        private event Action ExpiredInternal;
        private event Action<AuthBackendException> SignInFailedInternal;

        public event Action SignedIn { add { Hook(); SignedInInternal += value; } remove { SignedInInternal -= value; } }
        public event Action SignedOut { add { Hook(); SignedOutInternal += value; } remove { SignedOutInternal -= value; } }
        public event Action Expired { add { Hook(); ExpiredInternal += value; } remove { ExpiredInternal -= value; } }
        public event Action<AuthBackendException> SignInFailed { add { Hook(); SignInFailedInternal += value; } remove { SignInFailedInternal -= value; } }

        /// <summary>The UGS environment this backend initialized Unity Services with; null when Unity Services were
        /// already initialized by someone else (environment unknown - online writes must be refused).</summary>
        public string EnvironmentName { get; private set; }

        public async Task InitializeAsync()
        {
            if (IsInitialized)
            {
                if (EnvironmentName == null)
                {
                    UnityEngine.Debug.LogError("[Auth] Unity Services were initialized before the game selected its environment ('"
                        + AlienDefense.Online.UgsEnvironment.Selected + "'). Online writes stay disabled.");
                }

                return;
            }

            try
            {
                string environment = AlienDefense.Online.UgsEnvironment.Selected;
                var options = new Unity.Services.Core.InitializationOptions();
                Unity.Services.Core.Environments.EnvironmentsOptionsExtensions.SetEnvironmentName(options, environment);
                // The SDK caches the session token under "<projectId>.<profile>" - NOT per environment - and clears it
                // when a sign-in answers InvalidSessionToken. A development APK installed over a production install
                // must never read or clear the production account's token: it signs in under its own guest profile
                // ("devbuild"). A player who switched to their Play Games commander resumes in that sibling profile -
                // only while its session is still cached, otherwise the guest (whose session was never touched).
                string guest = GuestProfile;
                string prefKey = ActiveProfilePrefPrefix + environment;
                string chosen = UnityEngine.PlayerPrefs.GetString(prefKey, guest);
                // Resume the profile the player last used (external Commander, the base profile of a linked Commander,
                // or a newer guest) - only while its session is still cached, otherwise the independent guest.
                string active = AuthProfiles.ResumeProfile(chosen, BaseGuestProfile, guest, HasCachedSession);
                if (active != chosen) UnityEngine.PlayerPrefs.SetString(prefKey, active);
                options.SetProfile(active);
                await UnityServices.InitializeAsync(options); // the Core SDK returns the running task if already initializing
                EnvironmentName = environment;
                ActiveProfile = active;
                UnityEngine.Debug.Log("[Auth] Unity Services environment: " + EnvironmentName);
            }
            catch (RequestFailedException e)
            {
                throw Map(e);
            }
            catch (Exception e)
            {
                throw new AuthBackendException(AuthErrorKind.InitializationFailed, 0, "Unity Services could not start.", e);
            }
        }

        public async Task SignInAnonymouslyAsync()
        {
            RequireInitialized();
            try
            {
                IAuthenticationService auth = AuthenticationService.Instance;
                // In the Play Games profile an "anonymous" sign-in only ever restores the cached Play Games session. If
                // that session is gone (the SDK cleared an invalid token), never create a stray guest there: go back
                // to the guest profile, whose session was never touched.
                if (AuthProfiles.IsExternal(ActiveProfile) && !auth.SessionTokenExists && !auth.IsSignedIn)
                {
                    SwitchProfileTo(GuestProfile);
                }

                await auth.SignInAnonymouslyAsync();
            }
            catch (RequestFailedException e)
            {
                throw Map(e);
            }
        }

        public async Task RefreshPlayerInfoAsync()
        {
            if (!IsSignedIn || AuthenticationService.Instance.PlayerInfo != null) return;
            try
            {
                await AuthenticationService.Instance.GetPlayerInfoAsync();
            }
            catch (RequestFailedException)
            {
                // Best effort: only used to tell guest from linked accounts. The sign-in itself already succeeded.
            }
        }

        public async Task LinkAsync(string providerKey, string authCode)
        {
            RequireInitialized();
            try
            {
                switch (providerKey)
                {
                    case AuthProviderKeys.GooglePlayGames:
                        await AuthenticationService.Instance.LinkWithGooglePlayGamesAsync(authCode);
                        break;
                    case AuthProviderKeys.Google:
                        await AuthenticationService.Instance.LinkWithGoogleAsync(authCode); // authCode = Google ID token
                        break;
                    default:
                        throw new AuthBackendException(AuthErrorKind.ProviderNotConfigured, 0, "Unsupported provider " + providerKey);
                }
            }
            catch (RequestFailedException e)
            {
                throw MapProviderCall(e);
            }
        }

        public async Task ReloadPlayerInfoAsync()
        {
            if (!IsSignedIn) return;
            try
            {
                await AuthenticationService.Instance.GetPlayerInfoAsync();
            }
            catch (RequestFailedException)
            {
                // Best effort: the link call itself already succeeded on the server.
            }
        }

        public async Task SignInWithProviderAsync(string profile, string providerKey, string authCode, bool createAccount)
        {
            RequireInitialized();
            if (providerKey != AuthProviderKeys.GooglePlayGames && providerKey != AuthProviderKeys.Google)
            {
                throw new AuthBackendException(AuthErrorKind.ProviderNotConfigured, 0, "Unsupported provider " + providerKey);
            }

            try
            {
                IAuthenticationService auth = AuthenticationService.Instance;
                // SignOut(false) keeps the current profile's cached session (the guest stays restorable).
                if (auth.IsSignedIn) auth.SignOut(false);
                SwitchProfileTo(profile);
                // Returning player: CreateAccount=false never creates a new Commander for an unlinked Google account.
                var options = new SignInOptions { CreateAccount = createAccount };
                if (providerKey == AuthProviderKeys.Google) await auth.SignInWithGoogleAsync(authCode, options); // Google ID token
                else await auth.SignInWithGooglePlayGamesAsync(authCode, options);
                Remember(profile); // only a successful sign-in becomes the remembered choice
            }
            catch (RequestFailedException e)
            {
                throw MapProviderCall(e);
            }
        }

        public async Task RestoreProfileSessionAsync(string profile)
        {
            RequireInitialized();
            if (!HasCachedSession(profile))
            {
                throw new AuthBackendException(AuthErrorKind.InvalidState, 0, "No saved session for that identity on this device.");
            }

            try
            {
                IAuthenticationService auth = AuthenticationService.Instance;
                if (auth.IsSignedIn) auth.SignOut(false); // never clears credentials
                SwitchProfileTo(profile);
                Remember(profile);
                await auth.SignInAnonymouslyAsync(); // restores that profile's cached player, never a new one (checked above)
            }
            catch (RequestFailedException e)
            {
                throw Map(e);
            }
        }

        private void SwitchProfileTo(string profile)
        {
            IAuthenticationService auth = AuthenticationService.Instance;
            if (auth.Profile != profile) auth.SwitchProfile(profile);
            ActiveProfile = profile;
        }

        private void Remember(string profile)
        {
            if (EnvironmentName == null) return;
            UnityEngine.PlayerPrefs.SetString(ActiveProfilePrefPrefix + EnvironmentName, profile);
            UnityEngine.PlayerPrefs.Save();
        }

        private void RequireInitialized()
        {
            if (!IsInitialized) throw new AuthBackendException(AuthErrorKind.InitializationFailed, 0, "Unity Services are not initialized.");
        }

        /// <summary>SDK events are hooked once, the first time anyone subscribes (Unity Services must be initialized,
        /// which PlayerAuthenticationService guarantees before it subscribes).</summary>
        private void Hook()
        {
            if (_hooked || !IsInitialized) return;
            _hooked = true;
            IAuthenticationService auth = AuthenticationService.Instance;
            auth.SignedIn += OnSdkSignedIn;
            auth.SignedOut += OnSdkSignedOut;
            auth.Expired += OnSdkExpired;
            auth.SignInFailed += OnSdkSignInFailed;
        }

        /// <summary>Unhooks from the SDK singleton (it outlives Play sessions when domain reload is disabled).</summary>
        public void Dispose()
        {
            if (!_hooked) return;
            _hooked = false;
            if (!IsInitialized) return;
            IAuthenticationService auth = AuthenticationService.Instance;
            auth.SignedIn -= OnSdkSignedIn;
            auth.SignedOut -= OnSdkSignedOut;
            auth.Expired -= OnSdkExpired;
            auth.SignInFailed -= OnSdkSignInFailed;
        }

        private void OnSdkSignedIn() => SignedInInternal?.Invoke();
        private void OnSdkSignedOut() => SignedOutInternal?.Invoke();
        private void OnSdkExpired() => ExpiredInternal?.Invoke();
        private void OnSdkSignInFailed(RequestFailedException e) => SignInFailedInternal?.Invoke(Map(e));

        /// <summary>Link / sign-in with a provider token: Unity answers a bad PROVIDER token (wrong audience = the
        /// Unity "Google" provider uses another Web client ID, malformed or expired ID token) with an invalid-token /
        /// invalid-parameters error. That is a configuration problem, not an expired player session, so it is typed
        /// ProviderTokenRejected (the guest session is untouched). Only the error code and a fixed keyword are read.</summary>
        public static AuthBackendException MapProviderCall(RequestFailedException e)
        {
            AuthBackendException mapped = Map(e);
            if (e == null) return mapped;
            if (mapped.Error.Kind == AuthErrorKind.AccountNotFound
                || (e.Message != null && e.Message.IndexOf("not found", StringComparison.OrdinalIgnoreCase) >= 0 && e.ErrorCode != AuthenticationErrorCodes.AccountAlreadyLinked))
                return new AuthBackendException(AuthErrorKind.AccountNotFound, e.ErrorCode, "No Commander is linked to that account.", e);
            bool audience = e.Message != null && e.Message.IndexOf("audience", StringComparison.OrdinalIgnoreCase) >= 0;
            bool tokenCode = e.ErrorCode == CommonErrorCodes.InvalidToken || e.ErrorCode == CommonErrorCodes.InvalidRequest
                             || e.ErrorCode == AuthenticationErrorCodes.InvalidParameters;
            if (audience || tokenCode)
                return new AuthBackendException(AuthErrorKind.ProviderTokenRejected, e.ErrorCode, "Provider token rejected (configuration).", e);
            return mapped;
        }

        public static AuthBackendException Map(RequestFailedException e)
        {
            if (e == null) return new AuthBackendException(AuthErrorKind.Unknown, 0);
            int code = e.ErrorCode;
            AuthErrorKind kind;
            if (code == CommonErrorCodes.TransportError || code == CommonErrorCodes.Timeout) kind = AuthErrorKind.Network;
            else if (code == CommonErrorCodes.ServiceUnavailable) kind = AuthErrorKind.ServiceUnavailable;
            else if (code == CommonErrorCodes.TooManyRequests) kind = AuthErrorKind.RateLimited;
            else if (code == CommonErrorCodes.InvalidToken || code == CommonErrorCodes.TokenExpired || code == AuthenticationErrorCodes.InvalidSessionToken)
                kind = AuthErrorKind.InvalidSession;
            else if (code == AuthenticationErrorCodes.AccountAlreadyLinked) kind = AuthErrorKind.AccountAlreadyLinked;
            else if (code == AuthenticationErrorCodes.AccountLinkLimitExceeded) kind = AuthErrorKind.AccountLinkLimit;
            else if (code == AuthenticationErrorCodes.ClientInvalidUserState || code == AuthenticationErrorCodes.ClientNoActiveSession) kind = AuthErrorKind.InvalidState;
            else if (code == AuthenticationErrorCodes.InvalidProvider || code == AuthenticationErrorCodes.EnvironmentMismatch) kind = AuthErrorKind.ProviderNotConfigured;
            else if (code == AuthenticationErrorCodes.BannedUser) kind = AuthErrorKind.Banned;
            else if (code == CommonErrorCodes.NotFound) kind = AuthErrorKind.AccountNotFound;
            else kind = AuthErrorKind.Unknown;
            return new AuthBackendException(kind, code, "Authentication request failed (" + kind + ").", e);
        }
    }
}
