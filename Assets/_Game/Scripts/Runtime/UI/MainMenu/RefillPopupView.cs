using System;
using System.Collections.Generic;
using AlienDefense.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.MainMenu
{
    /// <summary>Resource Refill / Energy Refill popup (one prefab-free scene object each, built by AlienDefense/UI Kit/
    /// Build Resource Refill Popups). Fixed header (icon, amount, status line), a scrolling list of RefillRowViews and a
    /// footnote. Rows are pooled from a template child and rebuilt only on Open. Dumb view.</summary>
    public sealed class RefillPopupView : MonoBehaviour
    {
        [SerializeField] private MenuModal _modal;
        [SerializeField] private Button _closeButton;
        [SerializeField] private Image _headerIcon;
        [SerializeField] private TMP_Text _headerAmount;
        [SerializeField] private TMP_Text _headerStatus;
        [SerializeField] private ScrollRect _scroll;
        [SerializeField] private RectTransform _rowRoot;
        [SerializeField] private RefillRowView _rowTemplate;
        [SerializeField] private TMP_Text _footnote;

        private readonly List<RefillRowView> _rows = new List<RefillRowView>();
        private int _used;

        public event Action Closed;

        public bool IsOpen => gameObject.activeSelf;
        public IReadOnlyList<RefillRowView> Rows => _rows.GetRange(0, _used);

        private void Awake()
        {
            if (_closeButton != null) _closeButton.onClick.AddListener(Close);
            if (_rowTemplate != null) _rowTemplate.gameObject.SetActive(false);
        }

        public void BeginRows()
        {
            _used = 0;
        }

        public RefillRowView AddRow()
        {
            if (_rowTemplate == null || _rowRoot == null) return null;
            RefillRowView row;
            if (_used < _rows.Count)
            {
                row = _rows[_used];
            }
            else
            {
                row = Instantiate(_rowTemplate, _rowRoot);
                row.name = "Row_" + _rows.Count;
                _rows.Add(row);
            }

            row.gameObject.SetActive(true);
            row.transform.SetSiblingIndex(_used);
            _used++;
            return row;
        }

        public void EndRows()
        {
            for (int i = _used; i < _rows.Count; i++) _rows[i].gameObject.SetActive(false);
            if (_scroll != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(_rowRoot);
                _scroll.StopMovement();
                _scroll.verticalNormalizedPosition = 1f;
            }
        }

        public void SetHeader(Sprite icon, string amount, string status)
        {
            if (_headerIcon != null && icon != null) _headerIcon.sprite = icon;
            if (_headerAmount != null) _headerAmount.text = amount;
            SetStatus(status);
        }

        public void SetStatus(string status)
        {
            if (_headerStatus != null) _headerStatus.text = status ?? string.Empty;
        }

        public void SetFootnote(string text)
        {
            if (_footnote != null) _footnote.text = text ?? string.Empty;
        }

        public void Open()
        {
            if (IsOpen) return; // one popup per tap, never stacked
            if (_modal != null) _modal.RequestOpen();
            else gameObject.SetActive(true);
        }

        public void Close()
        {
            if (!IsOpen) return;
            if (_modal != null) _modal.Close();
            else gameObject.SetActive(false);
            Closed?.Invoke();
        }

        private void OnDestroy()
        {
            if (_closeButton != null) _closeButton.onClick.RemoveListener(Close);
        }
    }
}
