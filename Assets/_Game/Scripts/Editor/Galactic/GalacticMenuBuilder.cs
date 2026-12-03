using System.Collections.Generic;
using AlienDefense.Meta;
using AlienDefense.UI;
using AlienDefense.UI.Kit;
using AlienDefense.UI.Leaderboard;
using AlienDefense.UI.MainMenu;
using AlienDefense.UI.Missions;
using AlienDefense.UI.Rewards;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static AlienDefense.EditorTools.Galactic.GalacticBuild;
using static AlienDefense.EditorTools.MenuUi.MenuUiFactory;

namespace AlienDefense.EditorTools.Galactic
{
    /// <summary>Builds the Galactic V2 screens ("Alien Galactic Command Center") into the MainMenu scene: GALACTIC
    /// MISSIONS terminal (objectives ring + reward track, mission cards, campaign chapters, honors grid, details and
    /// celebration popups), GALACTIC RANKINGS (personal / global pages, profile with nickname + visibility, level
    /// history), the banner, rail buttons and the DAILY ALIEN DIRECTIVE banner; wires both presenters. Idempotent.
    /// Run after menus 1, 1b, 2, 2b.</summary>
    public static partial class GalacticMenuBuilder
    {
        private const string ScenePath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        private const string TickArt = "Assets/_Game/Art/Sprite/MainMenu/Reward/tick-icon.png";
        private const string LockArt = "Assets/_Game/Art/Sprite/MainMenu/Level/LockIcon.png";
        private const string CoinIcon = "Assets/_Game/Art/Sprite/MainMenu/Avatar/coinicon.png";
        private const string GemIcon = "Assets/_Game/Art/Sprite/MainMenu/Avatar/diamondicon.png";
        private const string AvatarArt = "Assets/_Game/Art/Sprite/MainMenu/Avatar/Avatar.png";
        private const string AvatarFrame = "Assets/_Game/Art/UI/Profile/T_Prof_AvatarFrame.png";
        private const string LeaderboardButtonName = "LeaderboardButton";
        private const int ToastSortingOrder = 460;

        /// <summary>Indexed by MissionIcon.</summary>
        private static readonly string[] IconNames =
        {
            "Ic_Zombie", "Ic_Energy", "Ic_TowerBuild", "Ic_TowerUpgrade", "Ic_Victory", "Ic_Boss", "Ic_Perfect",
            "Ic_Specialist", "Ic_Research", "Ic_Base", "Ic_Equipment", "Ic_Campaign", "Gal_Trophy", "Ic_Perfect",
        };

        internal static readonly string[] EmblemGroups =
        {
            "a_first_victory", "zombie_exterminator", "master_builder", "perfect_commander", "boss_destroyer",
            "galactic_collector", "ufo_engineer", "alien_scientist", "base_commander", "a_atlantis_conqueror",
        };

        internal static readonly string[] EmblemNames =
        {
            "Emb_FirstVictory", "Emb_ZombieExterminator", "Emb_MasterBuilder", "Emb_PerfectCommander", "Emb_BossDestroyer",
            "Emb_GalacticCollector", "Emb_UfoEngineer", "Emb_AlienScientist", "Emb_BaseCommander", "Emb_AtlantisConqueror",
        };

        [MenuItem("AlienDefense/Galactic/3. Build Missions + Rankings Screens V2 (MainMenu)")]
        public static void BuildMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Debug.Log(Build(true));
        }

