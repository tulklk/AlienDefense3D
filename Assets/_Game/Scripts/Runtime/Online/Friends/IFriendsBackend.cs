using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace AlienDefense.Online.Friends
{
    public enum FriendsErrorKind
    {
        None,
        NotSignedIn,
        Network,
        NotFound,
        AlreadyExists,
        TargetingSelf,
        Blocked,
        RateLimited,
        ServiceDisabled,
        Unknown
    }

    /// <summary>One person in a relationship list, as much as the game needs: id (never shown raw), public name.</summary>
    public readonly struct FriendEntry
    {
        public FriendEntry(string memberId, string fullName)
        {
            MemberId = memberId;
            FullName = fullName;
        }

        public string MemberId { get; }

        /// <summary>Public Unity Player Name ("Name#12345"), untrusted - shown through CommanderNamePolicy only.</summary>
        public string FullName { get; }
    }

    public sealed class FriendsBackendException : Exception
    {
        public FriendsBackendException(FriendsErrorKind kind, int code = 0, Exception inner = null) : base(kind.ToString(), inner)
        {
            Kind = kind;
            Code = code;
        }

        public FriendsErrorKind Kind { get; }
        public int Code { get; }
    }

    /// <summary>A backend that holds one account's lists and must forget them at once when the account changes.</summary>
    public interface IAccountScopedFriendsBackend
    {
        void ResetForAccount();
    }

    /// <summary>Seam over Unity Gaming Services Friends (com.unity.services.friends 1.4.1) so GalacticFriendsService is
    /// testable offline. Implementations throw FriendsBackendException only.</summary>
    public interface IFriendsBackend
    {
        bool IsInitialized { get; }
        IReadOnlyList<FriendEntry> Friends { get; }
        IReadOnlyList<FriendEntry> IncomingRequests { get; }
        IReadOnlyList<FriendEntry> OutgoingRequests { get; }
        IReadOnlyList<FriendEntry> Blocked { get; }

        /// <summary>Fired (main thread) when the server pushes a relationship change.</summary>
        event Action Changed;

        Task InitializeAsync();
        Task RefreshAsync();

        /// <summary>Sends a friend request to the player whose public name is <paramref name="fullName"/> ("Name#12345").</summary>
        Task SendRequestByNameAsync(string fullName);

        /// <summary>Accepting an incoming request = adding that member as a friend.</summary>
        Task AcceptAsync(string memberId);
        Task DeclineAsync(string memberId);
        Task CancelOutgoingAsync(string memberId);
        Task RemoveFriendAsync(string memberId);
        Task BlockAsync(string memberId);
        Task UnblockAsync(string memberId);
    }
}
