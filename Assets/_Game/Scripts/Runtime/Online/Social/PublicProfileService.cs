using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace AlienDefense.Online.Social
{
    /// <summary>The own public profile (registration, Friend Code, privacy, keeping the published snapshot up to date) and
    /// reading other players' public profiles.
    ///
    /// Publishing: registration ("ensure") right after sign-in - that is also the lazy, idempotent migration of existing
    /// players; afterwards the snapshot is compared every 30 s in menus and uploaded only when it changed, at most every
    /// 20 s, with exponential backoff on failure. Every write carries this session's id and an increasing sequence number,
    /// so a late older write can never overwrite a newer one. The snapshot provider returns null while the loaded save does
    /// not belong to the signed-in player: nothing is published then.</summary>
    public sealed class PublicProfileService : IDisposable
    {
        public static readonly TimeSpan CacheTime = TimeSpan.FromSeconds(120);
        public const float CheckSeconds = 30f;
        public const float MinWriteGapSeconds = 20f;
        public const float DebounceSeconds = 4f;

        private readonly SocialGateway _gateway;
        private readonly SocialSessionCoordinator _sessions;
        private readonly Func<string, SocialSnapshot> _snapshotFor;
        private readonly ISocialLocalStore _store;
        private readonly Action<string> _log;
        private SocialSession _session;
        private Task _registering;
        private int _sequence;
        private int _failures;
        private string _published;
        private bool _writing;
        private bool _dirty;
        private DateTime _nextAttempt;
        private DateTime _nextCheck;
        private DateTime _lastWrite;

        /// <param name="snapshotFor">Real stats of the given Player ID, or null when the loaded save is not theirs.</param>
        public PublicProfileService(SocialGateway gateway, SocialSessionCoordinator sessions, Func<string, SocialSnapshot> snapshotFor,
            SocialProfileCache cache, ISocialLocalStore store = null, Action<string> log = null)
        {
            _gateway = gateway;
            _sessions = sessions;
            _snapshotFor = snapshotFor;
            Cache = cache;
            _store = store;
            _log = log;
            _sessions.SessionChanged += Begin;
            Begin(_sessions.Current);
        }

        public SocialProfileCache Cache { get; }

        /// <summary>Own public card; from the device (IsStale) until the server answered in this session.</summary>
        public PublicProfile Me { get; private set; }
        public string FriendCode => Me != null && !string.IsNullOrEmpty(Me.FriendCode) ? Me.FriendCode : null;

        /// <summary>Null until the server answered in this session - never guessed.</summary>
        public SocialPrivacy Privacy { get; private set; }
        public SocialLimits Limits { get; private set; }

        /// <summary>Registered / confirmed by the server in this session.</summary>
        public bool IsRegistered { get; private set; }
        public SocialErrorCode LastError { get; private set; }

        /// <summary>Server clock minus device clock, measured on the last own write (for presence heartbeats).</summary>
        public TimeSpan ServerOffset { get; private set; }

        /// <summary>True during a battle: no snapshot is computed or uploaded then.</summary>
        public bool IsPublishingPaused { get; set; }

        public event Action Changed;

        /// <summary>First successful server answer of this session.</summary>
        public event Action Registered;

        public void MarkDirty()
        {
            _dirty = true;
            DateTime at = _gateway.UtcNow.AddSeconds(DebounceSeconds);
            if (IsRegistered && _nextAttempt < at) _nextAttempt = at;
        }

        /// <summary>Called every frame; does nothing until something is due.</summary>
        public void Tick()
        {
            if (_writing || !_gateway.IsEnabled || !_sessions.IsAuthorized) return;
            DateTime now = _gateway.UtcNow;
            if (now < _nextAttempt) return;
            if (!IsRegistered)
            {
                _registering = WriteAsync("ensure", true);
                return;
            }

            if (IsPublishingPaused || (!_dirty && now < _nextCheck) || now < _lastWrite.AddSeconds(MinWriteGapSeconds)) return;
            _ = WriteAsync("update", false);
        }

        /// <summary>Registers now if needed (opening the Friends Center). Joins a running attempt.</summary>
        public async Task<SocialResult> EnsureRegisteredAsync()
        {
            if (IsRegistered) return default;
            if (!_writing) _registering = WriteAsync("ensure", true);
            SocialSession session = _session;
            if (_registering != null) await _registering;
            if (session != _session) return new SocialResult(SocialErrorCode.OperationCancelled, "account_changed");
            return IsRegistered ? default : new SocialResult(LastError);
        }

        public async Task<SocialResult> SetPrivacyAsync(SocialPrivacy privacy)
        {
            if (privacy == null) throw new ArgumentNullException(nameof(privacy));
            SocialSession session = _session;
            SocialResult<OwnDto> r = await _gateway.MutateAsync<OwnDto>("privacy", SocialWire.Privacy(privacy));
            if (r.Succeeded && session == _session) Apply(r.Value, true);
            return r.WithoutValue;
        }

        /// <summary>Another player's public profile. <paramref name="target"/>: Friend Code, unique handle, or the member id of
        /// somebody in the caller's lists. Served from the cache for 2 minutes; when the backend cannot be asked, an older
        /// copy is returned flagged stale. A definite answer (unknown, blocked, private) always replaces the copy.</summary>
        public async Task<SocialResult<PublicProfile>> GetAsync(string target, bool refresh = false, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(target)) return new SocialResult<PublicProfile>(SocialErrorCode.PlayerNotFound, "client");
            PublicProfile cached = Cache.Find(target);
            if (!refresh && cached != null && cached.IsComplete && !cached.IsStale && _gateway.UtcNow - cached.FetchedUtc < CacheTime) return new SocialResult<PublicProfile>(cached, "cache");
            SocialResult<ProfileDto> r = await _gateway.ReadAsync<ProfileDto>("profile", new TargetPayload { target = target }, ct);
            if (r.Succeeded)
            {
                PublicProfile p = SocialWire.Profile(r.Value.card, _gateway.UtcNow);
                if (p == null || string.IsNullOrEmpty(p.FriendCode)) return new SocialResult<PublicProfile>(SocialErrorCode.ProfileUnavailable, "empty");
                p.CampaignScore = SocialWire.Stat(r.Value.campaignScore);
                p.CampaignRank = SocialWire.Stat(r.Value.leaderboardRank);
                if (r.Value.clan != null)
                {
                    p.ClanName = r.Value.clan.name ?? string.Empty;
                    p.ClanTag = r.Value.clan.tag ?? string.Empty;
                    p.ClanRole = r.Value.clan.role ?? string.Empty;
                }
                p.FriendCount = SocialWire.Stat(r.Value.friendCount);
                p.IsComplete = true;
                Cache.Put(p);
                return new SocialResult<PublicProfile>(p, r.Reason);
            }

            if (r.Error == SocialErrorCode.PlayerNotFound) Cache.Remove(target);
            bool unreachable = r.Error == SocialErrorCode.NetworkUnavailable || r.Error == SocialErrorCode.ServiceUnavailable ||
                               r.Error == SocialErrorCode.RateLimited || r.Error == SocialErrorCode.SessionExpired;
            if (!unreachable || cached == null) return new SocialResult<PublicProfile>(r.Error, r.Reason);
            cached.IsStale = true;
            return new SocialResult<PublicProfile>(cached, r.Reason, stale: true);
        }

        public void Dispose() => _sessions.SessionChanged -= Begin;

        // ------------------------------------------------------------------ internals

        private void Begin(SocialSession session)
        {
            _session = session;
            _registering = null;
            _sequence = 0;
            _failures = 0;
            _published = null;
            _writing = false; // a running write belongs to the ended session: its answer is dropped
            _dirty = false;
            _nextAttempt = default;
            _nextCheck = default;
            _lastWrite = default;
            IsRegistered = false;
            Privacy = null;
            Limits = null;
            LastError = SocialErrorCode.None;
            Me = LoadLocal(session.PlayerId);
            Cache.Clear();
            Changed?.Invoke();
        }

        private async Task WriteAsync(string action, bool always)
        {
            SocialSession session = _session;
            DateTime now = _gateway.UtcNow;
            _nextCheck = now.AddSeconds(CheckSeconds);
            SocialErrorCode refused = _gateway.Preflight(action);
            if (refused != SocialErrorCode.None)
            {
                LastError = refused;
                _nextAttempt = now.AddSeconds(2);
                return;
            }

            SocialSnapshot snapshot = _snapshotFor(session.PlayerId);
            if (snapshot == null) // the save is still being bound to this account (or belongs to another one)
            {
                LastError = SocialErrorCode.ProfileUnavailable;
                _nextAttempt = now.AddSeconds(2);
                return;
            }

            snapshot.session = null;
            snapshot.seq = 0;
            string fingerprint = JsonUtility.ToJson(snapshot);
            _dirty = false;
            if (!always && fingerprint == _published) return;

            snapshot.session = session.Id;
            snapshot.seq = ++_sequence;
            _writing = true;
            SocialResult<OwnDto> r = await _gateway.MutateAsync<OwnDto>(action, snapshot);
            if (session != _session) return;
            _writing = false;
            LastError = r.Error;
            if (r.Succeeded)
            {
                _failures = 0;
                _lastWrite = _gateway.UtcNow;
                _published = fingerprint;
                Apply(r.Value, r.Reason == "created" || r.Reason == "updated");
                if (IsRegistered) return;
                IsRegistered = true;
                _log?.Invoke("[Social] public profile " + r.Reason + ".");
                Registered?.Invoke();
                return;
            }

            _failures++;
            _dirty = true;
            _nextAttempt = _gateway.UtcNow.AddMilliseconds(r.Error == SocialErrorCode.FeatureDisabled
                ? 3600000 // the environment refuses the script: asking again soon is pointless
                : SocialGateway.BackoffMilliseconds(_failures - 1, 5000, 300000, _gateway.NextRandom()));
        }

        /// <summary>The server confirmed new cosmetics for the own card (equip answer): shown at once, published by the server.</summary>
        internal void ApplyOwnCosmetics(string title, string frame, IReadOnlyList<string> showcase)
        {
            if (Me == null) return;
            Me.Title = title ?? string.Empty;
            Me.Frame = frame ?? CosmeticCatalog.DefaultFrame;
            Me.Showcase = showcase != null ? new List<string>(showcase) : (IReadOnlyList<string>)Array.Empty<string>();
            Changed?.Invoke();
        }

        private void Apply(OwnDto own, bool serverTimeIsNow)
        {
            PublicProfile me = SocialWire.Profile(own.me, _gateway.UtcNow);
            if (me == null) return;
            if (serverTimeIsNow && me.UpdatedUtc.HasValue) ServerOffset = me.UpdatedUtc.Value - _gateway.UtcNow;
            Me = me;
            Privacy = SocialWire.Privacy(own.privacy);
            Limits = SocialWire.Limits(own.limits);
            _store?.Save(_session.PlayerId, JsonUtility.ToJson(own.me));
            Changed?.Invoke();
        }

        private PublicProfile LoadLocal(string playerId)
        {
            string json = _store?.Load(playerId);
            if (string.IsNullOrEmpty(json)) return null;
            try
            {
                PublicProfile p = SocialWire.Profile(JsonUtility.FromJson<CardDto>(json), DateTime.MinValue);
                if (p != null) p.IsStale = true;
                return p;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }
    }
}
