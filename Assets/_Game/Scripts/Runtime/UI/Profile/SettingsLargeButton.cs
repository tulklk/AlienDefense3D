using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Profile
{
    /// <summary>The wide cyan Settings button (Language / Account / Other / Contact Us; prefab
    /// Prefabs/UI/Profile/SettingsLargeButton). Optional red "!" badge, only when there is something real to act on.</summary>
    public sealed class SettingsLargeButton : MonoBehaviour
    {
        [SerializeField] private Button _button;
        [SerializeField] private TMP_Text _label;
        [SerializeField] private GameObject _badge;
        [SerializeField] private CanvasGroup _group;

        public event Action Clicked;

        public void Wire(Button button, TMP_Text label, GameObject badge, CanvasGroup group)
        {
            _button = button;
            _label = label;
            _badge = badge;
            _group = group;
        }

        private void Awake()
        {
            if (_button != null)
            {
                _button.onClick.AddListener(HandleClick);
            }
        }

        private void OnDestroy()
        {
            if (_button != null)
            {
                _button.onClick.RemoveListener(HandleClick);
            }
        }

        private void HandleClick()
        {
            Clicked?.Invoke();
        }

        public void SetLabel(string text)
        {
            if (_label != null)
            {
                _label.text = text;
            }
        }

        public void SetBadge(bool visible)
        {
            if (_badge != null)
            {
                _badge.SetActive(visible);
            }
        }

        /// <summary>Greyed out and not tappable (e.g. Contact Us before a support email is configured).</summary>
        public void SetAvailable(bool available)
        {
            if (_button != null)
            {
                _button.interactable = available;
            }

            if (_group != null)
            {
                _group.alpha = available ? 1f : 0.45f;
            }
        }
    }
}
