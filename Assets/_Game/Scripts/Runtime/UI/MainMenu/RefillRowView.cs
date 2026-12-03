using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.MainMenu
{
    /// <summary>One row of a refill popup: icon, title, one-line description, an action button ("Go to", "View
    /// Packs") and an optional tag ("COMING SOON", "DEV CONCEPT"). A disabled row is dimmed and its button does
    /// nothing. Dumb view.</summary>
    public sealed class RefillRowView : MonoBehaviour
    {
        [SerializeField] private Image _icon;
        [SerializeField] private TMP_Text _title;
        [SerializeField] private TMP_Text _description;
        [SerializeField] private Button _button;
        [SerializeField] private TMP_Text _buttonLabel;
        [SerializeField] private Image _buttonImage;
        [SerializeField] private Sprite _buttonEnabledSprite;
        [SerializeField] private Sprite _buttonDisabledSprite;
        [SerializeField] private GameObject _tag;
        [SerializeField] private TMP_Text _tagText;
        [SerializeField] private CanvasGroup _group;

        private Action _action;

        private void Awake()
        {
            if (_button != null) _button.onClick.AddListener(HandleClick);
        }

        public void Bind(Sprite icon, string title, string description, string buttonLabel, bool enabled, string tag, Action action)
        {
            _action = enabled ? action : null;
            if (_icon != null)
            {
                _icon.sprite = icon;
                _icon.enabled = icon != null;
            }

            if (_title != null) _title.text = title;
            if (_description != null) _description.text = description;
            bool hasButton = !string.IsNullOrEmpty(buttonLabel);
            if (_button != null)
            {
                _button.gameObject.SetActive(hasButton);
                _button.interactable = enabled && action != null;
            }

            if (_buttonLabel != null) _buttonLabel.text = buttonLabel;
            if (_buttonImage != null)
            {
                Sprite s = enabled ? _buttonEnabledSprite : _buttonDisabledSprite;
                if (s != null) _buttonImage.sprite = s;
            }

            bool showTag = !string.IsNullOrEmpty(tag);
            if (_tag != null) _tag.SetActive(showTag);
            if (_tagText != null && showTag) _tagText.text = tag;
            if (_group != null) _group.alpha = enabled ? 1f : 0.62f;
        }

        public void SetDescription(string description)
        {
            if (_description != null) _description.text = description;
        }

        public bool Interactable => _button != null && _button.interactable && _button.gameObject.activeSelf;
        public string Title => _title != null ? _title.text : string.Empty;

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
