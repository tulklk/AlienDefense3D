using System;
using System.Collections.Generic;
using AlienDefense.Core;
using AlienDefense.Meta;
using AlienDefense.Missions;
using AlienDefense.UI.Localization;
using AlienDefense.UI.Rewards;
using UnityEngine;

namespace AlienDefense.UI.Missions
{
    /// <summary>Drives the GALACTIC MISSIONS terminal (V2) from MissionService: Daily / Weekly objectives + reward track,
    /// Campaign chapters, the Galactic Honors collection with details, claims (single, Claim All, milestone, legacy
    /// quest) shown through the existing reward reveal AFTER the service committed them, celebrations, badges and the
    /// banner queue. Holds no game rules and never touches currencies itself.</summary>
    public sealed class MissionsPresenter : MonoBehaviour
    {
        [SerializeField] private MissionsPanelView _view;
        [SerializeField] private MissionToastView _toast;
        [SerializeField] private ChestRewardPopupView _rewardPopup;
        [SerializeField] private MetaItemCatalog _itemCatalog;
        [SerializeField] private Sprite _coinsIcon;
        [SerializeField] private Sprite _gemsIcon;

        [Tooltip("Indexed by MissionIcon.")]
        [SerializeField] private Sprite[] _icons = Array.Empty<Sprite>();

        [Tooltip("Achievement emblem per group id (same order as _emblems).")]
        [SerializeField] private string[] _emblemGroups = Array.Empty<string>();
        [SerializeField] private Sprite[] _emblems = Array.Empty<Sprite>();

        [Tooltip("Badge frames: 0 locked, 1 Bronze, 2 Silver, 3 Gold, 4 Legendary.")]
        [SerializeField] private Sprite[] _tierFrames = Array.Empty<Sprite>();
        [SerializeField] private Sprite _chapterBadge;

        [Tooltip("Official Galactic Missions artwork (icons per mission / objective, complete honor badges per tier). Optional: " +
            "without it the legacy sprites above are used.")]
        [SerializeField] private MissionArtworkCatalog _artwork;

        [Tooltip("QA only: show the 'Proposed balance' note in development / Editor builds. Never shown in a release build.")]
        [SerializeField] private bool _showBalanceTagInDevBuilds;

        [SerializeField] private ChestRewardTheme _claimTheme = new ChestRewardTheme { Subtitle = "Mission Complete!", Title = "GALACTIC REWARDS ACQUIRED!" };
        [SerializeField] private ChestRewardTheme _milestoneTheme = new ChestRewardTheme { Subtitle = "Energy Capsule opened!", Title = "GALACTIC REWARDS ACQUIRED!", StarBurst = true };

        private static readonly Color DailyColor = new Color(0.55f, 0.95f, 1f, 1f); // readable on the blue cards
        private static readonly Color WeeklyColor = new Color(0.86f, 0.74f, 1f, 1f);
        private static readonly Color CampaignColor = new Color(0.22f, 0.95f, 0.32f, 1f);
        private static readonly Color HonorColor = new Color(1f, 0.83f, 0.36f, 1f);
        private static readonly Color[] TierColors =
        {
            new Color(0.6f, 0.65f, 0.75f, 1f), new Color(1f, 0.66f, 0.42f, 1f), new Color(0.86f, 0.92f, 1f, 1f),
            new Color(1f, 0.83f, 0.36f, 1f), new Color(0.82f, 0.55f, 1f, 1f),
        };
        private static readonly string[] ChapterTitles = { "First Contact", "Farm Guardian", "Tropical Defender", "City Protector", "Atlantis Guardian" };
        private static readonly string[] ChapterThemes = { "Green Hills", "Zombie Farm", "Tropical Beach", "Futuristic City", "Ancient Underwater City" };

        private readonly List<MissionStatus> _statuses = new List<MissionStatus>(24);
        private readonly List<MissionStatus> _tiers = new List<MissionStatus>(4);
        private readonly List<MilestoneStatus> _milestones = new List<MilestoneStatus>(4);
        private readonly List<GrantedObjectiveReward> _granted = new List<GrantedObjectiveReward>(8);
        private readonly List<MissionDefinition> _unannounced = new List<MissionDefinition>(8);
        private readonly List<string> _ids = new List<string>(16);
        private readonly HashSet<string> _expanded = new HashSet<string>();

        private MissionService _missions;
        private TextLocalizer _loc;
        private LevelCatalog _levels;
        private MissionCategory _tab = MissionCategory.Daily;
        private float _countdownTimer;
        private bool _dirty;
        private bool _claiming;
        private string _detailsGroup;
        private ChapterHeaderView _currentChapterView;

        public event Action<int> ClaimableChanged;
        public event Action RewardsGranted;

        public bool IsAvailable => _missions != null && _missions.IsAvailable && _view != null;
        public bool IsOpen => _view != null && _view.IsOpen;
        public MissionService Service => _missions;

        /// <summary>EVENT tab empty state source (wired by MainMenuPresenter from the existing Event Center). Optional.</summary>
        public Func<EventMissionsAvailability> EventAvailability { get; set; }

        /// <summary>Opens the existing Event Center (wired by MainMenuPresenter). Null = the empty state shows no button.</summary>
        public Action OpenEventCenter { get; set; }

