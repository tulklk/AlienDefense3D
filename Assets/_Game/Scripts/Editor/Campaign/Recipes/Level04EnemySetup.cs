using System.Collections.Generic;
using System.IO;
using System.Linq;
using AlienDefense.Enemies;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;
using UnityMeshSimplifier;

namespace AlienDefense.EditorTools.Campaign
{
    /// <summary>Level 04's seven enemy characters (Tripo models rigged in Mixamo, in Models/Zombie/Prefabs/Level4),
    /// built the same way as the Level 3 boss (Level03BossSetup): the Mixamo FBX (mesh + skeleton + one clip) becomes the
    /// model under a copy of an existing Enemy_* prefab, so every runtime component (health, movement, pooling, capture,
    /// status, boss behaviour) is the one the game already uses.
    ///
    /// Per character: its own URP material (BaseColor + Normal from the .fbm folder), the clip looped and turned
    /// in-place (hips forward drift removed - EnemyMovement moves the enemy), a one-state Animator Controller, a mobile
    /// low-poly copy of the 50k-triangle skin (UnityMeshSimplifier, bone weights kept, source FBX untouched), feet planted
    /// on the ground over the whole cycle, leg speed matched to the move speed (EnemyAnimatorSpeed), collider / target /
    /// health bar heights fitted to the new size, and an EnemyDefinition copied from the role's existing definition
    /// (same stats - no new balance numbers). The models only have a walk/run clip each: no idle, attack, hit or death
    /// clip exists for these rigs, so death stays the project's defeat VFX + pool release and hits use EnemyHitFlash.
    ///
    /// Called by Level04Recipe.ConfigureData on every Level 04 build, and from the menu. Safe to run again.</summary>
    public static class Level04EnemySetup
    {
        public sealed class Spec
        {
            public string Key;
            public string Folder;
            public string AnimFbx;
            public string TemplatePrefab;
            public string TemplateDefinition; // null = the definition already exists (the boss)
            public string DefinitionPath;
            public string Id;
            public string DisplayName;
            public float Height;
            public int Triangles;
            public int TextureSize;
            public float MoveSpeed;      // effective in-game speed, for the leg cycle
            public bool MiniBoss;
            public bool Boss;
            public string Role;
            public string Prefix = "L4";   // asset name prefix (Level03EnemySetup uses "L3")
            public float TemplateHeight;   // visual height the template's collider was made for; 0 = known templates
            public int MiniBossPoolMax = 3;
            public float MaxLegSpeed = 2f;  // cap on the leg-speed match (animator speed)
            public float[] ColorGrade;      // null = use the Tripo base colour as is (see GradedTexture)
            public float Smoothness = -1f;  // < 0 = keep the material's value
            public Color Tint = Color.white;     // multiplies the base colour (variants, e.g. Level 05 deep-sea tints)
            public Color Emission = Color.black; // black = no emission (bioluminescent variants glow)
            public bool SkipImportRemap;         // true = the FBX belongs to another level's character (no remap / reimport)
            public string BossBehavior;          // null = BossBehaviorDefinition_Level04

            public string Name => Prefix + "_" + Key;
            public string PrefabPath => "Assets/_Game/Prefabs/Enemies/Enemy_" + Name + ".prefab";
            public string AnimPath => Folder + "/" + AnimFbx;
        }

        private const string ModelRoot = "Assets/_Game/Models/Zombie/Prefabs/Level4/";
        private const string Enemies = "Assets/_Game/Prefabs/Enemies/";
        private const string Data = "Assets/_Game/Data/Enemies/";
        private const string LowPolyFolder = "Assets/_Game/Models/Zombie/LowPoly";
        private const string SourceMaterial = "Assets/_Game/Models/Zombie/Prefabs/BossLevel2/Materials/ZombieBossLevel2_Mat.mat";
        public const string BossBehaviorPath = Data + "BossBehaviorDefinition_Level04.asset";
        private const string SourceBossBehavior = Data + "BossBehaviorDefinition_Enemy_Boss.asset";

        // Mini boss speed multipliers live in Level04Recipe (MiniBossEntry); the leg cycle uses the same numbers.
        public const float MiniBoss1SpeedMultiplier = 0.8f;
        public const float MiniBoss2SpeedMultiplier = 0.55f;

