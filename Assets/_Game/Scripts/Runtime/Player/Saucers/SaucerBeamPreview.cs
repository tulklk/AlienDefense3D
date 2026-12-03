using AlienDefense.Meta.Saucers;
using AlienDefense.Towers;
using UnityEngine;

namespace AlienDefense.Player.Saucers
{
    /// <summary>Hangar-only tractor beam preview on the menu UFO (UFO_ProfilePreview): a copy of the gameplay beam's
    /// cone + ground glow (same meshes / materials / proportions, built by Editor menu 54) tinted with the selected
    /// saucer's SaucerBeamProfile through MaterialPropertyBlocks, plus a copy of the level capture ring (tinted
    /// too) and that profile's rarity layers (theme particles, ring rim / aura / seals, ring-edge particles)
    /// instantiated while shown. Hidden by default; the Hangar shows it for the SELECTED saucer and hides
    /// it on close - equipment is never touched. Unscaled time (menus). Visual only.</summary>
    [DisallowMultipleComponent]
    public sealed class SaucerBeamPreview : MonoBehaviour, IVisualOnlyComponent
    {
        private static readonly int BeamColorId = Shader.PropertyToID("_BeamColor");
        private static readonly int CoreColorId = Shader.PropertyToID("_CoreColor");
        private static readonly int FlowColorId = Shader.PropertyToID("_FlowColor");
        private static readonly int FlowSpeedId = Shader.PropertyToID("_FlowSpeed");
        private static readonly int FlowDensityId = Shader.PropertyToID("_FlowDensity");
        private static readonly int PulseSpeedId = Shader.PropertyToID("_PulseSpeed");
        private static readonly int PulseAmountId = Shader.PropertyToID("_PulseAmount");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        [SerializeField] private GameObject _root;
        [SerializeField] private MeshRenderer _cone;
        [SerializeField] private MeshRenderer _groundGlow;
        [SerializeField, Tooltip("Copy of the level capture ring (RingDisc quad). Tinted with the profile's Ring colour; the rim / aura / seal layers lie on it.")]
        private MeshRenderer _ring;
        [SerializeField, Tooltip("Ring rim radius (beam units) the ring-edge particles' radius fractions apply to.")]
        private float _ringRadius = 2f;
        [SerializeField] private Transform _fxAnchor;
        [SerializeField, Tooltip("Visual beam radius the theme particles' radius fractions apply to (beam units).")]
        private float _radius = 1.6f;
        [SerializeField, Range(0f, 1f)] private float _alpha = 0.55f;

        private MaterialPropertyBlock _block;
        private GameObject _fx;
        private GameObject _ringFx;
        private readonly System.Collections.Generic.List<BeamGroundLayer> _layers = new System.Collections.Generic.List<BeamGroundLayer>(4);

        public bool IsShown => _root != null && _root.activeSelf;
        public GameObject ThemeFxInstance => _fx;
        public GameObject RingFxInstance => _ringFx;
        public System.Collections.Generic.IReadOnlyList<BeamGroundLayer> GroundLayers => _layers;

