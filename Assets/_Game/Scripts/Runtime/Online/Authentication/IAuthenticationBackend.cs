using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace AlienDefense.Online.Authentication
{
    /// <summary>Thin seam over the Unity Services / Authentication SDK so PlayerAuthenticationService can be tested
    /// without network calls. Implementations throw AuthBackendException (never SDK exception types).</summary>
    public interface IAuthenticationBackend
    {
        bool IsInitialized { get; }
        bool IsSignedIn { get; }
        bool IsAuthorized { get; }

        /// <summary>UGS environment Unity Services were initialized with by this backend; null = unknown.</summary>
        string EnvironmentName { get; }
        bool IsExpired { get; }
        bool SessionTokenExists { get; }
        string PlayerId { get; }

        /// <summary>TypeIds of the external identities linked to the signed-in player (empty for a guest).</summary>
        IReadOnlyList<string> LinkedProviderKeys { get; }

        event Action SignedIn;
        event Action SignedOut;
        event Action Expired;
        event Action<AuthBackendException> SignInFailed;

        Task InitializeAsync();
        Task SignInAnonymouslyAsync();

        /// <summary>Reloads the linked identities from the server (best effort).</summary>
        Task RefreshPlayerInfoAsync();

        /// <summary>Links the external identity proven by <paramref name="authCode"/> to the current player.</summary>
        Task LinkAsync(string providerKey, string authCode);

        /// <summary>Auth profile the SDK session lives in (see AuthProfiles); null before initialization.</summary>
        string ActiveProfile { get; }

        /// <summary>Profile of the independent guest identity of this install (changes only when signing out of a linked
        /// Commander creates a new guest - see SetGuestProfile).</summary>
        string GuestProfile { get; }

        /// <summary>True when a session is cached for <paramref name="profile"/> on this device (checked without switching).</summary>
        bool HasCachedSession(string profile);

        /// <summary>Re-reads the linked identities from the server (after a link), best effort.</summary>
        Task ReloadPlayerInfoAsync();

        /// <summary>Explicit account switch: keeps the current profile's cached session, moves to <paramref name="profile"/>
        /// and signs in there with the provider code. Never clears any session.</summary>
        Task SignInWithProviderAsync(string profile, string providerKey, string authCode, bool createAccount);

        /// <summary>External user id of the linked identity of <paramref name="providerKey"/> (Google `sub`) from the
        /// server's PlayerInfo; null when not linked / unknown. Compared on the device only, never logged.</summary>
        string LinkedUserId(string providerKey);

        /// <summary>Sets which auth profile holds the independent guest of this install (remembered per environment).</summary>
        void SetGuestProfile(string profile);

        /// <summary>Moves to <paramref name="profile"/> (which must have NO cached session) and creates a new anonymous player
        /// there - the independent guest after signing out of a linked Commander. Needs the network.</summary>
        Task CreateGuestInProfileAsync(string profile);

        /// <summary>Moves to <paramref name="profile"/> and restores ITS cached session. Never creates a player: throws
        /// InvalidState when that profile has no cached session.</summary>
        Task RestoreProfileSessionAsync(string profile);
    }

    public sealed class AuthBackendException : Exception
    {
        public AuthBackendException(AuthErrorKind kind, int code, string safeMessage = null, Exception inner = null)
            : base(safeMessage ?? kind.ToString(), inner)
        {
            Error = new AuthError(kind, code);
        }

        public AuthError Error { get; }
    }

    /// <summary>An external sign-in (Google Play Games, Game Center, ...) that can hand Unity Authentication a one-time
    /// authorization code for account linking.</summary>
    public interface IExternalAuthProvider
    {
        string ProviderKey { get; }
        string DisplayName { get; }

        /// <summary>False while the plugin / console configuration is missing - the UI then hides the action.</summary>
        bool IsAvailable { get; }

        string UnavailableReason { get; }

        /// <summary>Asks the player to sign in to the provider and returns a server auth code. The code is secret:
        /// pass it straight to Unity Authentication, never log or store it.</summary>
        Task<ExternalAuthCodeResult> RequestAuthCodeAsync();
    }

    public enum ExternalAuthStatus
    {
        Success,
        Cancelled,
        Failed,
        TimedOut,
        /// <summary>No Google account on the device (Credential Manager found nothing to offer).</summary>
        NoAccount,

        /// <summary>The device has no connection (or Google reported a network failure).</summary>
        NetworkError,

        /// <summary>Google refused to issue a token for this app: OAuth consent / test users / client ID / SHA-1
        /// set-up ("[16] Account reauth failed", "[28444]") or the Play services credential provider is missing.</summary>
        ConfigurationError
    }

    public readonly struct ExternalAuthCodeResult
    {
        public ExternalAuthCodeResult(ExternalAuthStatus status, string authCode, string displayName = null, string subject = null)
        {
            Status = status;
            AuthCode = authCode;
            DisplayName = displayName;
            Subject = subject;
        }

        public ExternalAuthStatus Status { get; }
        public string AuthCode { get; }

        /// <summary>Provider profile display name (Google account name) - presentation only, never an identity key.</summary>
        public string DisplayName { get; }

        /// <summary>Provider subject id (Google `sub`) read from the token on the device, only to check that a token
        /// belongs to the identity already linked to this Commander. Never logged, stored or shown.</summary>
        public string Subject { get; }

        public static ExternalAuthCodeResult Cancelled => new ExternalAuthCodeResult(ExternalAuthStatus.Cancelled, null);
        public static ExternalAuthCodeResult Failed => new ExternalAuthCodeResult(ExternalAuthStatus.Failed, null);
    }
}
