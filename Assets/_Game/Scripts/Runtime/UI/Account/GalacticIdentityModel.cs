using AlienDefense.Online.Authentication;

namespace AlienDefense.UI.Account
{
    /// <summary>What the player last did on the Galactic Identity screen (drives the feedback line; cleared on reopen).</summary>
    public enum IdentityOutcome
    {
        None,
        Linked,
        AlreadyLinkedHere,
        Conflict,
        Cancelled,
        Timeout,
        ProviderFailed,
        ProviderNotConfigured,
        NoProviderAccount,
        Network,
        NotSignedIn,
        Mismatch,
        Failed,
        SwitchedToExternal,
        ReturnedToGuest,
        NoSavedSession,

        /// <summary>Unity Authentication rejected the Google token (invalid audience / provider set-up).</summary>
        AuthConfiguration,

        /// <summary>Sign Out finished: this device is in Guest Mode, the linked Commander is untouched.</summary>
        SignedOut,

        /// <summary>Returning sign-in: that Google account has no Commander (nothing was created).</summary>
        AccountNotFound,

        /// <summary>The action is switched off for this build / environment (feature gate).</summary>
        FeatureDisabled,

        /// <summary>The identity changed but its save could not be verified: saves are paused, nothing overwritten.</summary>
        RecoveryRequired,

        /// <summary>A one-line message from the presenter (name saved ...), IdentityInputs.NoticeText.</summary>
        Notice
    }

    /// <summary>An account operation the screen started and is waiting for.</summary>
    public enum IdentityOperation
    {
        None,
        LinkingGoogle,
        SigningIn,
        ReturningToGuest,
        SigningOut,
        SavingName
    }

    public enum IdentityTone
    {
        Neutral,
        Info,
        Success,
        Warning,
        Error
    }

    /// <summary>The white "Continue with Google" button (Google branding: the visual stays the same in every state;
    /// only the label, a spinner / check next to it and the enabled state change).</summary>
    public enum GoogleButtonState
    {
        Normal,
        Loading,
        Connected,
        Disabled
    }

    public enum IdentitySecondaryAction
    {
        None,
        SignInWithGoogle,
        ReturnToGuest
    }

    /// <summary>Everything the screen needs from the real services, captured at one moment.</summary>
    public struct IdentityInputs
    {
        public PlayerAuthState State;
        public bool AuthBusy;
        public bool Authorized;
        public string PlayerId;
        public string Environment;
        public float SecondsUntilRetry;

        public bool GoogleLinked;
        public bool GoogleAvailable;
        public string GoogleUnavailableReason;
        public bool PlayGamesLinked;

        public PlatformSignInState PlatformState;
        public string PlatformName;

        public bool ExternalSession;
        public bool CanReturnToGuest;
        public IdentityOperation Operation;
        public IdentityOutcome Outcome;

        /// <summary>AccountSessionCoordinator.CanSignOut (feature gate + save isolation ready).</summary>
        public bool SignOutAllowed;

        /// <summary>AccountSessionCoordinator.CanReturningSignIn (feature gate + save isolation ready).</summary>
        public bool ReturningSignInAllowed;

        /// <summary>AccountSessionCoordinator.RecoveryRequired: saves paused to protect the data.</summary>
        public bool RecoveryRequired;

        /// <summary>The name service exists (Edit Name works on this device).</summary>
        public bool NamesAvailable;

        public string NoticeText;
        public IdentityTone NoticeTone;
    }

    /// <summary>The rendered state of the screen. GalacticIdentityModel.Build is a pure function of IdentityInputs, so
    /// every state (guest, connecting, connected, errors, conflict, Editor) is unit-tested without a scene.</summary>
    public struct IdentityViewModel
    {
        public string HeaderTitle;
        public string HeaderSubtitle;
        public string AccountTitle;
        public bool AccountTitleConnected;
        public string StatusText;
        public IdentityTone StatusTone;
        public bool StatusBusy;
        public bool Connected;

        public GoogleButtonState GoogleState;
        public string GoogleLabel;
        public bool GoogleInteractable;
        public bool GoogleInvites;

        public string SecondaryLabel;
        public bool SecondaryVisible;
        public bool SecondaryInteractable;
        public IdentitySecondaryAction SecondaryAction;

        public string CardMessage;
        public IdentityTone CardTone;

        public string PlayGamesLine;
        public IdentityTone PlayGamesTone;
        public bool PlayGamesBusy;

        public bool ShowConflict;

        /// <summary>The conflict sheet's "Switch Account" (only when a safe returning sign-in exists).</summary>
        public bool ConflictSwitchAvailable;

