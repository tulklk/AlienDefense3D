using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Missions
{
    /// <summary>Galactic banner ("MISSION COMPLETE!", "ACHIEVEMENT UNLOCKED!", "NEW PERSONAL BEST!"...): slides down
    /// under the top HUD, holds, slides back. One reused instance fed by a NotificationQueue (priority, per-session
    /// de-duplication, cap). Tapping it raises Clicked with the kind shown. Unscaled time; idle when empty.</summary>
    public sealed class MissionToastView : MonoBehaviour
    {
        [SerializeField] private RectTransform _panel;
        [SerializeField] private CanvasGroup _group;
        [SerializeField] private TMP_Text _headline;
        [SerializeField] private TMP_Text _title;
        [SerializeField] private Image _icon;
        [SerializeField] private Image _accent;
        [SerializeField] private Button _button;
        [SerializeField, Min(0.5f)] private float _holdSeconds = 2.2f;
        [SerializeField, Min(1)] private int _maxQueued = 4;

        private NotificationQueue _queue;
        private float _t = -1f;
        private Vector2 _shownPos;
        private bool _hasShownPos;
        private NotificationKind _currentKind;

        public event Action<NotificationKind> Clicked;

        private NotificationQueue Queue => _queue ??= new NotificationQueue(_maxQueued);

        private void Awake()
        {
            if (_button != null) _button.onClick.AddListener(() => Clicked?.Invoke(_currentKind));
            CacheShownPos();
            if (_group != null) _group.alpha = 0f;
        }

        private void CacheShownPos()
        {
            if (_hasShownPos || _panel == null) return;
            _shownPos = _panel.anchoredPosition;
            _hasShownPos = true;
        }

        /// <summary>Backward-compatible entry (mission completed).</summary>
        public void Enqueue(string headline, string title, Sprite icon)
        {
            Enqueue(new GalacticNotification(NotificationKind.MissionCompleted, null, headline, title, icon,
                NotificationQueue.DefaultPriority(NotificationKind.MissionCompleted)));
        }

        public bool Enqueue(GalacticNotification n)
        {
            if (!Queue.Enqueue(n)) return false;
            gameObject.SetActive(true);
            if (_t < 0f) Next();
            return true;
        }

        /// <summary>Drops everything queued and hides (the player opened the Missions screen anyway).</summary>
        public void ClearAll()
        {
            Queue.Clear();
            _t = -1f;
            if (_group != null) _group.alpha = 0f;
            gameObject.SetActive(false);
        }

        private void Next()
        {
            if (!Queue.TryDequeue(out GalacticNotification n))
            {
                _t = -1f;
                if (_group != null) _group.alpha = 0f;
                gameObject.SetActive(false);
                return;
            }

            CacheShownPos();
            _currentKind = n.Kind;
            if (_headline != null) _headline.text = n.Headline;
            if (_title != null) _title.text = n.Text;
            if (_icon != null)
            {
                _icon.sprite = n.Icon;
                _icon.enabled = n.Icon != null;
            }

            if (_accent != null) _accent.color = AccentFor(n.Kind);
            _t = 0f;
        }

        private static Color AccentFor(NotificationKind kind)
        {
            switch (kind)
            {
                case NotificationKind.AchievementUnlocked:
                case NotificationKind.ChapterMastered:
                    return new Color(1f, 0.83f, 0.36f, 1f);
                case NotificationKind.NewPersonalBest:
                    return new Color(0.67f, 0.4f, 1f, 1f);
                case NotificationKind.Social:
                    return new Color(0.19f, 0.86f, 1f, 1f);
                default:
                    return new Color(0.22f, 0.95f, 0.32f, 1f);
            }
        }

        private void Update()
        {
            if (_t < 0f || _panel == null) return;
            _t += Time.unscaledDeltaTime;
            const float inTime = 0.32f, outTime = 0.28f;
            float total = inTime + _holdSeconds + outTime;
            float k;
            if (_t < inTime) k = 1f - Mathf.Pow(1f - _t / inTime, 3f);
            else if (_t < inTime + _holdSeconds) k = 1f;
            else k = 1f - Mathf.Clamp01((_t - inTime - _holdSeconds) / outTime);
            _panel.anchoredPosition = _shownPos + new Vector2(0f, Mathf.Lerp(220f, 0f, k));
            if (_group != null) _group.alpha = k;
            if (_t >= total) Next();
        }
    }
}
