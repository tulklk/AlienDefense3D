using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.MainMenu
{
    /// <summary>One offer card of the Energy Refill panel: energy icon, the amount it adds ("+30"), a "Left today"
    /// / reason line and a button with an icon (gem, ad) and a label (price, "Free", "Confirm"). Dumb view: the
    /// presenter decides every text and whether it can be pressed.</summary>
    public sealed class EnergyRefillCardView : MonoBehaviour
    {
        [SerializeField] private Image _icon;
        [SerializeField] private TMP_Text _amount;
        [SerializeField] private TMP_Text _info;
        [SerializeField] private Button _button;
        [SerializeField] private Image _buttonImage;
        [SerializeField] private Image _buttonIcon;
        [SerializeField] private TMP_Text _buttonLabel;
        [SerializeField] private Sprite _enabledSprite;
        [SerializeField] private Sprite _disabledSprite;
        [SerializeField] private CanvasGroup _group;

        private Action _action;

        public bool Interactable => _button != null && _button.interactable && gameObject.activeInHierarchy;
        public string Amount => _amount != null ? _amount.text : string.Empty;
        public string Info => _info != null ? _info.text : string.Empty;
        public string ButtonLabel => _buttonLabel != null ? _buttonLabel.text : string.Empty;

        private void Awake()
        {
            if (_button != null) _button.onClick.AddListener(HandleClick);
        }

        public void Bind(Sprite icon, string amount, string info, Sprite buttonIcon, string buttonLabel, bool enabled, Action action)
        {
            _action = enabled ? action : null;
            if (_icon != null && icon != null) _icon.sprite = icon;
            if (_amount != null) _amount.text = amount;
            if (_info != null) _info.text = info;
            if (_buttonIcon != null)
            {
                _buttonIcon.sprite = buttonIcon;
                _buttonIcon.enabled = buttonIcon != null;
            }

            if (_buttonLabel != null) _buttonLabel.text = buttonLabel;
            if (_button != null) _button.interactable = enabled && action != null;
            if (_buttonImage != null)
            {
                Sprite s = enabled ? _enabledSprite : _disabledSprite;
                if (s != null) _buttonImage.sprite = s;
            }

            if (_group != null) _group.alpha = enabled ? 1f : 0.75f;
        }

        public void SetInfo(string info)
        {
            if (_info != null) _info.text = info;
        }

        /// <summary>Tests / automation: same as tapping the button.</summary>
        public void Press()
        {
            if (Interactable) HandleClick();
        }

        private void HandleClick() => _action?.Invoke();

        private void OnDestroy()
        {
            if (_button != null) _button.onClick.RemoveListener(HandleClick);
        }
    }
}
