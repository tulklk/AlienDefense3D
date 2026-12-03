using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Social
{
    /// <summary>One commander row (prefab SocialRow): avatar with presence dot, name + #tag, level, combat power, status line
    /// and up to two action buttons plus a "more" button. Pooled by SocialRecycledList; dumb - raises commands only.</summary>
    public sealed class SocialRowView : MonoBehaviour
    {
        [SerializeField] private Button _rowButton;
        [SerializeField] private CanvasGroup _group;
        [SerializeField] private Image _avatar;
        [SerializeField] private Image _frame;
        [SerializeField] private GameObject _presenceRoot;
        [SerializeField] private Image _presenceDot;
        [SerializeField] private TMP_Text _name;
        [SerializeField] private TMP_Text _tag;
        [SerializeField] private TMP_Text _level;
        [SerializeField] private GameObject _powerRoot;
        [SerializeField] private TMP_Text _power;
        [SerializeField] private TMP_Text _status;
        [SerializeField] private Button _primary;
        [SerializeField] private Image _primaryImage;
        [SerializeField] private TMP_Text _primaryLabel;
        [SerializeField] private GameObject _primarySpinner;
        [SerializeField] private Button _secondary;
        [SerializeField] private Image _secondaryImage;
        [SerializeField] private TMP_Text _secondaryLabel;
        [SerializeField] private Button _menu;

        [Header("Premium V2 (optional)")]
        [Tooltip("One gold line \"Lv. 35 · Power 15.2K\"; when set, the separate level / power texts are hidden.")]
        [SerializeField] private TMP_Text _statLine;
        [Tooltip("Official Energy icon + amount (gift rows).")]
        [SerializeField] private GameObject _rewardRoot;
        [SerializeField] private TMP_Text _rewardText;

        [Header("Button sprites")]
        [SerializeField] private Sprite _green;
        [SerializeField] private Sprite _blue;
        [SerializeField] private Sprite _red;
        [SerializeField] private Sprite _gray;
        [SerializeField] private Sprite _purple;

        private SocialRowModel _model;
        private float _appear = -1f;

        public event Action<SocialRowView, SocialRowCommand> Commanded;

        public int Index { get; set; } = -1;
        public SocialRowModel Model => _model;

        private void Awake()
        {
            if (_rowButton != null) _rowButton.onClick.AddListener(() => Commanded?.Invoke(this, SocialRowCommand.OpenProfile));
            if (_primary != null) _primary.onClick.AddListener(() => Commanded?.Invoke(this, SocialRowCommand.Primary));
            if (_secondary != null) _secondary.onClick.AddListener(() => Commanded?.Invoke(this, SocialRowCommand.Secondary));
            if (_menu != null) _menu.onClick.AddListener(() => Commanded?.Invoke(this, SocialRowCommand.Menu));
        }

        /// <summary>Draws the model; nothing happens when it equals what is already shown.</summary>
        public void Bind(SocialRowModel m, Sprite avatar, SocialText text, Sprite frame = null)
        {
            if (m.Equals(_model) && gameObject.activeSelf) return;
            _model = m;
            if (_avatar != null) _avatar.sprite = avatar;
            if (_frame != null)
            {
                _frame.sprite = frame;
                _frame.enabled = frame != null;
            }

            if (_presenceRoot != null) _presenceRoot.SetActive(m.ShowPresence);
            if (_presenceDot != null) _presenceDot.color = SocialText.PresenceColor(m.Presence);

            Set(_name, m.Name);
            Set(_tag, string.IsNullOrEmpty(m.Tag) ? string.Empty : "#" + m.Tag);
            if (_statLine != null)
            {
                string stats = StatLine(m.Level, m.Power, text);
                _statLine.gameObject.SetActive(stats.Length > 0);
                Set(_statLine, stats);
                if (_level != null) _level.gameObject.SetActive(false);
                if (_powerRoot != null) _powerRoot.SetActive(false);
            }
            else
            {
                Set(_level, m.Level);
                if (_powerRoot != null) _powerRoot.SetActive(!string.IsNullOrEmpty(m.Power));
                Set(_power, m.Power);
            }

            if (_rewardRoot != null) _rewardRoot.SetActive(m.Reward > 0);
            if (m.Reward > 0) Set(_rewardText, "+" + m.Reward);
            Set(_status, m.Status);
            if (_status != null) _status.color = m.ShowPresence ? SocialText.PresenceColor(m.Presence) : SocialText.Muted;
            Button(_primary, _primaryImage, _primaryLabel, m.Primary, m.Busy, m.Locked, text);
            Button(_secondary, _secondaryImage, _secondaryLabel, m.Secondary, m.Busy, m.Locked, text);
            if (_primarySpinner != null) _primarySpinner.SetActive(m.Busy && m.Primary != SocialRowButton.None);
            if (_primaryLabel != null) _primaryLabel.enabled = !m.Busy;
            if (_menu != null)
            {
                _menu.gameObject.SetActive(m.HasMenu);
                _menu.interactable = !m.Busy && !m.Locked;
            }
        }

        /// <summary>"Lv. 35 · Power 15.2K" (either part may be missing).</summary>
        public static string StatLine(string level, string power, SocialText text)
        {
            bool l = !string.IsNullOrEmpty(level), p = !string.IsNullOrEmpty(power);
            string pw = p ? (text != null ? text.F("social.row.power", "Power {0}", power) : "Power " + power) : string.Empty;
            return l && p ? level + "  ·  " + pw : l ? level : pw;
        }

        /// <summary>Short fade / slide for a person who just entered the list (never when recycled by scrolling).</summary>
        public void PlayAppear()
        {
            _appear = 0f;
            if (_group != null) _group.alpha = 0f;
        }

        public void StopAppear()
        {
            _appear = -1f;
            if (_group != null) _group.alpha = 1f;
        }

        private void Update()
        {
            if (_appear < 0f) return;
            _appear = Mathf.Min(1f, _appear + Time.unscaledDeltaTime / 0.18f);
            if (_group != null) _group.alpha = 1f - (1f - _appear) * (1f - _appear);
            if (_appear >= 1f) StopAppear();
        }

        private void OnDisable() => StopAppear();

        private void Button(Button b, Image image, TMP_Text label, SocialRowButton kind, bool busy, bool locked, SocialText text)
        {
            if (b == null) return;
            b.gameObject.SetActive(kind != SocialRowButton.None);
            if (kind == SocialRowButton.None) return;
            bool enabled = kind != SocialRowButton.RequestSent && kind != SocialRowButton.Friends && kind != SocialRowButton.Unavailable && kind != SocialRowButton.GiftSent && kind != SocialRowButton.LimitReached;
            b.interactable = enabled && !busy && (!locked || kind == SocialRowButton.Profile);
            if (image != null) image.sprite = SpriteFor(kind);
            Set(label, Label(kind, text));
        }

        private Sprite SpriteFor(SocialRowButton kind)
        {
            switch (kind)
            {
                case SocialRowButton.AddFriend:
                case SocialRowButton.Claim:
                case SocialRowButton.Accept: return _green;
                case SocialRowButton.SendGift: return _blue;
                case SocialRowButton.Unblock: return _blue; // easy to spot; unblocking is harmless
                case SocialRowButton.Decline: return _gray; // neutral: declining is not destructive
                case SocialRowButton.Profile: return _blue;
                case SocialRowButton.Friends: return _purple;
                default: return _gray;
            }
        }

        private static string Label(SocialRowButton kind, SocialText t)
        {
            switch (kind)
            {
                case SocialRowButton.Profile: return t.T("social.btn.profile", "PROFILE");
                case SocialRowButton.AddFriend: return t.T("social.btn.add", "ADD FRIEND");
                case SocialRowButton.RequestSent: return t.T("social.btn.sent", "REQUEST SENT");
                case SocialRowButton.Accept: return t.T("social.btn.accept", "ACCEPT");
                case SocialRowButton.Decline: return t.T("social.btn.decline", "DECLINE");
                case SocialRowButton.Cancel: return t.T("social.btn.cancel", "CANCEL");
                case SocialRowButton.Friends: return t.T("social.btn.friends", "FRIENDS");
                case SocialRowButton.Unblock: return t.T("social.btn.unblock", "UNBLOCK");
                case SocialRowButton.SendGift: return t.T("social.gift.btn.send", "SEND");
                case SocialRowButton.GiftSent: return t.T("social.gift.btn.sent", "SENT");
                case SocialRowButton.Claim: return t.T("social.gift.btn.claim", "CLAIM");
                case SocialRowButton.LimitReached: return t.T("social.gift.btn.limit", "LIMIT");
                default: return t.T("social.btn.unavailable", "UNAVAILABLE");
            }
        }

        private static void Set(TMP_Text label, string value)
        {
            if (label != null) label.text = value ?? string.Empty;
        }
    }
}
