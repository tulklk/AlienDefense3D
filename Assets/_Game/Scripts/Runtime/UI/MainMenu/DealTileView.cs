using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.MainMenu
{
    /// <summary>One tile of the Deals hub: art, title, a live info line, optional countdown, red "something to do"
    /// dot and a go button. A tile without a backing system shows the locked "Coming soon" state (no button, no
    /// timer, no price).</summary>
    public sealed class DealTileView : MonoBehaviour
    {
        [SerializeField]
        private Button _button;

        [SerializeField]
        private TMP_Text _buttonLabel;

        [SerializeField]
        private TMP_Text _title;

        [SerializeField]
        private TMP_Text _info;

        [SerializeField]
        private GameObject _timerGroup;

        [SerializeField]
        private TMP_Text _timerText;

        [SerializeField]
        private GameObject _dot;

        [SerializeField]
        private GameObject _lockedOverlay;

        [SerializeField]
        private CanvasGroup _artGroup;

        public event Action Clicked;

        private void Awake()
        {
            if (_button != null)
            {
                _button.onClick.AddListener(() => Clicked?.Invoke());
            }
        }

        public void SetContent(string title, string info, string buttonLabel)
        {
            if (_title != null) _title.text = title;
            if (_info != null) _info.text = info;
            if (_buttonLabel != null) _buttonLabel.text = buttonLabel;
        }

        public void SetTimer(string text)
        {
            bool on = !string.IsNullOrEmpty(text);
            if (_timerGroup != null) _timerGroup.SetActive(on);
            if (on && _timerText != null) _timerText.text = text;
        }

        public void SetAttention(bool on)
        {
            if (_dot != null) _dot.SetActive(on);
        }

        /// <summary>Locked tiles have no action at all.</summary>
        public void SetLocked(bool locked)
        {
            if (_lockedOverlay != null) _lockedOverlay.SetActive(locked);
            if (_button != null) _button.gameObject.SetActive(!locked);
            if (_artGroup != null) _artGroup.alpha = locked ? 0.45f : 1f;
            if (locked)
            {
                SetTimer(null);
                SetAttention(false);
            }
        }
    }
}
