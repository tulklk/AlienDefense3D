using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using AlienDefense.Core;
using AlienDefense.LiveOps;
using AlienDefense.UI.MainMenu;
using UnityEngine;

namespace AlienDefense.UI.LiveOps
{
    /// <summary>Event Center logic in MainMenu: the EVENTS rail button (locked until the campaign milestone of the LiveOps config,
    /// badge = claimable milestones + live events not played today), the list (server events only - nothing playable is shown that
    /// the server did not list as active), the detail screen, START (server ticket first, then the server-decided energy cost is
    /// spent, then the map scene loads with the ticket) and milestone CLAIM (server grant applied once + acknowledged). Countdowns
    /// use the server clock and are presentation only. Hidden entirely where events are not enabled (production today).</summary>
    public sealed class EventCenterPresenter : MonoBehaviour
    {
        [SerializeField] private EventCenterView _view;
        [SerializeField] private EventDetailView _detail;
        [SerializeField] private FeatureButtonView _railButton;
        [SerializeField] private Sprite _railIcon;
        [SerializeField, Tooltip("Left rail plate: tall with the EVENTS button, short without it.")] private RectTransform _leftRailBackground;

        [Header("Phase 5 hub (inside the Event Center)")]
        [SerializeField] private UnityEngine.UI.Button _clanButton;
        [SerializeField] private UnityEngine.UI.Button _arenaButton;
        [SerializeField] private UnityEngine.UI.Button _passButton;
        [SerializeField] private ClanCenterPresenter _clanPresenter;
        [SerializeField] private ArenaPresenter _arenaPresenter;
        [SerializeField] private SeasonPassPresenter _passPresenter;

        private readonly StringBuilder _sb = new StringBuilder(512);
        private readonly List<EventDto> _sorted = new List<EventDto>(16);
        private readonly List<AnnouncementDto> _announcements = new List<AnnouncementDto>(4);
        private ApplicationServices _services;
        private LiveOpsHub _hub;
        private EventDto _selected;
        private ModeDifficulty _difficulty;
        private bool _busy;
        private float _nextTick;

        public bool IsAvailable => _hub != null && _hub.Events != null && _view != null;
        public bool IsOpen => _view != null && _view.IsOpen;

        /// <summary>Raised after server rewards were added (the HUD refreshes currencies).</summary>
        public event Action RewardsGranted;

        public void Initialize(ApplicationServices services)
        {
            _services = services;
            _hub = services != null ? services.LiveOps : null;
            if (_view != null) _view.SetOpen(false);
            if (_detail != null) _detail.SetOpen(false);
            if (!IsAvailable)
            {
                if (_railButton != null) _railButton.gameObject.SetActive(false);
                return;
            }

            _view.CloseClicked += Close;
            _view.RetryClicked += HandleRetry;
            _view.CardClicked += OpenDetail;
            _view.FeaturedClicked += HandleFeatured;
            if (_detail != null)
            {
                _detail.CloseClicked += CloseDetail;
                _detail.StartClicked += HandleStart;
                _detail.ClaimClicked += HandleClaim;
                _detail.DifficultyClicked += HandleDifficulty;
            }

            InitializeHub(services);
            _hub.Events.Changed += HandleEventsChanged;
            _hub.Events.GrantsApplied += HandleGrants;
            _hub.Config.Changed += RefreshRail;
            if (_railButton != null)
            {
                if (_railIcon != null) _railButton.SetIcon(_railIcon);
                _railButton.Clicked += Open;
                _railButton.SetCountdown(null);
            }

            RefreshRail();
            _ = WarmUpAsync();
        }

        /// <summary>Clan / Arena / Season Pass entries: shown only where their backend exists (development today).</summary>
        private void InitializeHub(ApplicationServices services)
        {
            _clanPresenter?.Initialize(services);
            _arenaPresenter?.Initialize(services);
            _passPresenter?.Initialize(services);
            if (_passPresenter != null) _passPresenter.RewardsGranted += () => RewardsGranted?.Invoke();
            if (_hub.Clans != null) _hub.Clans.GrantsApplied += _ => RewardsGranted?.Invoke();
            Hub(_clanButton, _clanPresenter != null && _clanPresenter.IsAvailable, () => _clanPresenter.Open());
            Hub(_arenaButton, _arenaPresenter != null && _arenaPresenter.IsAvailable, () => _arenaPresenter.Open());
            Hub(_passButton, _passPresenter != null && _passPresenter.IsAvailable, () => _passPresenter.Open());
        }