        public void Initialize(ApplicationServices services)
        {
            if (_rewardPopup != null && services != null) _rewardPopup.Configure(_itemCatalog, _coinsIcon, _gemsIcon, services.SettingsService);
            Initialize(services != null ? services.Missions : null, services != null ? services.Localization : null, services != null ? services.LevelCatalog : null);
        }

        /// <summary>Same wiring from explicit dependencies (the composition root above, Editor previews and tests).</summary>
        public void Initialize(MissionService missions, TextLocalizer localization, LevelCatalog levels)
        {
            _missions = missions;
            _loc = localization;
            _levels = levels;

            if (_view != null)
            {
                _view.CloseClicked += Close;
                _view.TabClicked += HandleTab;
                _view.ClaimClicked += HandleClaim;
                _view.ChapterToggled += HandleChapterToggled;
                _view.BadgeClicked += OpenDetails;
                _view.JumpToCurrentClicked += JumpToCurrentChapter;
                _view.EventCenterClicked += () => OpenEventCenter?.Invoke();
                if (_view.Milestones != null) _view.Milestones.MilestoneClicked += HandleMilestone;
                if (_view.Objectives != null) _view.Objectives.ClaimAllClicked += HandleClaimAll;
                if (_view.Details != null) _view.Details.ClaimClicked += HandleTierClaim;
                _view.gameObject.SetActive(false);
            }

            if (_toast != null)
            {
                _toast.Clicked += HandleToastClicked;
                _toast.gameObject.SetActive(false);
            }

            if (_missions == null) return;
            _missions.Changed += HandleChanged;
            _missions.MissionsCompleted += HandleCompleted;
            _missions.EnsureCurrent();
            _missions.TakeUnannounced(_unannounced);
            for (int i = 0; i < _unannounced.Count; i++) Announce(_unannounced[i]);
            RaiseClaimable();
        }

        private void OnDestroy()
        {
            if (_missions == null) return;
            _missions.Changed -= HandleChanged;
            _missions.MissionsCompleted -= HandleCompleted;
        }

        public int CountClaimable()
        {
            if (_missions == null) return 0;
            return _missions.CountClaimable() + (_missions.IsLegacyQuestClaimable(out _) ? 1 : 0);
        }

        /// <summary>Pushes any banner (personal best, rank up...) through the shared queue.</summary>
        public bool Notify(GalacticNotification notification) => _toast != null && _toast.Enqueue(notification);

        public void Open(MissionCategory tab = MissionCategory.Daily)
        {
            if (!IsAvailable) return;
            _tab = tab;
            _toast?.ClearAll();
            _view.Show();
            _loc?.Apply(_view.transform);
            if (_expanded.Count == 0)
            {
                string current = _missions.GetCurrentChapterLevelId();
                if (!string.IsNullOrEmpty(current)) _expanded.Add(current);
            }

            Refresh(true);
        }

        public void Close() => _view?.Hide();

        public bool TryHandleBack()
        {
            if (_rewardPopup != null && _rewardPopup.IsOpen && _rewardPopup.TryHandleBack()) return true;
            if (_view == null || !_view.IsOpen) return false;
            if (_view.TryCloseTopPopup()) return true;
            Close();
            return true;
        }

        private void Update()
        {
            if (_view == null || !_view.IsOpen || _missions == null) return;
            if (_dirty)
            {
                _dirty = false;
                Refresh(false);
            }

            _countdownTimer -= Time.unscaledDeltaTime;
            if (_countdownTimer <= 0f)
            {
                _countdownTimer = 1f; // countdown text once per second, never per frame
                UpdateCountdown();
            }
        }

        private string T(string key, string fallback) => _loc != null ? _loc.Get(key, fallback) : fallback;
        private string F(string key, string fallback, params object[] args) => _loc != null ? _loc.Format(key, fallback, args) : SafeFormat(fallback, args);

        private static string SafeFormat(string pattern, object[] args)
        {
            try { return string.Format(pattern, args); }
            catch (FormatException) { return pattern; }
        }

        // ------------------------------------------------------------------ refresh

        private void Refresh(bool entrance)
        {
            if (!IsAvailable) return;
            _view.SetSelectedTab(_tab);
            _view.SetTabLabel(MissionCategory.Daily, T("missions.tab.daily", "DAILY"));
            _view.SetTabLabel(MissionCategory.Weekly, T("missions.tab.weekly", "WEEKLY"));
            _view.SetTabLabel(MissionCategory.Campaign, T("missions.tab.campaign", "CAMPAIGN"));
            _view.SetTabLabel(MissionCategory.Achievement, T("missions.tab.honors", "HONORS"));
            _view.SetTabLabel(MissionCategory.Event, T("missions.tab.event", "EVENT"));
            _view.BeginContent();
            int cardIndex = 0;
            switch (_tab)
            {
                case MissionCategory.Campaign:
                    cardIndex = BuildCampaign(entrance);
                    break;
                case MissionCategory.Achievement:
                    BuildHonors();
                    break;
                default:
                    cardIndex = BuildPeriodTab(entrance);
                    break;
            }

            _view.EndContent();
            bool emptyList = cardIndex == 0 && _tab != MissionCategory.Achievement && _tab != MissionCategory.Campaign;
            if (emptyList && _tab == MissionCategory.Event)
            {
                _view.SetEmpty(null);
                ShowEventEmpty();
            }
            else
            {
                _view.HideEventEmpty();
                _view.SetEmpty(emptyList ? T("missions.empty", "No missions here yet.") : null);
            }

            // QA annotation only: development / Editor builds (never in a release build), reward numbers unchanged
            _view.SetBalanceTag(ShowBalanceTag && _missions.Catalog != null && !_missions.Catalog.BalanceApproved ? T("missions.proposed", "Proposed balance") : null);
            for (int c = 0; c <= (int)MissionCategory.Event; c++)
            {
                int count = _missions.CountClaimable((MissionCategory)c);
                if (c == 0 && _missions.IsLegacyQuestClaimable(out _)) count++;
                _view.SetTabBadge((MissionCategory)c, count);
            }

            _countdownTimer = 0f;
            UpdateCountdown();
            if (entrance) _view.ScrollToTop();
            RaiseClaimable();
        }

