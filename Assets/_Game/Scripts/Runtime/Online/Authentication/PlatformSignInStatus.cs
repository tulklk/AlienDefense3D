using System;

namespace AlienDefense.Online.Authentication
{
    /// <summary>Google Play Games PLATFORM sign-in (Play Games Services v2 signs the player in automatically when the game
    /// starts; Google shows its own welcome banner). This is a separate identity from the Unity Authentication player:
    /// a Connected platform never changes or replaces the Unity Player ID.</summary>
    public enum PlatformSignInState
    {
        /// <summary>Not an Android build with Play Games enabled (Editor, other platforms).</summary>
        NotAvailable,
        NotStarted,
        Connecting,
        Connected,
        /// <summary>The player is not signed in to Play Games (automatic sign-in declined / no Play Games account).</summary>
        NotSignedIn,
        Offline,
        /// <summary>Play Games answered with an internal error while online: configuration (APP_ID / SHA-1 / tester list).</summary>
        RequiresSetup
    }

    public interface IPlatformSignInStatus
    {
        PlatformSignInState PlatformState { get; }

        /// <summary>The Play Games display name when Connected and the SDK provides it; otherwise empty.</summary>
        string PlatformDisplayName { get; }

        /// <summary>Raised when PlatformState changes (may arrive from a plugin callback - listeners refresh on their next frame).</summary>
        event Action PlatformStateChanged;

        /// <summary>Starts the automatic platform sign-in once per app run (later calls do nothing). Never blocks, never
        /// requests a server code, never touches Unity Authentication.</summary>
        void StartAutomaticSignIn();
    }

    /// <summary>Lets the account UI find a configured external provider (implemented by PlayerAuthenticationService).</summary>
    public interface IAuthProviderDirectory
    {
        IExternalAuthProvider FindProvider(string providerKey);
    }
}
