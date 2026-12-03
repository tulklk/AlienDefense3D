namespace AlienDefense.Online.Authentication
{
    /// <summary>Where the player's Unity Authentication session stands. Gameplay never waits on any of these: every
    /// state other than the two Authenticated ones simply means "online features unavailable right now".</summary>
    public enum PlayerAuthState
    {
        NotInitialized,
        Initializing,
        SigningIn,
        AuthenticatedAnonymous,
        AuthenticatedLinked,
        Offline,
        Failed,
        SessionExpired
    }

    /// <summary>Why the last operation failed - typed, so UI and retry logic never parse SDK messages.</summary>
    public enum AuthErrorKind
    {
        None,
        Network,
        ServiceUnavailable,
        RateLimited,
        InitializationFailed,
        InvalidSession,
        InvalidState,
        AccountAlreadyLinked,
        AccountLinkLimit,
        ProviderNotConfigured,
        Banned,
        Unknown,

        /// <summary>Unity rejected the provider token itself (e.g. "invalid audience": the Google provider in the Unity
        /// dashboard is set up with a different Web client ID). A configuration error, not the player's fault.</summary>
        ProviderTokenRejected,

        /// <summary>Returning-player sign-in with CreateAccount=false: no Unity player is linked to that provider account.</summary>
        AccountNotFound
    }

    /// <summary>Safe error summary: a kind and the SDK error code only. Never carries tokens or raw SDK text.</summary>
    public readonly struct AuthError
    {
        public static readonly AuthError None = new AuthError(AuthErrorKind.None, 0);

        public AuthError(AuthErrorKind kind, int code)
        {
            Kind = kind;
            Code = code;
        }

        public AuthErrorKind Kind { get; }
        public int Code { get; }
        public bool IsError => Kind != AuthErrorKind.None;

        /// <summary>Failures worth retrying automatically (connection or service side, not the player's session).</summary>
        public bool IsTransient => Kind == AuthErrorKind.Network || Kind == AuthErrorKind.ServiceUnavailable
                                   || Kind == AuthErrorKind.RateLimited || Kind == AuthErrorKind.InitializationFailed;

        public override string ToString() => Kind + (Code != 0 ? " (" + Code + ")" : string.Empty);
    }

    public enum AccountLinkResult
    {
        Linked,
        ProviderUnavailable,
        NotSignedIn,
        Busy,
        AlreadyLinkedToThisPlayer,
        /// <summary>The external account already belongs to another Unity player. Nothing was changed.</summary>
        AlreadyLinkedToAnotherPlayer,
        Cancelled,
        NetworkError,
        Failed,
        /// <summary>The provider never answered (dialog left open, Play Games stuck). Nothing was changed.</summary>
        Timeout,
        /// <summary>The provider's own sign-in failed (Play Games missing / not a tester / sign-in error). Nothing was changed.</summary>
        ProviderSignInFailed,
        /// <summary>Unity rejected the provider configuration or code (identity provider not set up). Nothing was changed.</summary>
        ProviderNotConfigured,
        /// <summary>The server answered but the Player ID is not the one we started with - never reported as success.</summary>
        IdentityMismatch,
        /// <summary>No account of that provider on the device (e.g. no Google account added). Nothing was changed.</summary>
        NoProviderAccount,

        /// <summary>Unity Authentication rejected the provider token (configuration: invalid audience). Nothing was changed.</summary>
        ProviderTokenRejected
    }

    /// <summary>Outcome of an explicit, player-confirmed account switch (returning Play Games player / back to guest).</summary>
    public enum AccountSwitchResult
    {
        Switched,
        AlreadyActive,
        Cancelled,
        ProviderUnavailable,
        NotSignedIn,
        Busy,
        NetworkError,
        ProviderSignInFailed,
        ProviderNotConfigured,
        Timeout,
        /// <summary>The identity to return to has no saved session on this device. Nothing was changed.</summary>
        NoSavedSession,
        Failed,
        NoProviderAccount,
        ProviderTokenRejected,

        /// <summary>Returning player: this Google account is not linked to any Commander yet (nothing was created).</summary>
        AccountNotFound,

        /// <summary>Feature gate off for this build / environment (account-bound save not approved here).</summary>
        Disabled,

        /// <summary>The identity changed but its save could not be verified: the current data was protected.</summary>
        RecoveryRequired
    }

    /// <summary>Unity Authentication caches one session per PROFILE. The guest keeps the base profile for life; an
    /// external sign-in (account switch with Google or Play Games) runs in its own sibling profile, so the guest's session is never overwritten or
    /// deleted and the player can always switch back.</summary>
    public static class AuthProfiles
    {
        public const string DefaultGuest = "default";
        public const string ExternalSuffix = "_ext";

        public static string ExternalOf(string guestProfile) => (guestProfile ?? DefaultGuest) + ExternalSuffix;
        public static bool IsExternal(string profile) => profile != null && profile.EndsWith(ExternalSuffix, System.StringComparison.Ordinal);
        public static string GuestOf(string profile) =>
            IsExternal(profile) ? profile.Substring(0, profile.Length - ExternalSuffix.Length) : profile ?? DefaultGuest;

        /// <summary>True for every profile this install derives from its base guest: the base itself, the newer guests
        /// created by Sign Out ("base_g1", "base_g2"...) and the external sibling ("..._ext") of any of them. A profile of
        /// another base ("default" versus "devbuild": production versus development) never belongs.</summary>
        public static bool BelongsTo(string profile, string baseGuest)
        {
            if (string.IsNullOrEmpty(profile) || string.IsNullOrEmpty(baseGuest)) return false;
            string guest = GuestOf(profile);
            if (guest == baseGuest) return true;
            string prefix = baseGuest + "_g";
            return guest.StartsWith(prefix, System.StringComparison.Ordinal) && int.TryParse(guest.Substring(prefix.Length), out _);
        }

        /// <summary>The profile to open at startup: the one last used while its session is still cached, else the guest.
        /// (Device QA 2026-11-25: "devbuild_g1_ext" - a Commander signed back in after a Sign Out - was not recognised, so
        /// every restart dropped the player to the guest.)</summary>
        public static string ResumeProfile(string lastUsed, string baseGuest, string guest, System.Func<string, bool> hasSession) =>
            BelongsTo(lastUsed, baseGuest) && hasSession(lastUsed) ? lastUsed : guest;
    }

    /// <summary>Provider keys used by Unity Authentication (PlayerInfo.Identities[].TypeId).</summary>
    public static class AuthProviderKeys
    {
        public const string GooglePlayGames = "google-play-games";
        /// <summary>Google account (Sign in with Google ID token) - Unity Authentication typeId "google.com".</summary>
        public const string Google = "google.com";
        public const string AppleGameCenter = "apple-game-center";
    }
}
