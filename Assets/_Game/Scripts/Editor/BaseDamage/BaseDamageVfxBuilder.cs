using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using AlienDefense.Base.Damage;
using AlienDefense.Base.Headquarters;
using AlienDefense.EditorTools.BaseHeadquarters;
using AlienDefense.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AlienDefense.EditorTools.BaseDamage
{
    /// <summary>AlienDefense/VFX/Build Base Damage VFX: paints the art, builds the particle prefabs + config, then adds the
    /// damage setup to the UFO Base HQ of every level (L1-L5; event modes reuse these scenes) and the critical warning to
    /// each level HUD. Idempotent (old setup replaced). Also called at the end of menu 47 (Apply UFO Base HQ To Levels),
    /// which rebuilds the HQ. Visual only: no collider, no gameplay reference, no health value.</summary>
    public static class BaseDamageVfxBuilder
    {
        public const string ConfigPath = "Assets/_Game/Data/Vfx/BaseDamage/BaseDamageVfxConfig.asset";
        public const string FireLoopPath = "Assets/Vefects/Free Fire VFX URP/Audio/SFX_FireMedium_L.wav";
        public const string RootName = "BaseDamageVfx";
        public const string WarningName = "BaseCriticalWarning";

        /// <summary>Burning sites in HQ-local metres (before the HQ scale), most visible first. Hull rim = radius 3.1 just
        /// outside the dome (2.94) at the flange top (1.87); local +Z faces the camera / landing pad.</summary>
        public static readonly (string name, Vector3 local)[] Sites =
        {
            ("Site_RimFrontRight", Rim(35f, 1.88f)),
            ("Site_RimRearLeft", Rim(-150f, 1.88f)),
            ("Site_RimLeft", Rim(-62f, 1.84f)),
            ("Site_RimRearRight", Rim(118f, 1.84f)),
            ("Site_ShieldGenerator", new Vector3(2.25f, 1.15f, -3.21f)),
            ("Site_RimFront", Rim(-8f, 1.88f)),
        };

        /// <summary>Electrical failure spots: the HQ's own machinery props when present (else these defaults).</summary>
        private static readonly (string prop, Vector3 fallback)[] SparkSpots =
        {
            ("Props/ShieldRing_145", new Vector3(2.25f, 1.32f, -3.21f)),
            ("Props/ShieldRing_215", new Vector3(-2.25f, 1.32f, -3.21f)),
            ("Props/DishYoke", new Vector3(3.95f, 2.0f, -0.14f)),
            ("Props/RadarHead", new Vector3(-3.95f, 2.26f, -0.14f)),
        };

        private static Vector3 Rim(float degrees, float y)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a) * 3.1f, y, Mathf.Cos(a) * 3.1f);
        }

        [MenuItem("AlienDefense/VFX/Build Base Damage VFX (art, prefabs, all levels)")]
        private static void Menu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[BaseDamageVfx] exit Play mode first");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Debug.Log(BuildAll());
        }

        public static string BuildAll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "ABORT: exit Play mode first";
            var report = new StringBuilder("[BaseDamageVfx]\n");
            BuildAssets(report);
            foreach (string path in BaseHeadquartersLevelIntegrator.LevelScenePaths())
            {
                Scene scene = SceneManager.GetSceneByPath(path);
                bool opened = !scene.isLoaded;
                if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                report.AppendLine("  " + IntegrateScene(scene));
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                if (opened && SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(scene, true);
            }

            return report.ToString();
        }

        public static void BuildAssets(StringBuilder report)
        {
            BaseDamageVfxArt.BuildAll();
            BaseDamageVfxPrefabs.BuildAll();
            BaseDamageVfxConfig config = EnsureConfig();
            report?.AppendLine("  art: 7 textures + vignette, 8 materials; prefabs: Fire, Smoke, Embers, ElectricalSparks, Shockwave, Explosion, FireSite; config " + ConfigPath);
            report?.AppendLine("  thresholds " + config.CriticalHealthThreshold + " / " + config.SevereHealthThreshold + " / " + config.NearDestructionThreshold);
        }

        /// <summary>Creates the config with the tuned defaults; an existing asset keeps its (possibly hand-tuned) values.</summary>
        /// <summary>Bump when the default tuning changes: an older asset takes the new defaults, a current one keeps hand tuning.</summary>
        public const int TuningVersion = 3; // 3: the whole compound burns (HQ + complex buildings)

        public static BaseDamageVfxConfig EnsureConfig()
        {
            var config = AssetDatabase.LoadAssetAtPath<BaseDamageVfxConfig>(ConfigPath);
            if (config != null && config.TuningVersion >= TuningVersion)
            {
                if (config.FireLoop == null) config.FireLoop = AssetDatabase.LoadAssetAtPath<AudioClip>(FireLoopPath);
                EditorUtility.SetDirty(config);
                return config;
            }

            bool create = config == null;
            Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath));
            if (create) config = ScriptableObject.CreateInstance<BaseDamageVfxConfig>();
            config.TuningVersion = TuningVersion;
            config.Normal = new BaseDamageStateProfile { FireSites = 0, FireRate = 0f, FireSize = 0f, SmokeRate = 0f, SmokeSize = 0f, SmokeAlpha = 0f, EmberRate = 0f };
            config.Critical = new BaseDamageStateProfile
            {
                FireSites = 6, FireRate = 0.85f, FireSize = 0.9f, SmokeRate = 0.85f, SmokeSize = 0.92f, SmokeAlpha = 0.78f, EmberRate = 0.7f,
                SparkInterval = new Vector2(4f, 8f), ShieldInstability = 0.35f, EmergencyLights = 0.25f, Vignette = 0.25f, FireAudio = 0.5f,
            };
            config.Severe = new BaseDamageStateProfile
            {
                FireSites = 10, FireRate = 1f, FireSize = 1.05f, SmokeRate = 1.1f, SmokeSize = 1.05f, SmokeAlpha = 0.86f, EmberRate = 1f,
                SparkInterval = new Vector2(2.2f, 4.5f), ShieldInstability = 0.6f, EmergencyLights = 0.5f, Vignette = 0.5f, FireAudio = 0.75f,
            };
            config.NearDestruction = new BaseDamageStateProfile
            {
                FireSites = 16, FireRate = 1.25f, FireSize = 1.22f, SmokeRate = 1.4f, SmokeSize = 1.2f, SmokeAlpha = 0.93f, EmberRate = 1.6f,
                SparkInterval = new Vector2(1f, 2.4f), ShieldInstability = 0.9f, EmergencyLights = 0.85f, Vignette = 0.8f, FireAudio = 1f,
            };
            config.LowQualitySitesRemoved = 5; // Low keeps the HQ + a few buildings burning
            config.FireLoop = AssetDatabase.LoadAssetAtPath<AudioClip>(FireLoopPath);
            if (create) AssetDatabase.CreateAsset(config, ConfigPath);
            else EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
            return config;
        }

        // ------------------------------------------------------------------ per level

        /// <summary>Adds (or rebuilds) the damage setup on the level's HQ and the warning on its HUD. Does not save.</summary>
        public static string IntegrateScene(Scene scene)
        {
            BaseHeadquartersView view = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BaseHeadquartersView>(true)).FirstOrDefault();
            if (view == null) return scene.name + ": no UFO Base HQ - skipped";
            var config = AssetDatabase.LoadAssetAtPath<BaseDamageVfxConfig>(ConfigPath);
            var site = AssetDatabase.LoadAssetAtPath<GameObject>(BaseDamageVfxPrefabs.SitePath);
            var sparks = AssetDatabase.LoadAssetAtPath<GameObject>(BaseDamageVfxPrefabs.SparksPath);
            var explosion = AssetDatabase.LoadAssetAtPath<GameObject>(BaseDamageVfxPrefabs.ExplosionPath);
            if (config == null || site == null || sparks == null || explosion == null) BuildAssets(null);
            config = AssetDatabase.LoadAssetAtPath<BaseDamageVfxConfig>(ConfigPath);
            site = AssetDatabase.LoadAssetAtPath<GameObject>(BaseDamageVfxPrefabs.SitePath);
            sparks = AssetDatabase.LoadAssetAtPath<GameObject>(BaseDamageVfxPrefabs.SparksPath);
            explosion = AssetDatabase.LoadAssetAtPath<GameObject>(BaseDamageVfxPrefabs.ExplosionPath);

            Transform hq = view.transform;
            Transform old = hq.Find(RootName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject(RootName).transform;
            root.SetParent(hq, false);

            var anchors = new GameObject("Anchors").transform;
            anchors.SetParent(root, false);
            var hqSites = new List<BaseDamageVfxController.FireSite>();
            foreach ((string name, Vector3 local) in Sites)
            {
                hqSites.Add(MakeSite(anchors, name, local, site, Vector3.one));
            }

            // the whole compound burns, not only the central building: one lighter site on top of each sizeable building
            var siteLite = AssetDatabase.LoadAssetAtPath<GameObject>(BaseDamageVfxPrefabs.SiteLitePath);
            var complexSites = new List<BaseDamageVfxController.FireSite>();
            foreach ((string name, Vector3 local, float scale) in ComplexSpots(hq))
            {
                complexSites.Add(MakeSite(anchors, "Complex_" + name, local, siteLite != null ? siteLite : site, Vector3.one * scale));
            }

            // activation order alternates HQ / compound, so every state spreads the fire over the whole base
            var fireSites = new List<BaseDamageVfxController.FireSite>();
            int hi = 0, ci = 0;
            while (hi < hqSites.Count || ci < complexSites.Count)
            {
                if (hi < hqSites.Count) fireSites.Add(hqSites[hi++]);
                if (ci < complexSites.Count) fireSites.Add(complexSites[ci++]);
                if (ci < complexSites.Count && hi >= 3) fireSites.Add(complexSites[ci++]); // after the first rim fires the compound catches up faster
            }

            var sparkSystems = new List<ParticleSystem>();
            foreach ((string prop, Vector3 fallback) in SparkSpots)
            {
                Transform p = hq.Find(prop);
                Vector3 local = p != null ? hq.InverseTransformPoint(p.position) + new Vector3(0f, 0.2f, 0f) : fallback;
                var anchor = new GameObject("Sparks_" + Path.GetFileName(prop)).transform;
                anchor.SetParent(anchors, false);
                anchor.localPosition = local;
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(sparks, anchor);
                instance.transform.localPosition = Vector3.zero;
                sparkSystems.Add(instance.GetComponent<ParticleSystem>());
            }

            var blastAnchor = new GameObject("Destruction").transform;
            blastAnchor.SetParent(root, false);
            blastAnchor.localPosition = new Vector3(0f, 2.4f, 0f);
            var blast = (GameObject)PrefabUtility.InstantiatePrefab(explosion, blastAnchor);
            blast.transform.localPosition = Vector3.zero;

            var audio = root.gameObject.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.loop = true;
            audio.volume = 0f;
            audio.spatialBlend = 0f;
            audio.clip = config.FireLoop;

            BaseCriticalWarningView warning = IntegrateWarning(scene);
            var controller = root.gameObject.AddComponent<BaseDamageVfxController>();
            controller.EditorSetup(config, fireSites.ToArray(), sparkSystems.ToArray(), blast.GetComponent<ParticleSystem>(), warning, audio);
            EditorUtility.SetDirty(controller);
            view.EditorSetDamageVfx(controller);
            EditorUtility.SetDirty(view);
            return scene.name + ": base damage VFX on " + hq.name + " (" + hqSites.Count + " HQ + " + complexSites.Count + " compound burning sites, " + sparkSystems.Count + " spark spots, destruction), warning "
                + (warning != null ? "on HUD" : "MISSING (no GameHUDView)");
        }

        private static BaseDamageVfxController.FireSite MakeSite(Transform anchors, string name, Vector3 local, GameObject prefab, Vector3 scale)
        {
            var anchor = new GameObject(name).transform;
            anchor.SetParent(anchors, false);
            anchor.localPosition = local;
            anchor.localScale = scale;
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, anchor);
            instance.transform.localPosition = Vector3.zero;
            return new BaseDamageVfxController.FireSite { Anchor = anchor, Root = instance.GetComponent<ParticleSystem>() };
        }

        /// <summary>Roofs of the compound buildings around the HQ (menu 47 "Complex": hangar, reactor, labs, armory, depot,
        /// radar, comms mast, corner towers, gate...). Crew, light poles, planters and flat pads are skipped. Largest first,
        /// HQ-local, fire scale from the footprint.</summary>
        public static List<(string name, Vector3 local, float scale)> ComplexSpots(Transform hq)
        {
            var list = new List<(string name, Vector3 local, float scale, float size)>();
            Transform complex = hq.Find("Complex");
            if (complex == null) return new List<(string, Vector3, float)>();
            foreach (Transform b in complex)
            {
                string n = b.name.ToLowerInvariant();
                if (n.Contains("crew") || n.Contains("lightpole") || n.Contains("planter") || n.Contains("pad") || n.Contains("sign")) continue;
                Renderer[] rs = b.GetComponentsInChildren<Renderer>(true);
                if (rs.Length == 0) continue;
                Bounds bounds = rs[0].bounds;
                foreach (Renderer r in rs) bounds.Encapsulate(r.bounds);
                float footprint = Mathf.Max(bounds.size.x, bounds.size.z);
                if (footprint < 1.2f || bounds.size.y < 0.9f) continue;
                Vector3 roof = new Vector3(bounds.center.x, bounds.max.y - Mathf.Min(0.35f, bounds.size.y * 0.15f), bounds.center.z);
                float scale = Mathf.Clamp(footprint / 3.2f, 0.65f, 1.05f);
                list.Add((b.name, hq.InverseTransformPoint(roof), scale, footprint * bounds.size.y));
            }

            return list.OrderByDescending(x => x.size).Select(x => (x.name, x.local, x.scale)).ToList();
        }

        /// <summary>Message + edge vignette on the level HUD canvas (under WarningLayer when present). Never blocks input.</summary>
        private static BaseCriticalWarningView IntegrateWarning(Scene scene)
        {
            GameHUDView hud = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<GameHUDView>(true)).FirstOrDefault();
            if (hud == null) return null;
            Canvas canvas = hud.GetComponentInParent<Canvas>(true);
            if (canvas == null) return null;
            canvas = canvas.rootCanvas;
            Transform layer = canvas.transform.Find("WarningLayer") ?? FindDeep(canvas.transform, "WarningLayer") ?? canvas.transform;
            foreach (Transform t in canvas.GetComponentsInChildren<Transform>(true).Where(t => t.name == WarningName).ToList()) Object.DestroyImmediate(t.gameObject);

            var go = new GameObject(WarningName, typeof(RectTransform), typeof(CanvasGroup));
            var rt = (RectTransform)go.transform;
            rt.SetParent(layer, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            rt.SetAsFirstSibling(); // under the existing "Base under attack!" text / banners of the same layer
            var group = go.GetComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;

            var vignette = new GameObject("Vignette", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            vignette.rectTransform.SetParent(rt, false);
            vignette.rectTransform.anchorMin = Vector2.zero;
            vignette.rectTransform.anchorMax = Vector2.one;
            vignette.rectTransform.offsetMin = vignette.rectTransform.offsetMax = Vector2.zero;
            vignette.sprite = BaseDamageVfxArt.Vignette != null ? BaseDamageVfxArt.Vignette : AssetDatabase.LoadAssetAtPath<Sprite>(BaseDamageVfxArt.ArtDir + "/T_BD_Vignette.png");
            if (vignette.sprite == null) Debug.LogError("[BaseDamageVfx] vignette sprite missing - the edge warning would tint the whole screen");
            vignette.raycastTarget = false;
            vignette.color = new Color(1f, 0.32f, 0.12f, 0f);
            vignette.enabled = false;

            // message in the upper middle: below the boss bar / minimap / rocket button, above the screen centre
            var messageRoot = new GameObject("Message", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
            messageRoot.SetParent(rt, false);
            messageRoot.anchorMin = messageRoot.anchorMax = new Vector2(0.5f, 0.585f);
            messageRoot.sizeDelta = new Vector2(820f, 110f);
            var messageGroup = messageRoot.GetComponent<CanvasGroup>();
            messageGroup.alpha = 0f;
            messageGroup.blocksRaycasts = false;
            var text = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            text.rectTransform.SetParent(messageRoot, false);
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = text.rectTransform.offsetMax = Vector2.zero;
            text.text = "BASE CRITICALLY DAMAGED!";
            text.alignment = TextAlignmentOptions.Center;
            text.enableAutoSizing = true;
            text.fontSizeMin = 30f;
            text.fontSizeMax = 56f;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            text.color = new Color(1f, 0.94f, 0.84f, 1f);
            TMP_Text style = StyleSource(scene, hud);
            if (style != null)
            {
                text.font = style.font;
                text.fontSharedMaterial = style.fontSharedMaterial; // the HUD's outlined warning look
                text.fontStyle = style.fontStyle;
            }

            var warning = go.AddComponent<BaseCriticalWarningView>();
            warning.EditorSetup(messageGroup, messageRoot, text, vignette);
            EditorUtility.SetDirty(warning);
            return warning;
        }

        /// <summary>Font / outline of the existing "Base under attack!" text when the level has it, else the HUD's base health text.</summary>
        private static TMP_Text StyleSource(Scene scene, GameHUDView hud)
        {
            BaseThreatWarningView threat = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BaseThreatWarningView>(true)).FirstOrDefault();
            TMP_Text t = threat != null ? threat.GetComponentInChildren<TMP_Text>(true) : null;
            if (t != null) return t;
            var so = new SerializedObject(hud);
            return so.FindProperty("_baseHealthText")?.objectReferenceValue as TMP_Text ?? hud.GetComponentInChildren<TMP_Text>(true);
        }

        private static Transform FindDeep(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }
    }
}
