using UnityEngine;

namespace AlienDefense.Towers
{
    /// <summary>Visual-only weapon feedback for every tower (2026-11-12 combat VFX pass): the barrel that just fired
    /// kicks back along its muzzle and springs home, and the active phase model's energy core gives a short pulse.
    /// Listens to <see cref="TowerAttackController.FiredFromMuzzle"/>; never touches the aim pivot's rotation, the
    /// muzzles' world positions at fire time, damage or cooldown.
    ///
    /// Safe by construction: a barrel is the muzzle's parent, and is skipped when that parent is the phase model's
    /// root (its layout is owned by TowerPhaseVisualController) or the tower root. Kicked barrels are tracked in a
    /// fixed slot array (no allocation per shot) and restored on a phase swap and when disabled. Goes idle (no Update)
    /// once everything is back at rest.</summary>
    [DisallowMultipleComponent]
    public sealed class TowerFireMotion : MonoBehaviour
    {
        [SerializeField]
        private TowerAttackController _attack;

        [SerializeField]
        [Tooltip("Optional. Its active model's EffectPoint pulses on every shot; phase swaps restore everything.")]
        private TowerPhaseVisualController _phases;

        [SerializeField, Min(0f)]
        [Tooltip("Recoil distance in metres (world), along the muzzle's backward direction.")]
        private float _kickDistance = 0.12f;

        [SerializeField, Range(0.04f, 0.5f)]
        [Tooltip("Seconds the barrel takes to spring back.")]
        private float _recoverTime = 0.14f;

        [SerializeField, Range(0f, 0.3f)]
        [Tooltip("Energy core punch: extra scale at the peak of a shot (0 = off).")]
        private float _corePulse = 0.07f;

        [SerializeField, Range(0.05f, 0.6f)]
        private float _corePulseTime = 0.16f;

        private const int Slots = 8;
        private readonly Transform[] _barrels = new Transform[Slots];
        private readonly Vector3[] _rest = new Vector3[Slots];
        private readonly Vector3[] _kick = new Vector3[Slots];
        private readonly float[] _amount = new float[Slots];

        private Transform _core;
        private Vector3 _coreRest;
        private float _coreAmount;

        private void Awake()
        {
            if (_attack == null)
            {
                _attack = GetComponent<TowerAttackController>();
            }

            if (_phases == null)
            {
                _phases = GetComponent<TowerPhaseVisualController>();
            }

            // Subscribed for the component's whole life: it disables itself while idle (no LateUpdate cost) and the
            // next shot wakes it up again.
            if (_attack != null)
            {
                _attack.FiredFromMuzzle += HandleFired;
            }

            if (_phases != null)
            {
                _phases.PhaseChanged += HandlePhaseChanged;
            }

            enabled = false;
        }

        private void OnDestroy()
        {
            if (_attack != null)
            {
                _attack.FiredFromMuzzle -= HandleFired;
            }

            if (_phases != null)
            {
                _phases.PhaseChanged -= HandlePhaseChanged;
            }
        }

        private void OnDisable()
        {
            RestoreAll();
        }

        private void HandlePhaseChanged(int previous, int phase)
        {
            RestoreAll();
        }

        private void HandleFired(Transform muzzle)
        {
            if (muzzle == null)
            {
                return;
            }

            Transform barrel = muzzle.parent;
            if (barrel != null && barrel != transform && barrel.GetComponent<TowerVisualAnchors>() == null)
            {
                int slot = SlotFor(barrel);
                if (slot >= 0)
                {
                    // kick in the barrel's parent space so the barrel slides along its own muzzle line
                    Transform space = barrel.parent;
                    Vector3 worldKick = -muzzle.forward * _kickDistance;
                    _kick[slot] = space != null ? space.InverseTransformVector(worldKick) : worldKick;
                    _amount[slot] = 1f;
                }
            }

            PulseCore();
            enabled = true;
        }

        private void PulseCore()
        {
            if (_corePulse <= 0f || _phases == null)
            {
                return;
            }

            TowerVisualAnchors anchors = _phases.ActiveAnchors;
            Transform core = anchors != null ? anchors.EffectPoint : null;
            if (core == null || core == anchors.transform || core == transform)
            {
                return;
            }

            if (core != _core)
            {
                RestoreCore();
                _core = core;
                _coreRest = core.localScale;
            }

            _coreAmount = 1f;
        }

        /// <summary>Slot already tracking this barrel, else a free one (its rest pose captured now); -1 when full.</summary>
        private int SlotFor(Transform barrel)
        {
            int free = -1;
            for (int i = 0; i < Slots; i++)
            {
                if (_barrels[i] == barrel)
                {
                    return i;
                }

                if (free < 0 && (_barrels[i] == null || _amount[i] <= 0f))
                {
                    free = i;
                }
            }

            if (free >= 0)
            {
                if (_barrels[free] != null && _barrels[free] != barrel)
                {
                    _barrels[free].localPosition = _rest[free];
                }

                _barrels[free] = barrel;
                _rest[free] = barrel.localPosition;
                _amount[free] = 0f;
            }

            return free;
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            bool busy = false;
            for (int i = 0; i < Slots; i++)
            {
                if (_barrels[i] == null || _amount[i] <= 0f)
                {
                    continue;
                }

                _amount[i] = Mathf.Max(0f, _amount[i] - dt / _recoverTime);
                // fast out, eased return: the barrel snaps back then settles
                float a = _amount[i] * _amount[i];
                _barrels[i].localPosition = _rest[i] + _kick[i] * a;
                busy |= _amount[i] > 0f;
            }

            if (_core != null && _coreAmount > 0f)
            {
                _coreAmount = Mathf.Max(0f, _coreAmount - dt / _corePulseTime);
                float s = 1f + _corePulse * Mathf.Sin(_coreAmount * Mathf.PI * 0.5f) * _coreAmount;
                _core.localScale = _coreRest * s;
                busy |= _coreAmount > 0f;
            }

            if (!busy)
            {
                enabled = false;
            }
        }

        private void RestoreAll()
        {
            for (int i = 0; i < Slots; i++)
            {
                if (_barrels[i] != null)
                {
                    _barrels[i].localPosition = _rest[i];
                }

                _barrels[i] = null;
                _amount[i] = 0f;
            }

            RestoreCore();
        }

        private void RestoreCore()
        {
            if (_core != null)
            {
                _core.localScale = _coreRest;
            }

            _core = null;
            _coreAmount = 0f;
        }

#if UNITY_EDITOR
        public void EditorSetup(TowerAttackController attack, TowerPhaseVisualController phases, float kick, float corePulse)
        {
            _attack = attack;
            _phases = phases;
            _kickDistance = kick;
            _corePulse = corePulse;
        }
#endif
    }
}
