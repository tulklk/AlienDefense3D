using System;
using AlienDefense.UI.MainMenu;
using AlienDefense.UI.Shop;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Mail
{
    /// <summary>One inbox card: category icon in a coloured frame, subject / preview / date, and on the right the gift,
    /// unread dot, claimed check or expired tag. Display only.</summary>
    public sealed class MailCardView : MonoBehaviour
    {
        [SerializeField] private Button _button;
        [SerializeField] private CanvasGroup _group;
        [SerializeField] private Image _frame;
        [SerializeField] private Image _glow;
        [SerializeField] private Image _iconFrame;
        [SerializeField] private Image _icon;
        [SerializeField] private TMP_Text _subject;
        [SerializeField] private TMP_Text _preview;
        [SerializeField] private TMP_Text _date;
        [SerializeField] private GameObject _gift;
        [SerializeField] private GameObject _unreadDot;
        [SerializeField] private GameObject _claimedCheck;
        [SerializeField] private GameObject _expiredTag;
        [SerializeField] private GameObject _pendingTag;
        [SerializeField] private GameObject _pinnedTag;
        [SerializeField, Tooltip("V3.1: thin category-colour bar; when set, the icon holder stays uniform.")] private Image _accent;

        public Button Button => _button;
        public CanvasGroup Group => _group;
        public GameObject ClaimedCheck => _claimedCheck;
        public GameObject ExpiredTag => _expiredTag;
        public GameObject PendingTag => _pendingTag;
        public string MailId { get; set; }

        public void Bind(string subject, string preview, string date, Sprite icon, Color frame, bool unread, bool gift,
            bool claimed, bool expired, bool pending, bool pinned)
        {
            Set(_subject, subject);
            Set(_preview, preview);
            Set(_date, date);
            if (_icon != null)
            {
                _icon.sprite = icon;
                _icon.enabled = icon != null;
            }

            if (_accent != null)
            {
                _accent.color = frame;
                if (_iconFrame != null) _iconFrame.color = Color.white; // uniform holders (V3.1)
            }
            else if (_iconFrame != null) _iconFrame.color = frame;
            // read vs unread: card fill, glow and the red dot change; the text keeps full contrast (UI V2)
            if (_frame != null) _frame.color = unread ? Color.white : new Color(0.8f, 0.87f, 0.97f, 1f);
            if (_glow != null) _glow.enabled = unread;
            if (_group != null) _group.alpha = expired && !claimed ? 0.9f : 1f;
            Show(_unreadDot, unread);
            Show(_gift, gift && !claimed && !expired && !pending);
            Show(_claimedCheck, claimed);
            Show(_expiredTag, expired && !claimed);
            Show(_pendingTag, pending);
            Show(_pinnedTag, pinned);
        }

        private static void Set(TMP_Text t, string s)
        {
            if (t != null) t.text = s ?? string.Empty;
        }

        private static void Show(GameObject go, bool on)
        {
            if (go != null && go.activeSelf != on) go.SetActive(on);
        }
    }
}
