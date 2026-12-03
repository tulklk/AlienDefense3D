using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI
{
    /// <summary>Compact victory-panel notification: "3 GALACTIC OBJECTIVES COMPLETED!", a second line (new honor /
    /// new personal best / first mission names) and a MISSIONS button. Slides in after the reward reveal so it never
    /// competes with it, never covers Next, and is hidden when nothing qualified. Display only.</summary>
    public sealed class VictoryMissionStripView : MonoBehaviour
    {
        [SerializeField] private RectTransform _panel;
        [SerializeField] private CanvasGroup _group;
        [SerializeField] private TMP_Text _headline;
        [SerializeField] private TMP_Text _detail;
        [SerializeField] private Button _missionsButton;
        [SerializeField] private TMP_Text _missionsLabel;
        [SerializeField] private Image _glow;
        [SerializeField, Min(0f)] private float _delay = 1.6f;

        private float _t = -1f;
        private Vector2 _restPos;
        private bool _cached;

        public event Action MissionsClicked;

        private void Awake()
        {
            if (_missionsButton != null) _missionsButton.onClick.AddListener(() => MissionsClicked?.Invoke());
        }

        public void Show(string headline, string detail, string buttonLabel)
        {
            if (!_cached && _panel != null)
            {
                _restPos = _panel.anchoredPosition;
                _cached = true;
            }

            gameObject.SetActive(true);
            if (_headline != null) _headline.text = headline;
            if (_detail != null)
            {
                _detail.gameObject.SetActive(!string.IsNullOrEmpty(detail));
                _detail.text = detail;
            }

            if (_missionsLabel != null && !string.IsNullOrEmpty(buttonLabel)) _missionsLabel.text = buttonLabel;
            if (_missionsButton != null) _missionsButton.interactable = true;
            _t = 0f;
            Apply(0f);
        }

        public void Hide()
        {
            _t = -1f;
            gameObject.SetActive(false);
        }

        private void Update()
        {
            if (_t < 0f) return;
            _t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01((_t - _delay) / 0.35f);
            Apply(1f - Mathf.Pow(1f - k, 3f));
            if (_glow != null)
            {
                Color c = _glow.color;
                c.a = k * (0.35f + 0.25f * Mathf.Sin(_t * 3.5f));
                _glow.color = c;
            }
        }

        private void Apply(float e)
        {
            if (_panel != null) _panel.anchoredPosition = _restPos + new Vector2(0f, Mathf.Lerp(-60f, 0f, e));
            if (_group != null) _group.alpha = e;
        }
    }
}