        public bool EditNameVisible;
        public bool EditNameInteractable;

        /// <summary>Sign Out: Google Commanders only, only where the save isolation gate is on.</summary>
        public bool SignOutVisible;
        public bool SignOutInteractable;

        public bool RetryConnectionVisible;
        public bool RetryConnectionInteractable;
        public string NetworkLine;
        public IdentityTone NetworkTone;
    }

    public static class GalacticIdentityModel
    {
        public const string Title = "GALACTIC IDENTITY";
        public const string Subtitle = "SECURE YOUR COMMANDER";
        public const string LinkedTitle = "IDENTITY LINKED";
        public const string GoogleLabel = "Continue with Google";
        public const string Description = "Link your Google account to this Commander.";
        public const string ConflictTitle = "ACCOUNT ALREADY CONNECTED";
        public const string ConflictBody =
            "This Google account is linked to another Commander.\n\nNothing was changed: this Commander, its Player ID and the progress on this device are exactly as before.";

        public static IdentityViewModel Build(IdentityInputs i)
        {
            var m = new IdentityViewModel { HeaderTitle = Title, HeaderSubtitle = Subtitle };
            bool online = i.State == PlayerAuthState.AuthenticatedAnonymous || i.State == PlayerAuthState.AuthenticatedLinked;
            bool connecting = i.State == PlayerAuthState.Initializing || i.State == PlayerAuthState.SigningIn;
            bool operating = i.Operation != IdentityOperation.None;
            bool busy = operating || i.AuthBusy || connecting;

            // ---- Commander identity: Google (account protection) and Play Games (platform) are never mixed up
            m.Connected = online && i.GoogleLinked;
            m.AccountTitleConnected = m.Connected;
            // Offline / reconnecting the server identities are unknown: never claim "guest" for an account that may
            // be linked (found on device QA with a Google-linked Commander in airplane mode).
            m.AccountTitle = m.Connected ? "GOOGLE COMMANDER" : i.ExternalSession && i.PlayGamesLinked ? "PLAY GAMES COMMANDER"
                : online ? "GUEST COMMANDER" : "COMMANDER";
            switch (i.Operation)
            {
                case IdentityOperation.LinkingGoogle:
                    Status(ref m, "CONNECTING TO GOOGLE...", IdentityTone.Info, true);
                    break;
                case IdentityOperation.SigningIn:
                    Status(ref m, "SIGNING IN WITH GOOGLE...", IdentityTone.Info, true);
                    break;
                case IdentityOperation.ReturningToGuest:
                    Status(ref m, "RESTORING GUEST COMMANDER...", IdentityTone.Info, true);
                    break;
                case IdentityOperation.SigningOut:
                    Status(ref m, "SIGNING OUT...", IdentityTone.Info, true);
                    break;
                default:
                    if (i.RecoveryRequired) Status(ref m, "PROGRESS PROTECTED", IdentityTone.Warning, false);
                    else if (m.Connected) Status(ref m, "GOOGLE ACCOUNT CONNECTED", IdentityTone.Success, false);
                    else if (online && i.PlayGamesLinked) Status(ref m, "PLAY GAMES ACCOUNT LINKED", IdentityTone.Success, false);
                    else if (online && i.PlatformState == PlatformSignInState.Connected) Status(ref m, "PLAY GAMES CONNECTED", IdentityTone.Info, false);
                    else if (online) Status(ref m, "ACCOUNT NOT LINKED", IdentityTone.Warning, false);
                    else if (connecting) Status(ref m, "CONNECTING TO THE GALAXY...", IdentityTone.Info, true);
                    else Status(ref m, i.State == PlayerAuthState.SessionExpired ? "RECONNECTING..." : "OFFLINE", IdentityTone.Neutral,
                        i.State == PlayerAuthState.SessionExpired && i.AuthBusy);
                    break;
            }

            if (i.Outcome == IdentityOutcome.Linked && m.Connected) m.HeaderTitle = LinkedTitle;

            // ---- "Continue with Google" (primary)
            if (m.Connected)
            {
                m.GoogleState = GoogleButtonState.Connected;
                m.GoogleLabel = "Connected with Google";
            }
            else if (i.Operation == IdentityOperation.LinkingGoogle || i.Operation == IdentityOperation.SigningIn)
            {
                m.GoogleState = GoogleButtonState.Loading;
                m.GoogleLabel = "Connecting to Google...";
            }
            else if (!i.GoogleAvailable)
            {
                m.GoogleState = GoogleButtonState.Disabled;
                m.GoogleLabel = GoogleLabel;
            }
            else
            {
                m.GoogleLabel = GoogleLabel;
                m.GoogleInteractable = online && i.Authorized && !busy;
                m.GoogleState = m.GoogleInteractable ? GoogleButtonState.Normal : GoogleButtonState.Disabled;
                m.GoogleInvites = m.GoogleInteractable;
            }

            // ---- secondary: returning player sign-in (only where each Commander has its own save - feature gate), or
            // the legacy "back to the guest" link for an external session - only in builds without the gated Sign Out (it
            // does not go through the account coordinator) and never offline (found on device QA)
            if (i.GoogleAvailable && !m.Connected && !i.ExternalSession && i.ReturningSignInAllowed)
            {
                m.SecondaryVisible = true;
                m.SecondaryAction = IdentitySecondaryAction.SignInWithGoogle;
                m.SecondaryLabel = "Already have an account? Sign in";
                m.SecondaryInteractable = !busy && online; // a sign-in needs the network (found offline on device QA)
            }
            else if (i.ExternalSession && i.CanReturnToGuest && online && !i.SignOutAllowed)
            {
                m.SecondaryVisible = true;
                m.SecondaryAction = IdentitySecondaryAction.ReturnToGuest;
                m.SecondaryLabel = "Switch back to the guest Commander";
                m.SecondaryInteractable = !busy;
            }

            // ---- Commander actions: Edit Name (every Commander), Sign Out (Google Commanders, gated)
            m.EditNameVisible = i.NamesAvailable;
            m.EditNameInteractable = m.EditNameVisible && !busy && !i.RecoveryRequired;
            m.SignOutVisible = m.Connected && i.SignOutAllowed;
            m.SignOutInteractable = m.SignOutVisible && !busy;
            m.ConflictSwitchAvailable = i.ReturningSignInAllowed && online && !busy;

            // ---- message under the button
            m.CardMessage = Feedback(i, m, out IdentityTone tone);
            if (m.CardMessage != null) m.CardTone = tone;
            else
            {
                m.CardTone = IdentityTone.Neutral;
                m.CardMessage = DefaultMessage(i, online, m.Connected);
            }

            m.ShowConflict = i.Outcome == IdentityOutcome.Conflict && !operating;

            // ---- Google Play Games status (small, secondary)
            PlayGames(i, ref m);

            // ---- network line + retry
            m.RetryConnectionVisible = !online && !connecting && i.State != PlayerAuthState.NotInitialized;
            m.RetryConnectionInteractable = m.RetryConnectionVisible && !busy;
            if (online)
            {
                m.NetworkLine = "ONLINE" + (string.IsNullOrEmpty(i.Environment) || i.Environment == "production" ? string.Empty : "  -  " + i.Environment.ToUpperInvariant());
                m.NetworkTone = IdentityTone.Success;
            }
            else if (connecting || busy)
            {
                m.NetworkLine = "CONNECTING...";
                m.NetworkTone = IdentityTone.Info;
            }
            else
            {
                m.NetworkLine = i.SecondsUntilRetry >= 0f ? "OFFLINE  -  RETRY IN " + (int)System.Math.Ceiling(i.SecondsUntilRetry) + "s" : "OFFLINE";
                m.NetworkTone = IdentityTone.Neutral;
            }

            return m;
        }

