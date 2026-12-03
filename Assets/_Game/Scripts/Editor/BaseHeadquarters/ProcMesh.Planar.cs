using System;
using System.Collections.Generic;
using UnityEngine;

namespace AlienDefense.EditorTools.TowerModels
{
    /// <summary>Textured flat pieces for the UFO Base headquarters. The kit's caps and flat polygons carry placeholder
    /// UVs (they are meant for flat colour materials); these helpers give real, undistorted UVs so trim / floor /
    /// screen textures land exactly where they are drawn. Editor only.</summary>
    public sealed partial class ProcMesh
    {
        /// <summary>Upward disc at y = 0, planar UVs: the disc of radius <paramref name="uvRadius"/> maps to 0..1.</summary>
        public void PlanarDisc(Material material, float radius, int segments, float uvRadius = -1f)
        {
            PlanarAnnulus(material, 0f, radius, segments, uvRadius);
        }

        /// <summary>Upward flat ring (or disc when inner = 0) at y = 0 with planar UVs centred on the origin.</summary>
        public void PlanarAnnulus(Material material, float inner, float outer, int segments, float uvRadius = -1f)
        {
            List<int> list = Sub(material);
            float uvR = uvRadius > 0f ? uvRadius : outer;
            Vector2 Uv(Vector3 p) => new Vector2(0.5f + p.x / (2f * uvR), 0.5f + p.z / (2f * uvR));

            if (inner <= 1e-4f)
            {
                int center = V(Vector3.zero, Vector3.up, new Vector2(0.5f, 0.5f));
                int start = _vertices.Count;
                for (int i = 0; i <= segments; i++)
                {
                    float a = i * Mathf.PI * 2f / segments;
                    var p = new Vector3(Mathf.Cos(a) * outer, 0f, Mathf.Sin(a) * outer);
                    V(p, Vector3.up, Uv(p));
                }

                for (int i = 0; i < segments; i++)
                {
                    Tri(list, center, start + i, start + i + 1);
                }

                return;
            }

            int ring = _vertices.Count;
            for (int i = 0; i <= segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                V(dir * inner, Vector3.up, Uv(dir * inner));
                V(dir * outer, Vector3.up, Uv(dir * outer));
            }

            for (int i = 0; i < segments; i++)
            {
                int a0 = ring + i * 2;
                Quad(list, a0, a0 + 1, a0 + 3, a0 + 2);
            }
        }

        /// <summary>Upward flat ring whose U runs around (0..uRepeat) and V across (inner 0 -> outer 1). For running
        /// light strips and chevron rings drawn with a scrolling texture.</summary>
        public void RadialStrip(Material material, float inner, float outer, int segments, float uRepeat)
        {
            List<int> list = Sub(material);
            int ring = _vertices.Count;
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                float a = t * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                V(dir * inner, Vector3.up, new Vector2(t * uRepeat, 0f));
                V(dir * outer, Vector3.up, new Vector2(t * uRepeat, 1f));
            }

            for (int i = 0; i < segments; i++)
            {
                int a0 = ring + i * 2;
                Quad(list, a0, a0 + 1, a0 + 3, a0 + 2);
            }
        }

        /// <summary>Vertical band (open cylinder wall, outward normals) from y0 to y1, U around 0..uRepeat, V up.</summary>
        public void Band(Material material, float radius, float y0, float y1, int segments, float uRepeat, bool inward = false)
        {
            List<int> list = Sub(material);
            int ring = _vertices.Count;
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                float a = t * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 n = inward ? -dir : dir;
                V(dir * radius + Vector3.up * y0, n, new Vector2(t * uRepeat, 0f));
                V(dir * radius + Vector3.up * y1, n, new Vector2(t * uRepeat, 1f));
            }

            for (int i = 0; i < segments; i++)
            {
                int a0 = ring + i * 2;
                Quad(list, a0, a0 + 2, a0 + 3, a0 + 1);
            }
        }

        /// <summary>Upward convex polygon (XZ) at y = 0, UV from a caller function of the XZ position.</summary>
        public void PlanarPolygon(Material material, IList<Vector2> polygon, Func<Vector2, Vector2> uv)
        {
            List<int> list = Sub(material);
            Vector2 centroid = Vector2.zero;
            for (int i = 0; i < polygon.Count; i++)
            {
                centroid += polygon[i];
            }

            centroid /= polygon.Count;
            int center = V(new Vector3(centroid.x, 0f, centroid.y), Vector3.up, uv(centroid));
            int start = _vertices.Count;
            for (int i = 0; i <= polygon.Count; i++)
            {
                Vector2 p = polygon[i % polygon.Count];
                V(new Vector3(p.x, 0f, p.y), Vector3.up, uv(p));
            }

            for (int i = 0; i < polygon.Count; i++)
            {
                Tri(list, center, start + i, start + i + 1);
            }
        }

        /// <summary>Arbitrary quad (a, b, c, d in order) facing the given normal (the winding is fixed to match), UV
        /// from a caller function of the input (untransformed) position.</summary>
        public void WorldQuad(Material material, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Func<Vector3, Vector2> uv)
        {
            List<int> list = Sub(material);
            int ia = V(a, normal, uv(a)), ib = V(b, normal, uv(b)), ic = V(c, normal, uv(c)), id = V(d, normal, uv(d));
            Quad(list, ia, ib, ic, id);
        }

        /// <summary>Single quad in the local XY plane facing +Z (screens, signs, decals), UV 0..1.</summary>
        public void PanelQuad(Material material, float width, float height, bool doubleSided = false)
        {
            List<int> list = Sub(material);
            float w = width * 0.5f, h = height * 0.5f;
            int a = V(new Vector3(-w, -h, 0f), Vector3.forward, new Vector2(1f, 0f));
            int b = V(new Vector3(w, -h, 0f), Vector3.forward, new Vector2(0f, 0f));
            int c = V(new Vector3(w, h, 0f), Vector3.forward, new Vector2(0f, 1f));
            int d = V(new Vector3(-w, h, 0f), Vector3.forward, new Vector2(1f, 1f));
            Quad(list, a, b, c, d);
            if (doubleSided)
            {
                int e = V(new Vector3(-w, -h, 0f), Vector3.back, new Vector2(0f, 0f));
                int f = V(new Vector3(w, -h, 0f), Vector3.back, new Vector2(1f, 0f));
                int g = V(new Vector3(w, h, 0f), Vector3.back, new Vector2(1f, 1f));
                int k = V(new Vector3(-w, h, 0f), Vector3.back, new Vector2(0f, 1f));
                Quad(list, e, f, g, k);
            }
        }

        /// <summary>Vertical quad strip between two XZ points (fence shields), U along (0..uLength), V up 0..1, both
        /// sides when doubleSided.</summary>
        public void Wall(Material material, Vector3 a, Vector3 b, float height, float uLength, bool doubleSided)
        {
            List<int> list = Sub(material);
            Vector3 along = b - a;
            Vector3 n = Vector3.Cross(Vector3.up, along).normalized;
            for (int side = 0; side < (doubleSided ? 2 : 1); side++)
            {
                Vector3 normal = side == 0 ? n : -n;
                int v0 = V(a, normal, new Vector2(0f, 0f));
                int v1 = V(b, normal, new Vector2(uLength, 0f));
                int v2 = V(b + Vector3.up * height, normal, new Vector2(uLength, 1f));
                int v3 = V(a + Vector3.up * height, normal, new Vector2(0f, 1f));
                Quad(list, v0, v1, v2, v3);
            }
        }
    }
}
