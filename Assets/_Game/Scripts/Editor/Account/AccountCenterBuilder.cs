using AlienDefense.UI;
using AlienDefense.UI.Account;
using AlienDefense.UI.Kit;
using AlienDefense.UI.Profile;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static AlienDefense.EditorTools.Galactic.GalacticBuild;
using static AlienDefense.EditorTools.MenuUi.MenuUiFactory;

namespace AlienDefense.EditorTools.Account
{
    /// <summary>Builds GALACTIC IDENTITY 7.0 - Commander Access Center into MainMenu: the full-screen page (UFO hologram,
    /// YOUR COMMANDER card, white "Continue with Google" button, Google Play Games status row, benefits, footer), the
    /// Google entry on the Profile card, the small connection dot on the MainMenu avatar, and wires
    /// AccountCenterPresenter into MainMenuPresenter.
    ///
    /// Google button = Google's light-theme sign-in branding: white fill, thin grey stroke, the official G logo
    /// (Assets/_Game/Art/UI/Identity/Google, see SOURCE.txt) at its own aspect, Roboto Medium #1F1F1F text.
    ///
    /// Rerunnable and idempotent: deletes exactly what it built before and builds it again; listeners are added at
    /// runtime only (no persistent UnityEvents). Order: menu 44 (Profile screen) rebuilds the Profile card, so run this
    /// menu (48) after 44.</summary>
    internal static class AccountCenterBuilder
    {
        private const string ScenePath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        private const string PopupName = "AccountCenterPopup";
        private const string DotName = "AuthStatusDot";
        private const string ProfileEntryName = "GalacticIdentityEntry";
        private const string AvatarArt = "Assets/_Game/Art/Sprite/MainMenu/Avatar/Avatar.png";
        private const string AvatarFrame = "Assets/_Game/Art/UI/Profile/T_Prof_AvatarFrame.png";
        private const string Hangar = "Assets/_Game/Art/UI/Profile/T_Prof_Hangar.png";
        private const string PadGlow = "Assets/_Game/Art/UI/Profile/T_Prof_PadGlow.png";
        private const string CopyIcon = "Assets/_Game/Art/UI/Profile/T_Prof_IconCopy.png";
        private const string HoloRing = "Assets/_Game/Art/Sprite/MainMenu/Defense/card/holo_ring.png";

        private static readonly Color Navy = new Color(0.027f, 0.09f, 0.173f, 1f);       // #07172C
        private static readonly Color Cyan = new Color(0.129f, 0.875f, 1f, 1f);          // #21DFFF
        private static readonly Color Soft = new Color(0.969f, 0.984f, 1f, 1f);          // #F7FBFF
        private static readonly Color Muted = new Color(0.643f, 0.784f, 0.898f, 1f);     // #A4C8E5
        private static readonly Color Gold = new Color(1f, 0.776f, 0.353f, 1f);
        private static readonly Color Purple = new Color(0.467f, 0.396f, 0.969f, 1f);    // #7765F7
        private static readonly Color GoogleText = new Color(0x1F / 255f, 0x1F / 255f, 0x1F / 255f, 1f);

        private static TMP_FontAsset _roboto;

        [MenuItem("AlienDefense/Setup/48. Build Galactic Identity (Account Center, MainMenu)")]
        private static void BuildMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[GalacticIdentity] Leave Play mode first.");
                return;
            }

