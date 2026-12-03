using System.Linq;
using AlienDefense.UI.Inventory;
using AlienDefense.UI.MainMenu;
using AlienDefense.UI.Profile;
using AlienDefense.UI.Saucers;
using AlienDefense.UI.UfoEvolution;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using P2 = AlienDefense.EditorTools.MetaSetup.MetaPhase2Setup;

namespace AlienDefense.EditorTools.Saucers
{
    /// <summary>AlienDefense/Setup/52. Build Galactic Saucer Hangar UI (MainMenu). A full-screen modal under the
    /// Inventory screen (same host as UFO Evolution):
    /// - header: GALACTIC HANGAR, real Coins / Gems (the profile wallet), close;
    /// - showcase: live 3D preview (shared preview camera, drag to rotate) on a holographic pad + 5 star icons (left),
    ///   info panel with name / rarity / specialization / status, three ability rows with their own icons and star
    ///   badges, EQUIP / UNLOCK + UPGRADE (right);
    /// - ALL SAUCERS header + owned count, four-column scrolling grid of card-art cells with Saucer Card progress;
    /// - bottom tabs BACK / SAUCERS / EVOLUTION with icons and press feedback;
    /// - UNLOCK / UPGRADE SAUCER popup and the SAUCER UNLOCKED reveal.
    /// The Inventory's "Saucers" card opens it. Run after menus 51 and 53. Refuses in Play mode.</summary>
    public static class SaucerHangarBuilder
    {
        private const string MainMenuPath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        private const string Kit = "Assets/_Game/Art/UI/Kit/";
        private const string PanelName = "SaucerHangarPanel";
        private const string StarOn = "Assets/_Game/Art/Sprite/Play/LevelUpdate/star.png";
        private const string StarOff = "Assets/_Game/Art/Sprite/Play/LevelUpdate/nostar.png";
        private const string LockIcon = "Assets/_Game/Art/Sprite/MainMenu/Level/LockIcon.png";

        private static Sprite S(string path) => AssetDatabase.LoadAssetAtPath<Sprite>(path);

        [MenuItem("AlienDefense/Setup/52. Build Galactic Saucer Hangar UI (MainMenu)")]
        private static void Menu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[SaucerHangar] exit Play mode first"); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Debug.Log(Build());
        }