        public static readonly Spec Grunt = new Spec
        {
            Key = "Grunt", Folder = ModelRoot + "1/4.1", AnimFbx = "Injured Walk.fbx", Role = "A Necro Grunt (Normal stats)",
            TemplatePrefab = Enemies + "Enemy_Normal.prefab", TemplateDefinition = Data + "EnemyDefinition_Enemy_Normal.asset",
            DefinitionPath = Data + "EnemyDefinition_Enemy_L4_Grunt.asset", Id = "enemy_l4_grunt", DisplayName = "Necro Grunt",
            Height = 1.85f, Triangles = 7000, TextureSize = 1024, MoveSpeed = 1.8f,
        };

        public static readonly Spec Runner = new Spec
        {
            Key = "Runner", Folder = ModelRoot + "5/4.5", AnimFbx = "Slow Run.fbx", Role = "B Necro Runner (Runner stats)",
            TemplatePrefab = Enemies + "Enemy_Runner.prefab", TemplateDefinition = Data + "EnemyDefinition_Enemy_Runner.asset",
            DefinitionPath = Data + "EnemyDefinition_Enemy_L4_Runner.asset", Id = "enemy_l4_runner", DisplayName = "Necro Runner",
            Height = 1.75f, Triangles = 7000, TextureSize = 1024, MoveSpeed = 3f,
        };

        public static readonly Spec Guard = new Spec
        {
            Key = "Guard", Folder = ModelRoot + "4/4.4", AnimFbx = "Walking.fbx", Role = "C Necro Guard (Shield stats + shield)",
            TemplatePrefab = Enemies + "Enemy_Shield.prefab", TemplateDefinition = Data + "EnemyDefinition_Enemy_Shield.asset",
            DefinitionPath = Data + "EnemyDefinition_Enemy_L4_Guard.asset", Id = "enemy_l4_guard", DisplayName = "Necro Guard",
            Height = 2.1f, Triangles = 7000, TextureSize = 1024, MoveSpeed = 1.6f,
        };

        public static readonly Spec Heavy = new Spec
        {
            Key = "Heavy", Folder = ModelRoot + "6/4.6", AnimFbx = "Injured Walk.fbx", Role = "D Necro Heavy (Tank stats, not capturable)",
            TemplatePrefab = Enemies + "Enemy_Tank.prefab", TemplateDefinition = Data + "EnemyDefinition_Enemy_Tank.asset",
            DefinitionPath = Data + "EnemyDefinition_Enemy_L4_Heavy.asset", Id = "enemy_l4_heavy", DisplayName = "Necro Heavy",
            Height = 2.2f, Triangles = 8000, TextureSize = 1024, MoveSpeed = 1.1f,
        };

        public static readonly Spec MiniBoss1 = new Spec
        {
            Key = "MiniBoss_Breach", Folder = ModelRoot + "miniboss2/4.2", AnimFbx = "Injured Walk.fbx", Role = "Mini Boss 1 - First Quarantine Breach",
            TemplatePrefab = Enemies + "Enemy_Tank.prefab", TemplateDefinition = Data + "EnemyDefinition_Enemy_Normal.asset",
            DefinitionPath = Data + "EnemyDefinition_Enemy_L4_MiniBoss_Breach.asset", Id = "enemy_l4_miniboss_breach",
            DisplayName = "Quarantine Breacher", Height = 3.3f, Triangles = 10000, TextureSize = 2048,
            MoveSpeed = 1.8f * MiniBoss1SpeedMultiplier, MiniBoss = true,
        };

        public static readonly Spec MiniBoss2 = new Spec
        {
            Key = "MiniBoss_CityBreaker", Folder = ModelRoot + "miniboss3/4.3", AnimFbx = "Walking.fbx", Role = "Mini Boss 2 - Necro City Breaker",
            TemplatePrefab = Enemies + "Enemy_Tank.prefab", TemplateDefinition = Data + "EnemyDefinition_Enemy_Normal.asset",
            DefinitionPath = Data + "EnemyDefinition_Enemy_L4_MiniBoss_CityBreaker.asset", Id = "enemy_l4_miniboss_citybreaker",
            DisplayName = "Necro City Breaker", Height = 3.6f, Triangles = 10000, TextureSize = 2048,
            MoveSpeed = 1.8f * MiniBoss2SpeedMultiplier, MiniBoss = true,
        };