        private static void Hub(UnityEngine.UI.Button button, bool available, Action open)
        {
            if (button == null) return;
            button.gameObject.SetActive(available);
            if (available) button.onClick.AddListener(() => open());
        }

        private async Task WarmUpAsync()
        {
            await _hub.RefreshConfigAsync();
            if (this == null) return;
            RefreshRail();
            if (Unlocked) await _hub.Events.RefreshAsync();
            if (this == null) return;
            ApplyMissionPeriod();
            RefreshRail();
            BattleResultDto last = _hub.Launch.TakeLastResult();
            if (last != null && last.milestonesReached != null && last.milestonesReached.Count > 0) Open();
        }

        /// <summary>Read-only state for the EVENT missions tab (never triggers a fetch).</summary>
        public AlienDefense.UI.Missions.EventMissionsAvailability MissionAvailability
        {
            get
            {
                if (!IsAvailable || !_hub.Events.IsEnabled) return AlienDefense.UI.Missions.EventMissionsAvailability.Unavailable;
                var flags = _hub.Config.Current != null ? _hub.Config.Current.flags : null;
                if (flags == null || !flags.events || !flags.eventMissions) return AlienDefense.UI.Missions.EventMissionsAvailability.Unavailable;
                if (!Unlocked) return AlienDefense.UI.Missions.EventMissionsAvailability.Locked;
                if (!_hub.Events.IsLoaded)
                {
                    return _hub.Events.LastError != AlienDefense.Online.Social.SocialErrorCode.None
                        ? AlienDefense.UI.Missions.EventMissionsAvailability.Offline
                        : AlienDefense.UI.Missions.EventMissionsAvailability.Loading;
                }

                return string.IsNullOrEmpty(_hub.Events.State.weekKey)
                    ? AlienDefense.UI.Missions.EventMissionsAvailability.NoActiveEvent
                    : AlienDefense.UI.Missions.EventMissionsAvailability.Ready;
            }
        }

        private int LevelsCompleted => _services?.PlayerProfileService != null ? _services.PlayerProfileService.GetCompletedLevelCount() : 0;
        private bool Unlocked => _hub != null && _hub.AreEventsUnlocked(LevelsCompleted);

        /// <summary>Whether the onboarding hint "EVENTS UNLOCKED" may point at the rail button.</summary>
        public bool IsUnlockedForOnboarding => IsAvailable && Unlocked && _railButton != null && _railButton.gameObject.activeInHierarchy;
        public RectTransform RailButtonRect => _railButton != null ? (RectTransform)_railButton.transform : null;

        private void RefreshRail()
        {
            if (_railButton == null || _hub == null) return;
            bool flagOn = _hub.Config.Current.flags != null && _hub.Config.Current.flags.events;
            bool shown = _hub.Events != null && flagOn;
            _railButton.gameObject.SetActive(shown);
            if (_leftRailBackground != null)
            {
                _leftRailBackground.sizeDelta = new Vector2(_leftRailBackground.sizeDelta.x, shown ? AlienDefense.UI.Social.SocialMenuPresenter.RailFullHeight : AlienDefense.UI.Social.SocialMenuPresenter.RailShortHeight);
                _leftRailBackground.anchoredPosition = new Vector2(_leftRailBackground.anchoredPosition.x, shown ? AlienDefense.UI.Social.SocialMenuPresenter.RailFullY : AlienDefense.UI.Social.SocialMenuPresenter.RailShortY);
            }
            bool unlocked = Unlocked;
            _railButton.SetInteractable(true); // a locked entry still opens and explains the requirement
            _railButton.SetBadgeVisible(false);
            _railButton.SetNotification(unlocked && CountAttention() > 0);
            _railButton.SetCountdown(unlocked ? null : "LV " + (_hub.Config.Current.unlocks.events + 1));
        }

