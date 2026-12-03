using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using AlienDefense.EditorTools.UfoCockpit;
using AlienDefense.Meta;
using AlienDefense.Meta.Saucers;
using AlienDefense.Player.Cockpit;
using AlienDefense.Player.Saucers;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AlienDefense.EditorTools.Saucers
{
    /// <summary>AlienDefense/Setup/51. Build Galactic Saucer Collection. Builds the 15 saucer hull prefabs (procedural,
    /// persistent mesh assets per saucer folder), their glass tints, the SaucerDefinition assets + SaucerCatalog
    /// (wired into MetaContentCatalog), mounts SaucerVisual on the UFO_Player model root and on UFO_ProfilePreview, and
    /// renders the 15 collection icons from the actual models. Idempotent; refuses in Play mode. Acquisition values are
    /// written as PROPOSALS (AcquisitionApproved stays off).</summary>
    public static class SaucerBuilder
    {
        public const string DataDir = "Assets/_Game/Data/Meta/Saucers";
        public const string CatalogPath = DataDir + "/SaucerCatalog.asset";
        public const string PrefabDir = "Assets/_Game/Prefabs/Player/Saucers";
        public const string IconDir = SaucerKit.ArtRoot + "/Icons";
        public const string ReviewDir = "Docs/Saucers/Review";
        private const string MetaContentPath = "Assets/_Game/Data/Meta/MetaContentCatalog.asset";
        private const string BaseHullName = "Low_poly_UFO.obj.cleaner.materialmerger.gles.001";

        public sealed class Spec
        {
            public string Id, Folder, Name, Description, Specialization;
            public SaucerRarity Rarity;
            public Func<SaucerKit, SaucerModels.Hull> Build;
            public Color GlassTint, GlassRim, Theme;
            public Vector3 Canopy = Vector3.one;
            public bool Stabilize;
            public SaucerAcquisition Acquisition;
            public int Amount;
        }

        public static readonly Spec[] Specs =
        {
            new Spec { Id = "saucer_001", Folder = "Saucer_001_GalacticScout", Name = "Galactic Scout", Rarity = SaucerRarity.Common, Build = SaucerModels.GalacticScout,
                Description = "The original scout saucer, refitted with a glass cockpit, sequential status lights and a soft green drive.",
                Specialization = "Balanced all-round flying", Theme = new Color(0.4f, 1f, 0.55f), Acquisition = SaucerAcquisition.Default },
            new Spec { Id = "saucer_002", Folder = "Saucer_002_NovaDefender", Name = "Nova Defender", Rarity = SaucerRarity.Common, Build = SaucerModels.NovaDefender,
                Description = "Reinforced guardian disc: six bolted armour modules, orange reactor cores and a gold-trimmed armour belt.",
                Specialization = "Base protection and defensive technology", GlassTint = new Color(1f, 0.86f, 0.7f), GlassRim = new Color(1.6f, 0.9f, 0.4f),
                Theme = new Color(1f, 0.45f, 0.2f), Acquisition = SaucerAcquisition.Coins, Amount = 25000 },
            new Spec { Id = "saucer_003", Folder = "Saucer_003_QuantumEngineer", Name = "Quantum Engineer", Rarity = SaucerRarity.Rare, Build = SaucerModels.QuantumEngineer,
                Description = "Field-repair saucer with two articulated robot arms, construction lights and a cyan scanner sweep.",
                Specialization = "Resource harvesting and construction", GlassTint = new Color(0.6f, 1f, 0.8f), GlassRim = new Color(0.4f, 1.6f, 1.2f),
                Theme = new Color(0.3f, 0.9f, 0.5f), Acquisition = SaucerAcquisition.Gems, Amount = 900 },
            new Spec { Id = "saucer_004", Folder = "Saucer_004_VelocityX", Name = "Velocity X", Rarity = SaucerRarity.Rare, Build = SaucerModels.VelocityX,
                Description = "Teardrop racer with side intakes, twin rear turbines and orange racing stripes.",
                Specialization = "Movement and agility", GlassTint = new Color(0.75f, 0.88f, 1f), GlassRim = new Color(0.6f, 1.2f, 2.2f),
                Theme = new Color(0.3f, 0.6f, 1f), Canopy = new Vector3(1f, 1f, 1.05f), Stabilize = true, Acquisition = SaucerAcquisition.Gems, Amount = 900 },
            new Spec { Id = "saucer_005", Folder = "Saucer_005_BiohazardReactor", Name = "Biohazard Reactor", Rarity = SaucerRarity.Epic, Build = SaucerModels.BiohazardReactor,
                Description = "Octagonal toxic-energy saucer: four glass reactor capsules bubbling lime energy into the core.",
                Specialization = "Toxic abilities", GlassTint = new Color(0.65f, 1f, 0.7f), GlassRim = new Color(0.6f, 1.8f, 0.6f),
                Theme = new Color(0.6f, 1f, 0.2f), Acquisition = SaucerAcquisition.Fragments, Amount = 60 },
            new Spec { Id = "saucer_006", Folder = "Saucer_006_InfernoPhoenix", Name = "Inferno Phoenix", Rarity = SaucerRarity.Epic, Build = SaucerModels.InfernoPhoenix,
                Description = "Fire saucer with molten seams, a thermal reactor core and five swept phoenix fins.",
                Specialization = "Fire abilities", GlassTint = new Color(1f, 0.82f, 0.62f), GlassRim = new Color(2f, 0.9f, 0.3f),
                Theme = new Color(1f, 0.45f, 0.1f), Acquisition = SaucerAcquisition.Fragments, Amount = 60 },
            new Spec { Id = "saucer_007", Folder = "Saucer_007_TeslaOverdrive", Name = "Tesla Overdrive", Rarity = SaucerRarity.Epic, Build = SaucerModels.TeslaOverdrive,
                Description = "Electric saucer: four Tesla coils, cyan circuit pathways, crystal modules and a spinning generator.",
                Specialization = "Electrical and chain-energy effects", GlassTint = new Color(0.65f, 0.85f, 1f), GlassRim = new Color(0.5f, 1.2f, 2.6f),
                Theme = new Color(0.5f, 0.6f, 1f), Acquisition = SaucerAcquisition.Fragments, Amount = 60 },
            new Spec { Id = "saucer_008", Folder = "Saucer_008_CryoTitan", Name = "Cryo Titan", Rarity = SaucerRarity.Epic, Build = SaucerModels.CryoTitan,
                Description = "Frost-armoured saucer crowned with translucent ice crystals around a glowing ice generator.",
                Specialization = "Ice abilities and slowing effects", GlassTint = new Color(0.78f, 0.92f, 1f), GlassRim = new Color(0.6f, 1.4f, 2.4f),
                Theme = new Color(0.5f, 0.85f, 1f), Acquisition = SaucerAcquisition.Fragments, Amount = 60 },
            new Spec { Id = "saucer_009", Folder = "Saucer_009_PhantomEclipse", Name = "Phantom Eclipse", Rarity = SaucerRarity.Legendary, Build = SaucerModels.PhantomEclipse,
                Description = "Low hexagonal stealth craft in obsidian armour with emerald seams and folding stealth blades.",
                Specialization = "Precision and advanced targeting", GlassTint = new Color(0.55f, 0.7f, 0.62f), GlassRim = new Color(0.3f, 1.6f, 0.9f),
                Theme = new Color(0.3f, 1f, 0.6f), Acquisition = SaucerAcquisition.Fragments, Amount = 100 },
            new Spec { Id = "saucer_010", Folder = "Saucer_010_PharaohAscendant", Name = "Pharaoh Ascendant", Rarity = SaucerRarity.Legendary, Build = SaucerModels.PharaohAscendant,
                Description = "Stepped golden temple-ship with lapis glyph bands, ceremonial ribs and floating relics.",
                Specialization = "Resource efficiency and ancient technology", GlassTint = new Color(0.75f, 0.85f, 1f), GlassRim = new Color(1.6f, 1.3f, 0.5f),
                Theme = new Color(1f, 0.8f, 0.3f), Acquisition = SaucerAcquisition.Fragments, Amount = 100 },
            new Spec { Id = "saucer_011", Folder = "Saucer_011_HellstormReaper", Name = "Hellstorm Reaper", Rarity = SaucerRarity.Legendary, Build = SaucerModels.HellstormReaper,
                Description = "Serrated forged war-saucer over a magma core, armoured claws and counter-rotating reactor rings.",
                Specialization = "Fire and area effects", GlassTint = new Color(0.7f, 0.6f, 0.58f), GlassRim = new Color(2f, 0.6f, 0.2f),
                Theme = new Color(1f, 0.3f, 0.1f), Acquisition = SaucerAcquisition.Fragments, Amount = 100 },
            new Spec { Id = "saucer_012", Folder = "Saucer_012_SolarBlossom", Name = "Solar Blossom", Rarity = SaucerRarity.Mythic, Build = SaucerModels.SolarBlossom,
                Description = "Solar flower saucer: two rings of mechanical petals breathing around a radiant sun core.",
                Specialization = "Energy support and recovery", GlassTint = new Color(0.8f, 1f, 0.95f), GlassRim = new Color(1.6f, 1.4f, 0.6f),
                Theme = new Color(1f, 0.75f, 0.3f), Acquisition = SaucerAcquisition.Event, Amount = 0 },
            new Spec { Id = "saucer_013", Folder = "Saucer_013_CrimsonPredator", Name = "Crimson Predator", Rarity = SaucerRarity.Mythic, Build = SaucerModels.CrimsonPredator,
                Description = "Flying sports hovercraft: red metallic body, cyan headlight blades, twin turbine intakes and a rear wing.",
                Specialization = "Momentum and mobility", GlassTint = new Color(0.72f, 0.82f, 0.95f), GlassRim = new Color(0.8f, 1.4f, 2.4f),
                Theme = new Color(1f, 0.2f, 0.25f), Canopy = new Vector3(0.9f, 1.04f, 1.25f), Stabilize = true, Acquisition = SaucerAcquisition.Event, Amount = 0 },
            new Spec { Id = "saucer_014", Folder = "Saucer_014_PumpkinPhantom", Name = "Pumpkin Phantom", Rarity = SaucerRarity.Mythic, Build = SaucerModels.PumpkinPhantom,
                Description = "Seasonal pumpkin saucer with a glowing carved face, curling vines and a purple-green magic drive.",
                Specialization = "Seasonal fire and supernatural energy", GlassTint = new Color(1f, 0.85f, 0.6f), GlassRim = new Color(1.6f, 0.8f, 2f),
                Theme = new Color(1f, 0.55f, 0.1f), Stabilize = true, Acquisition = SaucerAcquisition.Event, Amount = 0 },
            new Spec { Id = "saucer_015", Folder = "Saucer_015_GenesisCelestial", Name = "Genesis Celestial", Rarity = SaucerRarity.Mythic, Build = SaucerModels.GenesisCelestial,
                Description = "The flagship: iridescent pearl hull, six celestial wings, orbiting energy rings and a crystal reactor.",
                Specialization = "Advanced celestial technology", GlassTint = new Color(0.82f, 0.88f, 1f), GlassRim = new Color(1.2f, 1.1f, 2.6f),
                Theme = new Color(0.75f, 0.7f, 1f), Acquisition = SaucerAcquisition.Achievement, Amount = 0 },
        };

        private static readonly List<string> Report = new List<string>();

        [MenuItem("AlienDefense/Setup/51. Build Galactic Saucer Collection (models, catalog, icons)")]
        private static void Menu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[Saucers] exit Play mode first"); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Debug.Log(Build());
        }

        public static string Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "ABORT: exit Play mode first";
            Report.Clear();
            Directory.CreateDirectory(DataDir);
            Directory.CreateDirectory(PrefabDir);
            Directory.CreateDirectory(IconDir);
            var kit = new SaucerKit();
            var definitions = new List<SaucerDefinition>();
            foreach (Spec spec in Specs)
            {
                GameObject prefab = BuildHull(kit, spec, out int tris, out int materials);
                Material glass = spec.Acquisition == SaucerAcquisition.Default ? null : kit.Glass("Cockpit_" + spec.Folder.Substring(7, 3), spec.GlassTint, spec.GlassRim);
                string path = DataDir + "/" + spec.Folder + ".asset";
                var def = AssetDatabase.LoadAssetAtPath<SaucerDefinition>(path);
                if (def == null) { def = ScriptableObject.CreateInstance<SaucerDefinition>(); AssetDatabase.CreateAsset(def, path); }
                def.EditorSetup(spec.Id, spec.Name, spec.Description, spec.Rarity, definitions.Count, def.Icon, prefab, glass, spec.Canopy, spec.Stabilize,
                    spec.Theme, spec.Specialization, spec.Acquisition, spec.Amount);
                EditorUtility.SetDirty(def);
                definitions.Add(def);
                Report.Add(spec.Id + " " + spec.Name + " (" + spec.Rarity + "): " + tris + " tris, " + materials + " materials");
            }

            var catalog = AssetDatabase.LoadAssetAtPath<SaucerCatalog>(CatalogPath);
            if (catalog == null) { catalog = ScriptableObject.CreateInstance<SaucerCatalog>(); AssetDatabase.CreateAsset(catalog, CatalogPath); }
            catalog.EditorSetup(definitions.ToArray());
            EditorUtility.SetDirty(catalog);
            var meta = AssetDatabase.LoadAssetAtPath<MetaContentCatalog>(MetaContentPath);
            if (meta != null)
            {
                var so = new SerializedObject(meta);
                so.FindProperty("_saucers").objectReferenceValue = catalog;
                so.ApplyModifiedPropertiesWithoutUndo();
                Report.Add("MetaContentCatalog._saucers wired");
            }

            AssetDatabase.SaveAssets();
            Report.Add(MountVisual(UfoCockpitBuilder.PlayerPrefabPath, "ufo"));
            Report.Add(MountVisual(UfoCockpitBuilder.ProfilePrefabPath, null));
            Report.Add(RenderIcons(definitions));
            AssetDatabase.SaveAssets();
            return "[Saucers]\n  " + string.Join("\n  ", Report);
        }

        private static GameObject BuildHull(SaucerKit kit, Spec spec, out int tris, out int materials)
        {
            kit.MeshFolder = SaucerKit.ModelRoot + "/" + spec.Folder;
            Directory.CreateDirectory(kit.MeshFolder);
            SaucerModels.Hull hull = spec.Build(kit);
            try
            {
                foreach (Collider c in hull.Root.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                tris = hull.Triangles;
                materials = hull.Root.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Distinct().Count();
                return PrefabUtility.SaveAsPrefabAsset(hull.Root, PrefabDir + "/PF_" + spec.Folder + ".prefab");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(hull.Root);
            }
        }

        private static string MountVisual(string prefabPath, string modelRootPath)
        {
            GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                Transform model = modelRootPath == null ? contents.transform : contents.transform.Find(modelRootPath);
                if (model == null) return prefabPath + ": model root not found";
                var visual = model.GetComponent<SaucerVisual>();
                if (visual == null) visual = model.gameObject.AddComponent<SaucerVisual>(); // no '??' on Unity objects (fake null)
                var cockpit = model.GetComponentInChildren<UfoCockpitVisual>(true);
                Material glass = AssetDatabase.LoadAssetAtPath<Material>(UfoCockpitBuilder.ArtDir + "/Materials/M_UFO_CockpitGlass.mat");
                visual.EditorSetup(model.Find(BaseHullName), cockpit, glass, UfoCockpitBuilder.MeasureHullCenter(model), UfoCockpitBuilder.CanopyBase);
                PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
                return Path.GetFileName(prefabPath) + ": SaucerVisual on '" + model.name + "' (base hull, cockpit, default glass, hull centre wired)";
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        // ================================================================== icons + review sheets

        /// <summary>Renders the showcase UFO (the real UFO_ProfilePreview prefab with the saucer applied, Full cockpit,
        /// posed pilot) at a fixed elevated three-quarter front view on a transparent background.</summary>
        public static string RenderIcons(List<SaucerDefinition> definitions, int size = 512)
        {
            Directory.CreateDirectory(ReviewDir);
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            var icons = new List<Texture2D>();
            try
            {
                Lights(scene);
                Pose pose = SpawnShowcase(scene);
                foreach (SaucerDefinition def in definitions)
                {
                    Apply(pose, def, 1.2f);
                    Bounds b = Bounds(pose.Root);
                    Texture2D tex = Render(scene, b.center, Quaternion.Euler(24f, 205f, 0f), b.extents.magnitude * 2.45f, 30f, size, size, true);
                    string path = IconDir + "/Icon_" + def.name + ".png";
                    File.WriteAllBytes(path, tex.EncodeToPNG());
                    icons.Add(tex);
                    AssetDatabase.ImportAsset(path);
                    var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                    imp.textureType = TextureImporterType.Sprite;
                    imp.spriteImportMode = SpriteImportMode.Single;
                    imp.alphaIsTransparency = true;
                    imp.mipmapEnabled = false;
                    imp.maxTextureSize = 512;
                    TextureImporterPlatformSettings android = imp.GetPlatformTextureSettings("Android");
                    android.overridden = true;
                    android.maxTextureSize = 256;
                    android.format = TextureImporterFormat.ASTC_6x6;
                    imp.SetPlatformTextureSettings(android);
                    imp.SaveAndReimport();
                    def.EditorSetIcon(AssetDatabase.LoadAssetAtPath<Sprite>(path));
                    EditorUtility.SetDirty(def);
                }

                Sheet(icons, 5, size / 2, ReviewDir + "/Saucer_Icons_15.png", new Color(0.07f, 0.09f, 0.16f));

                // same scale + camera for the 15 hulls: the collection sheet; gameplay pitch / distance: the gameplay sheet
                var collection = new List<Texture2D>();
                var gameplay = new List<Texture2D>();
                var cockpits = new List<Texture2D>();
                Vector3 c = pose.Root.transform.position + Vector3.up * -0.55f;
                foreach (SaucerDefinition def in definitions)
                {
                    Apply(pose, def, 2.2f);
                    collection.Add(Render(scene, c, Quaternion.Euler(18f, 205f, 0f), 3.6f, 30f, 360, 300, false));
                    gameplay.Add(Render(scene, c, Quaternion.Euler(52f, 180f, 0f), 7.5f, 40f, 240, 240, false));
                    cockpits.Add(Render(scene, c + Vector3.up * 0.15f, Quaternion.Euler(20f, 200f, 0f), 1.5f, 30f, 240, 240, false));
                }

                Sheet(collection, 5, 360, ReviewDir + "/Saucer_Collection_15.png", new Color(0.12f, 0.15f, 0.22f), 300);
                Sheet(gameplay, 5, 240, ReviewDir + "/Saucer_Gameplay_Comparison.png", new Color(0.3f, 0.36f, 0.3f));
                Sheet(cockpits, 5, 240, ReviewDir + "/Saucer_Cockpit_Comparison.png", new Color(0.12f, 0.15f, 0.22f));
                foreach (Texture2D t in collection.Concat(gameplay).Concat(cockpits)) UnityEngine.Object.DestroyImmediate(t);
            }
            finally
            {
                foreach (Texture2D t in icons) UnityEngine.Object.DestroyImmediate(t);
                EditorSceneManager.CloseScene(scene, true);
            }

            return "icons: " + definitions.Count + " rendered to " + IconDir + " (512 master, transparent, assigned); review sheets in " + ReviewDir;
        }

        public sealed class Pose
        {
            public GameObject Root;
            public SaucerVisual Visual;
            public UfoCockpitVisual Cockpit;
        }

        public static void Lights(Scene scene)
        {
            var key = new GameObject("Key");
            SceneManager.MoveGameObjectToScene(key, scene);
            key.transform.rotation = Quaternion.Euler(42f, 150f, 0f);
            var l = key.AddComponent<Light>();
            l.type = LightType.Directional;
            l.intensity = 1.35f;
            l.color = new Color(1f, 0.97f, 0.93f);
        }

        public static Pose SpawnShowcase(Scene scene)
        {
            var pivot = new GameObject("Pivot");
            SceneManager.MoveGameObjectToScene(pivot, scene);
            pivot.transform.position = new Vector3(0f, 0f, 0f);
            pivot.transform.localScale = Vector3.one * 2.55f;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(UfoCockpitBuilder.ProfilePrefabPath), scene);
            go.transform.SetParent(pivot.transform, false);
            go.transform.localRotation = Quaternion.identity;
            var pose = new Pose { Root = pivot, Visual = go.GetComponent<SaucerVisual>(), Cockpit = go.GetComponentInChildren<UfoCockpitVisual>(true) };
            pose.Cockpit.ApplyDetail(UfoCockpitVisual.Detail.Full);
            Animator a = pose.Cockpit.Pilot.Animator;
            a.runtimeAnimatorController.animationClips.First(c => c.name == "Piloting").SampleAnimation(a.gameObject, 4f);
            return pose;
        }

        public static void Apply(Pose pose, SaucerDefinition def, float time)
        {
            pose.Visual.Apply(def, true);
            if (pose.Visual.HullInstance == null) return;
            foreach (SaucerPartAnimator anim in pose.Visual.HullInstance.GetComponentsInChildren<SaucerPartAnimator>(true)) anim.Evaluate(time);
            foreach (ParticleSystem ps in pose.Visual.HullInstance.GetComponentsInChildren<ParticleSystem>(true)) ps.Simulate(time, false, true, true);
        }

        public static Bounds Bounds(GameObject root)
        {
            Renderer[] rs = root.GetComponentsInChildren<Renderer>().Where(r => r.enabled && !r.forceRenderingOff && !(r is ParticleSystemRenderer)).ToArray();
            Bounds b = rs[0].bounds;
            foreach (Renderer r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        public static Texture2D Render(Scene scene, Vector3 target, Quaternion rot, float distance, float fov, int w, int h, bool transparent)
        {
            var go = new GameObject("IconCam");
            SceneManager.MoveGameObjectToScene(go, scene);
            var cam = go.AddComponent<Camera>();
            cam.scene = scene;
            cam.fieldOfView = fov;
            cam.nearClipPlane = 0.02f;
            cam.farClipPlane = 100f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = transparent ? new Color(0f, 0f, 0f, 0f) : new Color(0.12f, 0.15f, 0.22f, 1f);
            go.transform.rotation = rot;
            go.transform.position = target - rot * Vector3.forward * distance;
            var rt = new RenderTexture(w * 2, h * 2, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            var big = new Texture2D(w * 2, h * 2, TextureFormat.RGBA32, false);
            big.ReadPixels(new UnityEngine.Rect(0, 0, w * 2, h * 2), 0, 0);
            big.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(go);
            // 2x2 supersample down to the target size (clean edges without MSAA)
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color[] src = big.GetPixels();
            var dst = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = x * 2 + y * 2 * w * 2;
                Color c = src[i] + src[i + 1] + src[i + w * 2] + src[i + w * 2 + 1];
                dst[x + y * w] = c * 0.25f;
            }

            tex.SetPixels(dst);
            tex.Apply();
            UnityEngine.Object.DestroyImmediate(big);
            return tex;
        }

        public static void Sheet(List<Texture2D> tiles, int columns, int cellW, string path, Color background, int cellH = -1)
        {
            if (cellH < 0) cellH = cellW;
            int rows = Mathf.CeilToInt(tiles.Count / (float)columns);
            int gap = 8;
            int w = columns * cellW + (columns + 1) * gap, h = rows * cellH + (rows + 1) * gap;
            var sheet = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = background;
            sheet.SetPixels(px);
            for (int t = 0; t < tiles.Count; t++)
            {
                int col = t % columns, row = rows - 1 - t / columns;
                int ox = gap + col * (cellW + gap), oy = gap + row * (cellH + gap);
                Texture2D tile = tiles[t];
                for (int y = 0; y < cellH; y++)
                for (int x = 0; x < cellW; x++)
                {
                    Color c = tile.GetPixelBilinear((x + 0.5f) / cellW, (y + 0.5f) / cellH);
                    Color bg = sheet.GetPixel(ox + x, oy + y);
                    sheet.SetPixel(ox + x, oy + y, Color.Lerp(bg, new Color(c.r, c.g, c.b, 1f), c.a));
                }
            }

            sheet.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, sheet.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(sheet);
        }
    }
}