        public static string Build(bool save)
        {
            if (EditorSceneManager.GetActiveScene().path != ScenePath) EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var menuPresenter = Object.FindFirstObjectByType<MainMenuPresenter>(FindObjectsInactive.Include);
            var levelSelection = Object.FindFirstObjectByType<MainMenuLevelSelectionPresenter>(FindObjectsInactive.Include);
            GameObject canvasGo = GameObject.Find("Canvas");
            if (menuPresenter == null || canvasGo == null) return "[GalacticMenu] MainMenuPresenter / Canvas not found";
            if (Gal("Gal2_Window") == null || Gal("Gal_Trophy") == null) return "[GalacticMenu] run menus 2 and 2b (paint sprites) first";

            Transform canvas = canvasGo.transform;
            MenuModalQueue queue = canvas.GetComponent<MenuModalQueue>();
            if (queue == null) queue = canvas.gameObject.AddComponent<MenuModalQueue>();
            foreach (var old in Object.FindObjectsByType<MissionsPanelView>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Object.DestroyImmediate(old.gameObject);
            foreach (var old in Object.FindObjectsByType<LeaderboardPanelView>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Object.DestroyImmediate(old.gameObject);
            foreach (var old in Object.FindObjectsByType<MissionToastView>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Object.DestroyImmediate(old.gameObject);

            MetaItemCatalog items = levelSelection != null
                ? new SerializedObject(levelSelection).FindProperty("_metaItemCatalog").objectReferenceValue as MetaItemCatalog
                : null;
            ChestRewardPopupView rewardPopup = Object.FindFirstObjectByType<ChestRewardPopupView>(FindObjectsInactive.Include);

            MissionsPanelView missionsView = BuildMissionsPanel(canvas, queue);
            GalacticMissionsPremium.Apply(missionsView); // premium cartoon kit pass (2026-12-02), same as menu 3g
            MissionToastView toast = BuildToast(canvas);
            LeaderboardPanelView rankingsView = BuildRankingsPanel(canvas, queue);

            Sprite[] emblems = new Sprite[EmblemNames.Length];
            for (int i = 0; i < emblems.Length; i++) emblems[i] = Gal(EmblemNames[i]);

            // ---- missions presenter
            MissionsPresenter missions = menuPresenter.GetComponent<MissionsPresenter>();
            if (missions == null) missions = menuPresenter.gameObject.AddComponent<MissionsPresenter>();
            W(missions, ("_view", missionsView), ("_toast", toast), ("_rewardPopup", rewardPopup), ("_itemCatalog", items),
                ("_coinsIcon", Art(CoinIcon)), ("_gemsIcon", Art(GemIcon)), ("_chapterBadge", Gal("Ic_Campaign")));
            var icons = new Object[IconNames.Length];
            for (int i = 0; i < icons.Length; i++) icons[i] = Gal(IconNames[i]);
            WArray(missions, "_icons", icons);
            WArray(missions, "_emblems", emblems);
            WArray(missions, "_tierFrames", Gal("Gal2_Frame_Locked"), Gal("Gal2_Frame_Bronze"), Gal("Gal2_Frame_Silver"), Gal("Gal2_Frame_Gold"), Gal("Gal2_Frame_Legendary"));
            var mso = new SerializedObject(missions);
            SerializedProperty groups = mso.FindProperty("_emblemGroups");
            groups.arraySize = EmblemGroups.Length;
            for (int i = 0; i < EmblemGroups.Length; i++) groups.GetArrayElementAtIndex(i).stringValue = EmblemGroups[i];
            CopyTheme(rewardPopup, mso.FindProperty("_claimTheme"), "_clearTheme", "Mission Complete!", false, null, null);
            CopyTheme(rewardPopup, mso.FindProperty("_milestoneTheme"), "_perfectTheme", "Energy Capsule opened!", true, Gal("Gal2_Capsule"), Gal("Gal2_Capsule_Open"));
            mso.ApplyModifiedPropertiesWithoutUndo();

            // ---- rankings presenter
            LeaderboardPresenter rankings = menuPresenter.GetComponent<LeaderboardPresenter>();
            if (rankings == null) rankings = menuPresenter.gameObject.AddComponent<LeaderboardPresenter>();
            W(rankings, ("_view", rankingsView), ("_perfectBadge", Gal("Ic_Perfect")), ("_bossBadge", Gal("Ic_Boss")));
            WArray(rankings, "_avatars", Art(AvatarArt));
            WArray(rankings, "_emblems", emblems);
            var lso = new SerializedObject(rankings);
            SerializedProperty names = lso.FindProperty("_levelNames");
            string[] levelNames = { "First Contact", "Farm Guardian", "Tropical Defender", "City Protector", "Atlantis Guardian" };
            names.arraySize = levelNames.Length;
            for (int i = 0; i < levelNames.Length; i++) names.GetArrayElementAtIndex(i).stringValue = levelNames[i];
            SerializedProperty lgroups = lso.FindProperty("_emblemGroups");
            lgroups.arraySize = EmblemGroups.Length;
            for (int i = 0; i < EmblemGroups.Length; i++) lgroups.GetArrayElementAtIndex(i).stringValue = EmblemGroups[i];
            lso.ApplyModifiedPropertiesWithoutUndo();

            SetSerialized(menuPresenter, "_missionsPresenter", missions);
            SetSerialized(menuPresenter, "_leaderboardPresenter", rankings);
            string rails = BuildRailButtons(menuPresenter);
            string banner = RestyleQuestBanner(menuPresenter);

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            if (save) EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            return "[GalacticMenu V2] missions terminal + rankings + toast built, presenters wired; " + rails + "; " + banner +
                   (rewardPopup == null ? " (WARNING: no ChestRewardPopupView)" : string.Empty) + (items == null ? " (WARNING: no MetaItemCatalog)" : string.Empty);
        }

        private static void CopyTheme(ChestRewardPopupView popup, SerializedProperty target, string sourceField, string subtitle, bool starBurst, Sprite closed, Sprite open)
        {
            if (popup != null)
            {
                SerializedProperty source = new SerializedObject(popup).FindProperty(sourceField);
                if (source != null)
                {
                    foreach (string f in new[] { "Header" }) target.FindPropertyRelative(f).objectReferenceValue = source.FindPropertyRelative(f).objectReferenceValue;
                    foreach (string f in new[] { "Glow", "Rays", "Ring", "Sparkle" }) target.FindPropertyRelative(f).colorValue = source.FindPropertyRelative(f).colorValue;
                    target.FindPropertyRelative("Flash").floatValue = source.FindPropertyRelative("Flash").floatValue;
                    target.FindPropertyRelative("Sparkles").intValue = source.FindPropertyRelative("Sparkles").intValue;
                    target.FindPropertyRelative("RaySpin").floatValue = source.FindPropertyRelative("RaySpin").floatValue;
                }
            }

            target.FindPropertyRelative("Subtitle").stringValue = subtitle;
            target.FindPropertyRelative("Title").stringValue = "GALACTIC REWARDS ACQUIRED!";
            target.FindPropertyRelative("StarBurst").boolValue = starBurst;
            target.FindPropertyRelative("ChestClosed").objectReferenceValue = closed;
            target.FindPropertyRelative("ChestOpen").objectReferenceValue = open;
        }

        // ================================================================== shared chrome

        /// <summary>Popup shell restyled as a command-center terminal: glass window inside a safe-area frame, hologram
        /// header plate with an icon, close button kept inside the window corner.</summary>
        private static Popup Terminal(Transform canvas, MenuModalQueue queue, string name, string title, string titleKey, Vector2 size, Sprite icon, out RectTransform iconRt)
        {
            Popup p = BuildPopup(canvas, name, title, size, "Kit_Panel", "Kit_Header_Blue", queue, -10f);
            SafeFrame(p.Root, p.Window);
            p.Window.GetComponent<Image>().sprite = Gal("Gal2_Window");
            RectTransform header = (RectTransform)p.Title.transform.parent;
            header.GetComponent<Image>().sprite = Gal("Gal2_HeaderPlate");
            Place(header, new Vector2(0.5f, 1f), new Vector2(40f, -18f), new Vector2(700f, 120f));
            p.Title.fontSizeMax = 52f;
            p.Title.color = MainText;
            Stretch(p.Title.rectTransform, 60f, 22f, 30f, 14f);
            Loc(p.Title, titleKey);
            Place((RectTransform)p.Close.transform, new Vector2(1f, 1f), new Vector2(-62f, -64f), new Vector2(100f, 100f));
            Image glow = Glow(p.Window, "HeaderIconGlow", "Kit_Glow", Vector2.zero, 210f, false);
            Place(glow.rectTransform, new Vector2(0.5f, 1f), new Vector2(-330f, -80f), new Vector2(210f, 210f));
            Image ic = Image(p.Window, "HeaderIcon", icon, null, false);
            Place(ic.rectTransform, new Vector2(0.5f, 1f), new Vector2(-330f, -80f), new Vector2(140f, 140f));
            iconRt = ic.rectTransform;
            Image scan = Image(p.Window, "Scanlines", Gal("Gal2_Scan"), new Color(0.5f, 0.9f, 1f, 0.35f), false);
            scan.type = UnityEngine.UI.Image.Type.Tiled;
            Stretch(scan.rectTransform, 14f, 14f, 14f, 14f);
            scan.transform.SetSiblingIndex(0);
            return p;
        }

        private static NotificationBadgeView Badge(Transform parent, Vector2 pos)
        {
            Image dot = Image(parent, "Badge", Kit("Kit_Badge"), null, false);
            Center(dot.rectTransform, pos, new Vector2(46f, 46f));
            TextMeshProUGUI count = Text(dot.transform, "Count", "1", 26f, White, TextAlignmentOptions.Center, "Fredoka_SmallLabel");
            Stretch(count.rectTransform, 4f, 4f, 4f, 4f);
            var badge = dot.gameObject.AddComponent<NotificationBadgeView>();
            W(badge, ("_root", dot.gameObject), ("_countText", count));
            dot.gameObject.SetActive(false);
            return badge;
        }

        private static ScrollRect Scroller(RectTransform parent, string name, out RectTransform viewport, out RectTransform listContent, out RectTransform gridContent, out Image well)
        {
            well = Image(parent, name, Kit("Kit_PanelInsetDark"), new Color(1f, 1f, 1f, 0.75f));
            viewport = Stretch(Node(well.transform, "Viewport"), 10f, 12f, 10f, 12f);
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0f);
            listContent = ContentNode(viewport, "List");
            var layout = listContent.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = layout.childControlHeight = false;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            layout.spacing = 16f;
            layout.padding = new RectOffset(0, 0, 12, 28);
            listContent.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            gridContent = ContentNode(viewport, "Grid");
            var grid = gridContent.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(286f, 372f);
            grid.spacing = new Vector2(18f, 22f);
            grid.childAlignment = TextAnchor.UpperCenter;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 3;
            grid.padding = new RectOffset(0, 0, 14, 28);
            gridContent.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            gridContent.gameObject.SetActive(false);
            var scroll = well.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = listContent;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 40f;
            scroll.decelerationRate = 0.12f;
            return scroll;
        }

        private static RectTransform ContentNode(RectTransform viewport, string name)
        {
            RectTransform content = Node(viewport, name);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(0f, 400f);
            return content;
        }

        // ================================================================== MISSIONS TERMINAL

        private static MissionsPanelView BuildMissionsPanel(Transform canvas, MenuModalQueue queue)
        {
            Popup p = Terminal(canvas, queue, "GalacticMissionsPanel", "GALACTIC MISSIONS", "missions.title", new Vector2(1000f, 1880f), Gal("Ic_MissionHolo"), out RectTransform headerIcon);
            RectTransform w = p.Window;

            TextMeshProUGUI countdown = TopLabel(w, "Countdown", "Resets in 0h 00m", 28f, Holo, TextAlignmentOptions.Left, new Vector2(-210f, -168f), new Vector2(500f, 42f), "Fredoka_Subtitle");
            TextMeshProUGUI summary = TopLabel(w, "Summary", "Completed 0/8", 28f, MainText, TextAlignmentOptions.Right, new Vector2(210f, -168f), new Vector2(500f, 42f), "Fredoka_Subtitle");

            // Phase 4: 5 tabs (EVENT = MissionCategory.Event); widths shrunk so the row still fits the 1080 canvas.
            string[] tabLabels = { "DAILY", "WEEKLY", "CAMPAIGN", "HONORS", "EVENT" };
            string[] tabKeys = { "missions.tab.daily", "missions.tab.weekly", "missions.tab.campaign", "missions.tab.honors", "missions.tab.event" };
            var tabs = new MissionsPanelView.Tab[5];
            for (int i = 0; i < 5; i++)
            {
                Button b = Button(w, "Tab_" + tabLabels[i], "Kit_Tab_Idle", tabLabels[i], 26f, new Vector2(182f, 96f), out TextMeshProUGUI label);
                b.GetComponent<Image>().sprite = Gal("Gal2_Tab_Idle");
                Place((RectTransform)b.transform, new Vector2(0.5f, 1f), new Vector2(-372f + i * 186f, -246f), new Vector2(182f, 96f));
                label.fontSizeMin = 18f;
                Stretch(label.rectTransform, 14f, 16f, 14f, 10f);
                Loc(label, tabKeys[i]);
                tabs[i] = new MissionsPanelView.Tab { Button = b, Background = b.GetComponent<Image>(), Label = label, Badge = Badge(b.transform, new Vector2(100f, 38f)) };
            }

            TextMeshProUGUI tag = TopLabel(w, "BalanceTag", "Proposed balance", 20f, Gold, TextAlignmentOptions.Right, new Vector2(330f, -306f), new Vector2(280f, 28f), "Fredoka_SmallLabel");

            MissionObjectivesHeaderView objectives = BuildObjectives(w);
            BuildHonorsHeader(w, out GameObject honors, out TextMeshProUGUI honorsTitle, out RectTransform honorsFill, out TextMeshProUGUI honorsValue);
            BuildChapterBar(w, out GameObject chapterBar, out TextMeshProUGUI chapterText, out Button jump);

            ScrollRect scroll = Scroller(w, "ListWell", out _, out RectTransform list, out RectTransform grid, out Image well);
            Stretch(well.rectTransform, 26f, 30f, 26f, 690f);
            MissionCardView card = BuildMissionCard(list);
            ChapterHeaderView chapter = BuildChapterHeader(list);
            AchievementBadgeView badge = BuildBadgeTile(grid);
            TextMeshProUGUI empty = Label(well.transform, "Empty", "No missions here yet.", 32f, SubText, TextAlignmentOptions.Center, Vector2.zero, new Vector2(800f, 120f), "Fredoka_Subtitle");
            empty.gameObject.SetActive(false);

            AchievementDetailsPopupView details = BuildDetailsPopup(p.Root);
            CelebrationPopupView celebration = BuildCelebration(p.Root);

            var view = p.Root.gameObject.AddComponent<MissionsPanelView>();
            var so = new SerializedObject(view);
            SerializedProperty tabArr = so.FindProperty("_tabs");
            tabArr.arraySize = 5;
            for (int i = 0; i < 5; i++)
            {
                SerializedProperty t = tabArr.GetArrayElementAtIndex(i);
                t.FindPropertyRelative("Button").objectReferenceValue = tabs[i].Button;
                t.FindPropertyRelative("Background").objectReferenceValue = tabs[i].Background;
                t.FindPropertyRelative("Label").objectReferenceValue = tabs[i].Label;
                t.FindPropertyRelative("Badge").objectReferenceValue = tabs[i].Badge;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            W(view, ("_modal", p.Modal), ("_closeButton", p.Close), ("_tabActive", Gal("Gal2_Tab_Active")), ("_tabIdle", Gal("Gal2_Tab_Idle")),
                ("_headerIcon", headerIcon), ("_countdownText", countdown), ("_summaryText", summary), ("_balanceTag", tag),
                ("_objectives", objectives), ("_honorsHeader", honors), ("_honorsTitle", honorsTitle), ("_honorsFill", honorsFill), ("_honorsValue", honorsValue),
                ("_chapterHeader", chapterBar), ("_chapterHeaderText", chapterText), ("_jumpToCurrentButton", jump),
                ("_scroll", scroll), ("_listArea", well.rectTransform), ("_listContent", list), ("_gridContent", grid),
                ("_cardTemplate", card), ("_chapterTemplate", chapter), ("_badgeTemplate", badge), ("_emptyText", empty),
                ("_details", details), ("_celebration", celebration));
            WFloat(view, "_listTopDaily", 690f);
            WFloat(view, "_listTopAchievements", 470f);
            WFloat(view, "_listTopCampaign", 412f);
            card.gameObject.SetActive(false);
            chapter.gameObject.SetActive(false);
            badge.gameObject.SetActive(false);
            return view;
        }

        private static MissionObjectivesHeaderView BuildObjectives(RectTransform w)
        {
            Image panel = Image(w, "Objectives", Gal("Gal2_Plate"));
            Place(panel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -502f), new Vector2(948f, 330f));
            Image accent = Image(panel.transform, "Accent", Kit("Kit_Dot"), Holo, false);
            accent.preserveAspect = false;
            Place(accent.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(860f, 4f));

            // energy ring
            Image orbit = Image(panel.transform, "Orbit", Gal("Gal2_RingTrack"), new Color(0.3f, 0.86f, 1f, 0.45f), false);
            Center(orbit.rectTransform, new Vector2(-336f, 34f), new Vector2(236f, 236f));
            Image track = Image(panel.transform, "RingTrack", Gal("Gal2_RingTrack"), null, false);
            Center(track.rectTransform, new Vector2(-336f, 34f), new Vector2(200f, 200f));
            Image ring = Image(panel.transform, "Ring", Gal("Gal2_Ring"), Holo, false);
            Center(ring.rectTransform, new Vector2(-336f, 34f), new Vector2(200f, 200f));
            ring.type = UnityEngine.UI.Image.Type.Filled;
            ring.fillMethod = UnityEngine.UI.Image.FillMethod.Radial360;
            ring.fillOrigin = (int)UnityEngine.UI.Image.Origin360.Top;
            ring.fillClockwise = true;
            ring.fillAmount = 0f;
            TextMeshProUGUI value = Label(panel.transform, "RingValue", "0/8", 50f, MainText, TextAlignmentOptions.Center, new Vector2(-336f, 46f), new Vector2(160f, 64f), "Fredoka_Title");
            TextMeshProUGUI caption = Label(panel.transform, "RingCaption", "DONE", 22f, SubText, TextAlignmentOptions.Center, new Vector2(-336f, 4f), new Vector2(150f, 30f), "Fredoka_SmallLabel");

            // Title stops where CLAIM ALL starts (x 215): shrinks to 22 pt, then ellipsizes (VI text is longer).
            TextMeshProUGUI title = Label(panel.transform, "Title", "TODAY'S GALACTIC OBJECTIVES", 32f, Green2, TextAlignmentOptions.Left, new Vector2(-4f, 124f), new Vector2(412f, 44f), "Fredoka_Title");
            FitSingleLine(title, 22f);
            TextMeshProUGUI claims = Label(panel.transform, "Claims", "0 rewards ready", 26f, MainText, TextAlignmentOptions.Left, new Vector2(70f, 78f), new Vector2(560f, 36f), "Fredoka_SmallLabel");
            TextMeshProUGUI next = Label(panel.transform, "Next", "Next capsule: 40 pts", 24f, SubText, TextAlignmentOptions.Left, new Vector2(70f, 40f), new Vector2(560f, 34f), "Fredoka_SmallLabel");
            Button claimAll = Button(panel.transform, "ClaimAll", "Kit_Button_Gold", "CLAIM ALL", 28f, new Vector2(230f, 74f), out TextMeshProUGUI claimAllLabel);
            Center((RectTransform)claimAll.transform, new Vector2(330f, 124f), new Vector2(230f, 74f));

            MilestoneBarView bar = BuildRewardTrack(panel.transform);
            var view = panel.gameObject.AddComponent<MissionObjectivesHeaderView>();
            W(view, ("_title", title), ("_ringFill", ring), ("_ringValue", value), ("_ringCaption", caption), ("_ringOrbit", orbit.rectTransform),
                ("_claimsLine", claims), ("_nextLine", next), ("_claimAllButton", claimAll), ("_claimAllLabel", claimAllLabel), ("_track", bar), ("_accent", accent));
            return view;
        }

        private static MilestoneBarView BuildRewardTrack(Transform panel)
        {
            RectTransform root = Center(Node(panel, "RewardTrack"), new Vector2(70f, -78f), new Vector2(600f, 160f));
            TextMeshProUGUI points = Label(root, "Points", "0 / 160 pts", 24f, Gold, TextAlignmentOptions.Right, new Vector2(170f, 68f), new Vector2(260f, 32f), "Fredoka_HUD");
            Label(root, "TrackTitle", "GALACTIC REWARD TRACK", 20f, Holo, TextAlignmentOptions.Left, new Vector2(-170f, 68f), new Vector2(300f, 30f), "Fredoka_SmallLabel", "missions.track");
            RectTransform fill = Bar(root, "Pipeline", new Vector2(0f, -36f), new Vector2(580f, 26f), Gold, out _);
            Transform track = fill.parent;
            Image glint = Image(track, "Glint", Gal("Gal2_Glint"), new Color(1f, 1f, 1f, 0.9f), false);
            glint.rectTransform.anchorMin = glint.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            glint.rectTransform.sizeDelta = new Vector2(70f, 26f);
            var nodes = new MilestoneBarView.Node[4];
            for (int i = 0; i < 4; i++)
            {
                RectTransform node = Node(track, "Capsule_" + i);
                node.anchorMin = node.anchorMax = new Vector2(0.25f * (i + 1), 0.5f);
                node.pivot = new Vector2(0.5f, 0.5f);
                node.anchoredPosition = new Vector2(0f, 46f);
                node.sizeDelta = new Vector2(84f, 84f);
                Image g = Glow(node, "Glow", "Kit_GlowGold", Vector2.zero, 150f, false);
                Image capsule = Image(node, "Capsule", Gal("Gal2_Capsule"), null, false, true);
                Center(capsule.rectTransform, Vector2.zero, new Vector2(80f, 80f));
                var button = capsule.gameObject.AddComponent<Button>();
                button.targetGraphic = capsule;
                capsule.gameObject.AddComponent<AlienDefense.UI.Kit.UiPressScale>();
                Image check = Image(node, "Check", Art(TickArt), null, false);
                Center(check.rectTransform, new Vector2(28f, -24f), new Vector2(36f, 36f));
                TextMeshProUGUI label = Label(node, "Points", "40", 20f, White, TextAlignmentOptions.Center, new Vector2(0f, -72f), new Vector2(80f, 26f), "Fredoka_SmallLabel");
                nodes[i] = new MilestoneBarView.Node { Root = node, Button = button, Chest = capsule, Glow = g, Check = check.gameObject, PointsLabel = label };
            }

            var view = root.gameObject.AddComponent<MilestoneBarView>();
            W(view, ("_fill", fill), ("_glint", glint.rectTransform), ("_pointsText", points), ("_chestClosed", Gal("Gal2_Capsule")), ("_chestOpen", Gal("Gal2_Capsule_Open")));
            var so = new SerializedObject(view);
            SerializedProperty arr = so.FindProperty("_nodes");
            arr.arraySize = 4;
            for (int i = 0; i < 4; i++)
            {
                SerializedProperty n = arr.GetArrayElementAtIndex(i);
                n.FindPropertyRelative("Root").objectReferenceValue = nodes[i].Root;
                n.FindPropertyRelative("Button").objectReferenceValue = nodes[i].Button;
                n.FindPropertyRelative("Chest").objectReferenceValue = nodes[i].Chest;
                n.FindPropertyRelative("Glow").objectReferenceValue = nodes[i].Glow;
                n.FindPropertyRelative("Check").objectReferenceValue = nodes[i].Check;
                n.FindPropertyRelative("PointsLabel").objectReferenceValue = nodes[i].PointsLabel;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            return view;
        }

        private static void BuildHonorsHeader(RectTransform w, out GameObject root, out TextMeshProUGUI title, out RectTransform fill, out TextMeshProUGUI value)
        {
            Image panel = Image(w, "HonorsHeader", Gal("Gal2_Plate"));
            Place(panel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -390f), new Vector2(948f, 120f));
            Image trophy = Image(panel.transform, "Trophy", Gal("Gal_Trophy"), null, false);
            Center(trophy.rectTransform, new Vector2(-400f, 0f), new Vector2(92f, 92f));
            title = Label(panel.transform, "Title", "GALACTIC HONORS", 34f, Gold, TextAlignmentOptions.Left, new Vector2(-60f, 24f), new Vector2(580f, 46f), "Fredoka_Title");
            fill = Bar(panel.transform, "Collection", new Vector2(-60f, -26f), new Vector2(580f, 28f), Gold, out _);
            value = Label(panel.transform, "Value", "0 / 37", 32f, MainText, TextAlignmentOptions.Right, new Vector2(350f, 0f), new Vector2(170f, 50f), "Fredoka_Title");
            root = panel.gameObject;
            root.SetActive(false);
        }

        private static void BuildChapterBar(RectTransform w, out GameObject root, out TextMeshProUGUI text, out Button jump)
        {
            RectTransform bar = Node(w, "ChapterBar");
            Place(bar, new Vector2(0.5f, 1f), new Vector2(0f, -364f), new Vector2(948f, 64f));
            text = Label(bar, "Text", "CAMPAIGN CHAPTERS", 28f, Green2, TextAlignmentOptions.Left, new Vector2(-150f, 0f), new Vector2(640f, 44f), "Fredoka_HUD");
            jump = SmallButton(bar, "JumpToCurrent", "Kit_Button_Blue", "CURRENT", 24f, new Vector2(370f, 0f), new Vector2(200f, 62f), "missions.chapter.jump");
            root = bar.gameObject;
            root.SetActive(false);
        }

        private static MissionCardView BuildMissionCard(RectTransform content)
        {
            RectTransform root = Node(content, "CardTemplate");
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 1f);
            root.pivot = new Vector2(0.5f, 1f);
            root.sizeDelta = new Vector2(920f, 236f);
            RectTransform body = Stretch(Node(root, "Body"));
            var group = body.gameObject.AddComponent<CanvasGroup>();
            Image bg = Image(body, "Background", Gal("Gal2_Card_Active"), null, true, true);
            Stretch(bg.rectTransform);
            var detailsButton = bg.gameObject.AddComponent<Button>();
            detailsButton.transition = Selectable.Transition.None;
            Image glow = Image(body, "ReadyGlow", Kit("Kit_GlowGold"), new Color(1f, 0.85f, 0.3f, 0.5f), false);
            glow.preserveAspect = false;
            Center(glow.rectTransform, new Vector2(318f, -40f), new Vector2(340f, 210f));
            Image strip = Image(body, "CategoryStrip", Kit("Kit_Dot"), Holo, false);
            strip.preserveAspect = false;
            Center(strip.rectTransform, new Vector2(-440f, 0f), new Vector2(10f, 176f));
            Image accent = Image(body, "Accent", Kit("Kit_Dot"), Holo, false);
            accent.preserveAspect = false;
            Place(accent.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(820f, 3f));

            Image frame = Image(body, "IconFrame", Gal("Gal2_Plate"));
            Center(frame.rectTransform, new Vector2(-350f, 10f), new Vector2(148f, 148f));
            Image icon = Image(frame.transform, "Icon", null, null, false);
            Center(icon.rectTransform, Vector2.zero, new Vector2(118f, 118f));
            Image lockIcon = Image(frame.transform, "Lock", Art(LockArt), null, false);
            Center(lockIcon.rectTransform, Vector2.zero, new Vector2(74f, 74f));
            Image claimed = Image(frame.transform, "ClaimedMark", Art(TickArt), null, false);
            Center(claimed.rectTransform, new Vector2(50f, -50f), new Vector2(62f, 62f));
            TextMeshProUGUI tier = Label(body, "Tier", "BRONZE", 22f, Gold, TextAlignmentOptions.Center, new Vector2(-350f, -88f), new Vector2(180f, 30f), "Fredoka_SmallLabel");

            TextMeshProUGUI category = Label(body, "Category", "DAILY", 20f, Holo, TextAlignmentOptions.Left, new Vector2(-40f, 88f), new Vector2(460f, 26f), "Fredoka_SmallLabel");
            TextMeshProUGUI title = Label(body, "Title", "Zombie Hunter", 40f, MainText, TextAlignmentOptions.Left, new Vector2(-40f, 52f), new Vector2(470f, 50f), "Fredoka_Title");
            TextMeshProUGUI desc = Label(body, "Description", "Defeat 150 zombies", 27f, SubText, TextAlignmentOptions.Left, new Vector2(-40f, 8f), new Vector2(470f, 42f), "Fredoka_SmallLabel");
            RectTransform fill = Bar(body, "ProgressTrack", new Vector2(-40f, -52f), new Vector2(470f, 46f), Holo, out Image fillImage);
            Transform track = fill.parent;
            Image glint = Image(track, "Glint", Gal("Gal2_Glint"), new Color(1f, 1f, 1f, 0.8f), false);
            glint.rectTransform.anchorMin = glint.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            glint.rectTransform.sizeDelta = new Vector2(90f, 40f);
            Image burst = Image(track, "Burst", Kit("Kit_Flash"), new Color(1f, 0.95f, 0.6f, 0f), false);
            burst.rectTransform.anchorMin = burst.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            burst.rectTransform.sizeDelta = new Vector2(170f, 170f);
            burst.gameObject.SetActive(false);
            TextMeshProUGUI progress = Text(track, "Value", "32/50", 25f, White, TextAlignmentOptions.Center, "Fredoka_HUD");
            Stretch(progress.rectTransform, 6f, 2f, 6f, 2f);

            RectTransform rewards = Center(Node(body, "Rewards"), new Vector2(318f, 46f), new Vector2(270f, 106f));
            var h = rewards.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = h.childControlHeight = false;
            h.childForceExpandWidth = h.childForceExpandHeight = false;
            h.spacing = 6f;
            var slots = new MissionCardView.RewardSlot[3];
            for (int r = 0; r < 3; r++)
            {
                RectTransform slot = Node(rewards, "Reward_" + r);
                slot.sizeDelta = new Vector2(86f, 106f);
                Image back = Image(slot, "Back", Gal("Gal2_Plate"));
                Center(back.rectTransform, new Vector2(0f, 12f), new Vector2(84f, 78f));
                Image ri = Image(slot, "Icon", null, null, false);
                Center(ri.rectTransform, new Vector2(0f, 12f), new Vector2(66f, 66f));
                TextMeshProUGUI amount = Label(slot, "Amount", "x300", 24f, White, TextAlignmentOptions.Center, new Vector2(0f, -38f), new Vector2(90f, 30f), "Fredoka_HUD");
                slots[r] = new MissionCardView.RewardSlot { Root = slot.gameObject, Icon = ri, Amount = amount };
            }

            Button claim = Button(body, "ClaimButton", "Kit_Button_Gold", "CLAIM", 34f, new Vector2(224f, 82f), out TextMeshProUGUI claimLabel);
            Center((RectTransform)claim.transform, new Vector2(318f, -56f), new Vector2(224f, 82f));
            Image sparkle = Image(body, "Sparkle", Kit("Kit_Sparkle"), new Color(1f, 0.95f, 0.6f, 0.95f), false);
            Center(sparkle.rectTransform, new Vector2(420f, -24f), new Vector2(46f, 46f));
            TextMeshProUGUI state = Label(body, "State", "IN PROGRESS", 24f, Holo, TextAlignmentOptions.Center, new Vector2(318f, -50f), new Vector2(250f, 36f), "Fredoka_HUD");
            TextMeshProUGUI req = Label(body, "Requirement", "Clear Level 1 to unlock", 20f, SubText, TextAlignmentOptions.Center, new Vector2(318f, -86f), new Vector2(270f, 30f), "Fredoka_SmallLabel");

            var card = root.gameObject.AddComponent<MissionCardView>();
            var so = new SerializedObject(card);
            SerializedProperty arr = so.FindProperty("_rewards");
            arr.arraySize = 3;
            for (int r = 0; r < 3; r++)
            {
                SerializedProperty s = arr.GetArrayElementAtIndex(r);
                s.FindPropertyRelative("Root").objectReferenceValue = slots[r].Root;
                s.FindPropertyRelative("Icon").objectReferenceValue = slots[r].Icon;
                s.FindPropertyRelative("Amount").objectReferenceValue = slots[r].Amount;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            W(card, ("_body", body), ("_background", bg), ("_accent", accent), ("_categoryStrip", strip), ("_categoryText", category),
                ("_iconFrame", frame), ("_icon", icon), ("_tierText", tier), ("_title", title), ("_description", desc), ("_progressFill", fill),
                ("_progressFillImage", fillImage), ("_glint", glint.rectTransform), ("_burst", burst), ("_progressText", progress),
                ("_claimButton", claim), ("_claimLabel", claimLabel), ("_claimedMark", claimed.gameObject), ("_stateText", state),
                ("_lockIcon", lockIcon.gameObject), ("_requirementText", req), ("_glow", glow), ("_sparkle", sparkle.rectTransform), ("_group", group),
                ("_cardNormal", Gal("Gal2_Card_Active")), ("_cardReady", Gal("Gal2_Card_Ready")), ("_cardClaimed", Gal("Gal2_Card_Done")), ("_cardLocked", Gal("Gal2_Card_Locked")));
            return card;
        }

        private static ChapterHeaderView BuildChapterHeader(RectTransform content)
        {
            Image bg = Image(content, "ChapterTemplate", Gal("Gal2_Card_Active"), null, true, true);
            RectTransform row = bg.rectTransform;
            row.anchorMin = row.anchorMax = new Vector2(0.5f, 1f);
            row.pivot = new Vector2(0.5f, 1f);
            row.sizeDelta = new Vector2(920f, 176f);
            var button = bg.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            bg.gameObject.AddComponent<AlienDefense.UI.Kit.UiPressScale>();

            Image frame = Image(row, "ThumbFrame", Gal("Gal2_Plate"));
            Center(frame.rectTransform, new Vector2(-322f, 0f), new Vector2(236f, 148f));
            RectTransform mask = Stretch(Node(frame.transform, "Mask"), 8f, 8f, 8f, 8f);
            mask.gameObject.AddComponent<RectMask2D>();
            Image thumb = Image(mask, "Thumb", null, null, false);
            Stretch(thumb.rectTransform);
            thumb.preserveAspect = false;
            GameObject lockOverlay = Image(frame.transform, "Lock", Art(LockArt), null, false).gameObject;
            Center((RectTransform)lockOverlay.transform, Vector2.zero, new Vector2(70f, 70f));

            TextMeshProUGUI number = Label(row, "Number", "CHAPTER 01", 24f, Holo, TextAlignmentOptions.Left, new Vector2(-30f, 56f), new Vector2(340f, 32f), "Fredoka_SmallLabel");
            TextMeshProUGUI title = Label(row, "Title", "FIRST CONTACT", 38f, MainText, TextAlignmentOptions.Left, new Vector2(-30f, 16f), new Vector2(340f, 48f), "Fredoka_Title");
            TextMeshProUGUI theme = Label(row, "Theme", "Green Hills", 24f, SubText, TextAlignmentOptions.Left, new Vector2(-30f, -22f), new Vector2(340f, 32f), "Fredoka_SmallLabel");
            RectTransform fill = Bar(row, "Progress", new Vector2(-30f, -58f), new Vector2(340f, 24f), Green, out _);
            TextMeshProUGUI progress = Label(row, "ProgressText", "0/4 complete", 22f, Green2, TextAlignmentOptions.Left, new Vector2(250f, -58f), new Vector2(200f, 30f), "Fredoka_SmallLabel");

            Image readyBadge = Image(row, "Ready", Kit("Kit_Badge"), null, false);
            Center(readyBadge.rectTransform, new Vector2(300f, 52f), new Vector2(50f, 50f));
            TextMeshProUGUI readyCount = Text(readyBadge.transform, "Count", "1", 26f, White, TextAlignmentOptions.Center, "Fredoka_SmallLabel");
            Stretch(readyCount.rectTransform, 4f, 4f, 4f, 4f);
            Image stamp = Image(row, "Mastered", Kit("Kit_Ribbon"), Gold);
            Center(stamp.rectTransform, new Vector2(270f, 16f), new Vector2(210f, 50f));
            stamp.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 8f);
            Label(stamp.transform, "Text", "MASTERED", 24f, White, TextAlignmentOptions.Center, new Vector2(0f, 2f), new Vector2(190f, 40f), "Fredoka_Button", "missions.chapter.stamp");
            Image current = Image(row, "Current", Kit("Kit_Ribbon"), Green);
            Center(current.rectTransform, new Vector2(270f, 16f), new Vector2(190f, 46f));
            Label(current.transform, "Text", "CURRENT", 22f, White, TextAlignmentOptions.Center, new Vector2(0f, 2f), new Vector2(170f, 38f), "Fredoka_Button", "missions.chapter.current");
            RectTransform arrow = Center(Node(row, "Arrow"), new Vector2(400f, -10f), new Vector2(60f, 60f));
            Image chevron = Image(arrow, "Chevron", Gal("Ic_TowerUpgrade"), null, false);
            Stretch(chevron.rectTransform);
            chevron.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -90f);

            var view = bg.gameObject.AddComponent<ChapterHeaderView>();
            W(view, ("_button", button), ("_background", bg), ("_thumbnail", thumb), ("_number", number), ("_title", title), ("_theme", theme),
                ("_progressFill", fill), ("_progressText", progress), ("_readyBadge", readyBadge.gameObject), ("_readyCount", readyCount),
                ("_masteredStamp", stamp.gameObject), ("_lockOverlay", lockOverlay), ("_arrow", arrow), ("_currentTag", current.gameObject),
                ("_plateNormal", Gal("Gal2_Card_Active")), ("_plateMastered", Gal("Gal2_Card_Ready")));
            return view;
        }