        private int CountAttention()
        {
            EventsStateDto s = _hub.Events.State;
            if (s == null || s.events == null) return _hub.Events.State != null && _hub.Events.State.pending.Count > 0 ? 1 : 0;
            int count = 0;
            foreach (EventDto e in s.events)
            {
                if (e == null || IsLocked(e, out _)) continue;
                if (HasClaimable(e)) count++;
                else if (e.state == "active" && e.attemptsUsed == 0 && e.attemptsLeft > 0) count++;
            }

            return count;
        }

        private void ApplyMissionPeriod()
        {
            EventsStateDto s = _hub?.Events?.State;
            if (s != null && !string.IsNullOrEmpty(s.weekKey) && _hub.Config.Current.flags.eventMissions) _services?.Missions?.SetEventPeriod(s.weekKey);
        }

        // ------------------------------------------------------------------ open / list

        public void Open()
        {
            if (!IsAvailable) return;
            _view.SetOpen(true);
            if (!Unlocked)
            {
                _view.BeginList();
                _view.EndList();
                _view.SetFeatured(false, null, null, null, null, Color.white);
                _view.SetStatus(T("events.locked", "Complete " + _hub.Config.Current.unlocks.events + " campaign levels to unlock the Event Center."), false, false);
                return;
            }

            Render();
            _ = RefreshAsync(true);
        }

        public void Close()
        {
            CloseDetail();
            _view?.SetOpen(false);
            RefreshRail();
        }

        public bool TryHandleBack()
        {
            if (_clanPresenter != null && _clanPresenter.TryHandleBack()) return true;
            if (_arenaPresenter != null && _arenaPresenter.TryHandleBack()) return true;
            if (_passPresenter != null && _passPresenter.TryHandleBack()) return true;
            if (_detail != null && _detail.IsOpen)
            {
                CloseDetail();
                return true;
            }

            if (_view != null && _view.IsOpen)
            {
                Close();
                return true;
            }

            return false;
        }

        private async Task RefreshAsync(bool force)
        {
            _view.SetStatus(_hub.Events.IsLoaded ? null : T("events.loading", "Loading events..."), !_hub.Events.IsLoaded, false);
            await _hub.RefreshConfigAsync();
            bool ok = await _hub.Events.RefreshAsync(force);
            if (this == null) return;
            if (!ok && !_hub.Events.IsLoaded)
            {
                _view.SetStatus(T("events.offline", "Events need a connection. Check your network and try again."), false, true);
                return;
            }

            ApplyMissionPeriod();
            Render();
        }

        private void HandleRetry() => _ = RefreshAsync(true);

        private void HandleEventsChanged()
        {
            if (this == null) return;
            if (_view != null && _view.IsOpen) Render();
            RefreshRail();
        }

        private void HandleGrants(IReadOnlyList<GrantDto> grants)
        {
            int coins = 0, gems = 0, xp = 0;
            foreach (GrantDto g in grants)
            {
                coins += g.coins;
                gems += g.gems;
                xp += g.xp;
                _hub.Analytics.Track(AnalyticsSchema.RewardClaimed, ("source", g.source), ("coins", g.coins), ("gems", g.gems), ("xp", g.xp));
            }

            if (_detail != null && _detail.IsOpen) _detail.SetMessage(RewardLine("Received", coins, gems, xp), false);
            RewardsGranted?.Invoke();
        }

