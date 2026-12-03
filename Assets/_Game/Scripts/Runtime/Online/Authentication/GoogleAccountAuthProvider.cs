using System.Threading.Tasks;

namespace AlienDefense.Online.Authentication
{
    /// <summary>"Continue with Google": a Google ID token from Android Credential Manager (official Sign in with Google
    /// bottom sheet, native bridge Assets/_Game/Plugins/Android/GoogleIdTokenBridge.java) for Unity Authentication
    /// LinkWithGoogleAsync / SignInWithGoogleAsync. The token's audience is the game's Web OAuth client ID - the one the
    /// Unity "Google" identity provider is configured with (read from the Play Games settings, set by Android Setup).
    ///
    /// The ID token is a credential: it goes straight to Unity Authentication and is never logged, shown or stored.
    /// Android player builds with ALIEN_GPGS only; elsewhere IsAvailable is false (no simulated sign-in).</summary>
    public sealed class GoogleAccountAuthProvider : IExternalAuthProvider
    {
        public string ProviderKey => AuthProviderKeys.Google;
        public string DisplayName => "Google";

        /// <summary>GoogleIdTokenBridge reason -> typed status; each status has its own player message
        /// (cancelled / no account / connection / Google configuration / generic failure).</summary>
        public static ExternalAuthStatus StatusOfBridgeReason(string reason)
        {
            switch (reason)
            {
                case "cancelled": return ExternalAuthStatus.Cancelled;
                case "no_account": return ExternalAuthStatus.NoAccount;
                case "network": return ExternalAuthStatus.NetworkError;
                case "failed:oauth_config":
                case "failed:provider_config": return ExternalAuthStatus.ConfigurationError;
                default: return ExternalAuthStatus.Failed; // interrupted / unsupported / parse / no_activity / unknown
            }
        }

        [System.Serializable]
        private sealed class SubjectClaim
        {
            public string sub;
        }

        /// <summary>The `sub` claim of a Google ID token (payload only - no signature check; the token came straight from
        /// Android Credential Manager). Used ONLY to compare with the linked identity; null when unreadable.</summary>
        public static string SubjectOf(string idToken)
        {
            try
            {
                string[] parts = (idToken ?? string.Empty).Split('.');
                if (parts.Length < 2) return null;
                string payload = parts[1].Replace('-', '+').Replace('_', '/');
                payload = payload.PadRight(payload.Length + (4 - payload.Length % 4) % 4, '=');
                SubjectClaim claim = UnityEngine.JsonUtility.FromJson<SubjectClaim>(System.Text.Encoding.UTF8.GetString(System.Convert.FromBase64String(payload)));
                return string.IsNullOrEmpty(claim?.sub) ? null : claim.sub;
            }
            catch (System.Exception)
            {
                return null;
            }
        }

#if ALIEN_GPGS && UNITY_ANDROID && !UNITY_EDITOR
        private static string WebClientId
        {
            get
            {
                GooglePlayGames.PlayGamesSettings settings = GooglePlayGames.PlayGamesSettings.LoadInstance();
                return settings != null ? settings.WebClientId : null;
            }
        }

        public bool IsAvailable => !string.IsNullOrEmpty(WebClientId);

        public string UnavailableReason => IsAvailable ? null : "Google sign-in is not configured in this build (missing Web client ID).";