        private static void Status(ref IdentityViewModel m, string text, IdentityTone tone, bool busy)
        {
            m.StatusText = text;
            m.StatusTone = tone;
            m.StatusBusy = busy;
        }

        private static void PlayGames(IdentityInputs i, ref IdentityViewModel m)
        {
            switch (i.PlatformState)
            {
                case PlatformSignInState.Connected:
                    m.PlayGamesLine = string.IsNullOrEmpty(i.PlatformName) ? "Connected" : "Connected as " + i.PlatformName;
                    m.PlayGamesTone = IdentityTone.Success;
                    break;
                case PlatformSignInState.Connecting:
                case PlatformSignInState.NotStarted:
                    m.PlayGamesLine = "Connecting...";
                    m.PlayGamesTone = IdentityTone.Info;
                    m.PlayGamesBusy = true;
                    break;
                case PlatformSignInState.Offline:
                    m.PlayGamesLine = "Offline";
                    m.PlayGamesTone = IdentityTone.Neutral;
                    break;
                case PlatformSignInState.NotSignedIn:
                    m.PlayGamesLine = "Not signed in";
                    m.PlayGamesTone = IdentityTone.Neutral;
                    break;
                case PlatformSignInState.RequiresSetup:
                    m.PlayGamesLine = "Needs setup";
                    m.PlayGamesTone = IdentityTone.Warning;
                    break;
                default:
                    m.PlayGamesLine = "Available on Android";
                    m.PlayGamesTone = IdentityTone.Neutral;
                    break;
            }
        }

