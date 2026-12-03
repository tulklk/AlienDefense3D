using System;
using System.Collections.Generic;
using AlienDefense.UI.Social;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.LiveOps
{
    /// <summary>The Event Center screen (own overlay canvas, built by AlienDefense/LiveOps/5): header with announcement strip,
    /// featured banner, a scroll list of section headers (DAILY / WEEKLY / SPECIAL / UPCOMING) and pooled event cards, status line
    /// (loading / offline + RETRY / maintenance / update required). Pure view: the presenter decides what is shown.</summary>
    public sealed class EventCenterView : MonoBehaviour
    {
        [SerializeField] private GameObject _root;
        [SerializeField] private SocialFade _fade;
        [SerializeField] private Button _closeButton;
        [SerializeField] private Button _backdrop;
        [SerializeField] private TextMeshProUGUI _announcement;
        [SerializeField] private GameObject _announcementRoot;

        [Header("Featured")]
        [SerializeField] private GameObject _featuredRoot;
        [SerializeField] private Button _featuredButton;
        [SerializeField] private Image _featuredArt;
        [SerializeField] private Image _featuredAccent;
        [SerializeField] private TextMeshProUGUI _featuredTitle;
        [SerializeField] private TextMeshProUGUI _featuredSubtitle;
        [SerializeField] private TextMeshProUGUI _featuredCountdown;

        [Header("List")]
        [SerializeField] private ScrollRect _scroll;
        [SerializeField] private RectTransform _content;
        [SerializeField] private EventCardView _cardTemplate;
        [SerializeField] private TextMeshProUGUI _sectionTemplate;

        [Header("Status")]
        [SerializeField] private GameObject _statusRoot;
        [SerializeField] private TextMeshProUGUI _statusText;
        [SerializeField] private Button _retryButton;
        [SerializeField] private GameObject _spinner;

        private readonly List<EventCardView> _cards = new List<EventCardView>(12);
        private readonly List<TextMeshProUGUI> _sections = new List<TextMeshProUGUI>(4);
        private int _cardsUsed;
        private int _sectionsUsed;
        private int _order;

        public event Action CloseClicked;
        public event Action RetryClicked;
        public event Action FeaturedClicked;
        public event Action<string> CardClicked;

        public bool IsOpen => _root != null && _root.activeSelf;

        private void Awake()
        {
            if (_closeButton != null) _closeButton.onClick.AddListener(() => CloseClicked?.Invoke());
            if (_backdrop != null) _backdrop.onClick.AddListener(() => CloseClicked?.Invoke());
            if (_retryButton != null) _retryButton.onClick.AddListener(() => RetryClicked?.Invoke());
            if (_featuredButton != null) _featuredButton.onClick.AddListener(() => FeaturedClicked?.Invoke());
            if (_cardTemplate != null) _cardTemplate.gameObject.SetActive(false);
            if (_sectionTemplate != null) _sectionTemplate.gameObject.SetActive(false);
        }

        public void SetOpen(bool open)
        {
            if (_root == null) return;
            _root.SetActive(open);
            if (open)
            {
                _fade?.Play();
                if (_scroll != null) _scroll.verticalNormalizedPosition = 1f;
            }
        }

        public void SetAnnouncement(string text)
        {
            if (_announcementRoot != null) _announcementRoot.SetActive(!string.IsNullOrEmpty(text));
            if (_announcement != null)
            {
                _announcement.richText = false;
                _announcement.text = text ?? string.Empty;
            }
        }

        public void SetStatus(string text, bool busy, bool retry)
        {
            if (_statusRoot != null) _statusRoot.SetActive(!string.IsNullOrEmpty(text) || busy);
            if (_statusText != null) _statusText.text = text ?? string.Empty;
            if (_spinner != null) _spinner.SetActive(busy);
            if (_retryButton != null) _retryButton.gameObject.SetActive(retry);
        }

        public void SetFeatured(bool visible, string title, string subtitle, string countdown, Sprite art, Color accent)
        {
            if (_featuredRoot != null) _featuredRoot.SetActive(visible);
            if (!visible) return;
            if (_featuredTitle != null)
            {
                _featuredTitle.richText = false;
                _featuredTitle.text = title;
            }

            if (_featuredSubtitle != null) _featuredSubtitle.text = subtitle;
            if (_featuredCountdown != null) _featuredCountdown.text = countdown;
            if (_featuredArt != null && art != null)
            {
                _featuredArt.sprite = art;
                _featuredArt.preserveAspect = true;
            }

            if (_featuredAccent != null) _featuredAccent.color = accent;
        }

        public void SetFeaturedCountdown(string countdown)
        {
            if (_featuredCountdown != null) _featuredCountdown.text = countdown;
        }

        public void BeginList()
        {
            _cardsUsed = 0;
            _sectionsUsed = 0;
            _order = 0;
        }

        public void AddSection(string title)
        {
            if (_sectionTemplate == null || _content == null) return;
            if (_sectionsUsed >= _sections.Count) _sections.Add(Instantiate(_sectionTemplate, _content));
            TextMeshProUGUI s = _sections[_sectionsUsed++];
            s.text = title;
            s.gameObject.SetActive(true);
            s.transform.SetSiblingIndex(_order++);
        }

        public EventCardView AddCard()
        {
            if (_cardTemplate == null || _content == null) return null;
            if (_cardsUsed >= _cards.Count)
            {
                EventCardView card = Instantiate(_cardTemplate, _content);
                card.Clicked += c => CardClicked?.Invoke(c.InstanceId);
                _cards.Add(card);
            }

            EventCardView v = _cards[_cardsUsed++];
            v.gameObject.SetActive(true);
            v.transform.SetSiblingIndex(_order++);
            return v;
        }

        public void EndList()
        {
            for (int i = _cardsUsed; i < _cards.Count; i++) _cards[i].gameObject.SetActive(false);
            for (int i = _sectionsUsed; i < _sections.Count; i++) _sections[i].gameObject.SetActive(false);
        }

        public IReadOnlyList<EventCardView> ActiveCards => _cards.GetRange(0, _cardsUsed);
    }
}