        /// <summary>"Proposed balance" is a QA annotation: shown in development / Editor builds only.</summary>
        public bool ShowBalanceTag => _showBalanceTagInDevBuilds && Debug.isDebugBuild;

        /// <summary>EVENT tab without cards: says WHY (never "empty" while the Event Center is still loading or offline).</summary>
        private void ShowEventEmpty()
        {
            EventMissionsAvailability a = _missions.HasEventPeriod
                ? EventMissionsAvailability.Ready
                : EventAvailability != null ? EventAvailability() : EventMissionsAvailability.Unknown;
            if (OpenEventCenter == null && (a == EventMissionsAvailability.Unknown || a == EventMissionsAvailability.Ready) && !_missions.HasEventPeriod)
                a = EventMissionsAvailability.Unavailable; // no Event Center in this build: never point the player at one
            _view.SetSummary(string.Empty); // no "Completed 0/0" above an empty tab
            bool canOpen = OpenEventCenter != null;
            string open = T("missions.event.open", "Open Event Center");
            switch (a)
            {
                case EventMissionsAvailability.Loading:
                    _view.SetEventEmpty(T("missions.event.loading.title", "Contacting Event Center..."),
                        T("missions.event.loading.body", "Event missions appear here once the Event Center has loaded."), null);
                    break;
                case EventMissionsAvailability.Offline:
                    _view.SetEventEmpty(T("missions.event.offline.title", "Event Center Offline"),
                        T("missions.event.offline.body", "Event missions need a connection. Open the Event Center to try again."), canOpen ? open : null);
                    break;
                case EventMissionsAvailability.Locked:
                    _view.SetEventEmpty(T("missions.event.locked.title", "Event Center Locked"),
                        T("missions.event.locked.body", "Clear more campaign levels to unlock events and their missions."), canOpen ? open : null);
                    break;
                case EventMissionsAvailability.Unavailable:
                    _view.SetEventEmpty(T("missions.event.none.title", "No Events Yet"),
                        T("missions.event.none.body", "Galactic events are not available right now. Check back soon, Commander."), null);
                    break;
                case EventMissionsAvailability.NoActiveEvent:
                    _view.SetEventEmpty(T("missions.event.inactive.title", "No Active Event"),
                        T("missions.event.inactive.body", "No event is running right now. The Event Center shows the next operations."), canOpen ? open : null);
                    break;
                default:
                    if (_missions.HasEventPeriod)
                    {
                        _view.SetEventEmpty(T("missions.event.noeligible.title", "No Event Missions"),
                            T("missions.event.noeligible.body", "There are no event missions for you this period. Event battles wait in the Event Center."), canOpen ? open : null);
                    }
                    else
                    {
                        _view.SetEventEmpty(T("missions.event.ready.title", "Ready for a Mission?"),
                            T("missions.event.ready.body", "Explore the Event Center to unlock new galactic objectives."), canOpen ? open : null);
                    }

                    break;
            }
        }