            Debug.Log(Build(true));
        }

        public static string Build(bool save)
        {
            if (EditorSceneManager.GetActiveScene().path != ScenePath)
            {
                if (EditorSceneManager.GetActiveScene().isDirty) return "[GalacticIdentity] Save the open scene first (this opens MainMenu).";
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            var menuPresenter = Object.FindFirstObjectByType<MainMenuPresenter>(FindObjectsInactive.Include);
            GameObject canvasGo = GameObject.Find("Canvas");
            if (menuPresenter == null || canvasGo == null) return "[GalacticIdentity] MainMenuPresenter / Canvas not found";
            if (Gal("Gal2_Window") == null) return "[GalacticIdentity] run AlienDefense/Galactic 2 + 2b (paint sprites) first";
            if (Art(GalacticIdentityArt.GoogleLogo) == null && !System.IO.File.Exists(GalacticIdentityArt.GoogleLogo))
                return "[GalacticIdentity] official Google logo missing (" + GalacticIdentityArt.GoogleLogo + ")";

            GalacticIdentityArt.EnsureIcons();
            _roboto = GalacticIdentityArt.EnsureRobotoMedium();
            string ufoNote = GalacticIdentityArt.BakeUfo(false);

            Transform canvas = canvasGo.transform;
            MenuModalQueue queue = canvas.GetComponent<MenuModalQueue>();
            if (queue == null) queue = canvas.gameObject.AddComponent<MenuModalQueue>();
            foreach (var old in Object.FindObjectsByType<AccountCenterView>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Object.DestroyImmediate(old.gameObject);

            AccountCenterView view = BuildPage(canvas, queue);
            Image dot = BuildAvatarDot();
            ProfileEntry entry = BuildProfileEntry();

            AccountCenterPresenter presenter = menuPresenter.GetComponent<AccountCenterPresenter>();
            if (presenter == null) presenter = menuPresenter.gameObject.AddComponent<AccountCenterPresenter>();
            var settingsView = Object.FindFirstObjectByType<ProfileSettingsView>(FindObjectsInactive.Include);
            Object settingsConfig = settingsView != null ? new SerializedObject(settingsView).FindProperty("_config").objectReferenceValue : null;
            W(presenter, ("_view", view), ("_menuStatusDot", dot), ("_avatarSprite", Art(AvatarArt)), ("_settingsConfig", settingsConfig),
                ("_profileGoogleButton", entry.Button), ("_profileGoogleLabel", entry.Label), ("_profileGoogleCheck", entry.Check),
                ("_profileStatusLabel", entry.Status));
            W(menuPresenter, ("_accountCenterPresenter", presenter));
            string profileNote = WireProfile(presenter);
            AlienDefense.EditorTools.Profile.ProfilePremiumV2.Apply(EditorSceneManager.GetActiveScene()); // keep the V2.1 identity spacing (entry / Google / Friend Code)

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            if (save) EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            return "[GalacticIdentity] 10.0 page (Edit Name / Sign Out / public name) + Profile Google entry + avatar dot built, presenter wired. " + ufoNote + " " + profileNote
                   + (_roboto == null ? " (WARNING: Roboto Medium missing - default font used)" : string.Empty)
                   + (dot == null ? " (WARNING: avatar widget not found, no dot)" : string.Empty)
                   + (entry.Button == null ? " (WARNING: Profile card not found - run menu 44 first)" : string.Empty)
                   + (settingsConfig == null ? " (WARNING: no ProfileSettingsConfig - Privacy disabled)" : string.Empty);
        }

        // ================================================================== page

        private static AccountCenterView BuildPage(Transform canvas, MenuModalQueue queue)
        {
            RectTransform root = Stretch(Node(canvas, PopupName));
            MakeOverlayCanvas(root.gameObject, PopupSortingOrder);

            // backdrop: an OPAQUE base first (UI blends in linear space - a 0.6-0.9 alpha shade alone let the Profile card
            // behind show through), then the control room art and a navy shade; blocks clicks to the menu below.
            Image solid = Image(root, "OpaqueBase", null, Navy, false, true);
            Stretch(solid.rectTransform);
            Image room = Image(root, "Backdrop", Art(Hangar), Color.white, false, false);
            room.preserveAspect = false;
            Stretch(room.rectTransform);
            var fitter = room.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = 720f / 960f;
            Image shade = Image(root, "Shade", null, new Color(Navy.r, Navy.g, Navy.b, 0.7f), false, false);
            Stretch(shade.rectTransform);
            Image scan = Image(root, "Scanlines", Gal("Gal2_Scan"), new Color(0.5f, 0.9f, 1f, 0.08f), false, false);
            scan.type = UnityEngine.UI.Image.Type.Tiled;
            Stretch(scan.rectTransform);

            RectTransform frame = Stretch(Node(root, "SafeFrame"));
            frame.gameObject.AddComponent<SafeAreaFitter>();
            RectTransform window = Stretch(Node(frame, "Window"));
            var windowGroup = window.gameObject.AddComponent<CanvasGroup>();

            // ---- header: one title, the close button
            RectTransform header = Node(window, "Header");
            header.anchorMin = new Vector2(0f, 1f);
            header.anchorMax = new Vector2(1f, 1f);
            header.pivot = new Vector2(0.5f, 1f);
            header.sizeDelta = new Vector2(0f, HeaderHeight);
            header.anchoredPosition = Vector2.zero;
            Image plate = Image(header, "Plate", Gal("Gal2_HeaderPlate"), Color.white, true, false);
            Center(plate.rectTransform, new Vector2(-20f, 0f), new Vector2(760f, 124f));
            Image shield = Image(header, "Icon", Gal("Gal_Icon_Shield"), Color.white, false, false);
            Center(shield.rectTransform, new Vector2(-330f, 2f), new Vector2(96f, 96f));
            TextMeshProUGUI title = Label(header, "Title", GalacticIdentityModel.Title, 54f, Soft, TextAlignmentOptions.Center, new Vector2(20f, 4f), new Vector2(560f, 76f), "Fredoka_Title");
            FitSingleLine(title, 38f);
            Button close = CloseButton(header, Vector2.zero, 104f);
            Place((RectTransform)close.transform, new Vector2(1f, 0.5f), new Vector2(-68f, 0f), new Vector2(104f, 104f));

            // ---- content (scrolls only on short screens)
            RectTransform scroll = Node(window, "Scroll");
            Stretch(scroll, 0f, FooterHeight, 0f, HeaderHeight);
            var scrollRect = scroll.gameObject.AddComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            scrollRect.scrollSensitivity = 30f;
            RectTransform viewport = Stretch(Node(scroll, "Viewport"));
            viewport.gameObject.AddComponent<RectMask2D>();
            Image hit = viewport.gameObject.AddComponent<Image>(); // drag target for the scroll view
            hit.color = new Color(0f, 0f, 0f, 0f);
            RectTransform content = Node(viewport, "Content");
            // Content fills the viewport and the group is centred in it: the four blocks (~1 150 units) fit every
            // portrait aspect (viewport >= 1 500 at 16:9), so the page never shows a big empty band under them.
            Stretch(content);
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(0, 0, 0, 70);
            layout.spacing = 40f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = false;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            scrollRect.viewport = viewport;
            scrollRect.content = content;

            Hero hero = BuildHero(content);
            Commander cmd = BuildCommander(content);
            GoogleCard google = BuildGoogleCard(content);
            Actions actions = BuildActions(content);
            PlayRow play = BuildPlayGamesRow(content);

            Footer footer = BuildFooter(window);
            Conflict conflict = BuildConflict(window);
            EditNamePopupView editName = BuildEditName(window);
            Consent consent = BuildConsent(window);
            Confirm confirm = BuildConfirm(window);
            Info info = BuildInfo(window);

            root.gameObject.SetActive(false);
            var modal = root.gameObject.AddComponent<MenuModal>();
            modal.Configure(queue, null); // the page runs its own staged entrance (no window pop)
            var view = root.gameObject.AddComponent<AccountCenterView>();
            // UI 8.0 minimal page: no subtitle, no level line, no status pill background, no benefit cards (their text
            // lives in ACCOUNT HELP) - the view skips every field left empty.
            W(view, ("_modal", modal), ("_windowGroup", windowGroup),
                ("_heroGroup", hero.Group), ("_commanderGroup", cmd.Group), ("_googleGroup", google.Group), ("_benefitsGroup", play.Group),
                ("_headerTitle", title), ("_headerSubtitle", (Object)null),
                ("_ufo", hero.Ufo), ("_holoRing", hero.Ring), ("_holoRingOuter", hero.RingOuter), ("_ringFlash", hero.Flash),
                ("_avatar", cmd.Avatar), ("_accountTitle", cmd.AccountTitle), ("_nameText", cmd.Name), ("_levelText", (Object)null),
                ("_playerIdText", cmd.PlayerId), ("_copyButton", cmd.Copy), ("_copyFeedback", cmd.Copied),
                ("_statusChip", (Object)null), ("_statusIcon", cmd.ChipIcon), ("_statusSpinner", cmd.ChipSpinner), ("_statusText", cmd.ChipText),
                ("_iconGuest", Gal("Gal_Icon_Shield")), ("_iconConnected", Gal("Gal_Icon_Shield")), ("_iconWarning", Art(GalacticIdentityArt.Warning)),
                ("_successBadge", cmd.Badge),
                ("_googleCard", google.Card), ("_googleHalo", google.Halo), ("_googleButton", google.Button), ("_googleButtonGroup", google.ButtonGroup),
                ("_googleLabel", google.Label), ("_googleLogo", google.Logo), ("_googleSpinner", google.Spinner), ("_googleCheck", google.Check),
                ("_cardMessage", google.Message), ("_secondaryButton", google.Secondary), ("_secondaryLabel", google.SecondaryLabel),
                ("_playGamesLine", play.Line), ("_playGamesDot", play.Dot), ("_playGamesSpinner", play.Spinner),
                ("_closeButton", close), ("_backButton", footer.Back), ("_privacyButton", footer.Privacy), ("_helpButton", footer.Help),
                ("_retryButton", footer.Retry), ("_networkText", footer.NetworkText), ("_networkDot", footer.NetworkDot),
                ("_conflictPanel", conflict.Root), ("_conflictTitle", conflict.Title), ("_conflictBody", conflict.Body),
                ("_conflictBackButton", conflict.Cancel), ("_conflictHelpButton", conflict.Help), ("_conflictSwitchButton", conflict.Switch),
                ("_confirmPanel", confirm.Root), ("_confirmTitle", confirm.Title), ("_confirmBody", confirm.Body),
                ("_confirmYesButton", confirm.Yes), ("_confirmYesLabel", confirm.YesLabel), ("_confirmNoButton", confirm.No),
                ("_infoPanel", info.Root), ("_infoBody", info.Body), ("_infoCloseButton", info.Ok),
                ("_actionsRow", actions.Row), ("_editNameButton", actions.EditName), ("_signOutButton", actions.SignOut),
                ("_editNamePopup", editName),
                ("_consentPanel", consent.Root), ("_consentBody", consent.Body), ("_consentUseGoogleButton", consent.UseGoogle),
                ("_consentKeepButton", consent.Keep), ("_consentEditButton", consent.Edit));
            WArray(view, "_sparkles", cmd.Sparkles);
            return view;
        }

        private const float HeaderHeight = 176f;
        private const float FooterHeight = 236f;

        /// <summary>Layout slot (fixed height); the animated card is a stretched child so the view can animate it without
        /// fighting the layout group.</summary>
        private static RectTransform Slot(GameObject go, float height, float width = 1000f)
        {
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(width, height);
            var element = go.GetComponent<LayoutElement>() ?? go.AddComponent<LayoutElement>();
            element.minHeight = height;
            element.preferredHeight = height;
            return rt;
        }

        private static RectTransform AnimatedSlot(Transform content, string name, float height, out CanvasGroup group)
        {
            RectTransform slot = Slot(Node(content, name + "Slot").gameObject, height);
            RectTransform card = Stretch(Node(slot, name));
            group = card.gameObject.AddComponent<CanvasGroup>();
            return card;
        }

        // ------------------------------------------------------------------ hero: compact UFO hologram

        private sealed class Hero
        {
            public CanvasGroup Group;
            public RectTransform Ufo, Ring, RingOuter;
            public Image Flash;
        }

        private static Hero BuildHero(Transform content)
        {
            var h = new Hero();
            RectTransform hero = AnimatedSlot(content, "Hero", 360f, out h.Group);
            Image glow = Image(hero, "Glow", Kit("Kit_Glow"), new Color(Cyan.r, Cyan.g, Cyan.b, 0.28f), false, false);
            Center(glow.rectTransform, new Vector2(0f, 0f), new Vector2(560f, 400f));
            glow.preserveAspect = false;

            RectTransform floor = Center(Node(hero, "Floor"), new Vector2(0f, -100f), new Vector2(540f, 540f));
            floor.localScale = new Vector3(1f, 0.3f, 1f); // rings drawn flat, squashed into perspective; children rotate inside
            Image pad = Image(floor, "Pad", Art(PadGlow), new Color(Cyan.r, Cyan.g, Cyan.b, 0.85f), false, false);
            pad.preserveAspect = false;
            Center(pad.rectTransform, Vector2.zero, new Vector2(590f, 590f));
            Image outer = Image(floor, "RingOuter", Gal("Gal2_RingTrack"), new Color(Cyan.r, Cyan.g, Cyan.b, 0.8f), false, false);
            Center(outer.rectTransform, Vector2.zero, new Vector2(500f, 500f));
            Image ring = Image(floor, "Ring", Art(HoloRing), new Color(Cyan.r, Cyan.g, Cyan.b, 0.9f), false, false);
            Center(ring.rectTransform, Vector2.zero, new Vector2(370f, 370f));
            Image flash = Image(floor, "RingFlash", Gal("Gal2_Ring"), new Color(0.31f, 0.91f, 0.55f, 0f), false, false);
            Center(flash.rectTransform, Vector2.zero, new Vector2(440f, 440f));
            h.RingOuter = outer.rectTransform;
            h.Ring = ring.rectTransform;
            h.Flash = flash;

            Image beam = Image(hero, "Beam", Kit("Kit_Glow"), new Color(Cyan.r, Cyan.g, Cyan.b, 0.14f), false, false);
            beam.preserveAspect = false;
            Center(beam.rectTransform, new Vector2(0f, -24f), new Vector2(170f, 180f));

            Image ufo = Image(hero, "Ufo", Art(GalacticIdentityArt.Ufo), Color.white, false, false);
            ufo.preserveAspect = true;
            Center(ufo.rectTransform, new Vector2(0f, 40f), new Vector2(440f, 264f));
            h.Ufo = ufo.rectTransform;
            return h;
        }

        // ------------------------------------------------------------------ commander summary

        private sealed class Commander
        {
            public CanvasGroup Group;
            public Image Avatar, ChipIcon, Badge;
            public RectTransform ChipSpinner;
            public TextMeshProUGUI AccountTitle, Name, PlayerId, Copied, ChipText;
            public Button Copy;
            public RectTransform[] Sparkles;
        }

        /// <summary>Avatar, name, Guest / Google badge, one status line; the short Player ID is a small copy chip.</summary>
        private static Commander BuildCommander(Transform content)
        {
            var c = new Commander();
            RectTransform card = AnimatedSlot(content, "CommanderCard", 230f, out c.Group);
            ((RectTransform)card.parent).sizeDelta = new Vector2(960f, 230f);
            Image bg = Image(card, "Bg", Gal("Gal2_Card_Active"), Color.white, true, true);
            Stretch(bg.rectTransform);

            Image ring = Image(card, "AvatarRing", Gal("Gal2_RingTrack"), new Color(Cyan.r, Cyan.g, Cyan.b, 0.7f), false, false);
            Center(ring.rectTransform, new Vector2(-366f, 0f), new Vector2(196f, 196f));
            Image frame = Image(card, "AvatarFrame", Art(AvatarFrame), Color.white, false, false);
            Center(frame.rectTransform, new Vector2(-366f, 0f), new Vector2(158f, 158f));
            c.Avatar = Image(frame.transform, "Avatar", Art(AvatarArt), Color.white, false, false);
            c.Avatar.preserveAspect = true;
            Center(c.Avatar.rectTransform, Vector2.zero, new Vector2(130f, 130f));
            c.Badge = Image(card, "SuccessBadge", Gal("Gal_Icon_Shield"), Color.white, false, false);
            Center(c.Badge.rectTransform, new Vector2(-300f, -62f), new Vector2(72f, 72f));
            c.Badge.rectTransform.localScale = Vector3.zero;
            RectTransform sparkles = Center(Node(card, "Sparkles"), new Vector2(-366f, 0f), new Vector2(10f, 10f));
            c.Sparkles = new RectTransform[6];
            for (int i = 0; i < c.Sparkles.Length; i++)
            {
                Image s = Image(sparkles, "Sparkle" + i, Kit("Kit_Sparkle"), new Color(0.6f, 1f, 0.75f, 1f), false, false);
                Center(s.rectTransform, Vector2.zero, new Vector2(40f, 40f));
                s.gameObject.SetActive(false);
                c.Sparkles[i] = s.rectTransform;
            }

            // text column x -250..440
            c.Name = Label(card, "Name", "Commander", 50f, Soft, TextAlignmentOptions.Left, new Vector2(95f, 48f), new Vector2(690f, 62f), "Fredoka_Title");
            FitSingleLine(c.Name, 30f);
            c.AccountTitle = Label(card, "AccountTitle", "GUEST COMMANDER", 28f, Gold, TextAlignmentOptions.Left, new Vector2(-40f, -8f), new Vector2(420f, 38f), "Fredoka_HUD");
            FitSingleLine(c.AccountTitle, 20f);

            // status line: icon / spinner + text (connecting, offline, Play Games connected ...)
            c.ChipIcon = Image(card, "StatusIcon", Gal("Gal_Icon_Shield"), Color.white, false, false);
            Center(c.ChipIcon.rectTransform, new Vector2(-232f, -62f), new Vector2(36f, 36f));
            Image spin = Image(card, "StatusSpinner", Gal("Gal_Spinner"), Cyan, false, false);
            Center(spin.rectTransform, new Vector2(-232f, -62f), new Vector2(34f, 34f));
            spin.gameObject.SetActive(false);
            c.ChipSpinner = spin.rectTransform;
            c.ChipText = Label(card, "Status", "ACCOUNT NOT LINKED", 24f, Gold, TextAlignmentOptions.Left, new Vector2(110f, -62f), new Vector2(640f, 34f), "Fredoka_HUD");
            FitSingleLine(c.ChipText, 16f);

            // Player ID: a small copy chip (top-right of the badge line), never the full ID
            Image idChip = Image(card, "IdChip", Kit("Kit_PanelInsetDark"), new Color(1f, 1f, 1f, 0.9f), true, true);
            Center(idChip.rectTransform, new Vector2(318f, -8f), new Vector2(228f, 50f));
            c.Copy = idChip.gameObject.AddComponent<Button>();
            c.Copy.targetGraphic = idChip;
            idChip.gameObject.AddComponent<AlienDefense.UI.Kit.UiPressScale>();
            c.PlayerId = Label(idChip.transform, "PlayerId", "ID …------", 22f, Muted, TextAlignmentOptions.Left, new Vector2(-16f, 0f), new Vector2(170f, 36f), "Fredoka_HUD");
            FitSingleLine(c.PlayerId, 16f);
            Image copyIcon = Image(idChip.transform, "CopyIcon", Art(CopyIcon), Color.white, false, false);
            Place(copyIcon.rectTransform, new Vector2(1f, 0.5f), new Vector2(-26f, 0f), new Vector2(28f, 28f));
            c.Copied = Label(card, "CopiedFeedback", "Player ID copied!", 20f, Cyan, TextAlignmentOptions.Center, new Vector2(318f, 34f), new Vector2(240f, 28f), "Fredoka_SmallLabel");
            c.Copied.alpha = 0f;
            return c;
        }

        // ------------------------------------------------------------------ "Continue with Google" (primary action)

        private sealed class GoogleCard
        {
            public CanvasGroup Group, ButtonGroup;
            public RectTransform Card, Spinner;
            public Image Halo, Check, Logo;
            public Button Button, Secondary;
            public TextMeshProUGUI Label, Message, SecondaryLabel;
        }

        /// <summary>The white branded button (Google light theme: white fill, thin grey stroke, official G at its own
        /// aspect, Roboto Medium #1F1F1F). The label is stretched over the WHOLE button with symmetric side padding and
        /// centre alignment, so the text sits on the button's geometric centre whatever the logo width; the logo is
        /// anchored to the left edge on its own. Shared by the page and the Profile entry.</summary>
        internal static Button GoogleButton(Transform parent, string name, Vector2 size, float logoSize, float fontSize, string label,
            out TextMeshProUGUI labelText, out Image logo)
        {
            Image bg = Image(parent, name, Art(GalacticIdentityArt.GoogleButton), Color.white, true, true);
            Center(bg.rectTransform, Vector2.zero, size);
            var button = bg.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = Color.white;
            colors.pressedColor = new Color(0.9f, 0.9f, 0.91f, 1f); // Google light theme pressed state: a light grey overlay
            colors.selectedColor = Color.white;
            colors.disabledColor = Color.white;                       // disabled = the CanvasGroup alpha (logo never recoloured)
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            bg.gameObject.AddComponent<AlienDefense.UI.Kit.UiPressScale>();
            float margin = Mathf.Round(Mathf.Clamp(size.y * 0.24f, 18f, 34f));
            logo = Image(bg.transform, "GoogleLogo", Art(GalacticIdentityArt.GoogleLogo), Color.white, false, false);
            logo.preserveAspect = true; // never stretch the mark
            Place(logo.rectTransform, new Vector2(0f, 0.5f), new Vector2(margin + logoSize * 0.5f, 0f), new Vector2(logoSize, logoSize));
            labelText = Text(bg.transform, "Label", label, fontSize, GoogleText, TextAlignmentOptions.Center, "Fredoka_HUD", false);
            if (_roboto != null)
            {
                labelText.font = _roboto;
                labelText.fontSharedMaterial = _roboto.material;
            }

            labelText.fontStyle = FontStyles.Normal;
            labelText.alignment = TextAlignmentOptions.Center; // horizontal centre + vertical middle
            labelText.enableAutoSizing = true;
            labelText.fontSizeMax = fontSize;
            labelText.fontSizeMin = fontSize * 0.7f;
            labelText.textWrappingMode = TextWrappingModes.NoWrap;
            labelText.overflowMode = TextOverflowModes.Ellipsis;
            // symmetric insets: the logo zone on the left is mirrored on the right, so centring is exact
            float side = margin + logoSize + Mathf.Round(logoSize * 0.3f);
            Stretch(labelText.rectTransform, side, 4f, side, 4f);
            return button;
        }

        private static GoogleCard BuildGoogleCard(Transform content)
        {
            var g = new GoogleCard();
            g.Card = AnimatedSlot(content, "GoogleCard", 266f, out g.Group);
            ((RectTransform)g.Card.parent).sizeDelta = new Vector2(960f, 266f);
            // soft invitation halo around the button only (no extra card)
            g.Halo = Image(g.Card, "Halo", Kit("Kit_Glow"), new Color(Cyan.r, Cyan.g, Cyan.b, 0.4f), false, false);
            g.Halo.preserveAspect = false;
            Center(g.Halo.rectTransform, new Vector2(0f, 74f), new Vector2(980f, 230f));

            g.Button = GoogleButton(g.Card, "ContinueWithGoogle", new Vector2(880f, 128f), 60f, 42f, GalacticIdentityModel.GoogleLabel, out g.Label, out g.Logo);
            Center((RectTransform)g.Button.transform, new Vector2(0f, 74f), new Vector2(880f, 128f));
            g.ButtonGroup = g.Button.gameObject.AddComponent<CanvasGroup>();
            Image spinner = Image(g.Button.transform, "Spinner", Gal("Gal_Spinner"), new Color(0.27f, 0.47f, 0.95f, 1f), false, false);
            Place(spinner.rectTransform, new Vector2(1f, 0.5f), new Vector2(-60f, 0f), new Vector2(50f, 50f));
            spinner.gameObject.SetActive(false);
            g.Spinner = spinner.rectTransform;
            g.Check = Image(g.Button.transform, "ConnectedCheck", Gal("Gal_Icon_Shield"), Color.white, false, false);
            Place(g.Check.rectTransform, new Vector2(1f, 0.5f), new Vector2(-62f, 2f), new Vector2(62f, 62f));
            g.Check.gameObject.SetActive(false);

            // one short line (max 2 lines, fixed box: an error never pushes the layout)
            g.Message = Text(g.Card, "Message", GalacticIdentityModel.Description, 27f, Muted, TextAlignmentOptions.Center, "Fredoka_SmallLabel");
            Center(g.Message.rectTransform, new Vector2(0f, -36f), new Vector2(880f, 72f));
            g.Message.enableAutoSizing = true;
            g.Message.fontSizeMax = 27f;
            g.Message.fontSizeMin = 20f;
            g.Message.textWrappingMode = TextWrappingModes.Normal;
            g.Message.overflowMode = TextOverflowModes.Ellipsis;

            // returning player: a small secondary text link, never competing with the Google button
            RectTransform link = Center(Node(g.Card, "SignInButton"), new Vector2(0f, -106f), new Vector2(620f, 56f));
            Image linkHit = link.gameObject.AddComponent<Image>();
            linkHit.color = new Color(0f, 0f, 0f, 0f);
            g.Secondary = link.gameObject.AddComponent<Button>();
            g.Secondary.targetGraphic = linkHit;
            link.gameObject.AddComponent<AlienDefense.UI.Kit.UiPressScale>();
            g.SecondaryLabel = Text(link, "Label", "Already have an account? Sign in", 26f, Cyan, TextAlignmentOptions.Center, "Fredoka_HUD");
            Stretch(g.SecondaryLabel.rectTransform, 6f, 4f, 6f, 4f);
            FitSingleLine(g.SecondaryLabel, 18f);
            g.SecondaryLabel.fontStyle = FontStyles.Underline;
            return g;
        }

        // ------------------------------------------------------------------ Commander actions (Identity 10)

        private sealed class Actions
        {
            public RectTransform Row;
            public Button EditName, SignOut;
        }

        /// <summary>EDIT NAME (every Commander) + SIGN OUT (Google Commanders where the save isolation gate is on). The
        /// view centres the one visible button and hides the whole row (its layout slot too) when none is.</summary>
        private static Actions BuildActions(Transform content)
        {
            var a = new Actions();
            a.Row = Slot(Node(content, "CommanderActionsSlot").gameObject, 104f, 960f);
            a.EditName = Button(a.Row, "EditNameButton", "Kit_Button_Blue", "EDIT NAME", 34f, new Vector2(420f, 100f), out _);
            Center((RectTransform)a.EditName.transform, new Vector2(-222f, 0f), new Vector2(420f, 100f));
            a.SignOut = Button(a.Row, "SignOutButton", "Kit_Button_Gray", "SIGN OUT", 34f, new Vector2(420f, 100f), out _);
            Center((RectTransform)a.SignOut.transform, new Vector2(222f, 0f), new Vector2(420f, 100f));
            a.SignOut.gameObject.SetActive(false);
            return a;
        }

        // ------------------------------------------------------------------ Play Games status (one compact row)

        private sealed class PlayRow
        {
            public CanvasGroup Group;
            public TextMeshProUGUI Line;
            public Image Dot;
            public RectTransform Spinner;
        }

        private static PlayRow BuildPlayGamesRow(Transform content)
        {
            var p = new PlayRow();
            RectTransform row = AnimatedSlot(content, "PlayGamesStatus", 84f, out p.Group);
            ((RectTransform)row.parent).sizeDelta = new Vector2(880f, 84f);
            Image bg = Image(row, "Bg", Gal("Gal2_Pill"), new Color(1f, 1f, 1f, 0.9f), true, false);
            Stretch(bg.rectTransform);
            Sprite official = Art(GalacticIdentityArt.OfficialPlayGames);
            Image icon = Image(row, "Icon", official != null ? official : Art(GalacticIdentityArt.Gamepad), official != null ? Color.white : Cyan, false, false);
            icon.preserveAspect = true;
            Center(icon.rectTransform, new Vector2(-386f, 0f), new Vector2(50f, 50f));
            TextMeshProUGUI title = Label(row, "Title", "PLAY GAMES", 24f, Soft, TextAlignmentOptions.Left, new Vector2(-236f, 0f), new Vector2(240f, 36f), "Fredoka_HUD");
            FitSingleLine(title, 18f);
            p.Line = Label(row, "Status", "Available on Android", 24f, Muted, TextAlignmentOptions.Left, new Vector2(126f, 0f), new Vector2(480f, 36f), "Fredoka_SmallLabel");
            FitSingleLine(p.Line, 16f);
            p.Dot = Image(row, "Dot", Kit("Kit_Dot"), Muted, false, false);
            Center(p.Dot.rectTransform, new Vector2(398f, 0f), new Vector2(24f, 24f));
            Image spin = Image(row, "Spinner", Gal("Gal_Spinner"), Cyan, false, false);
            Center(spin.rectTransform, new Vector2(398f, 0f), new Vector2(36f, 36f));
            spin.gameObject.SetActive(false);
            p.Spinner = spin.rectTransform;
            return p;
        }

        // ------------------------------------------------------------------ footer: network line, BACK, two small links

        private sealed class Footer
        {
            public Button Back, Privacy, Help, Retry;
            public TextMeshProUGUI NetworkText;
            public Image NetworkDot;
        }

        private static Button TextLink(Transform parent, string name, string label, Vector2 pos, Vector2 size)
        {
            RectTransform rt = Center(Node(parent, name), pos, size);
            Image hitArea = rt.gameObject.AddComponent<Image>();
            hitArea.color = new Color(0f, 0f, 0f, 0f);
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = hitArea;
            ColorBlock colors = b.colors;
            colors.disabledColor = new Color(1f, 1f, 1f, 0.4f);
            b.colors = colors;
            TextMeshProUGUI t = Text(rt, "Label", label, 24f, Muted, TextAlignmentOptions.Center, "Fredoka_HUD");
            Stretch(t.rectTransform);
            FitSingleLine(t, 18f);
            t.fontStyle = FontStyles.Underline;
            return b;
        }

        private static Footer BuildFooter(Transform window)
        {
            var f = new Footer();
            RectTransform footer = Node(window, "Footer");
            footer.anchorMin = new Vector2(0f, 0f);
            footer.anchorMax = new Vector2(1f, 0f);
            footer.pivot = new Vector2(0.5f, 0f);
            footer.sizeDelta = new Vector2(0f, FooterHeight);
            footer.anchoredPosition = Vector2.zero;
            Image bar = Image(footer, "Bar", Gal("Gal2_Plate"), Color.white, true, true);
            Center(bar.rectTransform, new Vector2(0f, 4f), new Vector2(1024f, FooterHeight - 12f));

            f.NetworkDot = Image(footer, "NetworkDot", Kit("Kit_Dot"), Cyan, false, false);
            Center(f.NetworkDot.rectTransform, new Vector2(-150f, 82f), new Vector2(18f, 18f));
            f.NetworkText = Label(footer, "NetworkStatus", "ONLINE", 22f, Cyan, TextAlignmentOptions.Left, new Vector2(40f, 82f), new Vector2(360f, 30f), "Fredoka_HUD");
            FitSingleLine(f.NetworkText, 16f);

            f.Back = Button(footer, "BackButton", "Kit_Button_Gray", "BACK", 36f, new Vector2(440f, 92f), out _);
            Center((RectTransform)f.Back.transform, new Vector2(0f, 14f), new Vector2(440f, 92f));
            f.Retry = Button(footer, "RetryButton", "Kit_Button_Gold", "RETRY", 26f, new Vector2(200f, 80f), out _);
            Center((RectTransform)f.Retry.transform, new Vector2(352f, 14f), new Vector2(200f, 80f));
            f.Retry.gameObject.SetActive(false);
            f.Privacy = TextLink(footer, "PrivacyButton", "Privacy Policy", new Vector2(-150f, -62f), new Vector2(260f, 52f));
            f.Help = TextLink(footer, "HelpButton", "Account Help", new Vector2(150f, -62f), new Vector2(260f, 52f));
            return f;
        }

        // ------------------------------------------------------------------ overlays

        private static RectTransform OverlayCard(Transform window, string name, Vector2 size, out GameObject root)
        {
            RectTransform r = Stretch(Node(window, name));
            Image dim = Image(r, "Dim", null, new Color(0.01f, 0.04f, 0.1f, 0.86f), false, true); // solid: Kit_Vignette is clear in the middle
            Stretch(dim.rectTransform);
            Image card = Image(r, "Card", Gal("Gal2_Window"), Color.white, true, true);
            Center(card.rectTransform, Vector2.zero, size);
            r.gameObject.SetActive(false);
            root = r.gameObject;
            return card.rectTransform;
        }

        private sealed class Conflict
        {
            public GameObject Root;
            public TextMeshProUGUI Title, Body;
            public Button Cancel, Help, Switch;
        }

        private static Conflict BuildConflict(Transform window)
        {
            var c = new Conflict();
            RectTransform card = OverlayCard(window, "ConflictPanel", new Vector2(920f, 1080f), out c.Root);
            Image warn = Image(card, "Icon", Art(GalacticIdentityArt.Warning), Gold, false, false);
            Center(warn.rectTransform, new Vector2(0f, 400f), new Vector2(130f, 130f));
            c.Title = Label(card, "Title", GalacticIdentityModel.ConflictTitle, 42f, Gold, TextAlignmentOptions.Center, new Vector2(0f, 278f), new Vector2(820f, 70f), "Fredoka_Title");
            FitSingleLine(c.Title, 28f);
            c.Body = Text(card, "Body", GalacticIdentityModel.ConflictBody, 31f, Soft, TextAlignmentOptions.Center, "Fredoka_SmallLabel");
            Center(c.Body.rectTransform, new Vector2(0f, 90f), new Vector2(800f, 280f));
            c.Cancel = Button(card, "CancelButton", "Kit_Button_Gray", "CANCEL", 36f, new Vector2(800f, 104f), out _);
            Center((RectTransform)c.Cancel.transform, new Vector2(0f, -140f), new Vector2(800f, 104f));
            c.Help = Button(card, "HelpButton", "Kit_Button_Purple", "ACCOUNT HELP", 32f, new Vector2(800f, 104f), out _);
            Center((RectTransform)c.Help.transform, new Vector2(0f, -264f), new Vector2(800f, 104f));
            c.Switch = Button(card, "SwitchButton", "Kit_Button_Blue", "SWITCH ACCOUNT...", 32f, new Vector2(800f, 104f), out _);
            Center((RectTransform)c.Switch.transform, new Vector2(0f, -388f), new Vector2(800f, 104f));
            return c;
        }

        /// <summary>The one name editor (Account Center + Player Profile): input with a live n/24 counter, inline error,
        /// the Leaderboard note, RANDOMIZE (guest) / USE GOOGLE NAME (Google Commander), CANCEL / SAVE.</summary>
        private static EditNamePopupView BuildEditName(Transform window)
        {
            // Upper half of the screen: the Android keyboard (about 40% of a portrait screen) opens with the field and
            // must never cover CANCEL / SAVE (found on device QA with the card centred).
            RectTransform card = OverlayCard(window, "EditNamePanel", new Vector2(920f, 820f), out GameObject root);
            card.anchoredPosition = new Vector2(0f, EditNameCardY);
            TextMeshProUGUI title = Label(card, "Title", "EDIT NAME", 46f, Cyan, TextAlignmentOptions.Center, new Vector2(0f, 330f), new Vector2(820f, 72f), "Fredoka_Title");
            FitSingleLine(title, 30f);
            TMP_InputField input = MakeInput(card, "NameInput", new Vector2(0f, 220f), new Vector2(800f, 108f), "3-24 characters");
            input.characterLimit = AlienDefense.Online.Identity.CommanderNameText.PrivateMaxLength;
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.pointSize = 40f;
            input.textComponent.fontSize = 40f;
            ((TextMeshProUGUI)input.placeholder).fontSize = 34f;
            TextMeshProUGUI counter = Label(card, "Counter", "0/24", 24f, Muted, TextAlignmentOptions.Right, new Vector2(300f, 146f), new Vector2(200f, 34f), "Fredoka_HUD");
            TextMeshProUGUI error = Text(card, "Error", "", 26f, AccountCenterView.ToneError, TextAlignmentOptions.Center, "Fredoka_SmallLabel");
            Center(error.rectTransform, new Vector2(0f, 96f), new Vector2(800f, 60f));
            error.textWrappingMode = TextWrappingModes.Normal;
            error.gameObject.SetActive(false);
            TextMeshProUGUI note = Text(card, "Note", AccountCenterPresenter.EditNameNote, 26f, Muted, TextAlignmentOptions.Center, "Fredoka_SmallLabel");
            Center(note.rectTransform, new Vector2(0f, 40f), new Vector2(800f, 56f));
            Button alternate = Button(card, "AlternateButton", "Kit_Button_Purple", "RANDOMIZE", 32f, new Vector2(560f, 96f), out TextMeshProUGUI alternateLabel);
            Center((RectTransform)alternate.transform, new Vector2(0f, -64f), new Vector2(560f, 96f));
            Button cancel = Button(card, "CancelButton", "Kit_Button_Gray", "CANCEL", 34f, new Vector2(380f, 100f), out _);
            Center((RectTransform)cancel.transform, new Vector2(-205f, -290f), new Vector2(380f, 100f));
            Button save = Button(card, "SaveButton", "Kit_Button_Blue", "SAVE", 34f, new Vector2(380f, 100f), out _);
            Center((RectTransform)save.transform, new Vector2(205f, -290f), new Vector2(380f, 100f));

            var view = root.AddComponent<EditNamePopupView>();
            W(view, ("_root", root), ("_input", input), ("_cancelButton", cancel), ("_saveButton", save), ("_errorText", error),
                ("_counterText", counter), ("_noteText", note), ("_alternateButton", alternate), ("_alternateLabel", alternateLabel));
            return view;
        }

        /// <summary>Edit Name card centre above the screen centre (canvas units): its bottom edge stays above the keyboard.</summary>
        internal const float EditNameCardY = 380f;

        private sealed class Consent
        {
            public GameObject Root;
            public TextMeshProUGUI Body;
            public Button UseGoogle, Keep, Edit;
        }

        /// <summary>"Use this name publicly?" - asked once per account after Google provides a name; the Google name stays
        /// private (this device only) until the player picks USE GOOGLE NAME.</summary>
        private static Consent BuildConsent(Transform window)
        {
            var c = new Consent();
            RectTransform card = OverlayCard(window, "PublicNamePanel", new Vector2(920f, 960f), out c.Root);
            TextMeshProUGUI title = Label(card, "Title", AccountCenterPresenter.PublicNameTitle, 44f, Cyan, TextAlignmentOptions.Center, new Vector2(0f, 390f), new Vector2(820f, 72f), "Fredoka_Title");
            FitSingleLine(title, 28f);
            c.Body = Text(card, "Body", "", 30f, Soft, TextAlignmentOptions.Center, "Fredoka_SmallLabel");
            Center(c.Body.rectTransform, new Vector2(0f, 190f), new Vector2(800f, 300f));
            c.Body.textWrappingMode = TextWrappingModes.Normal;
            c.Body.enableAutoSizing = true;
            c.Body.fontSizeMax = 30f;
            c.Body.fontSizeMin = 22f;
            c.UseGoogle = Button(card, "UseGoogleNameButton", "Kit_Button_Blue", "USE GOOGLE NAME", 32f, new Vector2(800f, 104f), out _);
            Center((RectTransform)c.UseGoogle.transform, new Vector2(0f, -70f), new Vector2(800f, 104f));
            c.Keep = Button(card, "KeepCurrentNameButton", "Kit_Button_Gray", "KEEP CURRENT NAME", 32f, new Vector2(800f, 104f), out _);
            Center((RectTransform)c.Keep.transform, new Vector2(0f, -194f), new Vector2(800f, 104f));
            c.Edit = Button(card, "EditNameButton", "Kit_Button_Purple", "EDIT NAME", 32f, new Vector2(800f, 104f), out _);
            Center((RectTransform)c.Edit.transform, new Vector2(0f, -318f), new Vector2(800f, 104f));
            return c;
        }

        private sealed class Confirm
        {
            public GameObject Root;
            public TextMeshProUGUI Title, Body, YesLabel;
            public Button Yes, No;
        }

        private static Confirm BuildConfirm(Transform window)
        {
            var c = new Confirm();
            // compact: the longest body (returning sign-in, ~10 lines) fits; short ones (SIGN OUT?) leave no empty slab
            RectTransform card = OverlayCard(window, "ConfirmPanel", new Vector2(920f, 900f), out c.Root);
            c.Title = Label(card, "Title", "ARE YOU SURE?", 44f, Cyan, TextAlignmentOptions.Center, new Vector2(0f, 360f), new Vector2(820f, 70f), "Fredoka_Title");
            FitSingleLine(c.Title, 30f);
            c.Body = Text(card, "Body", "", 30f, Soft, TextAlignmentOptions.Center, "Fredoka_SmallLabel");
            Center(c.Body.rectTransform, new Vector2(0f, 70f), new Vector2(810f, 470f));
            c.Body.textWrappingMode = TextWrappingModes.Normal;
            c.Body.enableAutoSizing = true;
            c.Body.fontSizeMax = 30f;
            c.Body.fontSizeMin = 22f;
            c.Yes = Button(card, "YesButton", "Kit_Button_Blue", "CONFIRM", 34f, new Vector2(800f, 104f), out c.YesLabel);
            Center((RectTransform)c.Yes.transform, new Vector2(0f, -236f), new Vector2(800f, 104f));
            c.No = Button(card, "NoButton", "Kit_Button_Gray", "CANCEL", 34f, new Vector2(800f, 104f), out _);
            Center((RectTransform)c.No.transform, new Vector2(0f, -360f), new Vector2(800f, 104f));
            return c;
        }

        private sealed class Info
        {
            public GameObject Root;
            public TextMeshProUGUI Body;
            public Button Ok;
        }

        private static Info BuildInfo(Transform window)
        {
            var i = new Info();
            RectTransform card = OverlayCard(window, "InfoPanel", new Vector2(920f, 1500f), out i.Root);
            Label(card, "Title", "ACCOUNT HELP", 44f, Cyan, TextAlignmentOptions.Center, new Vector2(0f, 660f), new Vector2(820f, 70f), "Fredoka_Title");
            i.Body = Text(card, "Body", "", 28f, Soft, TextAlignmentOptions.TopLeft, "Fredoka_SmallLabel");
            Center(i.Body.rectTransform, new Vector2(0f, 20f), new Vector2(810f, 1150f));
            i.Body.fontSizeMin = 20f;
            i.Ok = Button(card, "OkButton", "Kit_Button_Blue", "GOT IT", 34f, new Vector2(520f, 104f), out _);
            Center((RectTransform)i.Ok.transform, new Vector2(0f, -640f), new Vector2(520f, 104f));
            return i;
        }

        // ================================================================== Profile card entry + MainMenu avatar dot

        private struct ProfileEntry
        {
            public Button Button;
            public TextMeshProUGUI Label, Status;
            public Image Check;
        }

        /// <summary>Profile card, left column under Energy: a one-line account status and the white branded "Continue with
        /// Google" button (two lines so the text stays large in a 300 px column). Tapping it opens Galactic Identity and, for
        /// a guest, starts the Google link. Never opens by itself.</summary>
        private static ProfileEntry BuildProfileEntry()
        {
            var profileView = Object.FindFirstObjectByType<ProfileView>(FindObjectsInactive.Include);
            if (profileView == null) return default;
            var card = new SerializedObject(profileView).FindProperty("_card").objectReferenceValue as RectTransform;
            Transform left = card != null ? card.Find("LeftColumn") : null;
            if (left == null) return default;
            Transform old = left.Find(ProfileEntryName);
            if (old != null) Object.DestroyImmediate(old.gameObject);

            RectTransform entry = Node(left, ProfileEntryName);
            entry.anchorMin = entry.anchorMax = new Vector2(0.5f, 1f);
            entry.pivot = new Vector2(0.5f, 1f);
            entry.anchoredPosition = new Vector2(0f, -492f);
            entry.sizeDelta = new Vector2(330f, 176f);
            TextMeshProUGUI status = Label(entry, "Status", "GUEST COMMANDER", 26f, Gold, TextAlignmentOptions.Center, new Vector2(0f, 66f), new Vector2(330f, 36f), "Fredoka_HUD");
            FitSingleLine(status, 18f);
            // full column width, two centred lines at a readable size (the label is centred on the whole button)
            Button button = GoogleButton(entry, "ContinueWithGoogle", new Vector2(330f, 106f), 44f, 28f, "Continue with Google", out TextMeshProUGUI label, out Image logo);
            // compact one-line button, label centred on the button (shared with menu 44b, user request 2026-11-27)
            AlienDefense.EditorTools.Profile.ProfileCardPolish.Google((RectTransform)button.transform, label, logo, (RectTransform)status.transform);
            Image check = Image(button.transform, "ConnectedCheck", Gal("Gal_Icon_Shield"), Color.white, false, false);
            Place(check.rectTransform, new Vector2(1f, 1f), new Vector2(-8f, -8f), new Vector2(40f, 40f));
            check.gameObject.SetActive(false);
            return new ProfileEntry { Button = button, Label = label, Status = status, Check = check };
        }

        /// <summary>Player Profile: Edit Name uses the Galactic Identity name editor; the card's name ends with an ellipsis
        /// instead of overflowing (24-character Unicode names).</summary>
        private static string WireProfile(AccountCenterPresenter presenter)
        {
            var profilePresenter = Object.FindFirstObjectByType<ProfilePresenter>(FindObjectsInactive.Include);
            if (profilePresenter == null) return "(WARNING: no ProfilePresenter - Profile Edit Name keeps its simple popup)";
            W(profilePresenter, ("_accountCenter", presenter));
            var profileView = Object.FindFirstObjectByType<ProfileView>(FindObjectsInactive.Include);
            var nameText = profileView != null ? new SerializedObject(profileView).FindProperty("_nameText").objectReferenceValue as TMP_Text : null;
            if (nameText != null)
            {
                float size = nameText.enableAutoSizing ? nameText.fontSizeMax : nameText.fontSize;
                nameText.textWrappingMode = TextWrappingModes.NoWrap;
                nameText.overflowMode = TextOverflowModes.Ellipsis;
                nameText.enableAutoSizing = true;
                nameText.fontSizeMax = size;
                nameText.fontSizeMin = Mathf.Max(20f, Mathf.Round(size * 0.62f));
                EditorUtility.SetDirty(nameText);
            }

            return "Profile Edit Name -> Galactic Identity editor" + (nameText == null ? " (WARNING: Profile name text not found)" : ", name ellipsis");
        }

        private static Image BuildAvatarDot()
        {
            var widget = Object.FindFirstObjectByType<AlienDefense.UI.MainMenu.PlayerProfileWidgetView>(FindObjectsInactive.Include);
            if (widget == null) return null;
            var avatarButton = new SerializedObject(widget).FindProperty("_avatarButton").objectReferenceValue as Button;
            Transform host = avatarButton != null ? avatarButton.transform : widget.transform;
            Transform old = host.Find(DotName);
            if (old != null) Object.DestroyImmediate(old.gameObject);

            // dark rim + coloured core, bottom-right corner of the avatar; no raycast (the avatar stays the button)
            Image rim = Image(host, DotName, Kit("Kit_Dot"), new Color(0.02f, 0.06f, 0.16f, 0.95f), false);
            Place(rim.rectTransform, new Vector2(1f, 0f), new Vector2(-16f, 16f), new Vector2(38f, 38f));
            rim.raycastTarget = false;
            Image core = Image(rim.transform, "Core", Kit("Kit_Dot"), new Color(0.58f, 0.64f, 0.72f, 1f), false);
            Center(core.rectTransform, Vector2.zero, new Vector2(26f, 26f));
            core.raycastTarget = false;
            rim.gameObject.SetActive(false); // hidden on the HUD avatar (user request 2026-11-27); the presenter still tints it harmlessly
            return core;
        }
    }
}
