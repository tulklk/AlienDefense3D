using System.Collections.Generic;
using AlienDefense.EditorTools.Galactic;
using AlienDefense.EditorTools.MenuUi;
using AlienDefense.UI;
using AlienDefense.UI.Kit;
using AlienDefense.UI.Leaderboard;
using AlienDefense.UI.Localization;
using AlienDefense.UI.MainMenu;
using AlienDefense.UI.Profile;
using AlienDefense.UI.Social;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static AlienDefense.EditorTools.Galactic.GalacticBuild;
using static AlienDefense.EditorTools.MenuUi.MenuUiFactory;

namespace AlienDefense.EditorTools.Social
{
    /// <summary>Builds the social screens into MainMenu and saves them as prefabs (Prefabs/UI/Social): Friends rail button with
    /// count badge, Friends Center, public profile, privacy popup, dialog, the Profile screen's Friend Code pill and Friends
    /// tile; wires SocialMenuPresenter and MainMenuPresenter. Idempotent. Run after menus 3 (Missions + Rankings), 44 (Profile)
    /// and UI 1 (icons); rerun it whenever one of those is rebuilt.</summary>
    public static partial class SocialUiBuilder
    {
        private const string ScenePath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        private const string PrefabFolder = "Assets/_Game/Prefabs/UI/Social";
        private const string AvatarArt = "Assets/_Game/Art/Sprite/MainMenu/Avatar/Avatar.png";
        private const string PowerArt = "Assets/_Game/Art/Sprite/MainMenu/Avatar/strong.png";
        private const int ProfileOrder = 430, PrivacyOrder = 436, DialogOrder = 442;

        private const string CenterNode = "FriendsCenterPanel", ProfileNode = "PublicPlayerProfilePanel", PrivacyNode = "SocialPrivacyPanel",
            DialogNode = "SocialDialog", ButtonNode = "FriendsButton", PillNode = "FriendCodePill", TileNode = "FriendsTile";

        // rail geometry (units of the 1080 x 2280 canvas)
        private const float RailFirstY = -745.14f, RailStep = -150f;
        public const string FriendsRailIconPath = "Assets/_Game/Art/Sprite/MainMenu/Event/friend.png";

        [MenuItem("AlienDefense/Social/UI 2. Build Social Screens (MainMenu)")]
        public static void BuildMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Debug.Log(Build());
        }

        public static string Build()
        {
            if (EditorSceneManager.GetActiveScene().path != ScenePath) EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var menu = Object.FindFirstObjectByType<MainMenuPresenter>(FindObjectsInactive.Include);
            GameObject canvasGo = GameObject.Find("Canvas");
            if (menu == null || canvasGo == null) return "[SocialUi] MainMenuPresenter / Canvas not found";
            if (Gal("Soc_Friends") == null) SocialUiArt.PaintAll();
            EnsureFolder();

            Transform canvas = canvasGo.transform;
            MenuModalQueue queue = canvas.GetComponent<MenuModalQueue>();
            foreach (string n in new[] { CenterNode, ProfileNode, PrivacyNode, DialogNode, HonorNode }) DestroyAll(canvas, n);
            CosmeticArtLibrary art = EnsureArtLibrary();

            SocialRowView rowPrefab = BuildRowPrefab();
            FriendsCenterView center = BuildCenter(canvas, queue, rowPrefab);
            PublicProfileView profile = BuildProfile(canvas);
            SocialPrivacyView privacy = BuildPrivacy(canvas);
            SocialDialogView dialog = BuildDialog(canvas);
            ProfileSocialView profileScreen = BuildProfileScreen(canvas, out string profileNote);
            FeatureButtonView button = BuildRailButton(menu, out NotificationBadgeView badge, out RectTransform railBackground, out string railNote);
            AchievementCenterView honor = BuildHonor(canvas);

            SaveConnected(center.gameObject, CenterNode);
            SaveConnected(profile.gameObject, ProfileNode);
            SaveConnected(privacy.gameObject, PrivacyNode);
            SaveConnected(dialog.gameObject, DialogNode);
            SaveConnected(honor.gameObject, HonorNode);

            SocialMenuPresenter presenter = menu.GetComponent<SocialMenuPresenter>();
            if (presenter == null) presenter = menu.gameObject.AddComponent<SocialMenuPresenter>();
            W(presenter, ("_center", center), ("_profile", profile), ("_privacy", privacy), ("_dialog", dialog), ("_profileScreen", profileScreen),
                ("_friendsButton", button), ("_friendsBadge", badge), ("_friendsIcon", Gal("Soc_Friends")), ("_errorIcon", Gal("Gal_Offline")), ("_railBackground", railBackground));
            WArray(presenter, "_avatars", Art(AvatarArt));
            W(presenter, ("_honor", honor), ("_art", art), ("_honorsButton", _honorsButton), ("_honorsBadge", _honorsBadge));
            string phase3 = BuildMenuFrame(presenter) + "; " + BuildRankSelector() + "; " + AppendEmblems();
            SetSerialized(menu, "_socialPresenter", presenter);
            AlienDefense.EditorTools.Profile.ProfilePremiumV2.Apply(EditorSceneManager.GetActiveScene()); // keep the premium profile layout (bottom bar with the Friends tile)
            string premium = SocialPremiumV2.Apply(EditorSceneManager.GetActiveScene()); // Friends Premium V2 restyle of the screens just rebuilt
            premium += "; " + AlienDefense.EditorTools.Galactic.GalacticRankingsV5.Apply(EditorSceneManager.GetActiveScene()); // Rankings V5: the filter row was just rebuilt

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            return "[SocialUi] built " + string.Join(", ", CenterNode, ProfileNode, PrivacyNode, DialogNode) + " + prefabs; " + railNote + "; " + profileNote + "; " + phase3 + "; " + premium + "; " + Validate();
        }

        /// <summary>Every serialized reference of the social views must be assigned (nothing is left for manual wiring).</summary>
        [MenuItem("AlienDefense/Social/UI 3. Validate Social Screens")]
        public static void ValidateMenu() => Debug.Log("[SocialUi] " + Validate());

        public static string Validate()
        {
            var problems = new List<string>();
            int checkedRefs = 0;
            foreach (MonoBehaviour m in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (m == null)
                {
                    problems.Add("missing script in scene");
                    continue;
                }

                if (m.GetType().Namespace != "AlienDefense.UI.Social") continue;
                SerializedProperty p = new SerializedObject(m).GetIterator();
                while (p.NextVisible(true))
                {
                    if (p.propertyType != SerializedPropertyType.ObjectReference || p.name == "m_Script") continue;
                    checkedRefs++;
                    if (p.objectReferenceValue == null) problems.Add(m.GetType().Name + "." + p.propertyPath);
                }
            }

            return problems.Count == 0 ? "validate OK (" + checkedRefs + " references)" : "VALIDATE: " + string.Join("; ", problems);
        }

        // ================================================================== helpers

        private static void EnsureFolder()
        {
            if (!AssetDatabase.IsValidFolder("Assets/_Game/Prefabs/UI")) AssetDatabase.CreateFolder("Assets/_Game/Prefabs", "UI");
            if (!AssetDatabase.IsValidFolder(PrefabFolder)) AssetDatabase.CreateFolder("Assets/_Game/Prefabs/UI", "Social");
        }

        private static void SaveConnected(GameObject go, string name) =>
            PrefabUtility.SaveAsPrefabAssetAndConnect(go, PrefabFolder + "/" + name + ".prefab", InteractionMode.AutomatedAction);

