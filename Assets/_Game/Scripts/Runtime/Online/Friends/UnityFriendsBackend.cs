using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AlienDefense.Online.Social;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Friends;
using Unity.Services.Friends.Exceptions;
using Unity.Services.Friends.Models;
using Unity.Services.Friends.Notifications;
using Unity.Services.Friends.Options;

namespace AlienDefense.Online.Friends
{
    /// <summary>IFriendsBackend over Unity Gaming Services Friends 1.4.1. Profiles are requested so lists can show public
    /// names. Presence is requested only where Social is enabled (friends see it, subject to the player's "show online"
    /// setting); elsewhere other players never see when you are online. Only an error kind and code leave this class.
    ///
    /// Account safety: the SDK keeps ONE list. If the account changes while it initializes it would stay initialized with
    /// the previous account's lists, so every (re)initialization that did not start from a clean SDK reads the lists again,
    /// and nothing is exposed for another Player ID than the one it was read for.</summary>
    public sealed class UnityFriendsBackend : IFriendsBackend, IPresenceBackend, IAccountScopedFriendsBackend
    {
        private readonly bool _withPresence;
        private readonly Dictionary<string, PresenceRecord> _presence = new Dictionary<string, PresenceRecord>();
        private string _owner;
        private bool _wasDisconnected;
        private bool _loadingNames;

        public UnityFriendsBackend(bool withPresence = false)
        {
            _withPresence = withPresence;
        }

        public bool IsPresenceReady => _withPresence && IsInitialized && IsOwnerSignedIn;
        public event Action PresenceChanged;
        public event Action Reconnected;

        private readonly List<FriendEntry> _friends = new List<FriendEntry>();
        private readonly List<FriendEntry> _incoming = new List<FriendEntry>();
        private readonly List<FriendEntry> _outgoing = new List<FriendEntry>();
        private readonly List<FriendEntry> _blocked = new List<FriendEntry>();
        private bool _hooked;

        public bool IsInitialized { get; private set; }
        public IReadOnlyList<FriendEntry> Friends => _friends;
        public IReadOnlyList<FriendEntry> IncomingRequests => _incoming;
        public IReadOnlyList<FriendEntry> OutgoingRequests => _outgoing;
        public IReadOnlyList<FriendEntry> Blocked => _blocked;
        public event Action Changed;

        public async Task InitializeAsync()
        {
            EnsureSignedIn();
            string player = AuthenticationService.Instance.PlayerId;
            bool clean = !SdkInitialized();
            await Run(async () =>
            {
                var options = new InitializeOptions().WithMemberPresence(_withPresence).WithMemberProfile(true).WithEvents(true);
                await FriendsService.Instance.InitializeAsync(options);
            });
            if (!clean || AuthenticationService.Instance.PlayerId != player)
            {
                EnsureSignedIn();
                player = AuthenticationService.Instance.PlayerId;
                await Run(() => FriendsService.Instance.ForceRelationshipsRefreshAsync());
            }

            if (AuthenticationService.Instance.PlayerId != player) throw new FriendsBackendException(FriendsErrorKind.NotSignedIn);
            _owner = player;

            if (!_hooked)
            {
                _hooked = true;
                FriendsService.Instance.RelationshipAdded += added =>
                {
                    Rebuild();
                    _ = LoadMissingNamesAsync();
                };
                FriendsService.Instance.RelationshipDeleted += _ => Rebuild();
                FriendsService.Instance.PresenceUpdated += e => HandlePresence(e.ID, e.Presence);
                FriendsService.Instance.NotificationsConnectivityChanged += e => HandleConnectivity(e.State);
            }

            IsInitialized = true;
            Rebuild();
        }

        public async Task RefreshAsync()
        {
            EnsureReady();
            await Run(() => FriendsService.Instance.ForceRelationshipsRefreshAsync());
            Rebuild();
        }

        public Task SendRequestByNameAsync(string fullName) => Mutate(() => FriendsService.Instance.AddFriendByNameAsync(fullName));
        public Task AcceptAsync(string memberId) => Mutate(() => FriendsService.Instance.AddFriendAsync(memberId));
        public Task DeclineAsync(string memberId) => Mutate(() => FriendsService.Instance.DeleteIncomingFriendRequestAsync(memberId));
        public Task CancelOutgoingAsync(string memberId) => Mutate(() => FriendsService.Instance.DeleteOutgoingFriendRequestAsync(memberId));
        public Task RemoveFriendAsync(string memberId) => Mutate(() => FriendsService.Instance.DeleteFriendAsync(memberId));
        /// <summary>Unity keeps a FRIEND relationship when one side blocks (verified on development 2026-11-23), so
        /// blocking an ally first ends the friendship - the blocked player then no longer sees the blocker either.</summary>
        public Task BlockAsync(string memberId) => Mutate(async () =>
        {
            if (IsFriend(memberId))
            {
                try
                {
                    await FriendsService.Instance.DeleteFriendAsync(memberId);
                }
                catch (FriendsServiceException e) when (e.ErrorCode == FriendsErrorCode.FriendshipDoesNotExist)
                {
                    // already gone (concurrent remove): blocking still proceeds
                }
            }

            await FriendsService.Instance.AddBlockAsync(memberId);
        });

