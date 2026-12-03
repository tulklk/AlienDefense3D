using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Social
{
    public enum HonorTab
    {
        Achievements,
        Titles,
        Frames
    }

    public enum HonorCategory
    {
        All,
        Combat,
        Campaign,
        BaseTech,
        Social
    }

    /// <summary>HALL OF HONOR popup (prefab AchievementCenterPanel, built by SocialRewardsUiBuilder): achievements by category,
    /// the title collection and the avatar frame collection, with the commander's equipped title / frame on top. Overlay
    /// above the menu popups; dumb view - a pooled card list and events only.</summary>
    public sealed class AchievementCenterView : MonoBehaviour
    {
        [SerializeField] private SocialFade _fade;
        [SerializeField] private Button _close;
        [SerializeField] private Button _backdrop;

        [Header("Commander strip")]
        [SerializeField] private Image _avatar;
        [SerializeField] private Image _avatarFrame;
        [SerializeField] private TMP_Text _name;
        [SerializeField] private Image _titlePlate;
        [SerializeField] private TMP_Text _titleText;
        [SerializeField] private TMP_Text _summary;

        [Header("Tabs (HonorTab order)")]
        [SerializeField] private Button[] _tabs = Array.Empty<Button>();
        [SerializeField] private Image[] _tabImages = Array.Empty<Image>();
        [SerializeField] private TMP_Text[] _tabLabels = Array.Empty<TMP_Text>();
        [SerializeField] private Sprite _tabActive;
        [SerializeField] private Sprite _tabIdle;
        [Tooltip("Label colour of the tabs that are not selected (white on the blue kit buttons).")]
        [SerializeField] private Color _idleLabel = new Color(0.66f, 0.76f, 0.88f, 1f);
        [SerializeField] private AlienDefense.UI.MainMenu.NotificationBadgeView _claimBadge;

        [Header("Category chips (HonorCategory order)")]
        [SerializeField] private GameObject _chipsRoot;

        [Header("Compact layout V2.1 (optional): no empty band where the category chips were")]
        [SerializeField] private RectTransform _body;
        [SerializeField] private float _bodyTop = 612f;
        [SerializeField] private float _hintY = 580f;
        [SerializeField] private float _chipsHeight;
        [SerializeField] private Button[] _chips = Array.Empty<Button>();
        [SerializeField] private Image[] _chipImages = Array.Empty<Image>();
        [SerializeField] private Sprite _chipActive;
        [SerializeField] private Sprite _chipIdle;

        [Header("List")]
        [SerializeField] private ScrollRect _scroll;
        [SerializeField] private RectTransform _content;
        [SerializeField] private AchievementCardView _template;
        [SerializeField] private TMP_Text _hint;
        [SerializeField] private GameObject _stateRoot;
        [SerializeField] private TMP_Text _stateText;
        [SerializeField] private GameObject _stateSpinner;
        [SerializeField] private GameObject _messageRoot;
        [SerializeField] private TMP_Text _messageText;

        private readonly List<AchievementCardView> _pool = new List<AchievementCardView>(24);
        private float _messageUntil = -1f;

        public event Action CloseClicked;
        public event Action<HonorTab> TabClicked;
        public event Action<HonorCategory> CategoryClicked;
        public event Action<AchievementCardModel> CardAction;
        public event Action<AchievementCardModel> CardPin;

        public bool IsOpen => gameObject.activeSelf;

        private void Awake()
        {
            if (_close != null) _close.onClick.AddListener(() => CloseClicked?.Invoke());
            if (_backdrop != null) _backdrop.onClick.AddListener(() => CloseClicked?.Invoke());
            for (int i = 0; i < _tabs.Length; i++)
            {
                var tab = (HonorTab)i;
                if (_tabs[i] != null) _tabs[i].onClick.AddListener(() => TabClicked?.Invoke(tab));
            }

            for (int i = 0; i < _chips.Length; i++)
            {
                var c = (HonorCategory)i;
                if (_chips[i] != null) _chips[i].onClick.AddListener(() => CategoryClicked?.Invoke(c));
            }

            if (_template != null) _template.gameObject.SetActive(false);
        }

        public void Show()
        {
            bool was = IsOpen;
            gameObject.SetActive(true);
            if (!was && _fade != null) _fade.Play();
        }

        public void Hide() => gameObject.SetActive(false);

        public void SetReducedMotion(bool reduced)
        {
            if (_fade != null) _fade.ReducedMotion = reduced;
        }

        public void SetCommander(Sprite avatar, Sprite frame, string name, string title, Color titleColor, string summary)
        {
            if (_avatar != null && avatar != null) _avatar.sprite = avatar;
            if (_avatarFrame != null)
            {
                _avatarFrame.sprite = frame;
                _avatarFrame.enabled = frame != null;
            }

            Set(_name, name);
            if (_titlePlate != null)
            {
                _titlePlate.gameObject.SetActive(!string.IsNullOrEmpty(title));
                _titlePlate.color = titleColor;
            }

            Set(_titleText, title);
            Set(_summary, summary);
        }

        public void SetTab(HonorTab tab, int? claimable)
        {
            for (int i = 0; i < _tabs.Length; i++)
            {
                bool on = i == (int)tab;
                if (i < _tabImages.Length && _tabImages[i] != null) _tabImages[i].sprite = on ? _tabActive : _tabIdle;
                if (i < _tabLabels.Length && _tabLabels[i] != null) _tabLabels[i].color = on ? Color.white : _idleLabel;
            }

            bool chips = tab == HonorTab.Achievements;
            if (_chipsRoot != null) _chipsRoot.SetActive(chips);
            if (_chipsHeight > 0f)
            {
                float shift = chips ? 0f : _chipsHeight;
                if (_body != null) _body.offsetMax = new Vector2(_body.offsetMax.x, -(_bodyTop - shift));
                if (_hint != null) _hint.rectTransform.anchoredPosition = new Vector2(_hint.rectTransform.anchoredPosition.x, -(_hintY - shift));
            }
            if (_claimBadge == null) return;
            if (claimable.HasValue && claimable.Value > 0) _claimBadge.ShowCount(claimable.Value);
            else _claimBadge.Hide();
        }

        public void SetCategory(HonorCategory category, bool[] visible)
        {
            for (int i = 0; i < _chips.Length; i++)
            {
                if (_chips[i] != null) _chips[i].gameObject.SetActive(visible == null || i >= visible.Length || visible[i]);
                if (i < _chipImages.Length && _chipImages[i] != null) _chipImages[i].sprite = i == (int)category ? _chipActive : _chipIdle;
            }
        }

        public void SetHint(string text) => Set(_hint, text);

        public void SetState(string text, bool spinner)
        {
            bool show = spinner || !string.IsNullOrEmpty(text);
            if (_stateRoot != null) _stateRoot.SetActive(show);
            if (_stateSpinner != null) _stateSpinner.SetActive(spinner);
            Set(_stateText, text);
        }

        public void ShowMessage(string text, bool success)
        {
            if (_messageRoot == null || string.IsNullOrEmpty(text)) return;
            _messageRoot.SetActive(true);
            Set(_messageText, text);
            if (_messageText != null) _messageText.color = success ? SocialText.Online : SocialText.Error;
            _messageUntil = Time.unscaledTime + 2.8f;
        }

        /// <summary>Draws the cards; unchanged cards are not touched. resetScroll = new tab / category.</summary>
        public void SetCards(IReadOnlyList<AchievementCardModel> cards, Func<string, string, string> localize, bool resetScroll)
        {
            if (_template == null || _content == null) return;
            while (_pool.Count < cards.Count)
            {
                AchievementCardView card = Instantiate(_template, _content);
                card.name = "Card_" + _pool.Count;
                card.ActionClicked += m => CardAction?.Invoke(m);
                card.PinClicked += m => CardPin?.Invoke(m);
                _pool.Add(card);
            }

            for (int i = 0; i < _pool.Count; i++)
            {
                bool used = i < cards.Count;
                if (used)
                {
                    if (!_pool[i].gameObject.activeSelf) _pool[i].gameObject.SetActive(true);
                    _pool[i].Bind(cards[i], localize);
                }
                else if (_pool[i].gameObject.activeSelf)
                {
                    _pool[i].gameObject.SetActive(false);
                }
            }

            if (resetScroll && _scroll != null)
            {
                _scroll.StopMovement();
                _scroll.verticalNormalizedPosition = 1f;
            }
        }

        private void Update()
        {
            if (_messageUntil < 0f || Time.unscaledTime < _messageUntil) return;
            _messageUntil = -1f;
            if (_messageRoot != null) _messageRoot.SetActive(false);
        }

        private void OnDisable()
        {
            _messageUntil = -1f;
            if (_messageRoot != null) _messageRoot.SetActive(false);
        }

        private static void Set(TMP_Text label, string value)
        {
            if (label != null) label.text = value ?? string.Empty;
        }
    }
}