        private static AchievementBadgeView BuildBadgeTile(RectTransform grid)
        {
            Image bg = Image(grid, "BadgeTemplate", Gal("Gal2_Card"), null, true, true);
            var button = bg.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            bg.gameObject.AddComponent<AlienDefense.UI.Kit.UiPressScale>();
            Image glow = Glow(bg.transform, "ReadyGlow", "Kit_GlowGold", new Vector2(0f, 64f), 300f, false);
            Image frame = Image(bg.transform, "Frame", Gal("Gal2_Frame_Bronze"), null, false);
            Center(frame.rectTransform, new Vector2(0f, 64f), new Vector2(230f, 230f));
            Image emblem = Image(bg.transform, "Emblem", Gal("Emb_FirstVictory"), null, false);
            Center(emblem.rectTransform, new Vector2(0f, 64f), new Vector2(124f, 124f));
            TextMeshProUGUI name = Label(bg.transform, "Name", "Zombie Exterminator", 28f, MainText, TextAlignmentOptions.Center, new Vector2(0f, -76f), new Vector2(262f, 38f), "Fredoka_HUD");
            TextMeshProUGUI tier = Label(bg.transform, "Tier", "SILVER", 22f, Gold, TextAlignmentOptions.Center, new Vector2(0f, -108f), new Vector2(240f, 28f), "Fredoka_SmallLabel");
            var pips = new Object[4];
            for (int i = 0; i < 4; i++)
            {
                Image pip = Image(bg.transform, "Pip_" + i, Kit("Kit_Dot"), Gold, false);
                Center(pip.rectTransform, new Vector2(-39f + i * 26f, -134f), new Vector2(18f, 18f));
                pips[i] = pip;
            }

            RectTransform fill = Bar(bg.transform, "Progress", new Vector2(0f, -162f), new Vector2(240f, 26f), Gold, out _);
            TextMeshProUGUI progress = Text(fill.parent, "Value", "0/500", 18f, White, TextAlignmentOptions.Center, "Fredoka_SmallLabel");
            Stretch(progress.rectTransform, 4f, 1f, 4f, 1f);
            Image ready = Image(bg.transform, "Ready", Kit("Kit_Badge"), null, false);
            Center(ready.rectTransform, new Vector2(110f, 158f), new Vector2(46f, 46f));
            Label(ready.transform, "Text", "!", 28f, White, TextAlignmentOptions.Center, Vector2.zero, new Vector2(40f, 40f), "Fredoka_Title");

            var view = bg.gameObject.AddComponent<AchievementBadgeView>();
            W(view, ("_button", button), ("_frame", frame), ("_emblem", emblem), ("_name", name), ("_tier", tier), ("_progressFill", fill),
                ("_progressText", progress), ("_readyGlow", glow), ("_readyBadge", ready.gameObject));
            WArray(view, "_pips", pips);
            return view;
        }