        private bool IsFriend(string memberId)
        {
            for (int i = 0; i < _friends.Count; i++)
            {
                if (_friends[i].MemberId == memberId) return true;
            }

            return false;
        }
        public Task UnblockAsync(string memberId) => Mutate(() => FriendsService.Instance.DeleteBlockAsync(memberId));

        /// <summary>A live event carries no profile (measured 2026-11-25): read the lists once so the new person has a name.</summary>
        private async Task LoadMissingNamesAsync()
        {
            if (_loadingNames || !(HasNameless(_incoming) || HasNameless(_friends) || HasNameless(_outgoing))) return;
            _loadingNames = true;
            try
            {
                await RefreshAsync();
            }
            catch (FriendsBackendException)
            {
                // the person stays listed without a name until the next refresh
            }
            finally
            {
                _loadingNames = false;
            }
        }

        private static bool HasNameless(List<FriendEntry> list) => list.Exists(e => string.IsNullOrEmpty(e.FullName));

        public void ResetForAccount()
        {
            IsInitialized = false;
            _owner = null;
            _wasDisconnected = false;
            _friends.Clear();
            _incoming.Clear();
            _outgoing.Clear();
            _blocked.Clear();
            _presence.Clear();
        }

        // ------------------------------------------------------------------ presence

        public async Task PublishAsync(PresenceRecord record)
        {
            EnsureReady();
            Availability availability = record.Availability == PresenceAvailability.Online ? Availability.Online
                : record.Availability == PresenceAvailability.Invisible ? Availability.Invisible
                : Availability.Offline;
            await Run(() => FriendsService.Instance.SetPresenceAsync(availability, new SocialActivity { status = record.Activity ?? string.Empty, at = record.AtUnixSeconds }));
        }

        public void PublishBeforePause(PresenceRecord record)
        {
            if (!IsPresenceReady || !AuthenticationService.Instance.IsAuthorized) return;
            var activity = new PauseActivity { status = record.Activity ?? string.Empty, at = record.AtUnixSeconds };
            var body = new PauseBody { availability = record.Availability == PresenceAvailability.Invisible ? "INVISIBLE" : "OFFLINE", activity = activity };
            // the same public endpoint and player token the SDK uses; the native request keeps running while Unity is paused
            var request = new UnityEngine.Networking.UnityWebRequest("https://social.services.api.unity.com/v1/presence", "POST")
            {
                uploadHandler = new UnityEngine.Networking.UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(UnityEngine.JsonUtility.ToJson(body))),
                downloadHandler = new UnityEngine.Networking.DownloadHandlerBuffer(),
                timeout = 10
            };
            request.SetRequestHeader("Content-Type", "application/json");
            request.SetRequestHeader("Authorization", "Bearer " + AuthenticationService.Instance.AccessToken);
            request.SendWebRequest().completed += _ => request.Dispose();
        }

        [Serializable]
        private sealed class PauseBody
        {
            public string availability;
            public PauseActivity activity;
        }

        [Serializable]
        private sealed class PauseActivity
        {
            public string status;
            public long at;
        }

        public bool TryGetPresence(string memberId, out PresenceRecord record)
        {
            record = default;
            return memberId != null && IsPresenceReady && _presence.TryGetValue(memberId, out record);
        }

        private void HandlePresence(string memberId, Presence presence)
        {
            if (!IsPresenceReady || string.IsNullOrEmpty(memberId)) return;
            _presence[memberId] = Read(presence);
            PresenceChanged?.Invoke();
        }

        private void HandleConnectivity(FriendsEventConnectionState state)
        {
            if (state == FriendsEventConnectionState.Subscribed)
            {
                bool again = _wasDisconnected && IsInitialized && IsOwnerSignedIn;
                _wasDisconnected = false;
                if (again) Reconnected?.Invoke();
            }
            else if (state != FriendsEventConnectionState.Subscribing && state != FriendsEventConnectionState.Unknown)
            {
                _wasDisconnected = true;
            }
        }

        private static PresenceRecord Read(Presence presence)
        {
            if (presence == null) return default;
            PresenceAvailability availability = presence.Availability == Availability.Online || presence.Availability == Availability.Busy || presence.Availability == Availability.Away ? PresenceAvailability.Online
                : presence.Availability == Availability.Offline ? PresenceAvailability.Offline
                : presence.Availability == Availability.Invisible ? PresenceAvailability.Invisible
                : PresenceAvailability.Unknown;
            SocialActivity activity = null;
            try
            {
                activity = presence.GetActivity<SocialActivity>();
            }
            catch (Exception)
            {
                // no activity, or one written by another client version: availability only
            }

            return new PresenceRecord(availability, activity != null ? activity.status : null, activity != null ? activity.at : 0L);
        }

        private bool IsOwnerSignedIn => _owner != null && UnityServices.State == ServicesInitializationState.Initialized && AuthenticationService.Instance.PlayerId == _owner;

