using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Social
{
    /// <summary>Shared small dialog of the social screens, above all of them: a confirmation (one destructive or positive
    /// button + Cancel) or an action sheet (up to three actions + Cancel). Never acts without an explicit tap.</summary>
    public sealed class SocialDialogView : MonoBehaviour
    {
        public readonly struct Option
        {
            public Option(string label, bool destructive, Action action)
            {
                Label = label;
                Destructive = destructive;
                Action = action;
            }

            public string Label { get; }
            public bool Destructive { get; }
            public Action Action { get; }
        }

        [SerializeField] private SocialFade _fade;
        [SerializeField] private Button _backdrop;
        [SerializeField] private RectTransform _panel;
        [SerializeField] private TMP_Text _title;
        [SerializeField] private TMP_Text _message;
        [SerializeField] private Button[] _buttons = Array.Empty<Button>();
        [SerializeField] private Image[] _buttonImages = Array.Empty<Image>();
        [SerializeField] private TMP_Text[] _buttonLabels = Array.Empty<TMP_Text>();
        [SerializeField] private Button _cancel;
        [SerializeField] private TMP_Text _cancelLabel;
        [SerializeField] private Sprite _normal;
        [SerializeField] private Sprite _destructive;

        private readonly Action[] _actions = new Action[3];

        public bool IsOpen => gameObject.activeSelf;

        private void Awake()
        {
            if (_backdrop != null) _backdrop.onClick.AddListener(Close);
            if (_cancel != null) _cancel.onClick.AddListener(Close);
            for (int i = 0; i < _buttons.Length; i++)
            {
                int index = i;
                if (_buttons[i] != null) _buttons[i].onClick.AddListener(() => Run(index));
            }
        }

        public void Show(string title, string message, string cancel, params Option[] options)
        {
            gameObject.SetActive(true);
            if (_title != null) _title.text = title;
            if (_message != null)
            {
                _message.text = message ?? string.Empty;
                _message.gameObject.SetActive(!string.IsNullOrEmpty(message));
            }

            if (_cancelLabel != null) _cancelLabel.text = cancel;
            for (int i = 0; i < _buttons.Length; i++)
            {
                bool used = i < options.Length;
                if (i < _actions.Length) _actions[i] = used ? options[i].Action : null;
                if (_buttons[i] == null) continue;
                _buttons[i].gameObject.SetActive(used);
                if (!used) continue;
                if (i < _buttonImages.Length && _buttonImages[i] != null) _buttonImages[i].sprite = options[i].Destructive ? _destructive : _normal;
                if (i < _buttonLabels.Length && _buttonLabels[i] != null) _buttonLabels[i].text = options[i].Label;
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(_panel);
            if (_fade != null) _fade.Play();
        }

        public void SetReducedMotion(bool reduced)
        {
            if (_fade != null) _fade.ReducedMotion = reduced;
        }

        public void Close()
        {
            Array.Clear(_actions, 0, _actions.Length);
            gameObject.SetActive(false);
        }

        private void Run(int index)
        {
            Action action = index < _actions.Length ? _actions[index] : null;
            Close();
            action?.Invoke();
        }
    }
}
