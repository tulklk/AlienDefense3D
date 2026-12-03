using System;
using System.Collections.Generic;
using AlienDefense.Missions;
using AlienDefense.UI.Kit;
using AlienDefense.UI.MainMenu;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Missions
{
    /// <summary>GALACTIC MISSIONS terminal (V2): hologram header, four tabs with claimable counts and an alien-green
    /// active state, the objectives block (Daily / Weekly), the Honors collection header (Achievements), and one
    /// scrolling content that holds pooled mission cards + chapter headers (list) or achievement badges (grid). Pure
    /// view - MissionsPresenter decides what is shown.</summary>
    public sealed class MissionsPanelView : MonoBehaviour
    {
        [Serializable]
        public struct Tab
        {
            public Button Button;
            public Image Background;
            public TMP_Text Label;
            public NotificationBadgeView Badge;
        }

        [SerializeField] private MenuModal _modal;
        [SerializeField] private Button _closeButton;
        [SerializeField] private Tab[] _tabs = Array.Empty<Tab>();
        [SerializeField] private Sprite _tabActive;
        [SerializeField] private Sprite _tabIdle;
        [SerializeField] private RectTransform _headerIcon;
        [SerializeField] private TMP_Text _countdownText;
        [SerializeField] private TMP_Text _summaryText;
        [SerializeField] private TMP_Text _balanceTag;

        [Header("Tab headers")]
        [SerializeField] private MissionObjectivesHeaderView _objectives;
        [SerializeField] private GameObject _honorsHeader;
        [SerializeField] private TMP_Text _honorsTitle;
        [SerializeField] private RectTransform _honorsFill;
        [SerializeField] private TMP_Text _honorsValue;
        [SerializeField] private GameObject _chapterHeader;
        [SerializeField] private TMP_Text _chapterHeaderText;
        [SerializeField] private Button _jumpToCurrentButton;

        [Header("Content")]
        [SerializeField] private ScrollRect _scroll;
        [SerializeField] private RectTransform _listArea;
        [SerializeField] private RectTransform _listContent;
        [SerializeField] private RectTransform _gridContent;
        [SerializeField] private MissionCardView _cardTemplate;
        [SerializeField] private ChapterHeaderView _chapterTemplate;
        [SerializeField] private AchievementBadgeView _badgeTemplate;
        [SerializeField] private TMP_Text _emptyText;
        [SerializeField] private float _listTopDaily = 690f;
        [SerializeField] private float _listTopAchievements = 470f;
        [SerializeField] private float _listTopCampaign = 410f;

        [Header("Premium UI (2026-12-02)")]
        [SerializeField] private Color _tabActiveText = Color.white;
        [SerializeField] private Color _tabIdleText = new Color(0.86f, 0.94f, 1f, 1f);
        [Tooltip("EVENT tab empty state (hologram + title + body + Open Event Center). Optional.")]
        [SerializeField] private GameObject _eventEmpty;
        [SerializeField] private TMP_Text _eventEmptyTitle;
        [SerializeField] private TMP_Text _eventEmptyBody;
        [SerializeField] private Button _eventEmptyButton;
        [SerializeField] private TMP_Text _eventEmptyButtonLabel;
        [SerializeField] private RectTransform _eventEmptyIcon;
        [Tooltip("V2.1: capsules behind the reset countdown / completed counter (hidden with their text). Optional.")]
        [SerializeField] private GameObject _countdownChip;
        [SerializeField] private GameObject _summaryChip;
        private float _eventIconY = float.NaN;

        [Header("Popups")]
        [SerializeField] private AchievementDetailsPopupView _details;
        [SerializeField] private CelebrationPopupView _celebration;

        private readonly List<MissionCardView> _cards = new List<MissionCardView>();
        private readonly List<ChapterHeaderView> _chapters = new List<ChapterHeaderView>();
        private readonly List<AchievementBadgeView> _badges = new List<AchievementBadgeView>();
        private int _cardsUsed, _chaptersUsed, _badgesUsed, _order;
        private float _t;

        public event Action CloseClicked;
        public event Action<MissionCategory> TabClicked;
        public event Action<string> ClaimClicked;
        public event Action<string> ChapterToggled;
        public event Action<string> BadgeClicked;
        public event Action JumpToCurrentClicked;
        public event Action EventCenterClicked;

        public bool IsOpen => gameObject.activeSelf;
        public MissionObjectivesHeaderView Objectives => _objectives;
        public MilestoneBarView Milestones => _objectives != null ? _objectives.Track : null;
        public AchievementDetailsPopupView Details => _details;
        public CelebrationPopupView Celebration => _celebration;

        private void Awake()
        {
            if (_closeButton != null) _closeButton.onClick.AddListener(() => CloseClicked?.Invoke());
            for (int i = 0; i < _tabs.Length; i++)
            {
                var category = (MissionCategory)i;
                if (_tabs[i].Button != null) _tabs[i].Button.onClick.AddListener(() => TabClicked?.Invoke(category));
            }

            if (_jumpToCurrentButton != null) _jumpToCurrentButton.onClick.AddListener(() => JumpToCurrentClicked?.Invoke());
            if (_eventEmptyButton != null) _eventEmptyButton.onClick.AddListener(() => EventCenterClicked?.Invoke());
            if (_eventEmpty != null) _eventEmpty.SetActive(false);
            if (_cardTemplate != null) _cardTemplate.gameObject.SetActive(false);
            if (_chapterTemplate != null) _chapterTemplate.gameObject.SetActive(false);
            if (_badgeTemplate != null) _badgeTemplate.gameObject.SetActive(false);
            if (_details != null) _details.gameObject.SetActive(false);
            if (_celebration != null) _celebration.gameObject.SetActive(false);
        }

        public void Show()
        {
            if (_modal != null) _modal.RequestOpen();
            else gameObject.SetActive(true);
        }

        public void Hide()
        {
            if (_details != null) _details.Hide();
            if (_celebration != null) _celebration.Hide();
            if (_modal != null) _modal.Close();
            else gameObject.SetActive(false);
        }

        public bool TryCloseTopPopup()
        {
            if (_celebration != null && _celebration.IsOpen) { _celebration.Hide(); return true; }
            if (_details != null && _details.IsOpen) { _details.Hide(); return true; }
            return false;
        }

        public void SetSelectedTab(MissionCategory category)
        {
            for (int i = 0; i < _tabs.Length; i++)
            {
                bool on = i == (int)category;
                if (_tabs[i].Background != null && _tabActive != null && _tabIdle != null) _tabs[i].Background.sprite = on ? _tabActive : _tabIdle;
                if (_tabs[i].Label != null) _tabs[i].Label.color = on ? _tabActiveText : _tabIdleText;
                if (_tabs[i].Button != null) _tabs[i].Button.transform.localScale = on ? new Vector3(1.04f, 1.04f, 1f) : Vector3.one;
            }

            if (_eventEmpty != null && category != MissionCategory.Event) _eventEmpty.SetActive(false);
            bool track = category == MissionCategory.Daily || category == MissionCategory.Weekly;
            if (_objectives != null) _objectives.gameObject.SetActive(track);
            if (_honorsHeader != null) _honorsHeader.SetActive(category == MissionCategory.Achievement);
            if (_chapterHeader != null) _chapterHeader.SetActive(category == MissionCategory.Campaign);
            bool grid = category == MissionCategory.Achievement;
            if (_listContent != null) _listContent.gameObject.SetActive(!grid);
            if (_gridContent != null) _gridContent.gameObject.SetActive(grid);
            if (_scroll != null) _scroll.content = grid ? _gridContent : _listContent;
            if (_listArea != null)
            {
                Vector2 max = _listArea.offsetMax;
                max.y = -(track ? _listTopDaily : grid ? _listTopAchievements : _listTopCampaign);
                _listArea.offsetMax = max;
            }
        }

        public void SetTabBadge(MissionCategory category, int count)
        {
            int i = (int)category;
            if (i < 0 || i >= _tabs.Length || _tabs[i].Badge == null) return;
            if (count > 0) _tabs[i].Badge.ShowCount(count);
            else _tabs[i].Badge.Hide();
        }

        public void SetTabLabel(MissionCategory category, string text)
        {
            int i = (int)category;
            if (i >= 0 && i < _tabs.Length && _tabs[i].Label != null) _tabs[i].Label.text = text;
        }

        public void SetCountdown(string text)
        {
            if (_countdownText == null) return;
            _countdownText.gameObject.SetActive(!string.IsNullOrEmpty(text));
            if (_countdownChip != null) _countdownChip.SetActive(!string.IsNullOrEmpty(text));
            _countdownText.text = text;
        }

        public void SetSummary(string text)
        {
            if (_summaryText != null) _summaryText.text = text;
            if (_summaryChip != null) _summaryChip.SetActive(!string.IsNullOrEmpty(text));
        }

        public void SetBalanceTag(string text)
        {
            if (_balanceTag == null) return;
            _balanceTag.gameObject.SetActive(!string.IsNullOrEmpty(text));
            _balanceTag.text = text;
        }

        public void SetEmpty(string text)
        {
            if (_emptyText == null) return;
            _emptyText.gameObject.SetActive(!string.IsNullOrEmpty(text));
            _emptyText.text = text;
        }

        /// <summary>EVENT tab without cards: hologram, title, reason, and the Event Center button when it can be opened.</summary>
        public void SetEventEmpty(string title, string body, string buttonLabel)
        {
            if (_eventEmpty == null)
            {
                SetEmpty(title + "\n" + body); // older scene without the block
                return;
            }

            _eventEmpty.SetActive(true);
            if (_eventEmptyTitle != null) _eventEmptyTitle.text = title;
            if (_eventEmptyBody != null) _eventEmptyBody.text = body;
            if (_eventEmptyButton != null) _eventEmptyButton.gameObject.SetActive(!string.IsNullOrEmpty(buttonLabel));
            if (_eventEmptyButtonLabel != null && !string.IsNullOrEmpty(buttonLabel)) _eventEmptyButtonLabel.text = buttonLabel;
        }

        public void HideEventEmpty()
        {
            if (_eventEmpty != null) _eventEmpty.SetActive(false);
        }

        public void SetHonors(string title, int unlocked, int total)
        {
            if (_honorsTitle != null) _honorsTitle.text = title;
            if (_honorsValue != null) _honorsValue.text = unlocked + " / " + total;
            if (_honorsFill != null) _honorsFill.anchorMax = new Vector2(total > 0 ? Mathf.Clamp01((float)unlocked / total) : 0f, 1f);
        }

        public void SetChapterHeader(string text)
        {
            if (_chapterHeaderText != null) _chapterHeaderText.text = text;
        }

        // ------------------------------------------------------------------ pooled content

        /// <summary>Starts a rebuild: every pooled element is released; Next* hands them out again in display order.</summary>
        public void BeginContent()
        {
            _cardsUsed = _chaptersUsed = _badgesUsed = _order = 0;
        }

        public MissionCardView NextCard()
        {
            if (_cardsUsed >= _cards.Count && _cardTemplate != null)
            {
                MissionCardView card = Instantiate(_cardTemplate, _listContent);
                card.name = "Card_" + _cards.Count;
                card.ClaimClicked += id => ClaimClicked?.Invoke(id);
                _cards.Add(card);
            }

            MissionCardView c = _cardsUsed < _cards.Count ? _cards[_cardsUsed++] : null;
            Place(c != null ? c.gameObject : null);
            return c;
        }

        public ChapterHeaderView NextChapter()
        {
            if (_chaptersUsed >= _chapters.Count && _chapterTemplate != null)
            {
                ChapterHeaderView h = Instantiate(_chapterTemplate, _listContent);
                h.name = "Chapter_" + _chapters.Count;
                h.Toggled += id => ChapterToggled?.Invoke(id);
                _chapters.Add(h);
            }

            ChapterHeaderView v = _chaptersUsed < _chapters.Count ? _chapters[_chaptersUsed++] : null;
            Place(v != null ? v.gameObject : null);
            return v;
        }

        public AchievementBadgeView NextBadge()
        {
            if (_badgesUsed >= _badges.Count && _badgeTemplate != null)
            {
                AchievementBadgeView b = Instantiate(_badgeTemplate, _gridContent);
                b.name = "Badge_" + _badges.Count;
                b.Clicked += g => BadgeClicked?.Invoke(g);
                _badges.Add(b);
            }

            AchievementBadgeView v = _badgesUsed < _badges.Count ? _badges[_badgesUsed++] : null;
            if (v != null)
            {
                v.gameObject.SetActive(true);
                v.transform.SetSiblingIndex(_badgesUsed - 1);
            }

            return v;
        }

        /// <summary>Hides every pooled element not handed out since BeginContent.</summary>
        public void EndContent()
        {
            for (int i = _cardsUsed; i < _cards.Count; i++) _cards[i].gameObject.SetActive(false);
            for (int i = _chaptersUsed; i < _chapters.Count; i++) _chapters[i].gameObject.SetActive(false);
            for (int i = _badgesUsed; i < _badges.Count; i++) _badges[i].gameObject.SetActive(false);
        }

        private void Place(GameObject go)
        {
            if (go == null) return;
            go.SetActive(true);
            go.transform.SetSiblingIndex(_order++);
        }

        public void ScrollToTop()
        {
            if (_scroll == null) return;
            _scroll.StopMovement();
            _scroll.verticalNormalizedPosition = 1f;
        }

        /// <summary>Scrolls so that <paramref name="target"/> sits near the top (after the layout settles).</summary>
        public void ScrollTo(RectTransform target)
        {
            if (_scroll == null || target == null || _scroll.content == null) return;
            Canvas.ForceUpdateCanvases();
            RectTransform content = _scroll.content;
            RectTransform viewport = _scroll.viewport != null ? _scroll.viewport : (RectTransform)_scroll.transform;
            float scrollable = content.rect.height - viewport.rect.height;
            if (scrollable <= 0f) return;
            float top = -target.anchoredPosition.y - target.rect.height * (1f - target.pivot.y);
            _scroll.StopMovement();
            _scroll.verticalNormalizedPosition = 1f - Mathf.Clamp01((top - 16f) / scrollable);
        }

        private void Update()
        {
            if (_headerIcon == null) return;
            _t += Time.unscaledDeltaTime;
            _headerIcon.localScale = Vector3.one * (1f + 0.04f * Mathf.Sin(_t * 2.2f));
            if (_eventEmptyIcon != null && _eventEmpty != null && _eventEmpty.activeInHierarchy)
            {
                if (float.IsNaN(_eventIconY)) _eventIconY = _eventEmptyIcon.anchoredPosition.y;
                _eventEmptyIcon.anchoredPosition = new Vector2(_eventEmptyIcon.anchoredPosition.x, _eventIconY + 10f * Mathf.Sin(_t * 1.9f)); // gentle hover, no particles
            }
        }
    }
}
