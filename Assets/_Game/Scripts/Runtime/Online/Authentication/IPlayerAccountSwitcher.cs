using System.Threading.Tasks;

namespace AlienDefense.Online.Authentication
{
    /// <summary>Explicit, player-confirmed account switching - implemented by the same PlayerAuthenticationService (not
    /// a second auth system). Kept separate from IPlayerAuthenticationService so online services that only read the
    /// identity never see these operations.
    ///
    /// Safety contract: the guest identity's cached session is never signed out with credentials cleared, overwritten
    /// or deleted. An external (Google / Play Games) sign-in runs in its own auth profile (AuthProfiles), so returning to the guest is always
    /// possible on this device. The local save is never touched (it is not tied to the Unity Player ID).</summary>
    public interface IPlayerAccountSwitcher
    {
        /// <summary>The session is an external (Google / Play Games) commander (switched to from the guest on this device).</summary>
        bool IsExternalSession { get; }

        /// <summary>A guest session is still cached on this device and can be restored.</summary>
        bool CanReturnToGuest { get; }

        /// <summary>Returning player: signs in with the provider (the Unity player linked to it, or a NEW player linked
        /// to it when none exists). Call only after the player confirmed. On any failure the guest session is restored.</summary>
        Task<AccountSwitchResult> SignInWithProviderAsync(string providerKey);

        /// <summary>Back to the guest commander of this device (its cached session; never creates a player).</summary>
        Task<AccountSwitchResult> ReturnToGuestAsync();

        /// <summary>SIGN OUT: leaves the current Commander (its session stays cached - nothing is unlinked or deleted) for
        /// the independent guest of this install: restores it, or - when the guest profile itself holds a linked
        /// Commander - creates ONE new guest in a new profile. Needs the network. Rolls back on failure.</summary>
        Task<AccountSwitchResult> SignOutToGuestAsync();

        /// <summary>"Use Google Name" for a Commander that is already linked: asks the provider for a fresh credential and
        /// accepts its display name ONLY when the credential's subject equals the identity linked to this Commander.</summary>
        Task<ProviderProfileResult> RefreshProviderProfileAsync(string providerKey);
    }
}
