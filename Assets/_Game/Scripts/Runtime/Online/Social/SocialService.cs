using System;
using System.Threading.Tasks;
using AlienDefense.Online.Friends;

namespace AlienDefense.Online.Social
{
    /// <summary>GLOBAL FRIENDS, PLAYER DIRECTORY and PUBLIC PROFILES - the entry point for the Friends Center (Phase 2).
    /// App-lifetime, owned by ApplicationCompositionRoot (no singleton), handed out through ApplicationServices.Social;
    /// null where the feature is not enabled (production today).
    ///
    /// It follows the game's one authentication service and adds no identity of its own. After sign-in it registers the
    /// player (lazily, idempotently), loads the relationship lists, starts the badge and presence; every account change
    /// ends the session and forgets everything.</summary>
    public sealed class SocialService : IDisposable
    {
        private const float MinRefreshSeconds = 20f;
        private const float GiftPollSeconds = 90f;

        private readonly SocialGateway _gateway;
        private readonly IPresenceBackend _presenceBackend;
        private DateTime _nextLoad;
        private DateTime _lastRefresh;
        private DateTime _nextPresenceCheck;
        private DateTime _nextStaleRefresh;
        private int _loadFailures;
        private bool _loading;
        private bool _warm;
        private DateTime _nextGiftPoll;
        private bool _inBattle;

        public SocialService(SocialSessionCoordinator sessions, SocialGateway gateway, GalacticFriendsService friends, IFriendsBackend lists,
            IPresenceBackend presenceBackend, Func<string, SocialSnapshot> snapshotFor, ISocialLocalStore store = null, Action<string> log = null,
            IGiftEnergySink giftEnergy = null)
        {
            Sessions = sessions;
            _gateway = gateway;
            _presenceBackend = presenceBackend;
            var cache = new SocialProfileCache();
            Profiles = new PublicProfileService(_gateway, Sessions, snapshotFor, cache, store, log);
            Directory = new PlayerDirectoryService(_gateway, Sessions, cache);
            Relationships = new SocialRelationshipService(_gateway, Sessions, friends, lists, cache, log);
            Presence = new SocialPresenceService(_gateway, Sessions, presenceBackend, () => Profiles.Privacy, () => Profiles.ServerOffset, log);
            Notifications = new SocialNotificationService(Relationships, Sessions);
            Gifts = new GiftService(_gateway, Sessions, giftEnergy, log);
            Cosmetics = new CosmeticsService(_gateway, Sessions);
            Rankings = new SocialRankingService(_gateway, Sessions);
            Cosmetics.Changed += HandleCosmeticsChanged;
            Relationships.PresenceOf = Presence.Of;
            Relationships.Confirmed += Directory.ApplyState;
            Presence.Changed += Relationships.RefreshPresence;
            Sessions.SessionChanged += HandleSession;
            if (_presenceBackend != null) _presenceBackend.Reconnected += HandleReconnected;
        }

        public SocialSessionCoordinator Sessions { get; }
        public PublicProfileService Profiles { get; }
        public PlayerDirectoryService Directory { get; }
        public SocialRelationshipService Relationships { get; }
        public SocialPresenceService Presence { get; }
        public SocialNotificationService Notifications { get; }

        /// <summary>Phase 3: Friend Energy Gifts.</summary>
        public GiftService Gifts { get; }

        /// <summary>Phase 3: titles, avatar frames, achievement showcase.</summary>
        public CosmeticsService Cosmetics { get; }

        /// <summary>Phase 3: Combat Power / Zombie Slayer / Campaign rankings.</summary>
        public SocialRankingService Rankings { get; }
        public bool IsEnabled => _gateway.IsEnabled;

        public SocialServiceState State
        {
            get
            {
                if (!_gateway.IsEnabled) return SocialServiceState.Disabled;
                if (!Sessions.HasIdentity) return SocialServiceState.SignedOut;
                if (Profiles.IsRegistered && Relationships.IsLoaded && !Relationships.IsStale) return _gateway.Preflight() == SocialErrorCode.NetworkUnavailable ? SocialServiceState.Offline : SocialServiceState.Ready;
                SocialErrorCode e = _gateway.Preflight();
                if (e == SocialErrorCode.NetworkUnavailable || e == SocialErrorCode.SessionExpired || Relationships.IsStale) return SocialServiceState.Offline;
                return Profiles.LastError == SocialErrorCode.None || Profiles.LastError == SocialErrorCode.ProfileUnavailable || Profiles.IsRegistered && _loadFailures == 0
                    ? SocialServiceState.Connecting
                    : SocialServiceState.Failed;
            }
        }