        private void Render()
        {
            DateTime now = _hub.Clock.UtcNow;
            _hub.Config.GetAnnouncements(now, _announcements);
            string banner = _hub.Config.MaintenanceActive(now) ? Maint() : _hub.Config.IsUpdateRequired(Application.version)
                ? T("events.update_required", "A new version is required to enter events. Please update the game.")
                : _announcements.Count > 0 ? _announcements[0].title + " - " + _announcements[0].body : null;
            _view.SetAnnouncement(banner);
            EventsStateDto state = _hub.Events.State;
            _view.BeginList();
            if (state == null || state.events == null)
            {
                _view.EndList();
                _view.SetFeatured(false, null, null, null, null, Color.white);
                return;
            }

            _sorted.Clear();
            foreach (EventDto e in state.events)
            {
                if (e != null && e.state != "disabled" && Mode(e) != null) _sorted.Add(e); // a mode this build cannot play is never listed
            }

            EventDto featured = Featured();
            if (featured != null)
            {
                GameModeDefinition fm = Mode(featured);
                _view.SetFeatured(true, featured.title, fm != null ? fm.Description : string.Empty, Countdown(featured), fm != null ? fm.CardArt : null, fm != null ? fm.Accent : Color.white);
            }
            else
            {
                _view.SetFeatured(false, null, null, null, null, Color.white);
            }

            AddSection(T("events.section.daily", "DAILY CHALLENGES"), e => e.category == "daily" && e.state != "upcoming");
            AddSection(T("events.section.weekly", "WEEKLY EVENTS"), e => e.category == "weekly" && e.state != "upcoming");
            AddSection(T("events.section.special", "SPECIAL EVENTS"), e => (e.category == "special" || e.category == "weekend") && e.state != "upcoming");
            AddSection(T("events.section.upcoming", "UPCOMING"), e => e.state == "upcoming");
            _view.EndList();
            _view.SetStatus(_sorted.Count == 0 ? T("events.none", "No events right now - check back soon!") : null, false, false);
            RefreshRail();
        }

        private void AddSection(string title, Predicate<EventDto> match)
        {
            bool any = false;
            foreach (EventDto e in _sorted)
            {
                if (!match(e)) continue;
                if (!any) _view.AddSection(title);
                any = true;
                EventCardView card = _view.AddCard();
                bool locked = IsLocked(e, out string why);
                card?.Bind(e, Mode(e), locked, why, Countdown(e), HasClaimable(e));
            }
        }

        private void HandleFeatured()
        {
            EventDto featured = Featured();
            if (featured != null) OpenDetail(featured.instanceId);
        }

        // ------------------------------------------------------------------ detail

        private void OpenDetail(string instanceId)
        {
            EventDto e = _hub.Events.Find(instanceId);
            if (e == null || _detail == null) return;
            _selected = e;
            _difficulty = ModeDifficulty.Normal;
            _detail.SetOpen(true);
            _detail.SetMessage(null, false);
            BindDetail();
        }

        private void CloseDetail()
        {
            _selected = null;
            _detail?.SetOpen(false);
        }

        private void BindDetail()
        {
            EventDto e = _selected;
            if (e == null) return;
            GameModeDefinition mode = Mode(e);
            _detail.Bind(e, mode, mode != null ? T(mode.DescriptionKey, mode.Description) : string.Empty, RulesText(e, mode), RewardsText(e, mode), Countdown(e));
            var available = new bool[3];
            for (int i = 0; i < 3; i++) available[i] = e.difficulties != null && e.difficulties.Contains(BattleTicket.DifficultyId((ModeDifficulty)i)) && mode != null && mode.SupportsDifficulty((ModeDifficulty)i);
            if (!available[(int)_difficulty]) _difficulty = ModeDifficulty.Normal;
            _detail.SetDifficulties(available, _difficulty);
            bool locked = IsLocked(e, out string why);
            string block = StartBlocker(e, locked, why);
            _detail.SetStart(e.state == "active", block == null && !_busy, block ?? T("events.start", "START"), e.energyCost);
            bool claim = HasClaimable(e);
            _detail.SetClaim(claim, T("events.claim", "CLAIM MILESTONES"));
            if (block != null && e.state == "active") _detail.SetMessage(block, false);
        }

        private string StartBlocker(EventDto e, bool locked, string why)
        {
            DateTime now = _hub.Clock.UtcNow;
            if (locked) return why;
            if (_hub.Config.MaintenanceActive(now)) return T("events.maintenance_short", "MAINTENANCE");
            if (_hub.Config.IsUpdateRequired(Application.version)) return T("events.update_short", "UPDATE REQUIRED");
            if (e.state != "active") return null;
            if (e.entryDeadline > 0 && ServerClock.FromMs(e.entryDeadline) <= now) return T("events.entry_closed", "ENTRY CLOSED");
            if (e.attemptsLeft <= 0) return T("events.no_tries", "NO TRIES LEFT TODAY");
            if (_services.PlayEnergy != null && !_services.PlayEnergy.CanAfford(e.energyCost, DateTime.UtcNow)) return T("events.no_energy", "NOT ENOUGH ENERGY");
            return null;
        }

