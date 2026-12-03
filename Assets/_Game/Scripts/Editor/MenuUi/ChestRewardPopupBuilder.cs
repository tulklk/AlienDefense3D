using AlienDefense.Meta;
using AlienDefense.UI;
using AlienDefense.UI.MainMenu;
using AlienDefense.UI.Rewards;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static AlienDefense.EditorTools.MenuUi.MenuUiFactory;

namespace AlienDefense.EditorTools.MenuUi
{
    /// <summary>Builds the main-menu chest reward reveal (ChestRewardPopupView) as its own top canvas under the menu
    /// Canvas (sorting 500: above popups 400, the old overlay 450, carousel chests 260/300), outside every layout and
    /// scroll view, and wires MainMenuLevelSelectionPresenter._chestRewardPopup. Every campaign-chest claim (carousel
    /// chests and Completion Rewards) goes through that presenter, so both use the new reveal. The old
    /// ObjectiveRewardOverlay stays for the reward bubble's item detail. Idempotent: rebuilds from scratch.</summary>
    public static class ChestRewardPopupBuilder
    {
        private const string ScenePath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        private const string RootName = "ChestRewardPopup";
        public const int SortingOrder = 500;
        private const string ChestArt = "Assets/_Game/Art/Sprite/MainMenu/Reward/chest.png";
        private const string ChestOpenArt = "Assets/_Game/Art/Sprite/MainMenu/Reward/openchest.png";
        private const string CoinIcon = "Assets/_Game/Art/Sprite/MainMenu/Avatar/coinicon.png";
        private const string GemIcon = "Assets/_Game/Art/Sprite/MainMenu/Avatar/diamondicon.png";
        private const int SparkleCount = 18;

        [MenuItem("AlienDefense/UI Kit/Build Chest Reward Popup")]
        public static void BuildMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Debug.Log(Build(true));
        }

        public static string Build(bool save)
        {
            if (EditorSceneManager.GetActiveScene().path != ScenePath) EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (Kit("Kit_Rays") == null) MenuUiKitArt.PaintAll(); // FX sprites are part of the kit
            var presenter = Object.FindFirstObjectByType<MainMenuLevelSelectionPresenter>(FindObjectsInactive.Include);
            GameObject canvasGo = GameObject.Find("Canvas");
            if (presenter == null || canvasGo == null) return "[ChestRewardPopup] level selection presenter / Canvas not found";

            foreach (ChestRewardPopupView old in Object.FindObjectsByType<ChestRewardPopupView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Object.DestroyImmediate(old.gameObject);
            }

            var catalog = new SerializedObject(presenter).FindProperty("_metaItemCatalog").objectReferenceValue as MetaItemCatalog;
            ChestRewardPopupView view = BuildPopup(canvasGo.transform, catalog);
            SetSerialized(presenter, "_chestRewardPopup", view);

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            if (save) EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            return "[ChestRewardPopup] built " + RootName + " (sorting " + SortingOrder + ")" + (catalog == null ? " WARNING: no MetaItemCatalog" : "");
        }

