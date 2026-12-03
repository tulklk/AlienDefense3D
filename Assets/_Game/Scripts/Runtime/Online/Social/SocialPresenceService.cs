using System;
using System.Threading.Tasks;

namespace AlienDefense.Online.Social
{
    public enum PresenceAvailability
    {
        Unknown,
        Online,
        Offline,
        Invisible
    }

    public readonly struct PresenceRecord
    {
        public PresenceRecord(PresenceAvailability availability, string activity, long atUnixSeconds)
        {
            Availability = availability;
            Activity = activity;
            AtUnixSeconds = atUnixSeconds;
        }

        public PresenceAvailability Availability { get; }
        public string Activity { get; }
        public long AtUnixSeconds { get; }
    }

    /// <summary>Seam over Unity Friends presence (implemented by UnityFriendsBackend).</summary>
    public interface IPresenceBackend
    {
        bool IsPresenceReady { get; }

        /// <summary>Main thread; somebody's presence (or the lists) changed.</summary>
        event Action PresenceChanged;

        /// <summary>Main thread; the live connection came back after a drop.</summary>
        event Action Reconnected;

        Task PublishAsync(PresenceRecord record);

        /// <summary>The app is being paused: hand the request to the platform now, without waiting for another frame.</summary>
        void PublishBeforePause(PresenceRecord record);
        bool TryGetPresence(string memberId, out PresenceRecord record);
    }

    /// <summary>Online / In Menu / In Battle for FRIENDS only (Unity Friends shows presence to friends and nobody else).
    ///
    /// Measured on development 2026-11-25: Unity never expires ONLINE - an app that is killed stays online for ever. So
    /// every published status carries a heartbeat time (server-corrected, every 2 minutes); one older than 5 minutes is
    /// shown as Unknown instead of a made-up "online". Going to the background publishes Offline.
    /// Privacy: while "show online" is off - or not known yet - nothing is published; switching it off publishes Invisible
    /// once. The service then exposes a last-seen time of that moment, which this class never hands out.</summary>
    public sealed class SocialPresenceService : IDisposable
    {
        public const float HeartbeatSeconds = 120f;
        public const float DebounceSeconds = 2f;
        public static readonly TimeSpan StaleAfter = TimeSpan.FromMinutes(5);
        public const string Menu = "menu";
        public const string Battle = "battle";

        private readonly SocialGateway _gateway;
        private readonly SocialSessionCoordinator _sessions;
        private readonly IPresenceBackend _backend;
        private readonly Func<SocialPrivacy> _privacy;
        private readonly Func<TimeSpan> _serverOffset;
        private readonly Action<string> _log;
        private bool _foreground = true;
        private bool _publishing;
        private int _failures;
        private string _activity = Menu;
        private PresenceAvailability _sent = PresenceAvailability.Unknown;
        private string _sentActivity;
        private DateTime _sentAt;
        private DateTime _notBefore;
        private bool? _lastShowOnline;

        public SocialPresenceService(SocialGateway gateway, SocialSessionCoordinator sessions, IPresenceBackend backend,
            Func<SocialPrivacy> privacy, Func<TimeSpan> serverOffset, Action<string> log = null)
        {
            _gateway = gateway;
            _sessions = sessions;
            _backend = backend;
            _privacy = privacy;
            _serverOffset = serverOffset;
            _log = log;
            _sessions.SessionChanged += HandleSession;
            if (_backend != null) _backend.PresenceChanged += RaiseChanged;
        }

        /// <summary>What was last accepted by the service for this account (diagnostics / QA).</summary>
        public PresenceAvailability Published => _sent;

        public event Action Changed;

        public SocialPresence Of(string memberId)
        {
            if (_gateway.Preflight() == SocialErrorCode.NetworkUnavailable) return SocialPresence.Unknown; // offline ourselves: nothing is known
            if (_backend == null || !_backend.IsPresenceReady || !_backend.TryGetPresence(memberId, out PresenceRecord r)) return SocialPresence.Unknown;
            // Invisible = the friend switched "Show Online Status" off: that is not proof of being offline, so it is shown as unknown
            if (r.Availability == PresenceAvailability.Invisible) return SocialPresence.Unknown;
            if (r.Availability == PresenceAvailability.Offline) return SocialPresence.Offline;
            if (r.Availability != PresenceAvailability.Online) return SocialPresence.Unknown;
            long age = Now() - r.AtUnixSeconds;
            if (Math.Abs(age) > (long)StaleAfter.TotalSeconds) return SocialPresence.Unknown; // no heartbeat: not proof of being online
            return r.Activity == Battle ? SocialPresence.InBattle : r.Activity == Menu ? SocialPresence.InMenu : SocialPresence.Online;
        }

