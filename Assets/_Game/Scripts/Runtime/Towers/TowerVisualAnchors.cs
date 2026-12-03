using System;
using UnityEngine;

namespace AlienDefense.Towers
{
    /// <summary>On the root of every phase model: the transforms the tower's gameplay needs from that model - the
    /// turret pivot it aims, the muzzles its shots leave from (in firing order) and a point for effects. Read once
    /// when the phase becomes active (TowerPhaseVisualController), never searched for per shot.</summary>
    [DisallowMultipleComponent]
    public sealed class TowerVisualAnchors : MonoBehaviour, IVisualOnlyComponent
    {
        [SerializeField]
        [Tooltip("Turned toward the target on Y. Empty = this phase does not aim (aura / field towers).")]
        private Transform _turretPivot;

        [SerializeField]
        [Tooltip("The turret's local forward (horizontal). +Z for the TD Sci-Fi turrets, -Z for the showcase towers.")]
        private Vector3 _forwardAxis = Vector3.forward;

        [SerializeField]
        [Tooltip("Muzzles in firing order: the first is the main fire point, the rest are the extra barrels.")]
        private Transform[] _muzzles = Array.Empty<Transform>();

        [SerializeField]
        [Tooltip("Optional. Where upgrade bursts and labels appear (the energy core).")]
        private Transform _effectPoint;

        public Transform TurretPivot => _turretPivot;
        public Vector3 ForwardAxis => _forwardAxis;
        public Transform[] Muzzles => _muzzles;
        public Transform PrimaryMuzzle => _muzzles != null && _muzzles.Length > 0 ? _muzzles[0] : null;
        public Transform EffectPoint => _effectPoint != null ? _effectPoint : transform;

#if UNITY_EDITOR
        public void EditorSetup(Transform turretPivot, Vector3 forwardAxis, Transform[] muzzles, Transform effectPoint)
        {
            _turretPivot = turretPivot;
            _forwardAxis = forwardAxis;
            _muzzles = muzzles ?? Array.Empty<Transform>();
            _effectPoint = effectPoint;
        }
#endif
    }
}
