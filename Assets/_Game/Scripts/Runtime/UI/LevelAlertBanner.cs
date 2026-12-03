using TMPro;
using UnityEngine;

namespace AlienDefense.UI
{
    /// <summary>A short centred banner for level events ("ABYSSAL NEXUS", "MULTIPLE LANES UNDER ATTACK!", "CURRENT
    /// SURGE - LANE B"). One message at a time: a new one replaces the current one only if its priority is at least as
    /// high (or the current one is fading). Fades with scaled time, so Pause freezes it. No raycasts - never blocks the
    /// joystick or the HUD buttons. Sits under the HUD canvas's WarningLayer, below "Base under attack!".</summary>
    public sealed class LevelAlertBanner : MonoBehaviour
    {
        [SerializeField]
        private CanvasGroup _group;

        [SerializeField]
        private TMP_Text _title;

        [SerializeField]
        private TMP_Text _subtitle;

        [SerializeField, Min(0.05f)]
        private float _fadeIn = 0.25f;

        [SerializeField, Min(0.05f)]
        private float _fadeOut = 0.45f;

        private float _remaining;
        private int _priority = int.MinValue;
        private float _alpha;
        private float _pulse;

        public bool IsShowing => _remaining > 0f;

        private void Awake()
        {
            if (_group != null)
            {
                _group.alpha = 0f;
                _group.blocksRaycasts = false;
                _group.interactable = false;
            }
        }

        /// <summary>Shows the message for <paramref name="seconds"/> (game time). Returns false when a more important
        /// message is still on screen.</summary>
        public bool Show(string title, string subtitle, Color color, float seconds, int priority = 0)
        {
            if (_remaining > _fadeOut && priority < _priority)
            {
                return false;
            }

            _priority = priority;
            _remaining = Mathf.Max(0.5f, seconds);
            _pulse = 0f;
            if (_title != null)
            {
                _title.text = title;
                _title.color = color;
            }

            if (_subtitle != null)
            {
                _subtitle.text = subtitle ?? string.Empty;
                _subtitle.gameObject.SetActive(!string.IsNullOrEmpty(subtitle));
            }

            gameObject.SetActive(true);
            return true;
        }

        private void Update()
        {
            if (_group == null)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (_remaining > 0f)
            {
                _remaining -= dt;
                _alpha = Mathf.MoveTowards(_alpha, _remaining > _fadeOut ? 1f : 0f, dt / (_remaining > _fadeOut ? _fadeIn : _fadeOut));
            }
            else
            {
                _alpha = Mathf.MoveTowards(_alpha, 0f, dt / _fadeOut);
                if (_alpha <= 0f)
                {
                    _priority = int.MinValue;
                }
            }

            _group.alpha = _alpha;
            _pulse += dt;
            float scale = 1f + 0.03f * Mathf.Sin(_pulse * 7f) * _alpha;
            transform.localScale = new Vector3(scale, scale, 1f);
        }
    }
}
