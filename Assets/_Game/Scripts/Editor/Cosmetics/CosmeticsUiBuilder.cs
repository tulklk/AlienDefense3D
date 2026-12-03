using System.Collections.Generic;
using System.IO;
using AlienDefense.Online.Social;
using AlienDefense.UI;
using AlienDefense.UI.Leaderboard;
using AlienDefense.UI.Profile;
using AlienDefense.UI.Social;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static AlienDefense.EditorTools.Galactic.GalacticBuild;
using static AlienDefense.EditorTools.MenuUi.MenuUiFactory;

namespace AlienDefense.EditorTools.Cosmetics
{
    /// <summary>Galactic Commanders Collection v2 integration (idempotent, menu Cosmetics/4):
    /// 1. imports the owner-supplied art (Assets/_Game/Art/Avatar/NN.png, Assets/_Game/Art/Frames/NN_name.png) as UI sprites - files untouched;
    /// 2. CosmeticArtLibrary: slot NN -> cosmetic id (catalog), frame geometry 3 (portrait opening 65% of the frame, measured);
    /// 3. existing frame overlays (rows, profiles, Hall of Honor, main menu) are resized once to geometry 3;
    /// 4. paints the effect overlay sprites and writes CosmeticFx.asset (20 unique premium profiles + 4 reveals);
    /// 5. (re)builds the Edit Profile shop popup and the animated profile-card avatar, wires every reference.</summary>
    public static class CosmeticsUiBuilder
    {
        public const string LibraryPath = "Assets/_Game/Data/Social/CosmeticArt.asset";
        public const string FxLibraryPath = "Assets/_Game/Data/Social/CosmeticFx.asset";
        public const string AvatarDir = "Assets/_Game/Art/Avatar";
        public const string FrameDir = "Assets/_Game/Art/Frames";
        public const string FxDir = "Assets/_Game/Art/Cosmetics/Fx";
        private const string CoinIconPath = "Assets/_Game/Art/Sprite/MainMenu/Avatar/coinicon.png";
        private const string GemIconPath = "Assets/_Game/Art/Sprite/MainMenu/Avatar/diamondicon.png";
        private const string MainMenuScene = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        private const string PopupNode = "EditProfilePanel";
        private const string CardNode = "CosmeticCard";
        private const int PopupOrder = 432;

        /// <summary>Supplied frames: portrait opening 667 / 1024 px, centred (measured on all 20). The portrait is drawn a little larger so
        /// its square corners tuck under the ring.</summary>
        public const float OpeningFraction = 667f / 1024f;
        public const float PortraitFraction = 0.665f;
        public const int Geometry = 3;

        private static readonly string[] OverlayPrefabs =
        {
            "Assets/_Game/Prefabs/UI/Social/AchievementCenterPanel.prefab", "Assets/_Game/Prefabs/UI/Social/PublicPlayerProfilePanel.prefab",
            "Assets/_Game/Prefabs/UI/Social/SocialRow.prefab",
        };

        /// <summary>Frame overlay size for a portrait box of the given size (the opening hugs the portrait).</summary>
        public static float OverlayFor(float portrait) => portrait / OpeningFraction * 0.985f;

        /// <summary>overlay / portrait ratio used by each frame geometry generation (1 = Phase 3 art, 2 = procedural set, 3 = supplied art).</summary>
        private static float Ratio(int geometry) => geometry <= 1 ? 256f / 156f : geometry == 2 ? 0.97f / 0.74f : 0.985f / OpeningFraction;

        [MenuItem("AlienDefense/Cosmetics/4. Integrate Supplied Collection + Shop Popup")]
        public static void Build() => Debug.Log("[Cosmetics] " + Run());