        public static readonly Spec Boss = new Spec
        {
            Key = "Boss", Folder = ModelRoot + "Boss/bosslevel4", AnimFbx = "Walking.fbx", Role = "Final Boss - Signal Stalker",
            TemplatePrefab = Enemies + "Enemy_Boss_Level3.prefab", TemplateDefinition = null,
            DefinitionPath = Data + "EnemyDefinition_Enemy_Boss_Level04.asset", Id = "enemy_boss_level4", DisplayName = "Signal Stalker",
            Height = 6.0f, Triangles = 12000, TextureSize = 2048, MoveSpeed = 1f, Boss = true,
        };

        public static readonly Spec[] All = { Grunt, Runner, Guard, Heavy, MiniBoss1, MiniBoss2, Boss };

        [MenuItem("AlienDefense/Campaign/Level 04/Setup Enemies (7 models)")]
        private static void SetupFromMenu()
        {
            var report = new List<string>();
            EnsureAll(report);
            Debug.Log("[Level04EnemySetup]\n" + string.Join("\n", report));
        }

        public static EnemyDefinition Definition(Spec spec) => AssetDatabase.LoadAssetAtPath<EnemyDefinition>(spec.DefinitionPath);

        public static EnemyController Prefab(Spec spec) => AssetDatabase.LoadAssetAtPath<GameObject>(spec.PrefabPath)?.GetComponent<EnemyController>();

        /// <summary>Builds / refreshes every character (definitions first so the boss behaviour can name its minion).</summary>
        public static void EnsureAll(List<string> report)
        {
            CampaignAssets.EnsureFolder(LowPolyFolder);
            foreach (Spec spec in All)
            {
                if (spec.TemplateDefinition != null && AssetDatabase.LoadMainAssetAtPath(spec.DefinitionPath) == null)
                {
                    AssetDatabase.CopyAsset(spec.TemplateDefinition, spec.DefinitionPath);
                }
            }

            EnsureBossBehavior(report);
            foreach (Spec spec in All)
            {
                Build(spec, report);
            }

            AssetDatabase.SaveAssets();
        }

        private static void EnsureBossBehavior(List<string> report)
        {
            if (AssetDatabase.LoadMainAssetAtPath(BossBehaviorPath) == null)
            {
                AssetDatabase.CopyAsset(SourceBossBehavior, BossBehaviorPath);
            }

            var so = new SerializedObject(AssetDatabase.LoadMainAssetAtPath(BossBehaviorPath));
            so.FindProperty("_minionDefinition").objectReferenceValue = Definition(Grunt);
            so.ApplyModifiedPropertiesWithoutUndo();
            report.Add("Boss behaviour: " + BossBehaviorPath + " (copy of the shared boss behaviour - phase 2 at "
                + (so.FindProperty("_phaseTwoHealthThreshold").floatValue * 100f).ToString("0") + "% HP, "
                + so.FindProperty("_minionCountPerBurst").intValue + " Necro Grunts every " + so.FindProperty("_minionSpawnInterval").floatValue
                + " s, x" + so.FindProperty("_phaseTwoMinionIntervalMultiplier").floatValue + " interval / x" + so.FindProperty("_phaseTwoSpeedMultiplier").floatValue
                + " speed / " + (so.FindProperty("_phaseTwoDamageReductionPercent").floatValue * 100f).ToString("0") + "% armour in phase 2).");
        }

        public static void Build(Spec spec, List<string> report)
        {
            Material material = EnsureMaterial(spec, out string textures);
            AnimationClip source = PrepareClip(spec, material);
            if (source == null)
            {
                report.Add(spec.Key + ": FAILED - " + spec.AnimPath + " has no animation clip.");
                return;
            }

            AnimationClip walk = MakeInPlace(spec, source, out float strideSpeed);
            AnimatorController controller = EnsureController(spec, walk);
            string prefabLine = BuildPrefab(spec, material, controller, walk, strideSpeed);
            string definitionLine = spec.TemplateDefinition != null ? UpdateDefinition(spec) : "definition " + Path.GetFileName(spec.DefinitionPath) + " (prefab set by Level04Recipe)";
            report.Add($"{spec.Key} [{spec.Role}] <- {spec.AnimPath}: clip '{source.name}' {source.length:F2}s looped + in-place; {textures}; {prefabLine}; {definitionLine}.");
        }

        // ------------------------------------------------------------------ material / textures

