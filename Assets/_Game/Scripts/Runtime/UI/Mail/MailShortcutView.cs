using System;
using AlienDefense.UI.MainMenu;
using AlienDefense.UI.Shop;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Mail
{
    /// <summary>The Mail button on the Play screen: hologram envelope + red count badge, gentle bounce while something waits.</summary>
    public sealed class MailShortcutView : MonoBehaviour
    {
        [SerializeField] private Button _button;
        [SerializeField] private RectTransform _icon;
        [SerializeField] private NotificationBadgeView _badge;
        [SerializeField] private GameObject _offlineMark;

        public event Action Clicked;

        private bool _wired;
        private bool _attention;
        private float _phase;

        private void Awake() => Wire();

        private void Wire()
        {
            if (_wired || _button == null) return;
            _wired = true;
            _button.onClick.AddListener(() => Clicked?.Invoke());
        }

        public void SetState(int unread, int claimable, bool offline)
        {
            Wire();
            int count = Mathf.Max(unread, claimable);
            _attention = count > 0;
            if (_badge != null)
            {
                if (count > 0) _badge.ShowCount(count);
                else _badge.Hide();
            }

            if (_offlineMark != null) _offlineMark.SetActive(offline);
            if (!_attention && _icon != null) _icon.localScale = Vector3.one;
            if (!_attention && _badge != null) _badge.transform.localScale = Vector3.one;
        }

        private void Update()
        {
            if (!_attention || _icon == null) return;
            _phase += Time.unscaledDeltaTime;
            // a soft double bounce every 2.4 s, idle otherwise (cheap, no allocations)
            float t = _phase % 2.4f;
            float s = t < 0.5f ? 1f + 0.08f * Mathf.Sin(t / 0.5f * Mathf.PI * 2f) * (1f - t / 0.5f) : 1f;
            _icon.localScale = new Vector3(s, s, 1f);
            if (_badge != null)
            {
                // the badge pulses once just after the bounce (draws the eye to the count; no allocations)
                float b = t >= 0.45f && t < 0.95f ? 1f + 0.14f * Mathf.Sin((t - 0.45f) / 0.5f * Mathf.PI) : 1f;
                _badge.transform.localScale = new Vector3(b, b, 1f);
            }
        }
    }
}
