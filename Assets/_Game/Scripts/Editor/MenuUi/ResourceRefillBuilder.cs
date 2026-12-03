using AlienDefense.Economy;
using AlienDefense.UI;
using AlienDefense.UI.Kit;
using AlienDefense.UI.MainMenu;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static AlienDefense.EditorTools.MenuUi.MenuUiFactory;

namespace AlienDefense.EditorTools.MenuUi
{
    /// <summary>Builds the RESOURCE REFILL and ENERGY REFILL popups on the shared UI kit (fixed header with icon /
    /// amount / status, scrolling rows, footnote), adds ResourceRefillPresenter next to MainMenuPresenter and wires it
    /// to the TopHUD resource presenter, creates the ResourceRefillConfig asset once (every gate OFF - an existing
    /// asset is never overwritten) and enlarges the three "+" touch targets. Icons come from menu 55 (Art/UI/ShopV2) -
    /// run 55 first. Idempotent.</summary>
    public static class ResourceRefillBuilder
    {
        private const string ScenePath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        public const string ConfigPath = "Assets/_Game/Data/Economy/ResourceRefillConfig.asset";
        private const string Icons = "Assets/_Game/Art/UI/ShopV2/Icons/";
        private static readonly Vector2 Window = new Vector2(980f, 1560f);
        private const string CoinCurrency = "Assets/_Game/Art/Sprite/MainMenu/Avatar/coinicon.png";
        private const string GemCurrency = "Assets/_Game/Art/Sprite/MainMenu/Avatar/diamondicon.png";
        private const string EnergyCurrency = "Assets/_Game/Art/Sprite/MainMenu/Avatar/lightningicon.png";

        [MenuItem("AlienDefense/UI Kit/Build Resource Refill Popups")]
        public static void BuildMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[Refill] exit Play mode first"); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Debug.Log(Build(true));
        }

        public static string Build(bool save)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "ABORT: exit Play mode first";
            ResourceRefillConfig config = EnsureConfig(out bool createdConfig);
            if (EditorSceneManager.GetActiveScene().path != ScenePath) EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var menuPresenter = Object.FindFirstObjectByType<MainMenuPresenter>(FindObjectsInactive.Include);
            var resources = Object.FindFirstObjectByType<MainMenuResourcePresenter>(FindObjectsInactive.Include);
            GameObject canvasGo = GameObject.Find("Canvas");
            if (menuPresenter == null || canvasGo == null) return "[Refill] MainMenuPresenter / Canvas not found";
            Transform canvas = canvasGo.transform;
            MenuModalQueue queue = canvas.GetComponent<MenuModalQueue>();
            if (queue == null) queue = canvas.gameObject.AddComponent<MenuModalQueue>();

            foreach (RefillPopupView old in Object.FindObjectsByType<RefillPopupView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Object.DestroyImmediate(old.gameObject);
            }

            foreach (EnergyRefillPanelView old in Object.FindObjectsByType<EnergyRefillPanelView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Object.DestroyImmediate(old.gameObject);
            }

            RefillPopupView coins = BuildPopupView(canvas, queue, "ResourceRefillPopup", "RESOURCE REFILL", "Kit_Header_Orange", CoinCurrency);
            EnergyRefillPanelView energy = BuildEnergyPanel(canvas, queue);

