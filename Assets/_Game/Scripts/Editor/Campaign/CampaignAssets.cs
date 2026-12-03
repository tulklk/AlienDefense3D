using System;
using System.Collections.Generic;
using System.IO;
using AlienDefense.Environment;
using AlienDefense.EditorTools.TowerModels;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace AlienDefense.EditorTools.Campaign
{
    /// <summary>Asset plumbing shared by every campaign kit (Level 04-20): materials, mesh assets and prefabs written
    /// to fixed paths so a rebuild updates them in place (GUIDs and mesh file ids stay stable, scene instances keep
    /// their links). Any generated asset can be protected from rebuilds by giving it the asset label
    /// <see cref="LockLabel"/> in the Inspector - the builder then reuses it untouched.</summary>
    public static class CampaignAssets
    {
        public const string LockLabel = "CampaignLocked";
        public const string ArtRoot = "Assets/_Game/Art/Campaign";
        public const string PrefabRoot = "Assets/_Game/Prefabs/Campaign";

        private static readonly Dictionary<string, Material> MaterialCache = new Dictionary<string, Material>();

        public static int MeshesWritten { get; private set; }
        public static int PrefabsWritten { get; private set; }
        public static int LockedSkipped { get; private set; }

        public static void ResetStats()
        {
            MeshesWritten = 0;
            PrefabsWritten = 0;
            LockedSkipped = 0;
            MaterialCache.Clear();
        }

        // ------------------------------------------------------------------ folders / locks

        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        public static bool IsLocked(Object asset)
        {
            return asset != null && Array.IndexOf(AssetDatabase.GetLabels(asset), LockLabel) >= 0;
        }

        // ------------------------------------------------------------------ materials

        /// <summary>URP Lit material owned by the campaign (Art/Campaign/Materials/{kit}/MAT_{kit}_{name}). Rewritten
        /// from these values on every build unless locked. emission is in linear HDR (colour * intensity).</summary>
        public static Material Mat(string kit, string name, Color color, float smoothness = 0.25f, float metallic = 0f, Color emission = default)
        {
            string key = kit + "/" + name;
            if (MaterialCache.TryGetValue(key, out Material cached) && cached != null)
            {
                return cached;
            }

            string folder = ArtRoot + "/Materials/" + kit;
            EnsureFolder(folder);
            string path = folder + "/MAT_" + kit + "_" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }

            if (!IsLocked(material))
            {
                material.shader = Shader.Find("Universal Render Pipeline/Lit");
                material.SetColor("_BaseColor", color);
                material.SetFloat("_Smoothness", smoothness);
                material.SetFloat("_Metallic", metallic);
                bool emissive = emission.maxColorComponent > 0.001f;
                material.SetColor("_EmissionColor", emissive ? emission : Color.black);
                if (emissive)
                {
                    material.EnableKeyword("_EMISSION");
                    material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                }
                else
                {
                    material.DisableKeyword("_EMISSION");
                }

                material.enableInstancing = true;
                EditorUtility.SetDirty(material);
            }
            else
            {
                LockedSkipped++;
            }

            MaterialCache[key] = material;
            return material;
        }

        /// <summary>Additive soft glow (AlienDefense/WorldGlowAdditive + a generated radial texture) for light pools on
        /// the ground and halos - the project's replacement for real-time point lights. alpha = strength.</summary>
        public static Material AdditiveGlow(string kit, string name, Color color)
        {
            string key = kit + "/" + name;
            if (MaterialCache.TryGetValue(key, out Material cached) && cached != null)
            {
                return cached;
            }

            string folder = ArtRoot + "/Materials/" + kit;
            EnsureFolder(folder);
            string path = folder + "/MAT_" + kit + "_" + name + ".mat";
            Shader shader = Shader.Find("AlienDefense/WorldGlowAdditive");
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            if (!IsLocked(material))
            {
                material.shader = shader;
                material.SetTexture("_BaseMap", RadialTexture());
                material.SetColor("_BaseColor", color);
                EditorUtility.SetDirty(material);
            }

            MaterialCache[key] = material;
            return material;
        }

        private static Texture2D RadialTexture()
        {
            string folder = ArtRoot + "/Textures";
            EnsureFolder(folder);
            string path = folder + "/T_Campaign_RadialGlow.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null)
            {
                return existing;
            }

            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size * 0.5f, size * 0.5f)) / (size * 0.5f);
                    float a = Mathf.Clamp01(1f - d);
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                }
            }

            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Self-lit material: base colour plus the same colour as HDR emission.</summary>
        public static Material Glow(string kit, string name, Color color, float intensity)
        {
            return Mat(kit, name, color, 0.5f, 0f, color * intensity);
        }

        public static Color Hex(int rgb)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);
        }

        // ------------------------------------------------------------------ meshes

        /// <summary>Writes the mesh to {ArtRoot}/Meshes/{kit}/SM_{name}.asset, reusing the existing asset object (same
        /// file id) through the Mesh API - copying serialized data can leave stale GPU sub-mesh layouts.</summary>
        public static Mesh SaveMesh(string kit, string name, Mesh source)
        {
            string folder = ArtRoot + "/Meshes/" + kit;
            EnsureFolder(folder);
            string path = folder + "/SM_" + name + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null && IsLocked(mesh))
            {
                LockedSkipped++;
                Object.DestroyImmediate(source);
                return mesh;
            }

            if (mesh == null)
            {
                source.name = "SM_" + name;
                AssetDatabase.CreateAsset(source, path);
                MeshesWritten++;
                return source;
            }

            mesh.Clear();
            mesh.indexFormat = source.indexFormat;
            mesh.SetVertices(source.vertices);
            mesh.SetNormals(source.normals);
            mesh.SetUVs(0, source.uv);
            mesh.subMeshCount = source.subMeshCount;
            for (int i = 0; i < source.subMeshCount; i++)
            {
                mesh.SetTriangles(source.GetTriangles(i), i);
            }

            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            Object.DestroyImmediate(source);
            MeshesWritten++;
            return mesh;
        }

        // ------------------------------------------------------------------ prefabs

        /// <summary>One renderable part of a prefab: its own mesh + materials, a local pose, an optional spin.</summary>
        public sealed class Part
        {
            public string Name;
            public ProcMesh Mesh;
            public Vector3 Position;
            public Vector3 Euler;
            public Vector3 SpinAxis;
            public float SpinDegreesPerSecond;

            public Part(string name, ProcMesh mesh)
            {
                Name = name;
                Mesh = mesh;
            }
        }

        public enum Usage
        {
            /// <summary>Static scenery: batching static, no colliders, never absorbed.</summary>
            Static,

            /// <summary>Scenery that moves (spinning parts): not batching static.</summary>
            Dynamic,

            /// <summary>Tractor-beam absorbable prop (XP by size, see <see cref="AbsorbXp"/>).</summary>
            Absorbable,
        }

        /// <summary>Builds (or updates in place) {PrefabRoot}/{kit}/PF_{kit}_{name}.prefab. The first part is the
        /// root renderer; further parts become children (needed for anything that spins). Returns the prefab asset.</summary>
        public static GameObject SavePrefab(string kit, string name, Usage usage, params Part[] parts)
        {
            string folder = PrefabRoot + "/" + kit;
            EnsureFolder(folder);
            string path = folder + "/PF_" + kit + "_" + name + ".prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null && IsLocked(existing))
            {
                LockedSkipped++;
                return existing;
            }

            var root = new GameObject("PF_" + kit + "_" + name);
            try
            {
                for (int i = 0; i < parts.Length; i++)
                {
                    Part part = parts[i];
                    GameObject go = i == 0 ? root : new GameObject(part.Name);
                    if (i > 0)
                    {
                        go.transform.SetParent(root.transform, false);
                        go.transform.localPosition = part.Position;
                        go.transform.localEulerAngles = part.Euler;
                    }

                    string meshName = kit + "_" + name + (i == 0 ? "" : "_" + part.Name);
                    Mesh mesh = SaveMesh(kit, meshName, part.Mesh.ToMesh("SM_" + meshName));
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var renderer = go.AddComponent<MeshRenderer>();
                    renderer.sharedMaterials = part.Mesh.Materials;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                    renderer.lightProbeUsage = LightProbeUsage.Off;
                    renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                    if (part.SpinDegreesPerSecond != 0f)
                    {
                        go.AddComponent<AmbientSpinner>().Configure(part.SpinAxis, part.SpinDegreesPerSecond, renderer);
                    }
                }

                bool anySpin = Array.Exists(parts, p => p.SpinDegreesPerSecond != 0f);
                StaticEditorFlags flags = usage == Usage.Static && !anySpin ? StaticEditorFlags.BatchingStatic : 0;
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, flags);
                }

                if (usage == Usage.Absorbable)
                {
                    // AddComponent runs OnValidate before the visual root can be assigned: mute that one warning.
                    bool logging = Debug.unityLogger.logEnabled;
                    Debug.unityLogger.logEnabled = false;
                    var absorbable = root.AddComponent<TractorAbsorbableProp>();
                    Debug.unityLogger.logEnabled = logging;
                    var so = new SerializedObject(absorbable);
                    so.FindProperty("_visualRoot").objectReferenceValue = root.transform;
                    so.FindProperty("_experienceReward").intValue = AbsorbXp(root);
                    so.ApplyModifiedPropertiesWithoutUndo();
                }

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
                PrefabsWritten++;
                return saved;
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        public static GameObject SavePrefab(string kit, string name, Usage usage, ProcMesh mesh)
        {
            return SavePrefab(kit, name, usage, new Part("Body", mesh));
        }

        /// <summary>The project's prop XP rule (Level 2 / 3): absorb size >= 0.45 m gives 2 XP, smaller gives 1.</summary>
        public static int AbsorbXp(GameObject root)
        {
            Bounds b = Bounds(root);
            return Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)) >= 0.45f ? 2 : 1;
        }

        public static Bounds Bounds(GameObject root)
        {
            bool any = false;
            Bounds b = default;
            foreach (MeshFilter f in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (f.sharedMesh == null)
                {
                    continue;
                }

                Bounds local = f.sharedMesh.bounds;
                Matrix4x4 m = root.transform.worldToLocalMatrix * f.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = local.center + Vector3.Scale(local.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 p = m.MultiplyPoint3x4(corner);
                    if (!any)
                    {
                        b = new Bounds(p, Vector3.zero);
                        any = true;
                    }
                    else
                    {
                        b.Encapsulate(p);
                    }
                }
            }

            return b;
        }
    }

    /// <summary>Deterministic random numbers for the builders (same seed, same level).</summary>
    public sealed class CampaignRandom
    {
        private readonly System.Random _random;

        public CampaignRandom(int seed)
        {
            _random = new System.Random(seed);
        }

        public float Value => (float)_random.NextDouble();

        public float Range(float min, float max) => min + (max - min) * Value;

        public int Range(int minInclusive, int maxExclusive) => _random.Next(minInclusive, maxExclusive);

        public bool Chance(float p) => Value < p;

        public T Pick<T>(IList<T> list) => list[_random.Next(list.Count)];
    }
}
