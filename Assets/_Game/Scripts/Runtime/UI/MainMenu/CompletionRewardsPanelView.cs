using System;
using System.Collections.Generic;
using AlienDefense.Meta;
using AlienDefense.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.MainMenu
{
    /// <summary>Scrollable Completion Rewards window: one CompletionRewardRowView per campaign level (cloned once from
    /// a scene-built template, then reused), a summary line and a close button. Opens through the menu modal queue.</summary>
    public sealed class CompletionRewardsPanelView : MonoBehaviour
    {
        [SerializeField]
        private MenuModal _modal;

        [SerializeField]
        private Button _closeButton;

        [SerializeField]
        private ScrollRect _scroll;

        [SerializeField]
        private RectTransform _content;

        [SerializeField]
        [Tooltip("Inactive row under the content; cloned per level.")]
        private CompletionRewardRowView _rowTemplate;

        [SerializeField]
        private TMP_Text _summaryText;

        private readonly List<CompletionRewardRowView> _rows = new List<CompletionRewardRowView>();
        private int _pendingScrollRow = -1;

        public event Action CloseClicked;
        public event Action<int, LevelObjectiveKind> ClaimClicked;
        public event Action<int> LevelClicked;

        public bool IsOpen => gameObject.activeSelf;

        private void Awake()
        {
            if (_closeButton != null)
            {
                _closeButton.onClick.AddListener(() => CloseClicked?.Invoke());
            }

            if (_rowTemplate != null)
            {
                _rowTemplate.gameObject.SetActive(false);
            }
        }

        public void Show()
        {
            if (_modal != null) _modal.RequestOpen();
            else gameObject.SetActive(true);
        }

        public void Hide()
        {
            if (_modal != null) _modal.Close();
            else gameObject.SetActive(false);
        }

        /// <summary>Makes exactly <paramref name="count"/> rows visible (clones the template when more are needed).</summary>
        public void SetRowCount(int count)
        {
            while (_rows.Count < count && _rowTemplate != null)
            {
                CompletionRewardRowView row = Instantiate(_rowTemplate, _content);
                row.name = "Row_" + _rows.Count;
                row.ClaimClicked += HandleRowClaim;
                row.PreviewClicked += HandleRowPreview;
                _rows.Add(row);
            }

            for (int i = 0; i < _rows.Count; i++)
            {
                _rows[i].gameObject.SetActive(i < count);
            }
        }

        public CompletionRewardRowView GetRow(int index) => index >= 0 && index < _rows.Count ? _rows[index] : null;

        public void SetSummary(string text)
        {
            if (_summaryText != null) _summaryText.text = text;
        }

        /// <summary>Scrolls so the row sits near the top of the viewport (applied after layout on the next frame).</summary>
        public void ScrollToRow(int rowIndex)
        {
            _pendingScrollRow = rowIndex;
        }

        private void LateUpdate()
        {
            if (_pendingScrollRow < 0 || _scroll == null || _content == null)
            {
                return;
            }

            int row = _pendingScrollRow;
            _pendingScrollRow = -1;
            CompletionRewardRowView target = GetRow(row);
            if (target == null)
            {
                return;
            }

            Canvas.ForceUpdateCanvases();
            RectTransform viewport = _scroll.viewport != null ? _scroll.viewport : (RectTransform)_scroll.transform;
            float contentHeight = _content.rect.height;
            float viewHeight = viewport.rect.height;
            float scrollable = contentHeight - viewHeight;
            if (scrollable <= 0f)
            {
                _scroll.verticalNormalizedPosition = 1f;
                return;
            }

            var rt = (RectTransform)target.transform;
            float rowTop = -rt.anchoredPosition.y - rt.rect.height * (1f - rt.pivot.y);
            float offset = Mathf.Clamp(rowTop - 24f, 0f, scrollable);
            _scroll.StopMovement();
            _scroll.verticalNormalizedPosition = 1f - offset / scrollable;
        }

        private void HandleRowClaim(int catalogIndex, LevelObjectiveKind kind) => ClaimClicked?.Invoke(catalogIndex, kind);

        private void HandleRowPreview(int catalogIndex) => LevelClicked?.Invoke(catalogIndex);
    }
}
