using System;
using AlienDefense.Save;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Profile
{
    public sealed class EditNamePopupView : MonoBehaviour
    {
        [SerializeField]
        private GameObject _root;

        [SerializeField]
        private TMP_InputField _input;

        [SerializeField]
        private Button _cancelButton;

        [SerializeField]
        private Button _saveButton;

        [SerializeField]
        private TMP_Text _errorText;

        [Header("Galactic Identity 10 (optional)")]
        [SerializeField] private TMP_Text _counterText;
        [SerializeField] private TMP_Text _noteText;
        [SerializeField] private Button _alternateButton;
        [SerializeField] private TMP_Text _alternateLabel;

        public event Action Cancelled;
        public event Action<string> Saved;

        /// <summary>The optional third button: "RANDOMIZE" for a guest, "USE GOOGLE NAME" for a Google Commander.</summary>
        public event Action AlternateClicked;

        public bool IsOpen => _root != null ? _root.activeSelf : gameObject.activeSelf;

        public string CurrentText => _input != null ? _input.text : string.Empty;

        public void Wire(GameObject root, TMP_InputField input, Button cancelButton, Button saveButton, TMP_Text errorText)
        {
            _root = root;
            _input = input;
            _cancelButton = cancelButton;
            _saveButton = saveButton;
            _errorText = errorText;
            BindButtons();
        }

        public void WireExtras(TMP_Text counter, TMP_Text note, Button alternate, TMP_Text alternateLabel)
        {
            _counterText = counter;
            _noteText = note;
            _alternateButton = alternate;
            _alternateLabel = alternateLabel;
            BindButtons();
        }

        // No Hide() here: the popup root is this object and starts inactive, so Awake runs inside Show()'s
        // SetActive(true) - hiding then would swallow the first open.
        private void Awake()
        {
            BindButtons();
        }

        private void BindButtons()
        {
            if (_cancelButton != null)
            {
                _cancelButton.onClick.RemoveListener(InvokeCancelled);
                _cancelButton.onClick.AddListener(InvokeCancelled);
            }

            if (_saveButton != null)
            {
                _saveButton.onClick.RemoveListener(HandleSaveClicked);
                _saveButton.onClick.AddListener(HandleSaveClicked);
            }

            if (_alternateButton != null)
            {
                _alternateButton.onClick.RemoveListener(InvokeAlternate);
                _alternateButton.onClick.AddListener(InvokeAlternate);
            }

            if (_input != null)
            {
                _input.onValueChanged.RemoveListener(HandleValueChanged);
                _input.onValueChanged.AddListener(HandleValueChanged);
            }
        }

        private void InvokeAlternate() => AlternateClicked?.Invoke();

        private void HandleValueChanged(string text)
        {
            if (_counterText != null) _counterText.text = AlienDefense.Online.Identity.CommanderNameEditFlow.CounterText(text);
        }

        /// <summary>Label of the third button, or null to hide it.</summary>
        public void SetAlternate(string label)
        {
            if (_alternateButton == null) return;
            _alternateButton.gameObject.SetActive(!string.IsNullOrEmpty(label));
            if (_alternateLabel != null && !string.IsNullOrEmpty(label)) _alternateLabel.text = label;
        }

        public void SetNote(string note)
        {
            if (_noteText != null) _noteText.text = note ?? string.Empty;
        }

        /// <summary>Puts a suggestion (random guest name) in the field; the player still confirms with Save.</summary>
        public void SetText(string text)
        {
            if (_input == null) return;
            _input.text = text ?? string.Empty;
            HandleValueChanged(_input.text);
            SetError(null);
        }

        private void InvokeCancelled() => Cancelled?.Invoke();

        /// <summary>Disables Save while a rename request is in flight (online names), so it cannot be sent twice.</summary>
        public void SetBusy(bool busy)
        {
            if (_saveButton != null)
            {
                _saveButton.interactable = !busy;
            }

            if (_alternateButton != null)
            {
                _alternateButton.interactable = !busy;
            }
        }

        public void Show(string currentName, int characterLimit = 0)
        {
            if (_root != null)
            {
                _root.SetActive(true);
            }

            SetBusy(false);
            if (_input != null)
            {
                _input.characterLimit = characterLimit > 0 ? characterLimit : ProfileIdentityUtility.MaxDisplayNameLength;
                _input.text = currentName ?? string.Empty;
                _input.onSubmit.RemoveListener(HandleSubmit);
                _input.onSubmit.AddListener(HandleSubmit);
                _input.ActivateInputField();
                HandleValueChanged(_input.text);
            }

            SetError(null);
        }

        public void Hide()
        {
            if (_root != null)
            {
                _root.SetActive(false);
            }

            SetError(null);
        }

        public void SetError(string message)
        {
            if (_errorText == null)
            {
                return;
            }

            _errorText.text = message ?? string.Empty;
            _errorText.gameObject.SetActive(!string.IsNullOrEmpty(message));
        }

        private void HandleSubmit(string text) => Saved?.Invoke(text);

        private void HandleSaveClicked()
        {
            Saved?.Invoke(_input != null ? _input.text : string.Empty);
        }
    }
}
