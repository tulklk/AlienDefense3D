using System.Collections.Generic;
using UnityEngine;

namespace AlienDefense.EditorTools.TowerModels
{
    /// <summary>Architecture / environment primitives added to the tower modelling kit for the campaign levels
    /// (Level 04-20): chamfered boxes, extruded polygons (concave allowed), gable roofs, arches, gears, flat strips
    /// along a path. Everything is flat shaded (the stylised low-poly look) and goes through the same transform stack
    /// and one-sub-mesh-per-material rule as the tower primitives. Editor only.</summary>
    public sealed partial class ProcMesh
    {
        /// <summary>Box centred on the origin with every edge chamfered by <paramref name="bevel"/> (6 faces, 12
        /// chamfer strips, 8 corner triangles). Catches light on its edges, which a plain cube never does.</summary>
        public void BevelBox(Material material, Vector3 size, float bevel)
        {
            Vector3 h = size * 0.5f;
            float b = Mathf.Clamp(bevel, 0f, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.95f);
            if (b <= 1e-4f)
            {
                Box(material, size);
                return;
            }

            List<int> list = Sub(material);

            // Corner point for sign vector s, lying on the face of axis k (full extent on k, inset on the others).
            Vector3 P(int sx, int sy, int sz, int k)
            {
                var s = new Vector3(sx, sy, sz);
                var p = new Vector3(s.x * (h.x - b), s.y * (h.y - b), s.z * (h.z - b));
                p[k] = s[k] * h[k];
                return p;
            }

            int[] signs = { -1, 1 };
            // Main faces.
            for (int k = 0; k < 3; k++)
            {
                int i = (k + 1) % 3, j = (k + 2) % 3;
                foreach (int sk in signs)
                {
                    var c = new Vector3[4];
                    int n = 0;
                    foreach (var (si, sj) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
                    {
                        var s = new int[3];
                        s[k] = sk; s[i] = si; s[j] = sj;
                        c[n++] = P(s[0], s[1], s[2], k);
                    }

                    FlatPolygon(list, c, Vector3.zero);
                }
            }

            // Edge chamfers (between faces i and j, running along axis k).
            for (int k = 0; k < 3; k++)
            {
                int i = (k + 1) % 3, j = (k + 2) % 3;
                foreach (int si in signs)
                {
                    foreach (int sj in signs)
                    {
                        var s0 = new int[3]; s0[i] = si; s0[j] = sj; s0[k] = -1;
                        var s1 = new int[3]; s1[i] = si; s1[j] = sj; s1[k] = 1;
                        FlatPolygon(list, new[]
                        {
                            P(s0[0], s0[1], s0[2], i), P(s1[0], s1[1], s1[2], i),
                            P(s1[0], s1[1], s1[2], j), P(s0[0], s0[1], s0[2], j),
                        }, Vector3.zero);
                    }
                }
            }

            // Corner triangles.
            foreach (int sx in signs)
            {
                foreach (int sy in signs)
                {
                    foreach (int sz in signs)
                    {
                        FlatPolygon(list, new[] { P(sx, sy, sz, 0), P(sx, sy, sz, 1), P(sx, sy, sz, 2) }, Vector3.zero);
                    }
                }
            }
        }

        /// <summary>Bevel box whose bottom sits on y = 0 (handy for anything standing on the ground).</summary>
        public void BevelBlock(Material material, Vector3 size, float bevel)
        {
            using (At(new Vector3(0f, size.y * 0.5f, 0f)))
            {
                BevelBox(material, size, bevel);
            }
        }

        /// <summary>Prism: the XZ polygon (any winding, concave allowed, no holes) extruded from y = 0 to y = height.
        /// Optional top inset makes a tapered / chamfered top rim.</summary>
        public void Extrude(Material material, IList<Vector2> polygon, float height, float topInset = 0f, bool capBottom = true)
        {
            int n = polygon.Count;
            if (n < 3)
            {
                return;
            }

            List<int> list = Sub(material);
            bool ccw = SignedArea(polygon) > 0f; // counter-clockwise when looking down -Y onto XZ (x right, z up)
            IList<Vector2> top = topInset > 0f ? Inset(polygon, topInset, ccw) : polygon;

            for (int i = 0; i < n; i++)
            {
                Vector2 a = polygon[i], c = polygon[(i + 1) % n];
                Vector2 ta = top[i], tc = top[(i + 1) % n];
                Vector2 edge = c - a;
                Vector2 out2 = ccw ? new Vector2(edge.y, -edge.x) : new Vector2(-edge.y, edge.x);
                Vector3 outward = new Vector3(out2.x, 0f, out2.y);
                Vector3 mid = new Vector3((a.x + c.x) * 0.5f, height * 0.5f, (a.y + c.y) * 0.5f);
                FlatPolygon(list, new[]
                {
                    new Vector3(a.x, 0f, a.y), new Vector3(c.x, 0f, c.y),
                    new Vector3(tc.x, height, tc.y), new Vector3(ta.x, height, ta.y),
                }, mid - outward);
            }

            int[] tris = Triangulate(polygon);
            CapPolygon(list, top, tris, height, Vector3.up);
            if (capBottom)
            {
                CapPolygon(list, polygon, tris, 0f, Vector3.down);
            }
        }

        /// <summary>Regular n-gon prism / slab helper (pedestals, octagonal plinths).</summary>
        public void NGon(Material material, float radius, float height, int sides, float topInset = 0f, float rotationDeg = 0f)
        {
            var poly = new Vector2[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = (rotationDeg + i * 360f / sides) * Mathf.Deg2Rad;
                poly[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
            }

            Extrude(material, poly, height, topInset);
        }

        /// <summary>Rounded rectangle polygon (XZ) for slabs, signs, platforms.</summary>
        public static Vector2[] RoundedRect(float width, float depth, float radius, int cornerSteps = 3)
        {
            radius = Mathf.Min(radius, Mathf.Min(width, depth) * 0.5f);
            var points = new List<Vector2>();
            Vector2[] centres =
            {
                new Vector2(width * 0.5f - radius, depth * 0.5f - radius),
                new Vector2(-width * 0.5f + radius, depth * 0.5f - radius),
                new Vector2(-width * 0.5f + radius, -depth * 0.5f + radius),
                new Vector2(width * 0.5f - radius, -depth * 0.5f + radius),
            };
            for (int c = 0; c < 4; c++)
            {
                for (int s = 0; s <= cornerSteps; s++)
                {
                    float a = (c * 90f + s * 90f / cornerSteps) * Mathf.Deg2Rad;
                    points.Add(centres[c] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
                }
            }

            return points.ToArray();
        }

        /// <summary>Gable roof: ridge along X, eaves along Z. size = (length incl. overhang, ridge height, width incl.
        /// overhang). Two chamfered slabs plus the triangular gable ends in <paramref name="gable"/>.</summary>
        public void GableRoof(Material roof, Material gable, Vector3 size, float thickness = 0.12f, float gableInset = 0.25f)
        {
            float halfW = size.z * 0.5f;
            float rise = size.y;
            float slopeLen = Mathf.Sqrt(halfW * halfW + rise * rise);
            float angle = Mathf.Atan2(rise, halfW) * Mathf.Rad2Deg;
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 centre = new Vector3(0f, rise * 0.5f, side * halfW * 0.5f);
                using (At(centre, new Vector3(side * angle, 0f, 0f)))
                {
                    BevelBox(roof, new Vector3(size.x, thickness, slopeLen + thickness), thickness * 0.4f);
                }
            }

            if (gable != null)
            {
                float gw = halfW - gableInset;
                float gr = rise * gw / halfW;
                // Triangle in the YZ plane, extruded along X between the two gable ends.
                var tri = new[] { new Vector2(-gw, 0f), new Vector2(gw, 0f), new Vector2(0f, gr - thickness) };
                using (At(new Vector3(size.x * 0.5f - gableInset * 1.2f, 0f, 0f), new Vector3(0f, 0f, 90f)))
                {
                    // Extrude works in XZ; rotate so the extrusion axis (Y) becomes -X.
                    var rotated = new Vector2[3];
                    for (int i = 0; i < 3; i++)
                    {
                        rotated[i] = new Vector2(tri[i].y, tri[i].x);
                    }

                    Extrude(gable, rotated, size.x - gableInset * 2.4f);
                }
            }
        }

        /// <summary>Semicircular arch band in the XY plane (opening along Z): inner / outer radius, depth along Z.
        /// Legs extend the arch down to y = -legHeight.</summary>
        public void Arch(Material material, float innerRadius, float outerRadius, float depth, int segments = 10, float legHeight = 0f)
        {
            List<int> list = Sub(material);
            float hz = depth * 0.5f;
            var ring = new List<(Vector2 inner, Vector2 outer)>();
            if (legHeight > 0f)
            {
                ring.Add((new Vector2(innerRadius, -legHeight), new Vector2(outerRadius, -legHeight)));
            }

            for (int i = 0; i <= segments; i++)
            {
                float a = Mathf.PI * i / segments;
                var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                ring.Add((d * innerRadius, d * outerRadius));
            }

            if (legHeight > 0f)
            {
                ring.Add((new Vector2(-innerRadius, -legHeight), new Vector2(-outerRadius, -legHeight)));
            }

            Vector3 Q(Vector2 p, float z) => new Vector3(p.x, p.y, z);
            for (int i = 0; i < ring.Count - 1; i++)
            {
                var (i0, o0) = ring[i];
                var (i1, o1) = ring[i + 1];
                Vector3 mid = Q((i0 + i1) * 0.5f, 0f);
                // outer, inner, front, back faces of the segment
                FlatPolygon(list, new[] { Q(o0, -hz), Q(o1, -hz), Q(o1, hz), Q(o0, hz) }, mid * 0.5f);
                FlatPolygon(list, new[] { Q(i0, -hz), Q(i1, -hz), Q(i1, hz), Q(i0, hz) }, Q((o0 + o1) * 0.5f, 0f) * 1.5f);
                FlatPolygon(list, new[] { Q(i0, hz), Q(o0, hz), Q(o1, hz), Q(i1, hz) }, mid - Vector3.forward);
                FlatPolygon(list, new[] { Q(i0, -hz), Q(o0, -hz), Q(o1, -hz), Q(i1, -hz) }, mid + Vector3.forward);
            }

            if (legHeight > 0f)
            {
                foreach (var (inner, outer) in new[] { ring[0], ring[ring.Count - 1] })
                {
                    FlatPolygon(list, new[] { Q(inner, -hz), Q(outer, -hz), Q(outer, hz), Q(inner, hz) }, Q(inner, 0f) + Vector3.up);
                }
            }
        }

        /// <summary>Spur gear in the XZ plane, extruded along +Y.</summary>
        public void Gear(Material material, float radius, float thickness, int teeth, float toothDepth, float hubRadius = 0f, Material hub = null)
        {
            var poly = new List<Vector2>();
            for (int t = 0; t < teeth; t++)
            {
                float a0 = t * Mathf.PI * 2f / teeth;
                float step = Mathf.PI * 2f / teeth;
                float[] fractions = { 0f, 0.18f, 0.32f, 0.68f, 0.82f };
                float[] radii = { radius - toothDepth, radius, radius, radius - toothDepth, radius - toothDepth };
                for (int k = 0; k < fractions.Length; k++)
                {
                    float a = a0 + step * fractions[k];
                    poly.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radii[k]);
                }
            }

            Extrude(material, poly, thickness);
            if (hubRadius > 0f)
            {
                using (At(new Vector3(0f, -thickness * 0.15f, 0f)))
                {
                    Cylinder(hub ?? material, hubRadius, hubRadius, thickness * 1.3f, 8, false);
                }
            }
        }

        /// <summary>Flat ribbon on the ground following an XZ path (road lines, curbs as low walls when height > 0).
        /// offset shifts it sideways (+ = left of travel). Gaps let it dash: dash / gap lengths in metres (0 = solid).</summary>
        public void Strip(Material material, IList<Vector3> path, float width, float offset = 0f, float height = 0f, float dash = 0f, float gap = 0f)
        {
            if (path.Count < 2)
            {
                return;
            }

            List<int> list = Sub(material);
            float travelled = 0f;
            for (int i = 0; i < path.Count - 1; i++)
            {
                Vector3 a = path[i], c = path[i + 1];
                float len = Vector3.Distance(a, c);
                if (len < 1e-4f)
                {
                    continue;
                }

                bool on = true;
                if (dash > 0f)
                {
                    float phase = Mathf.Repeat(travelled + len * 0.5f, dash + gap);
                    on = phase < dash;
                }

                travelled += len;
                if (!on)
                {
                    continue;
                }

                Vector3 dirA = SegmentNormal(path, i);
                Vector3 dirC = SegmentNormal(path, i + 1);
                Vector3 la = a + dirA * (offset + width * 0.5f), ra = a + dirA * (offset - width * 0.5f);
                Vector3 lc = c + dirC * (offset + width * 0.5f), rc = c + dirC * (offset - width * 0.5f);
                Vector3 up = Vector3.up * height;
                FlatPolygon(list, new[] { ra + up, rc + up, lc + up, la + up }, (a + c) * 0.5f - Vector3.up);
                if (height > 0f)
                {
                    FlatPolygon(list, new[] { la, lc, lc + up, la + up }, (a + c) * 0.5f + up * 0.5f - dirA * 10f);
                    FlatPolygon(list, new[] { ra, rc, rc + up, ra + up }, (a + c) * 0.5f + up * 0.5f + dirA * 10f);
                }
            }
        }

        /// <summary>Left-pointing horizontal normal of the path at vertex i (averaged between its two segments).</summary>
        private static Vector3 SegmentNormal(IList<Vector3> path, int i)
        {
            Vector3 t = i == 0 ? path[1] - path[0] : i == path.Count - 1 ? path[i] - path[i - 1] : path[i + 1] - path[i - 1];
            t.y = 0f;
            t.Normalize();
            return new Vector3(-t.z, 0f, t.x);
        }

        // ------------------------------------------------------------------ shared helpers

        /// <summary>Flat-shaded convex polygon (or fan). The normal faces away from <paramref name="inside"/>.</summary>
        private void FlatPolygon(List<int> list, IList<Vector3> points, Vector3 inside)
        {
            Vector3 n = Vector3.zero;
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 a = points[i], c = points[(i + 1) % points.Count];
                n += new Vector3((a.y - c.y) * (a.z + c.z), (a.z - c.z) * (a.x + c.x), (a.x - c.x) * (a.y + c.y));
            }

            if (n.sqrMagnitude < 1e-14f)
            {
                return; // degenerate
            }

            Vector3 centroid = Vector3.zero;
            foreach (Vector3 p in points)
            {
                centroid += p;
            }

            centroid /= points.Count;
            if (Vector3.Dot(n, centroid - inside) < 0f)
            {
                n = -n;
            }

            n.Normalize();
            int first = V(points[0], n, Vector2.zero);
            int prev = V(points[1], n, Vector2.right);
            for (int i = 2; i < points.Count; i++)
            {
                int cur = V(points[i], n, new Vector2(1f, i / (float)points.Count));
                Tri(list, first, prev, cur);
                prev = cur;
            }
        }