        private int BuildPeriodTab(bool entrance)
        {
            bool daily = _tab == MissionCategory.Daily;
            _missions.GetMissions(_tab, _statuses);
            int done = 0, ready = 0, cardIndex = 0;
            for (int i = 0; i < _statuses.Count; i++)
            {
                if (_statuses[i].State == MissionState.Claimed || _statuses[i].State == MissionState.ReadyToClaim) done++;
                if (_statuses[i].State == MissionState.ReadyToClaim) ready++;
            }

            // legacy single daily quest, honoured once (see MissionService.IsLegacyQuestClaimable)
            if (daily && _missions.IsLegacyQuestClaimable(out int legacyCoins))
            {
                MissionCardView legacy = _view.NextCard();
                if (legacy != null)
                {
                    var legacyDef = new MissionDefinition { Id = LegacyId, Category = MissionCategory.Daily, Target = 1, Icon = MissionIcon.Victory };
                    legacy.Bind(new MissionStatus(legacyDef, 1, 1, MissionState.ReadyToClaim, LegacyId, 0), T("missions.legacy.title", "Daily Quest (previous system)"),
                        T("missions.legacy.desc", "Completed before the mission update - your reward is kept."), IconFor(MissionIcon.Victory), null, false);
                    legacy.SetCategory(DailyColor, T("missions.cat.legacy", "LEGACY"));
                    legacy.SetReward(0, _coinsIcon, legacyCoins);
                    legacy.HideRewardsFrom(1);
                    if (entrance) legacy.PlayEntrance(0f);
                    cardIndex++;
                    ready++;
                }
            }

            for (int i = 0; i < _statuses.Count; i++)
            {
                MissionCardView card = _view.NextCard();
                if (card == null) continue;
                BindMissionCard(card, _statuses[i], !entrance);
                card.SetCategory(daily ? DailyColor : WeeklyColor, daily ? T("missions.cat.daily", "DAILY") : T("missions.cat.weekly", "WEEKLY"));
                if (entrance) card.PlayEntrance(0.035f * cardIndex);
                cardIndex++;
            }

            // objectives block + reward track
            MissionObjectivesHeaderView header = _view.Objectives;
            if (header != null)
            {
                _missions.GetMilestones(_tab, _milestones);
                int points = _missions.GetPoints(_tab), max = 0, readyChests = 0;
                string next = null;
                for (int i = 0; i < _milestones.Count; i++)
                {
                    MilestoneStatus m = _milestones[i];
                    max = Mathf.Max(max, m.Milestone.PointsRequired);
                    if (m.State == MissionState.ReadyToClaim) readyChests++;
                    if (next == null && m.State == MissionState.InProgress) next = F("missions.nextcapsule", "Next capsule: {0} pts ({1} to go)", m.Milestone.PointsRequired, m.Milestone.PointsRequired - points);
                }

                int claimable = ready + readyChests;
                header.Set(daily ? T("missions.daily.header", "TODAY'S GALACTIC OBJECTIVES") : T("missions.weekly.header", "THIS WEEK'S OPERATIONS"),
                    done, _statuses.Count,
                    F("missions.claims", "{0} rewards ready to claim  -  {1} pts", claimable, points),
                    next ?? T("missions.allcapsules", "All capsules reached this period!"),
                    claimable, F("missions.claimall", "CLAIM ALL ({0})", claimable), daily ? DailyColor : WeeklyColor,
                    T("missions.ring.done", "DONE"));
                RefreshTrack(points, max);
            }

            _view.SetSummary(F("missions.completed", "Completed {0}/{1}", done, _statuses.Count));
            return cardIndex;
        }

        private void RefreshTrack(int points, int max)
        {
            MilestoneBarView bar = _view.Milestones;
            if (bar == null) return;
            bar.SetPoints(points, max, F("missions.track.points", "{0} / {1} pts", points, max));
            int n = 0;
            for (int i = 0; i < _milestones.Count && n < bar.NodeCount; i++, n++)
            {
                MilestoneStatus m = _milestones[i];
                bar.SetNode(n, m.Milestone.Id, m.Milestone.PointsRequired, max, m.State == MissionState.ReadyToClaim, m.State == MissionState.Claimed);
            }

            bar.HideNodesFrom(n);
        }

        private int BuildCampaign(bool entrance)
        {
            _missions.GetChapterLevelIds(_ids);
            string current = _missions.GetCurrentChapterLevelId();
            int mastered = 0, cardIndex = 0;
            _currentChapterView = null;
            for (int c = 0; c < _ids.Count; c++)
            {
                string levelId = _ids[c];
                ChapterStatus status = _missions.GetChapter(levelId);
                if (status.Mastered) mastered++;
                int number = _levels != null ? _levels.IndexOf(levelId) + 1 : c + 1;
                string chapterName = T("chapter." + number + ".title", ChapterName(number));
                bool expanded = _expanded.Contains(levelId);
                ChapterHeaderView header = _view.NextChapter();
                if (header != null)
                {
                    header.Bind(levelId, number, chapterName.ToUpperInvariant(), T("chapter." + number + ".theme", ChapterTheme(number)),
                        Thumbnail(levelId, status.Locked), status.Claimed, status.Total, status.Ready, status.Locked, expanded, levelId == current,
                        status.Mastered ? T("missions.chapter.mastered", "MASTERED") : F("missions.chapter.progress", "{0}/{1} complete", status.Claimed, status.Total));
                    if (levelId == current) _currentChapterView = header;
                }

                if (!expanded) continue;
                _missions.GetChapterMissions(levelId, _statuses);
                for (int i = 0; i < _statuses.Count; i++)
                {
                    MissionCardView card = _view.NextCard();
                    if (card == null) continue;
                    BindMissionCard(card, _statuses[i], !entrance, chapterName); // the chapter header already names the chapter
                    card.SetCategory(CampaignColor, T("missions.cat.campaign", "CAMPAIGN"));
                    if (entrance) card.PlayEntrance(0.035f * cardIndex);
                    cardIndex++;
                }
            }

            _view.SetChapterHeader(F("missions.chapters.summary", "CAMPAIGN CHAPTERS  -  {0}/{1} mastered", mastered, _ids.Count));
            _view.SetSummary(F("missions.chapters.short", "Chapters mastered {0}/{1}", mastered, _ids.Count));
            return cardIndex;
        }

