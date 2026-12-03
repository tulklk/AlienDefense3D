using System.Collections.Generic;
using AlienDefense.Core;
using AlienDefense.LiveOps;
using AlienDefense.UI;
using AlienDefense.UI.Kit;
using AlienDefense.UI.LiveOps;
using AlienDefense.UI.MainMenu;
using AlienDefense.UI.Missions;
using AlienDefense.UI.Social;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static AlienDefense.EditorTools.Galactic.GalacticBuild;
using static AlienDefense.EditorTools.MenuUi.MenuUiFactory;

namespace AlienDefense.EditorTools.LiveOps
{
    /// <summary>Phase 4 UI, built from the project's own kit / galactic sprites and map art (no emoji, no placeholder grey):
    /// MainMenu - EVENTS rail button (4th on the left rail), Event Center, event detail, onboarding overlay, Missions EVENT tab;
    /// prefabs (Prefabs/UI/LiveOps) instantiated into battles - mode HUD, mode result, battle hint - assigned to GameModeCatalog.
    /// Mode cards use each map's own MainMenu preview art. Idempotent. Run after LiveOps/1 and after Social/UI 2.</summary>
    public static partial class LiveOpsUiBuilder
    {
        private const string ScenePath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        private const string PrefabFolder = "Assets/_Game/Prefabs/UI/LiveOps";
        private const string RocketArt = "Assets/_Game/Art/Sprite/MainMenu/Event/rocket.png";
        private const string CoinArt = "Assets/_Game/Art/Sprite/MainMenu/Avatar/coinicon.png";
        private const string GemArt = "Assets/_Game/Art/Sprite/MainMenu/Avatar/diamondicon.png";
        private const string BoltArt = "Assets/_Game/Art/Sprite/MainMenu/Avatar/lightningicon.png";
        private const string CenterNode = "EventCenterPanel", DetailNode = "EventDetailPanel", OnboardNode = "OnboardingOverlay", RailNode = "EventsButton";
        private const int CenterOrder = 420, DetailOrder = 424, OnboardOrder = 470;
        private const float RailFirstY = -745.14f, RailStep = -150f;

        [MenuItem("AlienDefense/LiveOps/5. Build Event Center + Mode UI (MainMenu)")]
        public static void BuildMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Debug.Log(Build());
        }

        public static string Build()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<GameModeCatalog>(LiveOpsContentSetup.CatalogPath);
            if (catalog == null) return "[LiveOpsUi] no GameModeCatalog - run LiveOps/1 first";
            if (!AssetDatabase.IsValidFolder("Assets/_Game/Prefabs/UI")) AssetDatabase.CreateFolder("Assets/_Game/Prefabs", "UI");
            if (!AssetDatabase.IsValidFolder(PrefabFolder)) AssetDatabase.CreateFolder("Assets/_Game/Prefabs/UI", "LiveOps");

            string art = AssignModeArt(catalog);
            GameObject hud = SavePrefab(BuildHud(), "ModeBattleHud");
            GameObject result = SavePrefab(BuildResult(), "ModeResultPanel");
            GameObject hint = SavePrefab(BuildOverlay(null, "BattleHint", 200, false, true).gameObject, "BattleHint");
            LiveOpsContentSetup.Set(catalog, "_battleHudPrefab", hud);
            LiveOpsContentSetup.Set(catalog, "_resultPanelPrefab", result);
            LiveOpsContentSetup.Set(catalog, "_battleHintPrefab", hint);
            EditorUtility.SetDirty(catalog);

            if (EditorSceneManager.GetActiveScene().path != ScenePath) EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var menu = Object.FindFirstObjectByType<MainMenuPresenter>(FindObjectsInactive.Include);
            GameObject canvasGo = GameObject.Find("Canvas");
            if (menu == null || canvasGo == null) return "[LiveOpsUi] MainMenuPresenter / Canvas not found";
            Transform canvas = canvasGo.transform;
            foreach (string n in new[] { CenterNode, DetailNode, OnboardNode }) DestroyAll(canvas, n);

            EventCenterView center = BuildCenter(canvas);
            EventDetailView detail = BuildDetail(canvas);
            OnboardingOverlayView onboard = BuildOverlay(canvas, OnboardNode, OnboardOrder, true, false);
            FeatureButtonView rail = BuildRailButton(menu, out RectTransform leftBackground, out string railNote);
            string tabNote = AddMissionsEventTab(menu);