        public Task<ExternalAuthCodeResult> RequestAuthCodeAsync()
        {
            var tcs = new TaskCompletionSource<ExternalAuthCodeResult>();
            if (UnityEngine.Application.internetReachability == UnityEngine.NetworkReachability.NotReachable)
            {
                UnityEngine.Debug.Log("[Google] Sign-in result: network (device offline, sheet not opened)");
                tcs.TrySetResult(new ExternalAuthCodeResult(ExternalAuthStatus.NetworkError, null));
                return tcs.Task;
            }

            try
            {
                using (var player = new UnityEngine.AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (UnityEngine.AndroidJavaObject activity = player.GetStatic<UnityEngine.AndroidJavaObject>("currentActivity"))
                using (var bridge = new UnityEngine.AndroidJavaClass("com.aliendefense3d.auth.GoogleIdTokenBridge"))
                {
                    string webClientId = WebClientId;
                    bridge.CallStatic("requestIdToken", activity, webClientId, new Callback(tcs, webClientId));
                }
            }
            catch (System.Exception e)
            {
                UnityEngine.Debug.LogWarning("[Google] Sign-in could not start: " + e.GetType().Name);
                tcs.TrySetResult(ExternalAuthCodeResult.Failed);
            }

            WatchForDismissedSheet(tcs);
            return tcs.Task;
        }

        private const int DismissedSheetSeconds = 15;

        /// <summary>Android can destroy the Google sheet without any answer (device QA: home, then the app's icon). The game
        /// is back in the foreground then, so an answer that is still missing some seconds after the focus returned counts
        /// as a cancellation instead of keeping "Connecting..." until the 120 s timeout. A focus loss (the sheet again)
        /// restarts the wait; an answer that arrives later is dropped (the task is already completed). Main thread.</summary>
        private static void WatchForDismissedSheet(TaskCompletionSource<ExternalAuthCodeResult> tcs)
        {
            if (tcs.Task.IsCompleted) return;
            int focusChange = 0;
            async void OnFocus(bool focused)
            {
                int mine = ++focusChange;
                if (!focused || tcs.Task.IsCompleted) return;
                await Task.Delay(DismissedSheetSeconds * 1000);
                if (mine == focusChange && tcs.TrySetResult(ExternalAuthCodeResult.Cancelled))
                    UnityEngine.Debug.Log("[Google] Sign-in result: cancelled (sheet closed without an answer)");
            }

            UnityEngine.Application.focusChanged += OnFocus;
            tcs.Task.ContinueWith(_ => UnityEngine.Application.focusChanged -= OnFocus, TaskScheduler.FromCurrentSynchronizationContext());
        }

#if ALIEN_AUTH_DRYRUN
        [System.Serializable]
        private sealed class Claims
        {
            public string aud;
            public string azp;
            public string iss;
            public long exp;
        }

        /// <summary>Non-secret facts about the token for the QA log: audience match, issuer, expiry - never the token itself.</summary>
        private static string DescribeClaims(string idToken, string webClientId)
        {
            try
            {
                string[] parts = idToken.Split('.');
                string payload = parts.Length > 1 ? parts[1].Replace('-', '+').Replace('_', '/') : string.Empty;
                payload = payload.PadRight(payload.Length + (4 - payload.Length % 4) % 4, '=');
                var claims = UnityEngine.JsonUtility.FromJson<Claims>(System.Text.Encoding.UTF8.GetString(System.Convert.FromBase64String(payload)));
                long now = System.DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                return "aud_matches_web_client=" + (claims.aud == webClientId) + " iss=" + claims.iss + " expires_in_s=" + (claims.exp - now)
                       + " azp_android_client=" + (string.IsNullOrEmpty(claims.azp) ? "-" : claims.azp.Substring(0, System.Math.Min(6, claims.azp.Length)) + "…");
            }
            catch (System.Exception e)
            {
                return "claims_unreadable(" + e.GetType().Name + ")";
            }
        }
#endif

        /// <summary>Player-initiated sign out: Credential Manager forgets the chosen account for this app (the device's
        /// Google account and Play Games stay signed in). Main thread.</summary>
        public static void ClearCredentialState()
        {
            try
            {
                using (var player = new UnityEngine.AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (UnityEngine.AndroidJavaObject activity = player.GetStatic<UnityEngine.AndroidJavaObject>("currentActivity"))
                using (var bridge = new UnityEngine.AndroidJavaClass("com.aliendefense3d.auth.GoogleIdTokenBridge"))
                {
                    bridge.CallStatic("clearCredentialState", activity);
                }
            }
            catch (System.Exception e)
            {
                UnityEngine.Debug.LogWarning("[Google] clearCredentialState failed: " + e.GetType().Name);
            }
        }

        /// <summary>Java -> C# result (called on a Credential Manager worker thread; the awaiting code resumes on Unity's
        /// main thread through its SynchronizationContext).</summary>
        private sealed class Callback : UnityEngine.AndroidJavaProxy
        {
            private readonly TaskCompletionSource<ExternalAuthCodeResult> _tcs;
            private readonly string _webClientId; // read on the main thread (Resources.Load is main-thread only)

            public Callback(TaskCompletionSource<ExternalAuthCodeResult> tcs, string webClientId) : base("com.aliendefense3d.auth.GoogleIdTokenBridge$Callback")
            {
                _tcs = tcs;
                _webClientId = webClientId;
            }

            // Runs on a Credential Manager WORKER thread: no Unity main-thread API here (Debug.Log is thread-safe;
            // Debug.isDebugBuild, Resources, PlayerPrefs are not). Always completes the task, whatever happens.
            // ReSharper disable once InconsistentNaming - Java interface method name
            public void onResult(string status, string idToken, string displayName)
            {
                try
                {
                    if (status == "success" && !string.IsNullOrEmpty(idToken))
                    {
#if ALIEN_AUTH_DRYRUN
                        // QA builds only: prove the real token came back (and was minted for our Web client) WITHOUT
                        // linking or signing in - no account changes. Never logs the token or the e-mail.
                        UnityEngine.Debug.Log("[Google][QA dry run] ID_TOKEN_RECEIVED " + DescribeClaims(idToken, _webClientId)
                                              + " display_name_present=" + !string.IsNullOrEmpty(displayName) + " - link/sign-in skipped");
                        _tcs.TrySetResult(ExternalAuthCodeResult.Cancelled);
#else
                        // subject (Google `sub`) is read on the device only to verify a profile refresh belongs to the
                        // identity already linked here; never logged or stored. Display name = presentation only.
                        _tcs.TrySetResult(new ExternalAuthCodeResult(ExternalAuthStatus.Success, idToken, displayName, SubjectOf(idToken)));
#endif
                        return;
                    }

                    // "<reason>|<ExceptionClass>|<google status code>" - safe diagnostics only (never the token, never
                    // Google's message text, which can contain an e-mail address).
                    string[] parts = (status ?? "failed:null").Split('|');
                    string reason = parts[0];
#if DEVELOPMENT_BUILD || UNITY_EDITOR || ALIEN_UGS_DEV
                    UnityEngine.Debug.Log("[Google] Sign-in result: " + reason + (parts.Length >= 3 ? " (" + parts[1] + ", google status " + parts[2] + ")" : string.Empty));
#else
                    UnityEngine.Debug.Log("[Google] Sign-in result: " + reason);
#endif
                    _tcs.TrySetResult(new ExternalAuthCodeResult(StatusOfBridgeReason(reason), null));
                }
                catch (System.Exception e)
                {
                    UnityEngine.Debug.LogWarning("[Google] Sign-in callback failed: " + e.GetType().Name);
                    _tcs.TrySetResult(ExternalAuthCodeResult.Failed);
                }
            }


        }
#else
        public bool IsAvailable => false;

        public string UnavailableReason =>
#if UNITY_ANDROID && !UNITY_EDITOR
            "Google sign-in is not enabled in this build.";
#else
            "Google sign-in works on Android devices.";
#endif

        public Task<ExternalAuthCodeResult> RequestAuthCodeAsync() => Task.FromResult(ExternalAuthCodeResult.Failed);

        public static void ClearCredentialState()
        {
            // nothing outside Android player builds
        }
#endif
    }
}