        private void BuildHonors()
        {
            _missions.GetAchievementGroups(_ids);
            _missions.GetHonorsProgress(out int unlocked, out int total);
            _view.SetHonors(T("missions.honors.title", "GALACTIC HONORS"), unlocked, total);
            _view.SetSummary(F("missions.honors.summary", "Honor tiers unlocked {0}/{1}", unlocked, total));
            for (int g = 0; g < _ids.Count; g++)
            {
                AchievementBadgeView badge = _view.NextBadge();
                if (badge == null) continue;
                _missions.GetGroupTiers(_ids[g], _tiers);
                if (_tiers.Count == 0) continue;
                GroupSummary(_tiers, out int unlockedTiers, out MissionStatus currentTier, out bool ready, out MissionTier highest);
                MissionDefinition d = currentTier.Definition;
                bool hidden = d.Secret && unlockedTiers == 0 && !ready;
                string name = hidden ? T("missions.secret", "Secret Honor") : T("mission." + d.Id + ".title", d.Title);
                float progress = currentTier.State == MissionState.Claimed ? 1f : currentTier.Progress01;
                string progressText = currentTier.State == MissionState.Claimed ? T("missions.honors.complete", "COMPLETE") : MissionCardView.FormatProgress(currentTier.ShownProgress, currentTier.Target);
                BadgeArt(_ids[g], highest, hidden, out Sprite frame, out Sprite emblem);
                badge.Bind(_ids[g], name, TierName(highest), frame, emblem, unlockedTiers > 0, unlockedTiers, _tiers.Count,
                    progress, progressText, ready, TierColors[(int)highest]);
            }
        }

        /// <summary>Highest tier reached (claimed or ready), the tier being worked on, and whether a tier is claimable.</summary>
        /// <summary>Unlocked tier count, current tier, ready flag and the highest unlocked tier of one honor group. Shared with
        /// the Commander Profile so both screens show the same badge for the same honor.</summary>
        public static void GroupSummary(List<MissionStatus> tiers, out int unlocked, out MissionStatus current, out bool ready, out MissionTier highest)
        {
            unlocked = 0;
            ready = false;
            highest = MissionTier.None;
            current = tiers[tiers.Count - 1];
            bool foundCurrent = false;
            for (int i = 0; i < tiers.Count; i++)
            {
                MissionStatus s = tiers[i];
                if (s.State == MissionState.Claimed || s.State == MissionState.ReadyToClaim)
                {
                    unlocked++;
                    MissionTier t = s.Definition.Tier == MissionTier.None ? MissionTier.Bronze : s.Definition.Tier;
                    if (t > highest) highest = t;
                }

                if (s.State == MissionState.ReadyToClaim) ready = true;
                if (!foundCurrent && s.State != MissionState.Claimed)
                {
                    current = s;
                    foundCurrent = true;
                }
            }
        }

        private void BindMissionCard(MissionCardView card, in MissionStatus s, bool animateFill, string chapterTitle = null)
        {
            MissionDefinition d = s.Definition;
            bool hidden = d.Secret && s.State != MissionState.ReadyToClaim && s.State != MissionState.Claimed;
            string title = hidden ? T("missions.secret", "Secret Honor") : T("mission." + d.Id + ".title", d.Title);
            string desc = hidden ? T("missions.secret.desc", "Keep defending the galaxy to reveal it.") : F("mission." + d.Id + ".desc", d.Description ?? string.Empty, d.Target, d.Param);
            string req = null;
            if (s.State == MissionState.Locked && _levels != null)
            {
                int n = _levels.IndexOf(d.UnlockLevelId);
                req = n > 0 ? F("missions.lock.req", "Clear Level {0} to unlock", n) : T("missions.lock.generic", "Locked");
            }

            card.Bind(s, StripChapterPrefix(title, chapterTitle), desc, IconForMission(d), TierLabel(d), animateFill, StateLabel(s.State), req);
            int slot = 0;
            for (int r = 0; r < d.Rewards.Count && slot < card.RewardSlotCount; r++)
            {
                ObjectiveRewardEntry e = d.Rewards[r];
                if (e == null || e.Amount <= 0) continue;
                card.SetReward(slot++, RewardIcon(e), e.Amount);
            }

            card.HideRewardsFrom(slot);
        }

        /// <summary>Display only: inside a chapter, "First Contact: Boss Defeated" reads "Boss Defeated" (the header names the
        /// chapter). Mission ids, texts in the catalog and rules are untouched; a title that is only the chapter name is kept.</summary>
        public static string StripChapterPrefix(string title, string chapterTitle)
        {
            if (string.IsNullOrEmpty(title) || string.IsNullOrEmpty(chapterTitle)) return title;
            if (!title.StartsWith(chapterTitle, StringComparison.OrdinalIgnoreCase)) return title;
            string rest = title.Substring(chapterTitle.Length).TrimStart();
            if (rest.Length == 0) return title;
            if (rest[0] != ':' && rest[0] != '-' && rest[0] != '–') return title; // only "Chapter: X" / "Chapter - X"
            rest = rest.Substring(1).Trim();
            return rest.Length > 0 ? rest : title;
        }

        private string StateLabel(MissionState s)
        {
            switch (s)
            {
                case MissionState.Claimed: return T("missions.state.claimed", "CLAIMED");
                case MissionState.Locked: return T("missions.state.locked", "LOCKED");
                case MissionState.ReadyToClaim: return T("missions.state.ready", "READY TO CLAIM");
                default: return T("missions.state.progress", "IN PROGRESS");
            }
        }

