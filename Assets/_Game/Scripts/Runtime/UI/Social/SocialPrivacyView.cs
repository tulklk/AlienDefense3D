using System;
using AlienDefense.Online.Social;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Social
{
    /// <summary>SOCIAL PRIVACY popup (prefab SocialPrivacyPanel): three ON / OFF settings, a three-way profile visibility, the
    /// public name line and a save status. Dumb view.</summary>
    public sealed class SocialPrivacyView : MonoBehaviour
    {
        public enum Toggle
        {
            Requests,
            Searchable,
            ShowOnline
        }

        [SerializeField] private SocialFade _fade;
        [SerializeField] private Button _close;
        [SerializeField] private Button _backdrop;
        [SerializeField] private Button[] _toggles = Array.Empty<Button>();
        [SerializeField] private Image[] _toggleImages = Array.Empty<Image>();
        [SerializeField] private TMP_Text[] _toggleLabels = Array.Empty<TMP_Text>();
        [SerializeField] private Button[] _visibility = Array.Empty<Button>();
        [SerializeField] private Image[] _visibilityImages = Array.Empty<Image>();
        [SerializeField] private CanvasGroup _controls;
        [SerializeField] private TMP_Text _publicName;
        [SerializeField] private Button _editName;
        [SerializeField] private GameObject _spinner;
        [SerializeField] private TMP_Text _status;
        [SerializeField] private Button _retry;
        [SerializeField] private Sprite _on;
        [SerializeField] private Sprite _off;
        [SerializeField] private Sprite _selected;
        [SerializeField] private Sprite _idle;

        public event Action CloseClicked;
        public event Action<Toggle> ToggleClicked;
        public event Action<ProfileVisibility> VisibilityClicked;
        public event Action EditNameClicked;
        public event Action RetryClicked;

        public bool IsOpen => gameObject.activeSelf;

        private void Awake()
        {
            if (_close != null) _close.onClick.AddListener(() => CloseClicked?.Invoke());
            if (_backdrop != null) _backdrop.onClick.AddListener(() => CloseClicked?.Invoke());
            if (_editName != null) _editName.onClick.AddListener(() => EditNameClicked?.Invoke());
            if (_retry != null) _retry.onClick.AddListener(() => RetryClicked?.Invoke());
            for (int i = 0; i < _toggles.Length; i++)
            {
                var t = (Toggle)i;
                if (_toggles[i] != null) _toggles[i].onClick.AddListener(() => ToggleClicked?.Invoke(t));
            }

            for (int i = 0; i < _visibility.Length; i++)
            {
                var v = (ProfileVisibility)i;
                if (_visibility[i] != null) _visibility[i].onClick.AddListener(() => VisibilityClicked?.Invoke(v));
            }
        }

        public void Show()
        {
            gameObject.SetActive(true);
            if (_fade != null) _fade.Play();
        }

        public void Hide() => gameObject.SetActive(false);

        public void SetReducedMotion(bool reduced)
        {
            if (_fade != null) _fade.ReducedMotion = reduced;
        }

        public void SetValues(SocialPrivacy p, string on, string off)
        {
            SetToggle(0, p != null && p.Requests == RequestPolicy.Everyone, on, off);
            SetToggle(1, p != null && p.Searchable, on, off);
            SetToggle(2, p != null && p.ShowOnline, on, off);
            for (int i = 0; i < _visibilityImages.Length; i++)
            {
                if (_visibilityImages[i] != null) _visibilityImages[i].sprite = p != null && (int)p.Visibility == i ? _selected : _idle;
            }
        }

        public void SetInteractable(bool interactable)
        {
            if (_controls == null) return;
            _controls.interactable = interactable;
            _controls.alpha = interactable ? 1f : 0.6f;
        }

        public void SetPublicName(string text)
        {
            if (_publicName != null) _publicName.text = text;
        }

        public void SetStatus(string text, Color color, bool spinner, bool retry)
        {
            if (_status != null)
            {
                _status.text = text ?? string.Empty;
                _status.color = color;
            }

            if (_spinner != null) _spinner.SetActive(spinner);
            if (_retry != null) _retry.gameObject.SetActive(retry);
        }

        private void SetToggle(int i, bool value, string on, string off)
        {
            if (i < _toggleImages.Length && _toggleImages[i] != null) _toggleImages[i].sprite = value ? _on : _off;
            if (i < _toggleLabels.Length && _toggleLabels[i] != null) _toggleLabels[i].text = value ? on : off;
        }
    }
}