        private void HandleDifficulty(ModeDifficulty d)
        {
            _difficulty = d;
            BindDetail();
        }

        private async void HandleStart()
        {
            EventDto e = _selected;
            if (e == null || _busy) return;
            GameModeDefinition mode = Mode(e);
            if (mode == null || _services?.LevelCatalog == null || !_services.LevelCatalog.TryResolve(mode.MapLevelId, out LevelCatalogEntry map)) return;
            if (StartBlocker(e, IsLocked(e, out string why), why) != null) return;
            _busy = true;
            _detail.SetMessage(T("events.starting", "Preparing the battle..."), true);
            BindDetail();
            try
            {
                int playerLevel = _services.PlayerLevels.Evaluate(_services.PlayerProfileService.PlayerExperience).Level;
                EventStartOutcome outcome = await _hub.Events.StartAsync(e, _difficulty, playerLevel, LevelsCompleted);
                if (this == null) return;
                if (!outcome.Succeeded)
                {
                    _detail.SetMessage(StartError(outcome.Reason), false);
                    _ = _hub.Events.RefreshAsync(true);
                    return;
                }

                BattleTicket ticket = outcome.Ticket;
                // the server decided the cost; it is spent only now that the attempt is booked (and never twice: one ticket, one spend)
                if (_services.Wallet != null && _services.Wallet.IsAuthoritative && _services.Wallet.Status == AlienDefense.Economy.WalletSyncStatus.Loading)
                    await _services.Wallet.RefreshAsync(); // learn whether the energy is server-owned before paying the entry
                bool serverEnergy = _services.PlayEnergy != null && _services.PlayEnergy.IsServerAuthoritative && _services.Wallet != null;
                bool paid = serverEnergy
                    ? IsPaid(await _services.Wallet.SpendEnergyAsync("event_entry:" + ticket.ModeId, "ent:" + ticket.SessionId)) // one id per ticket
                    : _services.PlayEnergy == null || _services.PlayEnergy.TrySpend(ticket.EnergyCost, DateTime.UtcNow);
                if (this == null) return;
                if (!paid)
                {
                    await _hub.Events.AbandonAsync(ticket);
                    if (this != null) _detail.SetMessage(T("events.no_energy_long", "Not enough energy for this battle."), false);
                    return;
                }

                _hub.Analytics.Track(AnalyticsSchema.ResourceSink, ("resource", "energy"), ("amount", ticket.EnergyCost), ("sink", "event_entry"));
                _hub.Launch.Set(ticket);
                _services.LevelLaunchContext.SetSelectedLevel(map.LevelId);
                if (!_services.SceneTransition.TryLoadSceneViaBootstrap(map.SceneName))
                {
                    _hub.Launch.Clear();
                    await _hub.Events.AbandonAsync(ticket);
                }
            }
            finally
            {
                _busy = false;
                if (this != null && _detail != null && _detail.IsOpen) BindDetail();
            }
        }

        private static bool IsPaid(AlienDefense.Economy.WalletSpendResult r) =>
            r == AlienDefense.Economy.WalletSpendResult.Applied || r == AlienDefense.Economy.WalletSpendResult.AlreadyApplied;

        private async void HandleClaim()
        {
            EventDto e = _selected;
            if (e == null || _busy) return;
            _busy = true;
            _detail.SetMessage(T("events.claiming", "Claiming..."), true);
            try
            {
                var r = await _hub.Events.ClaimAsync(e.instanceId);
                if (this == null) return;
                if (!r.Succeeded) _detail.SetMessage(r.Reason == "claim_closed" ? T("events.claim_closed", "The claim window has closed.") : T("events.claim_failed", "Could not claim right now - try again."), false);
                await _hub.Events.RefreshAsync(true);
                if (this == null) return;
                _selected = _hub.Events.Find(e.instanceId) ?? e;
            }
            finally
            {
                _busy = false;
                if (this != null && _detail != null && _detail.IsOpen) BindDetail();
            }
        }

        // ------------------------------------------------------------------ texts