        private string TierLabel(MissionDefinition d)
        {
            if (d.Category != MissionCategory.Achievement || d.Tier == MissionTier.None) return null;
            return TierName(d.Tier);
        }

        private string TierName(MissionTier tier)
        {
            switch (tier)
            {
                case MissionTier.Bronze: return T("tier.bronze", "BRONZE");
                case MissionTier.Silver: return T("tier.silver", "SILVER");
                case MissionTier.Gold: return T("tier.gold", "GOLD");
                case MissionTier.Legendary: return T("tier.legendary", "LEGENDARY");
                default: return T("tier.none", "NOT EARNED");
            }
        }

        private void UpdateCountdown()
        {
            if (_missions == null || _view == null) return;
            switch (_tab)
            {
                case MissionCategory.Daily:
                    _view.SetCountdown(F("missions.resets", "Resets in {0}", FormatSpan(_missions.TimeUntilDailyReset())));
                    break;
                case MissionCategory.Weekly:
                    _view.SetCountdown(F("missions.resets", "Resets in {0}", FormatSpan(_missions.TimeUntilWeeklyReset())));
                    break;
                case MissionCategory.Event:
                    // the server event period is the UTC week (Monday 00:00), the same boundary as the weekly missions
                    _view.SetCountdown(_missions.HasEventPeriod ? F("missions.event_ends", "Event ends in {0}", FormatSpan(_missions.TimeUntilWeeklyReset())) : null);
                    break;
                default:
                    _view.SetCountdown(null);
                    break;
            }
        }

        public static string FormatSpan(TimeSpan span)
        {
            if (span.TotalDays >= 1) return (int)span.TotalDays + "d " + span.Hours + "h";
            if (span.TotalHours >= 1) return (int)span.TotalHours + "h " + span.Minutes.ToString("00") + "m";
            return span.Minutes + "m " + span.Seconds.ToString("00") + "s";
        }

        // ------------------------------------------------------------------ input

        private const string LegacyId = "__legacy_daily_quest";

        private void HandleTab(MissionCategory tab)
        {
            if (tab == _tab) return;
            _tab = tab;
            Refresh(true);
        }

        private void HandleChapterToggled(string levelId)
        {
            if (!_expanded.Remove(levelId)) _expanded.Add(levelId);
            Refresh(true);
        }

        private void JumpToCurrentChapter()
        {
            string current = _missions?.GetCurrentChapterLevelId();
            if (string.IsNullOrEmpty(current)) return;
            _expanded.Add(current);
            if (_tab != MissionCategory.Campaign) _tab = MissionCategory.Campaign;
            Refresh(false);
            if (_currentChapterView != null) _view.ScrollTo((RectTransform)_currentChapterView.transform);
        }

        private void HandleClaim(string missionId)
        {
            if (_missions == null || _claiming) return;
            _claiming = true;
            try
            {
                if (missionId == LegacyId)
                {
                    bool ok = _missions.TryClaimLegacyQuest(_granted);
                    AfterClaim(ok ? MissionClaimResult.Success : MissionClaimResult.NotReady, _claimTheme);
                    return;
                }

                MissionDefinition d = _missions.FindDefinition(missionId);
                bool chapterBefore = d != null && d.Category == MissionCategory.Campaign && _missions.GetChapter(d.LevelId).Mastered;
                MissionClaimResult result = _missions.TryClaim(missionId, _granted); // commits + saves before anything is shown
                AfterClaim(result, _claimTheme);
                if (result == MissionClaimResult.Success && d != null && d.Category == MissionCategory.Campaign && !chapterBefore && _missions.GetChapter(d.LevelId).Mastered)
                {
                    CelebrateChapter(d.LevelId);
                }
            }
            finally
            {
                _claiming = false;
            }
        }

        private void HandleClaimAll()
        {
            if (_missions == null || _claiming) return;
            _claiming = true;
            _view.Objectives?.SetClaimAllBusy(true);
            try
            {
                var lines = new List<GrantedObjectiveReward>(8);
                if (_tab == MissionCategory.Daily && _missions.TryClaimLegacyQuest(_granted)) lines.AddRange(_granted);
                int count = _missions.TryClaimAll(_tab, _granted);
                MissionService.MergeRewards(_granted, lines);
                _granted.Clear();
                _granted.AddRange(lines);
                AfterClaim(count > 0 || lines.Count > 0 ? MissionClaimResult.Success : MissionClaimResult.NotReady, _milestoneTheme);
            }
            finally
            {
                _claiming = false;
                _view.Objectives?.SetClaimAllBusy(false);
            }
        }

        private void HandleMilestone(string milestoneId)
        {
            if (_missions == null || _claiming) return;
            _claiming = true;
            try
            {
                AfterClaim(_missions.TryClaimMilestone(milestoneId, _granted), _milestoneTheme);
            }
            finally
            {
                _claiming = false;
            }
        }

