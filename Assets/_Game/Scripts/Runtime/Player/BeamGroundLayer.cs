using AlienDefense.Towers;
using UnityEngine;

namespace AlienDefense.Player
{
    /// <summary>One decorative layer drawn over the tractor beam's ground ring (rotating rim, aura, seal), created
    /// by UFOTractorBeamVisual (battle) and SaucerBeamPreview (Hangar) from the equipped / selected saucer's
    /// SaucerBeamProfile. It is a child of the ring's own disc renderer, so it lies flat in the same plane, follows
    /// the ring onto the terrain and breathes with its pulse. It spins around the disc's normal and can fade its
    /// alpha in and out through a MaterialPropertyBlock (the shared material is never modified). Visual only: no
    /// collider, no light, no gameplay reference.</summary>
    [DisallowMultipleComponent]
    public sealed class BeamGroundLayer : MonoBehaviour, IVisualOnlyComponent
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private Vector3 _axis = Vector3.up;
        private Quaternion _baseRotation = Quaternion.identity;
        private float _spin;
        private float _pulse;
        private float _pulseSpeed;
        private bool _unscaledTime;
        private Color _color = Color.white;
        private Renderer _renderer;
        private MaterialPropertyBlock _block;

        public float Spin => _spin;
        public float Pulse => _pulse;

        /// <summary>Creates a flat layer on <paramref name="disc"/> (the ring's textured quad/disc).
        /// <paramref name="fraction"/> is the layer's size relative to the disc (1 = same size: a texture drawn
        /// like the ring then lands exactly on the ring). <paramref name="lift"/> (world metres) keeps it above the
        /// ring so the layers never z-fight. Returns null if either input is missing.</summary>
        public static BeamGroundLayer Create(Renderer disc, Material material, string name, float fraction, float lift,
            float spin, float pulse = 0f, float pulseSpeed = 0.5f, int sortingOffset = 1, bool unscaledTime = false)
        {
            if (disc == null || material == null)
            {
                return null;
            }

            MeshFilter source = disc.GetComponent<MeshFilter>();
            if (source == null || source.sharedMesh == null)
            {
                return null;
            }

            var go = new GameObject(name);
            go.layer = disc.gameObject.layer;
            Transform t = go.transform;
            t.SetParent(disc.transform, false);
            t.localScale = Vector3.one * fraction;
            t.position = disc.transform.position + Vector3.up * lift;

            go.AddComponent<MeshFilter>().sharedMesh = source.sharedMesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            r.sortingOrder = disc.sortingOrder + sortingOffset;

            BeamGroundLayer layer = go.AddComponent<BeamGroundLayer>();
            // The disc's normal in its own space (a Quad lying flat through a 90-degree X turn has it on local Z,
            // a Y-up disc mesh on local Y): spinning about it keeps the layer flat whichever mesh the ring uses.
            Vector3 axis = disc.transform.InverseTransformDirection(Vector3.up);
            layer._axis = axis.sqrMagnitude > 0.0001f ? axis.normalized : Vector3.up;
            layer._baseRotation = Quaternion.identity;
            layer._spin = spin;
            layer._pulse = Mathf.Clamp01(pulse);
            layer._pulseSpeed = pulseSpeed;
            layer._unscaledTime = unscaledTime;
            layer._renderer = r;
            layer._color = material.HasProperty(BaseColorId) ? material.GetColor(BaseColorId) : Color.white;
            layer.Pose(0f);
            return layer;
        }

        private void Update()
        {
            Pose(_unscaledTime ? Time.unscaledTime : Time.time);
        }

        /// <summary>Sets the spin angle and alpha for time <paramref name="time"/> (also used by Editor captures).</summary>
        public void Pose(float time)
        {
            if (_spin != 0f)
            {
                transform.localRotation = Quaternion.AngleAxis(time * _spin, _axis) * _baseRotation;
            }

            if (_pulse > 0f && _renderer != null)
            {
                _block ??= new MaterialPropertyBlock();
                float wave = 0.5f + 0.5f * Mathf.Sin(time * _pulseSpeed * Mathf.PI * 2f);
                Color c = _color;
                c.a *= 1f - _pulse * wave;
                _block.SetColor(BaseColorId, c);
                _block.SetColor(ColorId, c);
                _renderer.SetPropertyBlock(_block);
            }
        }
    }
}
