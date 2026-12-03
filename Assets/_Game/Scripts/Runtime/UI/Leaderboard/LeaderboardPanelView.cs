using System;
using AlienDefense.Leaderboards;
using AlienDefense.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Leaderboard
{
    /// <summary>GALACTIC RANKINGS terminal (V2). Two clearly separated pages:
    /// PERSONAL RECORDS (offline) - commander card, "TOP 3 PERSONAL LEVEL RECORDS" podium with level thumbnails, the
    /// level record list; GLOBAL RANKINGS (online) - the connection state (radar + "GLOBAL NETWORK NOT CONNECTED"),
    /// the Galactic Season card and rank tiers, and - only with a real backend - podium, recycled ranking list and the
    /// sticky "you" bar. A connection pill in the header always says which data is shown. Pure view.</summary>
    public sealed class LeaderboardPanelView : MonoBehaviour
    {
        [Serializable]
        public struct Tab
        {
            public LeaderboardCategory Category;
            public Button Button;
            public Image Background;
            public TMP_Text Label;
        }

        [SerializeField] private MenuModal _modal;
        [SerializeField] private Button _closeButton;
        [SerializeField] private Button _helpButton;
        [SerializeField] private Button _refreshButton;
        [SerializeField] private RectTransform _trophyRing;
        [SerializeField] private TMP_Text _connectionText;
        [SerializeField] private Image _connectionDot;
        [SerializeField] private Tab[] _tabs = Array.Empty<Tab>();
        [SerializeField] private Sprite _tabActive;
        [SerializeField] private Sprite _tabIdle;
        [Tooltip("Premium UI (shared kit): white label on the green active / blue idle tab.")]
        [SerializeField] private Color _tabActiveText = new Color(0.45f, 1f, 0.55f, 1f);
        [SerializeField] private Color _tabIdleText = new Color(0.72f, 0.84f, 0.91f, 1f);

        [Header("Personal page")]
        [SerializeField] private GameObject _personalRoot;
        [SerializeField] private CommanderCardView _commander;
        [SerializeField] private TMP_Text _personalPodiumTitle;
        [SerializeField] private LeaderboardPodiumView _personalPodium;
        [SerializeField] private LeaderboardRecycledList _personalList;
        [SerializeField] private TMP_Text _personalListTitle;
        [SerializeField] private GameObject _personalEmpty;
        [SerializeField] private TMP_Text _personalEmptyText;

        [Header("Global page")]
        [SerializeField] private GameObject _globalRoot;
        [SerializeField] private GameObject _networkCard;
        [SerializeField] private TMP_Text _networkTitle;
        [SerializeField] private TMP_Text _networkMessage;
        [SerializeField] private RectTransform _radarSweep;
        [SerializeField] private RectTransform _spinner;
        [SerializeField] private Button _retryButton;
        [SerializeField] private GameObject _networkOfflineIcon;
        [SerializeField] private TMP_Text _syncText;
        [SerializeField] private TMP_Text _refreshLabel;
        [SerializeField] private CanvasGroup _globalListGroup;

        [Header("Season page")]
        [SerializeField] private GameObject _seasonRoot;
        [SerializeField] private TMP_Text _seasonTitle;
        [SerializeField] private TMP_Text _seasonMessage;
        [SerializeField] private TMP_Text[] _tierNames = Array.Empty<TMP_Text>();

        [Header("Global board")]
        [SerializeField] private GameObject _onlineRoot;
        [SerializeField] private LeaderboardPodiumView _globalPodium;
        [SerializeField] private LeaderboardRecycledList _globalList;

        [Header("Sticky player bar (online)")]
        [SerializeField] private GameObject _stickyRoot;
        [SerializeField] private Button _stickyButton;
        [SerializeField] private TMP_Text _stickyRank;
        [SerializeField] private Image _stickyAvatar;
        [SerializeField] private TMP_Text _stickyName;
        [SerializeField] private TMP_Text _stickyDetail;
        [SerializeField] private TMP_Text _stickyScore;
        [Tooltip("Official medal shown instead of the rank number when the player's real place is 1, 2 or 3 (optional).")]
        [SerializeField] private Image _stickyMedal;
        [SerializeField] private Sprite _medalGold;
        [SerializeField] private Sprite _medalSilver;
        [SerializeField] private Sprite _medalBronze;

        [Tooltip("Illustration of an online board that has no verified score yet (optional; never shown for errors).")]
        [SerializeField] private GameObject _networkEmptyIcon;

        [Header("Popups")]
        [SerializeField] private GameObject _helpRoot;
        [SerializeField] private TMP_Text _helpText;
        [SerializeField] private Button _helpClose;
        [Tooltip("V4: sectioned help body (null = the single text above).")]
        [SerializeField] private RankingsHelpView _helpView;
        [Tooltip("V4: red close in the help header (same as GOT IT: closes only the help).")]
        [SerializeField] private Button _helpHeaderClose;
        [SerializeField] private LeaderboardProfilePopupView _profilePopup;
        [SerializeField] private LevelHistoryPopupView _historyPopup;

        [Header("Galactic Alliance (GalacticMenuBuilder.Alliance)")]
        [SerializeField] private Button _allianceButton;
        [SerializeField] private GalacticAlliancePanelView _alliance;

        [Tooltip("Friends tab: ALL-TIME / SEASON filter (GalacticMenuBuilder.Alliance). Hidden when no season is live.")]
        [SerializeField] private Button _friendsFilterButton;
        [SerializeField] private TMP_Text _friendsFilterLabel;

        [Header("Galactic Season extras (GalacticMenuBuilder.Season)")]
        [SerializeField] private Button _seasonRewardsButton;
        [SerializeField] private Button _seasonHistoryButton;
        [SerializeField] private GalacticSheetView _rewardsSheet;
        [SerializeField] private GalacticSheetView _historySheet;
        [SerializeField] private GalacticSheetView _dossierSheet;
        [SerializeField] private RankPromotionPopupView _promotion;

        [Header("Season ranks (GALACTIC UI 8.0)")]
        [Tooltip("Season hero + SEASON RANKS carousel on the Season page.")]
        [SerializeField] private SeasonTierGalleryView _seasonGallery;
        [Tooltip("Live season only: switches the Season tab between the board and the ranks page.")]
        [SerializeField] private Button _seasonRanksButton;
        [SerializeField] private TMP_Text _seasonRanksLabel;

        [Header("Social Phase 3 rank selector (SocialRewardsUiBuilder)")]
        [SerializeField] private GameObject _rankSelector;
        [SerializeField] private Button[] _rankCategoryButtons = Array.Empty<Button>();
        [SerializeField] private Image[] _rankCategoryImages = Array.Empty<Image>();
        [SerializeField] private Button[] _rankPeriodButtons = Array.Empty<Button>();
        [SerializeField] private Image[] _rankPeriodImages = Array.Empty<Image>();
        [SerializeField] private Sprite _chipActive;
        [SerializeField] private Sprite _chipIdle;

        [Tooltip("Moved down while the selector shows (podium, list, status card); nothing moves where it never shows.")]
        [SerializeField] private RectTransform[] _rankShift = Array.Empty<RectTransform>();
        [SerializeField] private float _rankShiftAmount = 66f;

        [Header("Rankings V5 (optional)")]
        [Tooltip("Friends + Campaign while a season is live: the SEASON board as a 4th TIME PERIOD chip (replaces the separate filter button).")]
        [SerializeField] private Button _rankSeasonChip;
        [SerializeField] private Image _rankSeasonImage;
        [Tooltip("TIME PERIOD chips area (x of the left edge, width) - the chips share it equally (3 or 4 chips).")]
        [SerializeField] private float _periodLeft = -236f;
        [SerializeField] private float _periodWidth = 710f;
        [Tooltip("Season tab: LEGACY / RANKS / REWARDS grouped in their own panel under the tabs.")]
        [SerializeField] private GameObject _seasonActions;
        [Tooltip("Moved down while the season actions show (season status, board, season ranks page).")]
        [SerializeField] private RectTransform[] _seasonShift = Array.Empty<RectTransform>();
        [SerializeField] private float _seasonShiftAmount;

        private bool _rankShifted;
        private bool _seasonShifted;
        private readonly System.Collections.Generic.Dictionary<RectTransform, Vector2> _shiftBase = new System.Collections.Generic.Dictionary<RectTransform, Vector2>();
        private bool _rankSeasonOn;
        private bool _spinning;
        private float _t;
        private float _reveal = 1f;
        private float _flash;
        private Color _syncColor = Color.white;

        public event Action CloseClicked;
        public event Action RefreshClicked;
        public event Action RetryClicked;
        public event Action StickyClicked;
        public event Action<LeaderboardCategory> TabClicked;
        public event Action AllianceClicked;
        public event Action FriendsFilterClicked;
        public event Action SeasonRewardsClicked;
        public event Action SeasonHistoryClicked;
        public event Action SeasonRanksToggled;

        /// <summary>0 campaign, 1 combat power, 2 zombie slayer.</summary>
        public event Action<int> RankCategoryClicked;

        /// <summary>0 weekly, 1 monthly, 2 all-time.</summary>
        public event Action<int> RankPeriodClicked;

        /// <summary>Friends + Campaign: the SEASON chip of the TIME PERIOD row was tapped while not selected.</summary>
        public event Action RankSeasonClicked;

        public bool HasRankSelector => _rankSelector != null && _rankCategoryButtons.Length == 3 && _rankPeriodButtons.Length == 3;

        public void SetRankSelector(bool visible, int category, int period, bool[] periodEnabled) => SetRankSelector(visible, category, period, periodEnabled, -1);

        /// <summary>seasonChip: -1 hidden, 0 shown, 1 shown and selected (then no WEEK / MONTH / ALL-TIME chip is selected).</summary>
        public void SetRankSelector(bool visible, int category, int period, bool[] periodEnabled, int seasonChip)
        {
            if (_rankSelector == null) return;
            _rankSelector.SetActive(visible);
            if (visible != _rankShifted)
            {
                _rankShifted = visible;
                ApplyShifts();
            }

            LayoutPeriodChips(seasonChip >= 0);
            _rankSeasonOn = seasonChip == 1;
            if (_rankSeasonImage != null) _rankSeasonImage.sprite = _rankSeasonOn ? _chipActive : _chipIdle;

            for (int i = 0; i < _rankCategoryImages.Length; i++)
            {
                if (_rankCategoryImages[i] != null) _rankCategoryImages[i].sprite = i == category ? _chipActive : _chipIdle;
            }

            for (int i = 0; i < _rankPeriodButtons.Length; i++)
            {
                bool on = periodEnabled == null || i >= periodEnabled.Length || periodEnabled[i];
                if (_rankPeriodButtons[i] != null) _rankPeriodButtons[i].interactable = on;
                if (i < _rankPeriodImages.Length && _rankPeriodImages[i] != null)
                {
                    _rankPeriodImages[i].sprite = i == period ? _chipActive : _chipIdle;
                    _rankPeriodImages[i].color = on ? Color.white : new Color(1f, 1f, 1f, 0.45f);
                }
            }
        }

        public GalacticSheetView RewardsSheet => _rewardsSheet;
        public GalacticSheetView HistorySheet => _historySheet;
        public GalacticSheetView DossierSheet => _dossierSheet;
        public RankPromotionPopupView Promotion => _promotion;
        public SeasonTierGalleryView SeasonGallery => _seasonGallery;

        /// <summary>Live season: true while the Season tab shows the ranks page instead of the board.</summary>
        public bool SeasonTiersShown { get; private set; }

        private LeaderboardCategory _selectedCategory;
        private string _syncValue;
        private bool _reducedMotion;

        /// <summary>Settings > Reduced motion: no looping rotation / bob / pulse, no pop or stagger.</summary>
        public bool ReducedMotion
        {
            get => _reducedMotion;
            set
            {
                _reducedMotion = value;
                if (_personalPodium != null) _personalPodium.ReducedMotion = value;
                if (_globalPodium != null) _globalPodium.ReducedMotion = value;
                if (_personalList != null) _personalList.ReducedMotion = value;
                if (_globalList != null) _globalList.ReducedMotion = value;
                if (_seasonGallery != null) _seasonGallery.ReducedMotion = value;
                if (value && _trophyRing != null) _trophyRing.localRotation = Quaternion.identity;
            }
        }

        public void SetSeasonTiersShown(bool shown)
        {
            SeasonTiersShown = shown;
            if (_seasonRanksLabel != null) _seasonRanksLabel.text = shown ? "BOARD" : "RANKS";
            SetSelectedTab(_selectedCategory);
        }

        /// <summary>REWARDS / LEGACY buttons live on the Season tab while a server season is live.</summary>
        public void SetSeasonButtonsVisible(bool visible)
        {
            if (_seasonRewardsButton != null) _seasonRewardsButton.gameObject.SetActive(visible);
            if (_seasonHistoryButton != null) _seasonHistoryButton.gameObject.SetActive(visible);
            if (_seasonRanksButton != null) _seasonRanksButton.gameObject.SetActive(visible);
            if (_seasonActions != null) _seasonActions.SetActive(visible);
            if (_seasonShiftAmount > 0f && visible != _seasonShifted)
            {
                _seasonShifted = visible;
                ApplyShifts();
            }
        }

        /// <summary>Selector / season-actions offsets, applied from each element's original position (never accumulated).</summary>
        private void ApplyShifts()
        {
            Remember(_rankShift);
            Remember(_seasonShift);
            foreach (var kv in _shiftBase)
            {
                RectTransform rt = kv.Key;
                if (rt == null) continue;
                float d = (_rankShifted && Array.IndexOf(_rankShift, rt) >= 0 ? _rankShiftAmount : 0f)
                          + (_seasonShifted && Array.IndexOf(_seasonShift, rt) >= 0 ? _seasonShiftAmount : 0f);
                if (!Mathf.Approximately(rt.anchorMin.y, rt.anchorMax.y)) rt.offsetMax = new Vector2(rt.offsetMax.x, kv.Value.y - d); // stretched: only the top edge
                else rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, kv.Value.y - d);
            }
        }

        private void Remember(RectTransform[] list)
        {
            foreach (RectTransform rt in list)
            {
                if (rt == null || _shiftBase.ContainsKey(rt)) continue;
                bool stretched = !Mathf.Approximately(rt.anchorMin.y, rt.anchorMax.y);
                _shiftBase[rt] = stretched ? rt.offsetMax : rt.anchoredPosition; // first use = the built (unshifted) layout
            }
        }

        /// <summary>WEEK / MONTH / ALL-TIME (+ SEASON) share the TIME PERIOD row equally.</summary>
        private void LayoutPeriodChips(bool withSeason)
        {
            if (_rankSeasonChip != null) _rankSeasonChip.gameObject.SetActive(withSeason);
            if (_rankSeasonChip == null || _periodWidth <= 0f) return;
            int n = _rankPeriodButtons.Length + (withSeason ? 1 : 0);
            const float gap = 10f;
            float w = (_periodWidth - gap * (n - 1)) / n;
            for (int i = 0; i < n; i++)
            {
                Button b = i < _rankPeriodButtons.Length ? _rankPeriodButtons[i] : _rankSeasonChip;
                if (b == null) continue;
                var rt = (RectTransform)b.transform;
                rt.sizeDelta = new Vector2(w, rt.sizeDelta.y);
                rt.anchoredPosition = new Vector2(_periodLeft + w * 0.5f + i * (w + gap), rt.anchoredPosition.y);
            }
        }

        public GalacticAlliancePanelView Alliance => _alliance;

        /// <summary>The ALLIANCE button lives on the Friends tab only.</summary>
        public void SetAllianceButtonVisible(bool visible)
        {
            if (_allianceButton != null) _allianceButton.gameObject.SetActive(visible);
        }

        /// <summary>Friends-tab filter chip; label = the board shown now.</summary>
        public void SetFriendsFilter(bool visible, string label)
        {
            if (_friendsFilterButton != null) _friendsFilterButton.gameObject.SetActive(visible);
            if (_friendsFilterLabel != null && label != null) _friendsFilterLabel.text = label;
        }

        public bool HasFriendsFilter => _friendsFilterButton != null;

        public bool IsOpen => gameObject.activeSelf;
        public CommanderCardView Commander => _commander;
        public LeaderboardPodiumView PersonalPodium => _personalPodium;
        public LeaderboardRecycledList PersonalList => _personalList;
        public LeaderboardPodiumView GlobalPodium => _globalPodium;
        public LeaderboardRecycledList GlobalList => _globalList;
        public LeaderboardProfilePopupView ProfilePopup => _profilePopup;
        public LevelHistoryPopupView HistoryPopup => _historyPopup;
        public bool IsHelpOpen => _helpRoot != null && _helpRoot.activeSelf;
        public int TierLabelCount => _tierNames.Length;

        private void Awake()
        {
            if (_closeButton != null) _closeButton.onClick.AddListener(() => CloseClicked?.Invoke());
            if (_refreshButton != null) _refreshButton.onClick.AddListener(() => RefreshClicked?.Invoke());
            if (_retryButton != null) _retryButton.onClick.AddListener(() => RetryClicked?.Invoke());
            if (_stickyButton != null) _stickyButton.onClick.AddListener(() => StickyClicked?.Invoke());
            if (_helpButton != null) _helpButton.onClick.AddListener(() => SetHelpVisible(true));
            if (_allianceButton != null) _allianceButton.onClick.AddListener(() => AllianceClicked?.Invoke());
            if (_friendsFilterButton != null) _friendsFilterButton.onClick.AddListener(() => FriendsFilterClicked?.Invoke());
            if (_seasonRewardsButton != null) _seasonRewardsButton.onClick.AddListener(() => SeasonRewardsClicked?.Invoke());
            if (_seasonHistoryButton != null) _seasonHistoryButton.onClick.AddListener(() => SeasonHistoryClicked?.Invoke());
            if (_seasonRanksButton != null) _seasonRanksButton.onClick.AddListener(() => SeasonRanksToggled?.Invoke());
            if (_helpClose != null) _helpClose.onClick.AddListener(() => SetHelpVisible(false));
            if (_helpHeaderClose != null) _helpHeaderClose.onClick.AddListener(() => SetHelpVisible(false));
            for (int i = 0; i < _rankCategoryButtons.Length; i++)
            {
                int index = i;
                if (_rankCategoryButtons[i] != null) _rankCategoryButtons[i].onClick.AddListener(() => RankCategoryClicked?.Invoke(index));
            }

            for (int i = 0; i < _rankPeriodButtons.Length; i++)
            {
                int index = i;
                if (_rankPeriodButtons[i] != null) _rankPeriodButtons[i].onClick.AddListener(() => RankPeriodClicked?.Invoke(index));
            }

            if (_rankSeasonChip != null) _rankSeasonChip.onClick.AddListener(() => { if (!_rankSeasonOn) RankSeasonClicked?.Invoke(); });

            if (_rankSelector != null) _rankSelector.SetActive(false);
            for (int i = 0; i < _tabs.Length; i++)
            {
                LeaderboardCategory c = _tabs[i].Category;
                if (_tabs[i].Button != null) _tabs[i].Button.onClick.AddListener(() => TabClicked?.Invoke(c));
            }

            SetHelpVisible(false);
            if (_profilePopup != null) _profilePopup.gameObject.SetActive(false);
            if (_historyPopup != null) _historyPopup.gameObject.SetActive(false);
        }

        public void Show()
        {
            if (_modal != null) _modal.RequestOpen();
            else gameObject.SetActive(true);
        }

        public void Hide()
        {
            SetHelpVisible(false);
            _profilePopup?.Hide();
            _historyPopup?.Hide();
            if (_modal != null) _modal.Close();
            else gameObject.SetActive(false);
        }

        public void SetTabVisible(LeaderboardCategory category, bool visible)
        {
            for (int i = 0; i < _tabs.Length; i++)
            {
                if (_tabs[i].Category == category && _tabs[i].Button != null) _tabs[i].Button.gameObject.SetActive(visible);
            }
        }

        public void SetTabLabel(LeaderboardCategory category, string text)
        {
            for (int i = 0; i < _tabs.Length; i++)
            {
                if (_tabs[i].Category == category && _tabs[i].Label != null) _tabs[i].Label.text = text;
            }
        }

        /// <summary>Set by the presenter when the server reports an active season (then the Seasonal tab shows the board).</summary>
        public bool SeasonLive { get; set; }

        public void SetSelectedTab(LeaderboardCategory category)
        {
            _selectedCategory = category;
            for (int i = 0; i < _tabs.Length; i++)
            {
                bool on = _tabs[i].Category == category;
                if (_tabs[i].Background != null && _tabActive != null && _tabIdle != null) _tabs[i].Background.sprite = on ? _tabActive : _tabIdle;
                if (_tabs[i].Label != null) _tabs[i].Label.color = on ? _tabActiveText : _tabIdleText;
            }

            bool personal = category == LeaderboardCategory.Campaign || category == LeaderboardCategory.LevelRecords;
            // A LIVE server season reuses the online board (podium, Top 100, "you" bar); the season card stays for
            // "coming soon" only.
            bool season = category == LeaderboardCategory.Seasonal && _seasonRoot != null && (!SeasonLive || SeasonTiersShown);
            if (_personalRoot != null) _personalRoot.SetActive(personal);
            if (_seasonRoot != null) _seasonRoot.SetActive(season);
            if (_globalRoot != null) _globalRoot.SetActive(!personal && !season);
            if (_refreshButton != null) _refreshButton.gameObject.SetActive(!personal); // the Season page refreshes the season answer too
            ApplySync();
        }

        /// <summary>The live Season tab uses the sync row for its LEGACY / RANKS / REWARDS buttons (the connection pill
        /// already shows the season and its countdown), so the sync text is hidden there.</summary>
        private void ApplySync()
        {
            if (_syncText == null) return;
            bool seasonRow = _selectedCategory == LeaderboardCategory.Seasonal && SeasonLive;
            _syncText.gameObject.SetActive(!string.IsNullOrEmpty(_syncValue) && !seasonRow);
        }

        /// <summary>Small line above the online board: "LIVE - SYNCED 14:02 - TOP 100" / cached / syncing.</summary>
        public void SetSync(string text, Color color)
        {
            _syncColor = color;
            _syncValue = text;
            if (_syncText == null) return;
            _syncText.text = text;
            _syncText.color = color;
            ApplySync();
        }

        /// <summary>Refresh is disabled while a request runs (no repeated taps reach the network).</summary>
        public void SetRefreshBusy(bool busy, string idleLabel, string busyLabel)
        {
            if (_refreshButton != null) _refreshButton.interactable = !busy;
            if (_refreshLabel != null) _refreshLabel.text = busy ? busyLabel : idleLabel;
        }

        /// <summary>One-shot soft highlight of the sync line after a successful refresh.</summary>
        public void FlashSync() => _flash = 1f;

        /// <summary>Fades the ranking rows in (one short tween, stops when done).</summary>
        public void RevealList() => _reveal = 0f;

        public void SetConnection(string text, Color color)
        {
            if (_connectionText != null)
            {
                _connectionText.text = text;
                _connectionText.color = color;
            }

            if (_connectionDot != null) _connectionDot.color = color;
        }

        public void SetPersonalTitles(string podiumTitle, string listTitle)
        {
            if (_personalPodiumTitle != null) _personalPodiumTitle.text = podiumTitle;
            if (_personalListTitle != null) _personalListTitle.text = listTitle;
        }

        public void SetPersonalEmpty(string text)
        {
            bool show = !string.IsNullOrEmpty(text);
            if (_personalEmpty != null) _personalEmpty.SetActive(show);
            if (_personalEmptyText != null) _personalEmptyText.text = text;
            if (_personalPodium != null) _personalPodium.gameObject.SetActive(!show);
            if (_personalList != null) _personalList.gameObject.SetActive(!show);
            // the list heading sits under the empty card (found on device QA: "YOUR LEVEL RECORDS" peeking out below it)
            if (_personalListTitle != null) _personalListTitle.gameObject.SetActive(!show);
        }

        /// <summary>Global page state: the network card (with radar / spinner / retry) or the online board.</summary>
        public void SetGlobalState(string title, string message, bool loading, bool retry, bool online)
        {
            if (_networkCard != null) _networkCard.SetActive(!online);
            if (_onlineRoot != null) _onlineRoot.SetActive(online);
            if (_stickyRoot != null) _stickyRoot.SetActive(online);
            if (_networkTitle != null) _networkTitle.text = title;
            if (_networkMessage != null) _networkMessage.text = message;
            if (_spinner != null) _spinner.gameObject.SetActive(loading);
            if (_retryButton != null) _retryButton.gameObject.SetActive(retry);
            _spinning = loading;
            SetNetworkStyle(!loading, new Color(1f, 0.45f, 0.5f, 1f));
        }

        /// <summary>Card look after SetGlobalState: the crossed-cloud icon only for real connection problems; an
        /// empty-but-online board uses a neutral title.</summary>
        public void SetNetworkStyle(bool offlineIcon, Color titleColor)
        {
            if (_networkOfflineIcon != null) _networkOfflineIcon.SetActive(offlineIcon);
            if (_networkEmptyIcon != null) _networkEmptyIcon.SetActive(!offlineIcon && !_spinning);
            if (_networkTitle != null) _networkTitle.color = titleColor;
        }

        /// <summary>The "you" bar can stay visible under the status card (e.g. UNRANKED on an empty board).</summary>
        public void SetStickyVisible(bool visible)
        {
            if (_stickyRoot != null) _stickyRoot.SetActive(visible);
        }

        public void SetSeason(string title, string message)
        {
            if (_seasonTitle != null) _seasonTitle.text = title;
            if (_seasonMessage != null) _seasonMessage.text = message;
        }

        public void SetTierName(int index, string text)
        {
            if (index >= 0 && index < _tierNames.Length && _tierNames[index] != null) _tierNames[index].text = text;
        }

        /// <param name="place">The player's real place on the shown board (0 = unranked / unknown). 1-3 show the official medal
        /// instead of the number; any other value keeps the number. Presentation only.</param>
        public void SetSticky(string rank, Sprite avatar, string name, string detail, string score, int place = 0)
        {
            Sprite medal = MedalFor(place);
            if (_stickyMedal != null)
            {
                _stickyMedal.sprite = medal;
                _stickyMedal.gameObject.SetActive(medal != null);
            }

            if (_stickyRank != null)
            {
                _stickyRank.text = rank;
                _stickyRank.gameObject.SetActive(medal == null || _stickyMedal == null);
            }

            if (_stickyAvatar != null)
            {
                _stickyAvatar.sprite = avatar;
                _stickyAvatar.enabled = avatar != null;
            }

            if (_stickyName != null) _stickyName.text = name;
            if (_stickyDetail != null) _stickyDetail.text = detail;
            if (_stickyScore != null) _stickyScore.text = score;
        }

        /// <summary>Official top-three medal for a real board place (1 / 2 / 3); null for any other place.</summary>
        public Sprite MedalFor(int place) => place == 1 ? _medalGold : place == 2 ? _medalSilver : place == 3 ? _medalBronze : null;

        public void SetHelpText(string text)
        {
            if (_helpText != null) _helpText.text = text;
        }

        public RankingsHelpView Help => _helpView;

        public void SetHelpVisible(bool visible)
        {
            if (_helpRoot == null) return;
            _helpRoot.SetActive(visible);
            if (visible) _helpRoot.transform.SetAsLastSibling();
            if (visible && _helpView != null) _helpView.ResetScroll();
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _t += dt;
            if (_trophyRing != null && !_reducedMotion) _trophyRing.localRotation = Quaternion.Euler(0f, 0f, -_t * 35f);
            if (_radarSweep != null && _radarSweep.gameObject.activeInHierarchy) _radarSweep.localRotation = Quaternion.Euler(0f, 0f, -_t * 90f);
            if (_spinning && _spinner != null) _spinner.localRotation = Quaternion.Euler(0f, 0f, -_t * 240f);
            if (_reveal < 1f)
            {
                _reveal = _reducedMotion ? 1f : Mathf.Min(1f, _reveal + dt / 0.35f);
                if (_globalListGroup != null) _globalListGroup.alpha = 1f - (1f - _reveal) * (1f - _reveal);
            }

            if (_flash > 0f)
            {
                _flash = Mathf.Max(0f, _flash - dt / 0.8f);
                if (_syncText != null) _syncText.color = Color.Lerp(_syncColor, Color.white, _flash * 0.8f);
            }
        }
    }
}
