using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AlienDefense.EditorTools.TowerModels
{
    /// <summary>Small procedural modelling kit for the showcase towers: primitives (box, cylinder / prism / cone,
    /// lathe, sphere, torus, swept tube, crystal) placed through a transform stack, one sub-mesh per material.
    /// Triangle winding is fixed automatically from the normals, so primitives never come out inside-out.
    /// Editor only.</summary>
    public sealed partial class ProcMesh
    {
        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<Vector3> _normals = new List<Vector3>();
        private readonly List<Vector2> _uvs = new List<Vector2>();
        private readonly List<List<int>> _triangles = new List<List<int>>();
        private readonly List<Material> _materials = new List<Material>();
        private readonly Stack<Matrix4x4> _stack = new Stack<Matrix4x4>();
        private Matrix4x4 _matrix = Matrix4x4.identity;
        private Matrix4x4 _normalMatrix = Matrix4x4.identity;

        public int VertexCount => _vertices.Count;

        public int TriangleCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _triangles.Count; i++)
                {
                    count += _triangles[i].Count / 3;
                }

                return count;
            }
        }

        public Material[] Materials => _materials.ToArray();

        // ------------------------------------------------------------------ transform stack

        public IDisposable At(Vector3 position, Vector3 euler, Vector3 scale)
        {
            return Push(Matrix4x4.TRS(position, Quaternion.Euler(euler), scale));
        }

        public IDisposable At(Vector3 position, Vector3 euler)
        {
            return At(position, euler, Vector3.one);
        }

        public IDisposable At(Vector3 position)
        {
            return At(position, Vector3.zero, Vector3.one);
        }

        public IDisposable At(Vector3 position, Quaternion rotation, Vector3 scale)
        {
            return Push(Matrix4x4.TRS(position, rotation, scale));
        }

        public IDisposable Push(Matrix4x4 local)
        {
            _stack.Push(_matrix);
            _matrix = _matrix * local;
            _normalMatrix = _matrix.inverse.transpose;
            return new Popper(this);
        }

        private void Pop()
        {
            _matrix = _stack.Pop();
            _normalMatrix = _matrix.inverse.transpose;
        }

        private sealed class Popper : IDisposable
        {
            private ProcMesh _owner;

            public Popper(ProcMesh owner)
            {
                _owner = owner;
            }

            public void Dispose()
            {
                if (_owner != null)
                {
                    _owner.Pop();
                    _owner = null;
                }
            }
        }

        // ------------------------------------------------------------------ low level

        private List<int> Sub(Material material)
        {
            int index = _materials.IndexOf(material);
            if (index < 0)
            {
                _materials.Add(material);
                _triangles.Add(new List<int>());
                index = _materials.Count - 1;
            }

            return _triangles[index];
        }

        private int V(Vector3 position, Vector3 normal, Vector2 uv)
        {
            _vertices.Add(_matrix.MultiplyPoint3x4(position));
            Vector3 n = _normalMatrix.MultiplyVector(normal);
            _normals.Add(n.sqrMagnitude > 1e-12f ? n.normalized : Vector3.up);
            _uvs.Add(uv);
            return _vertices.Count - 1;
        }

        /// <summary>Adds a triangle, flipping it when its face does not agree with the vertex normals.</summary>
        private void Tri(List<int> list, int a, int b, int c)
        {
            Vector3 face = Vector3.Cross(_vertices[b] - _vertices[a], _vertices[c] - _vertices[a]);
            Vector3 normal = _normals[a] + _normals[b] + _normals[c];
            if (Vector3.Dot(face, normal) < 0f)
            {
                (b, c) = (c, b);
            }

            list.Add(a);
            list.Add(b);
            list.Add(c);
        }

        private void Quad(List<int> list, int a, int b, int c, int d)
        {
            Tri(list, a, b, c);
            Tri(list, a, c, d);
        }

        // ------------------------------------------------------------------ primitives

        /// <summary>Axis-aligned box centred on the local origin.</summary>
        public void Box(Material material, Vector3 size)
        {
            List<int> list = Sub(material);
            Vector3 h = size * 0.5f;
            Vector3[] normals = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            for (int f = 0; f < 6; f++)
            {
                Vector3 n = normals[f];
                Vector3 u = Mathf.Abs(n.y) > 0.5f ? Vector3.right : Vector3.up;
                Vector3 w = Vector3.Cross(n, u);
                Vector3 center = Vector3.Scale(n, h);
                Vector3 du = Vector3.Scale(u, h);
                Vector3 dw = Vector3.Scale(w, h);
                int a = V(center - du - dw, n, new Vector2(0, 0));
                int b = V(center + du - dw, n, new Vector2(1, 0));
                int c = V(center + du + dw, n, new Vector2(1, 1));
                int d = V(center - du + dw, n, new Vector2(0, 1));
                Quad(list, a, b, c, d);
            }
        }

        /// <summary>Frustum along +Y from y = 0 to y = height. segments = 3 / 6 / 8 makes prisms (use smooth = false).</summary>
        public void Cylinder(Material material, float radiusBottom, float radiusTop, float height, int segments,
            bool smooth = true, bool capBottom = true, bool capTop = true)
        {
            List<int> list = Sub(material);
            float slope = radiusBottom - radiusTop;
            float offset = smooth ? 0f : 0.5f;
            if (smooth)
            {
                int start = _vertices.Count;
                for (int i = 0; i <= segments; i++)
                {
                    float a = i * Mathf.PI * 2f / segments;
                    Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Vector3 n = new Vector3(dir.x * height, slope, dir.z * height).normalized;
                    V(dir * radiusBottom, n, new Vector2(i / (float)segments, 0f));
                    V(dir * radiusTop + Vector3.up * height, n, new Vector2(i / (float)segments, 1f));
                }

                for (int i = 0; i < segments; i++)
                {
                    int b0 = start + i * 2;
                    Quad(list, b0, b0 + 2, b0 + 3, b0 + 1);
                }
            }
            else
            {
                for (int i = 0; i < segments; i++)
                {
                    float a0 = (i + offset - 0.5f) * Mathf.PI * 2f / segments;
                    float a1 = (i + offset + 0.5f) * Mathf.PI * 2f / segments;
                    Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
                    Vector3 d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                    Vector3 mid = (d0 + d1).normalized;
                    Vector3 n = new Vector3(mid.x * height, slope * Mathf.Cos(Mathf.PI / segments), mid.z * height).normalized;
                    int a = V(d0 * radiusBottom, n, Vector2.zero);
                    int b = V(d1 * radiusBottom, n, Vector2.right);
                    int c = V(d1 * radiusTop + Vector3.up * height, n, Vector2.one);
                    int d = V(d0 * radiusTop + Vector3.up * height, n, Vector2.up);
                    Quad(list, a, b, c, d);
                }
            }

            if (capBottom && radiusBottom > 0f)
            {
                Cap(list, radiusBottom, 0f, Vector3.down, segments, offset);
            }

            if (capTop && radiusTop > 0f)
            {
                Cap(list, radiusTop, height, Vector3.up, segments, offset);
            }
        }

        private void Cap(List<int> list, float radius, float y, Vector3 normal, int segments, float offset)
        {
            int center = V(new Vector3(0f, y, 0f), normal, new Vector2(0.5f, 0.5f));
            int start = _vertices.Count;
            for (int i = 0; i <= segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments; // same corners as the side (smooth and faceted)
                V(new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius), normal, Vector2.zero);
            }

            for (int i = 0; i < segments; i++)
            {
                Tri(list, center, start + i, start + i + 1);
            }
        }

        /// <summary>Surface of revolution around +Y. profile = (radius, y) from bottom to top. radial(angle) scales the
        /// radius per angle (pumpkin lobes...). Normals are computed from the surface, so any profile works.</summary>
        public void Lathe(Material material, Vector2[] profile, int segments, Func<float, float> radial = null, bool smooth = true)
        {
            List<int> list = Sub(material);
            int rows = profile.Length;
            var grid = new Vector3[rows, segments + 1];
            for (int i = 0; i < rows; i++)
            {
                for (int j = 0; j <= segments; j++)
                {
                    float a = j * Mathf.PI * 2f / segments;
                    float r = profile[i].x * (radial != null ? radial(a) : 1f);
                    grid[i, j] = new Vector3(Mathf.Cos(a) * r, profile[i].y, Mathf.Sin(a) * r);
                }
            }

            if (smooth)
            {
                int start = _vertices.Count;
                for (int i = 0; i < rows; i++)
                {
                    for (int j = 0; j <= segments; j++)
                    {
                        Vector3 up = grid[Mathf.Min(i + 1, rows - 1), j] - grid[Mathf.Max(i - 1, 0), j];
                        int jn = j == segments ? 1 : j + 1;
                        int jp = j == 0 ? segments - 1 : j - 1;
                        Vector3 around = grid[i, jn] - grid[i, jp];
                        Vector3 n = Vector3.Cross(up, around);
                        Vector3 reference = ProfileNormal(profile, i, j * Mathf.PI * 2f / segments);
                        if (n.sqrMagnitude < 1e-10f || profile[i].x < 1e-4f)
                        {
                            n = reference; // poles and degenerate rings
                        }
                        else if (Vector3.Dot(n, reference) < 0f)
                        {
                            n = -n;
                        }

                        V(grid[i, j], n.normalized, new Vector2(j / (float)segments, i / (float)(rows - 1)));
                    }
                }

                for (int i = 0; i < rows - 1; i++)
                {
                    for (int j = 0; j < segments; j++)
                    {
                        int a = start + i * (segments + 1) + j;
                        int b = a + 1;
                        int c = a + segments + 2;
                        int d = a + segments + 1;
                        Quad(list, a, b, c, d);
                    }
                }
            }
            else
            {
                for (int i = 0; i < rows - 1; i++)
                {
                    for (int j = 0; j < segments; j++)
                    {
                        Vector3 p0 = grid[i, j], p1 = grid[i, j + 1], p2 = grid[i + 1, j + 1], p3 = grid[i + 1, j];
                        Vector3 n = Vector3.Cross(p3 - p0, p1 - p0);
                        if (n.sqrMagnitude < 1e-12f)
                        {
                            n = Vector3.Cross(p2 - p1, p0 - p1);
                        }

                        Vector2 tangent = profile[i + 1] - profile[i];
                        float angle = (j + 0.5f) * Mathf.PI * 2f / segments;
                        Vector3 reference = new Vector3(Mathf.Cos(angle) * tangent.y, -tangent.x, Mathf.Sin(angle) * tangent.y);
                        if (Vector3.Dot(n, reference) < 0f)
                        {
                            n = -n;
                        }

                        n.Normalize();
                        int a = V(p0, n, Vector2.zero);
                        int b = V(p1, n, Vector2.right);
                        int c = V(p2, n, Vector2.one);
                        int d = V(p3, n, Vector2.up);
                        Quad(list, a, b, c, d);
                    }
                }
            }
        }

        /// <summary>Outward normal of the profile at row i (profiles run bottom -> outside -> top, so the outside is on
        /// the right of the direction of travel: n = (dy, -dr)), turned to the given angle.</summary>
        private static Vector3 ProfileNormal(Vector2[] profile, int i, float angle)
        {
            Vector2 tangent = profile[Mathf.Min(i + 1, profile.Length - 1)] - profile[Mathf.Max(i - 1, 0)];
            Vector2 n2 = new Vector2(tangent.y, -tangent.x);
            if (n2.sqrMagnitude < 1e-10f)
            {
                n2 = Vector2.up;
            }

            n2.Normalize();
            return new Vector3(Mathf.Cos(angle) * n2.x, n2.y, Mathf.Sin(angle) * n2.x);
        }

        public void Sphere(Material material, float radius, int segments = 18, int rings = 12)
        {
            var profile = new Vector2[rings + 1];
            for (int i = 0; i <= rings; i++)
            {
                float t = -Mathf.PI * 0.5f + Mathf.PI * i / rings;
                profile[i] = new Vector2(Mathf.Cos(t) * radius, Mathf.Sin(t) * radius);
            }

            profile[0].x = 0f;
            profile[rings].x = 0f;
            Lathe(material, profile, segments);
        }

        /// <summary>Ring in the XZ plane around +Y.</summary>
        public void Torus(Material material, float radius, float tube, int segments = 32, int sides = 10)
        {
            List<int> list = Sub(material);
            int start = _vertices.Count;
            for (int i = 0; i <= segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                for (int j = 0; j <= sides; j++)
                {
                    float b = j * Mathf.PI * 2f / sides;
                    Vector3 n = dir * Mathf.Cos(b) + Vector3.up * Mathf.Sin(b);
                    V(dir * radius + n * tube, n, new Vector2(i / (float)segments, j / (float)sides));
                }
            }

            for (int i = 0; i < segments; i++)
            {
                for (int j = 0; j < sides; j++)
                {
                    int a = start + i * (sides + 1) + j;
                    int b = a + sides + 1;
                    Quad(list, a, b, b + 1, a + 1);
                }
            }
        }

        /// <summary>Round tube swept along a path (cables, coils, arms, lightning).</summary>
        public void Tube(Material material, IList<Vector3> path, float radius, int sides = 8, bool caps = true, float endRadius = -1f)
        {
            if (path.Count < 2)
            {
                return;
            }

            List<int> list = Sub(material);
            Vector3 tangent = (path[1] - path[0]).normalized;
            Vector3 normal = Vector3.Cross(tangent, Mathf.Abs(tangent.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            int start = _vertices.Count;
            var ringNormals = new Vector3[path.Count];
            for (int i = 0; i < path.Count; i++)
            {
                Vector3 t = i == 0 ? path[1] - path[0] : i == path.Count - 1 ? path[i] - path[i - 1] : path[i + 1] - path[i - 1];
                t.Normalize();
                normal = Vector3.ProjectOnPlane(normal, t).normalized; // parallel transport
                Vector3 binormal = Vector3.Cross(t, normal);
                float r = endRadius >= 0f ? Mathf.Lerp(radius, endRadius, i / (float)(path.Count - 1)) : radius;
                for (int j = 0; j <= sides; j++)
                {
                    float a = j * Mathf.PI * 2f / sides;
                    Vector3 n = normal * Mathf.Cos(a) + binormal * Mathf.Sin(a);
                    V(path[i] + n * r, n, new Vector2(j / (float)sides, i / (float)(path.Count - 1)));
                }

                ringNormals[i] = t;
            }

            for (int i = 0; i < path.Count - 1; i++)
            {
                for (int j = 0; j < sides; j++)
                {
                    int a = start + i * (sides + 1) + j;
                    int b = a + sides + 1;
                    Quad(list, a, b, b + 1, a + 1);
                }
            }

            if (!caps)
            {
                return;
            }

            for (int e = 0; e < 2; e++)
            {
                int ring = e == 0 ? 0 : path.Count - 1;
                Vector3 n = e == 0 ? -ringNormals[0] : ringNormals[path.Count - 1];
                int center = V(path[ring], n, new Vector2(0.5f, 0.5f));
                int capStart = _vertices.Count;
                for (int j = 0; j <= sides; j++)
                {
                    int src = start + ring * (sides + 1) + j;
                    _vertices.Add(_vertices[src]);
                    _normals.Add(_normals[center]);
                    _uvs.Add(Vector2.zero);
                }

                for (int j = 0; j < sides; j++)
                {
                    Tri(list, center, capStart + j, capStart + j + 1);
                }
            }
        }

        /// <summary>Faceted bipyramid (crystal shard) along +Y, flat shaded.</summary>
        public void Crystal(Material material, float radius, float up, float down, int sides = 6, float twist = 0f)
        {
            List<int> list = Sub(material);
            Vector3 top = Vector3.up * up;
            Vector3 bottom = Vector3.down * down;
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides + twist;
                float a1 = (i + 1) * Mathf.PI * 2f / sides + twist;
                Vector3 p0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * radius;
                Vector3 p1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * radius;
                FlatTri(list, p0, p1, top);
                FlatTri(list, p1, p0, bottom);
            }
        }

        private void FlatTri(List<int> list, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            Vector3 centroid = (a + b + c) / 3f;
            Vector3 outward = new Vector3(centroid.x, centroid.y * 0.2f, centroid.z);
            if (Vector3.Dot(n, outward) < 0f)
            {
                n = -n;
            }

            n.Normalize();
            Tri(list, V(a, n, Vector2.zero), V(b, n, Vector2.right), V(c, n, Vector2.up));
        }

        // ------------------------------------------------------------------ paths

        public static Vector3[] Bezier(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int steps = 16)
        {
            var points = new Vector3[steps + 1];
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                float u = 1f - t;
                points[i] = u * u * u * a + 3f * u * u * t * b + 3f * u * t * t * c + t * t * t * d;
            }

            return points;
        }

        public static Vector3[] Helix(float radius, float y0, float y1, float turns, int steps)
        {
            var points = new Vector3[steps + 1];
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                float a = t * turns * Mathf.PI * 2f;
                points[i] = new Vector3(Mathf.Cos(a) * radius, Mathf.Lerp(y0, y1, t), Mathf.Sin(a) * radius);
            }

            return points;
        }

        // ------------------------------------------------------------------ output

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            if (_vertices.Count > 65000)
            {
                mesh.indexFormat = IndexFormat.UInt32;
            }

            mesh.SetVertices(_vertices);
            mesh.SetNormals(_normals);
            mesh.SetUVs(0, _uvs);
            mesh.subMeshCount = _triangles.Count;
            for (int i = 0; i < _triangles.Count; i++)
            {
                mesh.SetTriangles(_triangles[i], i);
            }

            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