        private void HandleTierClaim(string missionId)
        {
            if (_missions == null || _claiming) return;
            MissionDefinition d = _missions.FindDefinition(missionId);
            _claiming = true;
            try
            {
                MissionClaimResult result = _missions.TryClaim(missionId, _granted);
                AfterClaim(result, _claimTheme);
                if (result == MissionClaimResult.Success && d != null && d.Tier == MissionTier.Legendary && _view.Celebration != null)
                {
                    BadgeArt(string.IsNullOrEmpty(d.Group) ? d.Id : d.Group, MissionTier.Legendary, false, out Sprite frame, out Sprite emblem);
                    _view.Celebration.Show(T("missions.legendary", "LEGENDARY HONOR!"), T("mission." + d.Id + ".title", d.Title), frame, emblem);
                }
            }
            finally
            {
                _claiming = false;
            }

            if (!string.IsNullOrEmpty(_detailsGroup)) OpenDetails(_detailsGroup);
        }

        /// <summary>Runs only after the service committed (and saved) the claim: reveal, HUD refresh, card states.</summary>
        private void AfterClaim(MissionClaimResult result, ChestRewardTheme theme)
        {
            if (result == MissionClaimResult.Success)
            {
                RewardsGranted?.Invoke();
                if (_rewardPopup != null && _granted.Count > 0) _rewardPopup.ShowGrantedRewards(_granted, theme);
            }
            else if (result == MissionClaimResult.InvalidReward && _toast != null)
            {
                _toast.Enqueue(new GalacticNotification(NotificationKind.RewardAvailable, null, T("missions.claimfail", "CLAIM FAILED"),
                    T("missions.claimfail.desc", "This reward is misconfigured. Nothing was lost - try again later."), null, 60));
            }

            Refresh(false);
        }

        private void CelebrateChapter(string levelId)
        {
            if (_view.Celebration == null) return;
            int number = _levels != null ? _levels.IndexOf(levelId) + 1 : 1;
            _view.Celebration.Show(T("missions.chapter.mastered.title", "CHAPTER MASTERED!"),
                F("missions.chapter.mastered.desc", "Chapter {0} - {1}: every mission complete.", number.ToString("00"), T("chapter." + number + ".title", ChapterName(number))),
                Frame(MissionTier.Gold), _chapterBadge);
        }

        private void OpenDetails(string group)
        {
            if (_missions == null || _view.Details == null) return;
            _missions.GetGroupTiers(group, _tiers);
            if (_tiers.Count == 0) return;
            _detailsGroup = group;
            GroupSummary(_tiers, out int unlocked, out MissionStatus current, out bool ready, out MissionTier highest);
            MissionDefinition d = current.Definition;
            bool hidden = d.Secret && unlocked == 0 && !ready;
            MissionTier next = current.State == MissionState.Claimed ? MissionTier.None : (d.Tier == MissionTier.None ? MissionTier.Bronze : d.Tier);
            string tierLine = F("missions.tierline", "CURRENT TIER: {0}   NEXT: {1}", TierName(highest), next == MissionTier.None || next == highest && current.State != MissionState.InProgress ? T("tier.max", "MAX") : TierName(next));
            string progress = current.State == MissionState.Claimed ? T("missions.honors.complete", "COMPLETE")
                : F("missions.progress", "Progress: {0} / {1}", current.ShownProgress, current.Target);
            BadgeArt(group, highest, hidden, out Sprite badgeFrame, out Sprite badgeEmblem);
            _view.Details.Show(hidden ? T("missions.secret", "Secret Honor") : T("mission." + d.Id + ".title", d.Title),
                hidden ? T("missions.secret.desc", "Keep defending the galaxy to reveal it.") : F("mission." + d.Id + ".desc", d.Description ?? string.Empty, d.Target, d.Param),
                badgeFrame, badgeEmblem, tierLine, current.Progress01, progress, highest == MissionTier.Legendary, TierColors[(int)highest]);
            int row = 0;
            for (int i = 0; i < _tiers.Count && row < _view.Details.RowCount; i++, row++)
            {
                MissionStatus s = _tiers[i];
                MissionTier tier = s.Definition.Tier == MissionTier.None ? MissionTier.Bronze : s.Definition.Tier;
                Color color = s.State == MissionState.Claimed ? new Color(0.45f, 1f, 0.55f) : s.State == MissionState.ReadyToClaim ? HonorColor : new Color(0.72f, 0.84f, 0.91f);
                // tier preview: the tier's own badge once earned, the Locked badge while it is still in progress (never implies ownership)
                Sprite rowArt = TierPreview(group, s.State == MissionState.InProgress ? MissionTier.None : tier, hidden);
                _view.Details.SetRow(row, s.Definition.Id, rowArt, TierName(tier),
                    F("missions.target", "Target: {0}", MissionCardView.FormatAmount(s.Target)), RewardText(s.Definition), StateLabel(s.State),
                    s.State == MissionState.ReadyToClaim, color);
            }

            _view.Details.HideRowsFrom(row);
        }

        private string RewardText(MissionDefinition d)
        {
            var sb = new System.Text.StringBuilder(48);
            for (int i = 0; i < d.Rewards.Count; i++)
            {
                ObjectiveRewardEntry e = d.Rewards[i];
                if (e == null || e.Amount <= 0) continue;
                if (sb.Length > 0) sb.Append("  ");
                string name = e.Kind == ObjectiveRewardKind.Coins ? T("reward.coins", "Coins") : e.Kind == ObjectiveRewardKind.Gems ? T("reward.gems", "Gems")
                    : _itemCatalog != null && _itemCatalog.TryGet(e.ItemId, out MetaItemDefinition def) && def != null ? def.DisplayName : e.ItemId;
                sb.Append(e.Amount).Append(' ').Append(name);
            }

            return sb.ToString();
        }

