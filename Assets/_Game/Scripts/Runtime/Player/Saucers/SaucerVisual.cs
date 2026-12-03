using System.Collections.Generic;
using AlienDefense.Meta.Saucers;
using AlienDefense.Player.Cockpit;
using AlienDefense.Towers;
using UnityEngine;

namespace AlienDefense.Player.Saucers
{
    /// <summary>Shows a saucer of the Galactic Saucer Collection on a UFO model root: the in-level UFO_Player "ufo" and
    /// the menu preview copy (UFO_ProfilePreview: Profile, Inventory, Hangar). The default saucer is the original hull;
    /// any other saucer hides the original hull's renderers (never destroys them) and mounts its own hull prefab on
    /// the hull centre, retints the shared cockpit glass and reshapes the canopy. The cockpit, the AlienDrive pilot,
    /// equipment sockets, the tractor beam and every gameplay component stay exactly where they are.
    ///
    /// Showcase (menus): unscaled-time motion, every effect. Gameplay: scaled time, theme particles halved (off on the
    /// lowest quality level). Directional hulls (StabilizeHull) cancel the UFOHoverVisual idle spin like the cockpit.</summary>
    [DisallowMultipleComponent]
    public sealed class SaucerVisual : MonoBehaviour, IVisualOnlyComponent
    {
        public const string HullName = "SaucerHull";

        [SerializeField, Tooltip("The original UFO hull (its renderers are hidden while another saucer is shown).")]
        private Transform _baseHull;
        [SerializeField] private UfoCockpitVisual _cockpit;
        [SerializeField, Tooltip("The original glass material (default saucer).")]
        private Material _defaultGlass;
        [SerializeField, Tooltip("Hull centre in model-root space (the original hull mesh is off its pivot).")]
        private Vector3 _hullCenter;
        [SerializeField] private float _canopyBase = -0.128f;

        private readonly List<Renderer> _baseRenderers = new List<Renderer>();
        private GameObject _hull;
        private UFOHoverVisual _hover;
        private bool _stabilize;
        private bool _cached;

        public SaucerDefinition Current { get; private set; }
        public GameObject HullInstance => _hull;
        public bool IsShowcase { get; private set; }

        /// <summary>Raised after the shown saucer changed (occlusion fade re-reads its renderers).</summary>
        public event System.Action Applied;

        private void Cache()
        {
            if (_cached) return;
            _cached = true;
            if (_baseHull != null) _baseHull.GetComponentsInChildren(true, _baseRenderers);
            _hover = GetComponent<UFOHoverVisual>();
            if (_cockpit == null) _cockpit = GetComponentInChildren<UfoCockpitVisual>(true);
        }

        /// <summary>Shows <paramref name="saucer"/> (null = the original UFO). No-op when it is already shown in the same mode.</summary>
        public void Apply(SaucerDefinition saucer, bool showcase)
        {
            Cache();
            if (saucer == Current && showcase == IsShowcase && (_hull != null || saucer == null || saucer.HullPrefab == null)) return;
            ClearHull();
            Current = saucer;
            IsShowcase = showcase;
            bool spawn = saucer != null && saucer.HullPrefab != null;
            bool custom = spawn && !saucer.KeepBaseHull; // the default saucer's prefab is an overlay on the original hull
            for (int i = 0; i < _baseRenderers.Count; i++)
            {
                if (_baseRenderers[i] != null) _baseRenderers[i].forceRenderingOff = custom;
            }

            SetEvolutionAccentsVisible(!custom);
            ApplyCockpit(saucer);
            _stabilize = spawn && saucer.StabilizeHull && _hover != null;
            if (spawn)
            {
                _hull = Instantiate(saucer.HullPrefab, transform, false);
                _hull.name = HullName;
                _hull.transform.localPosition = _hullCenter;
                _hull.transform.localRotation = Quaternion.identity;
                _hull.transform.localScale = Vector3.one;
                SetLayer(_hull.transform, gameObject.layer);
                ConfigureEffects(showcase);
            }

            Applied?.Invoke();
        }

        private void LateUpdate()
        {
            if (_stabilize && _hull != null && _hover != null)
            {
                _hull.transform.localRotation = Quaternion.Euler(0f, -_hover.SpinAngle, 0f); // after UFOHoverVisual.Update
            }
        }

        private void ApplyCockpit(SaucerDefinition saucer)
        {
            if (_cockpit == null) return;
            Transform canopy = _cockpit.transform.Find("Canopy");
            if (canopy != null)
            {
                Vector3 s = saucer != null ? saucer.CanopyScale : Vector3.one;
                if (s.x <= 0f || s.y <= 0f || s.z <= 0f) s = Vector3.one;
                canopy.localScale = s;
                canopy.localPosition = new Vector3(0f, _canopyBase * (1f - s.y), 0f); // scale about the collar, not the pivot
                Transform glass = canopy.Find("CockpitGlass");
                Renderer r = glass != null ? glass.GetComponent<Renderer>() : null;
                if (r != null)
                {
                    Material m = saucer != null && saucer.GlassMaterial != null ? saucer.GlassMaterial : _defaultGlass;
                    if (m != null) r.sharedMaterial = m;
                }
            }
        }

        private void ConfigureEffects(bool showcase)
        {
            foreach (SaucerPartAnimator animator in _hull.GetComponentsInChildren<SaucerPartAnimator>(true)) animator.SetShowcase(showcase);
            if (showcase) return;
            bool lowest = QualitySettings.GetQualityLevel() == 0;
            foreach (ParticleSystem ps in _hull.GetComponentsInChildren<ParticleSystem>(true))
            {
                if (lowest)
                {
                    ps.gameObject.SetActive(false); // lowest quality: the hull, glass and pilot carry the identity
                    continue;
                }

                ParticleSystem.MainModule main = ps.main;
                main.maxParticles = Mathf.Max(2, main.maxParticles / 2);
                ParticleSystem.EmissionModule emission = ps.emission;
                emission.rateOverTimeMultiplier *= 0.5f;
            }

            foreach (Transform t in _hull.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.StartsWith("ShowcaseOnly")) t.gameObject.SetActive(false);
            }
        }

        private void ClearHull()
        {
            if (_hull == null) return;
            _hull.SetActive(false);
            if (Application.isPlaying) Destroy(_hull);
            else DestroyImmediate(_hull);
            _hull = null;
        }

        private void SetEvolutionAccentsVisible(bool visible)
        {
            for (int i = 0; i < transform.childCount; i++)
            {
                Transform c = transform.GetChild(i);
                if (!c.name.StartsWith("EvolutionAccent")) continue;
                foreach (Renderer r in c.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = !visible;
            }
        }

        /// <summary>Evolution accents rebuilt after a saucer was applied (the evolution panel) stay hidden on custom hulls.</summary>
        public void Reassert() => SetEvolutionAccentsVisible(Current == null || Current.HullPrefab == null || Current.KeepBaseHull);

        private static void SetLayer(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            for (int i = 0; i < t.childCount; i++) SetLayer(t.GetChild(i), layer);
        }

#if UNITY_EDITOR
        public void EditorSetup(Transform baseHull, UfoCockpitVisual cockpit, Material defaultGlass, Vector3 hullCenter, float canopyBase)
        {
            _baseHull = baseHull;
            _cockpit = cockpit;
            _defaultGlass = defaultGlass;
            _hullCenter = hullCenter;
            _canopyBase = canopyBase;
        }
#endif
    }
}