        private void CapPolygon(List<int> list, IList<Vector2> polygon, int[] tris, float y, Vector3 normal)
        {
            var idx = new int[polygon.Count];
            for (int i = 0; i < polygon.Count; i++)
            {
                idx[i] = V(new Vector3(polygon[i].x, y, polygon[i].y), normal, polygon[i] * 0.25f);
            }

            for (int t = 0; t < tris.Length; t += 3)
            {
                Tri(list, idx[tris[t]], idx[tris[t + 1]], idx[tris[t + 2]]);
            }
        }

        private static float SignedArea(IList<Vector2> p)
        {
            float a = 0f;
            for (int i = 0; i < p.Count; i++)
            {
                Vector2 u = p[i], w = p[(i + 1) % p.Count];
                a += u.x * w.y - w.x * u.y;
            }

            return a * 0.5f;
        }

        private static Vector2[] Inset(IList<Vector2> p, float d, bool ccw)
        {
            int n = p.Count;
            var result = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                Vector2 prev = p[(i - 1 + n) % n], cur = p[i], next = p[(i + 1) % n];
                Vector2 e0 = (cur - prev).normalized, e1 = (next - cur).normalized;
                Vector2 n0 = ccw ? new Vector2(-e0.y, e0.x) : new Vector2(e0.y, -e0.x);
                Vector2 n1 = ccw ? new Vector2(-e1.y, e1.x) : new Vector2(e1.y, -e1.x);
                Vector2 bis = (n0 + n1).normalized;
                float cos = Mathf.Max(0.35f, Vector2.Dot(bis, n0));
                result[i] = cur + bis * (d / cos);
            }

