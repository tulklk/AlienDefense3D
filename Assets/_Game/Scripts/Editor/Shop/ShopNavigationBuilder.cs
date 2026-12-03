using System.Collections.Generic;
using System.IO;
using System.Linq;
using AlienDefense.Shop;
using AlienDefense.UI.Shop;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.EditorTools.Shop
{
    /// <summary>AlienDefense/Setup/57. Apply Shop Navigation (user icons). Restyles the Shop's bottom category bar after
    /// the user's reference: chunky rounded tabs (thick dark outline, glossy face, darker bottom lip; orange when
    /// selected), a big icon over a bold two-line label, the red "!" badge on the corner, and the Back button as a
    /// tab with a white arrow. Icons are the ones the user supplied in Assets/_Game/Art/Shop/NavigationBar/Icon (only their
    /// import settings are touched: sprite, no mipmaps, 512 max / 256 ASTC on Android). Tab backgrounds are painted
    /// here (Art/UI/ShopV2/Nav/NavTab_*.png); the older Tab_* files are kept. Idempotent; refuses in Play mode.
    /// Menu 55 calls Apply() at its end so its procedural icons never replace the user's.</summary>
    public static class ShopNavigationBuilder
    {
        private const string ScenePath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        public const string IconDir = "Assets/_Game/Art/Shop/NavigationBar/Icon";
        public const string TabDir = "Assets/_Game/Art/UI/ShopV2/Nav";

        /// <summary>The user's icon file for each ShopCategory, in enum order (ConstructionQueue, CampaignPacks, Vip,
        /// WeeklyMonthlyCards, ResourcePacks, Crystals, SpecialOffers).</summary>
        public static readonly string[] CategoryIcons = { "2", "6", "1", "3", "5", "8", "4" };
        public const string BackIcon = "7";

        private static readonly string[] Labels = { "Construction\nQueue", "Campaign\nPacks", "Premium", "Weekly/Monthly\nCards", "Resources\nPacks", "Crystals", "Special\nOffers" };

        /// <summary>Visual order of the bar (the reference): Construction Queue, Special Offers, then the rest.</summary>
        private static readonly ShopCategory[] BarOrder =
        {
            ShopCategory.ConstructionQueue, ShopCategory.SpecialOffers, ShopCategory.CampaignPacks, ShopCategory.Vip,
            ShopCategory.WeeklyMonthlyCards, ShopCategory.ResourcePacks, ShopCategory.Crystals,
        };

        [MenuItem("AlienDefense/Setup/57. Apply Shop Navigation (user icons)")]
        private static void Menu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[ShopNav] exit Play mode first"); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Debug.Log(Apply());
        }

        public static string Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "ABORT: exit Play mode first";
            var report = new List<string> { "[ShopNav]" };
            var icons = new Dictionary<string, Sprite>();
            foreach (string key in CategoryIcons.Concat(new[] { BackIcon }))
            {
                Sprite s = ImportIcon(IconDir + "/" + key + ".png");
                if (s == null) return "ABORT: missing user icon " + IconDir + "/" + key + ".png";
                icons[key] = s;
            }

            Sprite normal = PaintTab("NavTab_Normal", new Color(0.36f, 0.68f, 1f), new Color(0.16f, 0.47f, 0.95f), new Color(0.08f, 0.3f, 0.75f));
            Sprite selected = PaintTab("NavTab_Selected", new Color(1f, 0.82f, 0.3f), new Color(1f, 0.58f, 0.12f), new Color(0.88f, 0.38f, 0.05f));
            Sprite pressed = PaintTab("NavTab_Pressed", new Color(0.22f, 0.5f, 0.9f), new Color(0.1f, 0.34f, 0.78f), new Color(0.05f, 0.2f, 0.55f));
            report.Add("  icons imported (512 / Android 256 ASTC), tabs painted " + TabDir + "/NavTab_*.png");

            if (EditorSceneManager.GetActiveScene().path != ScenePath) EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            ShopScreenView view = Object.FindObjectsByType<ShopScreenView>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .OrderByDescending(v => v.CategoryButtons != null ? v.CategoryButtons.Count(x => x != null) : 0).FirstOrDefault();
            if (view == null || view.CategoryButtons == null || view.CategoryButtons.Length == 0) return "ABORT: MainMenu Shop category bar not found";

            ShopCategoryButtonView[] buttons = EnsureAllTabs(view, report);
            for (int i = 0; i < buttons.Length && i < CategoryIcons.Length; i++)
            {
                StyleTab(buttons[i], icons[CategoryIcons[i]], Labels[i], normal, selected, pressed);
            }

            // sibling order = what the player sees
            for (int i = 0; i < BarOrder.Length; i++)
            {
                int index = (int)BarOrder[i];
                if (index < buttons.Length && buttons[index] != null) buttons[index].transform.SetSiblingIndex(i);
            }

            StyleBack(view.BackButton, icons[BackIcon], normal, pressed);
            if (view.CategoryScroll != null && view.CategoryScroll.content != null)
            {
                var layout = view.CategoryScroll.content.GetComponent<HorizontalLayoutGroup>();
                if (layout != null) layout.spacing = 14f;
            }

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            report.Add("  " + buttons.Length + " tabs restyled (VIP label -> Premium, Special Offers second) + Back tab with the white arrow");
            return string.Join("\n", report);
        }

        /// <summary>One tab per ShopCategory, indexed by the enum: a missing one (Special Offers) is cloned from the
        /// first tab and appended to the view's array.</summary>
        private static ShopCategoryButtonView[] EnsureAllTabs(ShopScreenView view, List<string> report)
        {
            int count = System.Enum.GetValues(typeof(ShopCategory)).Length;
            ShopCategoryButtonView[] buttons = view.CategoryButtons;
            if (buttons.Length >= count) return buttons;
            var so = new SerializedObject(view);
            SerializedProperty array = so.FindProperty("_categoryButtons");
            ShopCategoryButtonView template = buttons[0];
            for (int i = buttons.Length; i < count; i++)
            {
                ShopCategoryButtonView clone = Object.Instantiate(template, template.transform.parent);
                clone.name = "Btn_" + (ShopCategory)i;
                clone.SetBadge(false);
                array.InsertArrayElementAtIndex(i);
                array.GetArrayElementAtIndex(i).objectReferenceValue = clone;
                report.Add("  created tab " + clone.name);
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            return view.CategoryButtons;
        }

        private static void StyleTab(ShopCategoryButtonView b, Sprite icon, string label, Sprite normal, Sprite selected, Sprite pressed)
        {
            if (b == null) return;
            var so = new SerializedObject(b);
            so.FindProperty("_normalSprite").objectReferenceValue = normal;
            so.FindProperty("_selectedSprite").objectReferenceValue = selected;
            so.FindProperty("_pressedSprite").objectReferenceValue = pressed;
            so.FindProperty("_labelColor").colorValue = Color.white;
            so.FindProperty("_selectedLabelColor").colorValue = Color.white;
            so.FindProperty("_selectedIconScale").floatValue = 1.1f;
            so.ApplyModifiedPropertiesWithoutUndo();

            if (b.transform.Find("Background")?.GetComponent<Image>() is Image bg)
            {
                bg.sprite = normal;
                bg.type = Image.Type.Sliced;
            }

            // big icon in the upper part, slightly over the top edge like the reference
            if (b.transform.Find("IconRoot") is RectTransform iconRoot)
            {
                iconRoot.anchorMin = iconRoot.anchorMax = new Vector2(0.5f, 1f);
                iconRoot.pivot = new Vector2(0.5f, 1f);
                iconRoot.anchoredPosition = new Vector2(0f, 10f); // pokes a little over the top edge (the bar's mask leaves 12 px)
                iconRoot.sizeDelta = new Vector2(178f, 146f);
                if (iconRoot.Find("Icon")?.GetComponent<Image>() is Image img)
                {
                    img.sprite = icon;
                    img.preserveAspect = true;
                    img.raycastTarget = false;
                }
            }

            if (b.transform.Find("Label") is RectTransform labelRt && labelRt.GetComponent<TMP_Text>() is TMP_Text text)
            {
                labelRt.anchorMin = labelRt.anchorMax = new Vector2(0.5f, 0f);
                labelRt.pivot = new Vector2(0.5f, 0f);
                labelRt.anchoredPosition = new Vector2(0f, 14f);
                labelRt.sizeDelta = new Vector2(188f, 66f);
                text.text = label;
                text.enableAutoSizing = true;
                text.fontSizeMin = 18f;
                text.fontSizeMax = label.Contains("/") ? 26f : 33f;
                text.alignment = TextAlignmentOptions.Bottom;
                text.lineSpacing = -18f;
                text.color = Color.white;
                text.raycastTarget = false;
            }

            if (b.transform.Find("Badge") is RectTransform badge)
            {
                badge.anchoredPosition = new Vector2(-6f, -2f);
                badge.sizeDelta = new Vector2(62f, 62f);
            }

            if (b.transform.Find("Glow") is RectTransform glow) glow.sizeDelta = new Vector2(40f, 40f);
            if (b.GetComponent<LayoutElement>() is LayoutElement le)
            {
                le.preferredWidth = 200f;
                le.preferredHeight = 190f;
            }
        }

        private static void StyleBack(Button back, Sprite arrow, Sprite normal, Sprite pressed)
        {
            if (back == null) return;
            if (back.GetComponent<Image>() is Image bg)
            {
                bg.sprite = normal;
                bg.type = Image.Type.Sliced;
            }

            back.transition = Selectable.Transition.SpriteSwap;
            SpriteState states = back.spriteState;
            states.pressedSprite = pressed;
            states.highlightedSprite = null;
            states.selectedSprite = null;
            back.spriteState = states;
            if (back.transform.Find("Arrow") is RectTransform a && a.GetComponent<Image>() is Image img)
            {
                img.sprite = arrow;
                img.preserveAspect = true;
                img.raycastTarget = false;
                a.anchorMin = a.anchorMax = new Vector2(0.5f, 0.5f); // fixed size: a stretched rect made the arrow spill out of the tab
                a.pivot = new Vector2(0.5f, 0.5f);
                a.sizeDelta = new Vector2(132f, 112f);
                a.anchoredPosition = new Vector2(0f, 8f);
            }
        }

        // ================================================================== art

        private static Sprite ImportIcon(string path)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) return null;
            bool dirty = imp.textureType != TextureImporterType.Sprite || imp.mipmapEnabled || imp.maxTextureSize != 512 || !imp.alphaIsTransparency;
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.maxTextureSize = 512; // the source PNGs are ~1250 px; the tab shows them at ~150 px
            TextureImporterPlatformSettings android = imp.GetPlatformTextureSettings("Android");
            if (!android.overridden || android.maxTextureSize != 256 || android.format != TextureImporterFormat.ASTC_6x6)
            {
                android.overridden = true;
                android.maxTextureSize = 256;
                android.format = TextureImporterFormat.ASTC_6x6;
                imp.SetPlatformTextureSettings(android);
                dirty = true;
            }

            if (dirty) imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        /// <summary>Chunky tab: thick dark navy outline, glossy upper face, darker bottom lip (the 3D edge).</summary>
        private static Sprite PaintTab(string name, Color top, Color face, Color lip)
        {
            const int n = 256;
            const float radius = 44f, outline = 9f;
            var outlineColor = new Color(0.04f, 0.07f, 0.2f, 1f);
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float half = n * 0.5f - 2f;
                float dx = Mathf.Max(Mathf.Abs(x + 0.5f - n * 0.5f) - (half - radius), 0f);
                float dy = Mathf.Max(Mathf.Abs(y + 0.5f - n * 0.5f) - (half - radius), 0f);
                float d = Mathf.Sqrt(dx * dx + dy * dy) - radius; // < 0 inside the outer edge
                float v = (y + 0.5f) / n; // 0 bottom .. 1 top
                Color c;
                if (d > 0f)
                {
                    c = new Color(0f, 0f, 0f, 0f);
                }
                else if (-d < outline)
                {
                    c = outlineColor;
                }
                else
                {
                    float inner = -d - outline; // distance inside the outline
                    bool lipZone = v < 0.2f;
                    c = lipZone ? lip : Color.Lerp(face, top, Mathf.SmoothStep(0.2f, 1f, v));
                    if (!lipZone && v < 0.24f) c = Color.Lerp(lip, c, (v - 0.2f) / 0.04f); // soft lip edge
                    if (v > 0.6f && inner > 6f) c = Color.Lerp(c, Color.white, 0.12f * Mathf.InverseLerp(0.6f, 0.95f, v)); // gloss
                    if (inner < 5f) c = Color.Lerp(c, Color.Lerp(top, Color.white, 0.45f), (1f - inner / 5f) * (v > 0.2f ? 0.55f : 0.2f)); // inner bevel
                }

                c.a *= Mathf.Clamp01(-d + 0.5f);
                px[x + y * n] = c;
            }

            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            tex.Apply();
            string path = TabDir + "/" + name + ".png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.maxTextureSize = 256;
            imp.spriteBorder = new Vector4(64f, 64f, 64f, 64f);
            TextureImporterPlatformSettings android = imp.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = 256;
            android.format = TextureImporterFormat.ASTC_6x6;
            imp.SetPlatformTextureSettings(android);
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
