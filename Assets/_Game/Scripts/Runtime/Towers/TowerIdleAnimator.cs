using System;
using UnityEngine;

namespace AlienDefense.Towers
{
    /// <summary>Subtle idle motion for a tower model: parts that spin (rings, barrels, sensors), bob (floating cores,
    /// crystals) or breathe (glowing orbs, petals). Purely visual, no gameplay. One cheap Update per tower; set up by
    /// the showcase tower builder (AlienDefense/Setup/37. Build Showcase Towers).</summary>
    public sealed class TowerIdleAnimator : MonoBehaviour, IVisualOnlyComponent
    {
        [Serializable]
        public struct Spin
        {
            public Transform Target;
            public Vector3 Axis;
            public float DegreesPerSecond;
        }

        [Serializable]
        public struct Bob
        {
            public Transform Target;
            [Tooltip("Local units.")]
            public float Amplitude;
            [Min(0.1f)]
            public float Period;
            public float Phase;
        }

        [Serializable]
        public struct Pulse
        {
            public Transform Target;
            [Tooltip("0.06 = scales between 1 and 1.06.")]
            public float Amount;
            [Min(0.1f)]
            public float Period;
            public float Phase;
        }

        [SerializeField] private Spin[] _spins = Array.Empty<Spin>();
        [SerializeField] private Bob[] _bobs = Array.Empty<Bob>();
        [SerializeField] private Pulse[] _pulses = Array.Empty<Pulse>();

        private Vector3[] _bobRest;
        private Vector3[] _pulseRest;

        private void Awake()
        {
            _bobRest = new Vector3[_bobs.Length];
            for (int i = 0; i < _bobs.Length; i++)
            {
                _bobRest[i] = _bobs[i].Target != null ? _bobs[i].Target.localPosition : Vector3.zero;
            }

            _pulseRest = new Vector3[_pulses.Length];
            for (int i = 0; i < _pulses.Length; i++)
            {
                _pulseRest[i] = _pulses[i].Target != null ? _pulses[i].Target.localScale : Vector3.one;
            }
        }

        private void Update()
        {
            float time = Time.time;
            float dt = Time.deltaTime;
            for (int i = 0; i < _spins.Length; i++)
            {
                if (_spins[i].Target != null)
                {
                    _spins[i].Target.Rotate(_spins[i].Axis, _spins[i].DegreesPerSecond * dt, Space.Self);
                }
            }

            for (int i = 0; i < _bobs.Length; i++)
            {
                Bob bob = _bobs[i];
                if (bob.Target != null)
                {
                    float y = Mathf.Sin((time / bob.Period + bob.Phase) * Mathf.PI * 2f) * bob.Amplitude;
                    bob.Target.localPosition = _bobRest[i] + new Vector3(0f, y, 0f);
                }
            }

            for (int i = 0; i < _pulses.Length; i++)
            {
                Pulse pulse = _pulses[i];
                if (pulse.Target != null)
                {
                    float k = 1f + (Mathf.Sin((time / pulse.Period + pulse.Phase) * Mathf.PI * 2f) * 0.5f + 0.5f) * pulse.Amount;
                    pulse.Target.localScale = _pulseRest[i] * k;
                }
            }
        }

#if UNITY_EDITOR
        public void EditorSetup(Spin[] spins, Bob[] bobs, Pulse[] pulses)
        {
            _spins = spins ?? Array.Empty<Spin>();
            _bobs = bobs ?? Array.Empty<Bob>();
            _pulses = pulses ?? Array.Empty<Pulse>();
        }
#endif
    }
}
