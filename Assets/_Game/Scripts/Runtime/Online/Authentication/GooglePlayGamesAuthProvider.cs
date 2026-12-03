using System;
using System.Threading.Tasks;
#if ALIEN_GPGS && UNITY_ANDROID && !UNITY_EDITOR
using GooglePlayGames;
using GooglePlayGames.BasicApi;
#endif

namespace AlienDefense.Online.Authentication
{
    /// <summary>Google Play Games (plugin v2.3.0, Play Games Services v2).
    ///
    /// 1. PLATFORM sign-in (IPlatformSignInStatus): StartAutomaticSignIn runs once per app run from
    ///    ApplicationCompositionRoot. Play Games signs the player in automatically and Google shows its own welcome
    ///    banner (we never draw one). We only read the result: no server code, no Unity Authentication call - the
    ///    Unity Player ID is untouched whatever happens here.
    /// 2. Server auth code (IExternalAuthProvider) for LinkWithGooglePlayGamesAsync / SignInWithGooglePlayGamesAsync,
    ///    only from an explicit player action.
    ///
    /// Active only in Android player builds with the scripting define ALIEN_GPGS. Elsewhere: NotAvailable, no simulated
    /// sign-in.</summary>
    public sealed class GooglePlayGamesAuthProvider : IExternalAuthProvider, IPlatformSignInStatus
    {
        public const float AutomaticSignInTimeoutSeconds = 20f;

        public string ProviderKey => AuthProviderKeys.GooglePlayGames;
        public string DisplayName => "Google Play Games";

        public event Action PlatformStateChanged;
        public string PlatformDisplayName { get; private set; } = string.Empty;

        private void SetPlatformState(PlatformSignInState state)
        {
            if (PlatformState == state) return;
            PlatformState = state;
            PlatformStateChanged?.Invoke();
        }

#if ALIEN_GPGS && UNITY_ANDROID && !UNITY_EDITOR
        private static bool _activated;
        private bool _autoStarted;

        public PlatformSignInState PlatformState { get; private set; } = PlatformSignInState.NotStarted;
        public bool IsAvailable => true;
        public string UnavailableReason => null;

        private static void EnsureActivated()
        {
            if (_activated) return;
            PlayGamesPlatform.Activate();
            _activated = true;
        }

        public void StartAutomaticSignIn()
        {
            if (_autoStarted) return; // exactly once per app run (the composition root lives for the whole session)
            _autoStarted = true;
            SetPlatformState(PlatformSignInState.Connecting);
            try
            {
                EnsureActivated();
                PlayGamesPlatform.Instance.Authenticate(OnAutomaticResult);
                _ = TimeoutAsync();
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogWarning("[PlayGames] Automatic sign-in could not start: " + e.GetType().Name);
                SetPlatformState(PlatformSignInState.RequiresSetup);
            }
        }

        private void OnAutomaticResult(SignInStatus status)
        {
            switch (status)
            {
                case SignInStatus.Success:
                    string name = null;
                    try { name = PlayGamesPlatform.Instance.GetUserDisplayName(); }
                    catch (Exception) { /* name is optional */ }
                    PlatformDisplayName = name ?? string.Empty;
                    SetPlatformState(PlatformSignInState.Connected);
                    break;
                case SignInStatus.Canceled:
                    SetPlatformState(PlatformSignInState.NotSignedIn);
                    break;
                default:
                    SetPlatformState(UnityEngine.Application.internetReachability == UnityEngine.NetworkReachability.NotReachable
                        ? PlatformSignInState.Offline
                        : PlatformSignInState.RequiresSetup);
                    break;
            }

            UnityEngine.Debug.Log("[PlayGames] Automatic platform sign-in: " + status + " -> " + PlatformState);
        }

        private async Task TimeoutAsync()
        {
            await Task.Delay(TimeSpan.FromSeconds(AutomaticSignInTimeoutSeconds));
            if (PlatformState != PlatformSignInState.Connecting) return;
            UnityEngine.Debug.Log("[PlayGames] Automatic platform sign-in did not answer in time.");
            SetPlatformState(UnityEngine.Application.internetReachability == UnityEngine.NetworkReachability.NotReachable
                ? PlatformSignInState.Offline
                : PlatformSignInState.NotSignedIn);
        }

        public Task<ExternalAuthCodeResult> RequestAuthCodeAsync()
        {
            var tcs = new TaskCompletionSource<ExternalAuthCodeResult>();
            try
            {
                EnsureActivated();
                if (PlayGamesPlatform.Instance.IsAuthenticated())
                {
                    RequestCode(tcs);
                    return tcs.Task;
                }

                // Not signed in to Play Games yet: the player asked for it, so show the Play Games sign-in UI.
                PlayGamesPlatform.Instance.ManuallyAuthenticate(manual =>
                {
                    if (manual == SignInStatus.Success)
                    {
                        OnAutomaticResult(manual);
                        RequestCode(tcs);
                    }
                    else
                    {
                        tcs.TrySetResult(manual == SignInStatus.Canceled ? ExternalAuthCodeResult.Cancelled : ExternalAuthCodeResult.Failed);
                    }
                });
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogWarning("[PlayGames] Sign-in could not start: " + e.GetType().Name);
                tcs.TrySetResult(ExternalAuthCodeResult.Failed);
            }

            return tcs.Task;
        }

        private static void RequestCode(TaskCompletionSource<ExternalAuthCodeResult> tcs)
        {
            // One-time server auth code; Unity Authentication exchanges it server-side (the Web client secret lives
            // only in the Unity Cloud identity provider settings). Never log or store it.
            PlayGamesPlatform.Instance.RequestServerSideAccess(true, code =>
                tcs.TrySetResult(string.IsNullOrEmpty(code)
                    ? ExternalAuthCodeResult.Failed
                    : new ExternalAuthCodeResult(ExternalAuthStatus.Success, code)));
        }
#else
        public PlatformSignInState PlatformState { get; private set; } = PlatformSignInState.NotAvailable;
        public bool IsAvailable => false;

        public string UnavailableReason =>
#if UNITY_ANDROID && !UNITY_EDITOR
            "Google Play Games is not enabled in this build.";
#else
            "Play Games authentication is available on Android.";
#endif

        public void StartAutomaticSignIn()
        {
        }

        public Task<ExternalAuthCodeResult> RequestAuthCodeAsync() => Task.FromResult(ExternalAuthCodeResult.Failed);

        // keeps the compiler quiet about the unused helper in non-Android builds
        internal void ForTests(PlatformSignInState state) => SetPlatformState(state);
#endif
    }
}
