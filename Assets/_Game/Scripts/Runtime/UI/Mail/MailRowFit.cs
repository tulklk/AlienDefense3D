using UnityEngine;

namespace AlienDefense.UI.Mail
{
    /// <summary>Keeps a row of fixed-position buttons (a footer) inside its own width: when the row is wider than the parent
    /// (tall 20:9 / 21:9 phones give the 1080x2280 match-height canvas only ~980-1030 units), every child is scaled and
    /// re-spaced uniformly around the centre. Wider screens keep the authored layout. No per-frame work.</summary>
    [DisallowMultipleComponent]
    public sealed class MailRowFit : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float _margin = 20f;

        private RectTransform[] _items;
        private Vector2[] _basePos;
        private Vector3[] _baseScale;
        private float _scale = 1f;

        public float Scale => _scale;

        private void Capture()
        {
            if (_items != null) return;
            var rt = (RectTransform)transform;
            int n = rt.childCount;
            _items = new RectTransform[n];
            _basePos = new Vector2[n];
            _baseScale = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                _items[i] = rt.GetChild(i) as RectTransform;
                if (_items[i] == null) continue;
                _basePos[i] = _items[i].anchoredPosition;
                _baseScale[i] = _items[i].localScale;
            }
        }

        /// <summary>Re-fits the row to the current width (called on size change and by MailArtworkBinder / the Editor preview).</summary>
        public void Fit()
        {
            Capture();
            var rt = (RectTransform)transform;
            float available = rt.rect.width - 2f * _margin;
            float min = float.MaxValue, max = float.MinValue;
            for (int i = 0; i < _items.Length; i++)
            {
                RectTransform r = _items[i];
                if (r == null || !r.gameObject.activeSelf) continue;
                if (Mathf.Abs(r.anchorMin.x - 0.5f) > 0.001f || Mathf.Abs(r.anchorMax.x - 0.5f) > 0.001f) continue; // centre-anchored buttons only
                float w = r.rect.width * Mathf.Abs(_baseScale[i].x);
                min = Mathf.Min(min, _basePos[i].x - w * r.pivot.x);
                max = Mathf.Max(max, _basePos[i].x + w * (1f - r.pivot.x));
            }

            float span = max - min;
            _scale = span > 0f && available > 0f && span > available ? available / span : 1f;
            float centre = (min + max) * 0.5f;
            for (int i = 0; i < _items.Length; i++)
            {
                RectTransform r = _items[i];
                if (r == null) continue;
                if (Mathf.Abs(r.anchorMin.x - 0.5f) > 0.001f || Mathf.Abs(r.anchorMax.x - 0.5f) > 0.001f) continue;
                r.anchoredPosition = new Vector2(_scale < 1f ? (_basePos[i].x - centre) * _scale : _basePos[i].x, _basePos[i].y);
                r.localScale = new Vector3(_baseScale[i].x * _scale, _baseScale[i].y * _scale, _baseScale[i].z);
            }
        }

        private void OnRectTransformDimensionsChange()
        {
            if (isActiveAndEnabled) Fit();
        }
    }
}
