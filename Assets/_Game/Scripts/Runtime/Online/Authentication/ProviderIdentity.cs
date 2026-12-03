using System;

namespace AlienDefense.Online.Authentication
{
    public enum ProviderIdentityKind
    {
        /// <summary>LinkWithGoogleAsync succeeded (same Player ID).</summary>
        Linked,

        /// <summary>Returning player: SignInWithGoogleAsync succeeded (the Commander linked to that Google account).</summary>
        SignedIn,

        /// <summary>"Use Google Name": a fresh token was proven to belong to the identity already linked here.</summary>
        Refreshed
    }

    /// <summary>Raised by PlayerAuthenticationService ONLY after Unity Authentication confirmed the operation, for the Player
    /// ID that is active at that moment. DisplayName is presentation data (may be null); it never identifies anyone.</summary>
    public readonly struct ProviderIdentity
    {
        public ProviderIdentity(string providerKey, string playerId, string displayName, ProviderIdentityKind kind)
        {
            ProviderKey = providerKey;
            PlayerId = playerId;
            DisplayName = displayName;
            Kind = kind;
        }

        public string ProviderKey { get; }
        public string PlayerId { get; }
        public string DisplayName { get; }
        public ProviderIdentityKind Kind { get; }
    }

    /// <summary>Separate from IPlayerAuthenticationService so read-only consumers / test fakes are not affected.</summary>
    public interface IProviderIdentityEvents
    {
        event Action<ProviderIdentity> ProviderIdentityConfirmed;
    }

    public enum ProviderProfileStatus
    {
        Refreshed,
        NotLinked,

        /// <summary>The chosen Google account is NOT the one linked to this Commander: nothing changed.</summary>
        WrongAccount,

        /// <summary>The token's subject or the linked identity could not be read: nothing changed.</summary>
        CannotVerify,
        Cancelled,
        NoProviderAccount,
        NetworkError,
        ProviderNotConfigured,
        Timeout,
        Busy,
        ProviderUnavailable,
        NotSignedIn,
        AccountChanged,
        Failed
    }

    public readonly struct ProviderProfileResult
    {
        public ProviderProfileResult(ProviderProfileStatus status, string displayName = null)
        {
            Status = status;
            DisplayName = displayName;
        }

        public ProviderProfileStatus Status { get; }
        public string DisplayName { get; }
    }
}