        private static void DestroyAll(Transform parent, string name)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                if (parent.GetChild(i).name == name) Object.DestroyImmediate(parent.GetChild(i).gameObject);
            }
        }

        private static RectTransform FromTop(RectTransform rt, float x, float y, float w, float h) => Place(rt, new Vector2(0.5f, 1f), new Vector2(x, -y), new Vector2(w, h));

        private static TextMeshProUGUI Line(Transform parent, string name, string text, float size, Color color, TextAlignmentOptions align, string preset = "Fredoka_HUD", string key = null)
        {
            TextMeshProUGUI t = Text(parent, name, text, size, color, align, preset, false);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Ellipsis;
            if (!string.IsNullOrEmpty(key)) Loc(t, key);
            return t;
        }

        /// <summary>Text typed by other people is never parsed as rich text.</summary>
        private static TextMeshProUGUI Untrusted(TextMeshProUGUI t)
        {
            t.richText = false;
            return t;
        }

        private static Image Spinner(Transform parent, string name, float size, Color color)
        {
            Image img = Image(parent, name, Gal("Gal_Spinner"), color, false);
            Center(img.rectTransform, Vector2.zero, new Vector2(size, size));
            var rot = img.gameObject.AddComponent<UiConstantRotate>();
            WFloat(rot, "_degreesPerSecond", -260f);
            img.gameObject.SetActive(false);
            return img;
        }

        private static Image Icon(Transform parent, string name, Sprite sprite, Vector2 pos, float size)
        {
            Image img = Image(parent, name, sprite, null, false);
            Center(img.rectTransform, pos, new Vector2(size, size));
            return img;
        }

        private static Button IconButton(Transform parent, string name, string kit, Sprite icon, Vector2 pos, Vector2 size, float iconSize)
        {
            Image bg = Image(parent, name, Kit(kit), null, true, true);
            Center(bg.rectTransform, pos, size);
            Button b = bg.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            ColorBlock colors = b.colors;
            colors.disabledColor = new Color(0.62f, 0.62f, 0.66f, 1f);
            b.colors = colors;
            bg.gameObject.AddComponent<AlienDefense.UI.Kit.UiPressScale>();
            Icon(bg.transform, "Icon", icon, new Vector2(0f, size.y * 0.04f), iconSize);
            return b;
        }

        private static Button WithIcon(Button b, Sprite icon, float size, float left)
        {
            Image img = Image(b.transform, "Icon", icon, null, false);
            Place(img.rectTransform, new Vector2(0f, 0.5f), new Vector2(left, size * 0.04f), new Vector2(size, size));
            var label = (RectTransform)b.transform.Find("Label");
            label.offsetMin = new Vector2(left + size * 0.5f + 4f, label.offsetMin.y);
            return b;
        }

        /// <summary>Non-queued overlay above the menu popups: own canvas, dim that closes it, fade, safe frame, window.</summary>
        private static RectTransform Overlay(Transform canvas, string name, int order, Vector2 size, string titleKey, string title, out RectTransform root, out Button backdrop, out SocialFade fade)
        {
            root = Stretch(Node(canvas, name));
            MakeOverlayCanvas(root.gameObject, order);
            root.gameObject.AddComponent<CanvasGroup>();
            Image dim = Image(root, "Dim", Kit("Kit_Vignette"), new Color(0f, 0f, 0f, 0.86f), false, true);
            Stretch(dim.rectTransform);
            dim.preserveAspect = false;
            backdrop = dim.gameObject.AddComponent<Button>();
            backdrop.transition = Selectable.Transition.None;
            RectTransform safe = Stretch(Node(root, "SafeFrame"));
            safe.gameObject.AddComponent<SafeAreaFitter>();
            Image window = Image(safe, "Window", Gal("Gal2_Window"), null, true, true);
            Center(window.rectTransform, new Vector2(0f, -10f), size);
            if (!string.IsNullOrEmpty(title))
            {
                Image header = Image(window.transform, "Header", Gal("Gal2_HeaderPlate"));
                Place(header.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(Mathf.Min(640f, size.x - 230f), 112f));
                TextMeshProUGUI t = Text(header.transform, "Title", title, 44f, MainText, TextAlignmentOptions.Center, "Fredoka_Title");
                Stretch(t.rectTransform, 30f, 20f, 30f, 12f);
                Loc(t, titleKey);
            }

            fade = root.gameObject.AddComponent<SocialFade>();
            W(fade, ("_target", window.rectTransform));
            WFloat(fade, "_fromScale", 0.94f);
            WFloat(fade, "_slide", 0f);
            return window.rectTransform;
        }

        private static NotificationBadgeView Badge(Transform parent, Vector2 anchor, Vector2 pos, float size)
        {
            Image dot = Image(parent, "CountBadge", Kit("Kit_Badge"), null, false);
            Place(dot.rectTransform, anchor, pos, new Vector2(size, size));
            TextMeshProUGUI count = Text(dot.transform, "Count", "1", size * 0.52f, White, TextAlignmentOptions.Center, "Fredoka_SmallLabel");
            Stretch(count.rectTransform, 4f, 4f, 4f, 4f);
            count.enableAutoSizing = true;
            count.fontSizeMin = 14f;
            count.fontSizeMax = size * 0.52f;
            count.textWrappingMode = TextWrappingModes.NoWrap;
            var badge = dot.gameObject.AddComponent<NotificationBadgeView>();
            W(badge, ("_root", dot.gameObject), ("_countText", count));
            dot.gameObject.AddComponent<UiPulse>().Configure(null, 0.1f, 1f); // scale only: the count stays fully readable
            dot.gameObject.SetActive(false);
            return badge;
        }

        private static TMP_InputField Input(Transform parent, string name, Vector2 size, string placeholder, string key, float rightInset)
        {
            TMP_InputField input = MakeInput(parent, name, Vector2.zero, size, placeholder);
            input.characterLimit = 40;
            input.contentType = TMP_InputField.ContentType.Standard;
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.richText = false;
            input.textViewport.offsetMin = new Vector2(76f, 8f);
            input.textViewport.offsetMax = new Vector2(-rightInset, -8f);
            input.pointSize = 30f;
            ((TextMeshProUGUI)input.textComponent).fontSize = 30f;
            var ph = (TextMeshProUGUI)input.placeholder;
            ph.fontSize = 28f;
            ph.color = new Color(1f, 1f, 1f, 0.5f);
            ph.textWrappingMode = TextWrappingModes.NoWrap;
            ph.overflowMode = TextOverflowModes.Ellipsis;
            Loc(ph, key);
            Image glass = Image(input.transform, "SearchIcon", Gal("Soc_Search"), null, false);
            Place(glass.rectTransform, new Vector2(0f, 0.5f), new Vector2(44f, 0f), new Vector2(46f, 46f));
            return input;
        }

        private static LayoutElement Size(GameObject go, float w, float h, float flexible = 0f)
        {
            LayoutElement le = go.GetComponent<LayoutElement>();
            if (le == null) le = go.AddComponent<LayoutElement>();
            le.preferredWidth = w;
            le.preferredHeight = h;
            le.minHeight = h;
            if (flexible <= 0f) le.minWidth = w;
            le.flexibleWidth = flexible;
            return le;
        }

        private static HorizontalLayoutGroup Row(RectTransform rt, float spacing, TextAnchor align, RectOffset padding = null)
        {
            var g = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            g.spacing = spacing;
            g.childAlignment = align;
            g.childControlWidth = g.childControlHeight = true;
            g.childForceExpandWidth = g.childForceExpandHeight = false;
            g.padding = padding ?? new RectOffset();
            return g;
        }

        private static Button RowButton(Transform parent, string name, string kit, string text, float w, float h, out Image image, out TextMeshProUGUI label)
        {
            Button b = Button(parent, name, kit, text, 26f, new Vector2(w, h), out label);
            Stretch(label.rectTransform, 18f, h * 0.12f, 18f, 4f);
            label.fontSizeMin = 17f;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.lineSpacing = -18f;
            image = b.GetComponent<Image>();
            Size(b.gameObject, w, h);
            return b;
        }

        // ================================================================== row prefab

        private static SocialRowView BuildRowPrefab()
        {
            var root = new GameObject("SocialRow", typeof(RectTransform));
            root.layer = 5;
            var rt = (RectTransform)root.transform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(0f, 148f);
            var bg = root.AddComponent<Image>();
            bg.sprite = Gal("Gal_Row_Standard");
            bg.type = UnityEngine.UI.Image.Type.Sliced;
            var group = root.AddComponent<CanvasGroup>();
            var rowButton = root.AddComponent<Button>();
            rowButton.targetGraphic = bg;
            ColorBlock cb = rowButton.colors;
            cb.pressedColor = new Color(0.85f, 0.93f, 1f, 1f);
            rowButton.colors = cb;
            Row(rt, 14f, TextAnchor.MiddleLeft, new RectOffset(20, 18, 0, 0));

            RectTransform avatarBox = Node(rt, "Avatar");
            Size(avatarBox.gameObject, 112f, 112f);
            Image frame = Image(avatarBox, "Frame", Gal("Gal3_ThumbFrame"));
            Stretch(frame.rectTransform);
            Image avatar = Image(avatarBox, "Portrait", Art(AvatarArt), null, false);
            Stretch(avatar.rectTransform, -2f, 2f, -2f, -6f);
            Image rim = Image(avatarBox, "Rim", Gal("Gal3_ThumbRim"), Holo);
            Stretch(rim.rectTransform);
            Image cosmetic = FrameOverlay(avatarBox, 112f, Vector2.zero);
            Image dotRing = Image(avatarBox, "Presence", Kit("Kit_Dot"), new Color(0.03f, 0.07f, 0.16f, 1f), false);
            Place(dotRing.rectTransform, new Vector2(1f, 0f), new Vector2(-8f, 10f), new Vector2(38f, 38f));
            Image dot = Image(dotRing.transform, "Dot", Kit("Kit_Dot"), SocialText.Online, false);
            Center(dot.rectTransform, Vector2.zero, new Vector2(28f, 28f));

            RectTransform texts = Node(rt, "Texts");
            Size(texts.gameObject, 260f, 126f, 1f);
            RectTransform line1 = Node(texts, "NameLine");
            line1.anchorMin = new Vector2(0f, 1f);
            line1.anchorMax = new Vector2(1f, 1f);
            line1.pivot = new Vector2(0.5f, 1f);
            line1.sizeDelta = new Vector2(0f, 46f);
            line1.anchoredPosition = new Vector2(0f, -2f);
            Row(line1, 10f, TextAnchor.MiddleLeft);
            TextMeshProUGUI name = Untrusted(Line(line1, "Name", "Commander", 32f, MainText, TextAlignmentOptions.Left));
            var nameLe = name.gameObject.AddComponent<LayoutElement>();
            nameLe.minWidth = 80f;
            nameLe.preferredHeight = 44f;
            TextMeshProUGUI tag = Untrusted(Line(line1, "Tag", "#12345", 22f, SubText, TextAlignmentOptions.Left, "Fredoka_SmallLabel"));
            Size(tag.gameObject, 84f, 44f);

            RectTransform line2 = Node(texts, "StatLine");
            line2.anchorMin = new Vector2(0f, 1f);
            line2.anchorMax = new Vector2(1f, 1f);
            line2.pivot = new Vector2(0.5f, 1f);
            line2.sizeDelta = new Vector2(0f, 38f);
            line2.anchoredPosition = new Vector2(0f, -48f);
            Row(line2, 12f, TextAnchor.MiddleLeft);
            TextMeshProUGUI level = Line(line2, "Level", "Lv. 1", 27f, Gold, TextAlignmentOptions.Left);
            RectTransform power = Node(line2, "Power");
            Row(power, 6f, TextAnchor.MiddleLeft);
            Image powerIcon = Image(power, "Icon", Art(PowerArt), null, false);
            Size(powerIcon.gameObject, 34f, 34f);
            TextMeshProUGUI powerText = Line(power, "Value", "0", 27f, Gold, TextAlignmentOptions.Left);

            TextMeshProUGUI status = Line(texts, "Status", "Online", 25f, SocialText.Online, TextAlignmentOptions.Left);
            status.rectTransform.anchorMin = new Vector2(0f, 0f);
            status.rectTransform.anchorMax = new Vector2(1f, 0f);
            status.rectTransform.pivot = new Vector2(0.5f, 0f);
            status.rectTransform.sizeDelta = new Vector2(0f, 36f);
            status.rectTransform.anchoredPosition = new Vector2(0f, 2f);

            Button secondary = RowButton(rt, "Secondary", "Kit_Button_Blue", "PROFILE", 164f, 84f, out Image sImage, out TextMeshProUGUI sLabel);
            Button primary = RowButton(rt, "Primary", "Kit_Button_Green", "ADD FRIEND", 176f, 84f, out Image pImage, out TextMeshProUGUI pLabel);
            Image spin = Spinner(primary.transform, "Spinner", 48f, White);
            Button menu = IconButton(rt, "Menu", "Kit_Button_Gray", Gal("Soc_More"), Vector2.zero, new Vector2(84f, 84f), 48f);
            Size(menu.gameObject, 84f, 84f);

            var view = root.AddComponent<SocialRowView>();
            W(view, ("_rowButton", rowButton), ("_group", group), ("_avatar", avatar), ("_presenceDot", dot), ("_name", name), ("_tag", tag), ("_level", level),
                ("_powerRoot", power.gameObject), ("_power", powerText), ("_status", status), ("_primary", primary), ("_primaryImage", pImage), ("_primaryLabel", pLabel),
                ("_primarySpinner", spin.gameObject), ("_secondary", secondary), ("_secondaryImage", sImage), ("_secondaryLabel", sLabel), ("_menu", menu),
                ("_green", Kit("Kit_Button_Green")), ("_blue", Kit("Kit_Button_Blue")), ("_red", Kit("Kit_Button_Red")), ("_gray", Kit("Kit_Button_Gray")), ("_purple", Kit("Kit_Button_Purple")));
            W(view, ("_presenceRoot", dotRing.gameObject), ("_frame", cosmetic));
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabFolder + "/SocialRow.prefab");
            Object.DestroyImmediate(root);
            return prefab.GetComponent<SocialRowView>();
        }

        // ================================================================== friends center

        private static FriendsCenterView BuildCenter(Transform canvas, MenuModalQueue queue, SocialRowView rowPrefab)
        {
            Popup p = BuildPopup(canvas, CenterNode, "FRIENDS", new Vector2(990f, 1980f), "Kit_Panel", "Kit_Header_Blue", queue, -10f);
            SafeFrame(p.Root, p.Window);
            p.Window.GetComponent<Image>().sprite = Gal("Gal2_Window");
            var header = (RectTransform)p.Title.transform.parent;
            header.GetComponent<Image>().sprite = Gal("Gal2_HeaderPlate");
            Place(header, new Vector2(0.5f, 1f), new Vector2(30f, -18f), new Vector2(620f, 124f));
            p.Title.fontSizeMax = 56f;
            p.Title.color = MainText;
            Stretch(p.Title.rectTransform, 80f, 22f, 30f, 14f);
            Loc(p.Title, "social.title");
            Place((RectTransform)p.Close.transform, new Vector2(1f, 1f), new Vector2(-64f, -64f), new Vector2(100f, 100f));
            Transform w = p.Window;
            Image scan = Image(w, "Scanlines", Gal("Gal2_Scan"), new Color(0.5f, 0.9f, 1f, 0.28f), false);
            scan.type = UnityEngine.UI.Image.Type.Tiled;
            Stretch(scan.rectTransform, 14f, 14f, 14f, 14f);
            scan.transform.SetSiblingIndex(0);
            Image glow = Glow(w, "HeaderGlow", "Kit_Glow", Vector2.zero, 230f, false);
            Place(glow.rectTransform, new Vector2(0.5f, 1f), new Vector2(-300f, -52f), new Vector2(230f, 230f));
            Image ic = Image(w, "HeaderIcon", Gal("Soc_Friends"), null, false);
            Place(ic.rectTransform, new Vector2(0.5f, 1f), new Vector2(-300f, -48f), new Vector2(168f, 168f));

            // status row
            Button refresh = SmallButton(w, "Refresh", "Kit_Button_Blue", "REFRESH", 26f, Vector2.zero, new Vector2(190f, 70f), "rank.refresh");
            FromTop((RectTransform)refresh.transform, -360f, 178f, 190f, 70f);
            Image refreshSpin = Spinner(refresh.transform, "Spinner", 44f, White);
            Image pill = Image(w, "Status", Gal("Gal2_Pill"));
            FromTop(pill.rectTransform, -40f, 178f, 400f, 64f);
            _honorsButton = IconButton(w, "Honors", "Kit_Button_Purple", Gal("Gal_Trophy"), Vector2.zero, new Vector2(96f, 70f), 56f);
            FromTop((RectTransform)_honorsButton.transform, 215f, 178f, 96f, 70f);
            _honorsBadge = Badge(_honorsButton.transform, new Vector2(1f, 1f), new Vector2(-6f, -6f), 40f);
            Image statusDot = Image(pill.transform, "Dot", Kit("Kit_Dot"), SocialText.Online, false);
            Place(statusDot.rectTransform, new Vector2(0f, 0.5f), new Vector2(40f, 0f), new Vector2(24f, 24f));
            TextMeshProUGUI statusText = Line(pill.transform, "Text", "ONLINE", 27f, SocialText.Online, TextAlignmentOptions.Center);
            Stretch(statusText.rectTransform, 60f, 6f, 30f, 6f);
            Button privacy = SmallButton(w, "Privacy", "Kit_Button_Purple", "PRIVACY", 26f, Vector2.zero, new Vector2(190f, 70f), "social.btn.privacy");
            FromTop((RectTransform)privacy.transform, 360f, 178f, 190f, 70f);

            // identity card
            Image card = Image(w, "IdentityCard", Gal("Gal2_Card_Active"), null, true, true);
            FromTop(card.rectTransform, 0f, 320f, 910f, 184f);
            var identity = card.gameObject.AddComponent<Button>();
            identity.targetGraphic = card;
            Image idFrame = Image(card.transform, "Frame", Gal("Soc_Frame"));
            Place(idFrame.rectTransform, new Vector2(0f, 0.5f), new Vector2(100f, 0f), new Vector2(148f, 148f));
            Image idBack = Image(idFrame.transform, "Back", Gal("Gal3_ThumbFrame"));
            Stretch(idBack.rectTransform, 18f, 18f, 18f, 18f);
            Image idAvatar = Image(idFrame.transform, "Portrait", Art(AvatarArt), null, false);
            Stretch(idAvatar.rectTransform, 8f, 14f, 8f, 2f);
            RectTransform idName = Node(card.transform, "NameLine");
            Place(idName, new Vector2(0f, 1f), new Vector2(430f, -44f), new Vector2(470f, 46f));
            Row(idName, 10f, TextAnchor.MiddleLeft);
            TextMeshProUGUI name = Untrusted(Line(idName, "Name", "Commander", 34f, MainText, TextAlignmentOptions.Left));
            var nle = name.gameObject.AddComponent<LayoutElement>();
            nle.minWidth = 80f;
            nle.preferredHeight = 46f;
            TextMeshProUGUI tag = Untrusted(Line(idName, "Tag", "#00000", 24f, SubText, TextAlignmentOptions.Left, "Fredoka_SmallLabel"));
            Size(tag.gameObject, 92f, 46f);
            TextMeshProUGUI caption = Line(card.transform, "Caption", "MY FRIEND CODE", 23f, Holo, TextAlignmentOptions.Left, "Fredoka_SmallLabel", "social.code.caption");
            Place(caption.rectTransform, new Vector2(0f, 1f), new Vector2(430f, -86f), new Vector2(470f, 32f));
            TextMeshProUGUI code = Untrusted(Line(card.transform, "Code", "-", 46f, Gold, TextAlignmentOptions.Left, "Fredoka_Title"));
            Place(code.rectTransform, new Vector2(0f, 1f), new Vector2(430f, -134f), new Vector2(470f, 62f));
            FitSingleLine(code, 26f);
            Button copy = WithIcon(SmallButton(card.transform, "Copy", "Kit_Button_Blue", "COPY", 28f, Vector2.zero, new Vector2(204f, 76f), "social.btn.copy"), Gal("Soc_Copy"), 44f, 42f);
            Place((RectTransform)copy.transform, new Vector2(1f, 0.5f), new Vector2(-124f, 42f), new Vector2(204f, 76f));
            Button share = WithIcon(SmallButton(card.transform, "Share", "Kit_Button_Green", "SHARE", 28f, Vector2.zero, new Vector2(204f, 76f), "social.btn.share"), Gal("Soc_Share"), 44f, 42f);
            Place((RectTransform)share.transform, new Vector2(1f, 0.5f), new Vector2(-124f, -42f), new Vector2(204f, 76f));

            // tabs
            string[] titles = { "FRIENDS", "ADD", "REQUESTS", "BLOCKED", "GIFTS" };
            string[] keys = { "social.tab.friends", "social.tab.add", "social.tab.requests", "social.tab.blocked", "social.tab.gifts" };
            var tabs = new Object[5];
            var tabImages = new Object[5];
            var tabLabels = new Object[5];
            var tabMarks = new Object[5];
            NotificationBadgeView badge = null, giftBadge = null;
            for (int i = 0; i < 5; i++)
            {
                Image tab = Image(w, "Tab_" + titles[i].Replace(" ", string.Empty), Gal(i == 0 ? "Gal2_Tab_Active" : "Gal2_Tab_Idle"), null, true, true);
                FromTop(tab.rectTransform, -364f + i * 182f, 474f, 176f, 92f);
                var b = tab.gameObject.AddComponent<Button>();
                b.targetGraphic = tab;
                tab.gameObject.AddComponent<AlienDefense.UI.Kit.UiPressScale>();
                TextMeshProUGUI l = Text(tab.transform, "Label", titles[i], 25f, White, TextAlignmentOptions.Center, "Fredoka_Button");
                Stretch(l.rectTransform, 10f, 16f, 10f, 12f);
                l.textWrappingMode = TextWrappingModes.NoWrap;
                l.fontSizeMin = 16f;
                Loc(l, keys[i]);
                Image mark = Image(tab.transform, "Mark", Gal("Gal2_BarFill"), Green2);
                Place(mark.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(100f, 8f));
                mark.gameObject.SetActive(i == 0);
                if (i == 2) badge = Badge(tab.transform, new Vector2(1f, 1f), new Vector2(-10f, -8f), 46f);
                if (i == 4) giftBadge = Badge(tab.transform, new Vector2(1f, 1f), new Vector2(-10f, -8f), 46f);
                tabs[i] = b;
                tabImages[i] = tab;
                tabLabels[i] = l;
                tabMarks[i] = mark.gameObject;
            }

            // tools row
            RectTransform Tools(string n)
            {
                RectTransform r = Node(w, n);
                FromTop(r, 0f, 582f, 910f, 88f);
                return r;
            }

            RectTransform friendsTools = Tools("FriendsTools");
            TMP_InputField filter = Input(friendsTools, "Filter", new Vector2(640f, 84f), "Filter your friends...", "social.filter.hint", 24f);
            Center((RectTransform)filter.transform, new Vector2(-135f, 0f), new Vector2(640f, 84f));
            Button sort = SmallButton(friendsTools, "Sort", "Kit_Button_Blue", "SORT: NAME", 25f, new Vector2(325f, 0f), new Vector2(260f, 84f));
            RectTransform addTools = Tools("AddTools");
            TMP_InputField search = Input(addTools, "Search", new Vector2(660f, 84f), "Search player name or Friend Code...", "social.search.hint", 84f);
            Center((RectTransform)search.transform, new Vector2(-125f, 0f), new Vector2(660f, 84f));
            Image clearBg = Image(search.transform, "Clear", Gal("Soc_Clear"), null, false, true);
            Place(clearBg.rectTransform, new Vector2(1f, 0.5f), new Vector2(-48f, 0f), new Vector2(64f, 64f));
            var clear = clearBg.gameObject.AddComponent<Button>();
            clear.targetGraphic = clearBg;
            Button go = SmallButton(addTools, "SearchButton", "Kit_Button_Green", "SEARCH", 29f, new Vector2(340f, 0f), new Vector2(230f, 88f), "social.btn.search");
            RectTransform requestTools = Tools("RequestTools");
            Button received = PageButton(requestTools, "Received", -230f, out Image rImg, out TextMeshProUGUI rLabel);
            Button sent = PageButton(requestTools, "Sent", 230f, out Image sImg, out TextMeshProUGUI sLabel);
            RectTransform blockedTools = Tools("BlockedTools");
            TextMeshProUGUI blockedHint = Text(blockedTools, "Hint", "Blocked players can't find you or send you requests.", 27f, SubText, TextAlignmentOptions.Center, "Fredoka_HUD");
            Stretch(blockedHint.rectTransform, 10f, 4f, 10f, 4f);
            Loc(blockedHint, "social.blocked.hint");
            RectTransform giftTools = Tools("GiftTools");
            Button giftSend = GiftPage(giftTools, "Send", -300f, out Image gsImg, out TextMeshProUGUI gsLabel);
            Button giftReceive = GiftPage(giftTools, "Receive", -8f, out Image grImg, out TextMeshProUGUI grLabel);
            Button giftBulk = SmallButton(giftTools, "Bulk", "Kit_Button_Green", "CLAIM ALL", 27f, new Vector2(316f, 0f), new Vector2(272f, 84f));
            TextMeshProUGUI giftBulkLabel = giftBulk.GetComponentInChildren<TextMeshProUGUI>(true);
            Image giftBulkSpin = Spinner(giftBulk.transform, "Spinner", 46f, White);

            // header line
            TextMeshProUGUI left = Line(w, "HeaderLeft", "My Friends", 29f, MainText, TextAlignmentOptions.Left);
            FromTop(left.rectTransform, -125f, 656f, 660f, 44f);
            TextMeshProUGUI right = Line(w, "HeaderRight", string.Empty, 27f, SocialText.Online, TextAlignmentOptions.Right);
            FromTop(right.rectTransform, 310f, 656f, 290f, 44f);

            // body
            RectTransform body = Stretch(Node(w, "Body"), 34f, 78f, 34f, 686f);
            body.gameObject.AddComponent<CanvasGroup>();
            Image well = Image(body, "Well", Kit("Kit_PanelInsetDark"), new Color(1f, 1f, 1f, 0.7f));
            Stretch(well.rectTransform);
            RectTransform viewport = Stretch(Node(body, "Viewport"), 12f, 12f, 12f, 12f);
            viewport.gameObject.AddComponent<RectMask2D>();
            Image hit = viewport.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0.001f);
            RectTransform content = Node(viewport, "Content");
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = Vector2.zero;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;
            var list = viewport.gameObject.AddComponent<SocialRecycledList>();
            W(list, ("_scroll", scroll), ("_content", content), ("_template", rowPrefab));
            var fade = body.gameObject.AddComponent<SocialFade>();
            W(fade, ("_target", viewport));
            WFloat(fade, "_duration", 0.15f);

            // state area
            RectTransform state = Stretch(Node(body, "State"));
            Image stateIcon = Icon(state, "Icon", Gal("Soc_Telescope"), new Vector2(0f, 150f), 250f);
            Image stateSpin = Spinner(state, "Spinner", 120f, Holo);
            Center(stateSpin.rectTransform, new Vector2(0f, 120f), new Vector2(120f, 120f));
            TextMeshProUGUI stateText = Text(state, "Text", "Contacting your friends...", 32f, MainText, TextAlignmentOptions.Center, "Fredoka_Subtitle");
            Center(stateText.rectTransform, new Vector2(0f, -48f), new Vector2(780f, 130f));
            Button stateButton = SmallButton(state, "Button", "Kit_Button_Green", "RETRY", 32f, new Vector2(0f, -178f), new Vector2(340f, 100f));
            TextMeshProUGUI stateButtonLabel = stateButton.GetComponentInChildren<TextMeshProUGUI>(true);

            // offline strip
            Image strip = Image(w, "OfflineStrip", Gal("Gal2_Pill"));
            Place(strip.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 44f), new Vector2(880f, 56f));
            TextMeshProUGUI offline = Line(strip.transform, "Text", "Offline", 25f, new Color(1f, 0.85f, 0.6f, 1f), TextAlignmentOptions.Center);
            Stretch(offline.rectTransform, 20f, 4f, 20f, 4f);
            FitSingleLine(offline, 18f);
            strip.gameObject.SetActive(false);

            var view = p.Root.gameObject.AddComponent<FriendsCenterView>();
            W(view, ("_modal", p.Modal), ("_close", p.Close), ("_refresh", refresh), ("_refreshSpinner", refreshSpin.gameObject), ("_privacy", privacy), ("_statusDot", statusDot),
                ("_statusText", statusText), ("_identity", identity), ("_identityAvatar", idAvatar), ("_identityName", name), ("_identityTag", tag), ("_identityCode", code),
                ("_copy", copy), ("_share", share), ("_tabActive", Gal("Gal2_Tab_Active")), ("_tabIdle", Gal("Gal2_Tab_Idle")), ("_requestBadge", badge),
                ("_friendsTools", friendsTools.gameObject), ("_filter", filter), ("_sort", sort), ("_sortLabel", sort.GetComponentInChildren<TextMeshProUGUI>(true)),
                ("_addTools", addTools.gameObject), ("_search", search), ("_searchButton", go), ("_clearButton", clear), ("_requestTools", requestTools.gameObject),
                ("_received", received), ("_receivedImage", rImg), ("_receivedLabel", rLabel), ("_sent", sent), ("_sentImage", sImg), ("_sentLabel", sLabel),
                ("_blockedTools", blockedTools.gameObject), ("_headerLeft", left), ("_headerRight", right), ("_list", list), ("_bodyFade", fade), ("_stateRoot", state.gameObject),
                ("_stateIcon", stateIcon), ("_stateSpinner", stateSpin.gameObject), ("_stateText", stateText), ("_stateButton", stateButton), ("_stateButtonLabel", stateButtonLabel),
                ("_offlineStrip", strip.gameObject), ("_offlineText", offline));
            W(view, ("_giftTools", giftTools.gameObject), ("_giftSend", giftSend), ("_giftSendImage", gsImg), ("_giftSendLabel", gsLabel), ("_giftReceive", giftReceive),
                ("_giftReceiveImage", grImg), ("_giftReceiveLabel", grLabel), ("_giftBulk", giftBulk), ("_giftBulkLabel", giftBulkLabel), ("_giftBulkSpinner", giftBulkSpin.gameObject),
                ("_giftBadge", giftBadge), ("_giftStateIcon", Gal("Soc_GiftChest")), ("_friendsStateIcon", Gal("Soc_Telescope")));
            WArray(view, "_tabs", tabs);
            WArray(view, "_tabImages", tabImages);
            WArray(view, "_tabLabels", tabLabels);
            WArray(view, "_tabMarks", tabMarks);
            return view;
        }

        private static Button _honorsButton;
        private static NotificationBadgeView _honorsBadge;

        private static Button GiftPage(Transform parent, string name, float x, out Image image, out TextMeshProUGUI label)
        {
            image = Image(parent, name, Gal("Gal2_Tab_Idle"), null, true, true);
            Center(image.rectTransform, new Vector2(x, 0f), new Vector2(284f, 84f));
            var b = image.gameObject.AddComponent<Button>();
            b.targetGraphic = image;
            image.gameObject.AddComponent<AlienDefense.UI.Kit.UiPressScale>();
            label = Text(image.transform, "Label", name.ToUpperInvariant(), 28f, White, TextAlignmentOptions.Center, "Fredoka_Button");
            Stretch(label.rectTransform, 14f, 12f, 14f, 10f);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            return b;
        }

        private static Button PageButton(Transform parent, string name, float x, out Image image, out TextMeshProUGUI label)
        {
            image = Image(parent, name, Gal("Gal2_Tab_Idle"), null, true, true);
            Center(image.rectTransform, new Vector2(x, 0f), new Vector2(440f, 84f));
            var b = image.gameObject.AddComponent<Button>();
            b.targetGraphic = image;
            image.gameObject.AddComponent<AlienDefense.UI.Kit.UiPressScale>();
            label = Text(image.transform, "Label", name.ToUpperInvariant(), 28f, White, TextAlignmentOptions.Center, "Fredoka_Button");
            Stretch(label.rectTransform, 14f, 12f, 14f, 10f);
            return b;
        }

        // ================================================================== public profile

        private static PublicProfileView BuildProfile(Transform canvas)
        {
            RectTransform w = Overlay(canvas, ProfileNode, ProfileOrder, new Vector2(960f, 1590f), "social.profile.title", "PLAYER PROFILE", out RectTransform root, out Button backdrop, out SocialFade fade);
            Button back = IconButton(w, "Back", "Kit_Button_Blue", Gal("Soc_Back"), Vector2.zero, new Vector2(104f, 96f), 58f);
            Place((RectTransform)back.transform, new Vector2(0f, 1f), new Vector2(72f, -64f), new Vector2(104f, 96f));
            Button close = CloseButton(w, Vector2.zero);
            Place((RectTransform)close.transform, new Vector2(1f, 1f), new Vector2(-64f, -64f), new Vector2(100f, 100f));
            var content = Stretch(Node(w, "Content"));
            var group = content.gameObject.AddComponent<CanvasGroup>();
            Transform c = content;

            // hero card
            Image hero = Image(c, "Hero", Gal("Gal2_Card_Active"), null, true, true);
            FromTop(hero.rectTransform, 0f, 300f, 890f, 336f);
            Image rays = Image(hero.transform, "Rays", Kit("Kit_Rays"), new Color(0.3f, 0.85f, 1f, 0.22f), false);
            Place(rays.rectTransform, new Vector2(0f, 0.5f), new Vector2(166f, 0f), new Vector2(330f, 330f));
            Image frame = Image(hero.transform, "Frame", Gal("Soc_Frame"));
            Place(frame.rectTransform, new Vector2(0f, 0.5f), new Vector2(166f, 0f), new Vector2(254f, 254f));
            Image frameBack = Image(frame.transform, "Back", Gal("Gal3_ThumbFrame"));
            Stretch(frameBack.rectTransform, 22f, 22f, 22f, 22f);
            Image avatar = Image(frame.transform, "Portrait", Art(AvatarArt), null, false);
            Stretch(avatar.rectTransform, 8f, 20f, 8f, -4f);
            Image cosmetic = FrameOverlay(frame.transform, 222f, Vector2.zero);
            Image dotRing = Image(frame.transform, "Presence", Kit("Kit_Dot"), new Color(0.03f, 0.07f, 0.16f, 1f), false);
            Place(dotRing.rectTransform, new Vector2(1f, 0f), new Vector2(-24f, 26f), new Vector2(60f, 60f));
            Image dot = Image(dotRing.transform, "Dot", Kit("Kit_Dot"), SocialText.Online, false);
            Center(dot.rectTransform, Vector2.zero, new Vector2(44f, 44f));
            const float tx = 592f, tw = 520f;
            TextMeshProUGUI strap = Line(hero.transform, "Strap", "COMMANDER IDENTITY", 24f, Holo, TextAlignmentOptions.Left, "Fredoka_SmallLabel", "social.profile.strap");
            Place(strap.rectTransform, new Vector2(0f, 1f), new Vector2(tx, -46f), new Vector2(tw, 34f));
            Image titlePlate = Image(hero.transform, "TitlePlate", Gal("Soc_TitlePlate"), Gold, true);
            Place(titlePlate.rectTransform, new Vector2(0f, 1f), new Vector2(tx - 80f, -46f), new Vector2(360f, 46f));
            TextMeshProUGUI titleText = Line(titlePlate.transform, "Text", "Recruit", 25f, TextDark, TextAlignmentOptions.Center, "Fredoka_Button");
            Stretch(titleText.rectTransform, 24f, 3f, 24f, 3f);
            FitSingleLine(titleText, 15f);
            titlePlate.gameObject.SetActive(false);
            // 64 px minimum touch target (FinalQA BUG-002)
            Button honors = SmallButton(hero.transform, "Honors", "Kit_Button_Purple", "HONORS", 24f, Vector2.zero, new Vector2(176f, 64f), "honor.btn.open");
            Place((RectTransform)honors.transform, new Vector2(1f, 1f), new Vector2(-108f, -46f), new Vector2(176f, 64f));
            TextMeshProUGUI name = Untrusted(Line(hero.transform, "Name", "Commander", 50f, MainText, TextAlignmentOptions.Left, "Fredoka_Title"));
            Place(name.rectTransform, new Vector2(0f, 1f), new Vector2(tx, -98f), new Vector2(tw, 66f));
            FitSingleLine(name, 28f);
            TextMeshProUGUI tag = Untrusted(Line(hero.transform, "Tag", "#12345", 28f, SubText, TextAlignmentOptions.Left));
            Place(tag.rectTransform, new Vector2(0f, 1f), new Vector2(tx, -146f), new Vector2(tw, 38f));
            RectTransform codeLine = Node(hero.transform, "CodeLine");
            Place(codeLine, new Vector2(0f, 1f), new Vector2(tx, -202f), new Vector2(tw, 64f));
            Row(codeLine, 14f, TextAnchor.MiddleLeft);
            TextMeshProUGUI code = Untrusted(Line(codeLine, "Code", "ALN-0000-0000", 36f, Gold, TextAlignmentOptions.Left, "Fredoka_Title"));
            code.gameObject.AddComponent<LayoutElement>().preferredHeight = 56f;
            Button copy = IconButton(codeLine, "Copy", "Kit_Button_Blue", Gal("Soc_Copy"), Vector2.zero, new Vector2(84f, 64f), 42f);
            Size(copy.gameObject, 84f, 64f);
            TextMeshProUGUI level = Line(hero.transform, "Level", "Level 1", 32f, Gold, TextAlignmentOptions.Left);
            Place(level.rectTransform, new Vector2(0f, 1f), new Vector2(tx - 160f, -272f), new Vector2(200f, 44f));
            TextMeshProUGUI presence = Line(hero.transform, "PresenceText", "Online", 30f, SocialText.Online, TextAlignmentOptions.Left);
            Place(presence.rectTransform, new Vector2(0f, 1f), new Vector2(tx + 100f, -272f), new Vector2(320f, 44f));
            FitSingleLine(presence, 22f);

            // details
            RectTransform details = Stretch(Node(c, "Details"));
            Image powerCard = Image(details, "PowerCard", Kit("Kit_Card_Legendary"));
            FromTop(powerCard.rectTransform, 0f, 562f, 890f, 156f);
            Image powerGlow = Image(powerCard.transform, "Glow", Kit("Kit_GlowGold"), new Color(1f, 1f, 1f, 0.6f), false);
            Center(powerGlow.rectTransform, new Vector2(-240f, 0f), new Vector2(250f, 250f));
            Icon(powerCard.transform, "Icon", Art(PowerArt), new Vector2(-240f, 0f), 116f);
            TextMeshProUGUI powerCap = Line(powerCard.transform, "Caption", "COMBAT POWER", 27f, new Color(1f, 0.93f, 0.7f, 1f), TextAlignmentOptions.Left, "Fredoka_SmallLabel", "social.profile.power");
            Center(powerCap.rectTransform, new Vector2(30f, 42f), new Vector2(380f, 38f));
            TextMeshProUGUI power = Line(powerCard.transform, "Value", "0", 72f, Gold, TextAlignmentOptions.Left, "Fredoka_Title");
            Center(power.rectTransform, new Vector2(30f, -20f), new Vector2(380f, 84f));
            RectTransform showcase = Node(powerCard.transform, "Showcase");
            Center(showcase, new Vector2(318f, 0f), new Vector2(250f, 120f));
            var pins = new Object[3];
            for (int i = 0; i < 3; i++)
            {
                Image pin = Image(showcase, "Pin_" + i, Gal("Gal_Trophy"), null, false);
                pin.preserveAspect = true;
                Center(pin.rectTransform, new Vector2(-82f + i * 82f, 0f), new Vector2(84f, 84f));
                pins[i] = pin;
            }

            FitSingleLine(power, 36f);

            Image campaign = Image(details, "CampaignBar", Gal("Gal2_Card"));
            FromTop(campaign.rectTransform, 0f, 704f, 890f, 104f);
            TextMeshProUGUI campaignText = Line(campaign.transform, "Text", "0 / 20 levels completed", 28f, MainText, TextAlignmentOptions.Center);
            Center(campaignText.rectTransform, new Vector2(0f, 20f), new Vector2(820f, 38f));
            RectTransform fill = Bar(campaign.transform, "Bar", new Vector2(0f, -24f), new Vector2(820f, 28f), Green, out Image _);

            string[] caps = { "Campaign Cleared", "Global Rank", "Zombies Defeated", "Total Victories", "Achievements", "Friends" };
            string[] capKeys = { "social.stat.campaign", "social.stat.rank", "social.stat.zombies", "social.stat.victories", "social.stat.achievements", "social.stat.friends" };
            Sprite[] icons = { Gal("Ic_Campaign"), Gal("Gal_Trophy"), Gal("Gal_Icon_Zombie"), Gal("Ic_Victory"), Gal("Gal_Medal_Gold"), Gal("Soc_Friends") };
            var values = new Object[6];
            for (int i = 0; i < 6; i++)
            {
                Image tile = Image(details, "Stat_" + i, Gal("Gal2_Card"));
                FromTop(tile.rectTransform, i % 2 == 0 ? -226f : 226f, 838f + i / 2 * 142f, 438f, 132f);
                Icon(tile.transform, "Icon", icons[i], new Vector2(-158f, 0f), 86f);
                TextMeshProUGUI cap = Line(tile.transform, "Caption", caps[i], 25f, SubText, TextAlignmentOptions.Left, "Fredoka_SmallLabel", capKeys[i]);
                Center(cap.rectTransform, new Vector2(52f, 30f), new Vector2(310f, 36f));
                FitSingleLine(cap, 18f);
                TextMeshProUGUI v = Line(tile.transform, "Value", "-", 40f, White, TextAlignmentOptions.Left);
                Center(v.rectTransform, new Vector2(52f, -20f), new Vector2(310f, 52f));
                FitSingleLine(v, 24f);
                values[i] = v;
            }

            TextMeshProUGUI foot = Text(details, "Footnote", string.Empty, 26f, new Color(1f, 0.8f, 0.5f, 1f), TextAlignmentOptions.Center, "Fredoka_HUD");
            FromTop(foot.rectTransform, 0f, 1218f, 860f, 40f);

            // loading / unavailable / private
            RectTransform state = Node(c, "State");
            FromTop(state, 0f, 840f, 860f, 620f);
            Image spin = Spinner(state, "Spinner", 120f, Holo);
            Center(spin.rectTransform, new Vector2(0f, 130f), new Vector2(120f, 120f));
            TextMeshProUGUI stateText = Text(state, "Text", "Loading profile...", 34f, MainText, TextAlignmentOptions.Center, "Fredoka_Subtitle");
            Center(stateText.rectTransform, new Vector2(0f, 0f), new Vector2(760f, 140f));
            Button retry = SmallButton(state, "Retry", "Kit_Button_Blue", "RETRY", 32f, new Vector2(0f, -130f), new Vector2(320f, 100f), "common.retry");

            // actions
            TextMeshProUGUI relation = Line(c, "Relation", string.Empty, 29f, Holo, TextAlignmentOptions.Center);
            FromTop(relation.rectTransform, 0f, 1262f, 860f, 42f);
            RectTransform actions = Node(c, "Actions");
            FromTop(actions, 0f, 1354f, 860f, 120f);
            Row(actions, 24f, TextAnchor.MiddleCenter);
            Button primary = Button(actions, "Primary", "Kit_Button_Green", "ADD FRIEND", 40f, new Vector2(418f, 120f), out TextMeshProUGUI pl);
            Size(primary.gameObject, 360f, 120f, 1f);
            Image pSpin = Spinner(primary.transform, "Spinner", 64f, White);
            Button secondary = Button(actions, "Secondary", "Kit_Button_Red", "DECLINE", 36f, new Vector2(418f, 120f), out TextMeshProUGUI sl);
            Size(secondary.gameObject, 360f, 120f, 1f);
            Button block = Button(c, "Block", "Kit_Button_Gray", "BLOCK PLAYER", 28f, new Vector2(380f, 80f), out TextMeshProUGUI bl);
            FromTop((RectTransform)block.transform, 0f, 1480f, 380f, 80f);
            WithIcon(block, Gal("Soc_Shield"), 50f, 46f);

            var view = root.gameObject.AddComponent<PublicProfileView>();
            W(view, ("_fade", fade), ("_back", back), ("_close", close), ("_backdrop", backdrop), ("_content", group), ("_avatar", avatar), ("_presenceDot", dot), ("_presenceRoot", dotRing.gameObject),
                ("_name", name), ("_tag", tag), ("_code", code), ("_copy", copy), ("_level", level), ("_presence", presence), ("_details", details.gameObject), ("_power", power),
                ("_campaignFill", fill), ("_campaignText", campaignText), ("_campaignRoot", campaign.gameObject), ("_footnote", foot), ("_stateRoot", state.gameObject),
                ("_spinner", spin.gameObject), ("_stateText", stateText), ("_retry", retry), ("_relation", relation), ("_primary", primary), ("_primaryImage", primary.GetComponent<Image>()),
                ("_primaryLabel", pl), ("_primarySpinner", pSpin.gameObject), ("_secondary", secondary), ("_secondaryImage", secondary.GetComponent<Image>()), ("_secondaryLabel", sl),
                ("_block", block), ("_blockLabel", bl), ("_green", Kit("Kit_Button_Green")), ("_blue", Kit("Kit_Button_Blue")), ("_red", Kit("Kit_Button_Red")), ("_gray", Kit("Kit_Button_Gray")));
            WArray(view, "_statValues", values);
            W(view, ("_frame", cosmetic), ("_strap", strap.gameObject), ("_titlePlate", titlePlate), ("_titleText", titleText), ("_showcaseRoot", showcase.gameObject), ("_honors", honors));
            WArray(view, "_showcase", pins);
            root.gameObject.SetActive(false);
            return view;
        }

        // ================================================================== privacy

        private static SocialPrivacyView BuildPrivacy(Transform canvas)
        {
            RectTransform w = Overlay(canvas, PrivacyNode, PrivacyOrder, new Vector2(940f, 1330f), "social.privacy.title", "SOCIAL PRIVACY", out RectTransform root, out Button backdrop, out SocialFade fade);
            Button close = CloseButton(w, Vector2.zero);
            Place((RectTransform)close.transform, new Vector2(1f, 1f), new Vector2(-64f, -64f), new Vector2(100f, 100f));
            RectTransform controls = Stretch(Node(w, "Controls"));
            var group = controls.gameObject.AddComponent<CanvasGroup>();
            string[] t = { "Allow Friend Requests", "Appear in Player Search", "Show Online Status" };
            string[] d = { "Other commanders can send you requests.", "Players can find you by name. Your Friend Code always works.", "Friends see when you are online. Nobody else does." };
            var toggles = new Object[3];
            var images = new Object[3];
            var labels = new Object[3];
            for (int i = 0; i < 3; i++)
            {
                Image card = Image(controls, "Setting_" + i, Gal("Gal2_Card"));
                FromTop(card.rectTransform, 0f, 214f + i * 170f, 860f, 156f);
                TextMeshProUGUI title = Line(card.transform, "Title", t[i], 34f, MainText, TextAlignmentOptions.Left, "Fredoka_HUD", "social.privacy.t" + i);
                Place(title.rectTransform, new Vector2(0f, 0.5f), new Vector2(330f, 30f), new Vector2(580f, 48f));
                TextMeshProUGUI desc = Text(card.transform, "Desc", d[i], 25f, SubText, TextAlignmentOptions.Left, "Fredoka_SmallLabel");
                Place(desc.rectTransform, new Vector2(0f, 0.5f), new Vector2(330f, -28f), new Vector2(580f, 66f));
                Loc(desc, "social.privacy.d" + i);
                Image sw = Image(card.transform, "Switch", Gal("Soc_SwitchOn"), null, false, true);
                Place(sw.rectTransform, new Vector2(1f, 0.5f), new Vector2(-124f, 14f), new Vector2(180f, 90f));
                var b = sw.gameObject.AddComponent<Button>();
                b.targetGraphic = sw;
                sw.gameObject.AddComponent<AlienDefense.UI.Kit.UiPressScale>();
                TextMeshProUGUI state = Line(card.transform, "State", "ON", 25f, SubText, TextAlignmentOptions.Center, "Fredoka_SmallLabel");
                Place(state.rectTransform, new Vector2(1f, 0.5f), new Vector2(-124f, -52f), new Vector2(180f, 34f));
                toggles[i] = b;
                images[i] = sw;
                labels[i] = state;
            }

            Image visCard = Image(controls, "Visibility", Gal("Gal2_Card"));
            FromTop(visCard.rectTransform, 0f, 742f, 860f, 206f);
            TextMeshProUGUI visTitle = Line(visCard.transform, "Title", "Profile Visibility", 34f, MainText, TextAlignmentOptions.Left, "Fredoka_HUD", "social.privacy.t3");
            Place(visTitle.rectTransform, new Vector2(0f, 1f), new Vector2(330f, -40f), new Vector2(580f, 48f));
            TextMeshProUGUI visDesc = Line(visCard.transform, "Desc", "Who can see your level, power and statistics.", 25f, SubText, TextAlignmentOptions.Left, "Fredoka_SmallLabel", "social.privacy.d3");
            Place(visDesc.rectTransform, new Vector2(0f, 1f), new Vector2(420f, -82f), new Vector2(760f, 36f));
            string[] v = { "EVERYONE", "FRIENDS", "PRIVATE" };
            var visButtons = new Object[3];
            var visImages = new Object[3];
            for (int i = 0; i < 3; i++)
            {
                Image img = Image(visCard.transform, "Vis_" + v[i], Gal("Gal2_Tab_Idle"), null, true, true);
                Place(img.rectTransform, new Vector2(0.5f, 0f), new Vector2(-272f + i * 272f, 56f), new Vector2(260f, 84f));
                var b = img.gameObject.AddComponent<Button>();
                b.targetGraphic = img;
                img.gameObject.AddComponent<AlienDefense.UI.Kit.UiPressScale>();
                TextMeshProUGUI l = Text(img.transform, "Label", v[i], 27f, White, TextAlignmentOptions.Center, "Fredoka_Button");
                Stretch(l.rectTransform, 12f, 12f, 12f, 10f);
                Loc(l, "social.vis." + i);
                visButtons[i] = b;
                visImages[i] = img;
            }

            Image nameCard = Image(w, "PublicName", Gal("Gal2_Card"));
            FromTop(nameCard.rectTransform, 0f, 962f, 860f, 196f);
            TextMeshProUGUI nameTitle = Line(nameCard.transform, "Title", "Public Name", 34f, MainText, TextAlignmentOptions.Left, "Fredoka_HUD", "social.privacy.t4");
            Place(nameTitle.rectTransform, new Vector2(0f, 1f), new Vector2(330f, -40f), new Vector2(580f, 48f));
            TextMeshProUGUI publicName = Untrusted(Line(nameCard.transform, "Value", "Commander", 32f, Gold, TextAlignmentOptions.Left));
            Place(publicName.rectTransform, new Vector2(0f, 1f), new Vector2(320f, -92f), new Vector2(560f, 46f));
            FitSingleLine(publicName, 22f);
            TextMeshProUGUI nameDesc = Text(nameCard.transform, "Desc", "Your Google name is never shown unless you choose it here.", 24f, SubText, TextAlignmentOptions.Left, "Fredoka_SmallLabel");
            Place(nameDesc.rectTransform, new Vector2(0f, 1f), new Vector2(320f, -146f), new Vector2(560f, 62f));
            Loc(nameDesc, "social.privacy.d4");
            Button edit = SmallButton(nameCard.transform, "EditName", "Kit_Button_Blue", "EDIT NAME", 27f, Vector2.zero, new Vector2(220f, 88f), "social.btn.editname");
            Place((RectTransform)edit.transform, new Vector2(1f, 0.5f), new Vector2(-134f, 0f), new Vector2(220f, 88f));

            Image spin = Spinner(w, "Spinner", 70f, Holo);
            FromTop(spin.rectTransform, -380f, 1118f, 70f, 70f);
            TextMeshProUGUI status = Text(w, "Status", string.Empty, 30f, SubText, TextAlignmentOptions.Center, "Fredoka_HUD");
            FromTop(status.rectTransform, 0f, 1118f, 660f, 84f);
            Button retry = SmallButton(w, "Retry", "Kit_Button_Green", "RETRY", 30f, Vector2.zero, new Vector2(300f, 92f), "common.retry");
            FromTop((RectTransform)retry.transform, 0f, 1226f, 300f, 92f);

            var view = root.gameObject.AddComponent<SocialPrivacyView>();
            W(view, ("_fade", fade), ("_close", close), ("_backdrop", backdrop), ("_controls", group), ("_publicName", publicName), ("_editName", edit), ("_spinner", spin.gameObject),
                ("_status", status), ("_retry", retry), ("_on", Gal("Soc_SwitchOn")), ("_off", Gal("Soc_SwitchOff")), ("_selected", Gal("Gal2_Tab_Active")), ("_idle", Gal("Gal2_Tab_Idle")));
            WArray(view, "_toggles", toggles);
            WArray(view, "_toggleImages", images);
            WArray(view, "_toggleLabels", labels);
            WArray(view, "_visibility", visButtons);
            WArray(view, "_visibilityImages", visImages);
            root.gameObject.SetActive(false);
            return view;
        }

        // ================================================================== dialog

        private static SocialDialogView BuildDialog(Transform canvas)
        {
            RectTransform w = Overlay(canvas, DialogNode, DialogOrder, new Vector2(800f, 560f), null, null, out RectTransform root, out Button backdrop, out SocialFade fade);
            var layout = w.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(56, 56, 52, 56);
            layout.spacing = 22f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            w.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            TextMeshProUGUI title = Untrusted(Text(w, "Title", "ARE YOU SURE?", 42f, MainText, TextAlignmentOptions.Center, "Fredoka_Title", false));
            title.gameObject.AddComponent<LayoutElement>().minHeight = 60f;
            TextMeshProUGUI message = Untrusted(Text(w, "Message", "Message", 31f, SubText, TextAlignmentOptions.Center, "Fredoka_HUD", false));
            message.overflowMode = TextOverflowModes.Overflow;
            message.gameObject.AddComponent<LayoutElement>().minHeight = 60f;
            var buttons = new Object[3];
            var images = new Object[3];
            var labels = new Object[3];
            for (int i = 0; i < 3; i++)
            {
                Button b = Button(w, "Option_" + i, "Kit_Button_Blue", "OPTION", 34f, new Vector2(680f, 104f), out TextMeshProUGUI l);
                Size(b.gameObject, 640f, 104f, 1f);
                buttons[i] = b;
                images[i] = b.GetComponent<Image>();
                labels[i] = l;
            }

            Button cancel = Button(w, "Cancel", "Kit_Button_Gray", "CANCEL", 34f, new Vector2(680f, 100f), out TextMeshProUGUI cl);
            Size(cancel.gameObject, 640f, 100f, 1f);
            var view = root.gameObject.AddComponent<SocialDialogView>();
            W(view, ("_fade", fade), ("_backdrop", backdrop), ("_panel", w), ("_title", title), ("_message", message), ("_cancel", cancel), ("_cancelLabel", cl),
                ("_normal", Kit("Kit_Button_Blue")), ("_destructive", Kit("Kit_Button_Red")));
            WArray(view, "_buttons", buttons);
            WArray(view, "_buttonImages", images);
            WArray(view, "_buttonLabels", labels);
            root.gameObject.SetActive(false);
            return view;
        }

        // ================================================================== main menu + profile screen

        private static FeatureButtonView BuildRailButton(MainMenuPresenter menu, out NotificationBadgeView badge, out RectTransform background, out string note)
        {
            badge = null;
            background = null;
            var ranks = new SerializedObject(menu).FindProperty("_leaderboardButton").objectReferenceValue as FeatureButtonView;
            if (ranks == null)
            {
                note = "NO Ranks button - run menu 3 first";
                return null;
            }

            Transform rail = ranks.transform.parent;
            DestroyAll(rail, ButtonNode);
            GameObject clone = Object.Instantiate(ranks.gameObject, rail);
            clone.name = ButtonNode;
            clone.SetActive(true);
            var button = clone.GetComponent<FeatureButtonView>();
            // owner art (MainMenu/Event/friend.png) when present, else the generated Soc_Friends icon
            Image friendsIcon = clone.transform.Find("Icon").GetComponent<Image>();
            Sprite ownerFriends = AssetDatabase.LoadAssetAtPath<Sprite>(FriendsRailIconPath);
            friendsIcon.sprite = ownerFriends != null ? ownerFriends : Gal("Soc_Friends");
            friendsIcon.preserveAspect = true;
            var label = clone.transform.Find("RailLabel").GetComponent<TextMeshProUGUI>();
            label.text = "Friends";
            LocalizedLabel loc = label.GetComponent<LocalizedLabel>();
            if (loc == null) loc = label.gameObject.AddComponent<LocalizedLabel>();
            loc.Configure("menu.rail.friends", "Friends");
            NotificationBadgeView dotBadge = clone.GetComponentInChildren<NotificationBadgeView>(true);
            if (dotBadge != null) Object.DestroyImmediate(dotBadge.gameObject);
            badge = Badge(clone.transform, new Vector2(1f, 1f), new Vector2(-10f, -12f), 52f);
            W(button, ("_notificationBadge", badge));

            // four buttons on the right rail, same step on both rails so the rows stay level
            string[] right = { "DailyButton", "FreeRewardButton", ranks.name, ButtonNode };
            for (int i = 0; i < right.Length; i++) SetRailY(rail.Find(right[i]), RailFirstY + i * RailStep);
            background = rail.Find("RailBackground") as RectTransform;
            if (background != null)
            {
                background.anchoredPosition = new Vector2(background.anchoredPosition.x, SocialMenuPresenter.RailFullY);
                background.sizeDelta = new Vector2(background.sizeDelta.x, SocialMenuPresenter.RailFullHeight);
            }

            Transform left = rail.parent.parent.Find("LeftRailSlot/LeftFeatureRail");
            if (left != null)
            {
                string[] names = { "FeatureButton_01", "FeatureButton_02", "MissionsButton" };
                for (int i = 0; i < names.Length; i++) SetRailY(left.Find(names[i]), RailFirstY + i * RailStep);
                if (left.Find("RailBackground") is RectTransform lb)
                {
                    lb.anchoredPosition = new Vector2(lb.anchoredPosition.x, SocialMenuPresenter.RailShortY);
                    lb.sizeDelta = new Vector2(lb.sizeDelta.x, SocialMenuPresenter.RailShortHeight);
                }
            }

            note = "Friends rail button below Ranks";
            return button;
        }

        private static void SetRailY(Transform t, float y)
        {
            if (t is RectTransform rt) rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, y);
        }

        private static ProfileSocialView BuildProfileScreen(Transform canvas, out string note)
        {
            Transform root = canvas.Find("SafeArea/ProfileRoot");
            Transform bar = root != null ? root.Find("BottomBar") : null;
            Transform leftColumn = root != null ? root.Find("ProfilePage/PlayerInfoCard/LeftColumn") : null;
            Transform settings = bar != null ? bar.Find("SettingsButton") : null;
            if (leftColumn == null || settings == null)
            {
                note = "NO profile screen - run Setup/44 first";
                return null;
            }

            DestroyAll(bar, TileNode);
            DestroyAll(leftColumn, PillNode);

            GameObject tile = Object.Instantiate(settings.gameObject, bar);
            tile.name = TileNode;
            var tileRt = (RectTransform)tile.transform;
            tileRt.anchoredPosition = new Vector2(812f, tileRt.anchoredPosition.y);
            tile.transform.Find("Icon").GetComponent<Image>().sprite = Gal("Soc_Friends");
            var tileLabel = tile.transform.Find("Label").GetComponent<TextMeshProUGUI>();
            tileLabel.text = "Friends";
            tileLabel.enableAutoSizing = true;
            tileLabel.fontSizeMin = 22f;
            tileLabel.fontSizeMax = tileLabel.fontSize;
            NotificationBadgeView badge = Badge(tile.transform, new Vector2(1f, 1f), new Vector2(-14f, -12f), 56f);

            Image pill = Image(leftColumn, PillNode, Kit("Kit_Button_Blue"), null, true, true);
            Place(pill.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 34f), new Vector2(316f, 78f));
            var pillButton = pill.gameObject.AddComponent<Button>();
            pillButton.targetGraphic = pill;
            pill.gameObject.AddComponent<AlienDefense.UI.Kit.UiPressScale>();
            Image copy = Image(pill.transform, "Icon", Gal("Soc_Copy"), null, false);
            Place(copy.rectTransform, new Vector2(0f, 0.5f), new Vector2(40f, 3f), new Vector2(42f, 42f));
            TextMeshProUGUI code = Untrusted(Line(pill.transform, "Code", "-", 30f, White, TextAlignmentOptions.Center, "Fredoka_Button"));
            Stretch(code.rectTransform, 64f, 10f, 14f, 4f);
            FitSingleLine(code, 20f);

            ProfileSocialView view = root.GetComponent<ProfileSocialView>();
            if (view == null) view = root.gameObject.AddComponent<ProfileSocialView>();
            W(view, ("_codeButton", pillButton), ("_code", code), ("_friends", tile.GetComponent<Button>()), ("_friendsLabel", tileLabel), ("_badge", badge));
            WArray(view, "_roots", tile, pill.gameObject);
            note = "Profile: Friend Code pill + Friends tile";
            return view;
        }
    }
}