        private static AchievementDetailsPopupView BuildDetailsPopup(RectTransform root)
        {
            RectTransform overlay = Stretch(Node(root, "HonorDetails"));
            Image dim = Image(overlay, "Dim", Kit("Kit_Vignette"), new Color(0f, 0f, 0f, 0.8f), false, true);
            Stretch(dim.rectTransform);
            dim.preserveAspect = false;
            var backdrop = dim.gameObject.AddComponent<Button>();
            backdrop.transition = Selectable.Transition.None;
            Image window = Image(overlay, "Window", Gal("Gal2_Window"), null, true, true);
            Center(window.rectTransform, new Vector2(0f, -10f), new Vector2(920f, 1640f));
            Button close = CloseButton(window.transform, Vector2.zero);
            Place((RectTransform)close.transform, new Vector2(1f, 1f), new Vector2(-62f, -62f), new Vector2(96f, 96f));
            Image rays = Image(window.transform, "Rays", Kit("Kit_Rays"), new Color(1f, 0.85f, 0.35f, 0.35f), false);
            Center(rays.rectTransform, new Vector2(0f, 560f), new Vector2(560f, 560f));
            Image burst = Image(window.transform, "Burst", Kit("Kit_Flash"), new Color(1f, 0.9f, 0.5f, 0.45f), false);
            Center(burst.rectTransform, new Vector2(0f, 560f), new Vector2(420f, 420f));
            Image frame = Image(window.transform, "Frame", Gal("Gal2_Frame_Gold"), null, false);
            Center(frame.rectTransform, new Vector2(0f, 560f), new Vector2(320f, 320f));
            Image emblem = Image(window.transform, "Emblem", Gal("Emb_ZombieExterminator"), null, false);
            Center(emblem.rectTransform, new Vector2(0f, 560f), new Vector2(176f, 176f));
            TextMeshProUGUI name = Label(window.transform, "Name", "Zombie Exterminator", 48f, MainText, TextAlignmentOptions.Center, new Vector2(0f, 360f), new Vector2(800f, 60f), "Fredoka_Title");
            TextMeshProUGUI desc = Label(window.transform, "Description", "Defeat zombies", 28f, SubText, TextAlignmentOptions.Center, new Vector2(0f, 306f), new Vector2(800f, 40f), "Fredoka_Subtitle");
            TextMeshProUGUI tierLine = Label(window.transform, "TierLine", "CURRENT TIER: SILVER   NEXT: GOLD", 28f, Gold, TextAlignmentOptions.Center, new Vector2(0f, 250f), new Vector2(820f, 40f), "Fredoka_HUD");
            RectTransform fill = Bar(window.transform, "Progress", new Vector2(0f, 192f), new Vector2(740f, 40f), Gold, out _);
            TextMeshProUGUI progress = Text(fill.parent, "Value", "Progress: 2026 / 2500", 24f, White, TextAlignmentOptions.Center, "Fredoka_HUD");
            Stretch(progress.rectTransform, 6f, 2f, 6f, 2f);

            var rows = new AchievementDetailsPopupView.TierRow[4];
            for (int i = 0; i < 4; i++)
            {
                Image rbg = Image(window.transform, "Tier_" + i, Gal("Gal2_Card"));
                Center(rbg.rectTransform, new Vector2(0f, 70f - i * 160f), new Vector2(840f, 146f));
                Image rf = Image(rbg.transform, "Frame", Gal("Gal2_Frame_Bronze"), null, false);
                Center(rf.rectTransform, new Vector2(-340f, 0f), new Vector2(118f, 118f));
                TextMeshProUGUI rn = Label(rbg.transform, "Name", "BRONZE", 30f, MainText, TextAlignmentOptions.Left, new Vector2(-60f, 36f), new Vector2(400f, 40f), "Fredoka_Title");
                TextMeshProUGUI rt = Label(rbg.transform, "Target", "Target: 500", 24f, SubText, TextAlignmentOptions.Left, new Vector2(-60f, 0f), new Vector2(400f, 32f), "Fredoka_SmallLabel");
                TextMeshProUGUI rr = Label(rbg.transform, "Rewards", "500 Coins", 22f, Gold, TextAlignmentOptions.Left, new Vector2(-60f, -36f), new Vector2(400f, 30f), "Fredoka_SmallLabel");
                TextMeshProUGUI rs = Label(rbg.transform, "State", "CLAIMED", 24f, Green2, TextAlignmentOptions.Center, new Vector2(300f, 0f), new Vector2(220f, 36f), "Fredoka_HUD");
                Button rc = SmallButton(rbg.transform, "Claim", "Kit_Button_Gold", "CLAIM", 30f, new Vector2(300f, 0f), new Vector2(200f, 76f));
                rows[i] = new AchievementDetailsPopupView.TierRow { Root = rbg.gameObject, Frame = rf, Name = rn, Target = rt, Rewards = rr, State = rs, Claim = rc };
            }

            var view = overlay.gameObject.AddComponent<AchievementDetailsPopupView>();
            var so = new SerializedObject(view);
            SerializedProperty arr = so.FindProperty("_rows");
            arr.arraySize = 4;
            for (int i = 0; i < 4; i++)
            {
                SerializedProperty r = arr.GetArrayElementAtIndex(i);
                r.FindPropertyRelative("Root").objectReferenceValue = rows[i].Root;
                r.FindPropertyRelative("Frame").objectReferenceValue = rows[i].Frame;
                r.FindPropertyRelative("Name").objectReferenceValue = rows[i].Name;
                r.FindPropertyRelative("Target").objectReferenceValue = rows[i].Target;
                r.FindPropertyRelative("Rewards").objectReferenceValue = rows[i].Rewards;
                r.FindPropertyRelative("State").objectReferenceValue = rows[i].State;
                r.FindPropertyRelative("Claim").objectReferenceValue = rows[i].Claim;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            W(view, ("_window", window.rectTransform), ("_closeButton", close), ("_backdrop", backdrop), ("_frame", frame), ("_emblem", emblem),
                ("_rays", rays.rectTransform), ("_raysImage", rays), ("_burst", burst.rectTransform), ("_name", name), ("_description", desc),
                ("_tierLine", tierLine), ("_progressFill", fill), ("_progressText", progress));
            overlay.gameObject.SetActive(false);
            return view;
        }

        private static CelebrationPopupView BuildCelebration(RectTransform root)
        {
            RectTransform overlay = Stretch(Node(root, "Celebration"));
            Image dim = Image(overlay, "Dim", Kit("Kit_Vignette"), new Color(0f, 0f, 0f, 0.85f), false, true);
            Stretch(dim.rectTransform);
            dim.preserveAspect = false;
            var backdrop = dim.gameObject.AddComponent<Button>();
            backdrop.transition = Selectable.Transition.None;
            RectTransform window = Center(Node(overlay, "Window"), new Vector2(0f, 60f), new Vector2(900f, 1100f));
            Image rays = Image(window, "Rays", Kit("Kit_Rays"), new Color(1f, 0.85f, 0.35f, 0.45f), false);
            Center(rays.rectTransform, new Vector2(0f, 180f), new Vector2(760f, 760f));
            Image badge = Image(window, "Badge", Gal("Gal2_Frame_Gold"), null, false);
            Center(badge.rectTransform, new Vector2(0f, 180f), new Vector2(360f, 360f));
            Image emblem = Image(window, "Emblem", Gal("Ic_Campaign"), null, false);
            Center(emblem.rectTransform, new Vector2(0f, 180f), new Vector2(200f, 200f));
            var sparkles = new RectTransform[8];
            for (int i = 0; i < 8; i++)
            {
                Image sp = Image(window, "Sparkle_" + i, Kit("Kit_Sparkle"), new Color(1f, 0.92f, 0.55f, 0.9f), false);
                Center(sp.rectTransform, new Vector2(0f, 180f), new Vector2(44f, 44f));
                sparkles[i] = sp.rectTransform;
            }

            TextMeshProUGUI title = Label(window, "Title", "CHAPTER MASTERED!", 64f, Gold, TextAlignmentOptions.Center, new Vector2(0f, -70f), new Vector2(860f, 80f), "Fredoka_Title");
            TextMeshProUGUI summary = Label(window, "Summary", "Every mission complete.", 30f, MainText, TextAlignmentOptions.Center, new Vector2(0f, -150f), new Vector2(820f, 90f), "Fredoka_Subtitle");
            Button cont = SmallButton(window, "Continue", "Kit_Button_Green", "CONTINUE", 36f, new Vector2(0f, -290f), new Vector2(320f, 100f), "common.continue");

            var view = overlay.gameObject.AddComponent<CelebrationPopupView>();
            W(view, ("_window", window), ("_continueButton", cont), ("_backdrop", backdrop), ("_title", title), ("_summary", summary), ("_badge", badge),
                ("_emblem", emblem), ("_rays", rays.rectTransform));
            var so = new SerializedObject(view);
            SerializedProperty arr = so.FindProperty("_sparkles");
            arr.arraySize = sparkles.Length;
            for (int i = 0; i < sparkles.Length; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = sparkles[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            overlay.gameObject.SetActive(false);
            return view;
        }

        // ================================================================== banner + rails + toast

        private static MissionToastView BuildToast(Transform canvas)
        {
            RectTransform root = Stretch(Node(canvas, "MissionToast"));
            MakeOverlayCanvas(root.gameObject, ToastSortingOrder);
            RectTransform safe = Stretch(Node(root, "SafeFrame"));
            safe.gameObject.AddComponent<SafeAreaFitter>();
            Image panel = Image(safe, "Panel", Gal("Gal2_Card"), null, true, true);
            Place(panel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -300f), new Vector2(900f, 156f));
            var group = panel.gameObject.AddComponent<CanvasGroup>();
            var button = panel.gameObject.AddComponent<Button>();
            button.targetGraphic = panel;
            Image accent = Image(panel.transform, "Accent", Kit("Kit_Dot"), Green, false);
            accent.preserveAspect = false;
            Center(accent.rectTransform, new Vector2(-436f, 0f), new Vector2(10f, 110f));
            Image glow = Glow(panel.transform, "Glow", "Kit_Glow", new Vector2(-340f, 0f), 200f, true);
            glow.color = new Color(1f, 1f, 1f, 0.6f);
            Image icon = Image(panel.transform, "Icon", Gal("Ic_Specialist"), null, false);
            Center(icon.rectTransform, new Vector2(-340f, 0f), new Vector2(110f, 110f));
            TextMeshProUGUI headline = Label(panel.transform, "Headline", "MISSION COMPLETE!", 38f, Gold, TextAlignmentOptions.Left, new Vector2(80f, 28f), new Vector2(700f, 52f), "Fredoka_Title");
            TextMeshProUGUI title = Label(panel.transform, "Title", "Zombie Hunter - reward ready to claim", 27f, MainText, TextAlignmentOptions.Left, new Vector2(80f, -26f), new Vector2(700f, 44f), "Fredoka_SmallLabel");
            var toast = root.gameObject.AddComponent<MissionToastView>();
            W(toast, ("_panel", panel.rectTransform), ("_group", group), ("_headline", headline), ("_title", title), ("_icon", icon), ("_accent", accent), ("_button", button));
            root.gameObject.SetActive(false);
            return toast;
        }

        private static string BuildRailButtons(MainMenuPresenter menuPresenter)
        {
            var view = new SerializedObject(menuPresenter).FindProperty("_view").objectReferenceValue as MainMenuView;
            if (view == null) return "MainMenuView not found";
            var notes = new List<string>();
            if (view.LeftFeatureButtons.Length > 2 && view.LeftFeatureButtons[1] != null)
            {
                FeatureButtonView reference = view.LeftFeatureButtons[1];
                FeatureButtonView old = view.LeftFeatureButtons[2];
                Transform parent = reference.transform.parent;
                int sibling = old != null ? old.transform.GetSiblingIndex() : parent.childCount;
                if (old != null) Object.DestroyImmediate(old.gameObject);
                GameObject clone = Object.Instantiate(reference.gameObject, parent);
                clone.name = "MissionsButton";
                clone.SetActive(true);
                clone.transform.SetSiblingIndex(Mathf.Min(sibling, parent.childCount - 1));
                var refRt = (RectTransform)reference.transform;
                var first = (RectTransform)view.LeftFeatureButtons[0].transform;
                ((RectTransform)clone.transform).anchoredPosition = new Vector2(refRt.anchoredPosition.x, refRt.anchoredPosition.y + (refRt.anchoredPosition.y - first.anchoredPosition.y));
                var missions = clone.GetComponent<FeatureButtonView>();
                var viewSo = new SerializedObject(view);
                viewSo.FindProperty("_leftFeatureButtons").GetArrayElementAtIndex(2).objectReferenceValue = missions;
                viewSo.ApplyModifiedPropertiesWithoutUndo();
                SetRailVisual(missions, Gal("Ic_MissionHolo"), "Missions", "menu.rail.missions");
                notes.Add("left slot 3 = Missions");
            }

            FeatureButtonView deals = view.FreeRewardButton;
            if (deals != null)
            {
                Transform parent = deals.transform.parent;
                Transform oldLb = parent.Find(LeaderboardButtonName);
                if (oldLb != null) Object.DestroyImmediate(oldLb.gameObject);
                GameObject clone = Object.Instantiate(deals.gameObject, parent);
                clone.name = LeaderboardButtonName;
                var dealsRt = (RectTransform)deals.transform;
                var dailyRt = view.DailyButton != null ? (RectTransform)view.DailyButton.transform : null;
                float step = dailyRt != null ? dealsRt.anchoredPosition.y - dailyRt.anchoredPosition.y : -172f;
                ((RectTransform)clone.transform).anchoredPosition = new Vector2(dealsRt.anchoredPosition.x, dealsRt.anchoredPosition.y + step);
                var button = clone.GetComponent<FeatureButtonView>();
                SetRailVisual(button, Gal("Gal_Trophy"), "Ranks", "menu.rail.ranks");
                SetSerialized(menuPresenter, "_leaderboardButton", button);
                notes.Add("right slot 3 = Galactic Rankings");
            }

            return string.Join(", ", notes);
        }

        private static void SetRailVisual(FeatureButtonView button, Sprite icon, string label, string key)
        {
            if (button == null) return;
            Transform iconT = button.transform.Find("Icon");
            if (iconT != null && iconT.TryGetComponent(out Image img))
            {
                img.sprite = icon;
                img.preserveAspect = true;
            }

            Transform railLabel = button.transform.Find("RailLabel");
            if (railLabel != null && railLabel.TryGetComponent(out TextMeshProUGUI text))
            {
                text.text = label;
                LocalizedLabelOn(text, key);
            }

            // claimable badge pulses softly
            NotificationBadgeView badge = button.GetComponentInChildren<NotificationBadgeView>(true);
            if (badge != null && badge.GetComponent<UiPulse>() == null && badge.TryGetComponent(out Image badgeImage))
            {
                badge.gameObject.AddComponent<UiPulse>().Configure(badgeImage, 0.12f, 0.9f);
            }
        }

        private static void LocalizedLabelOn(TextMeshProUGUI text, string key)
        {
            var existing = text.GetComponent<AlienDefense.UI.Localization.LocalizedLabel>();
            if (existing == null) existing = text.gameObject.AddComponent<AlienDefense.UI.Localization.LocalizedLabel>();
            existing.Configure(key, text.text);
        }

        /// <summary>DAILY ALIEN DIRECTIVE: header label above the quest line, mission icon, and the green accent.</summary>
        private static string RestyleQuestBanner(MainMenuPresenter menuPresenter)
        {
            var view = new SerializedObject(menuPresenter).FindProperty("_view").objectReferenceValue as MainMenuView;
            QuestBannerView banner = view != null ? new SerializedObject(view).FindProperty("_questBanner").objectReferenceValue as QuestBannerView : null;
            if (banner == null) return "no quest banner";
            Transform old = banner.transform.Find("DirectiveHeader");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var bso = new SerializedObject(banner);
            var questText = bso.FindProperty("_questText").objectReferenceValue as TMP_Text;
            var icon = bso.FindProperty("_questIcon").objectReferenceValue as Image;
            TextMeshProUGUI header = Text(banner.transform, "DirectiveHeader", "DAILY ALIEN DIRECTIVE", 20f, Green2, TextAlignmentOptions.Left, "Fredoka_SmallLabel");
            var bannerRt = (RectTransform)banner.transform;
            header.rectTransform.anchorMin = header.rectTransform.anchorMax = new Vector2(0f, 1f);
            header.rectTransform.pivot = new Vector2(0f, 0f);
            float left = 80f;
            if (questText != null)
            {
                var qt = (RectTransform)questText.transform;
                left = Mathf.Max(70f, qt.anchoredPosition.x - qt.sizeDelta.x * 0.5f);
            }

            header.rectTransform.anchoredPosition = new Vector2(left, -2f);
            header.rectTransform.sizeDelta = new Vector2(420f, 28f);
            Loc(header, "menu.directive");
            if (icon != null) icon.sprite = Gal("Ic_Zombie");
            W(banner, ("_headerText", header));
            AlienDefense.EditorTools.MenuUi.QuestBannerPolish.Apply(banner); // squarer plate, larger text (user request 2026-11-27)
            return "quest banner = DAILY ALIEN DIRECTIVE (height " + bannerRt.rect.height.ToString("0") + ")";
        }
    }
}
