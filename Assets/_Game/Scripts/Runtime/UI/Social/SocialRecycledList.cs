using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Social
{
    /// <summary>Virtualised list of SocialRowView: only the rows that fit the viewport (+2) exist. Setting new models keeps the
    /// scroll position and re-draws only rows whose model changed; people who just joined the list fade in.</summary>
    public sealed class SocialRecycledList : MonoBehaviour
    {
        [SerializeField] private ScrollRect _scroll;
        [SerializeField] private RectTransform _content;
        [SerializeField] private SocialRowView _template;
        [SerializeField, Min(20f)] private float _rowHeight = 148f;
        [SerializeField, Min(0f)] private float _spacing = 12f;
        [SerializeField, Min(0f)] private float _padding = 8f;

        private readonly List<SocialRowView> _pool = new List<SocialRowView>(12);
        private readonly HashSet<string> _known = new HashSet<string>();
        private IReadOnlyList<SocialRowModel> _models = Array.Empty<SocialRowModel>();
        private Func<int, Sprite> _avatar;
        private SocialText _text;
        private bool _animateNew;

        public event Action<SocialRowModel, SocialRowCommand> RowCommanded;

        /// <summary>The player scrolled near the end (paging).</summary>
        public event Action NearEnd;

        public int Count => _models.Count;

        /// <summary>Avatar frame sprite by cosmetic id (Phase 3); null = no frame overlay.</summary>
        public Func<string, Sprite> FrameOf { get; set; }
        public bool ReducedMotion { get; set; }

        public float ScrollOffset
        {
            get => _content != null ? _content.anchoredPosition.y : 0f;
            set
            {
                if (_content == null) return;
                if (_scroll != null) _scroll.StopMovement();
                float max = Mathf.Max(0f, _content.sizeDelta.y - ViewportHeight());
                _content.anchoredPosition = new Vector2(_content.anchoredPosition.x, Mathf.Clamp(value, 0f, max));
                Layout();
            }
        }

        private void Awake()
        {
            if (_template != null && _template.gameObject.scene.IsValid()) _template.gameObject.SetActive(false);
            if (_scroll != null) _scroll.onValueChanged.AddListener(HandleScroll);
        }

        private void OnDestroy()
        {
            if (_scroll != null) _scroll.onValueChanged.RemoveListener(HandleScroll);
        }

        public void Configure(Func<int, Sprite> avatar, SocialText text)
        {
            _avatar = avatar;
            _text = text;
        }

        public void SetModels(IReadOnlyList<SocialRowModel> models, bool resetScroll)
        {
            _models = models ?? Array.Empty<SocialRowModel>();
            if (_content != null) _content.sizeDelta = new Vector2(_content.sizeDelta.x, _padding * 2f + _models.Count * (_rowHeight + _spacing));
            _animateNew = !resetScroll && !ReducedMotion;
            if (resetScroll)
            {
                _known.Clear();
                foreach (SocialRowView row in _pool) row.StopAppear();
            }

            ScrollOffset = resetScroll ? 0f : ScrollOffset;
            _known.Clear();
            for (int i = 0; i < _models.Count; i++) _known.Add(_models[i].Key);
            _animateNew = false;
        }

        private void HandleScroll(Vector2 _) => Layout();

        private void OnRectTransformDimensionsChange()
        {
            if (isActiveAndEnabled) Layout();
        }

        private void Layout()
        {
            if (_content == null || _template == null || _text == null) return;
            float step = _rowHeight + _spacing;
            float viewport = ViewportHeight();
            float offset = Mathf.Max(0f, _content.anchoredPosition.y);
            int first = Mathf.Clamp(Mathf.FloorToInt((offset - _padding) / step), 0, Mathf.Max(0, _models.Count - 1));
            int visible = _models.Count == 0 ? 0 : Mathf.Min(_models.Count - first, Mathf.CeilToInt(viewport / step) + 2);
            while (_pool.Count < visible)
            {
                SocialRowView row = Instantiate(_template, _content);
                row.name = "Row_" + _pool.Count;
                row.Commanded += HandleRow;
                _pool.Add(row);
            }

            // a person keeps the same row object while visible (index modulo pool): scrolling re-draws only the row that enters
            for (int i = 0; i < _pool.Count; i++)
            {
                SocialRowView row = _pool[i];
                int index = first + ((i - first) % _pool.Count + _pool.Count) % _pool.Count;
                if (index >= first + visible)
                {
                    if (row.gameObject.activeSelf) row.gameObject.SetActive(false);
                    row.Index = -1;
                    continue;
                }

                SocialRowModel model = _models[index];
                bool wasShown = row.gameObject.activeSelf && row.Model != null && row.Model.Key == model.Key;
                row.Index = index;
                row.Bind(model, _avatar?.Invoke(model.AvatarId), _text, FrameOf?.Invoke(model.Frame));
                if (!row.gameObject.activeSelf) row.gameObject.SetActive(true);
                var rt = (RectTransform)row.transform;
                rt.anchoredPosition = new Vector2(0f, -_padding - index * step);
                if (!wasShown && _animateNew && !_known.Contains(model.Key)) row.PlayAppear();
                else if (!wasShown) row.StopAppear();
            }

            if (_models.Count > 0 && first + visible >= _models.Count - 2) NearEnd?.Invoke();
        }

        private void HandleRow(SocialRowView row, SocialRowCommand command)
        {
            if (row.Model != null && row.Index >= 0 && row.Index < _models.Count) RowCommanded?.Invoke(row.Model, command);
        }

        private float ViewportHeight()
        {
            RectTransform vp = _scroll != null && _scroll.viewport != null ? _scroll.viewport : (RectTransform)transform;
            return vp.rect.height;
        }
    }
}