        private static ChestRewardPopupView BuildPopup(Transform canvas, MetaItemCatalog catalog)
        {
            RectTransform root = Stretch(Node(canvas, RootName));
            MakeOverlayCanvas(root.gameObject, SortingOrder);
            root.SetAsLastSibling();
            AudioSource audio = root.gameObject.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 0f;

            // ---- dim (blocks every click below; tap = skip while revealing)
            RectTransform dimRoot = Stretch(Node(root, "Dim"));
            var dimGroup = dimRoot.gameObject.AddComponent<CanvasGroup>();
            Image dim = Image(dimRoot, "Backdrop", Kit("Kit_Vignette"), new Color(0.75f, 0.85f, 1f, 0.95f), false, true);
            Stretch(dim.rectTransform, -60f, -60f, -60f, -60f);
            dim.type = UnityEngine.UI.Image.Type.Simple;
            dim.preserveAspect = false;
            var skip = dim.gameObject.AddComponent<Button>();
            skip.transition = Selectable.Transition.None;
            var hexes = new Image[5];
            Vector2[] hexPos = { new Vector2(-380f, 720f), new Vector2(400f, 560f), new Vector2(-420f, -420f), new Vector2(380f, -760f), new Vector2(0f, 980f) };
            float[] hexSize = { 260f, 200f, 300f, 230f, 180f };
            for (int i = 0; i < hexes.Length; i++)
            {
                hexes[i] = Image(dimRoot, "Hex_" + i, Kit("Kit_Hex"), new Color(0.3f, 0.9f, 1f, 0.08f), false, false);
                Center(hexes[i].rectTransform, hexPos[i], new Vector2(hexSize[i], hexSize[i]));
            }

            // ---- safe-area content
            RectTransform safe = Stretch(Node(root, "Safe"));
            safe.gameObject.AddComponent<SafeAreaFitter>();
            RectTransform content = Center(Node(safe, "Content"), Vector2.zero, new Vector2(1000f, 2100f));

            // back stage (behind the panel): rays, ring, chest glow
            RectTransform stageBack = Center(Node(content, "StageBack"), new Vector2(0f, 120f), new Vector2(420f, 420f));
            Image rays = FxImage(stageBack, "Rays", "Kit_Rays", 980f);
            Image rays2 = FxImage(stageBack, "Rays2", "Kit_Rays", 760f);
            Image chestGlow = FxImage(stageBack, "ChestGlow", "Kit_Glow", 520f);
            Image ring = FxImage(stageBack, "EnergyRing", "Kit_EnergyRing", 400f);

            // ---- panel
            RectTransform panel = Node(content, "Panel");
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.pivot = new Vector2(0.5f, 1f);
            panel.sizeDelta = new Vector2(920f, 900f);
            var panelGroup = panel.gameObject.AddComponent<CanvasGroup>();
            Image body = Image(panel, "Body", Kit("Kit_Panel"), null, true, true);
            Stretch(body.rectTransform);
            var panelTap = body.gameObject.AddComponent<Button>();
            panelTap.transition = Selectable.Transition.None;
            for (int i = 0; i < 4; i++)
            {
                Image corner = Image(panel, "CornerHex_" + i, Kit("Kit_Hex"), new Color(0.45f, 0.95f, 1f, 0.55f), false, false);
                Place(corner.rectTransform, new Vector2(i % 2, i / 2), new Vector2(i % 2 == 0 ? 34f : -34f, i / 2 == 0 ? 34f : -34f), new Vector2(46f, 46f));
            }

            RectTransform shineMask = Stretch(Node(panel, "ShineMask"), 14f, 14f, 14f, 14f);
            shineMask.gameObject.AddComponent<RectMask2D>();
            Image shine = Image(shineMask, "Shine", Kit("Kit_Shine"), new Color(1f, 1f, 1f, 0.5f), false, false);
            shine.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            shine.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            shine.rectTransform.sizeDelta = new Vector2(220f, 200f);
            shine.rectTransform.localEulerAngles = new Vector3(0f, 0f, -16f);
            shine.preserveAspect = false;
            shine.gameObject.SetActive(false);

            Image header = Image(panel, "Header", Kit("Kit_Header_Blue"), null, true, false);
            Place(header.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(660f, 134f));
            TextMeshProUGUI title = Text(header.transform, "Title", "YOUR REWARDS", 62f, White, TextAlignmentOptions.Center, "Fredoka_Title");
            Stretch(title.rectTransform, 30f, 24f, 30f, 10f);
            TextMeshProUGUI subtitle = Text(panel, "Subtitle", "Chest Opened!", 38f, GoldText, TextAlignmentOptions.Center, "Fredoka_Subtitle");
            Place(subtitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -178f), new Vector2(800f, 56f));

            // cards viewport (scrolls only for 7+ rewards)
            RectTransform viewport = Node(panel, "Viewport");
            viewport.anchorMin = viewport.anchorMax = new Vector2(0.5f, 1f);
            viewport.pivot = new Vector2(0.5f, 1f);
            viewport.anchoredPosition = new Vector2(0f, -220f);
            viewport.sizeDelta = new Vector2(880f, 320f);
            viewport.gameObject.AddComponent<RectMask2D>();
            Image hit = viewport.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            RectTransform cards = Node(viewport, "Cards");
            cards.anchorMin = new Vector2(0f, 1f);
            cards.anchorMax = new Vector2(1f, 1f);
            cards.pivot = new Vector2(0.5f, 1f);
            cards.anchoredPosition = Vector2.zero;
            cards.sizeDelta = new Vector2(0f, 320f);
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = cards;
            scroll.horizontal = false;
            scroll.vertical = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;
            RewardCardView template = BuildCard(cards);

