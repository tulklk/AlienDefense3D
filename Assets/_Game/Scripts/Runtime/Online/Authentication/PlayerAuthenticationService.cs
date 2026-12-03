using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace AlienDefense.Online.Authentication
{
    /// <summary>App-lifetime authentication state machine (one instance, owned by ApplicationCompositionRoot).
    ///
    /// Rules it enforces:
    /// - one connect operation at a time (callers share the running task), Unity Services initialized once;
    /// - anonymous sign-in always goes through the SDK's cached session, so a returning player keeps the same Player
    ///   ID; it never signs out, never clears the session token and never creates a replacement identity;
    /// - failures never block the game: transient ones (network, service down) retry automatically on a bounded
    ///   back-off driven by Tick (no per-frame network calls), everything else waits for a manual Retry;
    /// - account linking adds an identity to the CURRENT player only; an identity owned by another player is reported,
    ///   never merged or switched to;
    /// - the only account switch is IPlayerAccountSwitcher, called after the player confirmed it: it signs out WITHOUT
    ///   clearing credentials and moves to a sibling auth profile, so the guest's session survives and can be restored.
    /// It knows nothing about the local save: authentication can fail or change without touching progress.</summary>
    public sealed class PlayerAuthenticationService : IPlayerAuthenticationService, IPlayerAccountSwitcher, IAuthProviderDirectory, IProviderIdentityEvents, IDisposable
    {
        public static readonly float[] DefaultRetryDelays = { 5f, 15f, 45f, 120f };

        /// <summary>How long a provider dialog (Play Games sign-in + server code) may take before the operation gives up.</summary>
        public const float DefaultAuthCodeTimeoutSeconds = 120f;

        private readonly IAuthenticationBackend _backend;
        private readonly Dictionary<string, IExternalAuthProvider> _providers = new Dictionary<string, IExternalAuthProvider>();
        private readonly float[] _retryDelays;
        private readonly Action<string> _log;
        private readonly float _authCodeTimeoutSeconds;

        private Task<bool> _connect;
        private bool _connecting; // a flag, not _connect.IsCompleted: also correct while the first call runs synchronously
        private bool _linking;
        private bool _subscribed;
        private bool _started;
        private bool _disposed;
        private int _retryAttempt;
        private float _retryTimer = -1f;
        private string _playerId;

        public PlayerAuthenticationService(IAuthenticationBackend backend, IEnumerable<IExternalAuthProvider> providers = null,
            float[] retryDelays = null, Action<string> log = null, float authCodeTimeoutSeconds = DefaultAuthCodeTimeoutSeconds)
        {
            _backend = backend ?? throw new ArgumentNullException(nameof(backend));
            _retryDelays = retryDelays ?? DefaultRetryDelays;
            _log = log;
            _authCodeTimeoutSeconds = authCodeTimeoutSeconds;
            if (providers == null) return;
            foreach (IExternalAuthProvider provider in providers)
            {
                if (provider != null && !string.IsNullOrEmpty(provider.ProviderKey)) _providers[provider.ProviderKey] = provider;
            }
        }

        public PlayerAuthState State { get; private set; } = PlayerAuthState.NotInitialized;
        public string PlayerId => _playerId;
        public bool IsAuthorized => !_disposed && _backend.IsInitialized && _backend.IsAuthorized;

        public string EnvironmentName => _backend.IsInitialized ? _backend.EnvironmentName : null;
        public bool HasCachedSession => _backend.IsInitialized && _backend.SessionTokenExists;
        public bool IsAnonymous => State == PlayerAuthState.AuthenticatedAnonymous;
        public bool IsBusy => _connecting || _linking;
        public AuthError LastError { get; private set; } = AuthError.None;
        public float SecondsUntilAutoRetry => _retryTimer;

        /// <summary>How many automatic retries were scheduled since the last success or manual retry.</summary>
        public int AutoRetryAttempts => _retryAttempt;

        public event Action<PlayerAuthState> StateChanged;
        public event Action<string> PlayerIdChanged;

        // ------------------------------------------------------------------ connect

        public Task InitializeAsync()
        {
            _started = true;
            return ConnectAsync();
        }

        public Task<bool> SignInAnonymouslyAsync() => ConnectAsync();

        public Task<bool> RetryAsync()
        {
            if (_disposed) return Task.FromResult(false);
            if (IsBusy) return _connect ?? Task.FromResult(false);
            _started = true;
            _retryAttempt = 0;
            return ConnectAsync();
        }

        private Task<bool> ConnectAsync()
        {
            if (_disposed) return Task.FromResult(false);
            if (_connecting) return _connect ?? Task.FromResult(false); // one sign-in at a time: share the running task
            if (_linking) return Task.FromResult(false);
            _retryTimer = -1f;
            _connecting = true;
            _connect = RunConnectAsync();
            return _connect;
        }

        private async Task<bool> RunConnectAsync()
        {
            try
            {
                return await ConnectCoreAsync();
            }
            finally
            {
                _connecting = false;
            }
        }

        private async Task<bool> ConnectCoreAsync()
        {
            try
            {
                if (!_backend.IsInitialized)
                {
                    SetState(PlayerAuthState.Initializing);
                    await _backend.InitializeAsync();
                    if (_disposed) return false;
                }

                Subscribe();
                if (!(_backend.IsSignedIn && _backend.IsAuthorized && !_backend.IsExpired))
                {
                    SetState(PlayerAuthState.SigningIn);
                    await _backend.SignInAnonymouslyAsync(); // restores the cached player when a session token exists
                    if (_disposed) return false;
                }

                await _backend.RefreshPlayerInfoAsync();
                if (_disposed) return false;
                OnAuthenticated();
                return true;
            }
            catch (AuthBackendException e)
            {
                HandleFailure(e.Error);
                return false;
            }
            catch (Exception e)
            {
                _log?.Invoke("[Auth] Unexpected " + e.GetType().Name + " while signing in.");
                HandleFailure(new AuthError(AuthErrorKind.Unknown, 0));
                return false;
            }
        }

        private void OnAuthenticated()
        {
            _retryAttempt = 0;
            _retryTimer = -1f;
            LastError = AuthError.None;
            UpdatePlayerId(_backend.PlayerId);
            SetState(HasLinkedIdentity() ? PlayerAuthState.AuthenticatedLinked : PlayerAuthState.AuthenticatedAnonymous);
        }

        private void HandleFailure(AuthError error)
        {
            if (_disposed) return;
            LastError = error;
            bool offline = error.Kind == AuthErrorKind.Network || error.Kind == AuthErrorKind.ServiceUnavailable
                           || error.Kind == AuthErrorKind.RateLimited || error.Kind == AuthErrorKind.InitializationFailed;
            if (error.IsTransient && _retryAttempt < _retryDelays.Length)
            {
                _retryTimer = Math.Max(0.1f, _retryDelays[_retryAttempt]);
                _retryAttempt++;
            }
            else
            {
                _retryTimer = -1f;
            }

            _log?.Invoke("[Auth] Sign-in failed: " + error + (_retryTimer > 0f ? ", retrying in " + _retryTimer + "s" : ", waiting for a manual retry"));
            SetState(offline ? PlayerAuthState.Offline : PlayerAuthState.Failed);
        }

        // ------------------------------------------------------------------ lifecycle hooks (driven by the app root)

        /// <summary>Counts down a scheduled automatic retry. Cheap: no SDK or network access unless a retry is due.</summary>
        public void Tick(float unscaledDeltaTime)
        {
            if (_disposed || _retryTimer < 0f) return;
            _retryTimer -= unscaledDeltaTime;
            if (_retryTimer > 0f) return;
            _retryTimer = -1f;
            if (!IsBusy) _ = ConnectAsync(); // never faults: RunConnectAsync catches everything
        }

        /// <summary>App returned to the foreground: reconnect right away if the session was lost or the network failed.</summary>
        public void HandleApplicationResume()
        {
            if (_disposed || !_started || IsBusy) return;
            bool lost = State == PlayerAuthState.Offline || State == PlayerAuthState.SessionExpired
                        || (State == PlayerAuthState.Failed && LastError.IsTransient)
                        || ((State == PlayerAuthState.AuthenticatedAnonymous || State == PlayerAuthState.AuthenticatedLinked) && !_backend.IsAuthorized);
            if (!lost) return;
            _retryAttempt = 0;
            _ = ConnectAsync();
        }

        // ------------------------------------------------------------------ SDK events

        private void Subscribe()
        {
            if (_subscribed) return;
            _subscribed = true;
            _backend.SignedIn += HandleSignedIn;
            _backend.SignedOut += HandleSignedOut;
            _backend.Expired += HandleExpired;
            _backend.SignInFailed += HandleSignInFailed;
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;
            _subscribed = false;
            _backend.SignedIn -= HandleSignedIn;
            _backend.SignedOut -= HandleSignedOut;
            _backend.Expired -= HandleExpired;
            _backend.SignInFailed -= HandleSignInFailed;
        }

        private void HandleSignedIn()
        {
            if (_disposed || IsBusy) return; // our own operation finishes the transition
            OnAuthenticated();               // e.g. the SDK's automatic token refresh recovered the session
        }

        private void HandleSignedOut()
        {
            if (_disposed || IsBusy) return;
            // This game never signs out on its own; treat it as a lost session and sign back in with the cached token.
            LastError = AuthError.None;
            ScheduleRecovery();
            SetState(PlayerAuthState.SessionExpired);
        }

        private void HandleExpired()
        {
            if (_disposed) return;
            LastError = AuthError.None;
            if (!IsBusy) ScheduleRecovery();
            SetState(PlayerAuthState.SessionExpired);
        }

        private void HandleSignInFailed(AuthBackendException e)
        {
            if (_disposed || IsBusy || e == null) return; // failures of our own calls are handled where they are awaited
            HandleFailure(e.Error);
        }

        private void ScheduleRecovery()
        {
            _retryAttempt = 0;
            _retryTimer = _retryDelays.Length > 0 ? Math.Max(0.1f, _retryDelays[0]) : 1f;
            _retryAttempt = 1;
        }

        // ------------------------------------------------------------------ linking

        public IExternalAuthProvider FindProvider(string providerKey) =>
            providerKey != null && _providers.TryGetValue(providerKey, out IExternalAuthProvider p) ? p : null;

        public bool IsProviderAvailable(string providerKey) =>
            providerKey != null && _providers.TryGetValue(providerKey, out IExternalAuthProvider p) && p.IsAvailable;

        public bool IsLinkedTo(string providerKey)
        {
            if (string.IsNullOrEmpty(providerKey) || !_backend.IsInitialized) return false;
            IReadOnlyList<string> keys = _backend.LinkedProviderKeys;
            if (keys == null) return false;
            for (int i = 0; i < keys.Count; i++)
            {
                if (keys[i] == providerKey) return true;
            }

            return false;
        }

        public async Task<AccountLinkResult> LinkProviderAsync(string providerKey)
        {
            if (_disposed || providerKey == null || !_providers.TryGetValue(providerKey, out IExternalAuthProvider provider) || !provider.IsAvailable)
            {
                return AccountLinkResult.ProviderUnavailable;
            }

            if (!IsAuthorized) return AccountLinkResult.NotSignedIn;
            if (IsBusy) return AccountLinkResult.Busy;
            if (IsLinkedTo(providerKey)) return AccountLinkResult.AlreadyLinkedToThisPlayer;

            _linking = true;
            string playerBefore = _playerId;
            try
            {
                ExternalAuthCodeResult code = await RequestCodeAsync(provider);
                switch (code.Status)
                {
                    case ExternalAuthStatus.Cancelled: return AccountLinkResult.Cancelled;
                    case ExternalAuthStatus.TimedOut: return AccountLinkResult.Timeout;
                    case ExternalAuthStatus.NoAccount: return AccountLinkResult.NoProviderAccount;
                    case ExternalAuthStatus.NetworkError: return AccountLinkResult.NetworkError;
                    case ExternalAuthStatus.ConfigurationError: return AccountLinkResult.ProviderNotConfigured;
                    case ExternalAuthStatus.Success when !string.IsNullOrEmpty(code.AuthCode): break;
                    default: return AccountLinkResult.ProviderSignInFailed;
                }

                if (_disposed || !_backend.IsAuthorized) return AccountLinkResult.NotSignedIn;
                if (_backend.PlayerId != playerBefore) return AccountLinkResult.IdentityMismatch; // session moved while the dialog was open

                string linkedDisplayName = code.DisplayName; // presentation only; applied after the server confirms
                await _backend.LinkAsync(providerKey, code.AuthCode);
                if (_disposed) return AccountLinkResult.Failed;
                await _backend.ReloadPlayerInfoAsync(); // read the identities back from the server
                if (_disposed) return AccountLinkResult.Failed;
                if (_backend.PlayerId != playerBefore)
                {
                    // A link never changes the Player ID. If it ever did, report it - never as a success - and let the
                    // online services follow the real identity.
                    _log?.Invoke("[Auth] Player ID changed during linking - reported as a mismatch, not a success.");
                    OnAuthenticated();
                    return AccountLinkResult.IdentityMismatch;
                }

                UpdatePlayerId(_backend.PlayerId);
                _log?.Invoke("[Auth] Link " + providerKey + " confirmed by server: player before " + ShortId(playerBefore) + ", after " + ShortId(_backend.PlayerId)
                             + ", same=" + (playerBefore == _backend.PlayerId) + ", identities=[" + IdentityTypes() + "]");
                SetState(PlayerAuthState.AuthenticatedLinked);
                RaiseProviderIdentity(providerKey, linkedDisplayName, ProviderIdentityKind.Linked);
                return AccountLinkResult.Linked;
            }
            catch (AuthBackendException e)
            {
                _log?.Invoke("[Auth] Linking " + providerKey + " failed: " + e.Error);
                switch (e.Error.Kind)
                {
                    case AuthErrorKind.AccountAlreadyLinked: return AccountLinkResult.AlreadyLinkedToAnotherPlayer;
                    case AuthErrorKind.Network:
                    case AuthErrorKind.ServiceUnavailable:
                    case AuthErrorKind.RateLimited: return AccountLinkResult.NetworkError;
                    case AuthErrorKind.ProviderNotConfigured: return AccountLinkResult.ProviderNotConfigured;
                    case AuthErrorKind.ProviderTokenRejected: return AccountLinkResult.ProviderTokenRejected;
                    default: return AccountLinkResult.Failed;
                }
            }
            catch (Exception e)
            {
                _log?.Invoke("[Auth] Linking " + providerKey + " failed: " + e.GetType().Name);
                return AccountLinkResult.Failed;
            }
            finally
            {
                _linking = false;
            }
        }

        /// <summary>Provider dialog with a hard time limit: a stuck Play Games prompt can never keep the account screen
        /// busy forever. A late answer after the limit is ignored (its code is simply never used).</summary>
        private async Task<ExternalAuthCodeResult> RequestCodeAsync(IExternalAuthProvider provider)
        {
            Task<ExternalAuthCodeResult> request = provider.RequestAuthCodeAsync();
            if (_authCodeTimeoutSeconds <= 0f) return await request;
            Task finished = await Task.WhenAny(request, Task.Delay(TimeSpan.FromSeconds(_authCodeTimeoutSeconds)));
            if (finished != request) return new ExternalAuthCodeResult(ExternalAuthStatus.TimedOut, null);
            return await request;
        }

        // ------------------------------------------------------------------ explicit account switch (IPlayerAccountSwitcher)

        public bool IsExternalSession => _backend.IsInitialized && AuthProfiles.IsExternal(_backend.ActiveProfile);

        public bool CanReturnToGuest => IsExternalSession && _backend.HasCachedSession(_backend.GuestProfile);

        public async Task<AccountSwitchResult> SignInWithProviderAsync(string providerKey)
        {
            if (_disposed || providerKey == null || !_providers.TryGetValue(providerKey, out IExternalAuthProvider provider) || !provider.IsAvailable)
            {
                return AccountSwitchResult.ProviderUnavailable;
            }

            if (!_backend.IsInitialized) return AccountSwitchResult.NotSignedIn;
            if (IsBusy) return AccountSwitchResult.Busy;
            if (IsExternalSession && IsLinkedTo(providerKey)) return AccountSwitchResult.AlreadyActive;

            _linking = true;
            string previousProfile = _backend.ActiveProfile;
            string target = AuthProfiles.ExternalOf(_backend.GuestProfile);
            try
            {
                ExternalAuthCodeResult code = await RequestCodeAsync(provider);
                switch (code.Status)
                {
                    case ExternalAuthStatus.Cancelled: return AccountSwitchResult.Cancelled;
                    case ExternalAuthStatus.TimedOut: return AccountSwitchResult.Timeout;
                    case ExternalAuthStatus.NoAccount: return AccountSwitchResult.NoProviderAccount;
                    case ExternalAuthStatus.NetworkError: return AccountSwitchResult.NetworkError;
                    case ExternalAuthStatus.ConfigurationError: return AccountSwitchResult.ProviderNotConfigured;
                    case ExternalAuthStatus.Success when !string.IsNullOrEmpty(code.AuthCode): break;
                    default: return AccountSwitchResult.ProviderSignInFailed;
                }

                if (_disposed) return AccountSwitchResult.Failed;
                try
                {
                    // Returning player: never create a new Commander here (CreateAccount = false).
                    await _backend.SignInWithProviderAsync(target, providerKey, code.AuthCode, false);
                }
                catch (AuthBackendException e)
                {
                    _log?.Invoke("[Auth] " + providerKey + " sign-in failed: " + e.Error + " - restoring the previous identity.");
                    await RestoreAfterFailedSwitchAsync(previousProfile);
                    return SwitchResultOf(e.Error);
                }

                if (_disposed) return AccountSwitchResult.Failed;
                await _backend.ReloadPlayerInfoAsync();
                OnAuthenticated(); // new Player ID -> PlayerIdChanged: online services + the account save follow
                RaiseProviderIdentity(providerKey, code.DisplayName, ProviderIdentityKind.SignedIn);
                return AccountSwitchResult.Switched;
            }
            catch (Exception e)
            {
                _log?.Invoke("[Auth] Account switch failed: " + e.GetType().Name);
                return AccountSwitchResult.Failed;
            }
            finally
            {
                _linking = false;
            }
        }

        public async Task<AccountSwitchResult> ReturnToGuestAsync()
        {
            if (_disposed || !_backend.IsInitialized) return AccountSwitchResult.NotSignedIn;
            if (IsBusy) return AccountSwitchResult.Busy;
            if (!IsExternalSession) return AccountSwitchResult.AlreadyActive;
            string guest = _backend.GuestProfile;
            if (!_backend.HasCachedSession(guest)) return AccountSwitchResult.NoSavedSession;

            _linking = true;
            try
            {
                await _backend.RestoreProfileSessionAsync(guest);
                if (_disposed) return AccountSwitchResult.Failed;
                await _backend.RefreshPlayerInfoAsync();
                OnAuthenticated();
                return AccountSwitchResult.Switched;
            }
            catch (AuthBackendException e)
            {
                // We are now in the guest profile (signed out): the normal reconnect restores its cached session.
                HandleFailure(e.Error);
                return SwitchResultOf(e.Error);
            }
            catch (Exception e)
            {
                _log?.Invoke("[Auth] Return to guest failed: " + e.GetType().Name);
                return AccountSwitchResult.Failed;
            }
            finally
            {
                _linking = false;
            }
        }

        // ------------------------------------------------------------------ sign out / provider profile (GALACTIC IDENTITY 10)

        public event Action<ProviderIdentity> ProviderIdentityConfirmed;

        private void RaiseProviderIdentity(string providerKey, string displayName, ProviderIdentityKind kind)
        {
            if (_disposed || string.IsNullOrEmpty(_playerId)) return;
            ProviderIdentityConfirmed?.Invoke(new ProviderIdentity(providerKey, _playerId, displayName, kind));
        }

        public async Task<AccountSwitchResult> SignOutToGuestAsync()
        {
            if (_disposed || !_backend.IsInitialized) return AccountSwitchResult.NotSignedIn;
            if (IsBusy) return AccountSwitchResult.Busy;
            if (!IsAuthorized) return AccountSwitchResult.NotSignedIn; // restoring / creating a guest needs the network
            string previous = _backend.ActiveProfile;
            string guest = _backend.GuestProfile;
            if (previous == guest && !HasLinkedIdentity()) return AccountSwitchResult.AlreadyActive; // already the guest

            _linking = true;
            try
            {
                if (previous != guest && _backend.HasCachedSession(guest))
                {
                    await _backend.RestoreProfileSessionAsync(guest);
                    if (_disposed) return AccountSwitchResult.Failed;
                    await _backend.ReloadPlayerInfoAsync();
                    if (!HasLinkedIdentity())
                    {
                        OnAuthenticated();
                        _log?.Invoke("[Auth] Signed out - back to the guest Commander " + ShortId(_backend.PlayerId) + ".");
                        return AccountSwitchResult.Switched;
                    }
                }

                // The guest profile holds a linked Commander (it was upgraded with Google): create ONE new guest.
                string next = NextGuestProfile(guest);
                await _backend.CreateGuestInProfileAsync(next);
                if (_disposed) return AccountSwitchResult.Failed;
                _backend.SetGuestProfile(next);
                await _backend.ReloadPlayerInfoAsync();
                OnAuthenticated();
                _log?.Invoke("[Auth] Signed out - new guest Commander " + ShortId(_backend.PlayerId) + " in its own profile.");
                return AccountSwitchResult.Switched;
            }
            catch (AuthBackendException e)
            {
                _log?.Invoke("[Auth] Sign out failed: " + e.Error + " - restoring the previous Commander.");
                await RestoreAfterFailedSwitchAsync(previous);
                return SwitchResultOf(e.Error);
            }
            catch (Exception e)
            {
                _log?.Invoke("[Auth] Sign out failed: " + e.GetType().Name);
                await RestoreAfterFailedSwitchAsync(previous);
                return AccountSwitchResult.Failed;
            }
            finally
            {
                _linking = false;
            }
        }

        private string NextGuestProfile(string current)
        {
            string root = current ?? AuthProfiles.DefaultGuest;
            int marker = root.LastIndexOf("_g", StringComparison.Ordinal);
            if (marker > 0 && int.TryParse(root.Substring(marker + 2), out _)) root = root.Substring(0, marker);
            for (int n = 1; n < 1000; n++)
            {
                string candidate = root + "_g" + n;
                if (!_backend.HasCachedSession(candidate) && candidate != current) return candidate;
            }

            return root + "_g" + DateTime.UtcNow.Ticks % 100000;
        }

        public async Task<ProviderProfileResult> RefreshProviderProfileAsync(string providerKey)
        {
            if (_disposed || providerKey == null || !_providers.TryGetValue(providerKey, out IExternalAuthProvider provider) || !provider.IsAvailable)
                return new ProviderProfileResult(ProviderProfileStatus.ProviderUnavailable);
            if (!IsAuthorized) return new ProviderProfileResult(ProviderProfileStatus.NotSignedIn);
            if (IsBusy) return new ProviderProfileResult(ProviderProfileStatus.Busy);
            if (!IsLinkedTo(providerKey)) return new ProviderProfileResult(ProviderProfileStatus.NotLinked);

            _linking = true;
            string playerBefore = _playerId;
            try
            {
                ExternalAuthCodeResult code = await RequestCodeAsync(provider);
                switch (code.Status)
                {
                    case ExternalAuthStatus.Cancelled: return new ProviderProfileResult(ProviderProfileStatus.Cancelled);
                    case ExternalAuthStatus.TimedOut: return new ProviderProfileResult(ProviderProfileStatus.Timeout);
                    case ExternalAuthStatus.NoAccount: return new ProviderProfileResult(ProviderProfileStatus.NoProviderAccount);
                    case ExternalAuthStatus.NetworkError: return new ProviderProfileResult(ProviderProfileStatus.NetworkError);
                    case ExternalAuthStatus.ConfigurationError: return new ProviderProfileResult(ProviderProfileStatus.ProviderNotConfigured);
                    case ExternalAuthStatus.Success when !string.IsNullOrEmpty(code.AuthCode): break;
                    default: return new ProviderProfileResult(ProviderProfileStatus.Failed);
                }

                if (_disposed || _playerId != playerBefore) return new ProviderProfileResult(ProviderProfileStatus.AccountChanged);
                string linked = _backend.LinkedUserId(providerKey);
                if (string.IsNullOrEmpty(linked))
                {
                    await _backend.ReloadPlayerInfoAsync();
                    linked = _backend.LinkedUserId(providerKey);
                }

                // Ownership is proven by the token SUBJECT matching the linked identity - never by e-mail or name.
                if (string.IsNullOrEmpty(code.Subject) || string.IsNullOrEmpty(linked)) return new ProviderProfileResult(ProviderProfileStatus.CannotVerify);
                if (!string.Equals(code.Subject, linked, StringComparison.Ordinal))
                {
                    _log?.Invoke("[Auth] Google profile refresh refused: the chosen account is not the one linked to this Commander.");
                    return new ProviderProfileResult(ProviderProfileStatus.WrongAccount);
                }

                if (_disposed || _playerId != playerBefore) return new ProviderProfileResult(ProviderProfileStatus.AccountChanged);
                RaiseProviderIdentity(providerKey, code.DisplayName, ProviderIdentityKind.Refreshed);
                return new ProviderProfileResult(ProviderProfileStatus.Refreshed, code.DisplayName);
            }
            catch (Exception e)
            {
                _log?.Invoke("[Auth] Google profile refresh failed: " + e.GetType().Name);
                return new ProviderProfileResult(ProviderProfileStatus.Failed);
            }
            finally
            {
                _linking = false;
            }
        }
        /// <summary>After a failed Play Games sign-in the SDK is signed out in the Play Games profile: go back to the
        /// identity we came from (its session was kept). If even that fails (offline), the bounded retry reconnects it.</summary>
        private async Task RestoreAfterFailedSwitchAsync(string previousProfile)
        {
            try
            {
                await _backend.RestoreProfileSessionAsync(previousProfile);
                if (!_disposed) OnAuthenticated();
            }
            catch (AuthBackendException e)
            {
                HandleFailure(e.Error);
            }
        }

        private static AccountSwitchResult SwitchResultOf(AuthError error)
        {
            switch (error.Kind)
            {
                case AuthErrorKind.Network:
                case AuthErrorKind.ServiceUnavailable:
                case AuthErrorKind.RateLimited: return AccountSwitchResult.NetworkError;
                case AuthErrorKind.ProviderNotConfigured: return AccountSwitchResult.ProviderNotConfigured;
                case AuthErrorKind.ProviderTokenRejected: return AccountSwitchResult.ProviderTokenRejected;
                case AuthErrorKind.AccountNotFound: return AccountSwitchResult.AccountNotFound;
                case AuthErrorKind.InvalidState: return AccountSwitchResult.NoSavedSession;
                default: return AccountSwitchResult.Failed;
            }
        }

        // ------------------------------------------------------------------ helpers

        private bool HasLinkedIdentity()
        {
            IReadOnlyList<string> keys = _backend.LinkedProviderKeys;
            return keys != null && keys.Count > 0;
        }

        private void SetState(PlayerAuthState state)
        {
            if (State == state) return;
            State = state;
            if (_disposed) return;
            _log?.Invoke("[Auth] " + state + (string.IsNullOrEmpty(_playerId) ? string.Empty : " (player " + ShortId(_playerId) + ")")
                         + (state == PlayerAuthState.AuthenticatedAnonymous || state == PlayerAuthState.AuthenticatedLinked ? " identities=[" + IdentityTypes() + "]" : string.Empty));
            StateChanged?.Invoke(state);
        }

        /// <summary>Linked identity TYPE ids as the server reported them (e.g. "google.com") - never external user ids.</summary>
        private string IdentityTypes()
        {
            IReadOnlyList<string> keys = _backend.IsInitialized ? _backend.LinkedProviderKeys : null;
            return keys == null || keys.Count == 0 ? string.Empty : string.Join(",", keys);
        }

        private void UpdatePlayerId(string playerId)
        {
            if (string.IsNullOrEmpty(playerId) || playerId == _playerId) return;
            _playerId = playerId;
            if (!_disposed) PlayerIdChanged?.Invoke(playerId);
        }

        /// <summary>Readable short form for logs and UI ("…A1B2C3").</summary>
        public static string ShortId(string playerId)
        {
            if (string.IsNullOrEmpty(playerId)) return "-";
            return playerId.Length <= 8 ? playerId : "…" + playerId.Substring(playerId.Length - 6);
        }

        public void Dispose()
        {
            if (_disposed) return;
            Unsubscribe();
            (_backend as IDisposable)?.Dispose();
            _retryTimer = -1f;
            _disposed = true;
            StateChanged = null;
            PlayerIdChanged = null;
        }
    }
}