            ResourceRefillPresenter presenter = menuPresenter.GetComponent<ResourceRefillPresenter>();
            if (presenter == null) presenter = menuPresenter.gameObject.AddComponent<ResourceRefillPresenter>();
            var so = new SerializedObject(presenter);
            so.FindProperty("_coinPopup").objectReferenceValue = coins;
            so.FindProperty("_energyPanel").objectReferenceValue = energy;
            so.FindProperty("_config").objectReferenceValue = config;
            void Icon(string prop, string file) => so.FindProperty(prop).objectReferenceValue = Art(Icons + file + ".png");
            // the three currencies keep the TopHUD icons (identity); the row icons are the V2 set
            so.FindProperty("_coinIcon").objectReferenceValue = Art(CoinCurrency);
            so.FindProperty("_gemIcon").objectReferenceValue = Art(GemCurrency);
            so.FindProperty("_energyIcon").objectReferenceValue = Art(EnergyCurrency);
            Icon("_packIcon", "Refill_Pack");
            Icon("_campaignIcon", "Refill_Campaign");
            Icon("_missionIcon", "Refill_Mission");
            Icon("_dailyIcon", "Refill_Daily");
            Icon("_friendIcon", "Refill_Friend");
            Icon("_adIcon", "Refill_Ad");
            Icon("_exchangeIcon", "Refill_Exchange");
            Icon("_clockIcon", "Refill_Clock");
            so.ApplyModifiedPropertiesWithoutUndo();
            SetSerialized(menuPresenter, "_refillPresenter", presenter);