            return result;
        }

        /// <summary>Ear clipping (simple polygons, any winding). Returns index triples into the polygon.</summary>
        private static int[] Triangulate(IList<Vector2> polygon)
        {
            int n = polygon.Count;
            var indices = new List<int>(n);
            bool ccw = SignedArea(polygon) > 0f;
            for (int i = 0; i < n; i++)
            {
                indices.Add(ccw ? i : n - 1 - i);
            }

            var result = new List<int>((n - 2) * 3);
            int guard = n * n;
            while (indices.Count > 3 && guard-- > 0)
            {
                bool clipped = false;
                for (int i = 0; i < indices.Count; i++)
                {
                    int ia = indices[(i - 1 + indices.Count) % indices.Count], ib = indices[i], ic = indices[(i + 1) % indices.Count];
                    Vector2 a = polygon[ia], b = polygon[ib], c = polygon[ic];
                    if (Cross(b - a, c - b) <= 1e-7f)
                    {
                        continue; // reflex
                    }

                    bool contains = false;
                    for (int j = 0; j < indices.Count && !contains; j++)
                    {
                        int ij = indices[j];
                        if (ij != ia && ij != ib && ij != ic && InTriangle(polygon[ij], a, b, c))
                        {
                            contains = true;
                        }
                    }

                    if (contains)
                    {
                        continue;
                    }

                    result.Add(ia);
                    result.Add(ib);
                    result.Add(ic);
                    indices.RemoveAt(i);
                    clipped = true;
                    break;
                }

                if (!clipped)
                {
                    break; // numerical trouble: fall back to a fan for what is left
                }
            }

            for (int i = 1; i < indices.Count - 1; i++)
            {
                result.Add(indices[0]);
                result.Add(indices[i]);
                result.Add(indices[i + 1]);
            }

            return result.ToArray();
        }

        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        private static bool InTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = Cross(b - a, p - a), d2 = Cross(c - b, p - b), d3 = Cross(a - c, p - c);
            return d1 >= 0f && d2 >= 0f && d3 >= 0f;
        }
    }
}
