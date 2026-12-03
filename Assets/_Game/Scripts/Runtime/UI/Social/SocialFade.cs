using UnityEngine;

namespace AlienDefense.UI.Social
{
    /// <summary>One-shot fade + small slide (unscaled time; idle when done). Used for tab changes and for popups that are not
    /// queued menu modals.</summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class SocialFade : MonoBehaviour
    {
        [SerializeField] private RectTransform _target;
        [SerializeField, Min(0.05f)] private float _duration = 0.18f;
        [SerializeField] private float _slide = 24f;
        [SerializeField, Range(0.5f, 1f)] private float _fromScale = 1f;

        private CanvasGroup _group;
        private Vector2 _rest;
        private bool _hasRest;
        private float _t = 1f;

        public bool ReducedMotion { get; set; }

        private void Awake() => Cache();

        public void Play()
        {
            Cache();
            if (ReducedMotion)
            {
                Finish();
                return;
            }

            _t = 0f;
            enabled = true;
            Apply(0f);
        }

        private void OnDisable() => Finish();

        private void Update()
        {
            if (_t >= 1f)
            {
                enabled = false;
                return;
            }

            _t = Mathf.Min(1f, _t + Time.unscaledDeltaTime / _duration);
            Apply(1f - (1f - _t) * (1f - _t));
        }

        private void Finish()
        {
            if (!_hasRest) return;
            _t = 1f;
            Apply(1f);
        }

        private void Apply(float k)
        {
            if (_group != null) _group.alpha = k;
            if (_target == null) return;
            _target.anchoredPosition = _rest + new Vector2(0f, Mathf.Lerp(-_slide, 0f, k));
            _target.localScale = Vector3.one * Mathf.Lerp(_fromScale, 1f, k);
        }

        private void Cache()
        {
            if (_hasRest) return;
            _group = GetComponent<CanvasGroup>();
            if (_target != null) _rest = _target.anchoredPosition;
            _hasRest = true;
        }
    }
}