        public void SetInBattle(bool inBattle)
        {
            string activity = inBattle ? Battle : Menu;
            if (activity == _activity) return;
            _activity = activity;
            _notBefore = _gateway.UtcNow.AddSeconds(DebounceSeconds);
        }

        public void SetForeground(bool foreground)
        {
            if (_foreground == foreground) return;
            _foreground = foreground;
            if (!foreground) PublishOfflineNow();
        }

        /// <summary>Leaving (pause, account switch): tells friends Offline without waiting for another frame. Nothing is sent
        /// for a hidden player. When the player stays after all, the next Tick publishes Online again.</summary>
        public void PublishOfflineNow()
        {
            if (_backend == null || !_gateway.IsEnabled || !_sessions.IsAuthorized || !_backend.IsPresenceReady) return;
            if (_sent != PresenceAvailability.Online || _privacy()?.ShowOnline != true) return;

            // measured on the device 2026-11-25: an awaited SDK call started here is not sent until the app resumes
            _backend.PublishBeforePause(new PresenceRecord(PresenceAvailability.Offline, string.Empty, Now()));
            _sent = PresenceAvailability.Offline;
            _sentAt = _gateway.UtcNow;
            _notBefore = default;
        }

        public void Tick()
        {
            if (_publishing || !_foreground || _gateway.UtcNow < _notBefore) return;
            _ = StepAsync();
        }

        public void Dispose()
        {
            _sessions.SessionChanged -= HandleSession;
            if (_backend != null) _backend.PresenceChanged -= RaiseChanged;
        }

        private async Task StepAsync()
        {
            if (_publishing || _backend == null || !_gateway.IsEnabled || !_sessions.IsAuthorized || !_backend.IsPresenceReady) return;
            SocialPrivacy privacy = _privacy();
            if (privacy == null) return; // unknown preference = say nothing
            bool switchedOff = _lastShowOnline == true && !privacy.ShowOnline;
            _lastShowOnline = privacy.ShowOnline;

            PresenceAvailability wanted;
            if (!privacy.ShowOnline)
            {
                if (!switchedOff && _sent != PresenceAvailability.Online) return; // hidden: no heartbeats, no last-seen trail
                wanted = PresenceAvailability.Invisible;
            }
            else
            {
                wanted = PresenceAvailability.Online; // paused = Offline, sent by SetForeground
            }

            bool changed = wanted != _sent || (wanted == PresenceAvailability.Online && _activity != _sentActivity);
            bool heartbeat = wanted == PresenceAvailability.Online && _gateway.UtcNow - _sentAt >= TimeSpan.FromSeconds(HeartbeatSeconds);
            if (!changed && !heartbeat) return;

            SocialSession session = _sessions.Current;
            string activity = _activity;
            _publishing = true;
            try
            {
                await _backend.PublishAsync(new PresenceRecord(wanted, wanted == PresenceAvailability.Online ? activity : string.Empty, Now()));
                if (!session.IsCurrent) return;
                _failures = 0;
                if (!_foreground && wanted == PresenceAvailability.Online) return; // paused meanwhile: Offline was sent after this
                _sent = wanted;
                _sentActivity = activity;
                _sentAt = _gateway.UtcNow;
                _notBefore = _gateway.UtcNow.AddSeconds(DebounceSeconds);
            }
            catch (Exception e)
            {
                if (!session.IsCurrent) return;
                _notBefore = _gateway.UtcNow.AddMilliseconds(SocialGateway.BackoffMilliseconds(_failures++, 5000, 300000, _gateway.NextRandom()));
                _log?.Invoke("[Social] presence not published: " + e.GetType().Name);
            }
            finally
            {
                if (session.IsCurrent) _publishing = false;
            }
        }

        private long Now() => new DateTimeOffset(DateTime.SpecifyKind(_gateway.UtcNow + _serverOffset(), DateTimeKind.Utc)).ToUnixTimeSeconds();

        private void HandleSession(SocialSession session)
        {
            _publishing = false;
            _failures = 0;
            _sent = PresenceAvailability.Unknown;
            _sentActivity = null;
            _sentAt = default;
            _notBefore = default;
            _lastShowOnline = null;
            RaiseChanged();
        }

        private void RaiseChanged() => Changed?.Invoke();
    }
}
