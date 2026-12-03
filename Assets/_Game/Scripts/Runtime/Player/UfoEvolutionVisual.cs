using System.Collections.Generic;
using AlienDefense.Meta.Evolution;
using UnityEngine;

namespace AlienDefense.Player
{
    /// <summary>Shows the UFO's evolution stage on its model: scales the model root (UfoEvolutionData.VisualScale)
    /// and adds the stage's accent parts (rings, fins, cannons). Accent prefabs are authored for a UFO of radius 1
    /// centred on the origin; they are fitted to the real model (its measured horizontal radius) and take its layer.
    /// The UFO's own materials are never touched, so its identity colours stay as they are. An optional full model
    /// replacement hides the original renderers and shows the stage's model instead.
    ///
    /// Used on the in-level UFO (UFO_Player, applied once at level start) and on the menu preview copy.</summary>
    [DisallowMultipleComponent]
    public sealed class UfoEvolutionVisual : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("The UFO's visible body (UFO_Player/ufo).")]
        private Transform _modelRoot;

        private readonly List<Renderer> _baseRenderers = new List<Renderer>();
        private Vector3 _baseScale = Vector3.one;
        private Vector3 _modelCenter;
        private float _modelRadius = 1f;
        private bool _measured;
        private GameObject _accentInstance;
        private GameObject _modelInstance;

        public Transform ModelRoot => _modelRoot;

        public UfoEvolutionData Applied { get; private set; }

        /// <summary>Raised after the parts changed (occlusion fade re-reads its renderers).</summary>
        public event System.Action VisualChanged;

        public void SetModelRoot(Transform modelRoot)
        {
            _modelRoot = modelRoot;
            _measured = false;
        }

        /// <summary>Shows <paramref name="evolution"/> (null = the plain starting UFO).</summary>
        public void Apply(UfoEvolutionData evolution)
        {
            if (_modelRoot == null)
            {
                return;
            }

            EnsureMeasured();
            ClearParts();
            Applied = evolution;

            float scale = evolution != null ? evolution.VisualScale : 1f;
            _modelRoot.localScale = _baseScale * scale;

            if (evolution != null && evolution.ModelPrefab != null)
            {
                SetBaseRenderersVisible(false);
                _modelInstance = Spawn(evolution.ModelPrefab, "EvolutionModel");
            }

            if (evolution != null && evolution.AccentPrefab != null)
            {
                _accentInstance = Spawn(evolution.AccentPrefab, "EvolutionAccent");
            }

            VisualChanged?.Invoke();
        }

        private GameObject Spawn(GameObject prefab, string name)
        {
            GameObject instance = Instantiate(prefab, _modelRoot, false);
            instance.name = name;
            Transform t = instance.transform;
            t.localPosition = _modelCenter;
            t.localRotation = Quaternion.identity;
            t.localScale = Vector3.one * _modelRadius;
            SetLayerRecursive(t, _modelRoot.gameObject.layer);
            return instance;
        }

        private void ClearParts()
        {
            if (_accentInstance != null)
            {
                _accentInstance.SetActive(false); // Destroy waits for the end of the frame; hide it now
                Destroy(_accentInstance);
                _accentInstance = null;
            }

            if (_modelInstance != null)
            {
                _modelInstance.SetActive(false);
                Destroy(_modelInstance);
                _modelInstance = null;
            }

            SetBaseRenderersVisible(true);
        }

        private void SetBaseRenderersVisible(bool visible)
        {
            for (int i = 0; i < _baseRenderers.Count; i++)
            {
                if (_baseRenderers[i] != null)
                {
                    _baseRenderers[i].forceRenderingOff = !visible;
                }
            }
        }

        /// <summary>Once: the base scale and the model's centre / horizontal radius in model-root space, from its
        /// meshes (so tilt, spin or a scaled parent never skew the measurement).</summary>
        private void EnsureMeasured()
        {
            if (_measured)
            {
                return;
            }

            _measured = true;
            _baseScale = _modelRoot.localScale;
            _baseRenderers.Clear();

            bool has = false;
            Bounds bounds = default;
            Matrix4x4 toRoot = _modelRoot.worldToLocalMatrix;
            MeshFilter[] filters = _modelRoot.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < filters.Length; i++)
            {
                MeshFilter filter = filters[i];
                Renderer renderer = filter.GetComponent<Renderer>();
                if (filter.sharedMesh == null || renderer == null || renderer is ParticleSystemRenderer || IsEffect(filter.transform))
                {
                    continue;
                }

                _baseRenderers.Add(renderer);
                Matrix4x4 m = toRoot * filter.transform.localToWorldMatrix;
                Bounds local = filter.sharedMesh.bounds;
                Vector3 c = local.center;
                Vector3 e = local.extents;
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 p = c + new Vector3((corner & 1) == 0 ? -e.x : e.x, (corner & 2) == 0 ? -e.y : e.y, (corner & 4) == 0 ? -e.z : e.z);
                    Vector3 q = m.MultiplyPoint3x4(p);
                    if (!has)
                    {
                        bounds = new Bounds(q, Vector3.zero);
                        has = true;
                    }
                    else
                    {
                        bounds.Encapsulate(q);
                    }
                }
            }

            // the cockpit is not measured, but a full model replacement still hides it with the hull
            foreach (Cockpit.UfoCockpitVisual cockpit in _modelRoot.GetComponentsInChildren<Cockpit.UfoCockpitVisual>(true))
            {
                _baseRenderers.AddRange(cockpit.GetComponentsInChildren<Renderer>(true));
            }

            if (has)
            {
                _modelCenter = bounds.center;
                _modelRadius = Mathf.Max(0.01f, Mathf.Max(bounds.extents.x, bounds.extents.z));
            }
        }

        /// <summary>Thruster / takeoff beam / glow meshes that live under the model root but are not the hull (same
        /// name rules as UFOOcclusionFade) - measuring them would push the accents off the hull.</summary>
        private bool IsEffect(Transform t)
        {
            for (; t != null && t != _modelRoot; t = t.parent)
            {
                string n = t.name;
                if (n.Contains("Beam") || n.Contains("Thruster") || n.Contains("Takeoff") || n.Contains("VFX")
                    || n.Contains("Shadow") || n.Contains("Glow") || n.Contains("Indicator")
                    || n.Contains("EquipmentSockets") // equipped parts (UfoEquipmentVisual) are not the hull
                    || n.Contains("Cockpit") // glass canopy + pilot (UfoCockpitVisual): accents keep fitting the hull alone
                    || n.Contains("Saucer")) // Galactic Saucer hulls (SaucerVisual) are not the original hull
                {
                    return true;
                }
            }

            return false;
        }

        private static void SetLayerRecursive(Transform root, int layer)
        {
            root.gameObject.layer = layer;
            for (int i = 0; i < root.childCount; i++)
            {
                SetLayerRecursive(root.GetChild(i), layer);
            }
        }
    }
}