            int hit = 0;
            if (resources != null)
            {
                SetSerialized(resources, "_refill", presenter);
                var rso = new SerializedObject(resources);
                foreach (string w in new[] { "_coinWidget", "_energyWidget", "_premiumCurrencyWidget" })
                {
                    if (rso.FindProperty(w).objectReferenceValue is ResourceWidgetView widget && EnlargeHitArea(widget)) hit++;
                }
            }

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            if (save) EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            return "[Refill] built ResourceRefillPopup + EnergyRefillPanel (two offer cards), presenter wired (resource presenter " + (resources != null) +
                "), " + hit + " '+' hit areas enlarged to 96 px, config " + (createdConfig ? "created (all gates OFF)" : "kept as is") + " at " + ConfigPath;
        }

        private static ResourceRefillConfig EnsureConfig(out bool created)
        {
            var config = AssetDatabase.LoadAssetAtPath<ResourceRefillConfig>(ConfigPath);
            created = config == null;
            if (config != null) return config;
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(ConfigPath));
            config = ScriptableObject.CreateInstance<ResourceRefillConfig>();
            AssetDatabase.CreateAsset(config, ConfigPath);
            AssetDatabase.SaveAssets();
            return config;
        }

        /// <summary>The pill's "+" is a 24 px sprite: an invisible 96 px raycast child makes it a comfortable thumb
        /// target (clicks on children reach the Button). The art is unchanged.</summary>
        private static bool EnlargeHitArea(ResourceWidgetView widget)
        {
            var so = new SerializedObject(widget);
            if (!(so.FindProperty("_addButton").objectReferenceValue is Button add)) return false;
            Transform old = add.transform.Find("HitArea");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            RectTransform hit = Node(add.transform, "HitArea");
            Center(hit, Vector2.zero, new Vector2(96f, 96f));
            var img = hit.gameObject.AddComponent<Image>();
            img.color = new Color(1f, 1f, 1f, 0f);
            img.raycastTarget = true;
            if (add.GetComponent<AlienDefense.UI.Kit.UiPressScale>() == null) add.gameObject.AddComponent<AlienDefense.UI.Kit.UiPressScale>();
            return true;
        }

        private static RefillPopupView BuildPopupView(Transform canvas, MenuModalQueue queue, string name, string title, string header, string headerIcon)
        {
            Popup p = BuildPopup(canvas, name, title, Window, "Kit_Panel", header, queue, -10f);
            RectTransform w = p.Window;

            // fixed header: icon, amount, status
            Image top = Image(w, "HeaderBlock", Kit("Kit_PanelInset"));
            Place(top.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -280f), new Vector2(900f, 220f));
            Glow(top.transform, "IconGlow", "Kit_GlowGold", new Vector2(-330f, 0f), 240f, false);
            Image icon = Image(top.transform, "Icon", Art(headerIcon), null, false);
            icon.preserveAspect = true;
            Center(icon.rectTransform, new Vector2(-330f, 0f), new Vector2(170f, 170f));
            TextMeshProUGUI amount = Text(top.transform, "Amount", "0", 78f, White, TextAlignmentOptions.Left, "Fredoka_Title");
            Place(amount.rectTransform, new Vector2(0f, 0.5f), new Vector2(250f, 34f), new Vector2(600f, 96f));
            amount.rectTransform.pivot = new Vector2(0f, 0.5f);
            TextMeshProUGUI status = Text(top.transform, "Status", "-", 32f, TextSoft, TextAlignmentOptions.Left, "Fredoka_Subtitle");
            Place(status.rectTransform, new Vector2(0f, 0.5f), new Vector2(250f, -48f), new Vector2(620f, 60f));
            status.rectTransform.pivot = new Vector2(0f, 0.5f);

            // scrolling list
            Image well = Image(w, "ListWell", Kit("Kit_PanelInsetDark"), null, true, true);
            Stretch(well.rectTransform, 34f, 150f, 34f, 410f);
            var scroll = well.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 40f;
            RectTransform viewport = Stretch(Node(well.transform, "Viewport"), 12f, 12f, 12f, 12f);
            viewport.gameObject.AddComponent<RectMask2D>();
            var vpImg = viewport.gameObject.AddComponent<Image>();
            vpImg.color = new Color(1f, 1f, 1f, 0f);
            vpImg.raycastTarget = true;
            RectTransform content = Node(viewport, "Rows");
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(6, 6, 8, 8);
            layout.spacing = 14f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport;
            scroll.content = content;

            RefillRowView template = BuildRow(content);

            TextMeshProUGUI foot = Text(w, "Footnote", "-", 28f, TextSoft, TextAlignmentOptions.Center, "Fredoka_SmallLabel");
            Place(foot.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 80f), new Vector2(880f, 90f));

            var view = p.Root.gameObject.AddComponent<RefillPopupView>();
            var so = new SerializedObject(view);
            so.FindProperty("_modal").objectReferenceValue = p.Modal;
            so.FindProperty("_closeButton").objectReferenceValue = p.Close;
            so.FindProperty("_headerIcon").objectReferenceValue = icon;
            so.FindProperty("_headerAmount").objectReferenceValue = amount;
            so.FindProperty("_headerStatus").objectReferenceValue = status;
            so.FindProperty("_scroll").objectReferenceValue = scroll;
            so.FindProperty("_rowRoot").objectReferenceValue = content;
            so.FindProperty("_rowTemplate").objectReferenceValue = template;
            so.FindProperty("_footnote").objectReferenceValue = foot;
            so.ApplyModifiedPropertiesWithoutUndo();
            return view;
        }

        // ================================================================== ENERGY REFILL panel (two offer cards)

        private static readonly Vector2 EnergyWindow = new Vector2(900f, 920f);

        /// <summary>Compact panel: gold "Energy Refill" banner, a status line, two cards side by side (free-with-ad
        /// left, Gems right) and a Friend Gifts link under them. Original art from the shared UI kit.</summary>
        private static EnergyRefillPanelView BuildEnergyPanel(Transform canvas, MenuModalQueue queue)
        {
            Popup p = BuildPopup(canvas, "EnergyRefillPanel", "Energy Refill", EnergyWindow, "Kit_Panel", "Kit_Button_Gold", queue, -10f);
            RectTransform w = p.Window;
            RectTransform header = (RectTransform)p.Title.transform.parent;
            header.sizeDelta = new Vector2(560f, 124f);

            TextMeshProUGUI status = Text(w, "Status", "Energy 0/60", 34f, TextSoft, TextAlignmentOptions.Center, "Fredoka_Subtitle");
            Place(status.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -184f), new Vector2(820f, 56f));

            EnergyRefillCardView ad = BuildCard(w, "AdCard", new Vector2(-200f, -500f), Art(Icons + "Refill_Ad.png"));
            EnergyRefillCardView gem = BuildCard(w, "GemCard", new Vector2(200f, -500f), Art(GemCurrency));

            Button friends = Button(w, "FriendGifts", "Kit_Button_Blue", "Friend Gifts", 38f, new Vector2(400f, 96f), out TextMeshProUGUI friendLabel);
            Place((RectTransform)friends.transform, new Vector2(0.5f, 0f), new Vector2(0f, 88f), new Vector2(400f, 96f));
            Image friendIcon = Image(friends.transform, "Icon", Art(Icons + "Refill_Friend.png"), null, false);
            friendIcon.preserveAspect = true;
            friendIcon.raycastTarget = false;
            Place(friendIcon.rectTransform, new Vector2(0f, 0.5f), new Vector2(58f, 4f), new Vector2(70f, 70f));
            Stretch(friendLabel.rectTransform, 96f, 8f, 24f, 8f);

            var view = p.Root.gameObject.AddComponent<EnergyRefillPanelView>();
            var so = new SerializedObject(view);
            so.FindProperty("_modal").objectReferenceValue = p.Modal;
            so.FindProperty("_closeButton").objectReferenceValue = p.Close;
            so.FindProperty("_status").objectReferenceValue = status;
            so.FindProperty("_adCard").objectReferenceValue = ad;
            so.FindProperty("_gemCard").objectReferenceValue = gem;
            so.FindProperty("_friendButton").objectReferenceValue = friends;
            so.FindProperty("_cardOffset").floatValue = 200f;
            so.FindProperty("_window").objectReferenceValue = w;
            so.FindProperty("_heightWithLink").floatValue = EnergyWindow.y;
            so.FindProperty("_heightWithoutLink").floatValue = 810f;
            so.ApplyModifiedPropertiesWithoutUndo();
            return view;
        }

        private static EnergyRefillCardView BuildCard(RectTransform window, string name, Vector2 position, Sprite buttonIcon)
        {
            Image bg = Image(window, name, Kit("Kit_PanelInsetDark"), null, true, false);
            Place(bg.rectTransform, new Vector2(0.5f, 1f), position, new Vector2(370f, 520f)); // top-anchored: the window may shrink from the bottom
            var group = bg.gameObject.AddComponent<CanvasGroup>();

            Glow(bg.transform, "IconGlow", "Kit_GlowGold", new Vector2(0f, 118f), 280f, false);
            Image icon = Image(bg.transform, "Icon", Art(EnergyCurrency), null, false);
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            Center(icon.rectTransform, new Vector2(0f, 118f), new Vector2(180f, 180f));

            TextMeshProUGUI amount = Text(bg.transform, "Amount", "+30", 72f, White, TextAlignmentOptions.Center, "Fredoka_Title");
            Center(amount.rectTransform, new Vector2(0f, -18f), new Vector2(340f, 90f));
            TextMeshProUGUI info = Text(bg.transform, "Info", "Left today: 3", 32f, TextSoft, TextAlignmentOptions.Center, "Fredoka_Subtitle");
            Center(info.rectTransform, new Vector2(0f, -88f), new Vector2(350f, 50f));

            Button button = Button(bg.transform, "Action", "Kit_Button_Green", "50", 48f, new Vector2(300f, 112f), out TextMeshProUGUI label);
            Center((RectTransform)button.transform, new Vector2(0f, -182f), new Vector2(300f, 112f));
            Image bIcon = Image(button.transform, "Icon", buttonIcon, null, false);
            bIcon.preserveAspect = true;
            bIcon.raycastTarget = false;
            Place(bIcon.rectTransform, new Vector2(0f, 0.5f), new Vector2(72f, 6f), new Vector2(72f, 72f));
            Stretch(label.rectTransform, 112f, 10f, 26f, 10f);
            label.alignment = TextAlignmentOptions.Center;

            var view = bg.gameObject.AddComponent<EnergyRefillCardView>();
            var so = new SerializedObject(view);
            so.FindProperty("_icon").objectReferenceValue = icon;
            so.FindProperty("_amount").objectReferenceValue = amount;
            so.FindProperty("_info").objectReferenceValue = info;
            so.FindProperty("_button").objectReferenceValue = button;
            so.FindProperty("_buttonImage").objectReferenceValue = button.targetGraphic as Image;
            so.FindProperty("_buttonIcon").objectReferenceValue = bIcon;
            so.FindProperty("_buttonLabel").objectReferenceValue = label;
            so.FindProperty("_enabledSprite").objectReferenceValue = Kit("Kit_Button_Green");
            so.FindProperty("_disabledSprite").objectReferenceValue = Kit("Kit_Button_Gray");
            so.FindProperty("_group").objectReferenceValue = group;
            so.ApplyModifiedPropertiesWithoutUndo();
            return view;
        }

        private static RefillRowView BuildRow(RectTransform parent)
        {
            Image bg = Image(parent, "RowTemplate", Kit("Kit_PanelInset"));
            var element = bg.gameObject.AddComponent<LayoutElement>();
            element.preferredHeight = element.minHeight = 196f;
            var group = bg.gameObject.AddComponent<CanvasGroup>();

            Image iconTile = Image(bg.transform, "IconTile", Kit("Kit_Card_Common"));
            Place(iconTile.rectTransform, new Vector2(0f, 0.5f), new Vector2(100f, 0f), new Vector2(160f, 160f));
            Image icon = Image(iconTile.transform, "Icon", null, null, false);
            icon.preserveAspect = true;
            Stretch(icon.rectTransform, 12f, 12f, 12f, 12f);

            TextMeshProUGUI title = Text(bg.transform, "Title", "Title", 42f, White, TextAlignmentOptions.Left, "Fredoka_Title");
            Place(title.rectTransform, new Vector2(0f, 0.5f), new Vector2(200f, 34f), new Vector2(420f, 60f));
            title.rectTransform.pivot = new Vector2(0f, 0.5f);
            TextMeshProUGUI desc = Text(bg.transform, "Description", "Description", 27f, TextSoft, TextAlignmentOptions.TopLeft, "Fredoka_SmallLabel");
            Place(desc.rectTransform, new Vector2(0f, 0.5f), new Vector2(200f, -36f), new Vector2(410f, 84f));
            desc.rectTransform.pivot = new Vector2(0f, 0.5f);
            desc.enableWordWrapping = true;

            Button button = Button(bg.transform, "Action", "Kit_Button_Green", "Go to", 36f, new Vector2(220f, 104f), out TextMeshProUGUI label);
            Place((RectTransform)button.transform, new Vector2(1f, 0.5f), new Vector2(-132f, -26f), new Vector2(220f, 92f));

            // bright pill above the button (readable even on a dimmed row)
            Image tag = Image(bg.transform, "Tag", Kit("Kit_Button_Gold"), null);
            Place(tag.rectTransform, new Vector2(1f, 1f), new Vector2(-132f, -30f), new Vector2(230f, 50f));
            TextMeshProUGUI tagText = Text(tag.transform, "Text", "COMING SOON", 24f, TextDark, TextAlignmentOptions.Center, "Fredoka_Button");
            Stretch(tagText.rectTransform, 8f, 2f, 8f, 2f);
            tag.gameObject.SetActive(false);

            var view = bg.gameObject.AddComponent<RefillRowView>();
            var so = new SerializedObject(view);
            so.FindProperty("_icon").objectReferenceValue = icon;
            so.FindProperty("_title").objectReferenceValue = title;
            so.FindProperty("_description").objectReferenceValue = desc;
            so.FindProperty("_button").objectReferenceValue = button;
            so.FindProperty("_buttonLabel").objectReferenceValue = label;
            so.FindProperty("_buttonImage").objectReferenceValue = button.targetGraphic as Image;
            so.FindProperty("_buttonEnabledSprite").objectReferenceValue = Kit("Kit_Button_Green");
            so.FindProperty("_buttonDisabledSprite").objectReferenceValue = Kit("Kit_Button_Gray");
            so.FindProperty("_tag").objectReferenceValue = tag.gameObject;
            so.FindProperty("_tagText").objectReferenceValue = tagText;
            so.FindProperty("_group").objectReferenceValue = group;
            so.ApplyModifiedPropertiesWithoutUndo();
            bg.gameObject.SetActive(false);
            return view;
        }
    }
}
