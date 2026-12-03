using AlienDefense.Meta;
using AlienDefense.Towers;
using UnityEngine;

namespace AlienDefense.Player.Cockpit
{
    /// <summary>Shared UFO cockpit assembly (glass canopy, interior, AlienDrive pilot, engine glow) mounted on the UFO
    /// model root of both the in-level UFO_Player and the Profile showcase copy (UFO_ProfilePreview) - one prefab,
    /// PF_UFO_Cockpit, so the two never drift apart.
    ///
    /// Detail: Full (Profile showcase: high-detail pilot mesh, every interior part, 4-bone skinning) or Lite (gameplay:
    /// optimised pilot mesh, tiny parts off, 2-bone skinning). Same look, same pilot, same glass in both.
    /// Equipment: an equipped Seat / Controls part (UfoEquipmentVisual sockets in the cockpit well) replaces the default
    /// seat / control stick, so the cockpit never shows two seats or two sticks. Visual only: no collider, no rigidbody,
    /// nothing gameplay reads.
    ///
    /// Spin: the in-level model root turns slowly (UFOHoverVisual idle spin). The cockpit cancels that spin every frame
    /// (LateUpdate, after the hover wrote its rotation) - only the hull below turns; the pilot, seat, dashboard and the
    /// equipped Seat / Controls sockets keep facing the UFO's flight direction while still following the hover tilt
    /// and bob. The cockpit sits on the hull's measured centre (the supplied hull mesh is off the pivot), so it stays
    /// concentric with the collar while the hull turns.</summary>
    [DisallowMultipleComponent]
    public sealed class UfoCockpitVisual : MonoBehaviour, IVisualOnlyComponent
    {
        public enum Detail { Lite, Full }

        [SerializeField] private Detail _detail = Detail.Lite;
        [SerializeField] private SkinnedMeshRenderer _pilotRenderer;
        [SerializeField] private Mesh _pilotFullMesh;
        [SerializeField] private Mesh _pilotLiteMesh;
        [SerializeField, Tooltip("Tiny interior details shown only in the Full (showcase) detail.")] private GameObject[] _fullOnly = System.Array.Empty<GameObject>();
        [SerializeField] private GameObject _defaultSeat;
        [SerializeField] private GameObject _defaultStick;
        [SerializeField] private UfoPilotAnimationController _pilot;

        private UfoEquipmentVisual _equipment;
        private UFOHoverVisual _hover;
        private bool _followCached;
        private Transform[] _followSockets = System.Array.Empty<Transform>();
        private Vector3[] _followPositions = System.Array.Empty<Vector3>();
        private Quaternion[] _followRotations = System.Array.Empty<Quaternion>();

        public Detail CurrentDetail => _detail;
        public UfoPilotAnimationController Pilot => _pilot;
        public SkinnedMeshRenderer PilotRenderer => _pilotRenderer;

        private void Awake()
        {
            ApplyDetail(_detail);
            _equipment = GetComponentInParent<UfoEquipmentVisual>(true);
            if (_equipment != null) _equipment.VisualChanged += RefreshEquipment;
            RefreshEquipment();
            Transform parent = transform.parent;
            _hover = parent != null ? parent.GetComponent<UFOHoverVisual>() : null; // the spin is on the model root itself
        }

        private void LateUpdate()
        {
            if (_hover != null) Stabilize(_hover.SpinAngle);
        }

        /// <summary>Cancels the model root's idle spin (degrees) on the cockpit and the cockpit equipment sockets. The
        /// hover writes Euler(tilt.x, spin, tilt.z) = spin * tilt; spin * tilt * spin^-1 is the same tilt with no turn,
        /// so the cockpit's up axis always matches the hull's.</summary>
        public void Stabilize(float spinAngle)
        {
            CacheFollowers();
            transform.localRotation = Quaternion.Euler(0f, -spinAngle, 0f);
            for (int i = 0; i < _followSockets.Length; i++)
            {
                if (_followSockets[i] == null) continue;
                _followSockets[i].SetPositionAndRotation(transform.TransformPoint(_followPositions[i]), transform.rotation * _followRotations[i]);
            }
        }

        /// <summary>Once: the Seat / Controls sockets' rest pose relative to the cockpit (both are fixed under the model
        /// root until the first Stabilize).</summary>
        private void CacheFollowers()
        {
            if (_followCached) return;
            _followCached = true;
            if (_equipment == null) _equipment = GetComponentInParent<UfoEquipmentVisual>(true);
            if (_equipment == null) return;
            Transform seat = _equipment.GetSocket(EquipmentSlotType.Seat);
            Transform controls = _equipment.GetSocket(EquipmentSlotType.Controls);
            _followSockets = new[] { seat, controls };
            _followPositions = new Vector3[2];
            _followRotations = new Quaternion[2];
            Quaternion inverse = Quaternion.Inverse(transform.rotation);
            for (int i = 0; i < 2; i++)
            {
                if (_followSockets[i] == null) continue;
                _followPositions[i] = transform.InverseTransformPoint(_followSockets[i].position);
                _followRotations[i] = inverse * _followSockets[i].rotation;
            }
        }

        private void OnDestroy()
        {
            if (_equipment != null) _equipment.VisualChanged -= RefreshEquipment;
        }

        public void ApplyDetail(Detail detail)
        {
            _detail = detail;
            bool full = detail == Detail.Full;
            if (_pilotRenderer != null)
            {
                Mesh mesh = full ? _pilotFullMesh : _pilotLiteMesh;
                if (mesh != null && _pilotRenderer.sharedMesh != mesh) _pilotRenderer.sharedMesh = mesh;
                _pilotRenderer.quality = full ? SkinQuality.Bone4 : SkinQuality.Bone2;
                _pilotRenderer.updateWhenOffscreen = false;
            }

            for (int i = 0; i < _fullOnly.Length; i++)
            {
                if (_fullOnly[i] != null && _fullOnly[i].activeSelf != full) _fullOnly[i].SetActive(full);
            }

            if (_pilot != null) _pilot.SetContext(full ? UfoPilotAnimationController.Context.Profile : UfoPilotAnimationController.Context.Gameplay);
        }

        /// <summary>Equipped seat / controls replace the default ones (no duplicates).</summary>
        public void RefreshEquipment()
        {
            bool seat = _equipment != null && _equipment.GetPart(EquipmentSlotType.Seat) != null;
            bool controls = _equipment != null && _equipment.GetPart(EquipmentSlotType.Controls) != null;
            if (_defaultSeat != null && _defaultSeat.activeSelf == seat) _defaultSeat.SetActive(!seat);
            if (_defaultStick != null && _defaultStick.activeSelf == controls) _defaultStick.SetActive(!controls);
        }

#if UNITY_EDITOR
        public void EditorSetup(Detail detail, SkinnedMeshRenderer pilotRenderer, Mesh full, Mesh lite, GameObject[] fullOnly, GameObject seat, GameObject stick,
            UfoPilotAnimationController pilot)
        {
            _detail = detail;
            _pilotRenderer = pilotRenderer;
            _pilotFullMesh = full;
            _pilotLiteMesh = lite;
            _fullOnly = fullOnly ?? System.Array.Empty<GameObject>();
            _defaultSeat = seat;
            _defaultStick = stick;
            _pilot = pilot;
        }
#endif
    }
}
