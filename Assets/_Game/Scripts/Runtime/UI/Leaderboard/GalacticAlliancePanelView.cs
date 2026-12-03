using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Leaderboard
{
    /// <summary>One line of the GALACTIC ALLIANCE list: a section header, or a commander with up to two actions.</summary>
    public readonly struct AllianceRowModel
    {
        public AllianceRowModel(string name, string detail, bool isHeader = false, string primaryLabel = null, Action primary = null,
            string secondaryLabel = null, Action secondary = null)
        {
            Name = name;
            Detail = detail;
            IsHeader = isHeader;
            PrimaryLabel = primaryLabel;
            Primary = primary;
            SecondaryLabel = secondaryLabel;
            Secondary = secondary;
        }

        public string Name { get; }
        public string Detail { get; }
        public bool IsHeader { get; }
        public string PrimaryLabel { get; }
        public Action Primary { get; }
        public string SecondaryLabel { get; }
        public Action Secondary { get; }
    }

    /// <summary>GALACTIC ALLIANCE popup (built by GalacticMenuBuilder.Alliance). Dumb view: shows the friend code, the
    /// add-by-code field, one pooled list (requests / allies / sent / blocked sections) and a confirm dialog.</summary>
    public sealed class GalacticAlliancePanelView : MonoBehaviour
    {
        [SerializeField] private GameObject _root;
        [SerializeField] private Button _closeButton;
        [SerializeField] private Button _backdrop;
        [SerializeField] private TMP_Text _codeText;
        [SerializeField] private Button _copyButton;
        [SerializeField] private TMP_InputField _input;
        [SerializeField] private Button _sendButton;
        [SerializeField] private Button _refreshButton;
        [SerializeField] private TMP_Text _statusText;
        [SerializeField] private RectTransform _listContent;
        [SerializeField] private AllianceRowView _rowTemplate;
        [SerializeField] private TMP_Text _emptyText;
        [SerializeField] private GameObject _confirmRoot;
        [SerializeField] private TMP_Text _confirmText;
        [SerializeField] private Button _confirmYes;
        [SerializeField] private Button _confirmNo;

        private readonly List<AllianceRowView> _rows = new List<AllianceRowView>();
        private Action _onConfirm;

        public event Action CloseClicked;
        public event Action CopyClicked;
        public event Action<string> SendClicked;
        public event Action RefreshClicked;

        public bool IsOpen => _root != null && _root.activeSelf;

        private void Awake()
        {
            if (_closeButton != null) _closeButton.onClick.AddListener(() => CloseClicked?.Invoke());
            if (_backdrop != null) _backdrop.onClick.AddListener(() => CloseClicked?.Invoke());
            if (_copyButton != null) _copyButton.onClick.AddListener(() => CopyClicked?.Invoke());
            if (_refreshButton != null) _refreshButton.onClick.AddListener(() => RefreshClicked?.Invoke());
            if (_sendButton != null) _sendButton.onClick.AddListener(() => SendClicked?.Invoke(_input != null ? _input.text : string.Empty));
            if (_input != null) _input.onSubmit.AddListener(text => SendClicked?.Invoke(text));
            if (_confirmYes != null) _confirmYes.onClick.AddListener(() => { Action a = _onConfirm; HideConfirm(); a?.Invoke(); });
            if (_confirmNo != null) _confirmNo.onClick.AddListener(HideConfirm);
            if (_rowTemplate != null) _rowTemplate.gameObject.SetActive(false);
        }

        public void Show()
        {
            if (_root != null) _root.SetActive(true);
            HideConfirm();
        }

        public void Hide()
        {
            HideConfirm();
            if (_root != null) _root.SetActive(false);
        }

        public void SetCode(string code)
        {
            if (_codeText != null) _codeText.text = code;
            if (_copyButton != null) _copyButton.interactable = !string.IsNullOrEmpty(code) && code.Contains("#");
        }

        public void SetStatus(string text, Color color)
        {
            if (_statusText == null) return;
            _statusText.text = text ?? string.Empty;
            _statusText.color = color;
        }

        public void SetBusy(bool busy)
        {
            if (_sendButton != null) _sendButton.interactable = !busy;
            if (_refreshButton != null) _refreshButton.interactable = !busy;
        }

        public void ClearInput()
        {
            if (_input != null) _input.text = string.Empty;
        }

        public void SetEmpty(string text)
        {
            if (_emptyText == null) return;
            _emptyText.gameObject.SetActive(!string.IsNullOrEmpty(text));
            _emptyText.text = text ?? string.Empty;
        }

        /// <summary>Binds the list, reusing row objects (no per-open allocation churn beyond new rows).</summary>
        public void SetRows(IReadOnlyList<AllianceRowModel> rows)
        {
            if (_rowTemplate == null || _listContent == null) return;
            while (_rows.Count < rows.Count)
            {
                AllianceRowView row = Instantiate(_rowTemplate, _listContent);
                row.name = "Row_" + _rows.Count;
                _rows.Add(row);
            }

            for (int i = 0; i < _rows.Count; i++)
            {
                bool used = i < rows.Count;
                _rows[i].gameObject.SetActive(used);
                if (used) _rows[i].Bind(rows[i]);
            }
        }

        public void Confirm(string message, Action onYes)
        {
            _onConfirm = onYes;
            if (_confirmText != null) _confirmText.text = message;
            if (_confirmRoot != null) _confirmRoot.SetActive(true);
            else HideConfirm(); // no dialog built: never act without asking
        }

        private void HideConfirm()
        {
            _onConfirm = null;
            if (_confirmRoot != null) _confirmRoot.SetActive(false);
        }

        public bool TryHandleBack()
        {
            if (_confirmRoot != null && _confirmRoot.activeSelf)
            {
                HideConfirm();
                return true;
            }

            if (!IsOpen) return false;
            CloseClicked?.Invoke();
            return true;
        }
    }
}