        public void Tick()
        {
            if (!_gateway.IsEnabled) return;
            Profiles.Tick();
            Presence.Tick();
            if (Relationships.IsStale && Relationships.IsLoaded && _gateway.UtcNow >= _nextStaleRefresh && _gateway.Preflight() == SocialErrorCode.None)
            {
                _nextStaleRefresh = _gateway.UtcNow.AddSeconds(10);
                _ = RefreshAsync(true); // the connection is back: what was missed while offline is read once
            }

            if (_gateway.UtcNow >= _nextPresenceCheck)
            {
                _nextPresenceCheck = _gateway.UtcNow.AddSeconds(10);
                Relationships.RefreshPresence(); // heartbeats age without any event
            }

            if (Profiles.IsRegistered && !Relationships.IsLoaded && !_loading && _gateway.UtcNow >= _nextLoad && Sessions.IsAuthorized) _ = LoadAsync();

            // gifts badge: a light poll in the menu only (never during a battle)
            if (Profiles.IsRegistered && !_inBattle && _gateway.UtcNow >= _nextGiftPoll && _gateway.Preflight("gifts") == SocialErrorCode.None)
            {
                _nextGiftPoll = _gateway.UtcNow.AddSeconds(GiftPollSeconds);
                _ = Gifts.RefreshAsync(false);
                if (!Cosmetics.IsLoaded) _ = Cosmetics.RefreshAsync(false);
            }
        }

        /// <summary>Opening the Friends Center: registration, lists and cards are made current (rate-limited).</summary>
        public async Task<SocialResult> OpenAsync()
        {
            if (!_gateway.IsEnabled) return new SocialResult(SocialErrorCode.FeatureDisabled);
            SocialResult registered = await Profiles.EnsureRegisteredAsync();
            if (!registered.Succeeded) return registered;
            SocialResult lists = Relationships.IsLoaded ? await RefreshAsync(false) : await Relationships.LoadAsync();
            if (!lists.Succeeded) return lists;
            await Relationships.LoadCardsAsync(Relationships.Incoming);
            await Relationships.LoadCardsAsync(Relationships.Friends);
            return default;
        }

        /// <summary>Reads the lists again; at most every 20 s unless forced by the player.</summary>
        public Task<SocialResult> RefreshAsync(bool force)
        {
            if (!force && !Relationships.IsStale && _gateway.UtcNow < _lastRefresh.AddSeconds(MinRefreshSeconds)) return Task.FromResult(default(SocialResult));
            _lastRefresh = _gateway.UtcNow;
            return Relationships.RefreshAsync();
        }

        public void SetInBattle(bool inBattle)
        {
            Profiles.IsPublishingPaused = inBattle;
            _inBattle = inBattle;
            if (!inBattle) _nextGiftPoll = default; // back in the menu: gifts may have arrived
            if (!inBattle) Profiles.MarkDirty(); // back in the menu: the run may have changed the stats
            Presence.SetInBattle(inBattle);
        }

        public void SetForeground(bool foreground)
        {
            Presence.SetForeground(foreground);
            if (!foreground || !Profiles.IsRegistered) return;
            Profiles.MarkDirty();
            if (Relationships.IsLoaded) _ = RefreshAsync(false);
        }

        public void Dispose()
        {
            if (_presenceBackend != null) _presenceBackend.Reconnected -= HandleReconnected;
            Presence.Changed -= Relationships.RefreshPresence;
            Relationships.Confirmed -= Directory.ApplyState;
            Cosmetics.Changed -= HandleCosmeticsChanged;
            Gifts.Dispose();
            Cosmetics.Dispose();
            Rankings.Dispose();
            Sessions.SessionChanged -= HandleSession;
            Notifications.Dispose();
            Presence.Dispose();
            Directory.Dispose();
            Relationships.Dispose();
            Profiles.Dispose();
            Sessions.Dispose();
        }

        private async Task LoadAsync()
        {
            _loading = true;
            SocialSession session = Sessions.Current;
            SocialResult r = await Relationships.LoadAsync();
            if (!session.IsCurrent) return;
            _loading = false;
            if (r.Succeeded)
            {
                _loadFailures = 0;
                _lastRefresh = _gateway.UtcNow;
                if (_warm) return;
                _warm = true;
                await Relationships.WarmUpAsync();
                return;
            }

            _nextLoad = _gateway.UtcNow.AddMilliseconds(SocialGateway.BackoffMilliseconds(_loadFailures++, 5000, 300000, _gateway.NextRandom()));
        }

        private void HandleReconnected()
        {
            if (Relationships.IsLoaded) _ = RefreshAsync(false); // events may have been missed while disconnected
        }

        private void HandleCosmeticsChanged()
        {
            if (Cosmetics.IsLoaded) Profiles.ApplyOwnCosmetics(Cosmetics.EquippedTitle, Cosmetics.EquippedFrame, Cosmetics.Showcase);
        }

        private void HandleSession(SocialSession session)
        {
            _nextGiftPoll = default;
            _loading = false;
            _warm = false;
            _loadFailures = 0;
            _nextLoad = default;
            _lastRefresh = default;
        }
    }
}
