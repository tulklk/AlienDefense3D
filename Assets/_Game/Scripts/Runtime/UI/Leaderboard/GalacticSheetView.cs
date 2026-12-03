using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Leaderboard
{
    /// <summary>Shared Galactic sheet popup (built by GalacticMenuBuilder.Season): GALACTIC SEASON REWARDS, GALACTIC
    /// LEGACY ARCHIVE and ALIEN COMMANDER DOSSIER are three instances. Header + banner (headline, line, progress bar) +
    /// status + a row list (AllianceRowView template, rows reused) + empty state + confirm dialog. Opening plays a short
    /// unscaled scale/fade (0.22 s) that stops as soon as the sheet closes; no per-frame work while idle.</summary>
    public sealed class GalacticSheetView : MonoBehaviour
    {
        [SerializeField] private GameObject _root;
        [SerializeField] private RectTransform _window;
        [SerializeField] private CanvasGroup _group;
        [SerializeField] private Button _closeButton;
        [SerializeField] private Button _backdrop;
        [SerializeField] private TMP_Text _title;
        [SerializeField] private TMP_Text _subtitle;
        [SerializeField] private TMP_Text _headline;
        [SerializeField] private TMP_Text _line;
        [SerializeField] private Image _progressFill;
        [SerializeField] private GameObject _progressRoot;
        [SerializeField] private TMP_Text _status;
        [SerializeField] private RectTransform _listContent;
        [SerializeField] private AllianceRowView _rowTemplate;
        [SerializeField] private TMP_Text _emptyText;
        [SerializeField] private GameObject _confirmRoot;
        [SerializeField] private TMP_Text _confirmText;
        [SerializeField] private Button _confirmYes;
        [SerializeField] private Button _confirmNo;

        private const float OpenSeconds = 0.22f;
        private readonly List<AllianceRowView> _rows = new List<AllianceRowView>();
        private Action _onConfirm;
        private float _openT = -1f;
        private float _fillTarget;

        public event Action CloseClicked;

        /// <summary>Settings > Reduced motion: the sheet appears at once (no scale / fade / bar fill animation).</summary>
        public bool ReducedMotion { get; set; }
        public bool IsOpen => _root != null && _root.activeSelf;

        private void Awake()
        {
            if (_closeButton != null) _closeButton.onClick.AddListener(() => CloseClicked?.Invoke());
            if (_backdrop != null) _backdrop.onClick.AddListener(() => CloseClicked?.Invoke());
            if (_confirmYes != null) _confirmYes.onClick.AddListener(() => { Action a = _onConfirm; HideConfirm(); a?.Invoke(); });
            if (_confirmNo != null) _confirmNo.onClick.AddListener(HideConfirm);
            if (_rowTemplate != null) _rowTemplate.gameObject.SetActive(false);
        }

        public void Show(string title, string subtitle)
        {
            if (_title != null) _title.text = title ?? string.Empty;
            if (_subtitle != null) _subtitle.text = subtitle ?? string.Empty;
            HideConfirm();
            if (_root != null) _root.SetActive(true);
            _openT = ReducedMotion ? -1f : 0f;
            Apply(ReducedMotion ? 1f : 0f);
        }

        public void Hide()
        {
            HideConfirm();
            _openT = -1f;
            if (_root != null) _root.SetActive(false);
        }

        /// <param name="progress01">Negative hides the bar.</param>
        public void SetBanner(string headline, string line, float progress01, Color accent)
        {
            if (_headline != null)
            {
                _headline.text = headline ?? string.Empty;
                _headline.color = accent;
            }

            if (_line != null) _line.text = line ?? string.Empty;
            bool bar = progress01 >= 0f;
            if (_progressRoot != null) _progressRoot.SetActive(bar);
            _fillTarget = Mathf.Clamp01(progress01);
            if (_progressFill != null)
            {
                _progressFill.color = accent;
                if (_openT < 0f) _progressFill.fillAmount = _fillTarget;
            }
        }

        public void SetStatus(string text, Color color)
        {
            if (_status == null) return;
            _status.text = text ?? string.Empty;
            _status.color = color;
        }

        public void SetEmpty(string text)
        {
            if (_emptyText == null) return;
            _emptyText.gameObject.SetActive(!string.IsNullOrEmpty(text));
            _emptyText.text = text ?? string.Empty;
        }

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

        private void HideConfirm()
        {
            _onConfirm = null;
            if (_confirmRoot != null) _confirmRoot.SetActive(false);
        }

        private void Update()
        {
            if (_openT < 0f) return;
            _openT += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(_openT / OpenSeconds);
            Apply(t);
            if (t >= 1f) _openT = -1f; // idle again: no per-frame work
        }

        private void Apply(float t)
        {
            float e = 1f - (1f - t) * (1f - t);
            if (_group != null) _group.alpha = e;
            if (_window != null) _window.localScale = Vector3.one * Mathf.Lerp(0.92f, 1f, e);
            if (_progressFill != null) _progressFill.fillAmount = Mathf.Lerp(0f, _fillTarget, e);
        }
    }
}
