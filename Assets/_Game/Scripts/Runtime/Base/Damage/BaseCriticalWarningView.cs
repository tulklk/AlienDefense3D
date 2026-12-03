using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.Base.Damage
{
    /// <summary>Critical base health presentation on the level HUD: a short scale-in message ("BASE CRITICALLY DAMAGED!")
    /// and a warm screen-edge vignette whose strength follows the damage state. The screen centre stays clear (the
    /// vignette is an edge mask, the message sits in the upper third). Runs on scaled time, so pause freezes it like
    /// combat; sleeps (enabled = false) when nothing is shown. Raycasts are off: it never blocks a button.</summary>
    public sealed class BaseCriticalWarningView : MonoBehaviour
    {
        [SerializeField] private CanvasGroup _messageGroup;
        [SerializeField] private RectTransform _messageRoot;
        [SerializeField] private TMP_Text _message;
        [SerializeField] private Image _vignette;
        [SerializeField] private Color _vignetteColor = new Color(1f, 0.32f, 0.12f, 1f);
        [SerializeField, Range(0f, 1f)] private float _vignetteMaxAlpha = 0.5f;
        [SerializeField, Min(0.1f)] private float _pulseSpeed = 2.2f;

        private float _level;      // target vignette strength 0..1
        private float _shown;      // eased vignette strength
        private float _messageAge = -1f;
        private float _messageSeconds = 2.2f;
        private bool _reducedMotion;

        public bool IsMessageShowing => _messageAge >= 0f;
        public float VignetteLevel => _level;

        private void Awake() => HideImmediate();

        public void SetReducedMotion(bool reduced) => _reducedMotion = reduced;

        /// <summary>0 = off, 1 = strongest (near destruction).</summary>
        public void SetLevel(float level)
        {
            _level = Mathf.Clamp01(level);
            if (_level > 0f || _shown > 0f) enabled = true;
        }

        public void ShowMessage(string text, float seconds)
        {
            if (_message != null) _message.text = text ?? string.Empty;
            _messageSeconds = Mathf.Max(0.5f, seconds);
            _messageAge = 0f;
            enabled = true;
        }

        public void HideImmediate()
        {
            _level = 0f;
            _shown = 0f;
            _messageAge = -1f;
            if (_messageGroup != null) _messageGroup.alpha = 0f;
            if (_vignette != null)
            {
                Color c = _vignetteColor;
                c.a = 0f;
                _vignette.color = c;
                _vignette.enabled = false;
            }

            enabled = false;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return; // paused

            // vignette: eased strength + gentle pulse (no pulse with Reduced Motion)
            _shown = Mathf.MoveTowards(_shown, _level, dt * 0.8f);
            if (_vignette != null)
            {
                float pulse = _reducedMotion ? 0.85f : 0.7f + 0.3f * Mathf.Sin(Time.time * _pulseSpeed * (1f + _level) * Mathf.PI);
                Color c = _vignetteColor;
                c.a = _shown * _vignetteMaxAlpha * pulse;
                _vignette.color = c;
                _vignette.enabled = c.a > 0.003f;
            }

            // message: 0.2 s scale-in, hold, 0.5 s fade
            if (_messageAge >= 0f)
            {
                _messageAge += dt;
                float a = _messageAge < 0.2f ? _messageAge / 0.2f : _messageAge > _messageSeconds - 0.5f ? Mathf.Clamp01((_messageSeconds - _messageAge) / 0.5f) : 1f;
                if (_messageGroup != null) _messageGroup.alpha = a;
                if (_messageRoot != null)
                {
                    float s = _messageAge < 0.2f ? Mathf.Lerp(1.35f, 1f, _messageAge / 0.2f) : 1f;
                    _messageRoot.localScale = new Vector3(s, s, 1f);
                }

                if (_messageAge >= _messageSeconds)
                {
                    _messageAge = -1f;
                    if (_messageGroup != null) _messageGroup.alpha = 0f;
                }
            }

            if (_messageAge < 0f && _level <= 0f && _shown <= 0f) enabled = false;
        }

#if UNITY_EDITOR
        public void EditorSetup(CanvasGroup group, RectTransform root, TMP_Text message, Image vignette)
        {
            _messageGroup = group;
            _messageRoot = root;
            _message = message;
            _vignette = vignette;
        }
#endif
    }
}
