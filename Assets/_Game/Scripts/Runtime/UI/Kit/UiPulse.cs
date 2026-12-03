using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AlienDefense.UI.Kit
{
    /// <summary>Gentle "claim me" pulse (scale + optional glow alpha). Enable/disable the component to turn it on/off.</summary>
    public sealed class UiPulse : MonoBehaviour
    {
        [SerializeField, Range(0f, 0.3f)]
        private float _scaleAmount = 0.06f;

        [SerializeField, Min(0.1f)]
        private float _period = 1.1f;

        [SerializeField]
        private Graphic _glow;

        private Vector3 _rest = Vector3.one;
        private bool _restCaptured;

        public void Configure(Graphic glow, float amount, float period)
        {
            _glow = glow;
            _scaleAmount = amount;
            _period = period;
        }

        private void OnEnable()
        {
            if (!_restCaptured)
            {
                _rest = transform.localScale;
                _restCaptured = true;
            }

            if (_glow != null) _glow.enabled = true;
        }

        private void OnDisable()
        {
            transform.localScale = _rest;
            if (_glow != null) _glow.enabled = false;
        }

        /// <summary>Reduced Motion: hold the rest pose at full glow (the badge stays visible, it just does not pulse).</summary>
        public bool Still
        {
            get => _still;
            set
            {
                _still = value;
                if (!value) return;
                transform.localScale = _rest;
                if (_glow != null)
                {
                    Color c = _glow.color;
                    c.a = 1f;
                    _glow.color = c;
                }
            }
        }

        private bool _still;

        private void Update()
        {
            if (_still) return;
            float s = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f / _period);
            transform.localScale = _rest * (1f + _scaleAmount * s);
            if (_glow != null)
            {
                Color c = _glow.color;
                c.a = 0.35f + 0.45f * s;
                _glow.color = c;
            }
        }
    }

}