            Button collect = Button(panel, "CollectButton", "Kit_Button_Green", "COLLECT", 64f, new Vector2(460f, 140f), out _);
            Place((RectTransform)collect.transform, new Vector2(0.5f, 0f), new Vector2(0f, 104f), new Vector2(460f, 140f));
            var collectGroup = collect.gameObject.AddComponent<CanvasGroup>();

            // front stage (above the panel): chest + sparkles
            RectTransform stage = Center(Node(content, "Stage"), new Vector2(0f, 120f), new Vector2(420f, 420f));
            RectTransform chestBody = Center(Node(stage, "ChestBody"), Vector2.zero, new Vector2(320f, 300f));
            Image chest = Image(chestBody, "Chest", Art(ChestArt), null, false, false);
            Stretch(chest.rectTransform);
            var sparkles = new Image[SparkleCount];
            for (int i = 0; i < SparkleCount; i++)
            {
                sparkles[i] = Image(stage, "Sparkle_" + i, Kit("Kit_Sparkle"), Color.white, false, false);
                Center(sparkles[i].rectTransform, Vector2.zero, new Vector2(24f, 24f));
                sparkles[i].enabled = false;
            }

            // full-screen flash on opening (above everything, no raycast)
            Image flash = Image(root, "Flash", Kit("Kit_Flash"), new Color(1f, 1f, 1f, 0f), false, false);
            Center(flash.rectTransform, new Vector2(0f, 200f), new Vector2(2200f, 2200f));

            var view = root.gameObject.AddComponent<ChestRewardPopupView>();
            var so = new SerializedObject(view);
            so.FindProperty("_dimGroup").objectReferenceValue = dimGroup;
            so.FindProperty("_skipButton").objectReferenceValue = skip;
            so.FindProperty("_panelTapButton").objectReferenceValue = panelTap;
            so.FindProperty("_content").objectReferenceValue = content;
            so.FindProperty("_stage").objectReferenceValue = stage;
            so.FindProperty("_stageBack").objectReferenceValue = stageBack;
            so.FindProperty("_rays").objectReferenceValue = rays;
            so.FindProperty("_rays2").objectReferenceValue = rays2;
            so.FindProperty("_ring").objectReferenceValue = ring;
            so.FindProperty("_chestGlow").objectReferenceValue = chestGlow;
            so.FindProperty("_chestBody").objectReferenceValue = chestBody;
            so.FindProperty("_chest").objectReferenceValue = chest;
            so.FindProperty("_flash").objectReferenceValue = flash;
            SetArray(so.FindProperty("_sparkles"), sparkles);
            SetArray(so.FindProperty("_hexes"), hexes);
            so.FindProperty("_panel").objectReferenceValue = panel;
            so.FindProperty("_panelGroup").objectReferenceValue = panelGroup;
            so.FindProperty("_header").objectReferenceValue = header;
            so.FindProperty("_title").objectReferenceValue = title;
            so.FindProperty("_subtitle").objectReferenceValue = subtitle;
            so.FindProperty("_shine").objectReferenceValue = shine.rectTransform;
            so.FindProperty("_scroll").objectReferenceValue = scroll;
            so.FindProperty("_viewport").objectReferenceValue = viewport;
            so.FindProperty("_cardsContent").objectReferenceValue = cards;
            so.FindProperty("_cardTemplate").objectReferenceValue = template;
            so.FindProperty("_collectButton").objectReferenceValue = collect;
            so.FindProperty("_collectGroup").objectReferenceValue = collectGroup;
            so.FindProperty("_chestClosed").objectReferenceValue = Art(ChestArt);
            so.FindProperty("_chestOpen").objectReferenceValue = Art(ChestOpenArt);
            SetArray(so.FindProperty("_rarityFrames"), new Object[]
            {
                Kit("Kit_Card_Common"), Kit("Kit_Card_Uncommon"), Kit("Kit_Card_Rare"), Kit("Kit_Card_Epic"), Kit("Kit_Card_Legendary"),
            });
            so.FindProperty("_currencyFrame").objectReferenceValue = Kit("Kit_Card_Common");
            Theme(so.FindProperty("_clearTheme"), "Clear Chest opened!", "Kit_Header_Blue", new Color(0.3f, 0.9f, 1f), new Color(0.6f, 0.95f, 1f), new Color(0.3f, 0.9f, 1f), new Color(0.75f, 1f, 1f), 0.5f, 10, 8f, false);
            Theme(so.FindProperty("_hp50Theme"), "50%+ HP Chest opened!", "Kit_Header_Orange", new Color(1f, 0.78f, 0.25f), new Color(1f, 0.9f, 0.5f), new Color(1f, 0.75f, 0.2f), new Color(1f, 0.93f, 0.55f), 0.7f, 14, 12f, false);
            Theme(so.FindProperty("_perfectTheme"), "Perfect Chest opened!", "Kit_Header_Purple", new Color(1f, 0.75f, 0.3f), new Color(1f, 0.88f, 0.45f), new Color(0.78f, 0.45f, 1f), new Color(1f, 0.9f, 1f), 0.9f, 18, 18f, true);
            so.FindProperty("_itemCatalog").objectReferenceValue = catalog;
            so.FindProperty("_coinsIcon").objectReferenceValue = Art(CoinIcon);
            so.FindProperty("_gemsIcon").objectReferenceValue = Art(GemIcon);
            so.FindProperty("_audio").objectReferenceValue = audio;
            so.ApplyModifiedPropertiesWithoutUndo();