        public static string Run()
        {
            // never rebuild the runtime copy of the scene (changes would be lost and live presenters would hold destroyed views)
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "ABORT: exit Play mode first";
            var log = new List<string>();
            CosmeticArtLibrary lib = AssetDatabase.LoadAssetAtPath<CosmeticArtLibrary>(LibraryPath);
            if (lib == null) return "ABORT: no CosmeticArtLibrary at " + LibraryPath + " (run Social/UI 4 first)";
            ConfigureImports(AvatarDir, 512);
            ConfigureImports(FrameDir, 512);
            List<Sprite> avatars = AvatarSprites();
            if (avatars.Count != 20) return "ABORT: " + avatars.Count + "/20 supplied avatar sprites in " + AvatarDir;
            int oldGeometry = lib.FrameGeometry;
            if (!ApplyLibrary(lib)) return "ABORT: a supplied frame is missing in " + FrameDir;
            log.Add("library: 20 supplied frames + 20 supplied avatars, geometry " + Geometry);
            CosmeticFxLibrary fx = BuildFxLibrary();
            log.Add("fx library: " + fx.Profiles.Count + " profiles");

            Scene scene = EditorSceneManager.GetActiveScene();
            if (scene.path != MainMenuScene)
            {
                if (scene.isDirty) return "ABORT: active scene has unsaved changes";
                scene = EditorSceneManager.OpenScene(MainMenuScene, OpenSceneMode.Single);
            }

            if (oldGeometry != Geometry) log.Add(ResizeOverlays(scene, Ratio(Geometry) / Ratio(oldGeometry)));
            Transform canvas = GameObject.Find("Canvas")?.transform;
            if (canvas == null) return "ABORT: no Canvas in MainMenu";
            _roundedPortrait = CosmeticUiPainter.RoundedPortrait();
            _selectSprite = CosmeticUiPainter.SelectCorners();
            _lockSprite = CosmeticUiPainter.Lock();
            _priceSprite = CosmeticUiPainter.PriceBar();
            log.Add("grid chrome: rounded portraits, corner-bracket selection, padlock, price bar");
            EditProfileView view = BuildPopup(canvas, fx);
            log.Add("Edit Profile shop popup built");

            var social = Object.FindFirstObjectByType<SocialMenuPresenter>(FindObjectsInactive.Include);
            Image menuAvatar = canvas.Find("SafeArea/TopHUD/TopHUD/PlayerProfileWidget/AvatarImage")?.GetComponent<Image>();
            CosmeticAvatarView hud = BuildMenuCosmetic(menuAvatar, fx);
            // default art baked in: no white square before the presenter's first refresh
            hud?.Set(lib.Avatar(CosmeticCatalog.DefaultAvatar), lib.Frame(CosmeticCatalog.DefaultFrame));
            log.Add(hud != null ? "HUD avatar animated (" + HudSize + " px)" : "HUD avatar MISSING");
            if (social != null)
            {
                W(social, ("_editProfile", view), ("_menuAvatar", menuAvatar), ("_menuCosmetic", hud));
                WArray(social, "_avatars", avatars.ToArray());
            }

            foreach (var profile in Object.FindObjectsByType<ProfilePresenter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                CosmeticAvatarView card = BuildProfileCard(profile, fx);
                card?.Set(lib.Avatar(CosmeticCatalog.DefaultAvatar), lib.Frame(CosmeticCatalog.DefaultFrame));
                W(profile, ("_socialMenu", social), ("_cardCosmetic", card), ("_cosmeticArt", lib));
                log.Add("profile card avatar " + (card != null ? "built" : "MISSING"));
            }

            foreach (var board in Object.FindObjectsByType<LeaderboardPresenter>(FindObjectsInactive.Include, FindObjectsSortMode.None)) WArray(board, "_avatars", avatars.ToArray());
            log.Add(AlienDefense.EditorTools.Profile.ProfilePremiumV2.Apply(scene)); // premium V2 restyle on top of the rebuilt popup
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            return string.Join("; ", log);
        }

        // ------------------------------------------------------------------ supplied art

