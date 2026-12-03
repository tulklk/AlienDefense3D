using System.IO;
using AlienDefense.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.EditorTools
{
    /// <summary>Victory celebration VFX (2026-11-14): animated golden rays + breathing aura behind the "Victory!"
    /// banner, sparkles, side fireworks and the Next glow, driven at runtime by <see cref="VictoryCelebrationView"/>.
    ///
    /// Applied to the existing victory panel in place (menu below, Levels 1-4) so nothing else in the battle UI is
    /// rebuilt, and also called at the end of every victory-panel Build - a full Battle UI rebuild keeps it.
    /// Victory only: the defeat panel keeps its plain toxic haze.</summary>
    internal static partial class VictoryPanelBuilder
    {
        private const string FxAtlasPath = GeneratedTextureDir + "/T_VictoryFxAtlas.png";
        private static readonly string[] CelebrationLevels =
        {
            "Assets/_Game/Scenes/Levels/Level_01.unity",
            "Assets/_Game/Scenes/Levels/Level_02.unity",
            "Assets/_Game/Scenes/Levels/Level_03.unity",
            "Assets/_Game/Scenes/Levels/Level_04.unity",
        };

        [MenuItem("AlienDefense/Setup/HUD/Battle UI/Apply Victory Celebration VFX (Levels 1-4)")]
        internal static void ApplyCelebrationToLevels()
        {
            if (EditorApplication.isPlaying || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            string current = EditorSceneManager.GetActiveScene().path;
            var report = new System.Text.StringBuilder("[VictoryCelebration]\n");
            foreach (string path in CelebrationLevels)
            {
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                VictoryPanelView view = FindVictoryView();
                VictoryCelebrationView celebration = view != null ? ApplyCelebration(view) : null;
                report.AppendLine(path + ": " + (celebration != null ? "applied" : "NO victory panel"));
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }

            if (!string.IsNullOrEmpty(current))
            {
                EditorSceneManager.OpenScene(current, OpenSceneMode.Single);
            }

            Debug.Log(report.ToString());
        }

        private static VictoryPanelView FindVictoryView()
        {
            var controller = Object.FindAnyObjectByType<GameStateUIController>(FindObjectsInactive.Include);
            if (controller == null)
            {
                return null;
            }

            var so = new SerializedObject(controller);
            return so.FindProperty("_victoryPanelView").objectReferenceValue as VictoryPanelView;
        }

        /// <summary>Re-runnable: replaces its own objects each time, keeps the panel, its content and its wiring.</summary>
        internal static VictoryCelebrationView ApplyCelebration(VictoryPanelView view)
        {
            Transform root = view.transform;
            var vfx = root.Find("VictoryVFX") as RectTransform;
            var main = root.Find("MainPanel") as RectTransform;
            var next = root.Find("NextButton") as RectTransform;
            if (vfx == null || main == null)
            {
                Debug.LogError("[VictoryCelebration] " + root.name + " has no VictoryVFX / MainPanel - rebuild the battle UI first.");
                return null;
            }

            Texture2D atlas = CreateFxAtlas();

            // ---- Behind the panel: aura + two counter-rotating ray fans, centred on the "Victory!" banner
            float bannerY = main.anchoredPosition.y + main.rect.height * (0.5f - BannerCentreY);
            vfx.anchoredPosition = new Vector2(main.anchoredPosition.x, bannerY);
            DestroyChild(vfx, "LightRays"); // the old static ray sprite
            DestroyChild(vfx, "RaysSoft");
            DestroyChild(vfx, "RaysMain");
            if (vfx.GetComponent<Canvas>() == null)
            {
                vfx.gameObject.AddComponent<Canvas>(); // nested canvas: its per-frame animation never re-batches the panel
            }

            Image aura = vfx.Find("GoldenGlow") != null ? vfx.Find("GoldenGlow").GetComponent<Image>() : null;
            if (aura != null)
            {
                aura.raycastTarget = false;
                aura.rectTransform.sizeDelta = new Vector2(1050f, 1050f);
                aura.color = new Color(1f, 0.8f, 0.34f, 0.85f);
                aura.transform.SetAsFirstSibling();
            }

            VictoryRaysGraphic soft = MakeRays(vfx, "RaysSoft", 1700f, 14, 0.72f, 6.5f,
                new Color(1f, 0.95f, 0.72f, 0.42f), new Color(1f, 0.86f, 0.45f, 0f), 31);
            VictoryRaysGraphic rays = MakeRays(vfx, "RaysMain", 1420f, 12, 0.62f, 11f,
                new Color(1f, 0.85f, 0.36f, 0.8f), new Color(1f, 0.72f, 0.2f, 0f), 7);

            // ---- In front of the panel art, behind Next and the popups: fireworks + sparkles
            DestroyChild(root, "CelebrationFX");
            DestroyChild(root, "NextGlow");
            var fx = new GameObject("CelebrationFX", typeof(RectTransform), typeof(Canvas));
            fx.layer = root.gameObject.layer;
            fx.transform.SetParent(root, false);
            Stretch((RectTransform)fx.transform);
            fx.transform.SetSiblingIndex(main.GetSiblingIndex() + 1);

            var sparkleArea = new GameObject("SparkleArea", typeof(RectTransform));
            sparkleArea.layer = root.gameObject.layer;
            sparkleArea.transform.SetParent(fx.transform, false);
            // the banner and the air above it - never down over the level line, the podium or the rewards
            Place((RectTransform)sparkleArea.transform, new Vector2(0.5f, 0.5f),
                new Vector2(main.anchoredPosition.x, bannerY + 110f), new Vector2(main.rect.width + 60f, 340f));
            ((RectTransform)sparkleArea.transform).pivot = new Vector2(0.5f, 0.5f);

            Image nextGlow = null;
            if (next != null)
            {
                var glow = new GameObject("NextGlow", typeof(RectTransform), typeof(Image));
                glow.layer = root.gameObject.layer;
                glow.transform.SetParent(root, false);
                var rect = (RectTransform)glow.transform;
                rect.anchorMin = next.anchorMin;
                rect.anchorMax = next.anchorMax;
                rect.pivot = next.pivot;
                rect.anchoredPosition = next.anchoredPosition;
                rect.sizeDelta = new Vector2(next.sizeDelta.x * 1.6f, next.sizeDelta.y * 1.5f);
                nextGlow = glow.GetComponent<Image>();
                nextGlow.sprite = LoadOrCreateGlow();
                nextGlow.color = new Color(0.55f, 0.95f, 1f, 1f);
                nextGlow.raycastTarget = false;
                glow.transform.SetSiblingIndex(next.GetSiblingIndex()); // right behind the button
            }

            VictoryCelebrationView celebration = root.GetComponent<VictoryCelebrationView>();
            if (celebration == null)
            {
                celebration = root.gameObject.AddComponent<VictoryCelebrationView>();
            }

            celebration.EditorSetup(rays, soft, aura, (RectTransform)sparkleArea.transform, (RectTransform)fx.transform,
                main, nextGlow, atlas);
            EditorUtility.SetDirty(celebration);

            var so = new SerializedObject(view);
            so.FindProperty("_celebration").objectReferenceValue = celebration;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(view);
            EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
            return celebration;
        }

        private static VictoryRaysGraphic MakeRays(Transform parent, string name, float size, int count, float shortLength,
            float width, Color rootColor, Color tipColor, int seed)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(VictoryRaysGraphic));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            Place((RectTransform)go.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
            var rays = go.GetComponent<VictoryRaysGraphic>();
            rays.EditorSetup(count, shortLength, width, rootColor, tipColor, seed);
            return rays;
        }

        private static void DestroyChild(Transform parent, string name)
        {
            Transform child = parent.Find(name);
            while (child != null)
            {
                Object.DestroyImmediate(child.gameObject);
                child = parent.Find(name);
            }
        }

        // ------------------------------------------------------------------ atlas

        /// <summary>One 256 x 256 white-with-alpha texture holding every particle shape (cells defined by
        /// VictoryCelebrationView): soft glow, ring, 4-point star, twinkle dot, and a spark streak whose bright head
        /// points along +x. Colour comes from the images, so one texture serves every colour - one batch.</summary>
        private static Texture2D CreateFxAtlas()
        {
            const int size = 256;
            var pixels = new Color32[size * size];
            Paint(pixels, size, VictoryCelebrationView.GlowCell, (u, v) =>
            {
                float d = Radius(u, v);
                return Mathf.Pow(Mathf.Clamp01(1f - d), 2.2f);
            });
            Paint(pixels, size, VictoryCelebrationView.RingCell, (u, v) =>
            {
                float d = Radius(u, v);
                float ring = Mathf.Exp(-Mathf.Pow((d - 0.8f) / 0.08f, 2f));
                return Mathf.Clamp01(ring + 0.12f * Mathf.Pow(Mathf.Clamp01(1f - d), 2f));
            });
            Paint(pixels, size, VictoryCelebrationView.StarCell, (u, v) =>
            {
                float dx = Mathf.Abs(u - 0.5f) * 2f, dy = Mathf.Abs(v - 0.5f) * 2f;
                float core = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) * 1.6f), 2f);
                float armX = Mathf.Pow(Mathf.Clamp01(1f - dx), 4f) * Mathf.Clamp01(1f - dy * 7f);
                float armY = Mathf.Pow(Mathf.Clamp01(1f - dy), 4f) * Mathf.Clamp01(1f - dx * 7f);
                return Mathf.Max(core, Mathf.Max(armX, armY));
            });
            Paint(pixels, size, VictoryCelebrationView.DotCell, (u, v) => Mathf.Pow(Mathf.Clamp01(1f - Radius(u, v)), 1.6f));
            Paint(pixels, size, VictoryCelebrationView.StreakCell, (u, v) =>
            {
                float across = Mathf.Abs(v - 0.5f) * 2f;
                float width = 0.4f + 0.5f * u; // thicker toward the head
                float profile = Mathf.Pow(Mathf.Clamp01(1f - across / width), 1.5f);
                float along = Mathf.Pow(u, 1.4f) * Mathf.Clamp01((1f - u) * 10f);
                return profile * along;
            });

            EnsureFolder(GeneratedTextureDir);
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.SetPixels32(pixels);
            texture.Apply();
            File.WriteAllBytes(FxAtlasPath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(FxAtlasPath, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(FxAtlasPath);
            importer.textureType = TextureImporterType.Default;
            importer.alphaIsTransparency = true;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed; // soft gradients; 256 KB
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(FxAtlasPath);
        }

        private static float Radius(float u, float v)
        {
            float dx = u - 0.5f, dy = v - 0.5f;
            return Mathf.Sqrt(dx * dx + dy * dy) * 2f;
        }

        /// <summary>Fills one cell; 2 px of transparent padding keep bilinear sampling from bleeding between cells.</summary>
        private static void Paint(Color32[] pixels, int size, RectInt cell, System.Func<float, float, float> alpha)
        {
            const int pad = 2;
            for (int y = cell.y; y < cell.yMax; y++)
            {
                for (int x = cell.x; x < cell.xMax; x++)
                {
                    float u = (x - cell.x - pad + 0.5f) / (cell.width - pad * 2f);
                    float v = (y - cell.y - pad + 0.5f) / (cell.height - pad * 2f);
                    float a = u < 0f || u > 1f || v < 0f || v > 1f ? 0f : Mathf.Clamp01(alpha(u, v));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
        }
    }
}