        private static Material EnsureMaterial(Spec spec, out string line)
        {
            string folder = spec.Folder + "/Materials";
            CampaignAssets.EnsureFolder(folder);
            string path = folder + "/" + spec.Name + "_Mat.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                AssetDatabase.CopyAsset(SourceMaterial, path);
                material = AssetDatabase.LoadAssetAtPath<Material>(path);
            }

            Texture2D baseColor = FindTexture(spec.Folder, "BaseColor");
            Texture2D normal = FindTexture(spec.Folder, "Normal_Bake");
            ConfigureTexture(baseColor, spec.TextureSize, false);
            ConfigureTexture(normal, spec.TextureSize, true);
            string gradeNote = string.Empty;
            if (spec.ColorGrade != null && baseColor != null)
            {
                baseColor = GradedTexture(spec, baseColor, folder);
                gradeNote = ", colour-graded copy " + baseColor.name;
            }

            if (spec.Smoothness >= 0f)
            {
                material.SetFloat("_Smoothness", spec.Smoothness);
            }

            material.SetTexture("_BaseMap", baseColor);
            material.SetTexture("_MainTex", baseColor);
            material.SetColor("_BaseColor", spec.Tint);
            if (spec.Emission.maxColorComponent > 0.001f)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", spec.Emission);
                material.SetTexture("_EmissionMap", baseColor);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            material.SetTexture("_BumpMap", normal);
            if (normal != null)
            {
                material.EnableKeyword("_NORMALMAP");
            }
            else
            {
                material.DisableKeyword("_NORMALMAP");
            }

            material.SetTexture("_MetallicGlossMap", null);
            material.DisableKeyword("_METALLICSPECGLOSSMAP");
            EditorUtility.SetDirty(material);
            line = "material " + Path.GetFileName(path) + " (base " + (baseColor != null ? "ok" : "MISSING") + ", normal "
                + (normal != null ? "ok" : "MISSING") + ", " + spec.TextureSize + " px" + gradeNote + "; metallic/roughness PNGs not used - URP Lit packs them differently)";
            return material;
        }

        /// <summary>A game-ready copy of the Tripo base colour (the source PNG is never touched): resized to the spec's
        /// texture size and colour-graded per pixel in HSV - overall saturation / value, contrast, gamma, a brightness
        /// cap, and an extra pull on the acid lime greens (hue ~50-130 deg) towards a deeper zombie green. Rebuilt only
        /// when missing, when the source changed or when the grade numbers change (signature in the importer's userData).
        /// ColorGrade = { saturation, limeSaturation, limeValue, limeHueShiftDeg, value, contrast, gamma, valueCap }.</summary>
        private static Texture2D GradedTexture(Spec spec, Texture2D source, string folder)
        {
            string path = folder + "/" + spec.Name + "_GameColor.png";
            string sourcePath = AssetDatabase.GetAssetPath(source);
            string signature = "grade:" + string.Join(",", spec.ColorGrade.Select(v => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)))
                + "|size:" + spec.TextureSize + "|src:" + File.GetLastWriteTimeUtc(sourcePath).Ticks;
            var existing = AssetImporter.GetAtPath(path) as TextureImporter;
            if (existing != null && existing.userData == signature)
            {
                return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }

            var raw = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            raw.LoadImage(File.ReadAllBytes(sourcePath));
            int size = Mathf.Min(spec.TextureSize, raw.width);
            // sRGB in, sRGB out: the blit only resizes, the bytes keep their encoding.
            RenderTexture rt = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(raw, rt);
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = rt;
            var resized = new Texture2D(size, size, TextureFormat.RGBA32, false, false);
            resized.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
            Object.DestroyImmediate(raw);