        private string RulesText(EventDto e, GameModeDefinition mode)
        {
            _sb.Clear();
            if (mode != null)
            {
                for (int i = 0; i < mode.Rules.Length; i++)
                {
                    string key = i < mode.RuleKeys.Length ? mode.RuleKeys[i] : null;
                    _sb.Append("- ").Append(T(key, mode.Rules[i])).Append('\n');
                }

                foreach (CosmicObjective o in mode.Objectives) _sb.Append("- TREASURE: ").Append(T(o.LabelKey, o.Label)).Append('\n');
                if (mode.AllowedTowerIds.Length > 0) _sb.Append("- Towers allowed: ").Append(mode.AllowedTowerIds.Length).Append('\n');
            }

            if (e.modifiers != null)
            {
                foreach (ModifierDto m in e.modifiers)
                {
                    string line = ModifierText(m);
                    if (line != null) _sb.Append("- TODAY: ").Append(line).Append('\n');
                }
            }

            return _sb.ToString().TrimEnd();
        }

        public static string ModifierText(ModifierDto m)
        {
            if (m == null || !ApprovedModifiers.TryClamp(m.id, m.value, out int v)) return null;
            switch (m.id)
            {
                case ApprovedModifiers.EnemyHealth: return "Enemies have +" + (v - 100) + "% health";
                case ApprovedModifiers.EnemySpeed: return "Enemies move " + (v - 100) + "% faster";
                case ApprovedModifiers.EnemyDamage: return "Enemies hit the base " + (v - 100) + "% harder";
                case ApprovedModifiers.StartEnergy: return "Start with " + v + "% energy";
                case ApprovedModifiers.MaxTowers: return "At most " + v + " towers";
                case ApprovedModifiers.MaxTowerLevel: return v <= 1 ? "No tower upgrades" : "Towers up to level " + v;
                case ApprovedModifiers.EliteSurge: return "+" + v + " elite zombies every wave";
                case ApprovedModifiers.WaveCount: return v >= 100 ? "Waves are " + (v - 100) + "% bigger" : "Waves are " + (100 - v) + "% smaller";
                case ApprovedModifiers.TimeLimit: return "Time limit " + v / 60 + ":" + (v % 60).ToString("00");
                default: return null;
            }
        }

        private string RewardsText(EventDto e, GameModeDefinition mode)
        {
            _sb.Clear();
            if (e.completion != null && !e.completion.IsEmpty)
            {
                string head = mode != null && mode.Kind == GameModeKind.GoldRush ? "Gold per battle (max)" :
                    mode != null && (mode.Kind == GameModeKind.EndlessSurvival || mode.Kind == GameModeKind.ZombieInvasion) ? "Per battle (by waves, max)" :
                    mode != null && mode.Kind == GameModeKind.CosmicTreasure ? "All treasures (once per event)" :
                    mode != null && mode.Kind == GameModeKind.DailyChallenge ? "First win today" : "Victory";
                _sb.Append(RewardLine(head, e.completion.coins, e.completion.gems, e.completion.xp)).Append('\n');
            }

            if (e.firstClear != null && !e.firstClear.IsEmpty)
            {
                _sb.Append(RewardLine("First clear", e.firstClear.coins, e.firstClear.gems, e.firstClear.xp)).Append(e.firstClearDone ? "  (DONE)" : string.Empty).Append('\n');
            }

            if (e.milestones != null && e.milestones.Count > 0)
            {
                _sb.Append("MILESTONES\n");
                foreach (MilestoneDto m in e.milestones)
                {
                    _sb.Append(m.claimed ? "[CLAIMED] " : m.reached ? "[READY] " : "[  ] ").Append(m.score.ToString("N0")).Append(" pts: ")
                        .Append(RewardLine(null, m.coins, m.gems, m.xp)).Append('\n');
                }
            }

            return _sb.Length == 0 ? "No rewards listed for this event." : _sb.ToString().TrimEnd();
        }

        private static string RewardLine(string head, int coins, int gems, int xp)
        {
            var parts = new List<string>(3);
            if (coins > 0) parts.Add(coins.ToString("N0") + " coins");
            if (gems > 0) parts.Add(gems.ToString("N0") + " gems");
            if (xp > 0) parts.Add(xp.ToString("N0") + " XP");
            string body = parts.Count > 0 ? string.Join(", ", parts) : "-";
            return string.IsNullOrEmpty(head) ? body : head + ": " + body;
        }

