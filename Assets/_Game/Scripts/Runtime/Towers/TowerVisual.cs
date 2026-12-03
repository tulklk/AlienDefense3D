using AlienDefense.Enemies;
using UnityEngine;

namespace AlienDefense.Towers
{
    /// <summary>Rotates the turret pivot toward the current target on the Y axis only. Deals no damage.</summary>
    public sealed class TowerVisual : MonoBehaviour
    {
        [SerializeField]
        private Transform _turretPivot;

        [SerializeField]
        [Tooltip("The turret model's local forward direction. Must be horizontal (Y = 0).")]
        private Vector3 _forwardAxis = Vector3.forward;

        [SerializeField]
        [Tooltip("Optional. Fired via PlayMuzzleFlash on each attack.")]
        private ParticleSystem _muzzleFlash;

        private float _rotationSpeed = 360f;

        public Transform TurretPivot => _turretPivot;

        /// <summary>Points the aiming at another model's turret (a new visual phase). The new pivot takes over the old
        /// one's world heading, so a tower that was tracking an enemy keeps facing it instead of snapping back to its
        /// rest angle and turning again.</summary>
        public void SetTurret(Transform pivot, Vector3 forwardAxis)
        {
            Transform previous = _turretPivot;
            Vector3 previousAxis = _forwardAxis;
            _turretPivot = pivot;
            _forwardAxis = forwardAxis.sqrMagnitude > 0.0001f ? forwardAxis : Vector3.forward;
            if (previous == null || pivot == null || previous == pivot)
            {
                return;
            }

            Vector3 heading = previous.rotation * previousAxis;
            heading.y = 0f;
            if (heading.sqrMagnitude < 0.0001f)
            {
                return;
            }

            Quaternion axisCorrection = AxisCorrection(_forwardAxis);
            pivot.rotation = Quaternion.LookRotation(heading.normalized, Vector3.up) * axisCorrection;
        }

        /// <summary>Rotation that maps the model's forward axis onto +Z by turning around the VERTICAL axis only.
        /// Quaternion.FromToRotation picks an arbitrary axis for opposite vectors, so models facing -Z (every showcase /
        /// collection tower) were rolled 180 degrees - upside down, turret and rockets buried in the base - as soon
        /// as they aimed.</summary>
        public static Quaternion AxisCorrection(Vector3 forwardAxis)
        {
            Vector3 flat = new Vector3(forwardAxis.x, 0f, forwardAxis.z);
            if (flat.sqrMagnitude < 0.0001f)
            {
                return Quaternion.FromToRotation(forwardAxis, Vector3.forward); // vertical axis: nothing better to keep
            }

            return Quaternion.Inverse(Quaternion.LookRotation(flat.normalized, Vector3.up));
        }

        public void SetRotationSpeed(float rotationSpeed)
        {
            _rotationSpeed = Mathf.Max(0f, rotationSpeed);
        }

        public void Tick(float deltaTime, EnemyController target)
        {
            if (_turretPivot == null || target == null)
            {
                return;
            }

            Vector3 toTarget = target.AimPoint.position - _turretPivot.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude < 0.0001f)
            {
                return;
            }

            Quaternion lookRotation = Quaternion.LookRotation(toTarget.normalized, Vector3.up);
            Quaternion axisCorrection = AxisCorrection(_forwardAxis);
            Quaternion targetRotation = lookRotation * axisCorrection;

            _turretPivot.rotation = Quaternion.RotateTowards(_turretPivot.rotation, targetRotation, _rotationSpeed * deltaTime);
        }

        public void PlayMuzzleFlash()
        {
            if (_muzzleFlash != null)
            {
                _muzzleFlash.Play();
            }
        }
    }
}
