using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using AlienDefense.EditorTools.TowerModels;
using AlienDefense.Player;
using AlienDefense.Player.Cockpit;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace AlienDefense.EditorTools.UfoCockpit
{
    /// <summary>AlienDefense/Setup/50. Build UFO Cockpit + AlienDrive Pilot. Builds the shared cockpit assembly
    /// (PF_UFO_Cockpit: glass canopy, interior, the supplied AlienDrive pilot with Piloting / Pilot Flips Switches,
    /// engine glow) and mounts it on the UFO model root of UFO_Player (all levels and event modes use that prefab) and of
    /// UFO_ProfilePreview (Player Profile / Inventory showcase). The supplied FBX / texture files are never modified - only
    /// their import settings (clip names + loop, normal-map type, Android size). Idempotent.
    ///
    /// Units: the UFO model root ("ufo", ufo.fbx) - hull radius 0.34, collar lip y -0.112 (r 0.08-0.14), cockpit well
    /// floor y -0.16 (r &lt; 0.08). The interior is authored in pilot units (Mixamo metres: soles y -0.10, hips 0.23, head
    /// top 0.82, facing +Z) under a node scaled by PilotScale.</summary>
    public static class UfoCockpitBuilder
    {
        private const string DriveDir = "Assets/_Game/Models/Alien/AlienDrive/";
        private const string PilotingFbx = DriveDir + "Piloting.fbx";
        private const string FlipsFbx = DriveDir + "Pilot Flips Switches.fbx";
        private const string TexDir = DriveDir + "tripo_convert_22746f88-f2e1-4ece-97d4-4562f64b60a9.fbm/";
        private const string BaseColorPath = TexDir + "tripo_node_18e0bf3a-080a-427e-8c2e-c92a0796288c_BaseColor.png";
        private const string NormalPath = TexDir + "tripo_node_18e0bf3a-080a-427e-8c2e-c92a0796288c_Normal_Bake.png";
        private const string MetallicPath = TexDir + "0d7fdee4-7041-4c96-a52d-43a7b5061d26_metallic.png";
        private const string RoughnessPath = TexDir + "0d7fdee4-7041-4c96-a52d-43a7b5061d26_roughness.png";

        public const string ArtDir = "Assets/_Game/Art/UFO/Cockpit";
        private const string MeshDir = ArtDir + "/Meshes";
        private const string MatDir = ArtDir + "/Materials";
        private const string ControllerPath = ArtDir + "/AC_AlienDrive_Pilot.controller";
        public const string PrefabDir = "Assets/_Game/Prefabs/Player/Cockpit";
        public const string PilotPrefabPath = PrefabDir + "/PF_AlienDrive_Pilot.prefab";
        public const string CockpitPrefabPath = PrefabDir + "/PF_UFO_Cockpit.prefab";
        public const string PlayerPrefabPath = "Assets/_Game/Prefabs/Player/UFO_Player.prefab";
        public const string ProfilePrefabPath = "Assets/_Game/Prefabs/UI/Profile/UFO_ProfilePreview.prefab";
        public const string CockpitName = "UFO_Cockpit";

        /// <summary>Pilot metres -> UFO model units: seated height 0.92 m -> ~0.16 (head under the 0.165-high canopy).</summary>
        public const float PilotScale = 0.17f;
        public static readonly Vector3 InteriorOffset = new Vector3(0f, -0.16f + FloorRaise + 0.10f * PilotScale, -0.009f); // soles on the raised cockpit deck
        public const float CanopyRadius = 0.14f, CanopyHeight = 0.165f, CanopyBase = -0.128f;
        /// <summary>The cockpit deck sits above the well floor so the pilot reads over the collar from gameplay pitch.</summary>
        public const float FloorRaise = 0.016f;
        public const int FullTriangles = 15000, LiteTriangles = 3800;

        private static Material _glass, _metal, _dark, _seat, _trim, _screen, _btnGreen, _btnOrange, _btnRed, _engine, _holo, _pilotMat;
        private static readonly List<string> Report = new List<string>();

        [MenuItem("AlienDefense/Setup/50. Build UFO Cockpit + AlienDrive Pilot (gameplay + profile)")]
        private static void Menu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[UfoCockpit] exit Play mode first"); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Debug.Log(Build());
        }

        public static string Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "ABORT: exit Play mode first";
            Report.Clear();
            Directory.CreateDirectory(MeshDir);
            Directory.CreateDirectory(MatDir);
            Directory.CreateDirectory(PrefabDir);
            ConfigureImports();
            BuildMaterials();
            (Mesh full, Mesh lite) = BuildPilotMeshes();
            AnimatorController controller = BuildController();
            GameObject pilotPrefab = BuildPilotPrefab(full, controller);
            BuildCockpitPrefab(pilotPrefab, full, lite);
            Report.Add(MountOnPlayer());
            Report.Add(MountOnProfile());
            AssetDatabase.SaveAssets();
            return "[UfoCockpit]\n  " + string.Join("\n  ", Report);
        }

        // ================================================================== 1. imports (settings only, files untouched)

        private static void ConfigureImports()
        {
            ConfigureClip(PilotingFbx, "Piloting", true);
            ConfigureClip(FlipsFbx, "PilotFlipsSwitches", false);
            var normal = (TextureImporter)AssetImporter.GetAtPath(NormalPath);
            if (normal.textureType != TextureImporterType.NormalMap)
            {
                normal.textureType = TextureImporterType.NormalMap;
                normal.SaveAndReimport();
            }

            foreach (string p in new[] { BaseColorPath, NormalPath })
            {
                var imp = (TextureImporter)AssetImporter.GetAtPath(p);
                TextureImporterPlatformSettings android = imp.GetPlatformTextureSettings("Android");
                if (android.overridden && android.maxTextureSize == 1024 && android.format == TextureImporterFormat.ASTC_6x6) continue;
                android.overridden = true;
                android.maxTextureSize = 1024; // the pilot is small on screen; 2048 only in the Editor
                android.format = TextureImporterFormat.ASTC_6x6;
                imp.SetPlatformTextureSettings(android);
                imp.SaveAndReimport();
            }

            Report.Add("imports: clips 'Piloting' (loop) + 'PilotFlipsSwitches' (one shot), Generic rig kept (Mixamo, 40 bones), normal map type, Android 1024");
        }

        private static void ConfigureClip(string fbx, string name, bool loop)
        {
            var imp = (ModelImporter)AssetImporter.GetAtPath(fbx);
            ModelImporterClipAnimation[] clips = imp.clipAnimations.Length > 0 ? imp.clipAnimations : imp.defaultClipAnimations;
            if (clips.Length == 0) return;
            ModelImporterClipAnimation c = clips[0];
            if (c.name == name && c.loopTime == loop && imp.clipAnimations.Length > 0) return;
            c.name = name;
            c.loopTime = loop;
            c.loopPose = false;
            imp.clipAnimations = new[] { c };
            imp.SaveAndReimport();
        }

        private static AnimationClip Clip(string fbx, string name) =>
            AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().FirstOrDefault(c => c.name == name);

        // ================================================================== 2. materials

        private static void BuildMaterials()
        {
            _glass = Mat("M_UFO_CockpitGlass", Shader.Find("AlienDefense/UFO Cockpit Glass"), m =>
            {
                m.SetFloat("_HighlightStrength", 0.5f);
                m.SetFloat("_SpecStrength", 0.4f);
                m.SetFloat("_ReflectStrength", 0.38f);
                m.renderQueue = (int)RenderQueue.Transparent + 10;
            });
            _metal = Lit("M_UFO_Cockpit_Metal", new Color(0.62f, 0.66f, 0.72f), 0.75f, 0.62f);
            _dark = Lit("M_UFO_Cockpit_Dark", new Color(0.15f, 0.17f, 0.22f), 0.55f, 0.55f);
            _seat = Lit("M_UFO_Cockpit_Seat", new Color(0.2f, 0.17f, 0.4f), 0.1f, 0.42f);
            _trim = Energy("M_UFO_Cockpit_Trim", new Color(0.3f, 1.6f, 0.75f), 0f, 0f, null, false);
            _screen = Energy("M_UFO_Cockpit_Screen", new Color(0.55f, 1.35f, 1.1f), 0.08f, 3f, ScreenTexture(), false, new Vector4(0f, 0.18f, 0f, 0f), 46f);
            _btnGreen = Energy("M_UFO_Cockpit_ButtonGreen", new Color(0.3f, 1.8f, 0.6f), 0.35f, 1.3f, null, false);
            _btnOrange = Energy("M_UFO_Cockpit_ButtonOrange", new Color(1.8f, 0.9f, 0.25f), 0.45f, 0.8f, null, false);
            _btnRed = Energy("M_UFO_Cockpit_ButtonRed", new Color(1.6f, 0.25f, 0.2f), 0.5f, 0.55f, null, false);
            _engine = Energy("M_UFO_EngineGlow", new Color(0.25f, 1.3f, 0.6f), 0.4f, 0.7f, null, true);
            _holo = Energy("M_UFO_Cockpit_Holo", new Color(0.35f, 1.4f, 1.0f), 0.3f, 1.1f, null, true);
            _pilotMat = PilotMaterial();
            Report.Add("materials: glass (custom URP shader), metal / dark / seat (URP Lit), screens + buttons + trims + engine (BaseHQ Energy, base-damage flicker off), pilot (Tripo BaseColor + Normal + metal/smoothness)");
        }

        private static Material Mat(string name, Shader shader, System.Action<Material> setup)
        {
            string path = MatDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool created = m == null;
            if (created) m = new Material(shader);
            else m.shader = shader;
            setup?.Invoke(m);
            if (created) AssetDatabase.CreateAsset(m, path);
            else EditorUtility.SetDirty(m);
            return m;
        }

        private static Material Lit(string name, Color color, float metallic, float smoothness) =>
            Mat(name, Shader.Find("Universal Render Pipeline/Lit"), m =>
            {
                m.SetColor("_BaseColor", color);
                m.SetFloat("_Metallic", metallic);
                m.SetFloat("_Smoothness", smoothness);
                m.enableInstancing = true;
            });

        private static Material Energy(string name, Color color, float pulse, float pulseSpeed, Texture2D tex, bool additive, Vector4 scroll = default, float scanlines = 0f) =>
            Mat(name, Shader.Find("AlienDefense/BaseHQ Energy"), m =>
            {
                m.SetColor("_Color", color);
                m.SetTexture("_MainTex", tex);
                m.SetFloat("_PulseAmount", pulse);
                m.SetFloat("_PulseSpeed", pulseSpeed);
                m.SetVector("_Scroll", scroll);
                m.SetFloat("_Scanlines", scanlines);
                m.SetFloat("_AlertResponse", 0f);
                m.SetFloat("_DamageResponse", 0f); // the base damage flicker is for the HQ, not the UFO
                m.SetFloat("_SrcBlend", (float)BlendMode.One);
                m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.Zero);
                m.SetFloat("_ZWrite", additive ? 0f : 1f);
                m.renderQueue = additive ? (int)RenderQueue.Transparent : (int)RenderQueue.Geometry;
                m.enableInstancing = true;
            });

        /// <summary>Abstract animated sci-fi UI (bars, waveform, radar ring) - no readable fake numbers.</summary>
        private static Texture2D ScreenTexture()
        {
            string path = ArtDir + "/T_UFO_CockpitScreen.png";
            if (File.Exists(path)) return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            const int w = 128, h = 128;
            var px = new Color[w * h];
            var rnd = new System.Random(77);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = x / (float)w, v = y / (float)h;
                float c = 0.12f;
                if (u < 0.45f && Mathf.Repeat(v * 8f, 1f) < 0.42f) c = Mathf.Repeat(v * 8f, 1f) < 0.42f && u < 0.1f + 0.35f * Mathf.Abs(Mathf.Sin(Mathf.Floor(v * 8f) * 1.7f)) ? 0.85f : 0.12f;
                float wave = 0.25f + 0.08f * Mathf.Sin(u * 30f) * Mathf.Sin(u * 7f + v);
                if (u > 0.5f && Mathf.Abs(v - wave) < 0.012f) c = 1f;
                float dx = u - 0.75f, dy = v - 0.7f, r = Mathf.Sqrt(dx * dx + dy * dy);
                if (u > 0.5f && (Mathf.Abs(r - 0.18f) < 0.008f || Mathf.Abs(r - 0.1f) < 0.006f || (r < 0.18f && Mathf.Abs(dx) < 0.004f))) c = 0.9f;
                if (Mathf.Abs(u - 0.48f) < 0.004f) c = 0.6f;
                px[x + y * w] = new Color(c, c, c, 1f);
            }

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.mipmapEnabled = true;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>The supplied character's own textures (the FBX's imported material has none, hence the grey preview).</summary>
        private static Material PilotMaterial()
        {
            Texture2D metalSmooth = MetalSmoothTexture();
            return Mat("M_AlienDrive_Pilot", Shader.Find("Universal Render Pipeline/Lit"), m =>
            {
                m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(BaseColorPath));
                m.SetColor("_BaseColor", Color.white);
                m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(NormalPath));
                m.SetFloat("_BumpScale", 1f);
                m.EnableKeyword("_NORMALMAP");
                if (metalSmooth != null)
                {
                    m.SetTexture("_MetallicGlossMap", metalSmooth);
                    m.EnableKeyword("_METALLICSPECGLOSSMAP");
                    m.SetFloat("_Smoothness", 0.85f);
                    m.SetFloat("_SmoothnessTextureChannel", 0f);
                }

                m.enableInstancing = true;
            });
        }

        /// <summary>URP Lit wants metallic in R and smoothness in A: combine the Tripo metallic + roughness maps (1024).</summary>
        private static Texture2D MetalSmoothTexture()
        {
            string path = ArtDir + "/T_AlienDrive_MetalSmooth.png";
            if (File.Exists(path)) return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            var metal = new Texture2D(2, 2);
            var rough = new Texture2D(2, 2);
            if (!metal.LoadImage(File.ReadAllBytes(MetallicPath)) || !rough.LoadImage(File.ReadAllBytes(RoughnessPath))) return null;
            const int n = 1024;
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n, v = (y + 0.5f) / n;
                float m = metal.GetPixelBilinear(u, v).r;
                float r = rough.GetPixelBilinear(u, v).r;
                px[x + y * n] = new Color(m, m, m, 1f - r);
            }

            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(metal);
            Object.DestroyImmediate(rough);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.sRGBTexture = false;
            imp.alphaIsTransparency = false;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ================================================================== 3. optimised pilot meshes (copies)

        private static (Mesh full, Mesh lite) BuildPilotMeshes()
        {
            var smr = AssetDatabase.LoadAssetAtPath<GameObject>(PilotingFbx).GetComponentInChildren<SkinnedMeshRenderer>(true);
            Mesh source = smr.sharedMesh;
            Mesh copy = Object.Instantiate(source);
            try
            {
                MeshLodUtility.GenerateMeshLods(copy, default(MeshLodUtility.LodGenerationFlags), 8);
                int[] full = PickLod(copy, FullTriangles);
                int[] lite = PickLod(copy, LiteTriangles);
                Mesh fm = Compact(source, full, "AlienDrive_Pilot_Full");
                Mesh lm = Compact(source, lite, "AlienDrive_Pilot_Lite");
                Report.Add("pilot meshes (MeshLodUtility on a copy, weights kept): " + source.triangles.Length / 3 + " -> Full " + full.Length / 3 + " (showcase) / Lite " + lite.Length / 3 + " (gameplay) tris");
                return (fm, lm);
            }
            finally
            {
                Object.DestroyImmediate(copy);
            }
        }

        private static int[] PickLod(Mesh lods, int maxTriangles)
        {
            int best = 0;
            for (int l = 0; l < lods.lodCount; l++)
            {
                best = l;
                if (lods.GetLod(0, l).indexCount / 3 <= maxTriangles) break;
            }

            var range = lods.GetLod(0, best);
            var tris = new int[range.indexCount];
            using (Mesh.MeshDataArray data = Mesh.AcquireReadOnlyMeshData(lods))
            {
                Mesh.MeshData md = data[0];
                if (md.indexFormat == IndexFormat.UInt16)
                {
                    var ib = md.GetIndexData<ushort>();
                    for (int i = 0; i < tris.Length; i++) tris[i] = ib[(int)range.indexStart + i];
                }
                else
                {
                    var ib = md.GetIndexData<uint>();
                    for (int i = 0; i < tris.Length; i++) tris[i] = (int)ib[(int)range.indexStart + i];
                }
            }

            return tris;
        }

        private static Mesh Compact(Mesh source, int[] tris, string name)
        {
            Vector3[] v = source.vertices;
            Vector3[] n = source.normals;
            Vector4[] t = source.tangents;
            Vector2[] uv = source.uv;
            BoneWeight[] w = source.boneWeights;
            var remap = new Dictionary<int, int>();
            var nv = new List<Vector3>(); var nn = new List<Vector3>(); var nt = new List<Vector4>(); var nu = new List<Vector2>(); var nw = new List<BoneWeight>();
            var nt2 = new int[tris.Length];
            for (int i = 0; i < tris.Length; i++)
            {
                int o = tris[i];
                if (!remap.TryGetValue(o, out int k))
                {
                    k = nv.Count;
                    remap[o] = k;
                    nv.Add(v[o]);
                    if (n.Length > 0) nn.Add(n[o]);
                    if (t.Length > 0) nt.Add(t[o]);
                    if (uv.Length > 0) nu.Add(uv[o]);
                    if (w.Length > 0) nw.Add(w[o]);
                }

                nt2[i] = k;
            }

            string path = MeshDir + "/" + name + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool created = mesh == null;
            if (created) mesh = new Mesh();
            mesh.Clear();
            mesh.name = name;
            mesh.SetVertices(nv);
            if (nn.Count > 0) mesh.SetNormals(nn);
            if (nt.Count > 0) mesh.SetTangents(nt);
            if (nu.Count > 0) mesh.SetUVs(0, nu);
            mesh.SetTriangles(nt2, 0);
            mesh.boneWeights = nw.ToArray();
            mesh.bindposes = source.bindposes;
            mesh.RecalculateBounds();
            if (created) AssetDatabase.CreateAsset(mesh, path);
            else EditorUtility.SetDirty(mesh);
            return mesh;
        }

        // ================================================================== 4. animator

        private static AnimatorController BuildController()
        {
            AnimationClip piloting = Clip(PilotingFbx, "Piloting");
            AnimationClip flips = Clip(FlipsFbx, "PilotFlipsSwitches");
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (ctrl == null) ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            foreach (AnimatorControllerParameter p in ctrl.parameters.ToArray()) ctrl.RemoveParameter(p);
            ctrl.AddParameter("FlipSwitches", AnimatorControllerParameterType.Trigger);
            AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
            foreach (ChildAnimatorState s in sm.states.ToArray()) sm.RemoveState(s.state);
            AnimatorState pil = sm.AddState("Piloting", new Vector3(300f, 100f, 0f));
            pil.motion = piloting;
            AnimatorState flip = sm.AddState("PilotFlipsSwitches", new Vector3(300f, 220f, 0f));
            flip.motion = flips;
            sm.defaultState = pil;
            AnimatorStateTransition toFlip = pil.AddTransition(flip);
            toFlip.AddCondition(AnimatorConditionMode.If, 0f, "FlipSwitches");
            toFlip.hasExitTime = false;
            toFlip.hasFixedDuration = true;
            toFlip.duration = 0.2f;
            toFlip.interruptionSource = TransitionInterruptionSource.None;
            AnimatorStateTransition back = flip.AddTransition(pil);
            back.hasExitTime = true;
            back.exitTime = 0.94f; // the clip ends on the piloting pose (measured): short blend back
            back.hasFixedDuration = true;
            back.duration = 0.22f;
            EditorUtility.SetDirty(ctrl);
            Report.Add("animator " + ControllerPath + ": Piloting (default, " + (piloting ? piloting.length.ToString("F1") : "?") + " s loop) -> PilotFlipsSwitches (" + (flips ? flips.length.ToString("F1") : "?") + " s) on FlipSwitches, back by exit time 0.94 / 0.22 s");
            return ctrl;
        }

        // ================================================================== 5. pilot prefab (variant of the supplied rigged FBX)

        private static GameObject BuildPilotPrefab(Mesh full, AnimatorController controller)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(PilotingFbx);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
            try
            {
                go.name = "AlienDrive";
                var smr = go.GetComponentInChildren<SkinnedMeshRenderer>(true);
                smr.sharedMesh = full;
                smr.sharedMaterial = _pilotMat;
                smr.shadowCastingMode = ShadowCastingMode.Off; // tiny pilot under glass: no shadow pass
                smr.receiveShadows = true;
                smr.updateWhenOffscreen = false;
                var animator = go.GetComponent<Animator>();
                if (animator == null) animator = go.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                return PrefabUtility.SaveAsPrefabAsset(go, PilotPrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        // ================================================================== 6. cockpit prefab

        private static GameObject Part(Transform parent, string name, ProcMesh pm, Vector3 pos, Vector3 euler)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            if (pm != null && pm.TriangleCount > 0)
            {
                Mesh mesh = SaveMesh(pm.ToMesh("UFOCockpit_" + name), "UFOCockpit_" + name);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterials = pm.Materials;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }

            return go;
        }

        private static Mesh SaveMesh(Mesh fresh, string name)
        {
            string path = MeshDir + "/" + name + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                AssetDatabase.CreateAsset(fresh, path);
                return fresh;
            }

            mesh.Clear(); // rewrite in place through the Mesh API (keeps the reference, no stale sub-mesh layout)
            mesh.SetVertices(fresh.vertices);
            mesh.SetNormals(fresh.normals);
            mesh.SetUVs(0, fresh.uv);
            mesh.subMeshCount = fresh.subMeshCount;
            for (int i = 0; i < fresh.subMeshCount; i++) mesh.SetTriangles(fresh.GetTriangles(i), i);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            Object.DestroyImmediate(fresh);
            return mesh;
        }

        private static ProcMesh P() => new ProcMesh();

        private static void BuildCockpitPrefab(GameObject pilotPrefab, Mesh full, Mesh lite)
        {
            var root = new GameObject(CockpitName);
            try
            {
                var fullOnly = new List<GameObject>();

                // ---- canopy (UFO model units): half-ellipsoid on the collar + metal mounting ring + green light strip
                var canopy = new GameObject("Canopy").transform;
                canopy.SetParent(root.transform, false);
                ProcMesh glass = P();
                var profile = new List<Vector2>();
                for (int i = 0; i <= 14; i++)
                {
                    float a = i / 14f * Mathf.PI * 0.5f;
                    profile.Add(new Vector2(Mathf.Max(0.0005f, Mathf.Cos(a) * CanopyRadius), CanopyBase + Mathf.Sin(a) * CanopyHeight));
                }

                glass.Lathe(_glass, profile.ToArray(), 36);
                Part(canopy, "CockpitGlass", glass, Vector3.zero, Vector3.zero);
                ProcMesh ring = P();
                using (ring.At(new Vector3(0f, CanopyBase + 0.001f, 0f))) ring.Torus(_metal, CanopyRadius + 0.002f, 0.009f, 36, 6);
                Part(canopy, "CanopyMount", ring, Vector3.zero, Vector3.zero);
                ProcMesh strip = P();
                using (strip.At(new Vector3(0f, CanopyBase + 0.009f, 0f))) strip.Torus(_trim, CanopyRadius + 0.004f, 0.0028f, 36, 4);
                Part(canopy, "CanopyLightStrip", strip, Vector3.zero, Vector3.zero);

                // ---- engine glow under the hull (pulsing green ring, additive)
                ProcMesh engine = P();
                using (engine.At(new Vector3(0f, -0.281f, 0f))) engine.Torus(_engine, 0.205f, 0.0055f, 40, 4); // just under the flat underside steps (measured: -0.274 at r 0.18-0.22, -0.261 at r 0.24-0.28)
                using (engine.At(new Vector3(0f, -0.2665f, 0f))) engine.Torus(_engine, 0.265f, 0.0038f, 48, 4);
                Part(root.transform, "EngineGlow", engine, Vector3.zero, Vector3.zero);

                // ---- interior in pilot units
                var interior = new GameObject("Interior").transform;
                interior.SetParent(root.transform, false);
                interior.localPosition = InteriorOffset;
                interior.localScale = Vector3.one * PilotScale;

                ProcMesh floor = P();
                using (floor.At(new Vector3(0f, -0.1f - (FloorRaise + 0.004f) / PilotScale, 0f))) floor.Cylinder(_dark, 0.46f, 0.46f, (FloorRaise + 0.004f) / PilotScale, 32); // deck down to the well floor
                using (floor.At(new Vector3(0f, -0.097f, 0f))) floor.Torus(_trim, 0.43f, 0.012f, 32, 4);
                Part(interior, "CockpitFloor", floor, Vector3.zero, Vector3.zero);

                // seat (+ left throttle lever, where the left hand rests)
                ProcMesh seat = P();
                using (seat.At(new Vector3(0f, -0.1f, -0.06f))) seat.Cylinder(_metal, 0.08f, 0.06f, 0.15f, 16);
                using (seat.At(new Vector3(0f, 0.09f, -0.05f))) seat.BevelBox(_seat, new Vector3(0.4f, 0.07f, 0.34f), 0.025f);
                using (seat.At(new Vector3(0f, 0.37f, -0.29f), new Vector3(-10f, 0f, 0f))) seat.BevelBox(_seat, new Vector3(0.42f, 0.5f, 0.07f), 0.03f);
                using (seat.At(new Vector3(0f, 0.37f, -0.33f), new Vector3(-10f, 0f, 0f))) seat.BevelBox(_metal, new Vector3(0.36f, 0.42f, 0.02f), 0.008f);
                using (seat.At(new Vector3(0f, 0.12f, -0.05f))) seat.Box(_trim, new Vector3(0.36f, 0.006f, 0.008f));
                foreach (float sx in new[] { -1f, 1f })
                {
                    using (seat.At(new Vector3(sx * 0.235f, 0.2f, -0.04f))) seat.BevelBox(_metal, new Vector3(0.06f, 0.045f, 0.3f), 0.012f);
                    using (seat.At(new Vector3(sx * 0.235f, 0.13f, -0.1f))) seat.Box(_dark, new Vector3(0.03f, 0.1f, 0.03f));
                }

                using (seat.At(new Vector3(-0.2f, 0.2f, 0.05f))) seat.BevelBox(_dark, new Vector3(0.07f, 0.05f, 0.08f), 0.01f);
                seat.Tube(_metal, new[] { new Vector3(-0.19f, 0.22f, 0.05f), new Vector3(-0.16f, 0.25f, 0.02f) }, 0.012f, 6);
                using (seat.At(new Vector3(-0.155f, 0.255f, 0.015f))) seat.Sphere(_btnOrange, 0.022f, 10, 8);
                GameObject seatGo = Part(interior, "DefaultSeat", seat, Vector3.zero, Vector3.zero);

                // control stick from the dashboard to the right hand (Piloting grip ~ (0.03, 0.27, 0.09))
                ProcMesh stick = P();
                stick.Tube(_metal, new[] { new Vector3(0.03f, 0.15f, 0.37f), new Vector3(0.03f, 0.2f, 0.24f), new Vector3(0.035f, 0.245f, 0.12f) }, 0.016f, 8);
                using (stick.At(new Vector3(0.035f, 0.255f, 0.105f), new Vector3(-30f, 0f, 0f))) stick.Cylinder(_dark, 0.03f, 0.027f, 0.06f, 12);
                using (stick.At(new Vector3(0.035f, 0.305f, 0.13f))) stick.Sphere(_btnRed, 0.014f, 8, 6);
                GameObject stickGo = Part(interior, "DefaultStick", stick, Vector3.zero, Vector3.zero);

                // curved dashboard in front of the pilot (beyond the toes, z ~0.36) with animated screens + top light strip
                ProcMesh dash = P();
                ProcMesh screens = P();
                ProcMesh dashButtons = P();
                for (int i = -2; i <= 2; i++)
                {
                    float a = i * 26f;
                    Quaternion q = Quaternion.Euler(0f, a, 0f);
                    Vector3 c = q * new Vector3(0f, 0f, 0.43f);
                    using (dash.At(c + new Vector3(0f, -0.03f, 0f), new Vector3(0f, a, 0f))) dash.BevelBox(_dark, new Vector3(0.22f, 0.2f, 0.1f), 0.02f);
                    using (dash.At(c + new Vector3(0f, 0.15f, 0f) + q * new Vector3(0f, 0f, -0.01f), new Vector3(-48f, a, 0f))) dash.BevelBox(_metal, new Vector3(0.22f, 0.16f, 0.03f), 0.01f);
                    using (dash.At(c + new Vector3(0f, 0.2f, 0f) + q * new Vector3(0f, 0f, 0.05f), new Vector3(0f, a, 0f))) dash.Box(_trim, new Vector3(0.2f, 0.008f, 0.008f));
                    using (screens.At(c + new Vector3(0f, 0.155f, 0f) + q * new Vector3(0f, 0f, -0.027f), new Vector3(-48f, a, 0f))) screens.Box(_screen, new Vector3(0.17f, 0.12f, 0.004f));
                    for (int b = 0; b < 3; b++)
                    {
                        Material bm = b == 0 ? _btnGreen : b == 1 ? _btnOrange : _btnGreen;
                        using (dashButtons.At(c + new Vector3(-0.06f + b * 0.06f, 0.03f, 0f) + q * new Vector3(0f, 0f, -0.052f), new Vector3(0f, a, 0f))) dashButtons.Sphere(bm, 0.012f, 8, 6);
                    }
                }

                Part(interior, "Dashboard", dash, Vector3.zero, Vector3.zero);
                Part(interior, "DashboardScreens", screens, Vector3.zero, Vector3.zero);
                fullOnly.Add(Part(interior, "DashboardButtons", dashButtons, Vector3.zero, Vector3.zero));

                // right switch panel (Pilot Flips Switches reaches ~ (0.21, 0.28, 0.12)) with 3 levers + status lights
                var panelRoot = new GameObject("SwitchPanel").transform;
                panelRoot.SetParent(interior, false);
                panelRoot.localPosition = new Vector3(0.3f, 0.24f, 0.13f);
                panelRoot.localEulerAngles = new Vector3(0f, -68f, 0f); // faces the pilot
                ProcMesh panel = P();
                using (panel.At(new Vector3(0f, -0.1f, 0.02f))) panel.BevelBox(_dark, new Vector3(0.24f, 0.2f, 0.07f), 0.015f);
                using (panel.At(new Vector3(0f, 0.02f, 0f), new Vector3(-25f, 0f, 0f))) panel.BevelBox(_metal, new Vector3(0.24f, 0.12f, 0.035f), 0.01f);
                using (panel.At(new Vector3(0f, 0.085f, 0.0f))) panel.Box(_trim, new Vector3(0.22f, 0.006f, 0.006f));
                Part(panelRoot, "PanelBody", panel, Vector3.zero, Vector3.zero);
                var levers = new Transform[3];
                var lights = new GameObject[3];
                for (int i = 0; i < 3; i++)
                {
                    float x = -0.07f + i * 0.07f;
                    ProcMesh lever = P();
                    lever.Tube(_metal, new[] { Vector3.zero, new Vector3(0f, 0.05f, 0f) }, 0.007f, 6);
                    using (lever.At(new Vector3(0f, 0.055f, 0f))) lever.Sphere(i == 1 ? _btnRed : _btnOrange, 0.013f, 8, 6);
                    levers[i] = Part(panelRoot, "SwitchLever_" + i, lever, new Vector3(x, 0.035f, -0.025f), new Vector3(-32f, 0f, 0f)).transform;
                    ProcMesh light = P();
                    light.Sphere(_btnGreen, 0.014f, 8, 6);
                    lights[i] = Part(panelRoot, "SwitchLight_" + i, light, new Vector3(x, -0.03f, -0.035f), Vector3.zero);
                    lights[i].SetActive(false);
                }

                // left side console + holographic indicator (showcase detail)
                ProcMesh side = P();
                using (side.At(new Vector3(-0.33f, 0.12f, 0.12f), new Vector3(0f, 60f, 0f))) side.BevelBox(_dark, new Vector3(0.18f, 0.16f, 0.12f), 0.015f);
                for (int i = 0; i < 6; i++)
                {
                    Material bm = i % 3 == 0 ? _btnRed : i % 3 == 1 ? _btnGreen : _btnOrange;
                    Vector3 p = Quaternion.Euler(0f, 60f, 0f) * new Vector3(-0.05f + (i % 3) * 0.05f, 0f, 0f);
                    using (side.At(new Vector3(-0.33f, 0.205f, 0.12f) + p + new Vector3(0f, 0f, (i / 3) * 0.035f - 0.02f))) side.Sphere(bm, 0.011f, 8, 6);
                }

                fullOnly.Add(Part(interior, "SideConsole", side, Vector3.zero, Vector3.zero));
                ProcMesh holo = P();
                using (holo.At(new Vector3(0f, 0.3f, 0.44f))) holo.Cylinder(_holo, 0.05f, 0.075f, 0.002f, 24);
                using (holo.At(new Vector3(0f, 0.32f, 0.44f))) holo.Torus(_holo, 0.06f, 0.004f, 24, 4);
                fullOnly.Add(Part(interior, "HoloIndicator", holo, Vector3.zero, Vector3.zero));

                // pilot
                var anchor = new GameObject("PilotSeatAnchor").transform;
                anchor.SetParent(interior, false);
                var pilot = (GameObject)PrefabUtility.InstantiatePrefab(pilotPrefab, anchor);
                pilot.transform.localPosition = Vector3.zero;
                pilot.transform.localRotation = Quaternion.identity;
                pilot.transform.localScale = Vector3.one;
                var pilotController = root.AddComponent<UfoPilotAnimationController>();
                pilotController.EditorSetup(pilot.GetComponent<Animator>(), levers, lights, UfoPilotAnimationController.Context.Gameplay);
                var visual = root.AddComponent<UfoCockpitVisual>();
                visual.EditorSetup(UfoCockpitVisual.Detail.Lite, pilot.GetComponentInChildren<SkinnedMeshRenderer>(true), full, lite, fullOnly.ToArray(), seatGo, stickGo, pilotController);
                foreach (Collider c in root.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                PrefabUtility.SaveAsPrefabAsset(root, CockpitPrefabPath);
                int tris = root.GetComponentsInChildren<MeshFilter>(true).Sum(f => f.sharedMesh != null ? f.sharedMesh.triangles.Length / 3 : 0);
                Report.Add("cockpit prefab " + CockpitPrefabPath + ": canopy (lathe dome r " + CanopyRadius + " h " + CanopyHeight + "), mount + light strip, engine glow, floor, seat + throttle, stick, 5-panel dashboard + screens, switch panel (3 levers + lights), side console, holo; " + tris + " static tris + pilot");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // ================================================================== 7. mounting

        private static string MountOnPlayer()
        {
            GameObject contents = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                Transform model = contents.transform.Find("ufo");
                if (model == null) return "UFO_Player: no 'ufo' model root - skipped";
                _hullCenter = MeasureHullCenter(model);
                Mount(model, UfoCockpitVisual.Detail.Lite, model.gameObject.layer);
                MoveCockpitSockets(model.Find("EquipmentSockets"));
                PrefabUtility.SaveAsPrefabAsset(contents, PlayerPrefabPath);
                return "UFO_Player: cockpit mounted on 'ufo' (Lite: gameplay pilot mesh, 2-bone skinning, scaled-time animation); seat / controls sockets moved clear of the pilot";
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static string MountOnProfile()
        {
            GameObject contents = PrefabUtility.LoadPrefabContents(ProfilePrefabPath);
            try
            {
                Mount(contents.transform, UfoCockpitVisual.Detail.Full, contents.layer);
                PrefabUtility.SaveAsPrefabAsset(contents, ProfilePrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }

            // the MainMenu instance owns its EquipmentSockets (scene addition): move them there too
            string note = "";
            Scene active = EditorSceneManager.GetActiveScene();
            const string menu = "Assets/_Game/Scenes/Menu/MainMenu.unity";
            Scene scene = SceneManager.GetSceneByPath(menu);
            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(menu, OpenSceneMode.Additive);
            foreach (GameObject r in scene.GetRootGameObjects())
            {
                foreach (Transform t in r.GetComponentsInChildren<Transform>(true).Where(t => t.name == "UFO_ProfilePreview" && PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)))
                {
                    MoveCockpitSockets(t.Find("EquipmentSockets"));
                    note = " (MainMenu sockets moved)";
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            if (opened && scene != active) EditorSceneManager.CloseScene(scene, true);
            return "UFO_ProfilePreview: cockpit mounted (Full: showcase pilot mesh, unscaled-time animation, every interior detail), layer " + LayerMask.LayerToName(16) + note;
        }

        private static void Mount(Transform modelRoot, UfoCockpitVisual.Detail detail, int layer)
        {
            Transform old = modelRoot.Find(CockpitName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CockpitPrefabPath);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, modelRoot);
            instance.name = CockpitName;
            instance.transform.localPosition = MeasureHullCenter(modelRoot); // concentric with the collar
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one;
            foreach (Transform t in instance.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
            var visual = instance.GetComponent<UfoCockpitVisual>();
            var so = new SerializedObject(visual);
            so.FindProperty("_detail").enumValueIndex = (int)detail;
            so.ApplyModifiedPropertiesWithoutUndo();
            var pso = new SerializedObject(instance.GetComponent<UfoPilotAnimationController>());
            pso.FindProperty("_context").enumValueIndex = detail == UfoCockpitVisual.Detail.Full ? (int)UfoPilotAnimationController.Context.Profile : (int)UfoPilotAnimationController.Context.Gameplay;
            pso.ApplyModifiedPropertiesWithoutUndo();
            var smr = visual.PilotRenderer;
            var vso = new SerializedObject(visual);
            Mesh mesh = (detail == UfoCockpitVisual.Detail.Full ? vso.FindProperty("_pilotFullMesh") : vso.FindProperty("_pilotLiteMesh")).objectReferenceValue as Mesh;
            if (smr != null && mesh != null) smr.sharedMesh = mesh; // edit-time look matches the runtime detail
        }

        /// <summary>Equipped seat / controls parts sit where the pilot is: seat slightly back, controls in front of the toes.</summary>
        private static void MoveCockpitSockets(Transform sockets)
        {
            if (sockets == null) return;
            if (sockets.Find("SeatSocket") is Transform seat) seat.localPosition = _hullCenter + new Vector3(0f, -0.16f + FloorRaise, -0.03f);
            if (sockets.Find("ControlsSocket") is Transform controls) controls.localPosition = _hullCenter + new Vector3(0f, -0.16f + FloorRaise, 0.064f);
        }

        /// <summary>Horizontal centre of the supplied hull in model-root space. The hull mesh is not centred on its pivot
        /// (measured ~(0.013, -0.004)): the canopy must sit on the collar's centre, not on the pivot.</summary>
        private static Vector3 _hullCenter;

        public static Vector3 MeasureHullCenter(Transform modelRoot)
        {
            bool has = false;
            Bounds b = default;
            Matrix4x4 toRoot = modelRoot.worldToLocalMatrix;
            foreach (MeshFilter f in modelRoot.GetComponentsInChildren<MeshFilter>(true))
            {
                if (f.sharedMesh == null) continue;
                bool skip = false;
                for (Transform t = f.transform; t != null && t != modelRoot; t = t.parent)
                {
                    if (t.name == CockpitName || t.name == "EquipmentSockets" || t.name.StartsWith("Evolution")) { skip = true; break; }
                }

                if (skip) continue;
                Matrix4x4 m = toRoot * f.transform.localToWorldMatrix;
                foreach (Vector3 v in f.sharedMesh.vertices)
                {
                    Vector3 q = m.MultiplyPoint3x4(v);
                    if (!has) { b = new Bounds(q, Vector3.zero); has = true; }
                    else b.Encapsulate(q);
                }
            }

            return has ? new Vector3(b.center.x, 0f, b.center.z) : Vector3.zero;
        }
    }
}