        private static bool SdkInitialized()
        {
            try
            {
                return FriendsService.Instance.Relationships != null;
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        }

        private async Task Mutate(Func<Task> call)
        {
            EnsureReady();
            await Run(call);
            Rebuild();
        }

        private void Rebuild()
        {
            // a late event of the previous account, or of an account that just signed out
            if (!IsInitialized || !IsOwnerSignedIn || !SdkInitialized()) return;
            _presence.Clear();
            Fill(_friends, FriendsService.Instance.Friends);
            Fill(_incoming, FriendsService.Instance.IncomingFriendRequests);
            Fill(_outgoing, FriendsService.Instance.OutgoingFriendRequests);
            Fill(_blocked, FriendsService.Instance.Blocks);
            // A blocked player is never shown as an ally or a request, whatever the service still lists.
            for (int i = 0; i < _blocked.Count; i++)
            {
                string id = _blocked[i].MemberId;
                _friends.RemoveAll(f => f.MemberId == id);
                _incoming.RemoveAll(f => f.MemberId == id);
            }

            if (_withPresence)
            {
                foreach (Relationship r in FriendsService.Instance.Friends)
                {
                    if (r?.Member != null && !string.IsNullOrEmpty(r.Member.Id)) _presence[r.Member.Id] = Read(r.Member.Presence);
                }
            }

            Changed?.Invoke();
        }

        private static void Fill(List<FriendEntry> target, IReadOnlyList<Relationship> source)
        {
            target.Clear();
            if (source == null) return;
            for (int i = 0; i < source.Count; i++)
            {
                Member m = source[i]?.Member;
                // a refresh and its late live event can both add the same person: list everyone once
                if (m == null || string.IsNullOrEmpty(m.Id) || target.Exists(x => x.MemberId == m.Id)) continue;
                target.Add(new FriendEntry(m.Id, m.Profile != null ? m.Profile.Name : null));
            }
        }

        private void EnsureReady()
        {
            EnsureSignedIn();
            if (!IsInitialized || !IsOwnerSignedIn) throw new FriendsBackendException(FriendsErrorKind.NotSignedIn);
        }

        private static void EnsureSignedIn()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized || !AuthenticationService.Instance.IsAuthorized)
            {
                throw new FriendsBackendException(FriendsErrorKind.NotSignedIn);
            }
        }

        private static async Task Run(Func<Task> call)
        {
            try
            {
                await call();
            }
            catch (FriendsServiceException e)
            {
                throw new FriendsBackendException(Map(e), (int)e.ErrorCode, e);
            }
            catch (InvalidOperationException e)
            {
                throw new FriendsBackendException(FriendsErrorKind.NotSignedIn, 0, e); // the SDK was reset by a sign-out meanwhile
            }
            catch (RequestFailedException e)
            {
                FriendsErrorKind kind = e.ErrorCode == CommonErrorCodes.TransportError || e.ErrorCode == CommonErrorCodes.Timeout ? FriendsErrorKind.Network
                    : e.ErrorCode == CommonErrorCodes.TooManyRequests ? FriendsErrorKind.RateLimited
                    : FriendsErrorKind.Unknown;
                throw new FriendsBackendException(kind, e.ErrorCode, e);
            }
        }

        private static FriendsErrorKind Map(FriendsServiceException e)
        {
            switch (e.ErrorCode)
            {
                case FriendsErrorCode.UserTargetingSelf: return FriendsErrorKind.TargetingSelf;
                case FriendsErrorCode.RelationshipAlreadyExists:
                case FriendsErrorCode.FriendshipAlreadyExists:
                case FriendsErrorCode.DuplicateMember: return FriendsErrorKind.AlreadyExists;
                case FriendsErrorCode.FriendshipDoesNotExist:
                case FriendsErrorCode.UnknownProfileName: return FriendsErrorKind.NotFound;
                case FriendsErrorCode.ActionUnauthorizedWhenBlocked: return FriendsErrorKind.Blocked;
                case FriendsErrorCode.ProjectNotEnabled: return FriendsErrorKind.ServiceDisabled;
            }

            if ((int)e.StatusCode == 404) return FriendsErrorKind.NotFound;
            // 409 = duplicate request or a request towards someone who blocked you (verified on development).
            if ((int)e.StatusCode == 409) return FriendsErrorKind.AlreadyExists;
            if ((int)e.StatusCode == 429) return FriendsErrorKind.RateLimited;
            if ((int)e.StatusCode == 401 || (int)e.StatusCode == 403) return FriendsErrorKind.NotSignedIn;
            return FriendsErrorKind.Unknown;
        }
    }

    /// <summary>Presence activity sent to friends: a coarse status and the heartbeat time. Nothing else.</summary>
    [UnityEngine.Scripting.Preserve]
    [System.Runtime.Serialization.DataContract]
    public sealed class SocialActivity
    {
        [UnityEngine.Scripting.Preserve]
        public SocialActivity()
        {
        }

        [UnityEngine.Scripting.Preserve]
        [System.Runtime.Serialization.DataMember(Name = "status")]
        public string status { get; set; }

        [UnityEngine.Scripting.Preserve]
        [System.Runtime.Serialization.DataMember(Name = "at")]
        public long at { get; set; }
    }
}