            float[] g = spec.ColorGrade;
            Color32[] pixels = resized.GetPixels32();
            for (int i = 0; i < pixels.Length; i++)
            {
                Color.RGBToHSV(pixels[i], out float h, out float s, out float v);
                float degrees = h * 360f;
                float lime = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(1f - Mathf.Abs(degrees - 90f) / 40f))
                    * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(s * 2f));
                degrees += g[3] * lime;
                s *= g[0] * Mathf.Lerp(1f, g[1], lime);
                v *= g[4] * Mathf.Lerp(1f, g[2], lime);
                v = Mathf.Pow(Mathf.Clamp01(v), g[6]);
                v = Mathf.Min(Mathf.Clamp01((v - 0.5f) * g[5] + 0.5f), g[7]);
                Color graded = Color.HSVToRGB(Mathf.Repeat(degrees / 360f, 1f), Mathf.Clamp01(s), v);
                pixels[i] = new Color32((byte)(graded.r * 255f + 0.5f), (byte)(graded.g * 255f + 0.5f), (byte)(graded.b * 255f + 0.5f), 255);
            }

            resized.SetPixels32(pixels);
            File.WriteAllBytes(path, resized.EncodeToPNG());
            Object.DestroyImmediate(resized);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.mipmapEnabled = true;
            importer.maxTextureSize = spec.TextureSize;
            importer.userData = signature;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Texture2D FindTexture(string folder, string suffix)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(path).EndsWith(suffix))
                {
                    return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                }
            }

            return null;
        }

        private static void ConfigureTexture(Texture2D texture, int maxSize, bool normalMap)
        {
            if (texture == null)
            {
                return;
            }

            var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(texture));
            bool changed = false;
            if (normalMap && importer.textureType != TextureImporterType.NormalMap)
            {
                importer.textureType = TextureImporterType.NormalMap;
                changed = true;
            }

            if (importer.maxTextureSize != maxSize)
            {
                importer.maxTextureSize = maxSize;
                changed = true;
            }

            if (changed)
            {
                importer.SaveAndReimport();
            }
        }

        // ------------------------------------------------------------------ animation

        private static AnimationClip PrepareClip(Spec spec, Material material)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(spec.AnimPath);
            bool changed = false;
            ModelImporterClipAnimation[] clips = importer.clipAnimations.Length > 0 ? importer.clipAnimations : importer.defaultClipAnimations;
            foreach (ModelImporterClipAnimation clip in clips)
            {
                if (!clip.loopTime)
                {
                    clip.loopTime = true;
                    changed = true;
                }
            }

            if (changed || importer.clipAnimations.Length == 0)
            {
                importer.clipAnimations = clips;
                changed = true;
            }

            Dictionary<AssetImporter.SourceAssetIdentifier, Object> map = importer.GetExternalObjectMap();
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(spec.AnimPath);
            // Variants sharing another level's FBX (SkipImportRemap) leave its import settings alone - their prefab sets
            // its own material explicitly anyway.
            foreach (Renderer renderer in spec.SkipImportRemap ? new Renderer[0] : model.GetComponentsInChildren<Renderer>(true))
            {
                foreach (Material sourceMaterial in renderer.sharedMaterials)
                {
                    if (sourceMaterial == null || sourceMaterial == material)
                    {
                        continue;
                    }

                    var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), sourceMaterial.name);
                    if (!map.TryGetValue(id, out Object mapped) || mapped != material)
                    {
                        importer.AddRemap(id, material);
                        changed = true;
                    }
                }
            }

            if (changed)
            {
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAllAssetsAtPath(spec.AnimPath).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
        }

        /// <summary>Mixamo moves the hips forward about one stride per loop and the loop snaps them back - with
        /// EnemyMovement already moving the enemy that reads as a jerky double move. Same fix as Level03BossSetup:
        /// remove the linear forward/sideways travel of the hips, keep the bob and sway. Reports the stride speed
        /// (model units per second) for the leg-speed match.</summary>
        private static AnimationClip MakeInPlace(Spec spec, AnimationClip source, out float strideSpeed)
        {
            string path = spec.Folder + "/" + spec.Name + "_Walk_InPlace.anim";
            var clip = new AnimationClip { name = spec.Name + "_Walk_InPlace", frameRate = source.frameRate };
            strideSpeed = 0f;
            foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(source))
            {
                AnimationCurve curve = AnimationUtility.GetEditorCurve(source, binding);
                bool hips = binding.path.EndsWith("Hips") && binding.type == typeof(Transform);
                if (hips && (binding.propertyName == "m_LocalPosition.z" || binding.propertyName == "m_LocalPosition.x") && curve.length > 1)
                {
                    float drift = curve.keys[curve.length - 1].value - curve.keys[0].value;
                    float length = Mathf.Max(0.0001f, curve.keys[curve.length - 1].time);
                    if (binding.propertyName == "m_LocalPosition.z")
                    {
                        strideSpeed = Mathf.Abs(drift) / length;
                    }

                    Keyframe[] keys = curve.keys;
                    for (int k = 0; k < keys.Length; k++)
                    {
                        keys[k].value -= drift * (keys[k].time / length);
                        keys[k].inTangent -= drift / length;
                        keys[k].outTangent -= drift / length;
                    }

                    curve.keys = keys;
                }

                AnimationUtility.SetEditorCurve(clip, binding, curve);
            }

            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (existing != null)
            {
                EditorUtility.CopySerialized(clip, existing);
                existing.name = clip.name;
                EditorUtility.SetDirty(existing);
                return existing;
            }

            AssetDatabase.CreateAsset(clip, path);
            return clip;
        }

        private static AnimatorController EnsureController(Spec spec, AnimationClip walk)
        {
            string path = spec.Folder + "/" + spec.Name + ".controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path) ?? AnimatorController.CreateAnimatorControllerAtPath(path);
            if (!controller.parameters.Any(p => p.name == "Attack"))
            {
                // EnemyBaseAttackVisual.PlayAttack is not called any more (enemies deal damage on arrival and vanish),
                // but the parameter keeps any explicit call from logging a missing-parameter warning.
                controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            }

            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            AnimatorState state = machine.states.Select(s => s.state).FirstOrDefault(s => s.name == "Walk") ?? machine.AddState("Walk");
            state.motion = walk;
            machine.defaultState = state;
            EditorUtility.SetDirty(state);
            EditorUtility.SetDirty(controller);
            return controller;
        }

        // ------------------------------------------------------------------ prefab

        private static string BuildPrefab(Spec spec, Material material, AnimatorController controller, AnimationClip walk, float strideSpeed)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(spec.TemplatePrefab);
            try
            {
                root.name = "Enemy_" + spec.Name;
                Transform model = root.transform.Find("VisualRoot/Model");
                Transform visualRoot = model.parent;
                visualRoot.localPosition = Vector3.zero;
                visualRoot.localRotation = Quaternion.identity;
                visualRoot.localScale = Vector3.one;

                // The template renderer's settings (shadows, bone quality) carry over to the new skin.
                SkinnedMeshRenderer templateSkin = model.GetComponentInChildren<SkinnedMeshRenderer>(true);
                ShadowCastingMode shadows = templateSkin != null ? templateSkin.shadowCastingMode : ShadowCastingMode.On;
                bool receiveShadows = templateSkin == null || templateSkin.receiveShadows;
                SkinQuality quality = templateSkin != null ? templateSkin.quality : SkinQuality.Auto;

                for (int i = model.childCount - 1; i >= 0; i--)
                {
                    Object.DestroyImmediate(model.GetChild(i).gameObject);
                }

                var source = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(spec.AnimPath));
                model.localScale = Vector3.one;
                model.localPosition = Vector3.zero;
                model.localRotation = Quaternion.identity;
                while (source.transform.childCount > 0)
                {
                    source.transform.GetChild(0).SetParent(model, false);
                }

                Object.DestroyImmediate(source);

                int sourceTriangles = 0;
                int bakedTriangles = 0;
                SkinnedMeshRenderer skin = null;
                foreach (SkinnedMeshRenderer renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    skin = renderer;
                    Mesh imported = renderer.sharedMesh;
                    sourceTriangles += TriangleCount(imported);
                    Mesh baked = LowPoly(spec, imported);
                    bakedTriangles += TriangleCount(baked);
                    renderer.sharedMesh = baked;
                    renderer.sharedMaterials = Enumerable.Repeat(material, Mathf.Max(1, baked.subMeshCount)).ToArray();
                    renderer.shadowCastingMode = shadows;
                    renderer.receiveShadows = receiveShadows;
                    renderer.quality = quality;
                    renderer.updateWhenOffscreen = false;
                    renderer.skinnedMotionVectors = false;
                }

                var animator = model.GetComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                animator.avatar = null;
                animator.applyRootMotion = false;
                animator.cullingMode = spec.Boss || spec.MiniBoss ? AnimatorCullingMode.CullUpdateTransforms : AnimatorCullingMode.CullCompletely;

                // Size: the model's height over the walk cycle, measured once at scale 1 with the model at the root
                // (so the numbers are model-local), then scaled and lifted so the lowest foot touches the ground.
                MeasureOverClip(model, walk, out float minY, out float maxY);
                float scale = spec.Height / Mathf.Max(0.0001f, maxY - minY);
                model.localScale = Vector3.one * scale;
                model.localPosition = new Vector3(0f, -minY * scale, 0f);
                walk.SampleAnimation(model.gameObject, 0f);
                if (skin != null)
                {
                    // Bounds for culling: the whole cycle, a little padded (scaled with the model).
                    skin.localBounds = new Bounds(skin.sharedMesh.bounds.center, skin.sharedMesh.bounds.size * 1.3f);
                }

                FitAnchors(root, spec);

                var flash = root.GetComponent<EnemyHitFlash>();
                if (flash == null)
                {
                    flash = root.AddComponent<EnemyHitFlash>();
                }

                var flashSo = new SerializedObject(flash);
                flashSo.FindProperty("_health").objectReferenceValue = root.GetComponent<EnemyHealth>();
                flashSo.FindProperty("_renderer").objectReferenceValue = skin;
                flashSo.ApplyModifiedPropertiesWithoutUndo();

                var attack = root.GetComponent<EnemyBaseAttackVisual>();
                if (attack != null)
                {
                    var attackSo = new SerializedObject(attack);
                    attackSo.FindProperty("_animator").objectReferenceValue = animator;
                    attackSo.ApplyModifiedPropertiesWithoutUndo();
                }

                var speed = root.GetComponent<EnemyAnimatorSpeed>();
                if (speed == null)
                {
                    speed = root.AddComponent<EnemyAnimatorSpeed>();
                }

                float stride = strideSpeed * scale;
                float animSpeed = stride > 0.05f ? Mathf.Clamp(spec.MoveSpeed / stride, 0.4f, spec.MaxLegSpeed) : 1f;
                var speedSo = new SerializedObject(speed);
                speedSo.FindProperty("_animator").objectReferenceValue = animator;
                speedSo.FindProperty("_speedMultiplier").floatValue = animSpeed;
                speedSo.ApplyModifiedPropertiesWithoutUndo();

                var boss = root.GetComponent<BossController>();
                if (boss != null)
                {
                    var bossSo = new SerializedObject(boss);
                    bossSo.FindProperty("_behavior").objectReferenceValue = AssetDatabase.LoadAssetAtPath<BossBehaviorDefinition>(spec.BossBehavior ?? BossBehaviorPath);
                    bossSo.ApplyModifiedPropertiesWithoutUndo();
                }

                PrefabUtility.SaveAsPrefabAsset(root, spec.PrefabPath);
                return $"prefab {Path.GetFileName(spec.PrefabPath)} (copy of {Path.GetFileNameWithoutExtension(spec.TemplatePrefab)}, height {spec.Height:F2} m, "
                    + $"model scale {scale:F2}, skin {sourceTriangles} -> {bakedTriangles} tris, stride {stride:F2} m/s vs speed {spec.MoveSpeed:F2} -> legs x{animSpeed:F2})";
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>Collider, aim point and bars follow the new height, in the template's proportions.</summary>
        private static void FitAnchors(GameObject root, Spec spec)
        {
            float h = spec.Height;
            var capsule = root.GetComponent<CapsuleCollider>();
            if (capsule != null)
            {
                float templateHeight = spec.TemplateHeight > 0f ? spec.TemplateHeight : spec.Boss ? 6.58f : spec.TemplatePrefab.EndsWith("Enemy_Tank.prefab") ? 1.43f : spec.TemplatePrefab.EndsWith("Enemy_Shield.prefab") ? 2.14f : 1.82f;
                float ratio = h / templateHeight;
                capsule.height *= ratio;
                capsule.radius = Mathf.Clamp(capsule.radius * Mathf.Sqrt(ratio), 0.3f, 1.4f);
                capsule.center = new Vector3(0f, capsule.height * 0.5f, 0f);
                SetY(root, "TargetPoint", capsule.center.y);
            }

            SetY(root, "HealthBarAnchor", h + (spec.Boss ? 0.5f : 0.35f));
            SetY(root, "ShieldBarAnchor", h + 0.65f);
            SetY(root, "BossFocusPoint", h * 0.6f);
            if (spec.MiniBoss)
            {
                Transform canvas = root.transform.Find("HealthBarAnchor/EnemyHealthBarCanvas");
                if (canvas != null)
                {
                    canvas.localScale = Vector3.one * 0.015f;
                }
            }
        }

        private static void SetY(GameObject root, string child, float y)
        {
            Transform t = root.transform.Find(child);
            if (t != null)
            {
                t.localPosition = new Vector3(t.localPosition.x, y, t.localPosition.z);
            }
        }

        private static void MeasureOverClip(Transform model, AnimationClip clip, out float minY, out float maxY)
        {
            var mesh = new Mesh();
            minY = float.MaxValue;
            maxY = float.MinValue;
            SkinnedMeshRenderer[] skins = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i <= 8; i++)
            {
                clip.SampleAnimation(model.gameObject, clip.length * i / 8f);
                foreach (SkinnedMeshRenderer skin in skins)
                {
                    skin.BakeMesh(mesh, false); // only ever called at model scale 1 (see BuildPrefab)
                    Vector3[] vertices = mesh.vertices;
                    for (int v = 0; v < vertices.Length; v += 2)
                    {
                        float y = skin.transform.TransformPoint(vertices[v]).y;
                        minY = Mathf.Min(minY, y);
                        maxY = Mathf.Max(maxY, y);
                    }
                }
            }

            Object.DestroyImmediate(mesh);
        }

        // ------------------------------------------------------------------ low-poly skin

        private static Mesh LowPoly(Spec spec, Mesh source)
        {
            string path = LowPolyFolder + "/" + spec.Name + "_LowPoly.asset";
            var baked = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (baked != null && baked.vertexCount > 0)
            {
                return baked;
            }

            float quality = Mathf.Clamp01(spec.Triangles / (float)Mathf.Max(1, TriangleCount(source)));
            Mesh result = Simplify(source, quality, true);
            if (TriangleCount(result) > spec.Triangles * 2)
            {
                Object.DestroyImmediate(result);
                result = Simplify(source, quality, false);
            }

            result.bounds = source.bounds;
            MeshUtility.Optimize(result);
            result.name = Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(result, path);
            var meshSo = new SerializedObject(result);
            meshSo.FindProperty("m_IsReadable").boolValue = false;
            meshSo.ApplyModifiedPropertiesWithoutUndo();
            return result;
        }

        private static Mesh Simplify(Mesh source, float quality, bool preserveSeams)
        {
            SimplificationOptions options = SimplificationOptions.Default;
            options.PreserveUVSeamEdges = preserveSeams;
            options.PreserveUVFoldoverEdges = preserveSeams;
            options.PreserveBorderEdges = false;
            options.EnableSmartLink = true;
            var simplifier = new MeshSimplifier { SimplificationOptions = options };
            simplifier.Initialize(source);
            simplifier.SimplifyMesh(quality);
            return simplifier.ToMesh();
        }

        private static int TriangleCount(Mesh mesh)
        {
            if (mesh == null)
            {
                return 0;
            }

            long indices = 0;
            for (int i = 0; i < mesh.subMeshCount; i++)
            {
                indices += mesh.GetIndexCount(i);
            }

            return (int)(indices / 3);
        }

        // ------------------------------------------------------------------ definition

        private static string UpdateDefinition(Spec spec)
        {
            Object definition = AssetDatabase.LoadMainAssetAtPath(spec.DefinitionPath);
            var so = new SerializedObject(definition);
            so.FindProperty("_id").stringValue = spec.Id;
            so.FindProperty("_displayName").stringValue = spec.DisplayName;
            so.FindProperty("_prefab").objectReferenceValue = Prefab(spec);
            so.FindProperty("_healthBarHeightOffset").floatValue = spec.Height + 0.35f;
            if (spec.MiniBoss)
            {
                // A mini boss is never pulled by the beam (EnemyController also refuses MiniBoss rank) and only
                // one or two are ever alive.
                so.FindProperty("_canBeTractorCaptured").boolValue = false;
                so.FindProperty("_poolPrewarmCount").intValue = 1;
                so.FindProperty("_poolDefaultCapacity").intValue = 1;
                so.FindProperty("_poolMaximumSize").intValue = spec.MiniBossPoolMax;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(definition);
            return $"definition {Path.GetFileName(spec.DefinitionPath)} ({spec.Id}, {so.FindProperty("_maxHealth").floatValue} HP, "
                + $"speed {so.FindProperty("_moveSpeed").floatValue}, capture {(so.FindProperty("_canBeTractorCaptured").boolValue ? "yes" : "no")}, "
                + $"copied from {Path.GetFileNameWithoutExtension(spec.TemplateDefinition)})";
        }
    }
}
