using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Profile
{
    /// <summary>Small reusable popup of the Profile/Settings screen (Language picker, Account, Other): a title, an
    /// optional body line and up to three option buttons, plus Close. Options are rebound on every Show, so one popup
    /// serves every settings sub-page.</summary>
    public sealed class ProfileInfoPopupView : MonoBehaviour
    {
        [SerializeField] private GameObject _root;
        [SerializeField] private RectTransform _panel;
        [SerializeField] private TMP_Text _title;
        [SerializeField] private TMP_Text _body;
        [SerializeField] private Button[] _options = Array.Empty<Button>();
        [SerializeField] private TMP_Text[] _optionLabels = Array.Empty<TMP_Text>();
        [SerializeField] private Image[] _optionBackgrounds = Array.Empty<Image>();
        [SerializeField] private Button _closeButton;
        [SerializeField] private Button _backdropButton;
        [SerializeField] private Color _selectedColor = new Color(1f, 0.72f, 0.18f);
        [SerializeField] private Color _normalColor = Color.white;

        // One slot per serialized option button (the builder wires 4: Graphics, Frame rate, Camera shake, Reduced
        // motion). Sized from _options, never a fixed count - a fixed 3 crashed Settings > Other once a 4th was added.
        private Action[] _actions = Array.Empty<Action>();
        private Tween _pop;

        public bool IsOpen => _root != null && _root.activeSelf;

        public void Wire(GameObject root, RectTransform panel, TMP_Text title, TMP_Text body, Button[] options,
            TMP_Text[] optionLabels, Image[] optionBackgrounds, Button close, Button backdrop)
        {
            _root = root;
            _panel = panel;
            _title = title;
            _body = body;
            _options = options;
            _optionLabels = optionLabels;
            _optionBackgrounds = optionBackgrounds;
            _closeButton = close;
            _backdropButton = backdrop;
        }

        private void Awake()
        {
            // No (re)allocation here: this view sits on an inactive object, so Awake runs on the FIRST Show - after
            // Show already stored the actions. Show sizes the array; listeners read the field when clicked.
            for (int i = 0; i < _options.Length; i++)
            {
                int index = i;
                if (_options[i] != null)
                {
                    _options[i].onClick.AddListener(() => { if (index < _actions.Length) _actions[index]?.Invoke(); });
                }
            }

            _closeButton?.onClick.AddListener(Hide);
            _backdropButton?.onClick.AddListener(Hide);
        }

        private void OnDestroy()
        {
            _pop?.Kill();
        }

        /// <summary>Opens with up to one option per wired button; a null label hides that button.</summary>
        public void Show(string title, string body, string[] labels, Action[] actions, int selectedIndex = -1)
        {
            if (_title != null) _title.text = title;
            if (_body != null)
            {
                _body.text = body ?? string.Empty;
                _body.gameObject.SetActive(!string.IsNullOrEmpty(body));
            }

            if (_actions.Length != _options.Length) _actions = new Action[_options.Length];
            for (int i = 0; i < _options.Length; i++)
            {
                bool used = labels != null && i < labels.Length && !string.IsNullOrEmpty(labels[i]);
                _actions[i] = used && actions != null && i < actions.Length ? actions[i] : null;
                if (_options[i] != null) _options[i].gameObject.SetActive(used);
                if (used && i < _optionLabels.Length && _optionLabels[i] != null) _optionLabels[i].text = labels[i];
            }

            SetSelected(selectedIndex);
            if (_root != null) _root.SetActive(true);
            if (_panel != null)
            {
                _pop?.Kill();
                _panel.localScale = Vector3.one * 0.9f;
                _pop = _panel.DOScale(1f, 0.16f).SetEase(Ease.OutBack).SetUpdate(true).SetLink(gameObject);
            }
        }

        /// <summary>Updates option texts in place (a cycling option like "Graphics: High").</summary>
        public void SetOptionLabel(int index, string label)
        {
            if (index >= 0 && index < _optionLabels.Length && _optionLabels[index] != null)
            {
                _optionLabels[index].text = label;
            }
        }

        public void SetSelected(int index)
        {
            for (int i = 0; i < _optionBackgrounds.Length; i++)
            {
                if (_optionBackgrounds[i] != null)
                {
                    _optionBackgrounds[i].color = i == index ? _selectedColor : _normalColor;
                }
            }
        }

        public void Hide()
        {
            _pop?.Kill();
            if (_root != null) _root.SetActive(false);
        }
    }
}