        /// <summary>Shows the beam of <paramref name="profile"/> (null / disabled = the default green beam).</summary>
        public void Show(SaucerBeamProfile profile)
        {
            Clear();
            if (_root == null) return;
            _root.SetActive(true);
            _block ??= new MaterialPropertyBlock();
            bool custom = profile != null && profile.Enabled;
            if (_cone != null)
            {
                _cone.GetPropertyBlock(_block);
                _block.Clear();
                Material shared = _cone.sharedMaterial;
                Color beam = custom ? profile.Beam : shared != null && shared.HasProperty(BeamColorId) ? shared.GetColor(BeamColorId) : Color.green;
                beam.a *= _alpha;
                _block.SetColor(BeamColorId, beam);
                if (custom)
                {
                    _block.SetColor(CoreColorId, profile.Core);
                    _block.SetColor(FlowColorId, profile.Flow);
                    _block.SetFloat(FlowSpeedId, profile.FlowSpeed);
                    _block.SetFloat(FlowDensityId, profile.FlowDensity);
                    _block.SetFloat(PulseSpeedId, profile.PulseSpeed);
                    _block.SetFloat(PulseAmountId, profile.PulseAmount);
                }

                _cone.SetPropertyBlock(_block);
            }

            if (_groundGlow != null)
            {
                if (custom)
                {
                    _groundGlow.GetPropertyBlock(_block);
                    _block.Clear();
                    Color glow = profile.GroundGlow;
                    glow.a = Mathf.Max(glow.a, 0.3f);
                    _block.SetColor(BaseColorId, glow);
                    _block.SetColor(ColorId, glow);
                    _groundGlow.SetPropertyBlock(_block);
                }
                else
                {
                    _groundGlow.SetPropertyBlock(null);
                }
            }

            if (_ring != null)
            {
                if (custom)
                {
                    _ring.GetPropertyBlock(_block);
                    _block.Clear();
                    _block.SetColor(BaseColorId, profile.Ring);
                    _block.SetColor(ColorId, profile.Ring);
                    _ring.SetPropertyBlock(_block);
                }
                else
                {
                    _ring.SetPropertyBlock(null);
                }
            }

            if (!custom) return;
            if (profile.ThemeFx != null && _fxAnchor != null)
            {
                _fx = Instantiate(profile.ThemeFx, _fxAnchor, false);
                _fx.name = "BeamThemeFxPreview";
                SetLayer(_fx.transform, gameObject.layer);
                foreach (ParticleSystem ps in _fx.GetComponentsInChildren<ParticleSystem>(true))
                {
                    ParticleSystem.ShapeModule shape = ps.shape;
                    shape.radius = Mathf.Max(0.05f, shape.radius * _radius);
                    ParticleSystem.MainModule main = ps.main;
                    main.useUnscaledTime = true;
                }
            }

            if (profile.RingFx != null && _ring != null)
            {
                _ringFx = Instantiate(profile.RingFx, _ring.transform.parent, false);
                _ringFx.name = "BeamRingFxPreview";
                _ringFx.transform.localPosition = _ring.transform.localPosition + Vector3.up * 0.03f;
                SetLayer(_ringFx.transform, gameObject.layer);
                foreach (ParticleSystem ps in _ringFx.GetComponentsInChildren<ParticleSystem>(true))
                {
                    ParticleSystem.ShapeModule shape = ps.shape;
                    shape.radius = Mathf.Max(0.05f, shape.radius * _ringRadius);
                    ParticleSystem.MainModule main = ps.main;
                    main.useUnscaledTime = true;
                }
            }

            // Same layers, same fractions as the battle ring (UFOTractorBeamVisual.ApplyProfile).
            Renderer disc = _ring != null ? _ring : _groundGlow;
            const float rim = 0.9f;
            Add(BeamGroundLayer.Create(disc, profile.Aura, "BeamRingAuraPreview", 1f, 0.004f, 0f, profile.AuraPulse, 0.45f, 1, true));
            Add(BeamGroundLayer.Create(disc, profile.Rim, "BeamRingRimPreview", 1f, 0.008f, profile.RimSpin, 0f, 0f, 2, true));
            Add(BeamGroundLayer.Create(disc, profile.Seal, "BeamSealPreview", 0.86f * rim, 0.012f, profile.SealSpin, 0f, 0f, 3, true));
            Add(BeamGroundLayer.Create(disc, profile.SealInner, "BeamSealInnerPreview", 0.5f * rim, 0.016f, -profile.SealSpin * 1.6f, 0f, 0f, 4, true));
        }

        private void Add(BeamGroundLayer layer)
        {
            if (layer != null) _layers.Add(layer);
        }

        public void Hide()
        {
            Clear();
            if (_root != null) _root.SetActive(false);
        }

        private void Clear()
        {
            if (_fx != null) DestroyObject(_fx);
            if (_ringFx != null) DestroyObject(_ringFx);
            foreach (BeamGroundLayer layer in _layers)
            {
                if (layer != null) DestroyObject(layer.gameObject);
            }

            _layers.Clear();
            _fx = null;
            _ringFx = null;
        }

        private static void DestroyObject(GameObject go)
        {
            if (Application.isPlaying) Destroy(go);
            else DestroyImmediate(go);
        }

        /// <summary>Editor captures: poses the theme particles at <paramref name="time"/> seconds.</summary>
        public void Simulate(float time)
        {
            if (_fx != null)
            {
                foreach (ParticleSystem ps in _fx.GetComponentsInChildren<ParticleSystem>(true)) ps.Simulate(time, false, true, true);
            }

            if (_ringFx != null)
            {
                foreach (ParticleSystem ps in _ringFx.GetComponentsInChildren<ParticleSystem>(true)) ps.Simulate(time, false, true, true);
            }

            foreach (BeamGroundLayer layer in _layers)
            {
                if (layer != null) layer.Pose(time);
            }
        }

        private static void SetLayer(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            for (int i = 0; i < t.childCount; i++) SetLayer(t.GetChild(i), layer);
        }

#if UNITY_EDITOR
        public void EditorSetup(GameObject root, MeshRenderer cone, MeshRenderer groundGlow, MeshRenderer ring, float ringRadius, Transform fxAnchor, float radius)
        {
            _ring = ring;
            _ringRadius = ringRadius;
            _root = root;
            _cone = cone;
            _groundGlow = groundGlow;
            _fxAnchor = fxAnchor;
            _radius = radius;
        }
#endif
    }
}