            root.gameObject.SetActive(false);
            return view;
        }

        private static RewardCardView BuildCard(RectTransform parent)
        {
            RectTransform card = Node(parent, "CardTemplate");
            card.sizeDelta = new Vector2(236f, 290f);
            var group = card.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            RectTransform body = Stretch(Node(card, "Body"));

            Image burst = FxImage(body, "Burst", "Kit_Rays", 360f);
            burst.rectTransform.anchoredPosition = new Vector2(0f, 30f);
            Image glow = FxImage(body, "Glow", "Kit_Glow", 330f);
            glow.rectTransform.anchoredPosition = new Vector2(0f, 20f);
            Image frame = Image(body, "Frame", Kit("Kit_Card_Common"), null, true, false);
            Stretch(frame.rectTransform);
            Image icon = Image(body, "Icon", null, null, false, false);
            Stretch(icon.rectTransform, 30f, 96f, 30f, 26f);
            icon.preserveAspect = true;
            TextMeshProUGUI name = Text(body, "Name", "Item", 26f, TextSoft, TextAlignmentOptions.Center, "Fredoka_SmallLabel");
            Place(name.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 74f), new Vector2(210f, 34f));
            TextMeshProUGUI amount = Text(body, "Amount", "x0", 44f, White, TextAlignmentOptions.Center, "Fredoka_HUD");
            Place(amount.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 34f), new Vector2(214f, 54f));

            var view = card.gameObject.AddComponent<RewardCardView>();
            var so = new SerializedObject(view);
            so.FindProperty("_group").objectReferenceValue = group;
            so.FindProperty("_body").objectReferenceValue = body;
            so.FindProperty("_frame").objectReferenceValue = frame;
            so.FindProperty("_glow").objectReferenceValue = glow;
            so.FindProperty("_icon").objectReferenceValue = icon;
            so.FindProperty("_burst").objectReferenceValue = burst;
            so.FindProperty("_amount").objectReferenceValue = amount;
            so.FindProperty("_name").objectReferenceValue = name;
            so.ApplyModifiedPropertiesWithoutUndo();
            card.gameObject.SetActive(false);
            return view;
        }

        private static Image FxImage(RectTransform parent, string name, string sprite, float size)
        {
            Image img = Image(parent, name, Kit(sprite), new Color(1f, 1f, 1f, 0f), false, false);
            Center(img.rectTransform, Vector2.zero, new Vector2(size, size));
            return img;
        }

        private static void SetArray(SerializedProperty prop, Object[] values)
        {
            prop.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        private static void Theme(SerializedProperty t, string subtitle, string header, Color glow, Color rays, Color ring, Color sparkle, float flash, int sparkles, float spin, bool starBurst)
        {
            t.FindPropertyRelative("Subtitle").stringValue = subtitle;
            t.FindPropertyRelative("Header").objectReferenceValue = Kit(header);
            t.FindPropertyRelative("Glow").colorValue = glow;
            t.FindPropertyRelative("Rays").colorValue = rays;
            t.FindPropertyRelative("Ring").colorValue = ring;
            t.FindPropertyRelative("Sparkle").colorValue = sparkle;
            t.FindPropertyRelative("Flash").floatValue = flash;
            t.FindPropertyRelative("Sparkles").intValue = sparkles;
            t.FindPropertyRelative("RaySpin").floatValue = spin;
            t.FindPropertyRelative("StarBurst").boolValue = starBurst;
        }
    }
}
