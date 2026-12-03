using System.Collections.Generic;
using System.IO;
using AlienDefense.UI;
using AlienDefense.UI.Profile;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AlienDefense.EditorTools
{
    /// <summary>Builds the Player Profile + Settings screen into MainMenu (Canvas/SafeArea/ProfileRoot), menu
    /// "AlienDefense/Setup/44. Build Player Profile Screen". Re-runnable: ProfileRoot keeps its components (the
    /// presenter references it), its children are rebuilt.
    ///
    /// Layout (canvas 1080x2280, match height; widths stretch): header bar 170 (bleeds up into the notch), the
    /// UFO hero (softened hangar backdrop, hologram pad, the shared 3D UFO preview) ~45%, the player card ~35%
    /// (avatar / level / energy | name / ID / five stat rows), bottom bar 240 (Back / Profile / Settings; bleeds
    /// down). Settings is a second page in the same area. Reusable prefabs in Prefabs/UI/Profile: ProfileStatRow,
    /// SettingsToggleRow, SettingsLargeButton. Generated sprites in Art/UI/Profile (procedural shapes, the
    /// softened hangar from behindbg.png, the full-bleed pattern from mainmenubg.png); game icons are reused.
    ///
    /// Runs once by itself after a compile when EditorTemp/ProfileScreen.build.request exists.</summary>
    public static class ProfileScreenBuilder
    {
        private const string ScenePath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        private const string ArtFolder = "Assets/_Game/Art/UI/Profile";
        private const string PrefabFolder = "Assets/_Game/Prefabs/UI/Profile";
        private const string ConfigPath = "Assets/_Game/Data/UI/ProfileSettingsConfig.asset";
        private const string FontPath = "Assets/_Game/Font/Fredoka-Bold SDF.asset";
        private const string FontMaterials = "Assets/_Game/Font/Materials/";
        private const string GameSprites = "Assets/_Game/Art/Sprite/";
        public const string RequestPath = "Assets/_Game/EditorTemp/ProfileScreen.build.request";

        private const float HeaderHeight = 170f;
        private const float NavHeight = 240f;
        private const float CardHeight = 800f;

        private static readonly Color Navy = Hex("#173A73");
        private static readonly Color ValueGreen = Hex("#1FA83A");
        private static readonly Color Yellow = Hex("#FFD23A");
        private static readonly Color IdBlue = Hex("#2D5E93");
        private static readonly Color Cyan = Hex("#3CCBFF");
        private static readonly Color Orange = Hex("#FFB02E");

        private static TMP_FontAsset _font;
        private static Material _titleMaterial;
        private static Material _buttonMaterial;
        private static readonly Dictionary<string, Sprite> Art = new Dictionary<string, Sprite>();
        private static int _uiLayer;

        // ================================================================== entry points

        [MenuItem("AlienDefense/Setup/44. Build Player Profile Screen")]
        private static void BuildFromMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[ProfileScreen] Leave Play mode first.");
                return;
            }

            Build();
        }

        [InitializeOnLoadMethod]
        private static void AutoRunOnLoad()
        {
            EditorApplication.delayCall += TryAutoRun;
        }

        private static void TryAutoRun()
        {
            if (!File.Exists(RequestPath) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
            {
                return;
            }

            File.Delete(RequestPath);
            if (File.Exists(RequestPath + ".meta"))
            {
                File.Delete(RequestPath + ".meta");
            }

            Debug.Log("[ProfileScreen] Build request found - building the Player Profile screen.");
            Build();
        }

        public static void Build()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                if (scene.isDirty)
                {
                    Debug.LogWarning("[ProfileScreen] Save or close the open scene first (this opens MainMenu).");
                    return;
                }

                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            _uiLayer = LayerMask.NameToLayer("UI");
            LoadFonts();
            PaintArt();
            ProfileSettingsConfig config = EnsureConfig();
            EditorFolderUtility.EnsureFolder(PrefabFolder);
            GameObject statPrefab = BuildStatRowPrefab();
            GameObject togglePrefab = BuildToggleRowPrefab();
            GameObject buttonPrefab = BuildLargeButtonPrefab();

            var view = Object.FindFirstObjectByType<ProfileView>(FindObjectsInactive.Include);
            var presenter = Object.FindFirstObjectByType<ProfilePresenter>(FindObjectsInactive.Include);
            var preview = Object.FindFirstObjectByType<ProfileUfoPreviewController>(FindObjectsInactive.Include);
            if (view == null || presenter == null || preview == null)
            {
                Debug.LogError("[ProfileScreen] MainMenu needs ProfileRoot (ProfileView), ProfilePresenter and ProfileUfoPreviewWorld.");
                return;
            }

            var oldPresenter = new SerializedObject(presenter);
            var menuContent = oldPresenter.FindProperty("_menuContentRoot").objectReferenceValue as GameObject;
            var topHud = oldPresenter.FindProperty("_topHudRoot").objectReferenceValue as GameObject;
            var bottomNav = oldPresenter.FindProperty("_bottomNavigationRoot").objectReferenceValue as GameObject;

            Transform root = view.transform;
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                Object.DestroyImmediate(root.GetChild(i).gameObject);
            }

            root.gameObject.SetActive(false);
            var rootGroup = root.GetComponent<CanvasGroup>() ?? root.gameObject.AddComponent<CanvasGroup>();
            rootGroup.alpha = 1f;
            Stretch((RectTransform)root);

            // Back to front: background, pages, header, bottom bar, overlays.
            Image background = Img("Background", root, Art["Bg"], Color.white, false, true);
            Stretch(background.rectTransform);
            background.gameObject.AddComponent<FullScreenBackdrop>();

            RectTransform profilePage = Page(root, "ProfilePage", true);
            RectTransform settingsPage = Page(root, "SettingsPage", false);
            BuildHero(profilePage, preview, out RectTransform hero, out RectTransform ufoFrame, out RawImage ufoImage);
            ProfileStatRowView[] stats = BuildCard(profilePage, statPrefab, out RectTransform card, out Image avatar,
                out Button changeAvatar, out TMP_Text level, out TMP_Text energyText, out Image energyFill,
                out TMP_Text nameText, out Button editName, out TMP_Text idText, out Button copyId);

            RectTransform header = BuildHeader(root, out TMP_Text title);
            ProfileBottomBarView bar = BuildBottomBar(root);
            ProfileInfoPopupView infoPopup = BuildInfoPopup(root);
            ProfileSettingsView settings = BuildSettings(settingsPage, togglePrefab, buttonPrefab, infoPopup, config);
            EditNamePopupView editPopup = BuildEditNamePopup(root);
            BuildToast(root, out CanvasGroup toastGroup, out TMP_Text toastText);

            view.Configure(rootGroup, header, title, profilePage.GetComponent<CanvasGroup>(), settingsPage.GetComponent<CanvasGroup>(),
                hero, ufoFrame, ufoImage);
            view.ConfigureCard(card, avatar, changeAvatar, level, energyText, energyFill, nameText, editName, idText, copyId,
                stats[0], stats[1], stats[2], stats[3], stats[4]);
            view.ConfigureOverlays(editPopup, toastGroup, toastText);
            EditorUtility.SetDirty(view);

            presenter.Configure(view, preview, bar, settings, menuContent, topHud, bottomNav, Load("MainMenu/Avatar/Avatar.png"));
            var presenterSo = new SerializedObject(presenter);
            presenterSo.FindProperty("_ufoFrameFill").floatValue = 1.05f; // UFO ~75% of the screen width (bigger, 2026-11-28)
            presenterSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(presenter);

            // The shared preview renders into the new hero picture by default (the Inventory borrows it), sharper.
            var previewSo = new SerializedObject(preview);
            previewSo.FindProperty("_targetImage").objectReferenceValue = ufoImage;
            previewSo.FindProperty("_textureWidth").intValue = 768;
            previewSo.FindProperty("_textureHeight").intValue = 576;
            previewSo.ApplyModifiedPropertiesWithoutUndo();

            Debug.Log("[ProfileScreen] " + AlienDefense.EditorTools.Profile.ProfilePremiumV2.Apply(scene)); // premium V2 restyle on top
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[ProfileScreen] Player Profile + Settings rebuilt in MainMenu and saved.");
        }

        // ================================================================== header / pages / bar

        private static RectTransform BuildHeader(Transform root, out TMP_Text title)
        {
            RectTransform header = Rect("Header", root);
            header.anchorMin = new Vector2(0f, 1f);
            header.anchorMax = new Vector2(1f, 1f);
            header.pivot = new Vector2(0.5f, 1f);
            header.sizeDelta = new Vector2(0f, HeaderHeight);
            header.anchoredPosition = Vector2.zero;

            Image bar = Img("Bar", header, Art["HeaderBar"], Color.white, false, true);
            Stretch(bar.rectTransform, 0f, 0f, 0f, -320f); // bleeds up behind the notch / status bar
            Image shade = Img("Shade", header, Art["White"], new Color(0.02f, 0.08f, 0.22f, 0.28f));
            Bottom(shade.rectTransform, 12f, -12f);
            Image line = Img("Separator", header, Art["White"], Hex("#8FE6FF"));
            Bottom(line.rectTransform, 8f, 0f);

            title = Text("Title", header, ProfileView.ProfileTitle, 74f, Color.white, _titleMaterial, TextAlignmentOptions.MidlineLeft);
            Stretch(title.rectTransform, 40f, 6f, 40f, 0f);
            return header;
        }

        private static RectTransform Page(Transform root, string name, bool active)
        {
            RectTransform page = Rect(name, root);
            Stretch(page, 0f, NavHeight, 0f, HeaderHeight);
            page.gameObject.AddComponent<CanvasGroup>();
            page.gameObject.SetActive(active);
            return page;
        }

        private static ProfileBottomBarView BuildBottomBar(Transform root)
        {
            RectTransform nav = Rect("BottomBar", root);
            nav.anchorMin = Vector2.zero;
            nav.anchorMax = new Vector2(1f, 0f);
            nav.pivot = new Vector2(0.5f, 0f);
            nav.sizeDelta = new Vector2(0f, NavHeight);
            nav.anchoredPosition = Vector2.zero;

            Image bar = Img("Bar", nav, Art["NavBar"], Color.white, false, true);
            Stretch(bar.rectTransform, 0f, -320f, 0f, 0f); // bleeds down behind the gesture bar
            Image line = Img("TopLine", nav, Art["White"], Hex("#8FE6FF"));
            Top(line.rectTransform, 8f, 0f);

            Button back = NavTile(nav, "BackButton", 30f, new Vector2(230f, 186f), Art["TileBlue"], Art["IconBack"], null, out _);
            Button profile = NavTile(nav, "ProfileButton", 284f, new Vector2(240f, 204f), Art["TileOrange"], Load("MainMenu/Avatar/Avatar.png"), "Profile", out Image profileTile);
            Button settings = NavTile(nav, "SettingsButton", 548f, new Vector2(240f, 204f), Art["TileBlue"], Art["IconGear"], "Settings", out Image settingsTile);

            var view = nav.gameObject.AddComponent<ProfileBottomBarView>();
            view.Wire(back, profile, settings, profileTile, settingsTile, Art["TileOrange"], Art["TileBlue"]);
            return view;
        }

        private static Button NavTile(Transform parent, string name, float x, Vector2 size, Sprite tile, Sprite icon, string caption, out Image tileImage)
        {
            RectTransform rect = Rect(name, parent);
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = new Vector2(x, 4f);
            rect.sizeDelta = size;
            tileImage = rect.gameObject.AddComponent<Image>();
            tileImage.sprite = tile;
            tileImage.type = Image.Type.Sliced;
            Button button = MakeButton(rect.gameObject, tileImage);

            Image glyph = Img("Icon", rect, icon, Color.white);
            glyph.preserveAspect = true;
            if (caption == null)
            {
                Center(glyph.rectTransform, new Vector2(0f, 0f), new Vector2(124f, 124f));
            }
            else
            {
                Center(glyph.rectTransform, new Vector2(0f, 22f), new Vector2(128f, 128f));
                TMP_Text label = Text("Label", rect, caption, 38f, Color.white, _buttonMaterial, TextAlignmentOptions.Center);
                label.rectTransform.anchorMin = new Vector2(0f, 0f);
                label.rectTransform.anchorMax = new Vector2(1f, 0f);
                label.rectTransform.pivot = new Vector2(0.5f, 0f);
                label.rectTransform.anchoredPosition = new Vector2(0f, 10f);
                label.rectTransform.sizeDelta = new Vector2(-12f, 54f);
            }

            return button;
        }

        // ================================================================== UFO hero

        private static void BuildHero(Transform page, ProfileUfoPreviewController preview, out RectTransform hero, out RectTransform ufoFrame, out RawImage ufoImage)
        {
            hero = Rect("UFOHeroArea", page);
            Stretch(hero, 0f, CardHeight + 24f, 0f, 0f);

            // Softened hangar, reaching under the card so its floor fades into the page instead of ending in a line.
            RectTransform hangarArea = Rect("HangarArea", hero);
            Stretch(hangarArea, 0f, -280f, 0f, 0f);
            Image hangar = Img("HangarEnvironment", hangarArea, Art["Hangar"], Color.white);
            var fitter = hangar.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = Art["Hangar"].rect.width / Art["Hangar"].rect.height;
            Image vignette = Img("Vignette", hero, Art["Vignette"], Color.white);
            Stretch(vignette.rectTransform, 0f, -280f, 0f, 0f);

            // Hologram landing pad under the UFO.
            RectTransform platform = Rect("HologramPlatform", hero);
            platform.anchorMin = platform.anchorMax = new Vector2(0.5f, 0f);
            platform.anchoredPosition = new Vector2(0f, 150f);
            platform.sizeDelta = Vector2.zero;
            Image glow = Img("PlatformGlow", platform, Art["PadGlow"], new Color(0.35f, 0.9f, 1f, 0.7f));
            Center(glow.rectTransform, Vector2.zero, new Vector2(820f, 250f));
            RectTransform ringPivot = Rect("RingPivot", platform);
            ringPivot.localScale = new Vector3(1f, 0.3f, 1f); // flattened: the rings lie on the floor
            Image outer = Img("OuterRing", ringPivot, Load("MainMenu/Defense/card/holo_ring.png"), new Color(0.55f, 0.95f, 1f, 0.75f));
            Center(outer.rectTransform, Vector2.zero, new Vector2(720f, 720f));
            Image inner = Img("InnerRing", ringPivot, Art["Ring"], new Color(0.45f, 0.9f, 1f, 0.6f));
            Center(inner.rectTransform, Vector2.zero, new Vector2(500f, 500f));
            RectTransform motes = Rect("Particles", platform);
            motes.sizeDelta = Vector2.zero;
            var moteList = new RectTransform[8];
            for (int i = 0; i < moteList.Length; i++)
            {
                Image mote = Img("Mote" + i, motes, Art["Mote"], new Color(0.75f, 1f, 1f, 0f));
                Center(mote.rectTransform, Vector2.zero, Vector2.one * (14f + (i % 3) * 6f));
                moteList[i] = mote.rectTransform;
            }

            var fx = platform.gameObject.AddComponent<ProfileHeroFx>();
            fx.Wire(outer.rectTransform, inner.rectTransform, glow, moteList);

            // The 3D UFO (shared preview camera -> RenderTexture, transparent background), 4:3 like the texture.
            ufoFrame = Rect("UFOPreview", hero);
            ufoFrame.anchorMin = new Vector2(0f, 0.04f);
            ufoFrame.anchorMax = new Vector2(1f, 1f);
            ufoFrame.offsetMin = Vector2.zero;
            ufoFrame.offsetMax = Vector2.zero;
            RectTransform fit = Rect("Fit", ufoFrame);
            var frameFitter = fit.gameObject.AddComponent<AspectRatioFitter>();
            frameFitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            frameFitter.aspectRatio = 4f / 3f;
            ufoImage = fit.gameObject.AddComponent<RawImage>();
            ufoImage.raycastTarget = false;
            ufoImage.color = Color.white;

            Image drag = Img("DragArea", ufoFrame, Art["White"], new Color(1f, 1f, 1f, 0f), false, true);
            Stretch(drag.rectTransform, 80f, 40f, 80f, 40f);
            drag.gameObject.AddComponent<ProfileUfoDragArea>().Wire(preview);
        }

        // ================================================================== player card

        private static ProfileStatRowView[] BuildCard(Transform page, GameObject statPrefab, out RectTransform card,
            out Image avatar, out Button changeAvatar, out TMP_Text level, out TMP_Text energyText, out Image energyFill,
            out TMP_Text nameText, out Button editName, out TMP_Text idText, out Button copyId)
        {
            card = Rect("PlayerInfoCard", page);
            card.anchorMin = Vector2.zero;
            card.anchorMax = new Vector2(1f, 0f);
            card.pivot = new Vector2(0.5f, 0f);
            card.offsetMin = new Vector2(26f, 0f);
            card.offsetMax = new Vector2(-26f, 0f);
            card.sizeDelta = new Vector2(card.sizeDelta.x, CardHeight);
            card.anchoredPosition = new Vector2(0f, 12f);

            Image shadow = Img("Shadow", card, Art["Card"], new Color(0f, 0.04f, 0.15f, 0.35f), true);
            Stretch(shadow.rectTransform, 4f, -14f, -4f, 10f);
            Image body = Img("Body", card, Art["Card"], Color.white, true, true);
            Stretch(body.rectTransform);

            // ---- left column: avatar, level, energy
            RectTransform left = Rect("LeftColumn", card);
            left.anchorMin = new Vector2(0f, 0f);
            left.anchorMax = new Vector2(0f, 1f);
            left.pivot = new Vector2(0f, 1f);
            left.sizeDelta = new Vector2(330f, -56f);
            left.anchoredPosition = new Vector2(26f, -28f);

            Image frame = Img("AvatarFrame", left, Art["AvatarFrame"], Color.white, true);
            TopCenter(frame.rectTransform, 0f, new Vector2(286f, 286f));
            avatar = Img("Avatar", frame.rectTransform, Load("MainMenu/Avatar/Avatar.png"), Color.white);
            avatar.preserveAspect = true;
            Stretch(avatar.rectTransform, 22f, 14f, 22f, 22f);
            Image refresh = Img("ChangeAvatarButton", frame.rectTransform, Art["Badge"], Hex("#3C8DF0"));
            refresh.rectTransform.anchorMin = refresh.rectTransform.anchorMax = new Vector2(1f, 0f);
            refresh.rectTransform.anchoredPosition = new Vector2(-30f, 30f);
            refresh.rectTransform.sizeDelta = new Vector2(78f, 78f);
            changeAvatar = MakeButton(refresh.gameObject, refresh);
            refresh.gameObject.SetActive(false); // one avatar today: no picker to open

            level = Text("Level", left, "Level: 1", 56f, Yellow, _titleMaterial, TextAlignmentOptions.Center);
            TopCenter(level.rectTransform, -300f, new Vector2(330f, 80f));

            RectTransform energy = Rect("Energy", left);
            TopCenter(energy, -398f, new Vector2(286f, 82f));
            Image track = Img("Track", energy, Art["EnergyTrack"], Color.white, true);
            Stretch(track.rectTransform);
            energyFill = Img("Fill", energy, Art["EnergyFill"], Color.white);
            Stretch(energyFill.rectTransform, 10f, 10f, 10f, 10f);
            energyFill.type = Image.Type.Filled;
            energyFill.fillMethod = Image.FillMethod.Horizontal;
            energyFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            energyFill.fillAmount = 1f;
            Image bolt = Img("Icon", energy, Load("MainMenu/Avatar/lightningicon.png"), Color.white);
            bolt.preserveAspect = true;
            bolt.rectTransform.anchorMin = bolt.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            bolt.rectTransform.anchoredPosition = new Vector2(16f, 2f);
            bolt.rectTransform.sizeDelta = new Vector2(96f, 96f);
            energyText = Text("Value", energy, "0/0", 42f, Color.white, _buttonMaterial, TextAlignmentOptions.Center);
            Stretch(energyText.rectTransform, 60f, 0f, 10f, 0f);
            // tidy square-ish bar: small corners, bolt inside, exact-size fill (shared with menu 44b, user request 2026-11-27)
            AlienDefense.EditorTools.Profile.ProfileCardPolish.Energy(energy, track, energyFill, bolt, energyText);

            // ---- right column: name, id, stats
            RectTransform right = Rect("RightColumn", card);
            Stretch(right, 376f, 26f, 30f, 30f);

            RectTransform nameRow = Rect("NameRow", right);
            TopStretch(nameRow, 0f, 104f);
            Image namePill = Img("Pill", nameRow, Art["NamePill"], Color.white, true);
            Stretch(namePill.rectTransform);
            nameText = Text("Name", nameRow, "UFO_Pilot", 48f, Color.white, _buttonMaterial, TextAlignmentOptions.MidlineLeft);
            Stretch(nameText.rectTransform, 26f, 0f, 112f, 0f);
            nameText.enableAutoSizing = true;
            nameText.fontSizeMin = 32f;
            nameText.fontSizeMax = 48f;
            Image edit = Img("EditButton", nameRow, Load("MainMenu/Btn/editbtn.png"), Color.white);
            edit.preserveAspect = true;
            edit.rectTransform.anchorMin = edit.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            edit.rectTransform.pivot = new Vector2(1f, 0.5f);
            edit.rectTransform.anchoredPosition = new Vector2(-8f, 0f);
            edit.rectTransform.sizeDelta = new Vector2(92f, 92f);
            editName = MakeButton(edit.gameObject, edit);

            RectTransform idRow = Rect("PlayerIdRow", right);
            TopStretch(idRow, -118f, 70f);
            Image idPill = Img("Pill", idRow, Art["IdPill"], Color.white, true, true);
            Stretch(idPill.rectTransform);
            Image copy = Img("CopyIcon", idRow, Art["IconCopy"], Color.white);
            copy.rectTransform.anchorMin = copy.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            copy.rectTransform.anchoredPosition = new Vector2(38f, 0f);
            copy.rectTransform.sizeDelta = new Vector2(46f, 46f);
            idText = Text("Id", idRow, "ID: -", 32f, IdBlue, null, TextAlignmentOptions.MidlineLeft);
            Stretch(idText.rectTransform, 74f, 0f, 18f, 0f);
            copyId = MakeButton(idRow.gameObject, idPill);

            RectTransform statsRoot = Rect("Stats", right);
            Stretch(statsRoot, 0f, 0f, 0f, 200f);
            var layout = statsRoot.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            layout.spacing = 0f;

            var rows = new ProfileStatRowView[5];
            rows[0] = StatRow(statPrefab, statsRoot, "PowerRow", Load("MainMenu/Avatar/strong.png"), "Power", true, 50f);
            rows[1] = StatRow(statPrefab, statsRoot, "CentralBuildingRow", Load("MainMenu/Tab/base.png"), "Central Building", true, 0f);
            rows[2] = StatRow(statPrefab, statsRoot, "CampaignRow", Load("Play/LevelUpdate/ufoicon.png"), "Campaign Mission", true, 0f);
            rows[3] = StatRow(statPrefab, statsRoot, "TowerDamageRow", Load("MainMenu/Tab/tower.png"), "Tower Damage", true, 0f);
            rows[4] = StatRow(statPrefab, statsRoot, "ZombiesKilledRow", Load("Play/HUD/bossicon.png"), "Zombies Killed", false, 0f);
            return rows;
        }

        private static ProfileStatRowView StatRow(GameObject prefab, Transform parent, string name, Sprite icon, string label, bool separator, float valueSize)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = name;
            var row = go.GetComponent<ProfileStatRowView>();
            row.SetContent(icon, label, separator);
            row.SetValue("0");
            if (valueSize > 0f)
            {
                Transform value = go.transform.Find("Value");
                if (value != null)
                {
                    value.GetComponent<TMP_Text>().fontSize = valueSize; // Power reads first
                }
            }

            RecordOverrides(go);
            return row;
        }

        // ================================================================== settings page

        private static ProfileSettingsView BuildSettings(Transform page, GameObject togglePrefab, GameObject buttonPrefab,
            ProfileInfoPopupView popup, ProfileSettingsConfig config)
        {
            // Top-anchored and as tall as its content (no empty band at the bottom of the card).
            Image card = Img("SettingsCard", page, Art["Panel"], Color.white, true, true);
            card.rectTransform.anchorMin = new Vector2(0f, 1f);
            card.rectTransform.anchorMax = new Vector2(1f, 1f);
            card.rectTransform.pivot = new Vector2(0.5f, 1f);
            card.rectTransform.offsetMin = new Vector2(36f, 0f);
            card.rectTransform.offsetMax = new Vector2(-36f, 0f);
            card.rectTransform.anchoredPosition = new Vector2(0f, -48f);
            card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var layout = card.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(44, 44, 50, 40);
            layout.spacing = 22f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            SettingsToggleRow sound = ToggleRow(togglePrefab, card.transform, "SoundRow", Load("Play/PausePanel/sfxicon.png"), "SOUND");
            SettingsToggleRow music = ToggleRow(togglePrefab, card.transform, "MusicRow", Load("Play/PausePanel/musicbgicon.png"), "MUSIC");
            SettingsToggleRow vibration = ToggleRow(togglePrefab, card.transform, "VibrationRow", Load("Play/PausePanel/vibrationicon.png"), "VIBRATION");
            Spacer(card.transform, 12f);
            SettingsLargeButton language = LargeButton(buttonPrefab, card.transform, "LanguageButton", "English");
            SettingsLargeButton account = LargeButton(buttonPrefab, card.transform, "AccountButton", "Account");
            SettingsLargeButton other = LargeButton(buttonPrefab, card.transform, "OtherButton", "Other");
            Spacer(card.transform, 24f);
            SettingsLargeButton contact = LargeButton(buttonPrefab, card.transform, "ContactUsButton", "Contact Us");

            Image privacyImage = Img("PrivacyPolicyButton", card.transform, Art["NavyButton"], Color.white, true, true);
            var privacyLayout = privacyImage.gameObject.AddComponent<LayoutElement>();
            privacyLayout.preferredWidth = 680f;
            privacyLayout.preferredHeight = 96f;
            var privacyGroup = privacyImage.gameObject.AddComponent<CanvasGroup>();
            Button privacy = MakeButton(privacyImage.gameObject, privacyImage);
            TMP_Text privacyLabel = Text("Label", privacyImage.transform, "Privacy Policy", 36f, Color.white, null, TextAlignmentOptions.Center);
            Stretch(privacyLabel.rectTransform);

            TMP_Text version = Text("Version", card.transform, "v 1.0", 40f, Color.white, _buttonMaterial, TextAlignmentOptions.Center);
            var versionLayout = version.gameObject.AddComponent<LayoutElement>();
            versionLayout.preferredWidth = 680f;
            versionLayout.preferredHeight = 64f;

            var view = page.gameObject.AddComponent<ProfileSettingsView>();
            view.Configure(sound, music, vibration, language, account, other, contact, privacy, privacyGroup, version, popup, config);
            return view;
        }

        private static SettingsToggleRow ToggleRow(GameObject prefab, Transform parent, string name, Sprite icon, string title)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = name;
            var row = go.GetComponent<SettingsToggleRow>();
            row.SetContent(icon, title);
            row.SetOn(true, false);
            RecordOverrides(go);
            return row;
        }

        private static SettingsLargeButton LargeButton(GameObject prefab, Transform parent, string name, string label)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = name;
            var button = go.GetComponent<SettingsLargeButton>();
            button.SetLabel(label);
            button.SetBadge(false);
            RecordOverrides(go);
            return button;
        }

        private static void Spacer(Transform parent, float height)
        {
            RectTransform spacer = Rect("Spacer", parent);
            var element = spacer.gameObject.AddComponent<LayoutElement>();
            element.preferredHeight = height;
            element.preferredWidth = 10f;
        }

        // ================================================================== popups / toast

        private static EditNamePopupView BuildEditNamePopup(Transform root)
        {
            RectTransform popupRoot = Rect("EditNamePopup", root);
            Stretch(popupRoot);
            Image dim = Img("Dim", popupRoot, Art["White"], new Color(0.01f, 0.03f, 0.1f, 0.68f), false, true);
            Stretch(dim.rectTransform);
            dim.gameObject.AddComponent<FullScreenBackdrop>();

            Image panel = Img("Panel", popupRoot, Art["Panel"], Color.white, true, true);
            Center(panel.rectTransform, new Vector2(0f, 120f), new Vector2(880f, 600f));
            TMP_Text title = Text("Title", panel.transform, "Edit Name", 60f, Color.white, _titleMaterial, TextAlignmentOptions.Center);
            TopStretch(title.rectTransform, -36f, 90f);

            Image field = Img("Input", panel.transform, Art["IdPill"], Color.white, true, true);
            field.rectTransform.anchorMin = new Vector2(0f, 1f);
            field.rectTransform.anchorMax = new Vector2(1f, 1f);
            field.rectTransform.pivot = new Vector2(0.5f, 1f);
            field.rectTransform.offsetMin = new Vector2(56f, 0f);
            field.rectTransform.offsetMax = new Vector2(-56f, 0f);
            field.rectTransform.sizeDelta = new Vector2(field.rectTransform.sizeDelta.x, 118f);
            field.rectTransform.anchoredPosition = new Vector2(0f, -150f);
            RectTransform area = Rect("Text Area", field.transform);
            Stretch(area, 28f, 10f, 28f, 10f);
            area.gameObject.AddComponent<RectMask2D>();
            TMP_Text placeholder = Text("Placeholder", area, "3-18 letters, numbers, _", 42f, new Color(0.18f, 0.37f, 0.58f, 0.5f), null, TextAlignmentOptions.MidlineLeft);
            Stretch(placeholder.rectTransform);
            TMP_Text text = Text("Text", area, "", 46f, Navy, null, TextAlignmentOptions.MidlineLeft);
            Stretch(text.rectTransform);
            var input = field.gameObject.AddComponent<TMP_InputField>();
            input.textViewport = area;
            input.textComponent = text;
            input.placeholder = placeholder;
            input.targetGraphic = field;
            input.fontAsset = _font;
            input.pointSize = 46f;
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.characterLimit = AlienDefense.Save.ProfileIdentityUtility.MaxDisplayNameLength;
            input.selectionColor = new Color(0.3f, 0.65f, 1f, 0.3f); // soft, so the selected name stays readable
            input.caretColor = Navy;
            input.customCaretColor = true;
            input.caretWidth = 3;

            TMP_Text error = Text("Error", panel.transform, "", 34f, Hex("#FF6B4A"), null, TextAlignmentOptions.Center);
            TopStretch(error.rectTransform, -282f, 60f);
            error.textWrappingMode = TextWrappingModes.Normal;
            error.gameObject.SetActive(false);

            Button cancel = PopupButton(panel.transform, "CancelButton", "Cancel", Art["NavyButton"], new Vector2(-180f, 70f));
            Button confirm = PopupButton(panel.transform, "ConfirmButton", "Confirm", Art["CyanButton"], new Vector2(180f, 70f));

            var view = popupRoot.gameObject.AddComponent<EditNamePopupView>();
            view.Wire(popupRoot.gameObject, input, cancel, confirm, error);
            popupRoot.gameObject.SetActive(false);
            return view;
        }

        private static Button PopupButton(Transform parent, string name, string label, Sprite sprite, Vector2 bottomPos)
        {
            Image image = Img(name, parent, sprite, Color.white, true, true);
            image.rectTransform.anchorMin = image.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            image.rectTransform.anchoredPosition = bottomPos;
            image.rectTransform.sizeDelta = new Vector2(320f, 112f);
            TMP_Text text = Text("Label", image.transform, label, 46f, Color.white, _buttonMaterial, TextAlignmentOptions.Center);
            Stretch(text.rectTransform);
            return MakeButton(image.gameObject, image);
        }

        private static ProfileInfoPopupView BuildInfoPopup(Transform root)
        {
            RectTransform popupRoot = Rect("InfoPopup", root);
            Stretch(popupRoot);
            Image dim = Img("Dim", popupRoot, Art["White"], new Color(0.01f, 0.03f, 0.1f, 0.68f), false, true);
            Stretch(dim.rectTransform);
            dim.gameObject.AddComponent<FullScreenBackdrop>();
            Button backdrop = dim.gameObject.AddComponent<Button>();
            backdrop.transition = Selectable.Transition.None;

            Image panel = Img("Panel", popupRoot, Art["Panel"], Color.white, true, true);
            panel.rectTransform.anchorMin = panel.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            panel.rectTransform.sizeDelta = new Vector2(880f, 0f);
            var layout = panel.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(48, 48, 44, 44);
            layout.spacing = 22f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            var fitter = panel.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            TMP_Text title = Text("Title", panel.transform, "Title", 58f, Color.white, _titleMaterial, TextAlignmentOptions.Center);
            Sized(title.gameObject, 784f, 84f);
            TMP_Text body = Text("Body", panel.transform, "", 36f, Hex("#DDF3FF"), null, TextAlignmentOptions.Center);
            body.textWrappingMode = TextWrappingModes.Normal;
            body.overflowMode = TextOverflowModes.Overflow;
            var bodyLayout = body.gameObject.AddComponent<LayoutElement>();
            bodyLayout.preferredWidth = 784f;

            // 4 options: Settings > Other = graphics, frame rate, camera shake, reduced motion.
            var options = new Button[4];
            var labels = new TMP_Text[4];
            var backgrounds = new Image[4];
            for (int i = 0; i < 4; i++)
            {
                Image image = Img("Option" + i, panel.transform, Art["WhiteButton"], Cyan, true, true);
                Sized(image.gameObject, 680f, 116f);
                labels[i] = Text("Label", image.transform, "Option", 44f, Color.white, _buttonMaterial, TextAlignmentOptions.Center);
                Stretch(labels[i].rectTransform, 16f, 0f, 16f, 0f);
                labels[i].enableAutoSizing = true;
                labels[i].fontSizeMin = 30f;
                labels[i].fontSizeMax = 44f;
                options[i] = MakeButton(image.gameObject, image);
                backgrounds[i] = image;
            }

            Image closeImage = Img("CloseButton", panel.transform, Art["NavyButton"], Color.white, true, true);
            Sized(closeImage.gameObject, 420f, 100f);
            TMP_Text closeLabel = Text("Label", closeImage.transform, "Close", 42f, Color.white, _buttonMaterial, TextAlignmentOptions.Center);
            Stretch(closeLabel.rectTransform);
            Button close = MakeButton(closeImage.gameObject, closeImage);

            var view = popupRoot.gameObject.AddComponent<ProfileInfoPopupView>();
            view.Wire(popupRoot.gameObject, panel.rectTransform, title, body, options, labels, backgrounds, close, backdrop);
            var so = new SerializedObject(view);
            so.FindProperty("_normalColor").colorValue = Cyan;
            so.FindProperty("_selectedColor").colorValue = Orange;
            so.ApplyModifiedPropertiesWithoutUndo();
            popupRoot.gameObject.SetActive(false);
            return view;
        }

        private static void BuildToast(Transform root, out CanvasGroup group, out TMP_Text text)
        {
            Image toast = Img("Toast", root, Art["Toast"], Color.white, true);
            toast.rectTransform.anchorMin = toast.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            toast.rectTransform.anchoredPosition = new Vector2(0f, NavHeight + CardHeight + 70f);
            toast.rectTransform.sizeDelta = new Vector2(620f, 104f);
            group = toast.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            text = Text("Text", toast.transform, "", 40f, Color.white, _buttonMaterial, TextAlignmentOptions.Center);
            Stretch(text.rectTransform, 20f, 0f, 20f, 0f);
            toast.gameObject.SetActive(false);
        }

        // ================================================================== prefabs

        private static GameObject BuildStatRowPrefab()
        {
            RectTransform row = Rect("ProfileStatRow", null);
            row.sizeDelta = new Vector2(700f, 104f);
            var element = row.gameObject.AddComponent<LayoutElement>();
            element.preferredHeight = 104f;
            element.flexibleWidth = 1f;

            Image icon = Img("Icon", row, null, Color.white);
            icon.preserveAspect = true;
            icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            icon.rectTransform.anchoredPosition = new Vector2(44f, 0f);
            icon.rectTransform.sizeDelta = new Vector2(76f, 76f);
            TMP_Text label = Text("Label", row, "Label", 40f, Navy, null, TextAlignmentOptions.MidlineLeft);
            Stretch(label.rectTransform, 98f, 0f, 200f, 0f);
            label.enableAutoSizing = true;
            label.fontSizeMin = 28f;
            label.fontSizeMax = 40f;
            TMP_Text value = Text("Value", row, "0", 44f, ValueGreen, null, TextAlignmentOptions.MidlineRight);
            value.rectTransform.anchorMin = new Vector2(1f, 0f);
            value.rectTransform.anchorMax = new Vector2(1f, 1f);
            value.rectTransform.pivot = new Vector2(1f, 0.5f);
            value.rectTransform.sizeDelta = new Vector2(196f, 0f);
            value.rectTransform.anchoredPosition = new Vector2(-10f, 0f);
            Image separator = Img("Separator", row, Art["White"], new Color(1f, 1f, 1f, 0.6f));
            separator.rectTransform.anchorMin = new Vector2(0f, 0f);
            separator.rectTransform.anchorMax = new Vector2(1f, 0f);
            separator.rectTransform.pivot = new Vector2(0.5f, 0f);
            separator.rectTransform.offsetMin = new Vector2(8f, 0f);
            separator.rectTransform.offsetMax = new Vector2(-8f, 4f);

            var view = row.gameObject.AddComponent<ProfileStatRowView>();
            view.Wire(icon, label, value, separator.gameObject);
            return SavePrefab(row.gameObject, "ProfileStatRow");
        }

        private static GameObject BuildToggleRowPrefab()
        {
            RectTransform row = Rect("SettingsToggleRow", null);
            row.sizeDelta = new Vector2(900f, 150f);
            Image bg = row.gameObject.AddComponent<Image>();
            bg.sprite = Art["Row"];
            bg.type = Image.Type.Sliced;
            var element = row.gameObject.AddComponent<LayoutElement>();
            element.preferredHeight = 150f;
            element.flexibleWidth = 1f;
            Button button = MakeButton(row.gameObject, bg);

            Image icon = Img("Icon", row, null, Color.white);
            icon.preserveAspect = true;
            icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            icon.rectTransform.anchoredPosition = new Vector2(84f, 0f);
            icon.rectTransform.sizeDelta = new Vector2(114f, 114f);
            TMP_Text title = Text("Title", row, "TITLE", 56f, Color.white, _buttonMaterial, TextAlignmentOptions.MidlineLeft);
            Stretch(title.rectTransform, 170f, 0f, 230f, 0f);

            Image track = Img("Track", row, Art["Track"], Color.white);
            track.rectTransform.anchorMin = track.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            track.rectTransform.pivot = new Vector2(1f, 0.5f);
            track.rectTransform.anchoredPosition = new Vector2(-34f, 0f);
            track.rectTransform.sizeDelta = new Vector2(180f, 88f);
            Image knob = Img("Knob", track.rectTransform, Art["Knob"], Color.white);
            Center(knob.rectTransform, new Vector2(46f, 0f), new Vector2(78f, 78f));

            var view = row.gameObject.AddComponent<SettingsToggleRow>();
            view.Wire(button, icon, title, track, knob.rectTransform);
            return SavePrefab(row.gameObject, "SettingsToggleRow");
        }

        private static GameObject BuildLargeButtonPrefab()
        {
            RectTransform root = Rect("SettingsLargeButton", null);
            root.sizeDelta = new Vector2(680f, 128f);
            Image bg = root.gameObject.AddComponent<Image>();
            bg.sprite = Art["CyanButton"];
            bg.type = Image.Type.Sliced;
            var element = root.gameObject.AddComponent<LayoutElement>();
            element.preferredWidth = 680f;
            element.preferredHeight = 128f;
            var group = root.gameObject.AddComponent<CanvasGroup>();
            Button button = MakeButton(root.gameObject, bg);
            TMP_Text label = Text("Label", root, "Button", 54f, Color.white, _buttonMaterial, TextAlignmentOptions.Center);
            Stretch(label.rectTransform, 20f, 4f, 20f, 0f);

            Image badge = Img("Badge", root, Art["Badge"], Hex("#E8302A"));
            badge.rectTransform.anchorMin = badge.rectTransform.anchorMax = new Vector2(1f, 1f);
            badge.rectTransform.anchoredPosition = new Vector2(-14f, -14f);
            badge.rectTransform.sizeDelta = new Vector2(62f, 62f);
            TMP_Text mark = Text("Mark", badge.transform, "!", 46f, Color.white, _buttonMaterial, TextAlignmentOptions.Center);
            Stretch(mark.rectTransform);
            badge.gameObject.SetActive(false);

            var view = root.gameObject.AddComponent<SettingsLargeButton>();
            view.Wire(button, label, badge.gameObject, group);
            return SavePrefab(root.gameObject, "SettingsLargeButton");
        }

        private static GameObject SavePrefab(GameObject go, string name)
        {
            string path = PrefabFolder + "/" + name + ".prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab;
        }

        private static void RecordOverrides(GameObject instance)
        {
            foreach (Component component in instance.GetComponentsInChildren<Component>(true))
            {
                if (component != null)
                {
                    PrefabUtility.RecordPrefabInstancePropertyModifications(component);
                }
            }

            foreach (Transform t in instance.GetComponentsInChildren<Transform>(true))
            {
                PrefabUtility.RecordPrefabInstancePropertyModifications(t.gameObject);
            }
        }

        // ================================================================== config / fonts

        private static ProfileSettingsConfig EnsureConfig()
        {
            var config = AssetDatabase.LoadAssetAtPath<ProfileSettingsConfig>(ConfigPath);
            if (config != null)
            {
                return config;
            }

            EditorFolderUtility.EnsureFolder(Path.GetDirectoryName(ConfigPath).Replace('\\', '/'));
            config = ScriptableObject.CreateInstance<ProfileSettingsConfig>();
            AssetDatabase.CreateAsset(config, ConfigPath);
            AssetDatabase.SaveAssets();
            return config;
        }

        private static void LoadFonts()
        {
            _font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            _titleMaterial = AssetDatabase.LoadAssetAtPath<Material>(FontMaterials + "Fredoka_Title.mat");
            _buttonMaterial = AssetDatabase.LoadAssetAtPath<Material>(FontMaterials + "Fredoka_Button.mat");
        }

        // ================================================================== UI helpers

        private static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            if (parent != null)
            {
                go.transform.SetParent(parent, false);
            }

            if (_uiLayer >= 0)
            {
                go.layer = _uiLayer;
            }

            return (RectTransform)go.transform;
        }

        private static Image Img(string name, Transform parent, Sprite sprite, Color color, bool sliced = false, bool raycast = false)
        {
            RectTransform rect = Rect(name, parent);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            image.raycastTarget = raycast;
            return image;
        }

        private static TMP_Text Text(string name, Transform parent, string text, float size, Color color, Material material, TextAlignmentOptions alignment)
        {
            RectTransform rect = Rect(name, parent);
            var tmp = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (_font != null)
            {
                tmp.font = _font;
            }

            if (material != null)
            {
                tmp.fontSharedMaterial = material;
            }

            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            tmp.raycastTarget = false;
            tmp.isOrthographic = true;
            return tmp;
        }

        /// <summary>Button with real states (pressed / disabled tint) plus the project's press-scale (1 -> 0.95 -> 1).</summary>
        private static Button MakeButton(GameObject go, Graphic target)
        {
            Button button = go.GetComponent<Button>() ?? go.AddComponent<Button>();
            button.targetGraphic = target;
            button.transition = Selectable.Transition.ColorTint;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = Color.white;
            colors.selectedColor = Color.white;
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            colors.disabledColor = new Color(0.7f, 0.7f, 0.7f, 0.6f);
            colors.fadeDuration = 0.06f;
            button.colors = colors;
            if (target != null)
            {
                target.raycastTarget = true;
            }

            if (go.GetComponent<UiPressScale>() == null)
            {
                go.AddComponent<UiPressScale>();
            }

            return button;
        }

        private static void Sized(GameObject go, float width, float height)
        {
            var element = go.GetComponent<LayoutElement>() ?? go.AddComponent<LayoutElement>();
            element.preferredWidth = width;
            element.preferredHeight = height;
        }

        private static void Stretch(RectTransform rect, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }

        private static void Center(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static void TopCenter(RectTransform rect, float y, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, y);
            rect.sizeDelta = size;
        }

        private static void TopStretch(RectTransform rect, float y, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(0f, 0f);
            rect.offsetMax = new Vector2(0f, 0f);
            rect.sizeDelta = new Vector2(0f, height);
            rect.anchoredPosition = new Vector2(0f, y);
        }

        private static void Bottom(RectTransform rect, float height, float y)
        {
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.sizeDelta = new Vector2(0f, height);
            rect.anchoredPosition = new Vector2(0f, y);
        }

        private static void Top(RectTransform rect, float height, float y)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = new Vector2(0f, height);
            rect.anchoredPosition = new Vector2(0f, y);
        }

        private static Sprite Load(string relative)
        {
            string path = GameSprites + relative;
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite != null)
            {
                return sprite;
            }

            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (asset is Sprite s)
                {
                    return s;
                }
            }

            Debug.LogWarning("[ProfileScreen] Missing sprite " + path);
            return null;
        }

        private static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out Color color);
            return color;
        }

        // ================================================================== generated art

        private static void PaintArt()
        {
            EditorFolderUtility.EnsureFolder(ArtFolder);
            Art.Clear();
            Art["White"] = Save("T_Prof_White", Solid(8, 8, Color.white), 8, 8, Vector4.zero);
            Art["Card"] = Save("T_Prof_Card", RoundRect(160, 160, 40f, Hex("#C9EEFF"), Hex("#93D3F6"), 9f, Hex("#12357A"), 0f, default, true), 160, 160, Border(52));
            Art["Panel"] = Save("T_Prof_Panel", RoundRect(160, 160, 42f, Hex("#2272D8"), Hex("#1A4FB4"), 9f, Hex("#0D2C6C"), 0f, default, true), 160, 160, Border(54));
            Art["NamePill"] = Save("T_Prof_NamePill", RoundRect(128, 104, 30f, Hex("#7090BA"), Hex("#56779F"), 5f, Hex("#2C4466"), 0f, default, true), 128, 104, Border(36));
            Art["IdPill"] = Save("T_Prof_IdPill", RoundRect(128, 72, 26f, Hex("#E6F7FF"), Hex("#C8E9FB"), 4f, Hex("#3A8BD0"), 0f, default, false), 128, 72, Border(31));
            Art["Row"] = Save("T_Prof_Row", RoundRect(128, 128, 30f, Hex("#1B4796"), Hex("#143882"), 4f, Hex("#2F6FD2"), 0f, default, false), 128, 128, Border(36));
            Art["CyanButton"] = Save("T_Prof_ButtonCyan", RoundRect(160, 128, 32f, Hex("#4BE0FF"), Hex("#1B9FE6"), 7f, Hex("#0B3F7A"), 0f, default, true), 160, 128, Border(42));
            Art["NavyButton"] = Save("T_Prof_ButtonNavy", RoundRect(128, 100, 22f, Hex("#20407F"), Hex("#162E62"), 5f, Hex("#0A1C44"), 0f, default, false), 128, 100, Border(30));
            Art["WhiteButton"] = Save("T_Prof_ButtonWhite", RoundRect(160, 128, 32f, Color.white, Hex("#C9D6E6"), 7f, Hex("#2A3550"), 0f, default, true), 160, 128, Border(42));
            Art["TileBlue"] = Save("T_Prof_TileBlue", RoundRect(160, 160, 34f, Hex("#4C9AF5"), Hex("#2560D2"), 8f, Hex("#0F2F6E"), 0f, default, true), 160, 160, Border(46));
            Art["TileOrange"] = Save("T_Prof_TileOrange", RoundRect(160, 160, 34f, Hex("#FFD04A"), Hex("#F58A1E"), 8f, Hex("#7A3A0A"), 0f, default, true), 160, 160, Border(46));
            Art["AvatarFrame"] = Save("T_Prof_AvatarFrame", RoundRect(200, 200, 46f, Hex("#7FD0FF"), Hex("#2F78D8"), 12f, Hex("#EEF5FF"), 5f, Hex("#163C78"), false), 200, 200, Border(66));
            Art["EnergyTrack"] = Save("T_Prof_EnergyTrack", RoundRect(128, 82, 34f, Hex("#0E1F45"), Hex("#0A1636"), 5f, Hex("#050C1E"), 0f, default, false), 128, 82, Border(40));
            Art["EnergyFill"] = Save("T_Prof_EnergyFill", RoundRect(128, 62, 26f, Hex("#FFE85A"), Hex("#F5A623"), 0f, default, 0f, default, true), 128, 62, Vector4.zero);
            Art["Track"] = Save("T_Prof_Track", RoundRect(180, 88, 44f, Color.white, Hex("#E2E8EF"), 5f, Hex("#3A4660"), 0f, default, false), 180, 88, Vector4.zero);
            Art["Knob"] = Save("T_Prof_Knob", Disc(96, 44f, Color.white, Hex("#7E8CA6"), 4f), 96, 96, Vector4.zero);
            Art["Badge"] = Save("T_Prof_Badge", Disc(96, 44f, Color.white, Hex("#5A0A08"), 5f), 96, 96, Vector4.zero);
            Art["Toast"] = Save("T_Prof_Toast", RoundRect(128, 104, 34f, new Color(0.05f, 0.11f, 0.24f, 0.94f), new Color(0.04f, 0.08f, 0.2f, 0.94f), 4f, Hex("#3CCBFF"), 0f, default, false), 128, 104, Border(40));
            Art["HeaderBar"] = Save("T_Prof_HeaderBar", Gradient(8, 128, Hex("#2A7FDA"), Hex("#3CC6F4")), 8, 128, Vector4.zero);
            Art["NavBar"] = Save("T_Prof_NavBar", Gradient(8, 128, Hex("#1547A6"), Hex("#2A80E0")), 8, 128, Vector4.zero);
            Art["Vignette"] = Save("T_Prof_Vignette", Vignette(256), 256, 256, Vector4.zero);
            Art["PadGlow"] = Save("T_Prof_PadGlow", Glow(256, 96), 256, 96, Vector4.zero);
            Art["Ring"] = Save("T_Prof_Ring", RingTexture(256), 256, 256, Vector4.zero);
            Art["Mote"] = Save("T_Prof_Mote", Glow(32, 32), 32, 32, Vector4.zero);
            Art["IconBack"] = Save("T_Prof_IconBack", Icon(256, BackArrow), 256, 256, Vector4.zero);
            Art["IconGear"] = Save("T_Prof_IconGear", Icon(256, Gear), 256, 256, Vector4.zero);
            Art["IconCopy"] = Save("T_Prof_IconCopy", CopyIcon(128), 128, 128, Vector4.zero);

            Color32[] bg = FromSource(GameSprites + "MainMenu/BG/mainmenubg.png", 640, 1384, new UnityEngine.Rect(0.07f, 0.035f, 0.86f, 0.93f), out bool bgOk);
            Art["Bg"] = Save("T_Prof_Background", bgOk ? bg : Gradient(8, 128, Hex("#4936E8"), Hex("#1BB5E8")), bgOk ? 640 : 8, bgOk ? 1384 : 128, Vector4.zero);
            Color32[] hangar = FromSource(GameSprites + "MainMenu/BG/behindbg.png", 720, 960, new UnityEngine.Rect(0f, 0f, 1f, 1f), out bool hangarOk);
            if (hangarOk)
            {
                SoftenHangar(hangar, 720, 960);
            }

            Art["Hangar"] = Save("T_Prof_Hangar", hangarOk ? hangar : Gradient(8, 128, Hex("#0B2A5C"), Hex("#1A6FC0")), hangarOk ? 720 : 8, hangarOk ? 960 : 128, Vector4.zero);
        }

        private static Vector4 Border(int px) => new Vector4(px, px, px, px);

        private static Sprite Save(string name, Color32[] pixels, int width, int height, Vector4 border)
        {
            string path = ArtFolder + "/" + name + ".png";
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.SetPixels32(pixels);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spriteBorder = border;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android",
                overridden = true,
                maxTextureSize = Mathf.Max(32, Mathf.NextPowerOfTwo(Mathf.Max(width, height))),
                format = width * height > 200000 ? TextureImporterFormat.ASTC_6x6 : TextureImporterFormat.ASTC_4x4,
            });
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Color32[] Solid(int w, int h, Color c)
        {
            var px = new Color32[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = c;
            return px;
        }

        private static Color32[] Gradient(int w, int h, Color bottom, Color top)
        {
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                Color c = Color.Lerp(bottom, top, y / (float)(h - 1));
                for (int x = 0; x < w; x++) px[y * w + x] = c;
            }

            return px;
        }

        private static float RoundBox(float px, float py, float hx, float hy, float r)
        {
            float qx = Mathf.Abs(px) - (hx - r), qy = Mathf.Abs(py) - (hy - r);
            float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        /// <summary>Rounded rectangle: vertical gradient fill, a border band, an optional outer band, an optional
        /// glossy top highlight - all anti-aliased. Negative distance = inside.</summary>
        private static Color32[] RoundRect(int w, int h, float radius, Color top, Color bottom, float border, Color borderColor,
            float outer, Color outerColor, bool gloss)
        {
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float d = RoundBox(x + 0.5f - w * 0.5f, y + 0.5f - h * 0.5f, w * 0.5f - 0.5f, h * 0.5f - 0.5f, radius);
                    float alpha = Mathf.Clamp01(0.5f - d) * Mathf.Max(top.a, bottom.a);
                    float v = y / (float)(h - 1);
                    Color c = Color.Lerp(bottom, top, v);
                    if (gloss)
                    {
                        float band = Mathf.Clamp01((v - 0.55f) / 0.45f);
                        c = Color.Lerp(c, Color.white, band * 0.18f);
                    }

                    if (border > 0f)
                    {
                        c = Color.Lerp(c, borderColor, Mathf.Clamp01(d + outer + border + 0.5f));
                    }

                    if (outer > 0f)
                    {
                        c = Color.Lerp(c, outerColor, Mathf.Clamp01(d + outer + 0.5f));
                    }

                    c.a = alpha;
                    px[y * w + x] = c;
                }
            }

            return px;
        }

        private static Color32[] Disc(int size, float radius, Color fill, Color borderColor, float border)
        {
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = new Vector2(x + 0.5f - size * 0.5f, y + 0.5f - size * 0.5f).magnitude - radius;
                    Color c = Color.Lerp(fill, borderColor, Mathf.Clamp01(d + border + 0.5f));
                    c.a = Mathf.Clamp01(0.5f - d);
                    px[y * size + x] = c;
                }
            }

            return px;
        }

        private static Color32[] Glow(int w, int h)
        {
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w * 2f - 1f, v = (y + 0.5f) / h * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float a = Mathf.Pow(Mathf.Clamp01(1f - r), 2f);
                    px[y * w + x] = new Color(1f, 1f, 1f, a);
                }
            }

            return px;
        }

        private static Color32[] RingTexture(int size)
        {
            var px = new Color32[size * size];
            float radius = size * 0.44f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f - size * 0.5f, y + 0.5f - size * 0.5f);
                    float d = Mathf.Abs(p.magnitude - radius);
                    float core = Mathf.Clamp01(3.5f - d);
                    float halo = Mathf.Exp(-d * d / 60f) * 0.45f;
                    // a few brighter arcs so the turning is visible
                    float angle = Mathf.Atan2(p.y, p.x);
                    float arcs = Mathf.Clamp01(Mathf.Cos(angle * 3f) * 2f) * 0.35f;
                    px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(core * (0.65f + arcs) + halo));
                }
            }

            return px;
        }

        private static Color32[] Vignette(int size)
        {
            var px = new Color32[size * size];
            Color dark = Hex("#06112B");
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size - 0.5f, v = (y + 0.5f) / size - 0.5f;
                    float r = Mathf.Sqrt(u * u * 1.4f + v * v) * 2f;
                    float a = Mathf.SmoothStep(0f, 1f, (r - 0.55f) / 0.6f) * 0.55f;
                    float topShade = Mathf.SmoothStep(0f, 1f, (v - 0.32f) / 0.18f) * 0.3f; // under the header
                    dark.a = Mathf.Clamp01(a + topShade);
                    px[y * size + x] = dark;
                }
            }

            return px;
        }

        private delegate float Shape(float x, float y);

        /// <summary>White glyph with a dark navy outline and a soft drop shadow, from a signed-distance shape.</summary>
        private static Color32[] Icon(int size, Shape shape)
        {
            var px = new Color32[size * size];
            Color outline = Hex("#0B2A5E");
            const float outlineWidth = 12f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float sx = x + 0.5f - size * 0.5f, sy = y + 0.5f - size * 0.5f;
                    float d = shape(sx, sy);
                    float shadow = shape(sx, sy + 8f);
                    Color c = Color.Lerp(Color.white, outline, Mathf.Clamp01(d + outlineWidth + 0.5f));
                    float alpha = Mathf.Clamp01(0.5f - d);
                    float shadowAlpha = Mathf.Clamp01(0.5f - shadow) * 0.35f * (1f - alpha);
                    if (alpha <= 0f && shadowAlpha > 0f)
                    {
                        px[y * size + x] = new Color(0f, 0.05f, 0.15f, shadowAlpha);
                        continue;
                    }

                    c.a = Mathf.Max(alpha, shadowAlpha);
                    px[y * size + x] = c;
                }
            }

            return px;
        }

        private static float BackArrow(float x, float y)
        {
            float shaft = RoundBox(x - 26f, y, 62f, 24f, 12f);
            float head = Triangle(x, y, new Vector2(-96f, 0f), new Vector2(-14f, 74f), new Vector2(-14f, -74f)) - 6f;
            return Mathf.Min(shaft, head);
        }

        private static float Gear(float x, float y)
        {
            float r = Mathf.Sqrt(x * x + y * y);
            float angle = Mathf.Atan2(y, x);
            float teeth = Mathf.Clamp01((Mathf.Cos(angle * 8f) - 0.15f) * 3f);
            float outer = r - (78f + 22f * teeth);
            float hole = 34f - r;
            return Mathf.Max(outer, hole);
        }

        private static float Triangle(float px, float py, Vector2 a, Vector2 b, Vector2 c)
        {
            // Signed distance to a triangle (Inigo Quilez).
            Vector2 p = new Vector2(px, py);
            Vector2 e0 = b - a, e1 = c - b, e2 = a - c;
            Vector2 v0 = p - a, v1 = p - b, v2 = p - c;
            Vector2 pq0 = v0 - e0 * Mathf.Clamp01(Vector2.Dot(v0, e0) / Vector2.Dot(e0, e0));
            Vector2 pq1 = v1 - e1 * Mathf.Clamp01(Vector2.Dot(v1, e1) / Vector2.Dot(e1, e1));
            Vector2 pq2 = v2 - e2 * Mathf.Clamp01(Vector2.Dot(v2, e2) / Vector2.Dot(e2, e2));
            float s = Mathf.Sign(e0.x * e2.y - e0.y * e2.x);
            Vector2 d0 = new Vector2(Vector2.Dot(pq0, pq0), s * (v0.x * e0.y - v0.y * e0.x));
            Vector2 d1 = new Vector2(Vector2.Dot(pq1, pq1), s * (v1.x * e1.y - v1.y * e1.x));
            Vector2 d2 = new Vector2(Vector2.Dot(pq2, pq2), s * (v2.x * e2.y - v2.y * e2.x));
            Vector2 d = Vector2.Min(Vector2.Min(d0, d1), d2);
            return -Mathf.Sqrt(d.x) * Mathf.Sign(d.y);
        }

        private static Color32[] CopyIcon(int size)
        {
            var px = new Color32[size * size];
            Color stroke = IdBlue;
            Color fill = Hex("#E6F7FF");
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float sx = x + 0.5f - size * 0.5f, sy = y + 0.5f - size * 0.5f;
                    float back = RoundBox(sx - 12f, sy - 12f, 34f, 34f, 9f);
                    float front = RoundBox(sx + 12f, sy + 12f, 34f, 34f, 9f);
                    Color c = new Color(0f, 0f, 0f, 0f);
                    float backRing = Mathf.Abs(back) - 5f;
                    if (backRing < 0.5f) c = new Color(stroke.r, stroke.g, stroke.b, Mathf.Clamp01(0.5f - backRing));
                    if (front < 0.5f)
                    {
                        Color f = Color.Lerp(fill, stroke, Mathf.Clamp01(front + 10f + 0.5f));
                        f.a = Mathf.Clamp01(0.5f - front);
                        c = Color.Lerp(c, f, f.a);
                        c.a = Mathf.Max(c.a, f.a);
                    }

                    px[y * size + x] = c;
                }
            }

            return px;
        }

        /// <summary>Reads a project PNG straight from disk (works whatever its import settings) and resamples the
        /// <paramref name="crop"/> region (0..1, origin bottom-left) to w x h.</summary>
        private static Color32[] FromSource(string assetPath, int w, int h, UnityEngine.Rect crop, out bool ok)
        {
            ok = false;
            if (!File.Exists(assetPath))
            {
                Debug.LogWarning("[ProfileScreen] Missing " + assetPath);
                return null;
            }

            var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!source.LoadImage(File.ReadAllBytes(assetPath)))
            {
                Object.DestroyImmediate(source);
                return null;
            }

            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float u = crop.x + crop.width * (x + 0.5f) / w;
                    float v = crop.y + crop.height * (y + 0.5f) / h;
                    px[y * w + x] = source.GetPixelBilinear(u, v);
                }
            }

            Object.DestroyImmediate(source);
            ok = true;
            return px;
        }

        /// <summary>Background, not subject: a light blur, a little darker and cooler, darker edges, and the floor
        /// fading out so the page colour shows through under the card.</summary>
        private static void SoftenHangar(Color32[] px, int w, int h)
        {
            BoxBlur(px, w, h, 2);
            BoxBlur(px, w, h, 2);
            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1);
                for (int x = 0; x < w; x++)
                {
                    Color c = px[y * w + x];
                    float grey = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
                    c = Color.Lerp(c, new Color(grey, grey, grey), 0.15f);
                    c = new Color(c.r * 0.8f, c.g * 0.84f, c.b * 0.92f + 0.03f);
                    float u = x / (float)(w - 1) - 0.5f;
                    c *= 1f - Mathf.SmoothStep(0f, 1f, (Mathf.Abs(u) - 0.3f) / 0.2f) * 0.25f;
                    c.a = Mathf.SmoothStep(0f, 1f, (v - 0.02f) / 0.2f); // floor fades out
                    px[y * w + x] = c;
                }
            }
        }

        private static void BoxBlur(Color32[] px, int w, int h, int r)
        {
            var tmp = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    Color sum = Color.clear;
                    int n = 0;
                    for (int k = -r; k <= r; k++)
                    {
                        int xx = Mathf.Clamp(x + k, 0, w - 1);
                        sum += px[y * w + xx];
                        n++;
                    }

                    tmp[y * w + x] = sum / n;
                }
            }

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    Color sum = Color.clear;
                    int n = 0;
                    for (int k = -r; k <= r; k++)
                    {
                        int yy = Mathf.Clamp(y + k, 0, h - 1);
                        sum += tmp[yy * w + x];
                        n++;
                    }

                    px[y * w + x] = sum / n;
                }
            }
        }
    }
}
