using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AlienDefense.Online.Friends;
using AlienDefense.Online.Identity;

namespace AlienDefense.Online.Social
{
    /// <summary>Friends, requests and blocks of the signed-in player.
    ///
    /// Lists : Unity Friends (the same GalacticFriendsService the Galactic Alliance screen uses, with live events) - one
    ///         authority, no second copy on our side.
    /// Writes: galactic_social only (privacy, blocks and limits are checked on the server; a client cannot write
    ///         relationships directly where the Access Control statements are active). One action per player at a time,
    ///         never retried automatically; the lists are refreshed after every confirmed action.
    /// Nothing is shown as done before the server confirmed it.</summary>
    public sealed class SocialRelationshipService : IDisposable
    {
        public const int CardsPerCall = 20;
        private static readonly TimeSpan CardTime = TimeSpan.FromSeconds(120);

        private readonly SocialGateway _gateway;
        private readonly SocialSessionCoordinator _sessions;
        private readonly GalacticFriendsService _friends;
        private readonly IFriendsBackend _lists;
        private readonly SocialProfileCache _cache;
        private readonly Action<string> _log;
        private readonly HashSet<string> _busy = new HashSet<string>();
        private readonly Dictionary<string, RelationshipState> _states = new Dictionary<string, RelationshipState>();
        private readonly Dictionary<string, RelationshipState> _handles = new Dictionary<string, RelationshipState>(StringComparer.OrdinalIgnoreCase);
        private readonly List<SocialPerson> _friendList = new List<SocialPerson>();
        private readonly List<SocialPerson> _incoming = new List<SocialPerson>();
        private readonly List<SocialPerson> _outgoing = new List<SocialPerson>();
        private readonly List<SocialPerson> _blocked = new List<SocialPerson>();
        private bool _loadingCards;

        public SocialRelationshipService(SocialGateway gateway, SocialSessionCoordinator sessions, GalacticFriendsService friends,
            IFriendsBackend lists, SocialProfileCache cache, Action<string> log = null)
        {
            _gateway = gateway;
            _sessions = sessions;
            _friends = friends;
            _lists = lists;
            _cache = cache;
            _log = log;
            _friends.Changed += Rebuild;
            _sessions.SessionChanged += HandleSession;
        }

        /// <summary>The lists belong to the signed-in player and were read in this session.</summary>
        public bool IsLoaded => _friends.State == FriendsState.Ready && _sessions.HasIdentity && _friends.LoadedFor == _sessions.Current.PlayerId;

        /// <summary>The last refresh failed: the lists may be out of date.</summary>
        public bool IsStale { get; private set; }
        public IReadOnlyList<SocialPerson> Friends => _friendList;
        public IReadOnlyList<SocialPerson> Incoming => _incoming;
        public IReadOnlyList<SocialPerson> Outgoing => _outgoing;
        public IReadOnlyList<SocialPerson> Blocked => _blocked;

        /// <summary>Presence lookup, set by SocialService.</summary>
        internal Func<string, SocialPresence> PresenceOf { get; set; }

        /// <summary>A confirmed action: (the target as the caller named it, the new state).</summary>
        internal event Action<string, RelationshipState> Confirmed;

        public event Action Changed;

        public RelationshipState StateOf(string memberId)
        {
            if (!IsLoaded || string.IsNullOrEmpty(memberId)) return RelationshipState.Unknown;
            if (memberId == _sessions.Current.PlayerId) return RelationshipState.Self;
            return _states.TryGetValue(memberId, out RelationshipState s) ? s : RelationshipState.None;
        }

        /// <summary>State towards the owner of a unique public handle ("Name#12345"); Unknown while the lists are not current.</summary>
        public RelationshipState StateOfHandle(string handle)
        {
            if (!IsLoaded || IsStale || string.IsNullOrEmpty(handle)) return RelationshipState.Unknown;
            return _handles.TryGetValue(handle, out RelationshipState s) ? s : RelationshipState.None;
        }

        public bool IsBusy(string target) => target != null && _busy.Contains(target);

        public async Task<SocialResult> LoadAsync()
        {
            SocialErrorCode refused = _gateway.Preflight();
            if (refused != SocialErrorCode.None) return new SocialResult(refused, "client");
            SocialSession session = _sessions.Current;
            await _friends.EnsureLoadedAsync();
            if (!session.IsCurrent) return new SocialResult(SocialErrorCode.OperationCancelled, "account_changed");
            if (IsLoaded) return default;
            return new SocialResult(_friends.State == FriendsState.Offline ? SocialErrorCode.NetworkUnavailable : SocialErrorCode.ServiceUnavailable, "friends_" + _friends.State);
        }

