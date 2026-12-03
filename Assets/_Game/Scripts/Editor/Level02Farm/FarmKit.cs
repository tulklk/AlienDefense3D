using System.Collections.Generic;
using System.IO;
using AlienDefense.EditorTools.TowerModels;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace AlienDefense.EditorTools.Level02Farm
{
    /// <summary>Shared plumbing for the Level 02 farm world: every procedural model is authored with ProcMesh using
    /// colour "keys" and baked into ONE vertex-coloured mesh drawn with the existing Level 02 VertexColorLit material
    /// (one material for the whole farm kit, SRP-batcher friendly), plus a small raw builder for the crop rows.</summary>
    public static class FarmKit
    {
        public const string ArtRoot = "Assets/_Game/Art/Level02/FarmWorld";
        public const string MeshFolder = ArtRoot + "/Meshes";
        public const string PrefabFolder = "Assets/_Game/Prefabs/Level02/FarmWorld";
        private const string VertexLitMaterialPath = "Assets/_Game/Art/Level02/Materials/MAT_Level02_VertexLit.mat";

        private static readonly Dictionary<Color32, Material> Keys = new Dictionary<Color32, Material>();
        private static readonly Dictionary<int, Color> KeyColors = new Dictionary<int, Color>();
        private static Material _material;

        // palette (user art direction + farm kit colours)
        public static readonly Color Grass = Hex(0x69B84F), DarkGrass = Hex(0x487D38), DrySoil = Hex(0xB38A59), WetSoil = Hex(0x75513A);
        public static readonly Color Wheat = Hex(0xE8BD52), WheatDark = Hex(0xC9963A), CornGreen = Hex(0x529748), CornDark = Hex(0x3C7436);
        public static readonly Color BarnRed = Hex(0xB95042), BarnRedDark = Hex(0x8A3A30), Wood = Hex(0x98704F), WoodDark = Hex(0x6E4E36);
        public static readonly Color WoodLight = Hex(0xB9906A), Straw = Hex(0xE2B95A), StrawDark = Hex(0xB98E3C), Rust = Hex(0x8A5942);
        public static readonly Color Metal = Hex(0x7F8790), MetalDark = Hex(0x3E434A), Tyre = Hex(0x2B2B2E), Rim = Hex(0xD9C24A);
        public static readonly Color TractorGreen = Hex(0x3E8F43), TractorGreenDark = Hex(0x2A6A31), HarvesterYellow = Hex(0xE7B53A);
        public static readonly Color TruckBlue = Hex(0x3F6FA8), Glass = Hex(0x9FD3E6), White = Hex(0xEDE8DC), Black = Hex(0x1C1C1F);
        public static readonly Color Lamp = Hex(0xFFE7A0), Water = Hex(0x6FB9E3), Pumpkin = Hex(0xE58A2E), Tomato = Hex(0xD9442E);
        public static readonly Color Cabbage = Hex(0x8CC66A), Carrot = Hex(0xE9822E), Sunflower = Hex(0xF2C230), Leaf = Hex(0x4E9A40);
        public static readonly Color Apple = Hex(0xD23B30), Orange = Hex(0xF09A2A), Pink = Hex(0xE9A0A0), PinkDark = Hex(0xC97C7E);
        public static readonly Color Necro = Hex(0xA346DD), ZombieGreen = Hex(0x8CA75C), Warning = Hex(0xF2C12E), Burlap = Hex(0xC9B98F);

        public static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);

        public static Material Material
        {
            get
            {
                if (_material == null) _material = AssetDatabase.LoadAssetAtPath<Material>(VertexLitMaterialPath);
                return _material;
            }
        }

        /// <summary>A ProcMesh "material" that only carries a colour; Bake turns it into vertex colour.</summary>
        public static Material C(Color c)
        {
            Color32 k = c;
            if (!Keys.TryGetValue(k, out Material m) || m == null)
            {
                m = new Material(Shader.Find("Hidden/InternalErrorShader")) { name = "key_" + k.r + "_" + k.g + "_" + k.b, hideFlags = HideFlags.DontSave };
                Keys[k] = m;
            }

            // the colour is kept beside the key, by instance id: Material.color is not reliable on this shader once the
            // editor has unloaded / reloaded assets (it came back black and baked black vertex colours)
            KeyColors[m.GetInstanceID()] = c;
            return m;
        }

        /// <summary>One sub-mesh, vertex colours from the keys, recomputed bounds. Optional per-vertex tint jitter keeps
        /// big flat areas from looking like plastic.</summary>
        public static Mesh Bake(ProcMesh pm, string name)
        {
            Mesh src = pm.ToMesh(name);
            Material[] keys = pm.Materials;
            var colors = new Color[src.vertexCount];
            var tris = new List<int>(src.triangles.Length);
            for (int s = 0; s < src.subMeshCount; s++)
            {
                Color c = s < keys.Length && !ReferenceEquals(keys[s], null) && KeyColors.TryGetValue(keys[s].GetInstanceID(), out Color kc) ? kc : Color.magenta;
                foreach (int t in src.GetTriangles(s))
                {
                    colors[t] = c;
                    tris.Add(t);
                }
            }

            var mesh = new Mesh { name = name };
            if (src.vertexCount > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(src.vertices);
            mesh.SetNormals(src.normals);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            Object.DestroyImmediate(src);
            return mesh;
        }

        public static Mesh Save(Mesh mesh, string name)
        {
            EnsureFolder(MeshFolder);
            string path = MeshFolder + "/" + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                mesh.name = name;
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }

            existing.Clear();
            existing.indexFormat = mesh.indexFormat;
            existing.vertices = mesh.vertices;
            existing.normals = mesh.normals;
            existing.colors = mesh.colors;
            existing.subMeshCount = 1;
            existing.SetTriangles(mesh.triangles, 0);
            existing.RecalculateBounds();
            existing.name = name;
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(mesh);
            return existing;
        }

        public static Mesh BakeSave(ProcMesh pm, string name) => Save(Bake(pm, name), name);

        private const string WindMaterialPath = ArtRoot + "/MAT_Level02_FarmWind.mat";
        private static Material _windMaterial;

        /// <summary>Same VertexColorLit shader with wind switched on: vertices with alpha below 1 sway (crops).
        /// A second material of the same shader keeps the SRP batcher happy.</summary>
        public static Material WindMaterial
        {
            get
            {
                if (_windMaterial != null) return _windMaterial;
                _windMaterial = AssetDatabase.LoadAssetAtPath<Material>(WindMaterialPath);
                if (_windMaterial == null)
                {
                    EnsureFolder(ArtRoot);
                    _windMaterial = new Material(Material) { name = "MAT_Level02_FarmWind" };
                    AssetDatabase.CreateAsset(_windMaterial, WindMaterialPath);
                }

                _windMaterial.SetFloat("_WindStrength", 0.09f);
                _windMaterial.SetFloat("_WindSpeed", 1.7f);
                _windMaterial.SetFloat("_WindFrequency", 0.55f);
                EditorUtility.SetDirty(_windMaterial);
                return _windMaterial;
            }
        }

        /// <summary>Colour carrying a wind weight in alpha (0 = rigid, 1 = full sway) for the wind material.</summary>
        public static Color Sway(Color c, float weight)
        {
            c.a = 1f - Mathf.Clamp01(weight);
            return c;
        }

        public static GameObject Part(string name, Transform parent, Mesh mesh, Vector3 localPos, Quaternion localRot, Material material)
        {
            GameObject go = Part(name, parent, mesh, localPos, localRot);
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        public static GameObject Part(string name, Transform parent, Mesh mesh, Vector3 localPos, Quaternion localRot)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = Material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = true;
            // BlendProbes: with no probe group in the level this is the scene ambient probe; "Off" rendered the
            // shaded sides pitch black in this shader (SampleSH got no data)
            r.lightProbeUsage = LightProbeUsage.BlendProbes;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go;
        }

        public static void MarkStatic(GameObject go)
        {
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        }

        public static void EnsureFolder(string path)
        {
            string[] parts = path.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }
    }

    /// <summary>Minimal coloured triangle soup for dense crop rows (thousands of tiny blades would be wasteful as
    /// ProcMesh primitives).</summary>
    public sealed class RawMesh
    {
        private readonly List<Vector3> _v = new List<Vector3>();
        private readonly List<Vector3> _n = new List<Vector3>();
        private readonly List<Color> _c = new List<Color>();
        private readonly List<int> _t = new List<int>();

        public int Triangles => _t.Count / 3;

        /// <summary>0 = true face normals; towards 1 every face is lit like the ground (soft foliage look: both
        /// sides of a blade read bright and strip-edge skirts do not show as dark seams).</summary>
        public float NormalUpBias;

        public void Tri(Vector3 a, Vector3 b, Vector3 c, Color ca, Color cb, Color cc)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            n = n.sqrMagnitude > 1e-12f ? n.normalized : Vector3.up;
            if (NormalUpBias > 0f) n = Vector3.Lerp(n, Vector3.up, NormalUpBias).normalized;
            int i = _v.Count;
            _v.Add(a); _v.Add(b); _v.Add(c);
            _n.Add(n); _n.Add(n); _n.Add(n);
            _c.Add(ca); _c.Add(cb); _c.Add(cc);
            _t.Add(i); _t.Add(i + 1); _t.Add(i + 2);
        }

        /// <summary>Double-sided triangle (thin blades / leaves seen from both sides).</summary>
        public void Tri2(Vector3 a, Vector3 b, Vector3 c, Color ca, Color cb, Color cc)
        {
            Tri(a, b, c, ca, cb, cc);
            Tri(a, c, b, ca, cc, cb);
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color ca, Color cb, Color cc, Color cd)
        {
            Tri(a, b, c, ca, cb, cc);
            Tri(a, c, d, ca, cc, cd);
        }

        /// <summary>Flat-shaded height field over a W x L rectangle centred on the origin (x across, z along), one
        /// colour per triangle taken at its centroid, plus vertical skirts down to y = 0 on all four edges.</summary>
        public void HeightField(float width, float length, float cellX, float cellZ, System.Func<float, float, float> height,
            System.Func<float, float, float, Color> colour, bool skirts = true)
        {
            int nx = Mathf.Max(1, Mathf.RoundToInt(width / cellX)), nz = Mathf.Max(1, Mathf.RoundToInt(length / cellZ));
            float dx = width / nx, dz = length / nz, x0 = -width * 0.5f, z0 = -length * 0.5f;
            Vector3 P(int i, int k) { float x = x0 + i * dx, z = z0 + k * dz; return new Vector3(x, height(x, z), z); }
            Color Cc(Vector3 a, Vector3 b, Vector3 c) { Vector3 m = (a + b + c) / 3f; return colour(m.x, m.y, m.z); }
            for (int i = 0; i < nx; i++)
            {
                for (int k = 0; k < nz; k++)
                {
                    Vector3 a = P(i, k), b = P(i, k + 1), c = P(i + 1, k + 1), d = P(i + 1, k);
                    Color c1 = Cc(a, b, c), c2 = Cc(a, c, d);
                    Tri(a, b, c, c1, c1, c1);
                    Tri(a, c, d, c2, c2, c2);
                }
            }

            if (!skirts) return;
            for (int i = 0; i < nx; i++)
            {
                Skirt(P(i, 0), P(i + 1, 0), colour);
                Skirt(P(i + 1, nz), P(i, nz), colour);
            }

            for (int k = 0; k < nz; k++)
            {
                Skirt(P(0, k + 1), P(0, k), colour);
                Skirt(P(nx, k), P(nx, k + 1), colour);
            }
        }

        private void Skirt(Vector3 a, Vector3 b, System.Func<float, float, float, Color> colour)
        {
            if (a.y < 0.02f && b.y < 0.02f) return;
            Vector3 a0 = new Vector3(a.x, 0f, a.z), b0 = new Vector3(b.x, 0f, b.z);
            float mx = (a.x + b.x) * 0.5f, mz = (a.z + b.z) * 0.5f;
            Color top = colour(mx, (a.y + b.y) * 0.5f, mz); // same sway weight as the surface edge it hangs from
            Color bottom = colour(mx, (a.y + b.y) * 0.2f, mz);
            bottom.a = 1f; // the foot of a skirt never sways
            Quad(a0, a, b, b0, bottom, top, top, bottom);
        }

        /// <summary>Low-poly dome (cabbage, pumpkin, bush): bottom ring, bulge ring, apex.</summary>
        public void Dome(Vector3 centre, float radius, float height, int sides, Color side, Color top, float yaw = 0f)
        {
            var ring0 = new Vector3[sides];
            var ring1 = new Vector3[sides];
            for (int s = 0; s < sides; s++)
            {
                float a = (yaw + s * 360f / sides) * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                ring0[s] = centre + dir * (radius * 0.7f);
                ring1[s] = centre + dir * radius + Vector3.up * (height * 0.45f);
            }

            Vector3 apex = centre + Vector3.up * height;
            for (int s = 0; s < sides; s++)
            {
                int n = (s + 1) % sides;
                Quad(ring0[s], ring1[s], ring1[n], ring0[n], side, side, side, side);
                Tri(ring1[s], apex, ring1[n], top, top, top);
            }
        }

        /// <summary>Thin double-sided blade from a base segment to a tip (leaf, stalk, tuft).</summary>
        public void Blade(Vector3 baseA, Vector3 baseB, Vector3 tip, Color baseColour, Color tipColour)
        {
            Tri2(baseA, tip, baseB, baseColour, tipColour, baseColour);
        }

        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name };
            if (_v.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(_v);
            m.SetNormals(_n);
            m.SetColors(_c);
            m.SetTriangles(_t, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