        private static string DefaultMessage(IdentityInputs i, bool online, bool connected)
        {
            if (connected)
            {
                return i.ExternalSession
                    ? "Signed in with Google. This Commander's online identity and rankings are active on this device."
                    : "Your Google account is connected to this Commander.";
            }

            if (!i.GoogleAvailable) return string.IsNullOrEmpty(i.GoogleUnavailableReason) ? Description : i.GoogleUnavailableReason;
            if (!online) return "Connect to the Galactic network to link your Google account.";
            return Description;
        }

        private static string Feedback(IdentityInputs i, IdentityViewModel m, out IdentityTone tone)
        {
            tone = IdentityTone.Neutral;
            switch (i.Operation)
            {
                case IdentityOperation.LinkingGoogle:
                case IdentityOperation.SigningIn:
                    tone = IdentityTone.Info;
                    return "Choose your Google account. Your Commander stays safe while we connect.";
                case IdentityOperation.ReturningToGuest:
                    tone = IdentityTone.Info;
                    return "Restoring the guest Commander saved on this device...";
                case IdentityOperation.SigningOut:
                    tone = IdentityTone.Info;
                    return "Saving this Commander's progress and returning to Guest Mode...";
            }

            if (i.RecoveryRequired)
            {
                tone = IdentityTone.Warning;
                return "This Commander's progress could not be verified. Saving is paused so nothing is overwritten - restart the game to retry.";
            }

            switch (i.Outcome)
            {
                case IdentityOutcome.Notice:
                    if (string.IsNullOrEmpty(i.NoticeText)) return null;
                    tone = i.NoticeTone;
                    return i.NoticeText;
                case IdentityOutcome.SignedOut:
                    tone = IdentityTone.Success;
                    return "You are in Guest Mode. Your linked Commander remains available - sign in with Google to return.";
                case IdentityOutcome.AccountNotFound:
                    tone = IdentityTone.Warning;
                    return "This Google account has no Commander yet. Nothing was changed - use Continue with Google to link it.";
                case IdentityOutcome.FeatureDisabled:
                    tone = IdentityTone.Warning;
                    return "This account action is not available in this version. Nothing was changed.";
                case IdentityOutcome.RecoveryRequired:
                    tone = IdentityTone.Warning;
                    return "Progress could not be verified, so saving is paused. Nothing was deleted - restart the game to retry.";
                case IdentityOutcome.Linked:
                    if (!m.Connected) return null;
                    tone = IdentityTone.Success;
                    return "Your Google account is connected to this Commander. Same Player ID, same progress.";
                case IdentityOutcome.AlreadyLinkedHere:
                    tone = IdentityTone.Success;
                    return "This Commander is already connected to Google.";
                case IdentityOutcome.Conflict:
                    tone = IdentityTone.Warning;
                    return "This Google account is linked to another Commander. Nothing was changed.";
                case IdentityOutcome.Cancelled:
                    return "Login cancelled. Nothing was changed.";
                case IdentityOutcome.NoProviderAccount:
                    tone = IdentityTone.Warning;
                    return "No Google account available. Add one in Android Settings, then try again.";
                case IdentityOutcome.Timeout:
                    tone = IdentityTone.Warning;
                    return "Google did not respond in time. Nothing was changed - please try again.";
                case IdentityOutcome.ProviderFailed:
                    tone = IdentityTone.Error;
                    return "Google sign-in could not complete. Please try again.";
                case IdentityOutcome.ProviderNotConfigured:
                    tone = IdentityTone.Error;
                    return "Google sign-in is temporarily unavailable. Your Commander is unchanged.";
                case IdentityOutcome.AuthConfiguration:
                    tone = IdentityTone.Error;
                    return "Authentication configuration error. Your Commander is unchanged.";
                case IdentityOutcome.Network:
                    tone = IdentityTone.Warning;
                    return "Check your connection. Nothing was changed.";
                case IdentityOutcome.NotSignedIn:
                    tone = IdentityTone.Warning;
                    return "Connect to the Galactic network first, then connect your Google account.";
                case IdentityOutcome.Mismatch:
                    tone = IdentityTone.Error;
                    return "The server answered with a different Commander identity, so the link was not confirmed. Nothing on this device was deleted.";
                case IdentityOutcome.Failed:
                    tone = IdentityTone.Error;
                    return "The account service could not complete the request. Nothing was changed - try again later.";
                case IdentityOutcome.SwitchedToExternal:
                    tone = IdentityTone.Success;
                    return "Signed in with Google. Your guest Commander is still saved on this device.";
                case IdentityOutcome.ReturnedToGuest:
                    tone = IdentityTone.Success;
                    return "Back to your guest Commander on this device.";
                case IdentityOutcome.NoSavedSession:
                    tone = IdentityTone.Warning;
                    return "There is no saved guest session on this device. Nothing was changed.";
                default:
                    return null;
            }
        }