        /// <summary>Reconcile with the server (reconnect, resume, opening the screen).</summary>
        public async Task<SocialResult> RefreshAsync()
        {
            if (!IsLoaded) return await LoadAsync();
            SocialErrorCode refused = _gateway.Preflight();
            if (refused != SocialErrorCode.None)
            {
                SetStale(true);
                return new SocialResult(refused, "client");
            }

            SocialSession session = _sessions.Current;
            SocialErrorCode error = await RefreshListsAsync();
            return session.IsCurrent ? new SocialResult(error) : new SocialResult(SocialErrorCode.OperationCancelled, "account_changed");
        }

        /// <summary>Finishes interrupted block clean-ups on the server and warms the first 20 cards. Once per session.</summary>
        internal async Task WarmUpAsync()
        {
            SocialResult<CardsDto> r = await _gateway.ReadAsync<CardsDto>("overview", new EmptyPayload());
            if (r.Succeeded) Store(r.Value);
        }

        /// <summary>Loads the missing / expired public cards of the people in the lists (the screen calls it for what it
        /// shows). Batches of 20; safe to call repeatedly.</summary>
        public async Task LoadCardsAsync(IReadOnlyList<SocialPerson> people)
        {
            if (_loadingCards || people == null) return;
            _loadingCards = true;
            SocialSession session = _sessions.Current;
            try
            {
                var missing = new List<string>();
                foreach (SocialPerson p in people)
                {
                    PublicProfile c = _cache.Find(p.MemberId);
                    if (c == null || c.IsStale || _gateway.UtcNow - c.FetchedUtc > CardTime) missing.Add(p.MemberId);
                }

                for (int i = 0; i < missing.Count; i += CardsPerCall)
                {
                    var page = new CardsPayload { targets = missing.GetRange(i, Math.Min(CardsPerCall, missing.Count - i)) };
                    SocialResult<CardsDto> r = await _gateway.ReadAsync<CardsDto>("cards", page);
                    if (!session.IsCurrent || !r.Succeeded) return;
                    Store(r.Value);
                }
            }
            finally
            {
                if (session.IsCurrent) _loadingCards = false;
            }
        }

        /// <summary><paramref name="target"/>: Friend Code or unique handle (or a member id that is already in the lists).</summary>
        public Task<SocialResult> SendAsync(string target) => ActAsync(SocialAction.Send, target);
        public Task<SocialResult> AcceptAsync(string target) => ActAsync(SocialAction.Accept, target);
        public Task<SocialResult> DeclineAsync(string target) => ActAsync(SocialAction.Decline, target);
        public Task<SocialResult> CancelAsync(string target) => ActAsync(SocialAction.Cancel, target);
        public Task<SocialResult> RemoveAsync(string target) => ActAsync(SocialAction.Remove, target);
        public Task<SocialResult> BlockAsync(string target) => ActAsync(SocialAction.Block, target);
        public Task<SocialResult> UnblockAsync(string target) => ActAsync(SocialAction.Unblock, target);

        public async Task<SocialResult> ActAsync(SocialAction action, string rawTarget)
        {
            string target = rawTarget?.Trim();
            if (string.IsNullOrEmpty(target)) return new SocialResult(SocialErrorCode.PlayerNotFound, "client");
            SocialErrorCode refused = _gateway.Preflight(Key(action));
            if (refused != SocialErrorCode.None) return new SocialResult(refused, "client");
            string memberId = MemberIdOf(target);
            if (memberId != null && !IsStale)
            {
                refused = RelationshipRules.Refusal(StateOf(memberId), action);
                if (refused != SocialErrorCode.None) return new SocialResult(refused, "client");
            }

            if (!_busy.Add(target)) return new SocialResult(SocialErrorCode.Busy, "client");
            SocialSession session = _sessions.Current;
            Changed?.Invoke();
            SocialResult<StateDto> r = await _gateway.MutateAsync<StateDto>(Key(action), new TargetPayload { target = target });
            if (!session.IsCurrent) return new SocialResult(SocialErrorCode.OperationCancelled, "account_changed");
            _busy.Remove(target);
            if (r.Succeeded)
            {
                RelationshipState state = SocialWire.State(r.Value.state);
                if (state == RelationshipState.Unknown) state = RelationshipRules.After(action);
                _cache.Remove(target);
                Confirmed?.Invoke(target, state);
            }

            // confirmed, or the server disagrees with our list (accepted / cancelled elsewhere): read the truth
            if (IsLoaded && (r.Succeeded || IsDisagreement(r.Error)))
            {
                await RefreshListsAsync();
                if (!session.IsCurrent) return new SocialResult(SocialErrorCode.OperationCancelled, "account_changed");
            }

            Changed?.Invoke();
            return r.WithoutValue;
        }

        /// <summary>Re-reads presence into the visible people (no request).</summary>
        internal void RefreshPresence()
        {
            bool changed = false;
            foreach (SocialPerson p in _friendList)
            {
                SocialPresence presence = PresenceOf != null ? PresenceOf(p.MemberId) : SocialPresence.Unknown;
                changed |= presence != p.Presence;
                p.Presence = presence;
            }

            if (changed) Changed?.Invoke();
        }

