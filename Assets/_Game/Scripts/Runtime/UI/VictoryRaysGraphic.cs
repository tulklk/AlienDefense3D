using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI
{
    /// <summary>A fan of soft light rays drawn as one procedural UI mesh (no texture, no particle system): each ray is
    /// a thin quad from near the centre out to a pointed tip, bright at the root and fading to nothing at the end.
    /// Long and short rays alternate, with a little deterministic variation so the fan does not look stamped.
    ///
    /// The mesh is built once (sizes come from the RectTransform); rotation and brightness are animated from outside
    /// through the transform and CanvasRenderer alpha, so animating it never rebuilds the geometry.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class VictoryRaysGraphic : MaskableGraphic
    {
        [SerializeField, Range(4, 32)]
        private int _rayCount = 12;

        [SerializeField, Range(0f, 0.4f)]
        [Tooltip("Where the rays start, as a fraction of the radius (they fade in from there).")]
        private float _innerRadius = 0.06f;

        [SerializeField, Range(0.2f, 1f)]
        [Tooltip("Length of the short rays relative to the long ones.")]
        private float _shortRayLength = 0.68f;

        [SerializeField, Range(1f, 30f)]
        [Tooltip("Angular width of a ray at its widest, in degrees.")]
        private float _rayWidth = 11f;

        [SerializeField, Range(0f, 1f)]
        [Tooltip("Width at the root relative to the widest point (rays flare out a little, then taper to the tip).")]
        private float _rootWidth = 0.35f;

        [SerializeField]
        private Color _tipColor = new Color(1f, 0.85f, 0.4f, 0f);

        [SerializeField, Range(0, 9999)]
        [Tooltip("Seed for the small length / width variation between rays.")]
        private int _seed = 7;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect rect = rectTransform.rect;
            float radius = Mathf.Min(rect.width, rect.height) * 0.5f;
            if (radius <= 0f || _rayCount <= 0)
            {
                return;
            }

            Vector2 centre = rect.center;
            Color32 root = color;
            Color32 mid = Color.Lerp(color, _tipColor, 0.45f);
            Color32 tip = _tipColor;
            float step = 360f / _rayCount;
            for (int i = 0; i < _rayCount; i++)
            {
                float jitter = Hash(i) - 0.5f; // -0.5 .. 0.5
                float length = radius * (i % 2 == 0 ? 1f : _shortRayLength) * (1f + jitter * 0.12f);
                float width = _rayWidth * (1f + jitter * 0.3f) * (i % 2 == 0 ? 1f : 0.8f);
                float angle = i * step + jitter * step * 0.15f;
                float r0 = radius * _innerRadius;
                float rMid = Mathf.Lerp(r0, length, 0.45f);

                int start = vh.currentVertCount;
                vh.AddVert(centre + Polar(angle - width * _rootWidth * 0.5f, r0), root, Vector4.zero);
                vh.AddVert(centre + Polar(angle + width * _rootWidth * 0.5f, r0), root, Vector4.zero);
                vh.AddVert(centre + Polar(angle - width * 0.5f, rMid), mid, Vector4.zero);
                vh.AddVert(centre + Polar(angle + width * 0.5f, rMid), mid, Vector4.zero);
                vh.AddVert(centre + Polar(angle, length), tip, Vector4.zero);
                vh.AddTriangle(start, start + 2, start + 3);
                vh.AddTriangle(start, start + 3, start + 1);
                vh.AddTriangle(start + 2, start + 4, start + 3);
            }
        }

        private float Hash(int i)
        {
            uint h = (uint)(i * 374761393 + _seed * 668265263);
            h = (h ^ (h >> 13)) * 1274126177u;
            return (h ^ (h >> 16)) / (float)uint.MaxValue;
        }

        private static Vector2 Polar(float degrees, float radius)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
        }

        public override bool Raycast(Vector2 sp, Camera eventCamera)
        {
            return false; // decoration: never blocks a button
        }

#if UNITY_EDITOR
        public void EditorSetup(int rayCount, float shortRayLength, float rayWidth, Color rootColor, Color tipColor, int seed)
        {
            _rayCount = rayCount;
            _shortRayLength = shortRayLength;
            _rayWidth = rayWidth;
            color = rootColor;
            _tipColor = tipColor;
            _seed = seed;
            raycastTarget = false;
            SetVerticesDirty();
        }
#endif
    }
}