        public static void ConfigureImports(string dir, int maxSize)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { dir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is TextureImporter imp)) continue;
                TextureImporterPlatformSettings android = imp.GetPlatformTextureSettings("Android");
                bool ok = imp.textureType == TextureImporterType.Sprite && imp.spriteImportMode == SpriteImportMode.Single && !imp.mipmapEnabled && !imp.isReadable
                    && imp.maxTextureSize == maxSize && imp.wrapMode == TextureWrapMode.Clamp && android.overridden && android.format == TextureImporterFormat.ASTC_6x6
                    && android.maxTextureSize == maxSize;
                if (ok) continue;
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.alphaSource = TextureImporterAlphaSource.FromInput;
                imp.alphaIsTransparency = true;
                imp.mipmapEnabled = false;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.filterMode = FilterMode.Bilinear;
                imp.isReadable = false;
                imp.maxTextureSize = maxSize;
                imp.textureCompression = TextureImporterCompression.CompressedHQ;
                android.overridden = true;
                android.maxTextureSize = maxSize;
                android.format = TextureImporterFormat.ASTC_6x6;
                imp.SetPlatformTextureSettings(android);
                imp.SaveAndReimport();
            }
        }

        /// <summary>Supplied file of a slot: avatars "NN.png", frames "NN_*.png".</summary>
        public static string SuppliedPath(CosmeticKind kind, int slot)
        {
            string nn = slot.ToString("00");
            if (kind == CosmeticKind.Avatar) return AvatarDir + "/" + nn + ".png";
            foreach (string f in Directory.GetFiles(FrameDir, nn + "_*.png")) return f.Replace('\\', '/');
            return null;
        }

        public static List<Sprite> AvatarSprites()
        {
            var list = new List<Sprite>();
            var defs = new List<CosmeticDefinition>();
            CosmeticCatalog.Of(CosmeticKind.Avatar, defs);
            foreach (CosmeticDefinition d in defs)
            {
                Sprite s = AssetDatabase.LoadAssetAtPath<Sprite>(SuppliedPath(CosmeticKind.Avatar, d.Slot));
                if (s != null) list.Add(s);
            }

            return list;
        }

        /// <summary>Also called by the Phase 3 social builder so a re-run never restores older frame art.</summary>
        public static bool ApplyLibrary(CosmeticArtLibrary lib)
        {
            var frames = new List<CosmeticArtLibrary.Entry>();
            var avatars = new List<CosmeticArtLibrary.Entry>();
            foreach (CosmeticKind kind in new[] { CosmeticKind.Frame, CosmeticKind.Avatar })
            {
                var defs = new List<CosmeticDefinition>();
                CosmeticCatalog.Of(kind, defs);
                foreach (CosmeticDefinition d in defs)
                {
                    string path = SuppliedPath(kind, d.Slot);
                    Sprite s = path != null ? AssetDatabase.LoadAssetAtPath<Sprite>(path) : null;
                    if (s == null) return false;
                    (kind == CosmeticKind.Frame ? frames : avatars).Add(new CosmeticArtLibrary.Entry { Id = d.Id, Sprite = s });
                }
            }

            lib.EditorSetCollection(frames.ToArray(), avatars.ToArray(), Geometry);
            EditorUtility.SetDirty(lib);
            return true;
        }

        private static string ResizeOverlays(Scene scene, float factor)
        {
            int n = 0;
            foreach (string path in OverlayPrefabs)
            {
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    foreach (Image img in root.GetComponentsInChildren<Image>(true))
                    {
                        if (img.name != "CosmeticFrame" && img.name != "SocialFrame") continue;
                        img.rectTransform.sizeDelta *= factor;
                        n++;
                    }

                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            foreach (GameObject go in scene.GetRootGameObjects())
            {
                foreach (Image img in go.GetComponentsInChildren<Image>(true))
                {
                    if ((img.name == "CosmeticFrame" || img.name == "SocialFrame") && PrefabUtility.GetCorrespondingObjectFromSource(img) == null)
                    {
                        img.rectTransform.sizeDelta *= factor;
                        n++;
                    }
                }
            }

            return "frame overlays resized x" + factor.ToString("0.000") + ": " + n;
        }

        // ------------------------------------------------------------------ effects

        public static CosmeticFxLibrary BuildFxLibrary()
        {
            Directory.CreateDirectory(FxDir);
            var names = System.Enum.GetNames(typeof(CosmeticFxSprite));
            foreach (CosmeticFxSprite s in System.Enum.GetValues(typeof(CosmeticFxSprite)))
            {
                string path = FxDir + "/fx_" + s.ToString().ToLowerInvariant() + ".png";
                if (File.Exists(path)) continue;
                Texture2D t = CosmeticFxPainter.Paint(s);
                File.WriteAllBytes(path, t.EncodeToPNG());
                Object.DestroyImmediate(t);
            }

            AssetDatabase.Refresh();
            ConfigureImports(FxDir, 256);
            var sprites = new Sprite[names.Length];
            foreach (CosmeticFxSprite s in System.Enum.GetValues(typeof(CosmeticFxSprite)))
            {
                sprites[(int)s] = AssetDatabase.LoadAssetAtPath<Sprite>(FxDir + "/fx_" + s.ToString().ToLowerInvariant() + ".png");
            }

            var fx = AssetDatabase.LoadAssetAtPath<CosmeticFxLibrary>(FxLibraryPath);
            if (fx == null)
            {
                fx = ScriptableObject.CreateInstance<CosmeticFxLibrary>();
                AssetDatabase.CreateAsset(fx, FxLibraryPath);
            }

            fx.EditorSet(sprites, CosmeticFxDefaults.All());
            EditorUtility.SetDirty(fx);
            AssetDatabase.SaveAssets();
            return fx;
        }

        // ------------------------------------------------------------------ popup

        private static void DestroyAll(Transform parent, string name)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                if (parent.GetChild(i).name == name) Object.DestroyImmediate(parent.GetChild(i).gameObject);
            }
        }

        private static EditProfileView BuildPopup(Transform canvas, CosmeticFxLibrary fx)
        {
            DestroyAll(canvas, PopupNode);
            Sprite coin = Art(CoinIconPath), gem = Art(GemIconPath);
            RectTransform root = Stretch(Node(canvas, PopupNode));
            MakeOverlayCanvas(root.gameObject, PopupOrder);
            root.gameObject.AddComponent<CanvasGroup>();
            Image dim = Image(root, "Dim", Kit("Kit_Vignette"), new Color(0f, 0f, 0f, 0.82f), false, true);
            Stretch(dim.rectTransform);
            Button backdrop = dim.gameObject.AddComponent<Button>();
            backdrop.transition = Selectable.Transition.None;
            RectTransform safe = Stretch(Node(root, "SafeFrame"));
            safe.gameObject.AddComponent<SafeAreaFitter>();

            var size = new Vector2(1000f, 1840f);
            Image window = Image(safe, "Window", Kit("Kit_Panel"), new Color(0.3f, 0.6f, 1f, 1f), true, true);
            Center(window.rectTransform, new Vector2(0f, -20f), size);
            Image inner = Image(window.transform, "Inner", Kit("Kit_PanelInset"), new Color(0.16f, 0.42f, 0.86f, 1f), true, false);
            Stretch(inner.rectTransform, 22f, 22f, 22f, 70f);

            Image header = Image(window.transform, "Header", Kit("Kit_Header_Orange"));
            Place(header.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 6f), new Vector2(640f, 124f));
            TextMeshProUGUI title = Text(header.transform, "Title", "EDIT PROFILE", 48f, MainText, TextAlignmentOptions.Center, "Fredoka_Title");
            Stretch(title.rectTransform, 30f, 18f, 30f, 14f);
            Button close = CloseButton(window.transform, new Vector2(size.x * 0.5f - 52f, size.y * 0.5f - 40f), 110f);

            // animated live preview (full effects tier) + selected item info
            CosmeticAvatarView preview = Display(window.transform, "Preview", 330f, true, fx, CosmeticFxPlayer.Tier.Full);
            Place((RectTransform)preview.transform, new Vector2(0.5f, 1f), new Vector2(0f, -262f), new Vector2(330f, 330f));
            TextMeshProUGUI name = Text(window.transform, "Name", "Green Alien", 52f, MainText, TextAlignmentOptions.Center, "Fredoka_Title");
            Place(name.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -470f), new Vector2(900f, 66f));
            name.enableAutoSizing = true; name.fontSizeMin = 30f; name.fontSizeMax = 52f;
            TextMeshProUGUI rarity = Text(window.transform, "Rarity", "COMMON", 32f, Gold, TextAlignmentOptions.Center, "Fredoka_Subtitle");
            Place(rarity.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -524f), new Vector2(800f, 42f));
            TextMeshProUGUI lore = Text(window.transform, "Lore", "Lore", 27f, SubText, TextAlignmentOptions.Center, "Fredoka_SmallLabel", false);
            Place(lore.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -572f), new Vector2(900f, 52f));
            lore.textWrappingMode = TextWrappingModes.Normal;
            lore.enableAutoSizing = true; lore.fontSizeMin = 20f; lore.fontSizeMax = 27f;

            var tabs = new Button[2];
            var tabBgs = new Image[2];
            string[] labels = { "AVATAR", "FRAME" };
            for (int i = 0; i < 2; i++)
            {
                tabs[i] = Button(window.transform, "Tab" + i, "Kit_Tab_Idle", labels[i], 36f, new Vector2(430f, 100f), out TextMeshProUGUI tl);
                Place((RectTransform)tabs[i].transform, new Vector2(0.5f, 1f), new Vector2(i == 0 ? -218f : 218f, -660f), new Vector2(430f, 100f));
                tabBgs[i] = tabs[i].GetComponent<Image>();
            }

            TextMeshProUGUI counter = Text(window.transform, "Counter", "UNLOCKED 0/20", 26f, Gold, TextAlignmentOptions.Right, "Fredoka_SmallLabel");
            Place(counter.rectTransform, new Vector2(0.5f, 1f), new Vector2(200f, -733f), new Vector2(500f, 36f));

            // scrollable 4-column grid
            Image gridPanel = Image(window.transform, "Grid", Kit("Kit_PanelInsetDark"), new Color(0.08f, 0.2f, 0.5f, 0.95f), true, true);
            Place(gridPanel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -1115f), new Vector2(920f, 730f));
            RectTransform viewport = Stretch(Node(gridPanel.transform, "Viewport"), 14f, 14f, 14f, 14f);
            viewport.gameObject.AddComponent<RectMask2D>();
            Image vpHit = viewport.gameObject.AddComponent<Image>();
            vpHit.color = new Color(0f, 0f, 0f, 0f);
            RectTransform content = Node(viewport, "Content");
            content.anchorMin = new Vector2(0f, 1f); content.anchorMax = new Vector2(1f, 1f); content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero; content.sizeDelta = Vector2.zero;
            var grid = content.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(200f, 200f);
            grid.spacing = new Vector2(18f, 18f);
            grid.padding = new RectOffset(8, 8, 12, 12);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 4;
            grid.childAlignment = TextAnchor.UpperCenter;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = gridPanel.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 30f;
            CosmeticTileView template = Tile(content, fx);

            TextMeshProUGUI requirement = Text(window.transform, "Requirement", "Requirement", 29f, MainText, TextAlignmentOptions.Center, "Fredoka_SmallLabel", false);
            Place(requirement.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -1525f), new Vector2(900f, 76f));
            requirement.textWrappingMode = TextWrappingModes.Normal;
            requirement.enableAutoSizing = true; requirement.fontSizeMin = 20f; requirement.fontSizeMax = 29f;
            RectTransform bar = Bar(window.transform, "Progress", Vector2.zero, new Vector2(560f, 22f), Green, out UnityEngine.UI.Image fill);
            RectTransform track = (RectTransform)bar.parent;
            Place(track, new Vector2(0.5f, 1f), new Vector2(0f, -1580f), new Vector2(560f, 22f));
            track.gameObject.SetActive(false);

            Button action = Button(window.transform, "Action", "Kit_Button_Green", "EQUIP", 44f, new Vector2(520f, 132f), out TextMeshProUGUI actionLabel);
            Place((RectTransform)action.transform, new Vector2(0.5f, 0f), new Vector2(0f, 100f), new Vector2(520f, 132f));
            actionLabel.enableAutoSizing = true; actionLabel.fontSizeMin = 24f; actionLabel.fontSizeMax = 44f;
            Image actionIcon = Image(action.transform, "Currency", coin, null, false, false);
            Place(actionIcon.rectTransform, new Vector2(0f, 0.5f), new Vector2(70f, 6f), new Vector2(70f, 70f));
            actionIcon.preserveAspect = true;
            actionIcon.gameObject.SetActive(false);
            Image spinner = Image(action.transform, "Spinner", Gal("Gal_Spinner"), Holo, false, false);
            Place(spinner.rectTransform, new Vector2(1f, 0.5f), new Vector2(-56f, 0f), new Vector2(48f, 48f));
            WFloat(spinner.gameObject.AddComponent<UiConstantRotate>(), "_degreesPerSecond", -260f);
            spinner.gameObject.SetActive(false);

            // purchase confirmation
            RectTransform confirm = Stretch(Node(root, "Confirm")); // full-screen modal over the whole popup
            Image cDim = Image(confirm, "Dim", null, new Color(0f, 0.01f, 0.05f, 0.8f), false, true); // solid: the vignette left a bright band
            Stretch(cDim.rectTransform);
            Button cBackdrop = cDim.gameObject.AddComponent<Button>();
            cBackdrop.transition = Selectable.Transition.None;
            Image cWin = Image(confirm, "Window", Kit("Kit_Panel"), new Color(0.3f, 0.6f, 1f, 1f), true, true);
            Center(cWin.rectTransform, new Vector2(0f, 40f), new Vector2(860f, 1080f));
            Image cHeader = Image(cWin.transform, "Header", Kit("Kit_Header_Orange"));
            Place(cHeader.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 6f), new Vector2(560f, 110f));
            TextMeshProUGUI cTitle = Text(cHeader.transform, "Title", "CONFIRM PURCHASE", 40f, MainText, TextAlignmentOptions.Center, "Fredoka_Title");
            Stretch(cTitle.rectTransform, 24f, 16f, 24f, 12f);
            CosmeticAvatarView cPreview = Display(cWin.transform, "Preview", 360f, true, fx, CosmeticFxPlayer.Tier.Full);
            Place((RectTransform)cPreview.transform, new Vector2(0.5f, 1f), new Vector2(0f, -290f), new Vector2(360f, 360f));
            TextMeshProUGUI cName = Text(cWin.transform, "Name", "Name", 46f, MainText, TextAlignmentOptions.Center, "Fredoka_Title");
            Place(cName.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -510f), new Vector2(780f, 60f));
            cName.enableAutoSizing = true; cName.fontSizeMin = 28f; cName.fontSizeMax = 46f;
            TextMeshProUGUI cRarity = Text(cWin.transform, "Rarity", "EPIC", 30f, Gold, TextAlignmentOptions.Center, "Fredoka_Subtitle");
            Place(cRarity.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -560f), new Vector2(700f, 40f));
            Image cPriceIcon = Image(cWin.transform, "PriceIcon", gem, null, false, false);
            Place(cPriceIcon.rectTransform, new Vector2(0.5f, 1f), new Vector2(-90f, -640f), new Vector2(84f, 84f));
            cPriceIcon.preserveAspect = true;
            TextMeshProUGUI cPrice = Text(cWin.transform, "Price", "0", 56f, Gold, TextAlignmentOptions.Left, "Fredoka_HUD");
            Place(cPrice.rectTransform, new Vector2(0.5f, 1f), new Vector2(60f, -640f), new Vector2(220f, 70f));
            TextMeshProUGUI cBalance = Text(cWin.transform, "Balance", "Balance", 28f, SubText, TextAlignmentOptions.Center, "Fredoka_SmallLabel");
            Place(cBalance.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -720f), new Vector2(780f, 40f));
            Button cCancel = Button(cWin.transform, "Cancel", "Kit_Button_Gray", "CANCEL", 36f, new Vector2(330f, 120f), out TextMeshProUGUI _);
            Place((RectTransform)cCancel.transform, new Vector2(0.5f, 0f), new Vector2(-190f, 90f), new Vector2(330f, 120f));
            Button cOk = Button(cWin.transform, "Confirm", "Kit_Button_Green", "BUY", 38f, new Vector2(330f, 120f), out TextMeshProUGUI _);
            Place((RectTransform)cOk.transform, new Vector2(0.5f, 0f), new Vector2(190f, 90f), new Vector2(330f, 120f));
            confirm.gameObject.SetActive(false);

            // rarity reveal
            RectTransform reveal = Stretch(Node(root, "Reveal"));
            Image rDim = Image(reveal, "Dim", null, new Color(0f, 0.01f, 0.05f, 0.88f), false, true);
            Stretch(rDim.rectTransform);
            Button rTap = rDim.gameObject.AddComponent<Button>();
            rTap.transition = Selectable.Transition.None;
            RectTransform rFxRoot = Node(reveal, "RevealFx");
            Center(rFxRoot, new Vector2(0f, 120f), new Vector2(760f, 760f));
            var rFx = rFxRoot.gameObject.AddComponent<CosmeticFxPlayer>();
            rFx.Configure(fx, rFxRoot, null, null, CosmeticFxPlayer.Tier.Full);
            CosmeticAvatarView rPreview = Display(reveal, "Preview", 440f, true, fx, CosmeticFxPlayer.Tier.Full);
            Center((RectTransform)rPreview.transform, new Vector2(0f, 120f), new Vector2(440f, 440f));
            TextMeshProUGUI rTitle = Text(reveal, "Title", "UNLOCKED!", 72f, Gold, TextAlignmentOptions.Center, "Fredoka_Title");
            Center(rTitle.rectTransform, new Vector2(0f, 520f), new Vector2(900f, 100f));
            TextMeshProUGUI rName = Text(reveal, "Name", "Name", 46f, MainText, TextAlignmentOptions.Center, "Fredoka_Title");
            Center(rName.rectTransform, new Vector2(0f, -220f), new Vector2(900f, 70f));
            TextMeshProUGUI rHint = Text(reveal, "Hint", "Tap to continue", 26f, SubText, TextAlignmentOptions.Center, "Fredoka_SmallLabel");
            Center(rHint.rectTransform, new Vector2(0f, -300f), new Vector2(700f, 40f));
            reveal.gameObject.SetActive(false);

            var fade = root.gameObject.AddComponent<SocialFade>();
            W(fade, ("_target", window.rectTransform));
            WFloat(fade, "_fromScale", 0.94f);
            WFloat(fade, "_slide", 0f);

            var view = root.gameObject.AddComponent<EditProfileView>();
            W(view, ("_root", root.gameObject), ("_fade", fade), ("_close", close), ("_backdrop", backdrop), ("_preview", preview), ("_name", name), ("_rarity", rarity),
                ("_lore", lore), ("_requirement", requirement), ("_progressRoot", track.gameObject), ("_progressFill", fill), ("_counter", counter),
                ("_tabActive", Kit("Kit_Tab_Active")), ("_tabIdle", Kit("Kit_Tab_Idle")), ("_scroll", scroll), ("_content", content), ("_tileTemplate", template),
                ("_action", action), ("_actionBackground", action.GetComponent<Image>()), ("_actionLabel", actionLabel), ("_actionIcon", actionIcon),
                ("_actionActive", Kit("Kit_Button_Green")), ("_actionIdle", Kit("Kit_Button_Gray")), ("_actionBuy", Kit("Kit_Button_Gold")), ("_spinner", spinner.gameObject),
                ("_coinIcon", coin), ("_gemIcon", gem),
                ("_confirmRoot", confirm.gameObject), ("_confirmPreview", cPreview), ("_confirmName", cName), ("_confirmRarity", cRarity), ("_confirmPriceIcon", cPriceIcon),
                ("_confirmPrice", cPrice), ("_confirmBalance", cBalance), ("_confirmOk", cOk), ("_confirmCancel", cCancel), ("_confirmBackdrop", cBackdrop),
                ("_revealRoot", reveal.gameObject), ("_revealPreview", rPreview), ("_revealFx", rFx), ("_revealTitle", rTitle), ("_revealName", rName), ("_revealTap", rTap));
            WArray(view, "_tabs", tabs);
            WArray(view, "_tabBackgrounds", tabBgs);
            root.gameObject.SetActive(false);
            return view;
        }

        /// <summary>Avatar display: neutral plate + portrait inside the frame opening + frame over the full rect, with an optional effect player.</summary>
        /// <summary>Avatar-tab tiles: portrait = the whole 190 px display (~5 px from the 200 px tile edge; user asked for "almost touching").</summary>
        public const float TileSoloPortrait = 1f;

        private static Material _roundedPortrait;
        private static Sprite _selectSprite, _lockSprite, _priceSprite;

        public static CosmeticAvatarView Display(Transform parent, string name, float size, bool withPlate, CosmeticFxLibrary fx, CosmeticFxPlayer.Tier tier)
        {
            RectTransform box = Node(parent, name);
            box.sizeDelta = new Vector2(size, size);
            float k = PortraitFraction;
            Image plate = Image(box, "Plate", Kit("Kit_PanelInset"), new Color(0.22f, 0.5f, 0.95f, 1f), true, false);
            plate.rectTransform.anchorMin = new Vector2(0.5f - k * 0.5f, 0.5f - k * 0.5f);
            plate.rectTransform.anchorMax = new Vector2(0.5f + k * 0.5f, 0.5f + k * 0.5f);
            plate.rectTransform.offsetMin = plate.rectTransform.offsetMax = Vector2.zero;
            Image portrait = Image(box, "Portrait", null, null, false, false);
            portrait.rectTransform.anchorMin = plate.rectTransform.anchorMin;
            portrait.rectTransform.anchorMax = plate.rectTransform.anchorMax;
            portrait.rectTransform.offsetMin = portrait.rectTransform.offsetMax = Vector2.zero;
            portrait.preserveAspect = true;
            portrait.material = _roundedPortrait != null ? _roundedPortrait : CosmeticUiPainter.RoundedPortrait(); // rounded corners, art untouched
            Image frame = Image(box, "Frame", null, null, false, false);
            Stretch(frame.rectTransform);
            frame.preserveAspect = true;
            CosmeticFxPlayer player = null;
            if (fx != null && tier != CosmeticFxPlayer.Tier.Static)
            {
                player = box.gameObject.AddComponent<CosmeticFxPlayer>();
                player.Configure(fx, box, portrait, frame, tier);
            }

            var view = box.gameObject.AddComponent<CosmeticAvatarView>();
            W(view, ("_portrait", portrait), ("_frame", frame), ("_plate", withPlate ? plate : null), ("_fx", player));
            if (!withPlate) plate.gameObject.SetActive(false);
            return view;
        }

        private static CosmeticTileView Tile(Transform content, CosmeticFxLibrary fx)
        {
            Image card = Image(content, "TileTemplate", Kit("Kit_PanelInset"), new Color(0.12f, 0.3f, 0.7f, 1f), true, true);
            card.rectTransform.sizeDelta = new Vector2(200f, 200f);
            Button button = card.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.ColorTint;
            // selection = four gold corner brackets (user reference), drawn over the tile edges
            Image selected = Image(card.transform, "Selected", _selectSprite, Color.white, true, false);
            Stretch(selected.rectTransform, -8f, -8f, -8f, -8f);
            CosmeticAvatarView display = Display(card.transform, "Display", 190f, true, null, CosmeticFxPlayer.Tier.Static); // dense grid: static
            Center((RectTransform)display.transform, new Vector2(0f, 2f), new Vector2(190f, 190f));
            WFloat(display, "_soloPortraitFraction", TileSoloPortrait); // Avatar tab (no frame): portrait almost fills the tile
            Image rarity = Image(card.transform, "Rarity", Kit("Kit_Capsule"), Color.white, true, false);
            Place(rarity.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 7f), new Vector2(110f, 10f));
            Image locked = Image(card.transform, "Locked", null, new Color(0.02f, 0.04f, 0.12f, 0.3f), false, false);
            Stretch(locked.rectTransform, 6f, 6f, 6f, 6f);
            Image lockIcon = Image(locked.transform, "LockIcon", _lockSprite, null, false, false); // silver padlock (user reference)
            Place(lockIcon.rectTransform, new Vector2(1f, 1f), new Vector2(-28f, -28f), new Vector2(46f, 46f));
            lockIcon.preserveAspect = true;
            // price tag (unowned paid items)
            // squarer price bar: small corner radius, thin light edge
            Image priceBg = Image(card.transform, "Price", _priceSprite, Color.white, true, false);
            priceBg.pixelsPerUnitMultiplier = 1.6f;
            Place(priceBg.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(160f, 40f));
            Image priceIcon = Image(priceBg.transform, "Icon", null, null, false, false);
            Place(priceIcon.rectTransform, new Vector2(0f, 0.5f), new Vector2(26f, 0f), new Vector2(34f, 34f));
            priceIcon.preserveAspect = true;
            TextMeshProUGUI priceText = Text(priceBg.transform, "Text", "0", 26f, Gold, TextAlignmentOptions.Center, "Fredoka_HUD");
            Place(priceText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(16f, 0f), new Vector2(104f, 38f));
            priceText.enableAutoSizing = true; priceText.fontSizeMin = 14f; priceText.fontSizeMax = 26f;
            // no ANIMATED badge on the tiles (user request 2026-11-27): the preview shows the animation, the info line says ANIMATED
            Image equipped = Image(card.transform, "Equipped", Kit("Kit_Button_Gold"), null, true, false);
            Place(equipped.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(160f, 40f));
            TextMeshProUGUI eqLabel = Text(equipped.transform, "Label", "EQUIPPED", 20f, new Color(0.25f, 0.12f, 0.02f, 1f), TextAlignmentOptions.Center, "Fredoka_SmallLabel");
            Stretch(eqLabel.rectTransform, 6f, 2f, 6f, 2f);
            selected.transform.SetSiblingIndex(display.transform.GetSiblingIndex() + 1); // over the portrait, under the badges
            var tile = card.gameObject.AddComponent<CosmeticTileView>();
            W(tile, ("_button", button), ("_display", display), ("_rarity", rarity), ("_locked", locked.gameObject), ("_selected", selected.gameObject),
                ("_equipped", equipped.gameObject), ("_equippedLabel", eqLabel), ("_priceRoot", priceBg.gameObject), ("_priceIcon", priceIcon), ("_priceText", priceText),
                ("_animated", (Object)null));
            return tile;
        }

        // ------------------------------------------------------------------ main-menu HUD avatar

        /// <summary>Outer size of the HUD avatar + frame: a little larger than the old 104 px plate, ending just before the level plate (x 112).</summary>
        public const float HudSize = 136f; // level plate starts at 112 + MainMenuHudLayout.AvatarGrow (140)
        private const string HudNode = "HudCosmetic";

        /// <summary>Profile card: outer frame size relative to the avatar box (1 = the frame edge sits on the box edge).</summary>
        public const float ProfileCardFill = 1.06f; // ~303 px in the 286 px box: still inside the card panel (column inset 28 px)

        /// <summary>Animated avatar + frame in the top-left HUD (full tier, like the Player Profile card). The old plate is hidden and the old
        /// avatar image stays as the invisible tap target, so its badge + sign-in dot children still draw on top.</summary>
        private static CosmeticAvatarView BuildMenuCosmetic(Image avatarImage, CosmeticFxLibrary fx)
        {
            if (avatarImage == null) return null;
            Transform widget = avatarImage.transform.parent;
            DestroyAll(widget, HudNode);
            CosmeticAvatarView hud = Display(widget, HudNode, HudSize, false, fx, CosmeticFxPlayer.Tier.Full);
            var rt = (RectTransform)hud.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(HudSize * 0.5f - 2f, -2f - HudSize * 0.5f); // x -2..134, y -2..-138 (just under the 120 px widget, above the rails)
            rt.sizeDelta = new Vector2(HudSize, HudSize);
            rt.SetSiblingIndex(avatarImage.transform.GetSiblingIndex()); // under the avatar image (and its badge / status dot)
            foreach (Graphic g in hud.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false; // taps reach the avatar button
            avatarImage.color = new Color(1f, 1f, 1f, 0f);
            Image plate = widget.Find("AvatarFrame")?.GetComponent<Image>();
            if (plate != null) plate.enabled = false;
            Transform dot = avatarImage.transform.Find("AuthStatusDot");
            if (dot != null) dot.gameObject.SetActive(false); // no blue sign-in dot on the avatar (user request 2026-11-27)
            return hud;
        }

        // ------------------------------------------------------------------ profile card

        /// <summary>Animated avatar + frame on the Player Profile card (full tier), over the old single-avatar image (kept as the tap target).</summary>
        private static CosmeticAvatarView BuildProfileCard(ProfilePresenter profile, CosmeticFxLibrary fx)
        {
            var view = new SerializedObject(profile).FindProperty("_view").objectReferenceValue as ProfileView;
            if (view == null) return null;
            var avatarImage = new SerializedObject(view).FindProperty("_avatarImage").objectReferenceValue as Image;
            if (avatarImage == null) return null;
            Transform box = avatarImage.transform.parent;
            DestroyAll(box, CardNode);
            var rt = (RectTransform)box;
            float side = Mathf.Min(rt.rect.width, rt.rect.height);
            if (side <= 1f) side = 200f;
            // frame fits INSIDE the avatar box: it no longer spills over the card panel edges behind it
            CosmeticAvatarView card = Display(box, CardNode, side * ProfileCardFill, false, fx, CosmeticFxPlayer.Tier.Full);
            Center((RectTransform)card.transform, Vector2.zero, ((RectTransform)card.transform).sizeDelta);
            card.transform.SetSiblingIndex(avatarImage.transform.GetSiblingIndex() + 1);
            foreach (Graphic g in card.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false; // taps reach the portrait button below
            avatarImage.color = new Color(1f, 1f, 1f, 0f); // still the tap target (opens Edit Profile)
            Image plate = box.GetComponent<Image>();
            if (plate != null) plate.enabled = false; // the old single silver plate: the equipped frame replaces it
            return card;
        }
    }
}
