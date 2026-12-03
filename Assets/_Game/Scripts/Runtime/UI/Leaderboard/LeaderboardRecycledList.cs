using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Leaderboard
{
    /// <summary>Virtualised vertical list: only the rows that fit the viewport (+2) exist, whatever the item count (100,
    /// 1 000 or more). Rows are positioned by index on scroll and re-bound only when the index they show changes.
    /// Raises NearEnd when the user scrolls close to the bottom (lazy paging).</summary>
    public sealed class LeaderboardRecycledList : MonoBehaviour
    {
        [SerializeField] private ScrollRect _scroll;
        [SerializeField] private RectTransform _content;
        [SerializeField] private LeaderboardRowView _template;
        [SerializeField, Min(20f)] private float _rowHeight = 150f;
        [SerializeField, Min(0f)] private float _spacing = 12f;
        [SerializeField, Min(0f)] private float _padding = 10f;
        [SerializeField, Min(0)] private int _nearEndRows = 6;

        private readonly List<LeaderboardRowView> _pool = new List<LeaderboardRowView>(16);
        private Action<LeaderboardRowView, int> _bind;
        private int _count;
        private bool _nearEndRaised;

        public event Action NearEnd;
        public event Action<int> RowClicked;

        public int Count => _count;

        /// <summary>Settings > Reduced motion: rows appear at once (no staggered reveal).</summary>
        public bool ReducedMotion { get; set; }

        private float _revealT = -1f;
        private readonly List<CanvasGroup> _groups = new List<CanvasGroup>(16);

        private void Awake()
        {
            if (_template != null) _template.gameObject.SetActive(false);
            if (_scroll != null) _scroll.onValueChanged.AddListener(_ => Layout(false));
        }

        /// <summary>Replaces the data (count + bind callback). Keeps the scroll position unless <paramref name="resetScroll"/>.</summary>
        public void SetData(int count, Action<LeaderboardRowView, int> bind, bool resetScroll)
        {
            _count = Mathf.Max(0, count);
            _bind = bind;
            _nearEndRaised = false;
            if (_content != null)
            {
                _content.sizeDelta = new Vector2(_content.sizeDelta.x, _padding * 2f + _count * (_rowHeight + _spacing));
            }

            if (resetScroll && _scroll != null)
            {
                _scroll.StopMovement();
                _scroll.verticalNormalizedPosition = 1f;
                if (_content != null) _content.anchoredPosition = new Vector2(_content.anchoredPosition.x, 0f);
            }

            Layout(true);
            if (resetScroll && !ReducedMotion && _count > 0) _revealT = 0f; // fresh data: one short staggered reveal
            else EndReveal();
        }

        /// <summary>Rows visible when the data arrived slide + fade in one after another (once - recycled rows that
        /// scroll in later are never re-animated).</summary>
        private void Update()
        {
            if (_revealT < 0f) return;
            _revealT += Time.unscaledDeltaTime;
            bool running = false;
            for (int k = 0; k < _pool.Count; k++)
            {
                if (!_pool[k].gameObject.activeSelf) continue;
                float local = Mathf.Clamp01((_revealT - k * 0.05f) / 0.25f);
                running |= local < 1f;
                float e = 1f - (1f - local) * (1f - local);
                if (k < _groups.Count && _groups[k] != null) _groups[k].alpha = e;
                var rt = (RectTransform)_pool[k].transform;
                rt.anchoredPosition = new Vector2(Mathf.Lerp(40f, 0f, e), rt.anchoredPosition.y);
            }

            if (!running) EndReveal();
        }

        private void EndReveal()
        {
            _revealT = -1f;
            for (int k = 0; k < _pool.Count; k++)
            {
                if (k < _groups.Count && _groups[k] != null) _groups[k].alpha = 1f;
                var rt = (RectTransform)_pool[k].transform;
                rt.anchoredPosition = new Vector2(0f, rt.anchoredPosition.y);
            }
        }

        public void ScrollToIndex(int index)
        {
            if (_scroll == null || _content == null || _count == 0) return;
            float viewport = ViewportHeight();
            float target = _padding + index * (_rowHeight + _spacing) - viewport * 0.5f + _rowHeight * 0.5f;
            float max = Mathf.Max(0f, _content.sizeDelta.y - viewport);
            _scroll.StopMovement();
            _content.anchoredPosition = new Vector2(_content.anchoredPosition.x, Mathf.Clamp(target, 0f, max));
            Layout(false);
        }

        private float ViewportHeight()
        {
            RectTransform vp = _scroll != null && _scroll.viewport != null ? _scroll.viewport : (RectTransform)transform;
            return vp.rect.height;
        }

        private void Layout(bool force)
        {
            if (_content == null || _template == null)
            {
                return;
            }

            float step = _rowHeight + _spacing;
            float viewport = Mathf.Max(step, ViewportHeight());
            int visible = Mathf.Min(_count, Mathf.CeilToInt(viewport / step) + 2);
            while (_pool.Count < visible)
            {
                LeaderboardRowView row = Instantiate(_template, _content);
                row.name = "Row_" + _pool.Count;
                row.Clicked += i => RowClicked?.Invoke(i);
                var rt = (RectTransform)row.transform;
                rt.anchorMin = new Vector2(0.5f, 1f);
                rt.anchorMax = new Vector2(0.5f, 1f);
                rt.pivot = new Vector2(0.5f, 1f);
                _pool.Add(row);
                CanvasGroup group = row.GetComponent<CanvasGroup>();
                if (group == null) group = row.gameObject.AddComponent<CanvasGroup>();
                _groups.Add(group);
            }

            float scrollY = Mathf.Max(0f, _content.anchoredPosition.y);
            int first = Mathf.Clamp(Mathf.FloorToInt((scrollY - _padding) / step), 0, Mathf.Max(0, _count - visible));
            for (int k = 0; k < _pool.Count; k++)
            {
                LeaderboardRowView row = _pool[k];
                int index = first + k;
                bool show = k < visible && index < _count;
                if (row.gameObject.activeSelf != show) row.gameObject.SetActive(show);
                if (!show) continue;
                var rt = (RectTransform)row.transform;
                rt.anchoredPosition = new Vector2(_revealT >= 0f ? rt.anchoredPosition.x : 0f, -(_padding + index * step));
                if (force || row.BoundIndex != index)
                {
                    _bind?.Invoke(row, index);
                }
            }

            if (!_nearEndRaised && _count > 0 && first + visible >= _count - _nearEndRows)
            {
                _nearEndRaised = true;
                NearEnd?.Invoke();
            }
        }
    }
}