        public void Dispose()
        {
            _friends.Changed -= Rebuild;
            _sessions.SessionChanged -= HandleSession;
        }

        // ------------------------------------------------------------------ internals

        private static string Key(SocialAction action) => action.ToString().ToLowerInvariant();

        private static bool IsDisagreement(SocialErrorCode error) =>
            error == SocialErrorCode.RequestNotFound || error == SocialErrorCode.AlreadyFriends || error == SocialErrorCode.RequestAlreadySent || error == SocialErrorCode.BlockedByYou;

        private async Task<SocialErrorCode> RefreshListsAsync()
        {
            SocialSession session = _sessions.Current;
            try
            {
                await _lists.RefreshAsync();
                if (session.IsCurrent) SetStale(false);
                return SocialErrorCode.None;
            }
            catch (FriendsBackendException e)
            {
                if (session.IsCurrent) SetStale(true);
                _log?.Invoke("[Social] list refresh failed: " + e.Kind);
                return e.Kind == FriendsErrorKind.Network ? SocialErrorCode.NetworkUnavailable
                    : e.Kind == FriendsErrorKind.RateLimited ? SocialErrorCode.RateLimited
                    : e.Kind == FriendsErrorKind.NotSignedIn ? SocialErrorCode.SessionExpired
                    : SocialErrorCode.ServiceUnavailable;
            }
            catch (Exception e)
            {
                if (session.IsCurrent) SetStale(true);
                _log?.Invoke("[Social] list refresh failed: " + e.GetType().Name);
                return SocialErrorCode.UnknownError;
            }
        }

        private string MemberIdOf(string target)
        {
            if (_states.ContainsKey(target) || target == _sessions.Current.PlayerId) return target;
            return _cache.Find(target)?.MemberId;
        }

        private void Rebuild()
        {
            _states.Clear();
            _handles.Clear();
            if (!IsLoaded)
            {
                ClearLists();
                Changed?.Invoke();
                return;
            }

            // a block always wins over anything else the service still lists
            Fill(_blocked, _friends.Blocked, RelationshipState.Blocked);
            Fill(_friendList, _friends.Friends, RelationshipState.Friends);
            Fill(_incoming, _friends.IncomingRequests, RelationshipState.IncomingPending);
            Fill(_outgoing, _friends.OutgoingRequests, RelationshipState.OutgoingPending);
            Changed?.Invoke();
        }

        private void Fill(List<SocialPerson> target, IReadOnlyList<FriendEntry> source, RelationshipState state)
        {
            target.Clear();
            foreach (FriendEntry e in source)
            {
                if (string.IsNullOrEmpty(e.MemberId) || _states.ContainsKey(e.MemberId)) continue; // one state per player
                _states[e.MemberId] = state;
                if (!string.IsNullOrEmpty(e.FullName)) _handles[e.FullName] = state;
                PublicProfile card = _cache.Find(e.MemberId);
                if (card != null) card.Relationship = state;
                target.Add(new SocialPerson
                {
                    MemberId = e.MemberId,
                    HasName = !string.IsNullOrEmpty(e.FullName),
                    Name = CommanderNamePolicy.SafeDisplayName(e.FullName, e.MemberId),
                    Tag = CommanderNamePolicy.NameTag(e.FullName),
                    State = state,
                    Presence = state == RelationshipState.Friends && PresenceOf != null ? PresenceOf(e.MemberId) : SocialPresence.Unknown,
                    Profile = card
                });
            }
        }

        private void Store(CardsDto dto)
        {
            foreach (CardDto c in dto.cards)
            {
                PublicProfile p = SocialWire.Profile(c, _gateway.UtcNow);
                if (p == null || string.IsNullOrEmpty(p.MemberId)) continue;
                PublicProfile old = _cache.Find(p.MemberId);
                if (old != null && p.HasDetails && old.HasDetails)
                {
                    p.CampaignScore = old.CampaignScore; // the list card does not carry the verified score
                    p.CampaignRank = old.CampaignRank;
                    p.FriendCount = old.FriendCount;
                    p.IsComplete = false; // the next profile visit asks for the current values
                }

                _cache.Put(p);
            }

            Rebuild();
        }

        private void SetStale(bool stale)
        {
            if (IsStale == stale) return;
            IsStale = stale;
            Changed?.Invoke();
        }

        private void ClearLists()
        {
            _friendList.Clear();
            _incoming.Clear();
            _outgoing.Clear();
            _blocked.Clear();
        }

        private void HandleSession(SocialSession session)
        {
            _busy.Clear();
            _states.Clear();
            _handles.Clear();
            _loadingCards = false;
            IsStale = false;
            ClearLists(); // never read the Friends lists here: they may still hold the previous account's data
            Changed?.Invoke();
        }
    }
}
