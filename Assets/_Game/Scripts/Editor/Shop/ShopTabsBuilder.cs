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
    /// <summary>AlienDefense/Setup/59. Apply Shop Tab Content (user art). Restyles the Shop tabs after the user's
    /// reference pictures with the art the user supplied in Assets/_Game/Art/Shop:
    /// - Crystals: the six pack pictures (Crystals/01..06), a 2-column grid of starry tiles, the real "x2 1st time"
    ///   first-purchase badge (ShopItemData.FirstPurchaseDouble) as an orange starburst, the bonus banner;
    /// - Resource Packs: the six existing packs get their chest pictures (ResourcePackage/01..05, 08), larger;
    /// - Weekly/Monthly: Combat Monthly uses WeeklyMonthly/1.png as its whole card background;
    /// - Premium: "VIP Account" -> "Premium";
    /// - Special Offers: the new category (ShopCategory.SpecialOffers) shows the user's banner with a "coming soon"
    ///   showcase - no product, no price until the user approves one (user decision 2026-11-29).
    /// No new product, price, perk or value claim is created; value ribbons / countdowns stay hidden by the catalog
    /// policy. Only the art's import settings are touched. Idempotent; refuses in Play mode. Run after 57.</summary>
    public static class ShopTabsBuilder
    {
        private const string ScenePath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        private const string ArtRoot = "Assets/_Game/Art/Shop";
        private const string DataDir = "Assets/_Game/Data/Shop";
        private const string PrefabDir = "Assets/_Game/Prefabs/UI/Shop";
        private const string GenDir = "Assets/_Game/Art/UI/ShopV2/Card";
        private const string KitGray = "Assets/_Game/Art/UI/Kit/Kit_Button_Gray.png";

        private static readonly Dictionary<string, string> CrystalArt = new Dictionary<string, string>
        {
            { "Crystal160", "Crystals/01_small_gem_pack" }, { "Crystal1000", "Crystals/02_medium_gem_pack" },
            { "Crystal2400", "Crystals/03_gem_crate" }, { "Crystal5000", "Crystals/04_gem_treasure_chest" },
            { "Crystal13000", "Crystals/05_gem_vault" }, { "Crystal28000", "Crystals/06_ufo_gem_pack" },
        };

        private static readonly Dictionary<string, string> ResourceArt = new Dictionary<string, string>
        {
            { "CityConstructionPack", "ResourcePackage/01_city_construction" }, { "TowerWrenchPack", "ResourcePackage/02_tower_wrench" },
            { "VoltDripPack", "ResourcePackage/03_volt_drip" }, { "EvolutionCoinsPack", "ResourcePackage/04_evolution_coins" },
            { "BaseCardsPack", "ResourcePackage/05_base_cards" }, { "CityLifelinePack", "ResourcePackage/08_city_lifeline" },
        };

        private static readonly Dictionary<string, string> PrivilegeArt = new Dictionary<string, string>
        {
            { "CombatMonthly", "WeeklyMonthly/1" },
        };

        [MenuItem("AlienDefense/Setup/59. Apply Shop Tab Content (user art)")]
        private static void Menu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[ShopTabs] exit Play mode first"); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Debug.Log(Apply());
        }

        public static string Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "ABORT: exit Play mode first";
            var report = new List<string> { "[ShopTabs]" };
            Directory.CreateDirectory(GenDir);

            // ---- import + data
            int items = 0;
            items += AssignArt(CrystalArt, 256);
            items += AssignArt(ResourceArt, 256);
            items += AssignArt(PrivilegeArt, 1024);
            Sprite offerBanner = Import(ArtRoot + "/SpecialOffer/1.png", 1024);
            Sprite bannerGems = Import(ArtRoot + "/Crystals/06_ufo_gem_pack.png", 256);
            report.Add("  " + items + " packs now use the user's art");

            Sprite tile = SpaceTile();
            Sprite burst = Starburst();

            // ---- prefabs
            report.Add(EditCrystalCard(tile, burst));
            report.Add(EditResourceCard());
            report.Add(EditPrivilegeCard());

            // ---- scene
            if (EditorSceneManager.GetActiveScene().path != ScenePath) EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            ShopScreenView view = Object.FindObjectsByType<ShopScreenView>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .OrderByDescending(v => v.CategoryButtons != null ? v.CategoryButtons.Count(x => x != null) : 0).FirstOrDefault();
            if (view == null) return "ABORT: MainMenu Shop not found";
            report.Add(EditCrystalTab(view, bannerGems));
            report.Add(EditVip(view));
            report.Add(BuildSpecialOffers(view, offerBanner));
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            return string.Join("\n", report);
        }

        // ================================================================== data

        private static int AssignArt(Dictionary<string, string> map, int androidMax)
        {
            int n = 0;
            foreach (KeyValuePair<string, string> kv in map)
            {
                var item = AssetDatabase.LoadAssetAtPath<ShopItemData>(DataDir + "/" + kv.Key + ".asset");
                Sprite art = Import(ArtRoot + "/" + kv.Value + ".png", androidMax);
                if (item == null || art == null) continue;
                var so = new SerializedObject(item);
                so.FindProperty("_art").objectReferenceValue = art;
                so.FindProperty("_secondaryArt").objectReferenceValue = null;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(item);
                n++;
            }

            return n;
        }

        private static Sprite Import(string path, int androidMax)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) return null;
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.maxTextureSize = 2048;
            TextureImporterPlatformSettings android = imp.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = androidMax;
            android.format = TextureImporterFormat.ASTC_6x6;
            imp.SetPlatformTextureSettings(android);
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        // ================================================================== crystals

        private static string EditCrystalCard(Sprite tile, Sprite burst)
        {
            string path = PrefabDir + "/ShopCrystalPackCard.prefab";
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var rt = (RectTransform)root.transform;
                rt.sizeDelta = new Vector2(489f, 380f);
                if (root.GetComponent<LayoutElement>() is LayoutElement le)
                {
                    le.preferredWidth = 489f;
                    le.preferredHeight = 380f;
                }

                if (root.transform.Find("Background")?.GetComponent<Image>() is Image bg)
                {
                    bg.sprite = tile;
                    bg.type = Image.Type.Simple;
                    bg.color = Color.white;
                }

                Place(root.transform.Find("Art"), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(270f, 200f));
                if (root.transform.Find("Art")?.GetComponent<Image>() is Image art) art.preserveAspect = true;
                // amount with the crossed-out normal amount right of it while the first-purchase bonus is on
                Place(root.transform.Find("Amount"), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -212f), new Vector2(210f, 64f));
                Style(root.transform.Find("Amount"), 56f, TextAlignmentOptions.Center, null);
                Place(root.transform.Find("OldAmount"), new Vector2(0.5f, 1f), new Vector2(0f, 1f), new Vector2(80f, -224f), new Vector2(150f, 44f));
                Style(root.transform.Find("OldAmount"), 34f, TextAlignmentOptions.Left, new Color(0.82f, 0.86f, 0.95f));
                Transform name = root.transform.Find("Name");
                if (name != null) name.gameObject.SetActive(false); // the reference shows amount + price only
                Place(root.transform.Find("PriceBar"), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(430f, 78f));
                if (root.transform.Find("PriceBar")?.GetComponent<Image>() is Image bar) bar.color = new Color(0.04f, 0.14f, 0.36f, 0.55f);
                Style(root.transform.Find("PriceBar/Price"), 46f, TextAlignmentOptions.Center, Color.white);

                Transform badge = root.transform.Find("FirstTimeBadge");
                if (badge != null)
                {
                    Place(badge, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(18f, 18f), new Vector2(124f, 136f));
                    if (badge.Find("Bg")?.GetComponent<Image>() is Image b)
                    {
                        b.sprite = burst;
                        b.type = Image.Type.Simple;
                        b.color = Color.white;
                    }

                    Place(badge.Find("X2"), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(110f, 54f));
                    Style(badge.Find("X2"), 50f, TextAlignmentOptions.Center, Color.white);
                    Place(badge.Find("First"), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -64f), new Vector2(100f, 58f));
                    Style(badge.Find("First"), 24f, TextAlignmentOptions.Center, Color.white);
                    badge.SetAsLastSibling();
                }

                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            return "  crystal card: starry tile 489x380, user pack art, amount + crossed normal amount, starburst x2 badge";
        }

        private static string EditCrystalTab(ShopScreenView view, Sprite bannerGems)
        {
            if (view.CrystalGrid != null)
            {
                if (view.CrystalGrid.GetComponent<GridLayoutGroup>() is GridLayoutGroup grid)
                {
                    grid.cellSize = new Vector2(489f, 380f);
                    grid.spacing = new Vector2(30f, 30f);
                    grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                    grid.constraintCount = 2;
                }

                if (view.CrystalGrid.GetComponent<LayoutElement>() is LayoutElement le)
                {
                    le.preferredHeight = 380f * 3f + 30f * 2f;
                    le.minHeight = le.preferredHeight;
                }
            }

            Transform banner = view.CategoryRoots.Length > 5 && view.CategoryRoots[5] != null ? view.CategoryRoots[5].Find("CrystalBonusBanner") : null;
            if (banner != null)
            {
                ((RectTransform)banner).sizeDelta = new Vector2(1008f, 290f);
                if (banner.GetComponent<LayoutElement>() is LayoutElement ble) ble.preferredHeight = ble.minHeight = 290f;
                if (banner.Find("Bg")?.GetComponent<Image>() is Image bg) bg.color = new Color(0.16f, 0.5f, 0.86f, 1f);
                if (banner.Find("Crystals")?.GetComponent<Image>() is Image gems)
                {
                    gems.sprite = bannerGems;
                    gems.preserveAspect = true;
                    Place(gems.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -8f), new Vector2(300f, 280f));
                }

                if (banner.Find("TitleTag")?.GetComponent<Image>() is Image tag) tag.color = new Color(0.62f, 0.2f, 0.92f, 1f);
            }

            return "  crystals tab: 2-column grid (489x380), bonus banner art";
        }

        // ================================================================== resource packs

        private static string EditResourceCard()
        {
            string path = PrefabDir + "/ShopHorizontalPackCard.prefab";
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                Transform art = root.transform.Find("Art");
                Place(art, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-30f, -4f), new Vector2(300f, 250f));
                if (art != null && art.GetComponent<Image>() is Image img) img.preserveAspect = true;
                Transform buy = root.transform.Find("BuyButton");
                if (buy != null) buy.SetAsLastSibling(); // the bigger chest never covers the price
                Transform rem = root.transform.Find("Remaining");
                if (rem != null) rem.SetAsLastSibling();
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            return "  resource card: bigger chest art (300x250)";
        }

        // ================================================================== weekly / monthly

        private static string EditPrivilegeCard()
        {
            string path = PrefabDir + "/ShopPrivilegeCard.prefab";
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                const float h = 567f; // the user's backgrounds are 1672 x 941
                ((RectTransform)root.transform).sizeDelta = new Vector2(1008f, h);
                if (root.GetComponent<LayoutElement>() is LayoutElement le)
                {
                    le.preferredHeight = h;
                    le.minHeight = h;
                }

                // the art (RGB, no alpha) sits in a rounded mask a little larger than the card so its own black
                // corners outside the painted frame are cut away
                Transform mask = root.transform.Find("ArtMask");
                Transform bgT = mask != null ? mask.Find("Background") : root.transform.Find("Background");
                Image bg = bgT != null ? bgT.GetComponent<Image>() : null;
                if (mask == null && bg != null)
                {
                    var maskGo = new GameObject("ArtMask", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Mask));
                    var mRt = (RectTransform)maskGo.transform;
                    mRt.SetParent(root.transform, false);
                    mRt.SetSiblingIndex(0);
                    Stretch(mRt, 4f, 4f, 4f, 4f);
                    var mImg = maskGo.GetComponent<Image>();
                    mImg.sprite = bg.sprite; // the card's rounded panel shape
                    mImg.type = Image.Type.Sliced;
                    mImg.raycastTarget = false;
                    maskGo.GetComponent<Mask>().showMaskGraphic = false;
                    bg.transform.SetParent(mRt, false);
                }

                if (bg != null)
                {
                    Stretch(bg.rectTransform, -14f, -12f, -14f, -12f);
                    bg.type = Image.Type.Simple;
                    bg.preserveAspect = false;
                    bg.color = Color.white;
                }

                foreach (string hide in new[] { "Tower", "Character", "X2" })
                {
                    Transform t = root.transform.Find(hide);
                    if (t != null) t.gameObject.SetActive(false); // the background art carries the character
                }

                var card = root.GetComponent<ShopPackCardView>();
                var so = new SerializedObject(card);
                so.FindProperty("_art").objectReferenceValue = bg; // each card's own background = its pack art
                so.FindProperty("_secondaryArt").objectReferenceValue = null;
                so.FindProperty("_themeImage").objectReferenceValue = null; // never tint the art
                so.FindProperty("_themeDarkImage").objectReferenceValue = null;
                so.ApplyModifiedPropertiesWithoutUndo();

                Place(root.transform.Find("Title"), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(48f, -30f), new Vector2(640f, 74f));
                Style(root.transform.Find("Title"), 60f, TextAlignmentOptions.Left, Color.white);
                Place(root.transform.Find("Subtitle"), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(48f, -108f), new Vector2(560f, 50f));
                Style(root.transform.Find("Subtitle"), 38f, TextAlignmentOptions.Left, new Color(1f, 0.82f, 0.25f));
                Place(root.transform.Find("GemTile"), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(48f, -164f), new Vector2(96f, 96f));
                Place(root.transform.Find("GemValue"), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(160f, -164f), new Vector2(300f, 96f));
                Style(root.transform.Find("GemValue"), 64f, TextAlignmentOptions.Left, Color.white);
                Place(root.transform.Find("Benefits"), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(52f, -272f), new Vector2(600f, 100f));
                Style(root.transform.Find("Benefits"), 34f, TextAlignmentOptions.TopLeft, Color.white);
                Place(root.transform.Find("BuyButton"), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(150f, -404f), new Vector2(400f, 108f));
                Place(root.transform.Find("Status"), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(90f, -406f), new Vector2(520f, 104f));
                Place(root.transform.Find("Footnote"), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(150f, -516f), new Vector2(400f, 44f));
                Style(root.transform.Find("Footnote"), 34f, TextAlignmentOptions.Center, Color.white);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            return "  privilege card: the pack's own background art (1008x567), text over its empty left side";
        }

        // ================================================================== premium

        /// <summary>The panel is a prefab instance (ShopVIPPanel.prefab): the asset is edited, so the scene instance
        /// (and any other use) follows; a stale scene override on those texts is cleared.</summary>
        private static string EditVip(ShopScreenView view)
        {
            if (view.VipView == null) return "  premium: panel not found";
            string path = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(view.VipView.gameObject);
            if (!string.IsNullOrEmpty(path))
            {
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    SetText(root.transform.Find("TitleBanner/Title"), "Premium");
                    SetText(root.transform.Find("Subtitle"), "Premium gives\ndaily rewards");
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            foreach (string child in new[] { "TitleBanner/Title", "Subtitle" })
            {
                Transform t = view.VipView.transform.Find(child);
                if (t == null || !(t.GetComponent<TMP_Text>() is TMP_Text text)) continue;
                var tso = new SerializedObject(text);
                SerializedProperty prop = tso.FindProperty("m_text");
                if (prop != null && prop.prefabOverride) PrefabUtility.RevertPropertyOverride(prop, InteractionMode.AutomatedAction);
            }

            return "  premium panel: titles renamed from VIP (prefab " + path + ")";
        }

        // ================================================================== special offers

        private static string BuildSpecialOffers(ShopScreenView view, Sprite banner)
        {
            int index = (int)ShopCategory.SpecialOffers;
            var so = new SerializedObject(view);
            SerializedProperty roots = so.FindProperty("_categoryRoots");
            RectTransform template = view.CategoryRoots[0];
            RectTransform root = roots.arraySize > index ? roots.GetArrayElementAtIndex(index).objectReferenceValue as RectTransform : null;
            if (root == null)
            {
                var go = new GameObject("Category_SpecialOffers", typeof(RectTransform), typeof(VerticalLayoutGroup));
                root = (RectTransform)go.transform;
                root.SetParent(template.parent, false);
                root.anchorMin = template.anchorMin;
                root.anchorMax = template.anchorMax;
                root.sizeDelta = template.sizeDelta;
                var src = template.GetComponent<VerticalLayoutGroup>();
                var dst = go.GetComponent<VerticalLayoutGroup>();
                dst.spacing = src.spacing;
                dst.padding = new RectOffset(src.padding.left, src.padding.right, src.padding.top, src.padding.bottom);
                dst.childAlignment = src.childAlignment;
                dst.childControlWidth = src.childControlWidth;
                dst.childControlHeight = src.childControlHeight;
                dst.childForceExpandWidth = src.childForceExpandWidth;
                dst.childForceExpandHeight = src.childForceExpandHeight;
                while (roots.arraySize <= index) roots.InsertArrayElementAtIndex(roots.arraySize);
                roots.GetArrayElementAtIndex(index).objectReferenceValue = root;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            root.SetSiblingIndex(template.GetSiblingIndex() + 1);
            for (int i = root.childCount - 1; i >= 0; i--) Object.DestroyImmediate(root.GetChild(i).gameObject);
            root.gameObject.SetActive(false);

            // fonts from the existing Shop text (same look as every other card)
            TMP_Text titleFont = view.CategoryRoots[5].Find("CrystalBonusBanner/TitleTag/Title")?.GetComponent<TMP_Text>();
            TMP_Text bodyFont = view.CategoryRoots[5].Find("CrystalBonusBanner/Text")?.GetComponent<TMP_Text>();
            Sprite frame = view.CategoryRoots[5].Find("CrystalBonusBanner/Bg")?.GetComponent<Image>()?.sprite;
            Sprite panel = view.CategoryRoots[5].Find("CrystalBonusBanner/TitleTag")?.GetComponent<Image>()?.sprite;
            Sprite shade = AssetDatabase.LoadAssetAtPath<Sprite>(GenDir + "/T_Card_TopShade.png");

            var catalog = AssetDatabase.LoadAssetAtPath<ShopCatalog>(DataDir + "/ShopCatalog.asset");
            var onSale = new List<ShopItemData>();
            catalog?.GetItems(ShopCategory.SpecialOffers, onSale);
            bool hasProducts = onSale.Count > 0;

            const float artH = 551f; // banner 1672 x 941 at 980 wide
            float cardH = hasProducts ? artH + 28f : 1180f; // with products the header is just the banner
            var card = new GameObject("SpecialOfferShowcase", typeof(RectTransform), typeof(LayoutElement));
            var cardRt = (RectTransform)card.transform;
            cardRt.SetParent(root, false);
            cardRt.sizeDelta = new Vector2(1008f, cardH);
            var le = card.GetComponent<LayoutElement>();
            le.preferredWidth = 1008f;
            le.preferredHeight = le.minHeight = cardH;

            Image cardBg = Img(cardRt, "Frame", frame, new Color(0.24f, 0.36f, 0.86f), true);
            Stretch(cardBg.rectTransform, 0f, 0f, 0f, 0f);

            Image mask = Img(cardRt, "BannerMask", frame, Color.white, true);
            Place(mask.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(980f, artH));
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            Image art = Img(mask.rectTransform, "BannerArt", banner, Color.white, false);
            Stretch(art.rectTransform, 0f, 0f, 0f, 0f);
            if (shade != null)
            {
                Image s = Img(mask.rectTransform, "TopShade", shade, new Color(0.05f, 0.08f, 0.22f, 0.6f), false);
                Place(s.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(980f, 190f));
            }

            TextMeshProUGUI title = Txt(cardRt, "Title", hasProducts ? "Base Special Pack" : "Special Offers", titleFont, 62f, Color.white, TextAlignmentOptions.TopLeft);
            Place(title.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(46f, -34f), new Vector2(760f, 80f));
            if (hasProducts)
            {
                TextMeshProUGUI sub = Txt(cardRt, "Subtitle", "Pick a tier - or get all three at once!", bodyFont, 36f, new Color(1f, 0.86f, 0.35f), TextAlignmentOptions.TopLeft);
                Place(sub.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(48f, -112f), new Vector2(760f, 50f));
                return "  special offers: Category_SpecialOffers (index " + index + ") - banner header; " + onSale.Count + " products are listed under it at runtime";
            }

            // purple strip over the banner's lower edge (like the reference's offer strip), honest "coming soon"
            Image strip = Img(cardRt, "Strip", panel, new Color(0.62f, 0.2f, 0.88f), true);
            Place(strip.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -(artH - 40f)), new Vector2(1000f, 150f));
            TextMeshProUGUI stripText = Txt(strip.rectTransform, "Text", "New bundles\nare on the way!", titleFont, 44f, Color.white, TextAlignmentOptions.Left);
            Place(stripText.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(40f, 0f), new Vector2(520f, 120f));
            Image soon = Img(strip.rectTransform, "ComingSoon", AssetDatabase.LoadAssetAtPath<Sprite>(KitGray), Color.white, true);
            Place(soon.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-30f, 2f), new Vector2(340f, 112f));
            TextMeshProUGUI soonText = Txt(soon.rectTransform, "Label", "Coming soon", titleFont, 42f, Color.white, TextAlignmentOptions.Center);
            Stretch(soonText.rectTransform, 12f, 14f, 12f, 8f);

            Image info = Img(cardRt, "InfoPanel", panel, new Color(0.1f, 0.18f, 0.5f, 0.9f), true);
            Place(info.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -(artH + 140f)), new Vector2(940f, 430f));
            TextMeshProUGUI head = Txt(info.rectTransform, "Heading", "Special Offers", titleFont, 46f, new Color(1f, 0.85f, 0.3f), TextAlignmentOptions.Center);
            Place(head.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(860f, 60f));
            TextMeshProUGUI body = Txt(info.rectTransform, "Body",
                "Limited bundles for your Base, towers and UFO will appear here.\n\nNo offer is on sale yet - check back soon!",
                bodyFont, 38f, Color.white, TextAlignmentOptions.Top);
            Place(body.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(840f, 290f));

            return "  special offers: Category_SpecialOffers (index " + index + ") - banner showcase, 'Coming soon', no product / price";
        }

        // ================================================================== art generation

        /// <summary>Rounded starry tile (Crystals cards): dark outline, sky-blue gradient, soft nebula, stars.</summary>
        private static Sprite SpaceTile()
        {
            const int w = 512, h = 400;
            const float radius = 40f, outline = 7f;
            var px = new Color[w * h];
            var rnd = new System.Random(7);
            var stars = new List<Vector3>();
            for (int i = 0; i < 70; i++) stars.Add(new Vector3((float)rnd.NextDouble() * w, (float)rnd.NextDouble() * h, 0.6f + (float)rnd.NextDouble() * 1.8f));
            var sparkles = new List<Vector3>();
            for (int i = 0; i < 6; i++) sparkles.Add(new Vector3(30f + (float)rnd.NextDouble() * (w - 60f), 30f + (float)rnd.NextDouble() * (h - 60f), 7f + (float)rnd.NextDouble() * 6f));
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = Mathf.Max(Mathf.Abs(x + 0.5f - w * 0.5f) - (w * 0.5f - radius - 1f), 0f);
                float dy = Mathf.Max(Mathf.Abs(y + 0.5f - h * 0.5f) - (h * 0.5f - radius - 1f), 0f);
                float d = Mathf.Sqrt(dx * dx + dy * dy) - radius;
                Color c;
                if (d > 0f) c = new Color(0f, 0f, 0f, 0f);
                else if (-d < outline) c = new Color(0.05f, 0.1f, 0.28f, 1f);
                else
                {
                    float v = (float)y / h;
                    c = Color.Lerp(new Color(0.12f, 0.36f, 0.78f), new Color(0.38f, 0.7f, 1f), v);
                    float neb = Mathf.Sin(x * 0.018f + y * 0.011f) * Mathf.Cos(y * 0.021f - x * 0.006f);
                    c = Color.Lerp(c, new Color(0.62f, 0.85f, 1f), Mathf.Clamp01(neb) * 0.18f);
                    foreach (Vector3 s in stars)
                    {
                        float sd = new Vector2(x - s.x, y - s.y).magnitude;
                        if (sd < s.z * 2.2f) c = Color.Lerp(c, Color.white, Mathf.Clamp01(1f - sd / (s.z * 2.2f)) * 0.85f);
                    }

                    foreach (Vector3 s in sparkles)
                    {
                        float ax = Mathf.Abs(x - s.x), ay = Mathf.Abs(y - s.y);
                        float arm = Mathf.Max(Mathf.Clamp01(1f - ax / 1.6f) * Mathf.Clamp01(1f - ay / s.z), Mathf.Clamp01(1f - ay / 1.6f) * Mathf.Clamp01(1f - ax / s.z));
                        c = Color.Lerp(c, Color.white, arm * 0.8f);
                    }

                    float inner = -d - outline;
                    if (inner < 5f) c = Color.Lerp(c, new Color(0.7f, 0.9f, 1f), (1f - inner / 5f) * 0.5f);
                }

                c.a *= Mathf.Clamp01(-d + 0.5f);
                px[x + y * w] = c;
            }

            return SaveSprite("T_Crystal_SpaceTile", w, h, px);
        }

        /// <summary>Orange 12-point starburst with a dark rim (the "x2 1st time" badge).</summary>
        private static Sprite Starburst()
        {
            const int n = 256;
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v), a = Mathf.Atan2(v, u);
                float edge = 0.86f + 0.1f * Mathf.Cos(a * 12f); // 12 rounded points
                Color c;
                if (r > edge) c = new Color(0f, 0f, 0f, 0f);
                else if (r > edge - 0.08f) c = new Color(0.55f, 0.12f, 0.03f, 1f);
                else
                {
                    c = Color.Lerp(new Color(1f, 0.38f, 0.08f), new Color(1f, 0.62f, 0.2f), (v + 1f) * 0.5f);
                    if (r > edge - 0.13f) c = Color.Lerp(c, new Color(1f, 0.85f, 0.6f), 0.5f);
                }

                c.a *= Mathf.Clamp01((edge - r) * 120f + 0.5f);
                px[x + y * n] = c;
            }

            return SaveSprite("T_Crystal_Starburst", n, n, px);
        }

        private static Sprite SaveSprite(string name, int w, int h, Color[] px)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            tex.Apply();
            string path = GenDir + "/" + name + ".png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.npotScale = TextureImporterNPOTScale.None;
            TextureImporterPlatformSettings android = imp.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = 512;
            android.format = TextureImporterFormat.ASTC_6x6;
            imp.SetPlatformTextureSettings(android);
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        // ================================================================== ui helpers

        private static void Place(Transform t, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            if (!(t is RectTransform rt)) return;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        private static void Stretch(RectTransform rt, float l, float b, float r, float t)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(l, b);
            rt.offsetMax = new Vector2(-r, -t);
        }

        private static void Style(Transform t, float size, TextAlignmentOptions align, Color? color)
        {
            if (t == null || !(t.GetComponent<TMP_Text>() is TMP_Text text)) return;
            text.fontSize = size;
            text.enableAutoSizing = false;
            text.alignment = align;
            if (color.HasValue) text.color = color.Value;
            text.raycastTarget = false;
        }

        private static void SetText(Transform t, string value)
        {
            if (t != null && t.GetComponent<TMP_Text>() is TMP_Text text) text.text = value;
        }

        private static Image Img(RectTransform parent, string name, Sprite sprite, Color color, bool sliced)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.type = sliced && sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            img.raycastTarget = false;
            return img;
        }

        private static TextMeshProUGUI Txt(RectTransform parent, string name, string value, TMP_Text like, float size, Color color, TextAlignmentOptions align)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<TextMeshProUGUI>();
            if (like != null)
            {
                t.font = like.font;
                t.fontSharedMaterial = like.fontSharedMaterial;
            }

            t.text = value;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.enableWordWrapping = true;
            t.raycastTarget = false;
            return t;
        }
    }
}
