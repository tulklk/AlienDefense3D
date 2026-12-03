using UnityEngine;

namespace AlienDefense.Player
{
    /// <summary>Cosmetic idle motion for an equipment part (an anti-gravity ring turning, a reactor core spinning).
    /// Visual only, a few per UFO at most; unscaled time so it keeps moving under the paused menu clock.</summary>
    public sealed class UfoEquipmentSpin : MonoBehaviour
    {
        [SerializeField]
        private Vector3 _axis = Vector3.up;

        [SerializeField]
        private float _degreesPerSecond = 45f;

        private void Update()
        {
            transform.Rotate(_axis, _degreesPerSecond * Time.unscaledDeltaTime, Space.Self);
        }

        public void Configure(Vector3 axis, float degreesPerSecond)
        {
            _axis = axis;
            _degreesPerSecond = degreesPerSecond;
        }
    }
}
