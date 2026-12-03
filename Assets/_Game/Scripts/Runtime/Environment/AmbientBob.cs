using UnityEngine;

namespace AlienDefense.Environment
{
    /// <summary>Decorative floating motion (Level 05 jellyfish, drifting creatures, kelp tips): a slow vertical bob,
    /// an optional gentle sway round the local up axis and an optional slow drift circle. Pure Transform maths from the
    /// start pose - no physics, no allocation - and it skips work while the watched renderer is off screen. Visual only.</summary>
    public sealed class AmbientBob : MonoBehaviour
    {
        [SerializeField, Min(0f)]
        private float _bobHeight = 0.4f;

        [SerializeField, Min(0.05f)]
        private float _bobPeriod = 3.5f;

        [SerializeField, Min(0f)]
        private float _swayDegrees = 6f;

        [SerializeField, Min(0f)]
        private float _driftRadius;

        [SerializeField, Min(0.5f)]
        private float _driftPeriod = 20f;

        [SerializeField]
        private Renderer _visibility;

        private Vector3 _origin;
        private Quaternion _rotation;
        private float _phase;

        public void Configure(float bobHeight, float bobPeriod, float swayDegrees, float driftRadius, float driftPeriod, Renderer visibility)
        {
            _bobHeight = bobHeight;
            _bobPeriod = bobPeriod;
            _swayDegrees = swayDegrees;
            _driftRadius = driftRadius;
            _driftPeriod = driftPeriod;
            _visibility = visibility;
        }

        private void Awake()
        {
            _origin = transform.localPosition;
            _rotation = transform.localRotation;
            // deterministic per position so a group never bobs in sync
            _phase = Mathf.Repeat(_origin.x * 0.37f + _origin.z * 0.61f, 1f) * Mathf.PI * 2f;
        }

        private void Update()
        {
            if (_visibility != null && !_visibility.isVisible)
            {
                return;
            }

            float t = Time.time;
            float bob = Mathf.Sin(t * Mathf.PI * 2f / _bobPeriod + _phase) * _bobHeight;
            Vector3 drift = Vector3.zero;
            if (_driftRadius > 0f)
            {
                float a = t * Mathf.PI * 2f / _driftPeriod + _phase;
                drift = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * _driftRadius;
            }

            transform.localPosition = _origin + drift + new Vector3(0f, bob, 0f);
            if (_swayDegrees > 0f)
            {
                float sway = Mathf.Sin(t * Mathf.PI * 2f / (_bobPeriod * 1.7f) + _phase) * _swayDegrees;
                transform.localRotation = _rotation * Quaternion.Euler(0f, sway, sway * 0.4f);
            }
        }
    }
}
