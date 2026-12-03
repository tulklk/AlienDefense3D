using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AlienDefense.Online.Friends;

namespace AlienDefense.Online.Social
{
    /// <summary>The Galactic Alliance screen keeps its service and its lists; where Social is enabled its WRITES go through
    /// galactic_social instead of the Friends SDK (Access Control refuses direct relationship writes there). Lists, live
    /// events and presence still come from the wrapped UnityFriendsBackend. Production keeps the plain backend.</summary>
    public sealed class ServerFriendsBackend : IFriendsBackend, IAccountScopedFriendsBackend
    {
        private readonly IFriendsBackend _lists;
        private readonly SocialGateway _gateway;

        public ServerFriendsBackend(IFriendsBackend lists, SocialGateway gateway)
        {
            _lists = lists;
            _gateway = gateway;
        }

        public bool IsInitialized => _lists.IsInitialized;
        public IReadOnlyList<FriendEntry> Friends => _lists.Friends;
        public IReadOnlyList<FriendEntry> IncomingRequests => _lists.IncomingRequests;
        public IReadOnlyList<FriendEntry> OutgoingRequests => _lists.OutgoingRequests;
        public IReadOnlyList<FriendEntry> Blocked => _lists.Blocked;

        public event Action Changed
        {
            add => _lists.Changed += value;
            remove => _lists.Changed -= value;
        }

        public Task InitializeAsync() => _lists.InitializeAsync();
        public Task RefreshAsync() => _lists.RefreshAsync();
        public Task SendRequestByNameAsync(string fullName) => Write("send", fullName);
        public Task AcceptAsync(string memberId) => Write("accept", memberId);
        public Task DeclineAsync(string memberId) => Write("decline", memberId);
        public Task CancelOutgoingAsync(string memberId) => Write("cancel", memberId);
        public Task RemoveFriendAsync(string memberId) => Write("remove", memberId);
        public Task BlockAsync(string memberId) => Write("block", memberId);
        public Task UnblockAsync(string memberId) => Write("unblock", memberId);
        public void ResetForAccount() => (_lists as IAccountScopedFriendsBackend)?.ResetForAccount();

        private async Task Write(string action, string target)
        {
            SocialResult<StateDto> r = await _gateway.MutateAsync<StateDto>(action, new TargetPayload { target = target });
            if (!r.Succeeded) throw new FriendsBackendException(Kind(r.Error));
            try
            {
                await _lists.RefreshAsync();
            }
            catch (FriendsBackendException)
            {
                // the server confirmed the action; the lists catch up with the next event or refresh
            }
        }

        private static FriendsErrorKind Kind(SocialErrorCode error)
        {
            switch (error)
            {
                case SocialErrorCode.AuthenticationRequired:
                case SocialErrorCode.SessionExpired: return FriendsErrorKind.NotSignedIn;
                case SocialErrorCode.NetworkUnavailable: return FriendsErrorKind.Network;
                case SocialErrorCode.PlayerNotFound:
                case SocialErrorCode.RequestNotFound: return FriendsErrorKind.NotFound;
                case SocialErrorCode.AlreadyFriends:
                case SocialErrorCode.RequestAlreadySent: return FriendsErrorKind.AlreadyExists;
                case SocialErrorCode.SelfNotAllowed: return FriendsErrorKind.TargetingSelf;
                case SocialErrorCode.BlockedByYou:
                case SocialErrorCode.PrivacyRestricted: return FriendsErrorKind.Blocked;
                case SocialErrorCode.RateLimited:
                case SocialErrorCode.FriendLimitReached:
                case SocialErrorCode.BlockLimitReached:
                case SocialErrorCode.PendingRequestLimitReached: return FriendsErrorKind.RateLimited;
                case SocialErrorCode.FeatureDisabled: return FriendsErrorKind.ServiceDisabled;
                default: return FriendsErrorKind.Unknown;
            }
        }
    }
}