        private void HandleChanged()
        {
            _dirty = true;
            RaiseClaimable();
        }

        private void HandleCompleted(IReadOnlyList<MissionDefinition> completed)
        {
            for (int i = 0; i < completed.Count; i++)
            {
                Announce(completed[i]);
                _missions.MarkAnnounced(completed[i]);
            }

            RaiseClaimable();
        }

        private void Announce(MissionDefinition d)
        {
            if (_toast == null || d == null || (_view != null && _view.IsOpen)) return;
            bool honor = d.Category == MissionCategory.Achievement;
            NotificationKind kind = honor ? NotificationKind.AchievementUnlocked : NotificationKind.MissionCompleted;
            _toast.Enqueue(new GalacticNotification(kind, "done:" + d.Id,
                honor ? T("notify.honor", "ACHIEVEMENT UNLOCKED!") : T("notify.mission", "MISSION COMPLETE!"),
                F("notify.ready", "{0} - reward ready to claim", T("mission." + d.Id + ".title", d.Title)),
                honor ? EmblemFor(string.IsNullOrEmpty(d.Group) ? d.Id : d.Group) : IconForMission(d), NotificationQueue.DefaultPriority(kind)));
        }

        /// <summary>A friends banner was tapped (MainMenuPresenter opens the Friends Center).</summary>
        public event System.Action SocialBannerTapped;

        private void HandleToastClicked(NotificationKind kind)
        {
            if (kind == NotificationKind.Social)
            {
                SocialBannerTapped?.Invoke();
                return;
            }

            Open(kind == NotificationKind.AchievementUnlocked ? MissionCategory.Achievement : _tab);
        }

        private void RaiseClaimable() => ClaimableChanged?.Invoke(CountClaimable());

        // ------------------------------------------------------------------ sprites + names

        public Sprite IconFor(MissionIcon icon)
        {
            Sprite official = _artwork != null ? _artwork.ResolveLegacy(icon) : null;
            if (official != null) return official;
            int i = (int)icon;
            return i >= 0 && i < _icons.Length ? _icons[i] : null;
        }

        /// <summary>Mission card / toast icon: official art by mission id -> objective -> icon type, else the legacy sprite.</summary>
        public Sprite IconForMission(MissionDefinition d)
        {
            if (d == null) return null;
            Sprite official = _artwork != null ? _artwork.ResolveMissionIcon(d) : null;
            return official != null ? official : IconFor(d.Icon);
        }

        /// <summary>Honor art for the authoritative displayed tier: the official complete badge (no emblem layer on top), or
        /// official frame + legacy emblem when the group has no complete badge, or the legacy pair without official art.</summary>
        public void BadgeArt(string group, MissionTier tier, bool hiddenSecret, out Sprite frame, out Sprite emblem)
        {
            Sprite badge = _artwork != null ? _artwork.ResolveBadge(group, tier, hiddenSecret) : null;
            if (badge != null)
            {
                frame = badge;
                emblem = null;
                return;
            }

            frame = Frame(tier);
            emblem = hiddenSecret ? null : EmblemFor(group);
        }

        private Sprite TierPreview(string group, MissionTier tier, bool hiddenSecret)
        {
            BadgeArt(group, tier, hiddenSecret, out Sprite frame, out _);
            return frame;
        }

        public Sprite EmblemFor(string group)
        {
            Sprite official = _artwork != null ? _artwork.ResolveEmblem(group) : null;
            if (official != null) return official;
            for (int i = 0; i < _emblemGroups.Length && i < _emblems.Length; i++)
            {
                if (_emblemGroups[i] == group) return _emblems[i];
            }

            return IconFor(MissionIcon.Trophy);
        }

        private Sprite Frame(MissionTier tier)
        {
            Sprite official = _artwork != null ? _artwork.ResolveFrame(tier) : null;
            if (official != null) return official;
            int i = (int)tier;
            return i >= 0 && i < _tierFrames.Length ? _tierFrames[i] : null;
        }

        private Sprite Thumbnail(string levelId, bool locked)
        {
            if (_levels == null || !_levels.TryResolve(levelId, out LevelCatalogEntry e) || e == null) return null;
            return locked ? e.MenuPreviewSpriteLocked : e.MenuPreviewSprite;
        }

        private static string ChapterName(int number) => number >= 1 && number <= ChapterTitles.Length ? ChapterTitles[number - 1] : "Level " + number;
        private static string ChapterTheme(int number) => number >= 1 && number <= ChapterThemes.Length ? ChapterThemes[number - 1] : string.Empty;

        private Sprite RewardIcon(ObjectiveRewardEntry e)
        {
            switch (e.Kind)
            {
                case ObjectiveRewardKind.Coins: return _coinsIcon;
                case ObjectiveRewardKind.Gems: return _gemsIcon;
                default: return _itemCatalog != null && _itemCatalog.TryGet(e.ItemId, out MetaItemDefinition def) && def != null ? def.Icon : null;
            }
        }
    }
}
