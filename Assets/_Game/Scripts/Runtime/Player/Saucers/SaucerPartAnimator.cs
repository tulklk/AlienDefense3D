using System;
using AlienDefense.Towers;
using UnityEngine;

namespace AlienDefense.Player.Saucers
{
    /// <summary>Lightweight mechanical motion of a saucer hull's moving parts (rings, arms, claws, turbines, petals,
    /// fins, relics): one Update for the whole hull, each part around its own local pivot. Visual only - it never
    /// touches the gameplay root, colliders or anything combat reads. Showcase (Hangar / Profile) runs on unscaled time;
    /// gameplay on scaled time (pause freezes it) and can be slowed for low quality.</summary>
    [DisallowMultipleComponent]
    public sealed class SaucerPartAnimator : MonoBehaviour, IVisualOnlyComponent
    {
        public enum Motion
        {
            /// <summary>Continuous rotation, Speed deg/s around Axis.</summary>
            Spin = 0,
            /// <summary>Rotation back and forth, Amplitude deg, Speed cycles/s.</summary>
            Swing = 1,
            /// <summary>Position back and forth along Axis, Amplitude units, Speed cycles/s.</summary>
            Bob = 2,
            /// <summary>Uniform scale 1 +- Amplitude, Speed cycles/s.</summary>
            Pulse = 3,
        }

        [Serializable]
        public struct Part
        {
            public Transform Target;
            public Motion Motion;
            public Vector3 Axis;
            public float Speed;
            public float Amplitude;
            public float Phase;
        }

        [SerializeField] private Part[] _parts = Array.Empty<Part>();
        [SerializeField] private bool _showcase;

        private Vector3[] _restPosition;
        private Quaternion[] _restRotation;
        private Vector3[] _restScale;

        public int PartCount => _parts.Length;
        public bool Showcase => _showcase;

        private void Awake() => CacheRest();

        private void CacheRest()
        {
            int n = _parts.Length;
            _restPosition = new Vector3[n];
            _restRotation = new Quaternion[n];
            _restScale = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                Transform t = _parts[i].Target;
                if (t == null) continue;
                _restPosition[i] = t.localPosition;
                _restRotation[i] = t.localRotation;
                _restScale[i] = t.localScale;
            }
        }

        public void SetShowcase(bool showcase) => _showcase = showcase;

        private void Update()
        {
            float time = _showcase ? Time.unscaledTime : Time.time;
            Evaluate(time);
        }

        /// <summary>Poses every part at <paramref name="time"/> seconds (also used by the Editor captures).</summary>
        public void Evaluate(float time)
        {
            if (_restPosition == null || _restPosition.Length != _parts.Length) CacheRest();
            for (int i = 0; i < _parts.Length; i++)
            {
                Part p = _parts[i];
                Transform t = p.Target;
                if (t == null) continue;
                Vector3 axis = p.Axis.sqrMagnitude > 0f ? p.Axis.normalized : Vector3.up;
                float wave = Mathf.Sin((time * p.Speed + p.Phase) * Mathf.PI * 2f);
                switch (p.Motion)
                {
                    case Motion.Spin:
                        t.localRotation = _restRotation[i] * Quaternion.AngleAxis(time * p.Speed + p.Phase * 360f, axis);
                        break;
                    case Motion.Swing:
                        t.localRotation = _restRotation[i] * Quaternion.AngleAxis(wave * p.Amplitude, axis);
                        break;
                    case Motion.Bob:
                        t.localPosition = _restPosition[i] + axis * (wave * p.Amplitude);
                        break;
                    case Motion.Pulse:
                        t.localScale = _restScale[i] * (1f + wave * p.Amplitude);
                        break;
                }
            }
        }

#if UNITY_EDITOR
        public void EditorSetup(Part[] parts) => _parts = parts ?? Array.Empty<Part>();
#endif
    }
}
