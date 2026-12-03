using System;
using System.Threading.Tasks;

namespace AlienDefense.Online.Authentication
{
    /// <summary>The one authentication entry point of the game (owned by ApplicationCompositionRoot, handed out through
    /// ApplicationServices.PlayerAuthentication). Online features (leaderboards, friends, seasons, cloud save) read the
    /// identity from here and never initialize Unity Services or sign in on their own.
    ///
    /// The Unity Player ID is an online identity only - it is not the local save's ProfileId and never decides which
    /// local progress is loaded.</summary>
    public interface IPlayerAuthenticationService
    {
        PlayerAuthState State { get; }

        /// <summary>Unity Player ID, or null before the first successful sign-in.</summary>
        string PlayerId { get; }

        /// <summary>True only with a valid, unexpired access token - the check online services must use.</summary>
        bool IsAuthorized { get; }

        /// <summary>UGS environment in use ("production" / "development"); null when it could not be set explicitly -
        /// online WRITES must then be refused.</summary>
        string EnvironmentName { get; }

        /// <summary>A cached session exists on this device (a returning player keeps the same Player ID).</summary>
        bool HasCachedSession { get; }

        /// <summary>Signed in without any external identity linked (guest).</summary>
        bool IsAnonymous { get; }

        /// <summary>A connect or link operation is running.</summary>
        bool IsBusy { get; }

        AuthError LastError { get; }

        /// <summary>Seconds until the next automatic retry, or -1 when none is scheduled.</summary>
        float SecondsUntilAutoRetry { get; }

        /// <summary>Fired on the main thread whenever State changes.</summary>
        event Action<PlayerAuthState> StateChanged;

        /// <summary>Fired when the Player ID becomes known or changes (online services must reload their identity).</summary>
        event Action<string> PlayerIdChanged;

        /// <summary>Starts Unity Services + anonymous sign-in once. Repeated calls return the running task.</summary>
        Task InitializeAsync();

        /// <summary>Anonymous sign-in, reusing the cached session (same Player ID) when one exists.</summary>
        Task<bool> SignInAnonymouslyAsync();

        /// <summary>Manual retry: resets the automatic retry budget and connects again (no-op while busy).</summary>
        Task<bool> RetryAsync();

        bool IsProviderAvailable(string providerKey);
        bool IsLinkedTo(string providerKey);

        /// <summary>Links an external identity to the CURRENT player (keeps the Player ID). Never switches accounts.</summary>
        Task<AccountLinkResult> LinkProviderAsync(string providerKey);
    }
}