            var events = menu.GetComponent<EventCenterPresenter>() ?? menu.gameObject.AddComponent<EventCenterPresenter>();
            W(events, ("_view", center), ("_detail", detail), ("_railButton", rail), ("_railIcon", Art(RocketArt)), ("_leftRailBackground", leftBackground));
            var onboarding = menu.GetComponent<OnboardingPresenter>() ?? menu.gameObject.AddComponent<OnboardingPresenter>();
            var so = new SerializedObject(menu);
            W(onboarding, ("_overlay", onboard), ("_menu", so.FindProperty("_view").objectReferenceValue), ("_events", events),
                ("_social", so.FindProperty("_socialPresenter").objectReferenceValue), ("_missions", so.FindProperty("_missionsPresenter").objectReferenceValue));
            string phase5 = BuildPhase5(canvas, events, center.transform.Find("SafeFrame/Window"));
            SetSerialized(menu, "_eventCenterPresenter", events);
            SetSerialized(menu, "_onboardingPresenter", onboarding);

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            return "[LiveOpsUi] built Event Center, detail, onboarding overlay, prefabs (HUD / result / hint); " + art + "; " + railNote + "; " + tabNote + "; " + phase5 + "; " + Validate();
        }

        /// <summary>Every serialized reference of the Phase 4 views in the open scene + prefabs must be assigned.</summary>
        [MenuItem("AlienDefense/LiveOps/6. Validate Event Center UI")]
        public static void ValidateMenu() => Debug.Log("[LiveOpsUi] " + Validate());

        public static string Validate()
        {
            var problems = new List<string>();
            int refs = 0;
            var targets = new List<MonoBehaviour>(Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None));
            foreach (string p in new[] { "ModeBattleHud", "ModeResultPanel", "BattleHint" })
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFolder + "/" + p + ".prefab");
                if (go == null) problems.Add("missing prefab " + p);
                else targets.AddRange(go.GetComponentsInChildren<MonoBehaviour>(true));
            }

            foreach (MonoBehaviour m in targets)
            {
                if (m == null) { problems.Add("missing script"); continue; }
                if (m.GetType().Namespace != "AlienDefense.UI.LiveOps") continue;
                SerializedProperty it = new SerializedObject(m).GetIterator();
                while (it.NextVisible(true))
                {
                    if (it.propertyType != SerializedPropertyType.ObjectReference || it.name == "m_Script") continue;
                    refs++;
                    if (it.objectReferenceValue == null) problems.Add(m.GetType().Name + "." + it.propertyPath);
                }
            }

            var catalog = AssetDatabase.LoadAssetAtPath<GameModeCatalog>(LiveOpsContentSetup.CatalogPath);
            if (catalog == null || catalog.BattleHudPrefab == null || catalog.ResultPanelPrefab == null || catalog.BattleHintPrefab == null) problems.Add("GameModeCatalog prefabs");
            return problems.Count == 0 ? "validate OK (" + refs + " references)" : "VALIDATE: " + string.Join("; ", problems);
        }

        // ================================================================== art

        private static string AssignModeArt(GameModeCatalog catalog)
        {
            var levels = AssetDatabase.LoadAssetAtPath<LevelCatalog>("Assets/_Game/Data/Levels/LevelCatalog.asset");
            int n = 0;
            foreach (GameModeDefinition m in catalog.Modes)
            {
                if (m == null || levels == null || !levels.TryResolve(m.MapLevelId, out LevelCatalogEntry e)) continue;
                LiveOpsContentSetup.Set(m, "_cardArt", e.MenuPreviewSprite);
                LiveOpsContentSetup.Set(m, "_icon", Art(RocketArt));
                EditorUtility.SetDirty(m);
                n++;
            }

            return n + " mode cards use their map's preview art";
        }

        // ================================================================== MainMenu: Event Center

        private static EventCenterView BuildCenter(Transform canvas)
        {
            RectTransform window = Overlay(canvas, CenterNode, CenterOrder, new Vector2(1010f, 1960f), "events.title", "EVENT CENTER", out RectTransform root, out Button backdrop, out SocialFade fade);
            Button close = CloseButton(window, new Vector2(445f, 905f), 104f);

            Image strip = Image(window, "Announcement", Kit("Kit_PanelInsetDark"), null, true, false);
            Place(strip.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -176f), new Vector2(930f, 78f));
            TextMeshProUGUI announcement = Text(strip.transform, "Text", "Announcement", 24f, Gold, TextAlignmentOptions.Center, "Fredoka_SmallLabel");
            Stretch(announcement.rectTransform, 24f, 6f, 24f, 6f);
            announcement.richText = false;

            // featured banner
            Image featured = Image(window, "Featured", Gal("Gal2_Card_Active"), null, true, true);
            Place(featured.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -530f), new Vector2(930f, 330f)); // below the Phase 5 hub row
            Button featuredButton = featured.gameObject.AddComponent<Button>();
            featuredButton.targetGraphic = featured;
            featured.gameObject.AddComponent<AlienDefense.UI.Kit.UiPressScale>();
            Image fAccent = Image(featured.transform, "Accent", Kit("Kit_Capsule"), Holo, true, false);
            Place(fAccent.rectTransform, new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(14f, 280f));
            Image fArt = Image(featured.transform, "Art", null, null, false, false);
            Place(fArt.rectTransform, new Vector2(0f, 0.5f), new Vector2(200f, 0f), new Vector2(330f, 280f));
            fArt.preserveAspect = true;
            TextMeshProUGUI fTag = Text(featured.transform, "Tag", "FEATURED", 24f, Gold, TextAlignmentOptions.Left, "Fredoka_SmallLabel");
            Place(fTag.rectTransform, new Vector2(0f, 1f), new Vector2(620f, -40f), new Vector2(520f, 36f));
            Loc(fTag, "events.featured");
            TextMeshProUGUI fTitle = Text(featured.transform, "Title", "ENDLESS SURVIVAL", 42f, MainText, TextAlignmentOptions.Left, "Fredoka_Title");
            Place(fTitle.rectTransform, new Vector2(0f, 1f), new Vector2(620f, -92f), new Vector2(520f, 60f));
            TextMeshProUGUI fSub = Text(featured.transform, "Subtitle", "Description", 24f, SubText, TextAlignmentOptions.TopLeft, "Fredoka_SmallLabel", false);
            Place(fSub.rectTransform, new Vector2(0f, 1f), new Vector2(620f, -172f), new Vector2(520f, 96f));
            fSub.textWrappingMode = TextWrappingModes.Normal;
            TextMeshProUGUI fCount = Text(featured.transform, "Countdown", "ENDS IN 2d 4h", 26f, Green2, TextAlignmentOptions.Left, "Fredoka_HUD");
            Place(fCount.rectTransform, new Vector2(0f, 0f), new Vector2(620f, 46f), new Vector2(520f, 40f));

            // list
            RectTransform listArea = Node(window, "List");
            Stretch(listArea, 30f, 36f, 30f, 720f);
            Image well = Image(listArea, "Well", Kit("Kit_PanelInset"), new Color(1f, 1f, 1f, 0.35f), true, true);
            Stretch(well.rectTransform);
            var scroll = listArea.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            RectTransform viewport = Node(listArea, "Viewport");
            Stretch(viewport, 8f, 8f, 8f, 8f);
            viewport.gameObject.AddComponent<RectMask2D>();
            RectTransform content = Node(viewport, "Content");
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = Vector2.zero;
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 16f;
            layout.padding = new RectOffset(10, 10, 12, 24);
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.movementType = ScrollRect.MovementType.Elastic;

            TextMeshProUGUI section = Text(content, "SectionTemplate", "DAILY CHALLENGES", 32f, Gold, TextAlignmentOptions.Left, "Fredoka_Subtitle");
            section.gameObject.AddComponent<LayoutElement>().preferredHeight = 56f;
            EventCardView card = BuildCard(content);

            // status
            RectTransform status = Node(listArea, "Status");
            Center(status, new Vector2(0f, 120f), new Vector2(820f, 360f));
            TextMeshProUGUI statusText = Text(status, "Text", "Loading events...", 32f, SubText, TextAlignmentOptions.Center, "Fredoka_Subtitle", false);
            Place(statusText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(800f, 140f));
            statusText.textWrappingMode = TextWrappingModes.Normal;
            Image spinner = Image(status, "Spinner", Gal("Gal_Spinner"), Holo, false, false);
            Center(spinner.rectTransform, new Vector2(0f, -40f), new Vector2(90f, 90f));
            var rot = spinner.gameObject.AddComponent<UiConstantRotate>();
            WFloat(rot, "_degreesPerSecond", -260f);
            Button retry = Button(status, "Retry", "Kit_Button_Blue", "RETRY", 32f, new Vector2(300f, 110f), out TextMeshProUGUI retryLabel);
            Center((RectTransform)retry.transform, new Vector2(0f, -140f), new Vector2(300f, 110f));
            Loc(retryLabel, "events.retry");

            var view = root.gameObject.AddComponent<EventCenterView>();
            W(view, ("_root", root.gameObject), ("_fade", fade), ("_closeButton", close), ("_backdrop", backdrop), ("_announcement", announcement), ("_announcementRoot", strip.gameObject),
                ("_featuredRoot", featured.gameObject), ("_featuredButton", featuredButton), ("_featuredArt", fArt), ("_featuredAccent", fAccent), ("_featuredTitle", fTitle),
                ("_featuredSubtitle", fSub), ("_featuredCountdown", fCount), ("_scroll", scroll), ("_content", content), ("_cardTemplate", card), ("_sectionTemplate", section),
                ("_statusRoot", status.gameObject), ("_statusText", statusText), ("_retryButton", retry), ("_spinner", spinner.gameObject));
            root.gameObject.SetActive(false);
            return view;
        }

        private static EventCardView BuildCard(Transform content)
        {
            Image bg = Image(content, "CardTemplate", Gal("Gal2_Card"), null, true, true);
            bg.gameObject.AddComponent<LayoutElement>().preferredHeight = 214f;
            Button button = bg.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            bg.gameObject.AddComponent<AlienDefense.UI.Kit.UiPressScale>();
            Image accent = Image(bg.transform, "Accent", Kit("Kit_Capsule"), Holo, true, false);
            Place(accent.rectTransform, new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(12f, 170f));
            Image art = Image(bg.transform, "Art", null, null, false, false);
            Place(art.rectTransform, new Vector2(0f, 0.5f), new Vector2(150f, 0f), new Vector2(220f, 170f));
            art.preserveAspect = true;
            TextMeshProUGUI title = Text(bg.transform, "Title", "EVENT", 34f, MainText, TextAlignmentOptions.Left, "Fredoka_Subtitle");
            Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(470f, -44f), new Vector2(420f, 48f));
            TextMeshProUGUI category = Text(bg.transform, "Category", "DAILY", 20f, Holo, TextAlignmentOptions.Left, "Fredoka_SmallLabel");
            Place(category.rectTransform, new Vector2(0f, 1f), new Vector2(470f, -84f), new Vector2(420f, 28f));
            TextMeshProUGUI countdown = Text(bg.transform, "Countdown", "ENDS IN 4h", 22f, Green2, TextAlignmentOptions.Left, "Fredoka_SmallLabel");
            Place(countdown.rectTransform, new Vector2(0f, 1f), new Vector2(470f, -118f), new Vector2(420f, 30f));
            TextMeshProUGUI attempts = Text(bg.transform, "Attempts", "3/3 TRIES", 22f, SubText, TextAlignmentOptions.Left, "Fredoka_SmallLabel");
            Place(attempts.rectTransform, new Vector2(0f, 0f), new Vector2(470f, 38f), new Vector2(420f, 30f));
            TextMeshProUGUI best = Text(bg.transform, "Best", "BEST 12,000", 22f, Gold, TextAlignmentOptions.Right, "Fredoka_SmallLabel");
            Place(best.rectTransform, new Vector2(1f, 0f), new Vector2(-150f, 38f), new Vector2(260f, 30f));
            Image bolt = Image(bg.transform, "Bolt", Art(BoltArt), null, false, false);
            Place(bolt.rectTransform, new Vector2(1f, 0.5f), new Vector2(-130f, 0f), new Vector2(46f, 46f));
            bolt.preserveAspect = true;
            TextMeshProUGUI cost = Text(bg.transform, "Cost", "5", 30f, MainText, TextAlignmentOptions.Left, "Fredoka_HUD");
            Place(cost.rectTransform, new Vector2(1f, 0.5f), new Vector2(-62f, 0f), new Vector2(80f, 44f));
            Image stateBg = Image(bg.transform, "State", Kit("Kit_Capsule"), Green, true, false);
            Place(stateBg.rectTransform, new Vector2(1f, 1f), new Vector2(-104f, -40f), new Vector2(170f, 50f));
            TextMeshProUGUI state = Text(stateBg.transform, "Label", "LIVE", 22f, White, TextAlignmentOptions.Center, "Fredoka_Button");
            Stretch(state.rectTransform, 8f, 4f, 8f, 4f);
            Image dot = Image(bg.transform, "ClaimDot", Kit("Kit_Badge"), null, false, false);
            Place(dot.rectTransform, new Vector2(1f, 1f), new Vector2(-14f, -14f), new Vector2(40f, 40f));
            dot.gameObject.AddComponent<UiPulse>().Configure(null, 0.12f, 1f);
            Image lockIcon = Image(bg.transform, "Lock", Gal("Soc_Lock"), null, false, false);
            Place(lockIcon.rectTransform, new Vector2(0f, 0.5f), new Vector2(150f, 0f), new Vector2(80f, 80f));
            lockIcon.preserveAspect = true;

            var view = bg.gameObject.AddComponent<EventCardView>();
            W(view, ("_button", button), ("_art", art), ("_accent", accent), ("_title", title), ("_category", category), ("_countdown", countdown), ("_attempts", attempts),
                ("_cost", cost), ("_best", best), ("_state", state), ("_stateBackground", stateBg), ("_claimDot", dot.gameObject), ("_lockIcon", lockIcon.gameObject));
            return view;
        }

        // ================================================================== MainMenu: detail

        private static EventDetailView BuildDetail(Transform canvas)
        {
            RectTransform window = Overlay(canvas, DetailNode, DetailOrder, new Vector2(1000f, 1900f), null, null, out RectTransform root, out Button backdrop, out SocialFade fade);
            Button close = CloseButton(window, new Vector2(440f, 880f), 104f);
            Image art = Image(window, "Art", null, null, false, false);
            Place(art.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -210f), new Vector2(860f, 330f));
            art.preserveAspect = true;
            Image accent = Image(window, "Accent", Kit("Kit_Capsule"), Holo, true, false);
            Place(accent.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -392f), new Vector2(860f, 12f));
            TextMeshProUGUI title = Text(window, "Title", "EVENT", 48f, MainText, TextAlignmentOptions.Center, "Fredoka_Title");
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -450f), new Vector2(880f, 70f));
            TextMeshProUGUI category = Text(window, "Category", "WEEKLY", 24f, Holo, TextAlignmentOptions.Left, "Fredoka_SmallLabel");
            Place(category.rectTransform, new Vector2(0.5f, 1f), new Vector2(-200f, -505f), new Vector2(440f, 34f));
            TextMeshProUGUI countdown = Text(window, "Countdown", "ENDS IN 3d", 24f, Green2, TextAlignmentOptions.Right, "Fredoka_SmallLabel");
            Place(countdown.rectTransform, new Vector2(0.5f, 1f), new Vector2(200f, -505f), new Vector2(440f, 34f));

            RectTransform bodyArea = Node(window, "Body");
            Stretch(bodyArea, 50f, 520f, 50f, 540f);
            Image well = Image(bodyArea, "Well", Kit("Kit_PanelInsetDark"), new Color(1f, 1f, 1f, 0.6f), true, true);
            Stretch(well.rectTransform);
            var scroll = bodyArea.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            RectTransform viewport = Node(bodyArea, "Viewport");
            Stretch(viewport, 18f, 12f, 18f, 12f);
            viewport.gameObject.AddComponent<RectMask2D>();
            RectTransform content = Node(viewport, "Content");
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = Vector2.zero;
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 18f;
            layout.padding = new RectOffset(8, 8, 10, 20);
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport;
            scroll.content = content;
            TextMeshProUGUI description = Para(content, "Description", 28f, MainText);
            Header(content, "RulesHeader", "RULES", "events.rules");
            TextMeshProUGUI rules = Para(content, "Rules", 25f, SubText);
            Header(content, "RewardsHeader", "REWARDS", "events.rewards");
            TextMeshProUGUI rewards = Para(content, "Rewards", 25f, Gold);

            TextMeshProUGUI attempts = Text(window, "Attempts", "Tries left today: 3/3", 26f, SubText, TextAlignmentOptions.Left, "Fredoka_SmallLabel");
            Place(attempts.rectTransform, new Vector2(0.5f, 0f), new Vector2(-220f, 480f), new Vector2(460f, 36f));
            TextMeshProUGUI best = Text(window, "Best", "Your best: 0", 26f, Gold, TextAlignmentOptions.Right, "Fredoka_SmallLabel");
            Place(best.rectTransform, new Vector2(0.5f, 0f), new Vector2(220f, 480f), new Vector2(460f, 36f));

            string[] diffs = { "NORMAL", "HARD", "NIGHTMARE" };
            string[] kits = { "Kit_Button_Blue", "Kit_Button_Purple", "Kit_Button_Red" };
            var diffButtons = new Button[3];
            var diffBgs = new Image[3];
            for (int i = 0; i < 3; i++)
            {
                diffButtons[i] = Button(window, "Difficulty_" + diffs[i], kits[i], diffs[i], 26f, new Vector2(270f, 90f), out TextMeshProUGUI dl);
                Place((RectTransform)diffButtons[i].transform, new Vector2(0.5f, 0f), new Vector2(-290f + i * 290f, 400f), new Vector2(270f, 90f));
                Loc(dl, "events.diff." + diffs[i].ToLowerInvariant());
                diffBgs[i] = diffButtons[i].GetComponent<Image>();
            }

            TextMeshProUGUI message = Text(window, "Message", string.Empty, 24f, GoldText, TextAlignmentOptions.Center, "Fredoka_SmallLabel", false);
            Place(message.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 320f), new Vector2(880f, 60f));
            message.textWrappingMode = TextWrappingModes.Normal;
            Image spinner = Image(window, "Spinner", Gal("Gal_Spinner"), Holo, false, false);
            Place(spinner.rectTransform, new Vector2(0.5f, 0f), new Vector2(-400f, 320f), new Vector2(56f, 56f));
            WFloat(spinner.gameObject.AddComponent<UiConstantRotate>(), "_degreesPerSecond", -260f);

            Button claim = Button(window, "Claim", "Kit_Button_Gold", "CLAIM MILESTONES", 30f, new Vector2(400f, 130f), out TextMeshProUGUI claimLabel);
            Place((RectTransform)claim.transform, new Vector2(0.5f, 0f), new Vector2(-225f, 190f), new Vector2(400f, 130f));
            Button start = Button(window, "Start", "Kit_Button_Green", "START", 40f, new Vector2(440f, 150f), out TextMeshProUGUI startLabel);
            Place((RectTransform)start.transform, new Vector2(0.5f, 0f), new Vector2(205f, 190f), new Vector2(440f, 150f));
            startLabel.rectTransform.offsetMin = new Vector2(18f, 46f);
            Image bolt = Image(start.transform, "Bolt", Art(BoltArt), null, false, false);
            Place(bolt.rectTransform, new Vector2(0.5f, 0f), new Vector2(-24f, 34f), new Vector2(40f, 40f));
            bolt.preserveAspect = true;
            TextMeshProUGUI cost = Text(start.transform, "Cost", "5", 28f, White, TextAlignmentOptions.Left, "Fredoka_HUD");
            Place(cost.rectTransform, new Vector2(0.5f, 0f), new Vector2(34f, 34f), new Vector2(80f, 40f));

            var view = root.gameObject.AddComponent<EventDetailView>();
            W(view, ("_root", root.gameObject), ("_fade", fade), ("_closeButton", close), ("_backdrop", backdrop), ("_art", art), ("_accent", accent), ("_title", title),
                ("_category", category), ("_countdown", countdown), ("_description", description), ("_rules", rules), ("_rewards", rewards), ("_attempts", attempts),
                ("_best", best), ("_startButton", start), ("_startLabel", startLabel), ("_costLabel", cost), ("_claimButton", claim), ("_claimLabel", claimLabel),
                ("_message", message), ("_spinner", spinner.gameObject));
            WArray(view, "_difficultyButtons", diffButtons);
            WArray(view, "_difficultyBackgrounds", diffBgs);
            root.gameObject.SetActive(false);
            return view;
        }

        private static TextMeshProUGUI Para(Transform parent, string name, float size, Color color)
        {
            TextMeshProUGUI t = Text(parent, name, name, size, color, TextAlignmentOptions.TopLeft, "Fredoka_SmallLabel", false);
            t.textWrappingMode = TextWrappingModes.Normal;
            t.richText = false;
            t.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return t;
        }

        private static void Header(Transform parent, string name, string text, string key)
        {
            TextMeshProUGUI t = Text(parent, name, text, 30f, Holo, TextAlignmentOptions.Left, "Fredoka_Subtitle");
            t.gameObject.AddComponent<LayoutElement>().preferredHeight = 44f;
            Loc(t, key);
        }

        // ================================================================== overlays (MainMenu onboarding + battle hint prefab)

        private static OnboardingOverlayView BuildOverlay(Transform canvas, string name, int order, bool modal, bool standalone)
        {
            RectTransform root = canvas != null ? Stretch(Node(canvas, name)) : StandaloneCanvas(name, order);
            if (canvas != null) MakeOverlayCanvas(root.gameObject, order);
            RectTransform body = Stretch(Node(root, "Root"));
            Image dim = Image(body, "Dim", Kit("Kit_Vignette"), new Color(0f, 0f, 0f, 0.72f), false, true);
            Stretch(dim.rectTransform);
            dim.preserveAspect = false;
            RectTransform safe = Stretch(Node(body, "SafeFrame"));
            safe.gameObject.AddComponent<SafeAreaFitter>();
            Image ring = Image(safe, "Ring", Gal("Gal2_Ring"), Green2, false, false);
            Center(ring.rectTransform, Vector2.zero, new Vector2(220f, 220f));
            ring.gameObject.AddComponent<UiPulse>().Configure(null, 0.08f, 0.9f);
            Image bubble = Image(safe, "Bubble", Gal("Gal2_Window"), null, true, !modal);
            Center(bubble.rectTransform, standalone ? new Vector2(0f, 660f) : Vector2.zero, new Vector2(900f, standalone ? 300f : 420f));
            TextMeshProUGUI title = Text(bubble.transform, "Title", "TITLE", standalone ? 34f : 40f, Gold, TextAlignmentOptions.Center, "Fredoka_Title");
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, standalone ? -46f : -62f), new Vector2(820f, 56f));
            TextMeshProUGUI text = Text(bubble.transform, "Body", "Body", standalone ? 25f : 29f, MainText, TextAlignmentOptions.Top, "Fredoka_SmallLabel", false);
            Place(text.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, standalone ? -120f : -170f), new Vector2(800f, standalone ? 90f : 150f));
            text.textWrappingMode = TextWrappingModes.Normal;
            Button ok = Button(bubble.transform, "Ok", "Kit_Button_Green", "GOT IT", standalone ? 24f : 30f, standalone ? new Vector2(220f, 76f) : new Vector2(300f, 100f), out TextMeshProUGUI okLabel);
            Place((RectTransform)ok.transform, new Vector2(0.5f, 0f), standalone ? new Vector2(250f, 54f) : new Vector2(170f, 78f), standalone ? new Vector2(220f, 76f) : new Vector2(300f, 100f));
            Loc(okLabel, "ob.ok");
            Button skip = Button(bubble.transform, "Skip", "Kit_Button_Gray", "SKIP TUTORIAL", standalone ? 20f : 24f, standalone ? new Vector2(260f, 70f) : new Vector2(300f, 100f), out TextMeshProUGUI skipLabel);
            Place((RectTransform)skip.transform, new Vector2(0.5f, 0f), standalone ? new Vector2(-250f, 54f) : new Vector2(-170f, 78f), standalone ? new Vector2(260f, 70f) : new Vector2(300f, 100f));
            Loc(skipLabel, "ob.skip");
            if (!modal) dim.gameObject.SetActive(false);

            var view = root.gameObject.AddComponent<OnboardingOverlayView>();
            W(view, ("_root", body.gameObject), ("_canvasRect", root), ("_dim", dim), ("_ring", ring.rectTransform), ("_bubble", bubble.rectTransform), ("_title", title), ("_body", text),
                ("_okButton", ok), ("_skipButton", skip));
            body.gameObject.SetActive(false);
            return view;
        }

        // ================================================================== battle prefabs

        private static GameObject BuildHud()
        {
            RectTransform root = StandaloneCanvas("ModeBattleHud", 1);
            var group = root.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            RectTransform safe = Stretch(Node(root, "SafeFrame"));
            safe.gameObject.AddComponent<SafeAreaFitter>();

            Image pill = Image(safe, "ModePill", Gal("Gal2_Plate"), new Color(1f, 1f, 1f, 0.92f), true, false);
            Place(pill.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -330f), new Vector2(560f, 120f)); // clears the level HUD energy orb (left) and base ring (right)
            TextMeshProUGUI title = Text(pill.transform, "Title", "ENDLESS SURVIVAL", 26f, Gold, TextAlignmentOptions.Center, "Fredoka_SmallLabel");
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(520f, 34f));
            TextMeshProUGUI wave = Text(pill.transform, "Wave", "WAVE 1/40", 32f, MainText, TextAlignmentOptions.Left, "Fredoka_HUD");
            Place(wave.rectTransform, new Vector2(0f, 0f), new Vector2(118f, 36f), new Vector2(200f, 44f));
            wave.enableAutoSizing = true; wave.fontSizeMin = 20f; wave.fontSizeMax = 32f;
            TextMeshProUGUI score = Text(pill.transform, "Score", "0", 32f, Green2, TextAlignmentOptions.Center, "Fredoka_HUD");
            Place(score.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 36f), new Vector2(150f, 44f));
            TextMeshProUGUI timer = Text(pill.transform, "Timer", "00:00", 32f, MainText, TextAlignmentOptions.Right, "Fredoka_HUD");
            Place(timer.rectTransform, new Vector2(1f, 0f), new Vector2(-100f, 36f), new Vector2(160f, 44f));

            Image killsIcon = Image(safe, "KillsIcon", Gal("Gal_Icon_Zombie"), null, false, false);
            Place(killsIcon.rectTransform, new Vector2(0.5f, 1f), new Vector2(-300f, -420f), new Vector2(48f, 48f));
            killsIcon.preserveAspect = true;
            TextMeshProUGUI kills = Text(safe, "Kills", "0", 28f, MainText, TextAlignmentOptions.Left, "Fredoka_HUD");
            Place(kills.rectTransform, new Vector2(0.5f, 1f), new Vector2(-190f, -420f), new Vector2(160f, 40f));
            TextMeshProUGUI towers = Text(safe, "Towers", "TOWERS 6 LEFT", 24f, Holo, TextAlignmentOptions.Right, "Fredoka_SmallLabel");
            Place(towers.rectTransform, new Vector2(0.5f, 1f), new Vector2(230f, -420f), new Vector2(320f, 36f));

            Image bossPanel = Image(safe, "BossPanel", Gal("Gal2_Plate"), new Color(0.85f, 0.6f, 1f, 0.95f), true, false);
            Place(bossPanel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -500f), new Vector2(820f, 120f));
            TextMeshProUGUI bossTitle = Text(bossPanel.transform, "BossTitle", "ALIEN OVERLORD", 26f, Gold, TextAlignmentOptions.Left, "Fredoka_SmallLabel");
            Place(bossTitle.rectTransform, new Vector2(0f, 1f), new Vector2(230f, -26f), new Vector2(400f, 34f));
            TextMeshProUGUI bossPhase = Text(bossPanel.transform, "BossPhase", "PHASE 1", 22f, MainText, TextAlignmentOptions.Right, "Fredoka_SmallLabel");
            Place(bossPhase.rectTransform, new Vector2(1f, 1f), new Vector2(-200f, -26f), new Vector2(360f, 30f));
            RectTransform bar = FillBar(bossPanel.transform, "BossBar", new Vector2(0f, -22f), new Vector2(740f, 34f), new Color(0.95f, 0.3f, 0.45f), out Image fill);
            Image shield = Image(bossPanel.transform, "Shield", Gal("Gal_Icon_Shield"), Holo, false, false);
            Place(shield.rectTransform, new Vector2(1f, 0.5f), new Vector2(-20f, -20f), new Vector2(56f, 56f));
            shield.preserveAspect = true;
            shield.gameObject.AddComponent<UiPulse>().Configure(null, 0.12f, 0.6f);

            Image objPanel = Image(safe, "Objectives", Kit("Kit_PanelInsetDark"), new Color(1f, 1f, 1f, 0.85f), true, false);
            Place(objPanel.rectTransform, new Vector2(0f, 1f), new Vector2(250f, -640f), new Vector2(460f, 230f));
            TextMeshProUGUI objectives = Text(objPanel.transform, "Text", "[  ] Objective", 22f, MainText, TextAlignmentOptions.TopLeft, "Fredoka_SmallLabel", false);
            Stretch(objectives.rectTransform, 18f, 12f, 12f, 14f);
            objectives.textWrappingMode = TextWrappingModes.Normal;

            Image telegraph = Image(safe, "Telegraph", Kit("Kit_Header_Orange"), null, true, false);
            Place(telegraph.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 330f), new Vector2(900f, 130f));
            telegraph.gameObject.AddComponent<UiPulse>().Configure(null, 0.05f, 0.7f);
            TextMeshProUGUI telegraphText = Text(telegraph.transform, "Text", "BASE STRIKE CHARGING!", 32f, White, TextAlignmentOptions.Center, "Fredoka_Title");
            Stretch(telegraphText.rectTransform, 30f, 18f, 30f, 14f);

            var view = root.gameObject.AddComponent<ModeBattleHudView>();
            W(view, ("_title", title), ("_wave", wave), ("_score", score), ("_timer", timer), ("_kills", kills), ("_towers", towers), ("_bossPanel", bossPanel.gameObject),
                ("_bossTitle", bossTitle), ("_bossPhase", bossPhase), ("_bossFill", fill), ("_bossShield", shield.gameObject), ("_objectivesPanel", objPanel.gameObject),
                ("_objectives", objectives), ("_telegraph", telegraph.gameObject), ("_telegraphText", telegraphText), ("_group", group));
            foreach (Graphic g in root.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
            return root.gameObject;
        }

        private static GameObject BuildResult()
        {
            RectTransform root = StandaloneCanvas("ModeResultPanel", 500);
            RectTransform body = Stretch(Node(root, "Root"));
            Image dim = Image(body, "Dim", Kit("Kit_Vignette"), new Color(0f, 0f, 0f, 0.82f), false, true);
            Stretch(dim.rectTransform);
            dim.preserveAspect = false;
            Image rays = Image(body, "Rays", Kit("Kit_Rays"), new Color(1f, 0.9f, 0.5f, 0.25f), false, false);
            Center(rays.rectTransform, new Vector2(0f, 420f), new Vector2(1300f, 1300f));
            WFloat(rays.gameObject.AddComponent<UiConstantRotate>(), "_degreesPerSecond", 10f);
            RectTransform safe = Stretch(Node(body, "SafeFrame"));
            safe.gameObject.AddComponent<SafeAreaFitter>();
            Image window = Image(safe, "Window", Gal("Gal2_Window"), null, true, true);
            Center(window.rectTransform, new Vector2(0f, -20f), new Vector2(960f, 1500f));
            Image header = Image(window.transform, "Header", Gal("Gal2_HeaderPlate"));
            Place(header.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(700f, 112f));
            TextMeshProUGUI title = Text(header.transform, "Title", "EVENT", 40f, MainText, TextAlignmentOptions.Center, "Fredoka_Title");
            Stretch(title.rectTransform, 30f, 20f, 30f, 12f);
            TextMeshProUGUI outcome = Text(window.transform, "Outcome", "VICTORY!", 72f, Gold, TextAlignmentOptions.Center, "Fredoka_Title");
            Place(outcome.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -210f), new Vector2(880f, 100f));
            TextMeshProUGUI scoreCaption = Text(window.transform, "ScoreCaption", "SCORE", 28f, SubText, TextAlignmentOptions.Center, "Fredoka_SmallLabel");
            Place(scoreCaption.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -300f), new Vector2(600f, 36f));
            Loc(scoreCaption, "mode.result.score");
            TextMeshProUGUI score = Text(window.transform, "Score", "0", 84f, MainText, TextAlignmentOptions.Center, "Fredoka_Title");
            Place(score.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -380f), new Vector2(800f, 110f));
            TextMeshProUGUI best = Text(window.transform, "Best", "BEST 0", 30f, Gold, TextAlignmentOptions.Center, "Fredoka_SmallLabel");
            Place(best.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -462f), new Vector2(600f, 40f));
            Image newBest = Image(window.transform, "NewBest", Kit("Kit_Ribbon"), null, true, false);
            Place(newBest.rectTransform, new Vector2(0.5f, 1f), new Vector2(290f, -330f), new Vector2(260f, 76f));
            TextMeshProUGUI newBestText = Text(newBest.transform, "Text", "NEW BEST!", 26f, White, TextAlignmentOptions.Center, "Fredoka_Button");
            Stretch(newBestText.rectTransform, 10f, 8f, 10f, 6f);
            Image statsBg = Image(window.transform, "StatsBg", Kit("Kit_PanelInsetDark"), null, true, false);
            Place(statsBg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -640f), new Vector2(820f, 260f));
            TextMeshProUGUI stats = Text(statsBg.transform, "Stats", "Waves cleared 0", 30f, MainText, TextAlignmentOptions.Center, "Fredoka_SmallLabel", false);
            Stretch(stats.rectTransform, 24f, 16f, 24f, 16f);

            RectTransform rewardsRow = Node(window.transform, "Rewards");
            Place(rewardsRow, new Vector2(0.5f, 1f), new Vector2(0f, -860f), new Vector2(820f, 120f));
            TextMeshProUGUI coins = RewardChip(rewardsRow, "Coins", Art(CoinArt), -270f);
            TextMeshProUGUI gems = RewardChip(rewardsRow, "Gems", Art(GemArt), 0f);
            TextMeshProUGUI xp = RewardChip(rewardsRow, "Xp", Gal("Gal_Trophy"), 270f);
            TextMeshProUGUI milestones = Text(window.transform, "Milestones", string.Empty, 26f, Green2, TextAlignmentOptions.Center, "Fredoka_SmallLabel", false);
            Place(milestones.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -980f), new Vector2(860f, 70f));
            milestones.textWrappingMode = TextWrappingModes.Normal;
            TextMeshProUGUI status = Text(window.transform, "Status", "Sending result...", 26f, SubText, TextAlignmentOptions.Center, "Fredoka_SmallLabel", false);
            Place(status.rectTransform, new Vector2(0.5f, 0f), new Vector2(30f, 300f), new Vector2(800f, 60f));
            status.textWrappingMode = TextWrappingModes.Normal;
            Image spinner = Image(window.transform, "Spinner", Gal("Gal_Spinner"), Holo, false, false);
            Place(spinner.rectTransform, new Vector2(0.5f, 0f), new Vector2(-380f, 300f), new Vector2(54f, 54f));
            WFloat(spinner.gameObject.AddComponent<UiConstantRotate>(), "_degreesPerSecond", -260f);
            Button cont = Button(window.transform, "Continue", "Kit_Button_Green", "CONTINUE", 40f, new Vector2(480f, 150f), out TextMeshProUGUI contLabel);
            Place((RectTransform)cont.transform, new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(480f, 150f));
            Loc(contLabel, "mode.result.continue");

            var view = root.gameObject.AddComponent<ModeResultPanelView>();
            W(view, ("_root", body.gameObject), ("_title", title), ("_outcome", outcome), ("_stats", stats), ("_score", score), ("_best", best), ("_newBest", newBest.gameObject),
                ("_status", status), ("_rewardsRow", rewardsRow.gameObject), ("_coins", coins), ("_gems", gems), ("_xp", xp), ("_milestones", milestones),
                ("_continue", cont), ("_spinner", spinner.gameObject));
            return root.gameObject;
        }

        private static TextMeshProUGUI RewardChip(Transform row, string name, Sprite icon, float x)
        {
            Image chip = Image(row, name, Kit("Kit_Capsule"), new Color(0.1f, 0.2f, 0.45f, 0.9f), true, false);
            Center(chip.rectTransform, new Vector2(x, 0f), new Vector2(250f, 100f));
            Image img = Image(chip.transform, "Icon", icon, null, false, false);
            Place(img.rectTransform, new Vector2(0f, 0.5f), new Vector2(52f, 0f), new Vector2(64f, 64f));
            img.preserveAspect = true;
            TextMeshProUGUI amount = Text(chip.transform, "Amount", "+0", 32f, Gold, TextAlignmentOptions.Left, "Fredoka_HUD");
            Place(amount.rectTransform, new Vector2(0f, 0.5f), new Vector2(160f, 0f), new Vector2(150f, 50f));
            return amount;
        }

        // ================================================================== rail button + missions tab

        private static FeatureButtonView BuildRailButton(MainMenuPresenter menu, out RectTransform leftBackground, out string note)
        {
            leftBackground = null;
            MainMenuView view = new SerializedObject(menu).FindProperty("_view").objectReferenceValue as MainMenuView;
            FeatureButtonView[] left = view != null ? view.LeftFeatureButtons : null;
            if (left == null || left.Length < 3 || left[2] == null)
            {
                note = "NO Missions rail button - run menu 3 first";
                return null;
            }

            Transform rail = left[2].transform.parent;
            DestroyAll(rail, RailNode);
            GameObject clone = Object.Instantiate(left[2].gameObject, rail);
            clone.name = RailNode;
            clone.SetActive(true);
            var button = clone.GetComponent<FeatureButtonView>();
            Transform icon = clone.transform.Find("Icon");
            if (icon != null && icon.GetComponent<Image>() != null)
            {
                icon.GetComponent<Image>().sprite = Art(RocketArt);
                icon.GetComponent<Image>().preserveAspect = true;
            }

            TextMeshProUGUI label = clone.GetComponentInChildren<TextMeshProUGUI>(true);
            Transform railLabel = clone.transform.Find("RailLabel");
            if (railLabel != null) label = railLabel.GetComponent<TextMeshProUGUI>();
            if (label != null)
            {
                label.text = "Events";
                var loc = label.GetComponent<AlienDefense.UI.Localization.LocalizedLabel>() ?? label.gameObject.AddComponent<AlienDefense.UI.Localization.LocalizedLabel>();
                loc.Configure("menu.rail.events", "Events");
            }

            if (clone.transform is RectTransform rt) rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, RailFirstY + 3 * RailStep);
            leftBackground = rail.Find("RailBackground") as RectTransform;
            note = "EVENTS rail button 4th on the left rail";
            return button;
        }

        /// <summary>Adds the EVENT tab (index 4 = MissionCategory.Event) to the existing Missions panel in place, resizing the four
        /// existing tabs (same geometry as GalacticMenuBuilder's 5-tab layout, so a later rebuild of menu 3 matches).</summary>
        private static string AddMissionsEventTab(MainMenuPresenter menu)
        {
            var presenter = new SerializedObject(menu).FindProperty("_missionsPresenter").objectReferenceValue as MissionsPresenter;
            MissionsPanelView panel = presenter != null ? new SerializedObject(presenter).FindProperty("_view").objectReferenceValue as MissionsPanelView : null;
            if (panel == null) return "Missions panel not found (EVENT tab skipped)";
            var so = new SerializedObject(panel);
            SerializedProperty tabs = so.FindProperty("_tabs");
            if (tabs.arraySize >= 5) return "Missions EVENT tab already present";
            if (tabs.arraySize < 4) return "Missions panel has " + tabs.arraySize + " tabs (EVENT tab skipped)";
            for (int i = 0; i < 4; i++)
            {
                var b = tabs.GetArrayElementAtIndex(i).FindPropertyRelative("Button").objectReferenceValue as Button;
                if (b != null) Place((RectTransform)b.transform, new Vector2(0.5f, 1f), new Vector2(-372f + i * 186f, -246f), new Vector2(182f, 96f));
                var l = tabs.GetArrayElementAtIndex(i).FindPropertyRelative("Label").objectReferenceValue as TMP_Text;
                if (l != null) l.fontSize = 26f;
            }

            var last = tabs.GetArrayElementAtIndex(3).FindPropertyRelative("Button").objectReferenceValue as Button;
            GameObject clone = Object.Instantiate(last.gameObject, last.transform.parent);
            clone.name = "Tab_EVENT";
            Place((RectTransform)clone.transform, new Vector2(0.5f, 1f), new Vector2(-372f + 4 * 186f, -246f), new Vector2(182f, 96f));
            Button button = clone.GetComponent<Button>();
            button.onClick = new Button.ButtonClickedEvent();
            TextMeshProUGUI label = clone.transform.Find("Label") != null ? clone.transform.Find("Label").GetComponent<TextMeshProUGUI>() : clone.GetComponentInChildren<TextMeshProUGUI>(true);
            label.text = "EVENT";
            var loc = label.GetComponent<AlienDefense.UI.Localization.LocalizedLabel>() ?? label.gameObject.AddComponent<AlienDefense.UI.Localization.LocalizedLabel>();
            loc.Configure("missions.tab.event", "EVENT");
            NotificationBadgeView badge = clone.GetComponentInChildren<NotificationBadgeView>(true);
            tabs.arraySize = 5;
            SerializedProperty t = tabs.GetArrayElementAtIndex(4);
            t.FindPropertyRelative("Button").objectReferenceValue = button;
            t.FindPropertyRelative("Background").objectReferenceValue = clone.GetComponent<Image>();
            t.FindPropertyRelative("Label").objectReferenceValue = label;
            t.FindPropertyRelative("Badge").objectReferenceValue = badge;
            so.ApplyModifiedPropertiesWithoutUndo();
            return "Missions EVENT tab added (5 tabs)";
        }

        // ================================================================== helpers

        private static GameObject SavePrefab(GameObject go, string name)
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, PrefabFolder + "/" + name + ".prefab");
            Object.DestroyImmediate(go);
            return prefab;
        }

        /// <summary>Root canvas for a prefab instantiated into a level (its own scaler: 1080 x 2280 portrait like the menus).</summary>
        private static RectTransform StandaloneCanvas(string name, int order)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 2280f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            return (RectTransform)go.transform;
        }

        private static void DestroyAll(Transform parent, string name)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                if (parent.GetChild(i).name == name) Object.DestroyImmediate(parent.GetChild(i).gameObject);
            }
        }

        /// <summary>Same window as the social overlays: own canvas, dim that closes it, fade, safe frame, header plate.</summary>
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
    }
}