        private string StartError(string reason)
        {
            switch (reason)
            {
                case "no_attempts": return T("events.err.no_attempts", "No tries left today. Come back after the daily reset.");
                case "entry_closed": return T("events.err.entry_closed", "This event no longer accepts new battles.");
                case "event_not_started": return T("events.err.not_started", "This event has not started yet.");
                case "requirements_not_met": return T("events.err.requirements", "Complete more campaign levels to enter.");
                case "update_required": return T("events.err.update", "Please update the game to enter events.");
                case "maintenance": return T("events.err.maintenance", "Events are under maintenance. Please try again later.");
                case "rate_limited": return T("events.err.rate", "Too many requests - wait a moment.");
                default: return T("events.err.generic", "Could not start the battle. Check your connection and try again.");
            }
        }

        private string Maint()
        {
            MaintenanceDto m = _hub.Config.Current.maintenance;
            return m == null ? null : (m.title ?? "MAINTENANCE") + " - " + (m.body ?? string.Empty);
        }

        // ------------------------------------------------------------------ helpers

        private GameModeDefinition Mode(EventDto e) =>
            _hub?.Modes != null && e != null && _hub.Modes.TryGet(e.modeId, out GameModeDefinition m) &&
            m.Validate(id => _services?.LevelCatalog != null && _services.LevelCatalog.TryResolve(id, out _)).Length == 0 ? m : null;

        /// <summary>The highest-priority active featured event the player can enter (a locked event is never featured - its own card shows the lock).</summary>
        private EventDto Featured()
        {
            EventDto featured = null;
            foreach (EventDto e in _sorted)
            {
                if (e.featured && e.state == "active" && !IsLocked(e, out _) && (featured == null || e.priority > featured.priority)) featured = e;
            }

            return featured;
        }

        private bool IsLocked(EventDto e, out string why)
        {
            int levels = LevelsCompleted;
            if (levels < e.requiredLevels)
            {
                why = "CLEAR LEVEL " + e.requiredLevels;
                return true;
            }

            why = null;
            return false;
        }

        private static bool HasClaimable(EventDto e)
        {
            if (e.milestones == null) return false;
            foreach (MilestoneDto m in e.milestones) if (m.reached && !m.claimed) return true;
            return false;
        }

        private string Countdown(EventDto e)
        {
            DateTime now = _hub.Clock.UtcNow;
            if (e.state == "upcoming") return "STARTS IN " + Span(ServerClock.FromMs(e.startsAt) - now);
            if (e.state == "active") return "ENDS IN " + Span(ServerClock.FromMs(e.endsAt) - now);
            if (e.state == "claimable") return "CLAIM WITHIN " + Span(ServerClock.FromMs(e.claimDeadline) - now);
            return "ENDED";
        }

        private static string Span(TimeSpan t) => t <= TimeSpan.Zero ? "0m" : AlienDefense.UI.Missions.MissionsPresenter.FormatSpan(t);

        private string T(string key, string fallback) =>
            string.IsNullOrEmpty(key) || _services?.Localization == null ? fallback : _services.Localization.Get(key, fallback);

        private void Update()
        {
            if (_hub == null || Time.unscaledTime < _nextTick) return;
            _nextTick = Time.unscaledTime + 1f;
            if (_view != null && _view.IsOpen && _hub.Events.State != null)
            {
                IReadOnlyList<EventCardView> cards = _view.ActiveCards;
                for (int i = 0; i < cards.Count; i++)
                {
                    EventDto e = _hub.Events.Find(cards[i].InstanceId);
                    if (e != null) cards[i].SetCountdown(Countdown(e));
                }

                if (_detail != null && _detail.IsOpen && _selected != null) _detail.SetCountdown(Countdown(_selected));
            }
        }

        private void OnDestroy()
        {
            if (_hub?.Events != null)
            {
                _hub.Events.Changed -= HandleEventsChanged;
                _hub.Events.GrantsApplied -= HandleGrants;
            }

            if (_hub != null) _hub.Config.Changed -= RefreshRail;
        }
    }
}
