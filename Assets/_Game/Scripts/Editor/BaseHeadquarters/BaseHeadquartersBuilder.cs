using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using AlienDefense.Base.Headquarters;
using AlienDefense.EditorTools.TowerModels;
using AlienDefense.Towers;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace AlienDefense.EditorTools.BaseHeadquarters
{
    /// <summary>"AlienDefense/Setup/46. Build UFO Base Headquarters" - the one source of the levels' UFO Base model.
    ///
    /// Replaces the old single Tripo mesh (PF_PlayerBase: 502k tris decimated to 40k, one 1024 JPEG atlas at ~37 px/m,
    /// a normal map baked for the undecimated mesh) with a clean modular Alien Command Headquarters modelled in code
    /// with the shared ProcMesh kit: octagonal deck, command building with panelled walls and an automatic door, a
    /// transparent energy-glass dome, an interior command centre with five alien crew, an energy fence, functional
    /// equipment zones and a separate UFO landing pad.
    ///
    /// Output (all re-generated in place, GUIDs kept, so scenes keep their references):
    /// - Art/Base/Headquarters/{Textures, Materials, Meshes, Animation}
    /// - Prefabs/Base/Headquarters/PF_BaseHQ.prefab (master) + PF_BaseHQ_{Forest, Farm, Coastal, NeonCity} variants
    ///   (same building; skirt material and a few themed props differ), PF_BaseHQ_LandingPad, PF_BaseHQ_Walkway.
    ///
    /// Visual only: no colliders, no gameplay scripts (BaseTarget, the enemy routes and BaseHealthService are untouched).
    /// Re-runnable; ends by re-applying the levels (menu 47) so a rebuild can never leave a level on an old copy.</summary>
    public static partial class BaseHeadquartersBuilder
    {
        public enum BaseTheme
        {
            Forest = 0,
            Farm = 1,
            Coastal = 2,
            NeonCity = 3,
        }

        private const string ArtRoot = "Assets/_Game/Art/Base/Headquarters";
        private const string TextureFolder = ArtRoot + "/Textures";
        private const string MaterialFolder = ArtRoot + "/Materials";
        private const string MeshFolder = ArtRoot + "/Meshes";
        private const string AnimationFolder = ArtRoot + "/Animation";
        private const string MeshAssetPath = MeshFolder + "/BaseHQ_Meshes.asset";
        public const string PrefabFolder = "Assets/_Game/Prefabs/Base/Headquarters";
        public const string MasterPrefabPath = PrefabFolder + "/PF_BaseHQ.prefab";
        public const string LandingPadPrefabPath = PrefabFolder + "/PF_BaseHQ_LandingPad.prefab";
        public const string WalkwayPrefabPath = PrefabFolder + "/PF_BaseHQ_Walkway.prefab";

        /// <summary>Names the level integrator relies on.</summary>
        public const string FenceGroupName = "Fence";
        public const string OutskirtsGroupName = "Outskirts";
        public const string ThemeGroupPrefix = "Theme_";
        public const string SkirtName = "DeckSkirt";

        // Layout (metres, base local space: +Z = towards the landing pad / gameplay camera, -Z = towards the enemies).
        internal const float DeckRadius = 4.85f;   // octagon circumradius
        internal const float DeckTop = 0.32f;
        internal const float FenceRadius = 4.6f;
        internal const float WallRadius = 3.05f;
        internal const float FloorY = 1.872f;      // interior floor (top of the flange)
        internal const float DomeRadius = 2.94f;
        internal const float GateHalfWidth = 1.75f;

        public static string ThemePrefabPath(BaseTheme theme) => $"{PrefabFolder}/PF_BaseHQ_{theme}.prefab";

        [MenuItem("AlienDefense/Setup/46. Build UFO Base Headquarters", priority = 146)]
        private static void BuildMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[BaseHQ] Stop Play mode first.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            var report = new StringBuilder();
            GameObject master = BuildAssets(report);
            BaseHeadquartersLevelIntegrator.ApplyToAllLevels(report);
            UpdateDefenseCard(master, report);
            Debug.Log(report.ToString());
        }

        private const string DefenseConfigPath = "Assets/_Game/Data/Towers/DefenseMetaConfig.asset";

        /// <summary>The Defense tab's UFO Base card shows the base the levels use: preview model = the master prefab
        /// (door turned towards the viewer), card icon re-rendered in the showcase thumbnail studio.</summary>
        public static void UpdateDefenseCard(GameObject master, StringBuilder report)
        {
            if (master == null || AssetDatabase.LoadAssetAtPath<DefenseMetaConfig>(DefenseConfigPath) == null)
            {
                report.AppendLine("  Defense card: DefenseMetaConfig or master prefab missing - skipped.");
                return;
            }

            // The thumbnail studio swaps scenes; load the assets again afterwards (earlier references can go stale).
            Sprite thumbnail = ShowcaseTowerBuilder.RenderCardThumbnail(master, "UFOBase", new Color(0.4f, 0.9f, 1f), 160f);
            master = AssetDatabase.LoadAssetAtPath<GameObject>(MasterPrefabPath);
            var config = AssetDatabase.LoadAssetAtPath<DefenseMetaConfig>(DefenseConfigPath);
            var so = new SerializedObject(config);
            so.FindProperty("_basePreviewModel").objectReferenceValue = master;
            if (thumbnail != null)
            {
                so.FindProperty("_baseIcon").objectReferenceValue = thumbnail;
            }

            SerializedProperty preview = so.FindProperty("_basePreview");
            preview.FindPropertyRelative("OverrideRotation").boolValue = true;
            preview.FindPropertyRelative("RotationY").floatValue = 160f;
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            report.AppendLine("  Defense card: preview model = PF_BaseHQ, icon " + (thumbnail != null ? AssetDatabase.GetAssetPath(thumbnail) : "FAILED"));
        }

        [MenuItem("AlienDefense/Setup/46b. Build UFO Base Headquarters (assets only)", priority = 147)]
        private static void BuildAssetsOnlyMenu()
        {
            var report = new StringBuilder();
            BuildAssets(report);
            Debug.Log(report.ToString());
        }

        /// <summary>Builds or refreshes every texture, material, mesh and prefab. Safe to call from other builders.</summary>
        public static GameObject BuildAssets(StringBuilder report)
        {
            report.AppendLine("[BaseHQ] Build UFO Base Headquarters");
            EditorFolderUtility.EnsureFolder(MeshFolder);
            EditorFolderUtility.EnsureFolder(AnimationFolder);
            EditorFolderUtility.EnsureFolder(PrefabFolder);
            CreateTextures();
            CreateMaterials();
            _meshes.Clear();
            _persisted.Clear();
            _storedByName = null;
            PaletteDone.Clear();

            GameObject pad = BuildLandingPad(report);
            GameObject walkway = BuildWalkway(report);
            GameObject master = BuildMaster(report);
            foreach (BaseTheme theme in Enum.GetValues(typeof(BaseTheme)))
            {
                BuildThemeVariant(master, theme, report);
            }

            BuildModules(report);

            StoreMeshes(report);
            AssetDatabase.SaveAssets();
            report.AppendLine($"Prefabs: {MasterPrefabPath}, 4 theme variants, {AssetDatabase.GetAssetPath(pad)}, {AssetDatabase.GetAssetPath(walkway)}");
            return AssetDatabase.LoadAssetAtPath<GameObject>(MasterPrefabPath);
        }

        /// <summary>The master prefab, built first if it does not exist yet.</summary>
        public static GameObject EnsureMasterPrefab(StringBuilder report)
        {
            var master = AssetDatabase.LoadAssetAtPath<GameObject>(MasterPrefabPath);
            return master != null ? master : BuildAssets(report);
        }

        // ------------------------------------------------------------------ assembly context

        private sealed class Model
        {
            public GameObject Root;
            public string Name;
            public int Triangles;
            public int Renderers;
            public readonly List<TowerIdleAnimator.Spin> Spins = new List<TowerIdleAnimator.Spin>();
            public readonly List<TowerIdleAnimator.Bob> Bobs = new List<TowerIdleAnimator.Bob>();
            public readonly List<TowerIdleAnimator.Pulse> Pulses = new List<TowerIdleAnimator.Pulse>();
            public readonly List<GameObject> LowQuality = new List<GameObject>();
        }

        /// <summary>Generated meshes of this run, keyed by name (stored into one asset at the end).</summary>
        private static readonly Dictionary<string, Mesh> _meshes = new Dictionary<string, Mesh>();

        private static Model Begin(string name)
        {
            return new Model { Name = name, Root = new GameObject(name) };
        }

        private static Transform Group(Transform parent, string name, Vector3 position = default, float yaw = 0f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return go.transform;
        }

        /// <summary>Unique mesh built from a ProcMesh (cached by name for this run).</summary>
        private static Mesh MeshOf(string meshName, Action<ProcMesh> build, out Material[] materials)
        {
            var pm = new ProcMesh();
            build(pm);
            materials = pm.Materials;
            string unique = meshName;
            for (int i = 2; _meshes.ContainsKey(unique); i++)
            {
                unique = meshName + "_" + i;
            }

            meshName = unique;
            Mesh mesh = pm.ToMesh(meshName);
            _meshes[meshName] = mesh;
            return mesh;
        }

        /// <summary>Mesh part under parent. isStatic = never moves (static batching); shadows off for small glow bits.</summary>
        private static GameObject Part(Model model, Transform parent, string name, Action<ProcMesh> build, bool isStatic = true,
            bool castShadows = true, Vector3 position = default, Quaternion? rotation = null)
        {
            Mesh mesh = MeshOf($"{model.Name}_{PathName(parent, model)}{name}", build, out Material[] materials);
            return Place(model, parent, name, mesh, materials, isStatic, castShadows, position, rotation ?? Quaternion.identity);
        }

        /// <summary>Instance of an existing (shared) mesh.</summary>
        private static GameObject Place(Model model, Transform parent, string name, Mesh mesh, Material[] materials, bool isStatic,
            bool castShadows, Vector3 position, Quaternion rotation)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            bool anyOpaque = materials.Any(m => m != null && m.renderQueue < (int)RenderQueue.AlphaTest);
            renderer.shadowCastingMode = castShadows && anyOpaque ? ShadowCastingMode.On : ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            // No light / reflection probes: every piece then shares the scene's ambient SH and reflection, so static
            // batching can draw all pieces of one material in one call (per-renderer probe data splits batches).
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            renderer.allowOcclusionWhenDynamic = true;
            if (isStatic)
            {
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            }

            model.Triangles += mesh.triangles.Length / 3;
            model.Renderers++;
            return go;
        }

        private static string PathName(Transform parent, Model model)
        {
            var parts = new List<string>();
            for (Transform t = parent; t != null && t != model.Root.transform; t = t.parent)
            {
                parts.Insert(0, t.name);
            }

            return parts.Count == 0 ? "" : string.Join("_", parts) + "_";
        }

        private static void Spin(Model model, Transform target, Vector3 axis, float degreesPerSecond)
        {
            model.Spins.Add(new TowerIdleAnimator.Spin { Target = target, Axis = axis, DegreesPerSecond = degreesPerSecond });
        }

        private static void Bob(Model model, Transform target, float amplitude, float period, float phase = 0f)
        {
            model.Bobs.Add(new TowerIdleAnimator.Bob { Target = target, Amplitude = amplitude, Period = period, Phase = phase });
        }

        private static void Pulse(Model model, Transform target, float amount, float period, float phase = 0f)
        {
            model.Pulses.Add(new TowerIdleAnimator.Pulse { Target = target, Amount = amount, Period = period, Phase = phase });
        }

        private static void FinishAnimation(Model model)
        {
            if (model.Spins.Count + model.Bobs.Count + model.Pulses.Count == 0)
            {
                return;
            }

            var animator = model.Root.AddComponent<TowerIdleAnimator>();
            animator.EditorSetup(model.Spins.ToArray(), model.Bobs.ToArray(), model.Pulses.ToArray());
        }

        private static void NoShadows(Transform group)
        {
            foreach (Renderer renderer in group.GetComponentsInChildren<Renderer>(true))
            {
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        /// <summary>Point on the base's ground ring: theta in degrees from +Z towards +X.</summary>
        internal static Vector3 Polar(float thetaDeg, float radius, float y = 0f)
        {
            float a = thetaDeg * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a) * radius, y, Mathf.Cos(a) * radius);
        }

        private static Quaternion Yaw(float degrees) => Quaternion.Euler(0f, degrees, 0f);

        // ------------------------------------------------------------------ saving

        /// <summary>Points every MeshFilter at a persistent sub-mesh of the one mesh asset (overwriting a same-named
        /// sub-mesh in place, so GUID + fileID - and with them every prefab and scene reference - stay valid), adds the
        /// idle animator, saves the prefab and destroys the scene copy.</summary>
        private static GameObject SavePersistent(Model model, string path, StringBuilder report)
        {
            foreach (MeshFilter filter in model.Root.GetComponentsInChildren<MeshFilter>(true))
            {
                ApplyPalette(filter);
            }

            int before = model.Root.GetComponentsInChildren<MeshRenderer>(true).Length;
            // Theme groups merge on their own (the variants switch them on and off) ...
            foreach (Transform group in model.Root.transform.Cast<Transform>().ToArray())
            {
                if (group.name.StartsWith(ThemeGroupPrefix))
                {
                    CombineStatic(model, group);
                }
            }

            // ... everything else that never moves (deck, building, dome, interior, props - or all of the pad /
            // walkway) becomes ONE renderer, so each material is drawn once for the whole base.
            CombineStatic(model, model.Root.transform);

            foreach (MeshFilter filter in model.Root.GetComponentsInChildren<MeshFilter>(true))
            {
                filter.sharedMesh = Persist(filter.sharedMesh);
            }

            FinishAnimation(model);
            int after = model.Root.GetComponentsInChildren<MeshRenderer>(true).Length;
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(model.Root, path);
            Object.DestroyImmediate(model.Root);
            report.AppendLine($"  {model.Name}: {model.Triangles:N0} tris, {before} mesh parts combined into {after} renderers -> {path}");
            return prefab;
        }

        /// <summary>Merges every static, non-clippable mesh part under a top-level group into ONE renderer (one sub-mesh
        /// per material). Static batching alone still drew each part separately here (URP + SRP batcher counted ~90
        /// batches for the base); a real merged mesh draws each material once. Kept separate: animated parts (not
        /// static), the fence / outskirts pieces (the level integrator clips and merges them per level), the deck
        /// skirt (variants swap its material) and anything the quality switch hides.</summary>
        private static void CombineStatic(Model model, Transform group)
        {
            var lowQuality = new HashSet<Transform>(model.LowQuality.Where(g => g != null).Select(g => g.transform));
            var parts = new List<MeshFilter>();
            foreach (MeshFilter filter in group.GetComponentsInChildren<MeshFilter>(true))
            {
                var renderer = filter.GetComponent<MeshRenderer>();
                bool skip = false;
                for (Transform t = filter.transform; t != null && t != group; t = t.parent)
                {
                    // Quality-switched objects, clippable fence pieces, the crew and (for the root pass) theme groups
                    // keep their own renderers.
                    skip |= lowQuality.Contains(t) || t.name == FenceGroupName || t.name == OutskirtsGroupName || t.name == "Crew"
                        || (t.parent == group && t.name.StartsWith(ThemeGroupPrefix));
                }

                if (renderer != null && filter.sharedMesh != null && filter.name != SkirtName && !skip
                    && GameObjectUtility.GetStaticEditorFlags(filter.gameObject).HasFlag(StaticEditorFlags.BatchingStatic))
                {
                    parts.Add(filter);
                }
            }

            if (parts.Count < 2)
            {
                return;
            }

            bool castShadows = parts.Any(f => f.GetComponent<MeshRenderer>().shadowCastingMode != ShadowCastingMode.Off);
            int partTriangles = parts.Sum(f => f.sharedMesh.triangles.Length / 3);
            string combinedName = group == model.Root.transform ? $"{model.Name}_Static" : $"{model.Name}_{group.name}_Combined";
            Mesh combined = CombineParts(parts, group.worldToLocalMatrix, combinedName, out Material[] materials);
            model.Triangles -= partTriangles; // Place() below counts the merged mesh again
            foreach (MeshFilter filter in parts)
            {
                _meshes.Remove(filter.sharedMesh.name);
                GameObject go = filter.gameObject;
                Object.DestroyImmediate(filter.GetComponent<MeshRenderer>());
                Object.DestroyImmediate(filter);
                if (go.transform.childCount == 0 && go.GetComponents<Component>().Length == 1)
                {
                    Object.DestroyImmediate(go);
                }
            }

            _meshes[combined.name] = combined;
            Place(model, group, group == model.Root.transform ? "Static_Combined" : group.name + "_Combined", combined, materials, true, castShadows, Vector3.zero, Quaternion.identity);
            model.Renderers -= parts.Count;
        }

        /// <summary>One mesh, one sub-mesh per material, from mesh parts (positions brought into the given space).</summary>
        internal static Mesh CombineParts(IList<MeshFilter> parts, Matrix4x4 toSpace, string name, out Material[] materials,
            Func<MeshFilter, Material, bool> include = null)
        {
            var byMaterial = new Dictionary<Material, List<CombineInstance>>();
            var order = new List<Material>();
            foreach (MeshFilter filter in parts)
            {
                Material[] mats = filter.GetComponent<MeshRenderer>().sharedMaterials;
                Matrix4x4 matrix = toSpace * filter.transform.localToWorldMatrix;
                for (int s = 0; s < filter.sharedMesh.subMeshCount && s < mats.Length; s++)
                {
                    if (include != null && !include(filter, mats[s]))
                    {
                        continue;
                    }

                    if (!byMaterial.TryGetValue(mats[s], out List<CombineInstance> list))
                    {
                        list = new List<CombineInstance>();
                        byMaterial[mats[s]] = list;
                        order.Add(mats[s]);
                    }

                    list.Add(new CombineInstance { mesh = filter.sharedMesh, subMeshIndex = s, transform = matrix });
                }
            }

            var perMaterial = new List<CombineInstance>();
            foreach (Material material in order)
            {
                var merged = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                merged.CombineMeshes(byMaterial[material].ToArray(), true, true);
                perMaterial.Add(new CombineInstance { mesh = merged, transform = Matrix4x4.identity });
            }

            var result = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            result.CombineMeshes(perMaterial.ToArray(), false, false);
            if (result.vertexCount < 65000)
            {
                // Rebuilding the index buffer in 16 bit halves its size (read the indices first: changing the
                // format drops the current index buffer).
                var tris = new int[result.subMeshCount][];
                for (int i = 0; i < tris.Length; i++)
                {
                    tris[i] = result.GetTriangles(i);
                }

                result.indexFormat = UnityEngine.Rendering.IndexFormat.UInt16;
                result.subMeshCount = tris.Length;
                for (int i = 0; i < tris.Length; i++)
                {
                    result.SetTriangles(tris[i], i);
                }
            }

            result.RecalculateBounds();
            foreach (CombineInstance ci in perMaterial)
            {
                Object.DestroyImmediate(ci.mesh);
            }

            materials = order.ToArray();
            return result;
        }

        private static readonly Dictionary<Mesh, Mesh> _persisted = new Dictionary<Mesh, Mesh>();
        private static Dictionary<string, Mesh> _storedByName;

        /// <summary>Mesh asset the current build persists into (the outpost kit uses its own, so its stale-mesh
        /// cleanup never touches the headquarters meshes).</summary>
        private static string _meshAssetPath = MeshAssetPath;

        private static string MeshAssetName => System.IO.Path.GetFileNameWithoutExtension(_meshAssetPath);

        private static Mesh Persist(Mesh mesh)
        {
            if (mesh == null || AssetDatabase.Contains(mesh))
            {
                return mesh;
            }

            if (_persisted.TryGetValue(mesh, out Mesh done))
            {
                return done;
            }

            if (_storedByName == null)
            {
                _storedByName = new Dictionary<string, Mesh>();
                if (AssetDatabase.LoadMainAssetAtPath(_meshAssetPath) == null)
                {
                    AssetDatabase.CreateAsset(new Mesh { name = MeshAssetName }, _meshAssetPath);
                }

                foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(_meshAssetPath))
                {
                    if (o is Mesh m && !_storedByName.ContainsKey(m.name))
                    {
                        _storedByName[m.name] = m;
                    }
                }
            }

            Mesh stored;
            if (_storedByName.TryGetValue(mesh.name, out stored))
            {
                CopyMesh(mesh, stored);
            }
            else
            {
                AssetDatabase.AddObjectToAsset(mesh, _meshAssetPath);
                stored = mesh;
                _storedByName[mesh.name] = stored;
            }

            _persisted[mesh] = stored;
            return stored;
        }

        /// <summary>Removes sub-meshes no longer produced by this run.</summary>
        private static void StoreMeshes(StringBuilder report)
        {
            int removed = 0, kept = 0;
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(_meshAssetPath))
            {
                if (!(o is Mesh m) || m.name == MeshAssetName)
                {
                    continue;
                }

                if (_meshes.ContainsKey(m.name))
                {
                    kept++;
                }
                else
                {
                    Object.DestroyImmediate(m, true);
                    removed++;
                }
            }

            AssetDatabase.SaveAssets();
            report.AppendLine($"  Meshes: {_meshAssetPath} ({kept} meshes, {removed} stale removed)");
        }

        private static void CopyMesh(Mesh source, Mesh target)
        {
            target.Clear();
            target.indexFormat = source.indexFormat;
            target.SetVertices(source.vertices);
            target.SetNormals(source.normals);
            target.SetUVs(0, source.uv);
            target.subMeshCount = source.subMeshCount;
            for (int i = 0; i < source.subMeshCount; i++)
            {
                target.SetTriangles(source.GetTriangles(i), i);
            }

            target.RecalculateBounds();
            EditorUtility.SetDirty(target);
        }

        // ------------------------------------------------------------------ theme variants

        private static void BuildThemeVariant(GameObject master, BaseTheme theme, StringBuilder report)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(master);
            try
            {
                foreach (Transform child in instance.transform)
                {
                    if (child.name.StartsWith(ThemeGroupPrefix))
                    {
                        child.gameObject.SetActive(child.name == ThemeGroupPrefix + theme);
                    }
                }

                Transform skirt = instance.transform.Find("Deck/" + SkirtName);
                if (skirt != null)
                {
                    var renderer = skirt.GetComponent<MeshRenderer>();
                    Material[] mats = renderer.sharedMaterials;
                    mats[0] = SkirtMaterials[(int)theme];
                    renderer.sharedMaterials = mats;
                }

                PrefabUtility.SaveAsPrefabAsset(instance, ThemePrefabPath(theme));
                report.AppendLine($"  Variant {theme}: {ThemePrefabPath(theme)}");
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }
    }
}
