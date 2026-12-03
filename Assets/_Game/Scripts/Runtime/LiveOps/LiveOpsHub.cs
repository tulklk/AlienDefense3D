using System;
using System.Threading.Tasks;
using AlienDefense.Online.Authentication;
using AlienDefense.Online.Social;
using AlienDefense.Save;
using UnityEngine;

namespace AlienDefense.LiveOps
{
    /// <summary>Phase 4 app-lifetime services in one place, owned by ApplicationCompositionRoot (no static access): server clock,
    /// LiveOps config, Event Center backend client, the mode-battle hand-off, analytics and diagnostics. The services bundle that
    /// scenes receive is rebuilt per scene; this hub is the same instance for the whole app run.</summary>
    public sealed class LiveOpsHub : IDisposable
    {
        private readonly SocialSessionCoordinator _sessions;
        private readonly bool _ownsSessions;
        private float _nextConfigFetch;
        private ProfileEventRewardSink _eventSink;
        private ProfileEventRewardSink _phase5Sink;

        /// <summary>Server wallet hook for event / clan / arena grants whose Gems the server paid into wallet_v1. The hub lives for
        /// the whole app run while the wallet belongs to the per-scene services bundle, so each bundle sets it again.</summary>
        public Action<int, int> WalletBalanceReported
        {
            set
            {
                if (_eventSink != null) _eventSink.WalletBalanceReported = value;
                if (_phase5Sink != null) _phase5Sink.WalletBalanceReported = value;
            }
        }

        public LiveOpsHub(string environment, GameModeCatalog modes, IPlayerAuthenticationService auth, SocialSessionCoordinator socialSessions,
            PlayerProfileService profile, Func<bool> accountChanging, Action<string> log)
        {
            Environment = environment ?? "unknown";
            Modes = modes;
            Clock = new ServerClock();
            Launch = new GameModeLaunchContext();
            Config = new LiveOpsConfigService(Environment, log: log);
            Analytics = new AnalyticsService(() => Config.Current.flags != null && Config.Current.flags.analytics);
            if (Debug.isDebugBuild || Application.isEditor)
            {
                DebugSink = new RingBufferAnalyticsSink();
                Analytics.AddSink(DebugSink);
            }

            Diagnostics = new DiagnosticsService(Environment);
            EventsEnabled = LiveOpsFeatureGates.EventsEnabledFor(Environment) && auth != null;
            if (EventsEnabled)
            {
                _sessions = socialSessions;
                if (_sessions == null)
                {
                    _sessions = new SocialSessionCoordinator(auth);
                    _ownsSessions = true;
                }

                var gateway = new SocialGateway(new CloudCodeEventsBackend(), _sessions, true, log: log);
                _eventSink = profile != null ? new ProfileEventRewardSink(profile, accountChanging) : null;
                Events = new EventService(gateway, _sessions, _eventSink, Clock, Environment, log: log);
            }

            // Phase 5: clans (galactic_clans) and arena / seasons / Battle Pass (galactic_arena), same seam + session guard.
            if (auth != null && (Phase5FeatureGates.ClansEnabledFor(Environment) || Phase5FeatureGates.ArenaEnabledFor(Environment)))
            {
                if (_sessions == null)
                {
                    _sessions = socialSessions ?? new SocialSessionCoordinator(auth);
                    _ownsSessions = socialSessions == null;
                }

                _phase5Sink = profile != null ? new ProfileEventRewardSink(profile, accountChanging) : null;
                IEventRewardSink sink = _phase5Sink;
                if (Phase5FeatureGates.ClansEnabledFor(Environment))
                {
                    Clans = new ClanService(new SocialGateway(new CloudCodeModuleBackend(ClanService.Endpoint), _sessions, true, log: log), _sessions, sink, Clock);
                }

                if (Phase5FeatureGates.ArenaEnabledFor(Environment))
                {
                    Arena = new ArenaService(new SocialGateway(new CloudCodeModuleBackend(ArenaService.Endpoint), _sessions, true, log: log), _sessions, sink, Clock);
                }
            }
        }

        public string Environment { get; }
        public GameModeCatalog Modes { get; }
        public ServerClock Clock { get; }
        public LiveOpsConfigService Config { get; }
        public GameModeLaunchContext Launch { get; }
        public AnalyticsService Analytics { get; }
        public RingBufferAnalyticsSink DebugSink { get; }
        public DiagnosticsService Diagnostics { get; }

        /// <summary>Null where Phase 4 events are not enabled (production today) or without authentication.</summary>
        public EventService Events { get; }
        public bool EventsEnabled { get; }

        /// <summary>Phase 5 clans. Null where not enabled (production today).</summary>
        public ClanService Clans { get; }

        /// <summary>Phase 5 arena + seasons + Battle Pass. Null where not enabled.</summary>
        public ArenaService Arena { get; }

        /// <summary>Settles a finished mode battle with the backend that issued its ticket. Event battles also feed Clan XP (the server
        /// verifies the session itself). Null = not settled yet (offline: event finishes are stored and re-sent).</summary>
        public async System.Threading.Tasks.Task<BattleResultDto> SettleAsync(BattleTicket ticket, ModeBattleReport report)
        {
            if (ticket == null || ticket.IsPractice || report == null) return null;
            switch (ticket.Source)
            {
                case BattleSource.ClanBoss:
                    return Clans != null ? await Clans.FinishBossAsync(ticket, report) : null;
                case BattleSource.Arena:
                    return Arena != null ? await Arena.FinishAsync(ticket, report) : null;
                default:
                    if (Events == null) return null;
                    BattleResultDto result = await Events.FinishAsync(ticket, report);
                    if (result != null && Clans != null) _ = Clans.ContributeAsync(new[] { ticket.SessionId });
                    return result;
            }
        }

        /// <summary>The backend's last refusal reason for a settlement (shown on the result screen).</summary>
        public string LastSettleReason(BattleTicket ticket) =>
            ticket == null ? string.Empty : ticket.Source == BattleSource.ClanBoss ? Clans?.LastReason : ticket.Source == BattleSource.Arena ? Arena?.LastReason : Events?.LastReason;

        /// <summary>The Events entry is offered: feature gate + server flag + campaign milestone.</summary>
        public bool AreEventsUnlocked(int levelsCompleted) =>
            Events != null && Config.Current.flags != null && Config.Current.flags.events && levelsCompleted >= Config.Current.unlocks.events;

        public void Start()
        {
            Diagnostics.Attach(Analytics.Consent == AnalyticsConsentState.Granted);
            Analytics.ConsentChanged += c => Diagnostics.SetCapture(c == AnalyticsConsentState.Granted);
            Analytics.TrackAppStart();
        }

        /// <summary>Fetches the server config at most every 5 minutes (menu only; frozen during battles).</summary>
        public async Task RefreshConfigAsync(bool force = false)
        {
            if (Events == null) return;
            if (!force && Time.realtimeSinceStartup < _nextConfigFetch) return;
            _nextConfigFetch = Time.realtimeSinceStartup + 300f;
            LiveOpsConfigDto config = await Events.FetchConfigAsync();
            if (config != null) Config.Offer(config);
        }

        public void SetInBattle(bool inBattle)
        {
            if (inBattle) Config.Freeze();
            else Config.Unfreeze();
        }

        /// <summary>A different account became active: a ticket prepared for the previous one must never start.</summary>
        public void HandleAccountChanged() => Launch.Clear();

        public void Dispose()
        {
            Events?.Dispose();
            Clans?.Dispose();
            Arena?.Dispose();
            Diagnostics.Dispose();
            if (_ownsSessions) _sessions?.Dispose();
        }
    }
}