        public static IdentityOutcome OutcomeOf(AccountLinkResult result)
        {
            switch (result)
            {
                case AccountLinkResult.Linked: return IdentityOutcome.Linked;
                case AccountLinkResult.AlreadyLinkedToThisPlayer: return IdentityOutcome.AlreadyLinkedHere;
                case AccountLinkResult.AlreadyLinkedToAnotherPlayer: return IdentityOutcome.Conflict;
                case AccountLinkResult.Cancelled: return IdentityOutcome.Cancelled;
                case AccountLinkResult.Timeout: return IdentityOutcome.Timeout;
                case AccountLinkResult.NoProviderAccount: return IdentityOutcome.NoProviderAccount;
                case AccountLinkResult.ProviderSignInFailed:
                case AccountLinkResult.ProviderUnavailable: return IdentityOutcome.ProviderFailed;
                case AccountLinkResult.ProviderNotConfigured: return IdentityOutcome.ProviderNotConfigured;
                case AccountLinkResult.NetworkError: return IdentityOutcome.Network;
                case AccountLinkResult.ProviderTokenRejected: return IdentityOutcome.AuthConfiguration;
                case AccountLinkResult.NotSignedIn: return IdentityOutcome.NotSignedIn;
                case AccountLinkResult.IdentityMismatch: return IdentityOutcome.Mismatch;
                case AccountLinkResult.Busy: return IdentityOutcome.None;
                default: return IdentityOutcome.Failed;
            }
        }

        public static IdentityOutcome OutcomeOf(AccountSwitchResult result, bool toGuest)
        {
            switch (result)
            {
                case AccountSwitchResult.Switched: return toGuest ? IdentityOutcome.ReturnedToGuest : IdentityOutcome.SwitchedToExternal;
                case AccountSwitchResult.AlreadyActive: return IdentityOutcome.None;
                case AccountSwitchResult.Cancelled: return IdentityOutcome.Cancelled;
                case AccountSwitchResult.Timeout: return IdentityOutcome.Timeout;
                case AccountSwitchResult.NoProviderAccount: return IdentityOutcome.NoProviderAccount;
                case AccountSwitchResult.ProviderSignInFailed:
                case AccountSwitchResult.ProviderUnavailable: return IdentityOutcome.ProviderFailed;
                case AccountSwitchResult.ProviderNotConfigured: return IdentityOutcome.ProviderNotConfigured;
                case AccountSwitchResult.NetworkError: return IdentityOutcome.Network;
                case AccountSwitchResult.ProviderTokenRejected: return IdentityOutcome.AuthConfiguration;
                case AccountSwitchResult.NotSignedIn: return IdentityOutcome.NotSignedIn;
                case AccountSwitchResult.NoSavedSession: return IdentityOutcome.NoSavedSession;
                case AccountSwitchResult.AccountNotFound: return IdentityOutcome.AccountNotFound;
                case AccountSwitchResult.Disabled: return IdentityOutcome.FeatureDisabled;
                case AccountSwitchResult.RecoveryRequired: return IdentityOutcome.RecoveryRequired;
                case AccountSwitchResult.Busy: return IdentityOutcome.None;
                default: return IdentityOutcome.Failed;
            }
        }

        /// <summary>Player ID chip: the short ID, "offline" while the session cannot be checked, or "not assigned yet"
        /// for a brand-new player whose first sign-in has not finished.</summary>
        public static string IdLine(string playerId, PlayerAuthState state)
        {
            if (!string.IsNullOrEmpty(playerId)) return "ID " + ShortId(playerId);
            return state == PlayerAuthState.Offline || state == PlayerAuthState.SessionExpired ? "ID: offline" : "ID: not assigned yet";
        }

        /// <summary>"…A1B2C3" - never the full ID on one long line.</summary>
        public static string ShortId(string playerId) => PlayerAuthenticationService.ShortId(playerId);
    }
}