        public static string Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "ABORT: exit Play mode first";
            Scene scene = SceneManager.GetSceneByPath(MainMenuPath);
            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(MainMenuPath, OpenSceneMode.Additive);
            try
            {
                GameObject[] roots = scene.GetRootGameObjects();
                InventoryScreenPresenter inventory = roots.SelectMany(r => r.GetComponentsInChildren<InventoryScreenPresenter>(true)).FirstOrDefault();
                MenuShellPresenter shell = roots.SelectMany(r => r.GetComponentsInChildren<MenuShellPresenter>(true)).FirstOrDefault();
                if (inventory == null || shell == null) return "ABORT: Inventory / MenuShell not found in MainMenu";
                var inventorySo = new SerializedObject(inventory);
                var preview = inventorySo.FindProperty("_ufoPreview").objectReferenceValue as ProfileUfoPreviewController;
                var inventoryView = inventorySo.FindProperty("_view").objectReferenceValue as InventoryScreenView;
                RawImage inventoryImage = inventoryView != null ? inventoryView.UfoPreview : null;
                var shellSo = new SerializedObject(shell);
                var evolution = shellSo.FindProperty("_ufoEvolutionPanel").objectReferenceValue as UfoEvolutionPanelPresenter;

                Transform host = inventory.transform;
                Transform old = host.Find(PanelName);
                if (old != null) Object.DestroyImmediate(old.gameObject);

                Button opener = WireOpener(inventory.transform);
                SaucerHangarPresenter presenter = BuildPanel(host, preview);
                var pso = new SerializedObject(presenter);
                pso.FindProperty("_ufoPreview").objectReferenceValue = preview;
                pso.FindProperty("_returnPreviewTarget").objectReferenceValue = inventoryImage;
                pso.FindProperty("_opener").objectReferenceValue = opener;
                pso.FindProperty("_evolutionPanel").objectReferenceValue = evolution;
                pso.ApplyModifiedPropertiesWithoutUndo();
                shellSo.FindProperty("_saucerHangar").objectReferenceValue = presenter;
                shellSo.ApplyModifiedPropertiesWithoutUndo();
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                return "[SaucerHangar] panel under " + host.name + ", opener " + (opener != null ? opener.name : "NOT FOUND") + ", evolution tab " + (evolution != null) + ", preview " + (preview != null);
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }
        }

        /// <summary>The Inventory's "Saucers" card (CurrentUFOInfo) opens the Hangar.</summary>
        private static Button WireOpener(Transform inventoryRoot)
        {
            Transform info = inventoryRoot.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "CurrentUFOInfo");
            if (info == null) return null;
            Transform card = info.Find("Card");
            GameObject target = card != null ? card.gameObject : info.gameObject;
            var image = target.GetComponent<Image>();
            if (image != null) image.raycastTarget = true;
            var button = target.GetComponent<Button>();
            if (button == null) button = target.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.ColorTint;
            return button;
        }

        // ================================================================== helpers

        private static RectTransform Stretch(string name, Transform parent, float l = 0f, float b = 0f, float r = 0f, float t = 0f) =>
            P2.Rect(name, parent, Vector2.zero, Vector2.one, new Vector2(l, b), new Vector2(-r, -t));

        private static RectTransform Box(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            RectTransform r = P2.Rect(name, parent, anchor, anchor, Vector2.zero, Vector2.zero);
            r.anchoredPosition = pos;
            r.sizeDelta = size;
            return r;
        }

        private static TMP_Text Label(string name, Transform parent, string text, float size, Vector2 anchor, Vector2 pos, Vector2 box, Color color, bool shadow = true,
            TextAlignmentOptions align = TextAlignmentOptions.Center, bool bold = true)
        {
            TMP_Text t = P2.Text(name, parent, text, size, anchor, pos, box, color, shadow);
            t.alignment = align;
            t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            return t;
        }

        private static Image Sliced(string name, Transform parent, Sprite sprite, Vector2 anchor, Vector2 pos, Vector2 size, Color color, bool raycast = false)
        {
            Image img = P2.Img(name, parent, sprite, anchor, pos, size, color);
            img.type = Image.Type.Sliced;
            img.raycastTarget = raycast;
            return img;
        }

        private static Image Icon(string name, Transform parent, Sprite sprite, Vector2 anchor, Vector2 pos, Vector2 size, Color color)
        {
            Image img = P2.Img(name, parent, sprite, anchor, pos, size, color);
            img.preserveAspect = true;
            return img;
        }

        private static Button KitButton(string name, Transform parent, string sprite, Vector2 anchor, Vector2 pos, Vector2 size, string text, float fontSize,
            out Image image, out TMP_Text label, Sprite icon = null)
        {
            image = Sliced(name, parent, S(Kit + sprite), anchor, pos, size, Color.white, true);
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            image.gameObject.AddComponent<AlienDefense.UI.Kit.UiPressScale>();
            float textOffset = icon != null ? 26f : 0f;
            label = Label("Label", image.transform, text, fontSize, new Vector2(0.5f, 0.5f), new Vector2(textOffset, 4f), size - new Vector2(30f + textOffset * 2f, 20f), Color.white);
            label.enableAutoSizing = true;
            label.fontSizeMin = fontSize * 0.6f;
            label.fontSizeMax = fontSize;
            if (icon != null) Icon("Icon", image.transform, icon, new Vector2(0f, 0.5f), new Vector2(48f, 4f), new Vector2(64f, 64f), Color.white);
            return button;
        }

        private const string UiArtDir = "Assets/_Game/Art/UFO/Saucers/UI";

        /// <summary>Square-cornered 9-sliced sprite (small radius, optional border, top sheen) generated once.</summary>
        private static Sprite UiSprite(string name, int w, int h, float radius, Color fill, Color border, float borderWidth, float sheen, int slice)
        {
            string path = UiArtDir + "/" + name + ".png";
            System.IO.Directory.CreateDirectory(UiArtDir);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = Mathf.Max(Mathf.Abs(x + 0.5f - w * 0.5f) - (w * 0.5f - radius), 0f);
                float dy = Mathf.Max(Mathf.Abs(y + 0.5f - h * 0.5f) - (h * 0.5f - radius), 0f);
                float d = Mathf.Sqrt(dx * dx + dy * dy) - radius;
                float a = Mathf.Clamp01(-d + 0.5f);
                if (a <= 0f) { px[x + y * w] = Color.clear; continue; }
                Color c = fill;
                float v = (y + 0.5f) / h;
                if (sheen > 0f && v > 0.55f) c = Color.Lerp(c, Color.white, sheen * (v - 0.55f) / 0.45f);
                if (borderWidth > 0f && -d < borderWidth) c = border;
                c.a *= a;
                px[x + y * w] = c;
            }

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            tex.Apply();
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spriteBorder = new Vector4(slice, slice, slice, slice);
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.SaveAndReimport();
            return S(path);
        }

        private static Sprite _barTrack, _barFill, _iconFrame, _artBorder, _artSheen;

        private static void EnsureBarArt()
        {
            _barTrack = UiSprite("T_SaucerBar_Track", 64, 40, 6f, new Color(0.03f, 0.05f, 0.12f, 0.96f), new Color(0.55f, 0.75f, 1f, 0.55f), 2f, 0f, 12);
            _barFill = UiSprite("T_SaucerBar_Fill", 48, 32, 4f, Color.white, Color.white, 0f, 0.35f, 8); // white: tinted per state
            _iconFrame = UiSprite("T_SaucerBar_IconFrame", 48, 48, 6f, new Color(0.03f, 0.05f, 0.12f, 1f), Color.white, 3f, 0f, 12);
            // rounded outline matching the artwork's baked corners (radius 72 / 1024 -> ~15 px at 214 px), centre empty
            _artBorder = UiSprite("T_SaucerCard_ArtBorder", 96, 96, 16f, Color.clear, Color.white, 4f, 0f, 24);
            _artSheen = UiSprite("T_SaucerCard_ArtSheen", 96, 96, 16f, new Color(1f, 1f, 1f, 0f), new Color(1f, 1f, 1f, 0f), 0f, 0.18f, 24);
        }

        /// <summary>Square progress bar: dark track with a thin light border, inset fill driven by its anchor (sliced
        /// corners never stretch), centred count label added by the caller.</summary>
        private static Image Bar(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, out Image fill)
        {
            Image bg = Sliced(name, parent, _barTrack, anchor, pos, size, Color.white);
            RectTransform fillRect = Stretch("Fill", bg.transform, 4f, 4f, 4f, 4f);
            fillRect.anchorMax = new Vector2(0.3f, 1f);
            fill = fillRect.gameObject.AddComponent<Image>();
            fill.sprite = _barFill;
            fill.type = Image.Type.Sliced;
            fill.color = new Color(0.25f, 0.75f, 1f);
            fill.raycastTarget = false;
            return bg;
        }

        /// <summary>Square card-art thumbnail with a rarity-tinted border (the frame is the tinted image).</summary>
        private static Image CardThumb(string name, Transform parent, Vector2 anchor, Vector2 pos, float size, out Image art)
        {
            Image frame = Sliced(name, parent, _iconFrame, anchor, pos, new Vector2(size, size), Color.white);
            RectTransform mask = Stretch("Mask", frame.transform, 3f, 3f, 3f, 3f);
            mask.gameObject.AddComponent<RectMask2D>();
            art = Stretch("Art", mask).gameObject.AddComponent<Image>();
            art.raycastTarget = false;
            return frame;
        }

        private static Image[] StarRow(string name, Transform parent, Vector2 anchor, Vector2 pos, float size, float spacing)
        {
            RectTransform row = Box(name, parent, anchor, pos, new Vector2(spacing * 5f, size));
            var stars = new Image[5];
            for (int i = 0; i < 5; i++) stars[i] = Icon("Star" + i, row, S(StarOff), new Vector2(0.5f, 0.5f), new Vector2((i - 2) * spacing, 0f), new Vector2(size, size), Color.white);
            return stars;
        }

        // ================================================================== panel

        private static SaucerHangarPresenter BuildPanel(Transform parent, ProfileUfoPreviewController preview)
        {
            EnsureBarArt();
            RectTransform host = Stretch(PanelName, parent);
            host.SetAsLastSibling();
            BottomNavPolishTool.MakeModalLayer(host.gameObject);
            var view = host.gameObject.AddComponent<SaucerHangarView>();
            var presenter = host.gameObject.AddComponent<SaucerHangarPresenter>();
            var pso = new SerializedObject(presenter);
            pso.FindProperty("_view").objectReferenceValue = view;
            pso.ApplyModifiedPropertiesWithoutUndo();

            RectTransform root = Stretch("Root", host);
            root.gameObject.AddComponent<AlienDefense.UI.FullScreenBackdrop>(); // covers the menu HUD and bottom nav
            Image bg = root.gameObject.AddComponent<Image>();
            bg.color = P2.Hex("070F26");
            bg.raycastTarget = true;
            RectTransform content = Stretch("Content", root, 0f, 24f, 0f, 70f); // notch / rounded-corner margin

            // ---------------- showcase (top half)
            RectTransform showcase = P2.Rect("Showcase", content, new Vector2(0f, 0.5f), Vector2.one, Vector2.zero, Vector2.zero);
            showcase.gameObject.AddComponent<RectMask2D>();
            RectTransform hangarRect = Box("HangarEnvironment", showcase, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Image hangar = hangarRect.gameObject.AddComponent<Image>();
            hangar.sprite = S("Assets/_Game/Art/UI/Profile/T_Prof_Hangar.png");
            hangar.color = new Color(0.78f, 0.86f, 1f);
            hangar.raycastTarget = false;
            var envelope = hangarRect.gameObject.AddComponent<AspectRatioFitter>();
            envelope.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            envelope.aspectRatio = 720f / 960f;
            Image focus = Stretch("FocusShade", showcase).gameObject.AddComponent<Image>();
            focus.sprite = S(Kit + "Kit_Vignette.png");
            focus.color = new Color(0.02f, 0.04f, 0.12f, 0.75f);
            focus.raycastTarget = false;

            // header
            RectTransform top = P2.Rect("Header", showcase, new Vector2(0f, 1f), Vector2.one, new Vector2(16f, -122f), new Vector2(-16f, -12f));
            Image headerBg = top.gameObject.AddComponent<Image>();
            headerBg.sprite = S(Kit + "Kit_PanelInsetDark.png");
            headerBg.type = Image.Type.Sliced;
            headerBg.color = new Color(0.05f, 0.09f, 0.22f, 0.82f);
            TMP_Text title = Label("Title", top, "GALACTIC HANGAR", 36f, new Vector2(0f, 0.5f), new Vector2(200f, 2f), new Vector2(376f, 80f), Color.white, true, TextAlignmentOptions.Left);
            title.enableAutoSizing = true;
            title.fontSizeMin = 22f;
            title.fontSizeMax = 36f;
            title.overflowMode = TextOverflowModes.Overflow;
            TMP_Text coins = Chip(top, "Coins", "Assets/_Game/Art/Sprite/MainMenu/Avatar/coinicon.png", new Vector2(520f, 0f));
            TMP_Text gems = Chip(top, "Gems", "Assets/_Game/Art/Sprite/MainMenu/Avatar/diamondicon.png", new Vector2(735f, 0f));
            Button close = P2.ImageButton("CloseButton", top, S(Kit + "Kit_Close.png"), new Vector2(1f, 0.5f), new Vector2(-50f, 0f), new Vector2(92f, 92f));
            close.gameObject.AddComponent<AlienDefense.UI.Kit.UiPressScale>();

            // preview (left 56 %)
            const float previewX = 0.29f;
            Icon("PadGlow", showcase, S("Assets/_Game/Art/UI/Profile/T_Prof_PadGlow.png"), new Vector2(previewX, 0.5f), new Vector2(0f, -205f), new Vector2(560f, 200f), new Color(0.35f, 0.9f, 1f, 0.8f)).preserveAspect = false;
            Icon("PadRing", showcase, S("Assets/_Game/Art/UI/Profile/T_Prof_Ring.png"), new Vector2(previewX, 0.5f), new Vector2(0f, -205f), new Vector2(470f, 110f), new Color(0.5f, 0.95f, 1f, 0.95f)).preserveAspect = false;
            RectTransform previewRect = Box("Preview", showcase, new Vector2(previewX, 0.5f), new Vector2(0f, -20f), new Vector2(640f, 480f));
            var previewImage = previewRect.gameObject.AddComponent<RawImage>();
            previewImage.raycastTarget = true; // drag surface
            var drag = previewRect.gameObject.AddComponent<ProfileUfoDragArea>();
            drag.Wire(preview);
            Image[] stars = StarRow("Stars", showcase, new Vector2(previewX, 0.5f), new Vector2(0f, -290f), 56f, 62f);

            // info panel (right)
            RectTransform info = Box("InfoPanel", showcase, new Vector2(1f, 0.5f), new Vector2(-236f, -52f), new Vector2(456f, 780f));
            P2.Sliced(info, S(Kit + "Kit_PanelInsetDark.png"), new Color(0.07f, 0.11f, 0.26f, 0.94f), false);
            Image plate = Sliced("NamePlate", info, S(Kit + "Kit_Header_Purple.png"), new Vector2(0.5f, 1f), new Vector2(0f, -48f), new Vector2(440f, 92f), Color.white);
            TMP_Text name = Label("Name", plate.transform, "Galactic Scout", 36f, new Vector2(0.5f, 0.5f), new Vector2(0f, 4f), new Vector2(410f, 70f), Color.white);
            name.enableAutoSizing = true;
            name.fontSizeMin = 22f;
            name.fontSizeMax = 36f;
            TMP_Text rarity = Label("Rarity", info, "COMMON", 24f, new Vector2(0f, 1f), new Vector2(118f, -116f), new Vector2(200f, 34f), Color.white, true, TextAlignmentOptions.Left);
            TMP_Text status = Label("Status", info, "EQUIPPED", 22f, new Vector2(1f, 1f), new Vector2(-124f, -116f), new Vector2(200f, 34f), Color.white, true, TextAlignmentOptions.Right);
            TMP_Text specialization = Label("Specialization", info, "", 20f, new Vector2(0.5f, 1f), new Vector2(0f, -152f), new Vector2(420f, 30f), new Color(0.74f, 0.84f, 1f), false, TextAlignmentOptions.Center, false);
            specialization.enableAutoSizing = true;
            specialization.fontSizeMin = 14f;
            specialization.fontSizeMax = 20f;
            var rows = new SaucerAbilityRowView[3];
            for (int i = 0; i < 3; i++) rows[i] = AbilityRow(info, i, new Vector2(0f, -248f - i * 156f));
            Button action = KitButton("ActionButton", info, "Kit_Button_Gray.png", new Vector2(0f, 0f), new Vector2(150f, 56f), new Vector2(270f, 96f), "EQUIP", 34f, out Image actionImage, out TMP_Text actionLabel);
            Button upgrade = KitButton("UpgradeButton", info, "Kit_Button_Purple.png", new Vector2(1f, 0f), new Vector2(-96f, 56f), new Vector2(170f, 96f), "UPGRADE", 26f, out _, out TMP_Text upgradeLabel);

            // ---------------- collection header + grid
            Image header = Sliced("CollectionHeader", content, S(Kit + "Kit_Header_Blue.png"), new Vector2(0.5f, 0.5f), new Vector2(0f, -44f), new Vector2(1048f, 100f), Color.white);
            Label("Title", header.transform, "ALL SAUCERS", 44f, new Vector2(0.5f, 0.5f), new Vector2(0f, 4f), new Vector2(560f, 80f), Color.white);
            TMP_Text owned = Label("Owned", header.transform, "Owned 1/15", 26f, new Vector2(1f, 0.5f), new Vector2(-130f, 2f), new Vector2(220f, 50f), new Color(0.88f, 0.96f, 1f), true, TextAlignmentOptions.Right);

            RectTransform scrollRect = P2.Rect("Scroll", content, Vector2.zero, new Vector2(1f, 0.5f), new Vector2(16f, 176f), new Vector2(-16f, -98f));
            Image scrollBg = scrollRect.gameObject.AddComponent<Image>();
            scrollBg.sprite = S(Kit + "Kit_PanelInsetDark.png");
            scrollBg.type = Image.Type.Sliced;
            scrollBg.color = new Color(0.1f, 0.16f, 0.42f, 0.85f);
            var scroll = scrollRect.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 30f;
            RectTransform viewport = Stretch("Viewport", scrollRect, 8f, 8f, 8f, 8f);
            viewport.gameObject.AddComponent<RectMask2D>();
            Image vpImage = viewport.gameObject.AddComponent<Image>();
            vpImage.color = new Color(1f, 1f, 1f, 0.001f);
            RectTransform grid = P2.Rect("Grid", viewport, new Vector2(0f, 1f), Vector2.one, Vector2.zero, Vector2.zero);
            grid.pivot = new Vector2(0.5f, 1f);
            var layout = grid.gameObject.AddComponent<GridLayoutGroup>();
            layout.cellSize = new Vector2(236f, 316f);
            layout.spacing = new Vector2(14f, 16f);
            layout.padding = new RectOffset(8, 8, 18, 40);
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = 4;
            layout.childAlignment = TextAnchor.UpperCenter;
            var fitter = grid.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport;
            scroll.content = grid;
            SaucerCardView template = BuildCard(grid);

            // ---------------- bottom tabs
            RectTransform nav = P2.Rect("BottomTabs", content, Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 168f));
            Image navBg = nav.gameObject.AddComponent<Image>();
            navBg.sprite = S(Kit + "Kit_PanelInset.png");
            navBg.type = Image.Type.Sliced;
            navBg.color = P2.Hex("174AA6");
            Button back = KitButton("BackButton", nav, "Kit_Button_Blue.png", new Vector2(0f, 0.5f), new Vector2(128f, 0f), new Vector2(210f, 124f), "BACK", 30f, out _, out _, S("Assets/_Game/Art/UI/Profile/T_Prof_IconBack.png"));
            Button saucersTab = KitButton("SaucersTab", nav, "Kit_Tab_Active.png", new Vector2(0.5f, 0.5f), new Vector2(-40f, 8f), new Vector2(290f, 140f), "SAUCERS", 30f, out _, out _, S("Assets/_Game/Art/Sprite/Play/LevelUpdate/ufoicon.png"));
            saucersTab.interactable = false; // current tab
            Button evolutionTab = KitButton("EvolutionTab", nav, "Kit_Tab_Idle.png", new Vector2(1f, 0.5f), new Vector2(-170f, 0f), new Vector2(300f, 124f), "EVOLUTION", 28f, out _, out _, S("Assets/_Game/Art/Sprite/Play/HUD/icon-arrow-up-green.png"));

            view.EditorSetupShell(root.gameObject, close, back, evolutionTab, coins, gems);
            view.EditorSetupShowcase(previewImage, stars, S(StarOn), S(StarOff), name, plate, rarity, specialization, status, rows, action, actionImage, actionLabel, upgrade, upgradeLabel);
            view.EditorSetupCollection(owned, grid, template, scroll);
            BuildPopup(content, view);
            BuildReveal(content, view);
            root.gameObject.SetActive(false);
            return presenter;
        }

        private static TMP_Text Chip(Transform parent, string name, string icon, Vector2 pos)
        {
            Image bg = Sliced(name, parent, S(Kit + "Kit_Capsule.png"), new Vector2(0f, 0.5f), pos, new Vector2(196f, 62f), new Color(0.03f, 0.05f, 0.14f, 0.9f));
            Icon("Icon", bg.transform, S(icon), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(64f, 64f), Color.white);
            TMP_Text t = Label("Amount", bg.transform, "0", 28f, new Vector2(0.5f, 0.5f), new Vector2(20f, 0f), new Vector2(138f, 50f), Color.white, true, TextAlignmentOptions.Right);
            t.enableAutoSizing = true;
            t.fontSizeMin = 18f;
            t.fontSizeMax = 28f;
            return t;
        }

        private static SaucerAbilityRowView AbilityRow(Transform parent, int index, Vector2 pos)
        {
            RectTransform row = Box("Ability" + index, parent, new Vector2(0.5f, 1f), pos, new Vector2(432f, 146f));
            var group = row.gameObject.AddComponent<CanvasGroup>();
            Image bg = row.gameObject.AddComponent<Image>();
            bg.sprite = S(Kit + "Kit_PanelInset.png");
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.16f, 0.24f, 0.5f, 0.85f);
            bg.raycastTarget = false;
            Image accent = Sliced("Accent", row, S(Kit + "Kit_Capsule.png"), new Vector2(0f, 0.5f), new Vector2(5f, 0f), new Vector2(10f, 126f), Color.green);
            Image iconFrame = Sliced("IconFrame", row, S(Kit + "Kit_PanelInsetDark.png"), new Vector2(0f, 0.5f), new Vector2(76f, 0f), new Vector2(118f, 118f), new Color(0.05f, 0.07f, 0.16f, 1f));
            Image icon = Icon("Icon", iconFrame.transform, null, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(106f, 106f), Color.white);
            Image badge = Icon("StarBadge", row, S(StarOn), new Vector2(0f, 1f), new Vector2(30f, -24f), new Vector2(50f, 50f), Color.white);
            TMP_Text badgeLabel = Label("Stars", badge.transform, "1", 22f, new Vector2(0.5f, 0.5f), new Vector2(0f, -2f), new Vector2(40f, 34f), Color.white);
            TMP_Text title = Label("Name", row, "Ability", 24f, new Vector2(0f, 1f), new Vector2(276f, -26f), new Vector2(270f, 34f), Color.white, true, TextAlignmentOptions.Left);
            title.enableAutoSizing = true;
            title.fontSizeMin = 16f;
            title.fontSizeMax = 24f;
            TMP_Text desc = Label("Description", row, "", 18f, new Vector2(0f, 1f), new Vector2(276f, -86f), new Vector2(276f, 84f), new Color(0.88f, 0.92f, 1f), false, TextAlignmentOptions.TopLeft, false);
            desc.textWrappingMode = TextWrappingModes.Normal;
            desc.enableAutoSizing = true;
            desc.fontSizeMin = 13f;
            desc.fontSizeMax = 18f;
            Image lockIcon = Icon("Lock", row, S(LockIcon), new Vector2(1f, 1f), new Vector2(-24f, -26f), new Vector2(34f, 40f), Color.white);
            Image concept = Sliced("ConceptTag", row, S(Kit + "Kit_Capsule.png"), new Vector2(0f, 0f), new Vector2(76f, 10f), new Vector2(112f, 26f), new Color(0.95f, 0.6f, 0.15f, 1f));
            Label("Label", concept.transform, "CONCEPT", 15f, new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), new Vector2(104f, 22f), Color.white, false);
            var view = row.gameObject.AddComponent<SaucerAbilityRowView>();
            view.EditorSetup(group, accent, badge, badgeLabel, icon, title, desc, lockIcon.gameObject, concept.gameObject);
            return view;
        }

        private static SaucerCardView BuildCard(Transform grid)
        {
            RectTransform card = P2.Rect("CardTemplate", grid, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            card.sizeDelta = new Vector2(236f, 316f);
            RectTransform body = Stretch("Body", card);
            Image ready = Stretch("ReadyGlow", body, -18f, -18f, -18f, -18f).gameObject.AddComponent<Image>();
            ready.sprite = S(Kit + "Kit_Glow.png");
            ready.color = new Color(0.4f, 1f, 0.45f, 0.85f);
            ready.raycastTarget = false;
            Image frame = Stretch("Frame", body).gameObject.AddComponent<Image>();
            frame.sprite = S(Kit + "Kit_Card_Common.png");
            frame.type = Image.Type.Sliced;
            frame.raycastTarget = true;
            var button = frame.gameObject.AddComponent<Button>();
            button.targetGraphic = frame;
            button.transition = Selectable.Transition.None;
            frame.gameObject.AddComponent<AlienDefense.UI.Kit.UiPressScale>();
            RectTransform artMask = Box("ArtMask", frame.transform, new Vector2(0.5f, 1f), new Vector2(0f, -116f), new Vector2(214f, 214f));
            artMask.gameObject.AddComponent<RectMask2D>();
            Image art = Stretch("Art", artMask).gameObject.AddComponent<Image>();
            art.raycastTarget = false;
            Image sheen = Sliced("ArtSheen", frame.transform, _artSheen, new Vector2(0.5f, 1f), new Vector2(0f, -116f), new Vector2(214f, 214f), Color.white);
            Image artBorder = Sliced("ArtBorder", frame.transform, _artBorder, new Vector2(0.5f, 1f), new Vector2(0f, -116f), new Vector2(214f, 214f), Color.white);
            Image strip = Sliced("NameStrip", frame.transform, S(Kit + "Kit_Capsule.png"), new Vector2(0.5f, 1f), new Vector2(0f, -210f), new Vector2(214f, 36f), Color.black);
            TMP_Text name = Label("Name", strip.transform, "Saucer", 20f, new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), new Vector2(204f, 30f), Color.white);
            name.enableAutoSizing = true;
            name.fontSizeMin = 13f;
            name.fontSizeMax = 20f;
            Image[] stars = new Image[5];
            for (int i = 0; i < 5; i++) stars[i] = Icon("Star" + i, frame.transform, S(StarOff), new Vector2(0.5f, 0f), new Vector2((i - 2) * 30f, 66f), new Vector2(28f, 28f), Color.white);
            // progress row: square card thumbnail (rarity border) + square bar with the count centred
            Image thumbFrame = CardThumb("CardIcon", frame.transform, new Vector2(0f, 0f), new Vector2(36f, 30f), 40f, out Image cardIcon);
            Image bar = Bar("Progress", frame.transform, new Vector2(0f, 0f), new Vector2(137f, 30f), new Vector2(150f, 32f), out Image fill);
            TMP_Text progress = Label("Count", bar.transform, "0/20", 19f, new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(144f, 28f), Color.white);
            progress.fontSizeMin = 13f;
            progress.fontSizeMax = 19f;
            progress.enableAutoSizing = true;
            Image lockIcon = Icon("Lock", frame.transform, S(LockIcon), new Vector2(1f, 1f), new Vector2(-30f, -34f), new Vector2(44f, 52f), Color.white);
            Image equipped = Sliced("Equipped", frame.transform, S(Kit + "Kit_Ribbon.png"), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(180f, 46f), P2.Hex("3FBF4F"));
            Label("Label", equipped.transform, "EQUIPPED", 21f, new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(170f, 38f), Color.white);
            Image selection = Stretch("Selection", body, -6f, -6f, -6f, -6f).gameObject.AddComponent<Image>();
            selection.sprite = S(Kit + "Kit_Card_Selected.png");
            selection.type = Image.Type.Sliced;
            selection.fillCenter = false;
            selection.color = new Color(0.5f, 1f, 1f, 1f);
            selection.raycastTarget = false;
            var view = card.gameObject.AddComponent<SaucerCardView>();
            view.EditorSetup(button, body, frame, art, strip, name, lockIcon.gameObject, equipped.gameObject, selection, ready.gameObject, stars, fill, cardIcon, progress, S(StarOn), S(StarOff));
            view.EditorSetupThumbFrame(thumbFrame);
            view.EditorSetupArtBorder(artBorder);
            return view;
        }

        private static void BuildPopup(RectTransform content, SaucerHangarView view)
        {
            RectTransform popup = Stretch("UnlockPopup", content);
            popup.gameObject.AddComponent<AlienDefense.UI.FullScreenBackdrop>();
            Image dim = popup.gameObject.AddComponent<Image>();
            dim.color = new Color(0f, 0.01f, 0.05f, 0.78f);
            dim.raycastTarget = true;
            RectTransform panel = Box("Panel", popup, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(820f, 1040f));
            P2.Sliced(panel, S(Kit + "Kit_Panel.png"), P2.Hex("2A6FD0"), true);
            Image head = Sliced("Header", panel, S(Kit + "Kit_Header_Orange.png"), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(600f, 112f), Color.white);
            TMP_Text title = Label("Title", head.transform, "UNLOCK SAUCER", 44f, new Vector2(0.5f, 0.5f), new Vector2(0f, 4f), new Vector2(560f, 80f), Color.white);
            Button close = P2.ImageButton("CloseButton", panel, S(Kit + "Kit_Close.png"), new Vector2(1f, 1f), new Vector2(-40f, -40f), new Vector2(96f, 96f));
            close.gameObject.AddComponent<AlienDefense.UI.Kit.UiPressScale>();
            Image frame = Sliced("ArtFrame", panel, S(Kit + "Kit_Card_Common.png"), new Vector2(0.5f, 1f), new Vector2(0f, -330f), new Vector2(380f, 380f), Color.white);
            RectTransform artMask = Stretch("ArtMask", frame.transform, 14f, 14f, 14f, 14f);
            artMask.gameObject.AddComponent<RectMask2D>();
            Image art = Stretch("Art", artMask).gameObject.AddComponent<Image>();
            art.raycastTarget = false;
            TMP_Text name = Label("Name", panel, "", 38f, new Vector2(0.5f, 1f), new Vector2(0f, -560f), new Vector2(720f, 54f), Color.white);
            TMP_Text rarity = Label("Rarity", panel, "", 24f, new Vector2(0.5f, 1f), new Vector2(0f, -600f), new Vector2(720f, 34f), Color.white);
            TMP_Text stars = Label("Stars", panel, "", 24f, new Vector2(0.5f, 1f), new Vector2(0f, -640f), new Vector2(720f, 34f), P2.Hex("FFD84A"));
            CardThumb("CardIcon", panel, new Vector2(0.5f, 1f), new Vector2(-262f, -700f), 64f, out Image barIcon);
            Image bar = Bar("Progress", panel, new Vector2(0.5f, 1f), new Vector2(40f, -700f), new Vector2(520f, 52f), out Image fill);
            TMP_Text progress = Label("Count", bar.transform, "0 / 20", 28f, new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(500f, 44f), Color.white);
            RectTransform ability = Box("NewAbility", panel, new Vector2(0.5f, 1f), new Vector2(0f, -780f), new Vector2(700f, 70f));
            Image abilityIcon = Icon("Icon", ability, null, new Vector2(0f, 0.5f), new Vector2(40f, 0f), new Vector2(64f, 64f), Color.white);
            TMP_Text abilityName = Label("Name", ability, "", 26f, new Vector2(0f, 0.5f), new Vector2(390f, 0f), new Vector2(600f, 50f), P2.Hex("C9B6FF"), true, TextAlignmentOptions.Left);
            TMP_Text message = Label("Message", panel, "", 22f, new Vector2(0.5f, 0f), new Vector2(0f, 196f), new Vector2(720f, 70f), new Color(0.9f, 0.95f, 1f), false, TextAlignmentOptions.Center, false);
            message.textWrappingMode = TextWrappingModes.Normal;
            Button confirm = KitButton("ConfirmButton", panel, "Kit_Button_Green.png", new Vector2(0.5f, 0f), new Vector2(0f, 90f), new Vector2(400f, 112f), "UNLOCK", 32f, out Image confirmImage, out TMP_Text confirmLabel);
            view.EditorSetupPopup(popup.gameObject, panel, title, close, confirm, confirmImage, confirmLabel, art, frame, name, rarity, fill, progress, message, stars, ability.gameObject, abilityIcon, abilityName);
            view.EditorSetupPopupCardIcon(barIcon);
            popup.gameObject.SetActive(false);
        }

        private static void BuildReveal(RectTransform content, SaucerHangarView view)
        {
            RectTransform reveal = Stretch("Reveal", content);
            reveal.gameObject.AddComponent<AlienDefense.UI.FullScreenBackdrop>();
            Image dim = reveal.gameObject.AddComponent<Image>();
            dim.color = new Color(0f, 0.01f, 0.06f, 0.9f);
            var skip = reveal.gameObject.AddComponent<Button>();
            skip.targetGraphic = dim;
            skip.transition = Selectable.Transition.None;
            Image rays = Icon("Rays", reveal, S(Kit + "Kit_Rays.png"), new Vector2(0.5f, 0.5f), new Vector2(0f, 120f), new Vector2(1100f, 1100f), new Color(1f, 0.9f, 0.5f, 0.45f));
            rays.raycastTarget = false;
            Icon("Sparkle", reveal, S(Kit + "Kit_Sparkle.png"), new Vector2(0.5f, 0.5f), new Vector2(0f, 120f), new Vector2(700f, 700f), new Color(0.7f, 0.95f, 1f, 0.7f)).raycastTarget = false;
            TMP_Text headline = Label("Headline", reveal, "SAUCER UNLOCKED", 62f, new Vector2(0.5f, 0.5f), new Vector2(0f, 560f), new Vector2(980f, 90f), P2.Hex("FFE27A"));
            RectTransform card = Box("Card", reveal, new Vector2(0.5f, 0.5f), new Vector2(0f, 120f), new Vector2(520f, 520f));
            Image frame = Stretch("Frame", card).gameObject.AddComponent<Image>();
            frame.sprite = S(Kit + "Kit_Card_Common.png");
            frame.type = Image.Type.Sliced;
            frame.raycastTarget = false;
            RectTransform mask = Stretch("ArtMask", card, 18f, 18f, 18f, 18f);
            mask.gameObject.AddComponent<RectMask2D>();
            Image art = Stretch("Art", mask).gameObject.AddComponent<Image>();
            art.raycastTarget = false;
            TMP_Text name = Label("Name", reveal, "", 44f, new Vector2(0.5f, 0.5f), new Vector2(0f, -190f), new Vector2(900f, 64f), Color.white);
            Image[] stars = StarRow("Stars", reveal, new Vector2(0.5f, 0.5f), new Vector2(0f, -262f), 70f, 80f);
            Button equip = KitButton("EquipButton", reveal, "Kit_Button_Green.png", new Vector2(0.5f, 0.5f), new Vector2(-170f, -400f), new Vector2(300f, 110f), "EQUIP", 34f, out _, out _);
            Button cont = KitButton("ContinueButton", reveal, "Kit_Button_Blue.png", new Vector2(0.5f, 0.5f), new Vector2(170f, -400f), new Vector2(300f, 110f), "CONTINUE", 30f, out _, out _);
            view.EditorSetupReveal(reveal.gameObject, skip, (RectTransform)rays.transform, card, art, frame, headline, name, stars, equip, cont);
            reveal.gameObject.SetActive(false);
        }
    }
}
