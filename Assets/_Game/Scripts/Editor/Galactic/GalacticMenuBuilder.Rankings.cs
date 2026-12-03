using AlienDefense.Leaderboards;
using AlienDefense.UI;
using AlienDefense.UI.Kit;
using AlienDefense.UI.Leaderboard;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static AlienDefense.EditorTools.Galactic.GalacticBuild;
using static AlienDefense.EditorTools.MenuUi.MenuUiFactory;

namespace AlienDefense.EditorTools.Galactic
{
    public static partial class GalacticMenuBuilder
    {
        // ================================================================== GALACTIC RANKINGS

        /// <summary>GALACTIC UI 8.0: rebuilds ONLY the rankings terminal (personal / global / season pages, alliance,
        /// season extras) in the open MainMenu and rewires LeaderboardPresenter - the Missions terminal, toast, rail
        /// buttons and banner built by menu 3 are left untouched. Same sibling slot; idempotent (old panel destroyed).
        /// Paints the UI 8.0 tier / thumbnail sprites first (menu 2c).</summary>
        [MenuItem("AlienDefense/Galactic/3e. Rebuild Galactic Rankings Only (UI 8.0, MainMenu)")]
        private static void RebuildRankingsMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[GalacticRankings] Leave Play mode first.");
                return;
            }

            if (!UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Debug.Log(RebuildRankings(true));
        }

        public static string RebuildRankings(bool save)
        {
            if (UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene().path != ScenePath)
                UnityEditor.SceneManagement.EditorSceneManager.OpenScene(ScenePath, UnityEditor.SceneManagement.OpenSceneMode.Single);
            var menuPresenter = Object.FindFirstObjectByType<MainMenuPresenter>(FindObjectsInactive.Include);
            GameObject canvasGo = GameObject.Find("Canvas");
            if (menuPresenter == null || canvasGo == null) return "[GalacticRankings] MainMenuPresenter / Canvas not found";
            if (Gal("Tier_7") == null || Gal("Gal3_ThumbMask") == null) SeasonTierIconArt.PaintAll();
            Transform canvas = canvasGo.transform;
            MenuModalQueue queue = canvas.GetComponent<MenuModalQueue>();
            if (queue == null) queue = canvas.gameObject.AddComponent<MenuModalQueue>();

            int sibling = -1;
            int removed = 0;
            foreach (var old in Object.FindObjectsByType<LeaderboardPanelView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (sibling < 0) sibling = old.transform.GetSiblingIndex();
                Object.DestroyImmediate(old.gameObject);
                removed++;
            }

            LeaderboardPanelView view = BuildRankingsPanel(canvas, queue);
            if (sibling >= 0) view.transform.SetSiblingIndex(Mathf.Min(sibling, canvas.childCount - 1));
            LeaderboardPresenter rankings = menuPresenter.GetComponent<LeaderboardPresenter>();
            if (rankings == null) return "[GalacticRankings] LeaderboardPresenter missing - run menu 3 first";
            W(rankings, ("_view", view));
            GalacticRankingsPolish.Apply(view); // header layout + no refresh + larger descriptions (user request 2026-11-27)
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene());
            if (save) UnityEditor.SceneManagement.EditorSceneManager.SaveScene(UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene());
            return "[GalacticRankings] UI 8.0 rankings rebuilt (" + removed + " old panel removed, sibling " + sibling + "), presenter rewired";
        }

        private static LeaderboardPanelView BuildRankingsPanel(Transform canvas, MenuModalQueue queue)
        {
            Popup p = Terminal(canvas, queue, "GalacticRankingsPanel", "GALACTIC RANKINGS", "rank.title", new Vector2(1000f, 1880f), Gal("Gal_Trophy"), out RectTransform trophy);
            RectTransform w = p.Window;
            Image ring = Image(w, "TrophyRing", Gal("Gal2_RingTrack"), new Color(0.3f, 0.86f, 1f, 0.6f), false);
            Place(ring.rectTransform, new Vector2(0.5f, 1f), new Vector2(-330f, -80f), new Vector2(180f, 180f));
            ring.transform.SetSiblingIndex(trophy.GetSiblingIndex());

            // connection pill + help / refresh
            Image pill = Image(w, "Connection", Gal("Gal2_Pill"));
            Place(pill.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -168f), new Vector2(620f, 58f));
            Image dot = Image(pill.transform, "Dot", Kit("Kit_Dot"), Gold, false);
            Center(dot.rectTransform, new Vector2(-276f, 0f), new Vector2(22f, 22f));
            dot.gameObject.AddComponent<UiPulse>().Configure(dot, 0.2f, 1.2f);
            TextMeshProUGUI connection = Label(pill.transform, "Text", "OFFLINE  -  PERSONAL RECORDS", 26f, Gold, TextAlignmentOptions.Center, new Vector2(16f, 0f), new Vector2(540f, 44f), "Fredoka_HUD");
            Button help = Button(w, "HelpButton", "Kit_Button_Purple", "?", 40f, new Vector2(74f, 74f), out _);
            Place((RectTransform)help.transform, new Vector2(0.5f, 1f), new Vector2(410f, -168f), new Vector2(74f, 74f));
            Button refresh = Button(w, "RefreshButton", "Kit_Button_Blue", "REFRESH", 22f, new Vector2(150f, 62f), out TextMeshProUGUI refreshLabel);
            Place((RectTransform)refresh.transform, new Vector2(0.5f, 1f), new Vector2(-400f, -168f), new Vector2(150f, 62f));
            Loc(refreshLabel, "rank.refresh");

            // tabs (layout group so a hidden Friends tab leaves no gap)
            RectTransform tabRow = Node(w, "Tabs");
            Place(tabRow, new Vector2(0.5f, 1f), new Vector2(0f, -250f), new Vector2(900f, 96f));
            var hl = tabRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 16f;
            hl.childControlWidth = hl.childControlHeight = true;
            hl.childForceExpandWidth = hl.childForceExpandHeight = true;
            var tabDefs = new[]
            {
                (LeaderboardCategory.Campaign, "PERSONAL", "rank.tab.personal"), (LeaderboardCategory.Global, "GLOBAL", "rank.tab.global"),
                (LeaderboardCategory.Seasonal, "SEASON", "rank.tab.season"), (LeaderboardCategory.Friends, "FRIENDS", "rank.tab.friends"),
            };
            var tabs = new LeaderboardPanelView.Tab[tabDefs.Length];
            for (int i = 0; i < tabDefs.Length; i++)
            {
                Button b = Button(tabRow, "Tab_" + tabDefs[i].Item2, "Kit_Tab_Idle", tabDefs[i].Item2, 32f, new Vector2(300f, 96f), out TextMeshProUGUI label);
                b.GetComponent<Image>().sprite = Gal("Gal2_Tab_Idle");
                Loc(label, tabDefs[i].Item3);
                tabs[i] = new LeaderboardPanelView.Tab { Category = tabDefs[i].Item1, Button = b, Background = b.GetComponent<Image>(), Label = label };
            }

            // pages
            RectTransform personal = Stretch(Node(w, "PersonalPage"), 0f, 0f, 0f, 310f);
            BuildPersonalPage(personal, out CommanderCardView commander, out TextMeshProUGUI podiumTitle, out LeaderboardPodiumView personalPodium,
                out LeaderboardRecycledList personalList, out TextMeshProUGUI listTitle, out GameObject personalEmpty, out TextMeshProUGUI personalEmptyText);
            RectTransform global = Stretch(Node(w, "GlobalPage"), 0f, 0f, 0f, 310f);
            BuildGlobalPage(global, out GlobalRefs g);
            global.gameObject.SetActive(false);
            RectTransform seasonPage = Stretch(Node(w, "SeasonPage"), 0f, 0f, 0f, 310f);
            BuildSeasonPage(seasonPage, ref g);
            seasonPage.gameObject.SetActive(false);

            // help overlay
            RectTransform helpRoot = Stretch(Node(w, "Help"));
            Image helpDim = Image(helpRoot, "Dim", Kit("Kit_Vignette"), new Color(0f, 0f, 0f, 0.7f), false, true);
            Stretch(helpDim.rectTransform);
            helpDim.preserveAspect = false;
            Image helpPanel = Image(helpRoot, "Panel", Gal("Gal2_Window"), null, true, true);
            Center(helpPanel.rectTransform, new Vector2(0f, 20f), new Vector2(880f, 1300f));
            TextMeshProUGUI helpText = Text(helpPanel.transform, "Text", "...", 29f, MainText, TextAlignmentOptions.TopLeft, "Fredoka_Subtitle", false);
            Stretch(helpText.rectTransform, 56f, 150f, 56f, 56f);
            helpText.richText = true;
            Button helpClose = SmallButton(helpPanel.transform, "GotIt", "Kit_Button_Green", "GOT IT", 34f, Vector2.zero, new Vector2(260f, 90f), "common.gotit");
            Place((RectTransform)helpClose.transform, new Vector2(0.5f, 0f), new Vector2(0f, 84f), new Vector2(260f, 90f));
            helpRoot.gameObject.SetActive(false);

            LeaderboardProfilePopupView profile = BuildProfilePopup(p.Root);
            LevelHistoryPopupView history = BuildHistoryPopup(p.Root);

            var view = p.Root.gameObject.AddComponent<LeaderboardPanelView>();
            var so = new SerializedObject(view);
            SerializedProperty tabArr = so.FindProperty("_tabs");
            tabArr.arraySize = tabs.Length;
            for (int i = 0; i < tabs.Length; i++)
            {
                SerializedProperty t = tabArr.GetArrayElementAtIndex(i);
                t.FindPropertyRelative("Category").enumValueIndex = (int)tabs[i].Category;
                t.FindPropertyRelative("Button").objectReferenceValue = tabs[i].Button;
                t.FindPropertyRelative("Background").objectReferenceValue = tabs[i].Background;
                t.FindPropertyRelative("Label").objectReferenceValue = tabs[i].Label;
            }

            so.FindProperty("_tierNames").arraySize = 0; // UI 8.0: tier names live in the SEASON RANKS gallery
            so.ApplyModifiedPropertiesWithoutUndo();
            W(view, ("_modal", p.Modal), ("_closeButton", p.Close), ("_helpButton", help), ("_refreshButton", refresh), ("_trophyRing", ring.rectTransform),
                ("_connectionText", connection), ("_connectionDot", dot), ("_tabActive", Gal("Gal2_Tab_Active")), ("_tabIdle", Gal("Gal2_Tab_Idle")),
                ("_personalRoot", personal.gameObject), ("_commander", commander), ("_personalPodiumTitle", podiumTitle), ("_personalPodium", personalPodium),
                ("_personalList", personalList), ("_personalListTitle", listTitle), ("_personalEmpty", personalEmpty), ("_personalEmptyText", personalEmptyText),
                ("_globalRoot", global.gameObject), ("_networkCard", g.NetworkCard), ("_networkTitle", g.NetworkTitle), ("_networkMessage", g.NetworkMessage),
                ("_radarSweep", g.Sweep), ("_spinner", g.Spinner), ("_retryButton", g.Retry), ("_seasonTitle", (Object)null), ("_seasonMessage", (Object)null), ("_seasonGallery", g.Gallery),
                ("_onlineRoot", g.OnlineRoot), ("_globalPodium", g.Podium), ("_globalList", g.List), ("_stickyRoot", g.StickyRoot), ("_stickyButton", g.StickyButton),
                ("_stickyRank", g.StickyRank), ("_stickyAvatar", g.StickyAvatar), ("_stickyName", g.StickyName), ("_stickyDetail", g.StickyDetail), ("_stickyScore", g.StickyScore),
                ("_helpRoot", helpRoot.gameObject), ("_helpText", helpText), ("_helpClose", helpClose), ("_profilePopup", profile), ("_historyPopup", history),
                ("_seasonRoot", seasonPage.gameObject), ("_syncText", g.SyncText), ("_refreshLabel", refreshLabel), ("_globalListGroup", g.ListGroup), ("_networkOfflineIcon", g.OfflineIcon));
            BuildAllianceInto(view, p.Root, w); // GALACTIC ALLIANCE popup + Friends-tab button (GalacticMenuBuilder.Alliance)
            BuildSeasonExtrasInto(view, p.Root, w); // season rewards / legacy / dossier / rank ascension (GalacticMenuBuilder.Season)
            return view;
        }

        // ------------------------------------------------------------------ GALACTIC UI 8.0 layout
        // Type scale (canvas units, 1080 x 1920 reference): screen title 52, section 28, card title 30-40,
        // primary score 40-58, metadata 22-26. One thumbnail system (4:3 map frame / square avatar frame, rounded mask,
        // aspect kept by SpriteAspectEnvelope), one medal size per context, 10-14 px card padding.

        private const float RowHeight = 124f;
        private const float RowSpacing = 10f;
        private static readonly Vector2 RowMapThumb = new Vector2(120f, 90f);
        private static readonly Vector2 RowAvatarThumb = new Vector2(96f, 96f);

        /// <summary>Deep navy ink for text ON the light gold / silver / bronze platforms (white or gold text washed out there).</summary>
        private static readonly Color PodiumInk = new Color(0.055f, 0.137f, 0.278f, 1f);

        private static void BuildPersonalPage(RectTransform page, out CommanderCardView commander, out TextMeshProUGUI podiumTitle, out LeaderboardPodiumView podium,
            out LeaderboardRecycledList list, out TextMeshProUGUI listTitle, out GameObject empty, out TextMeshProUGUI emptyText)
        {
            // ---- player summary (avatar, name, two achievement lines, the local campaign score)
            Image card = Image(page, "CommanderCard", Gal("Gal2_Card_Active"), null, true, true);
            Place(card.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -125f), new Vector2(948f, 210f));
            var cardButton = card.gameObject.AddComponent<Button>();
            cardButton.transition = Selectable.Transition.None;
            Image cRing = Image(card.transform, "Ring", Gal("Gal2_RingTrack"), new Color(0.3f, 0.86f, 1f, 0.55f), false);
            Center(cRing.rectTransform, new Vector2(-366f, 0f), new Vector2(184f, 184f));
            Image cFrame = Image(card.transform, "AvatarFrame", Art(AvatarFrame), null, false);
            Center(cFrame.rectTransform, new Vector2(-366f, 0f), new Vector2(140f, 140f));
            Image cAvatar = Image(cFrame.transform, "Avatar", Art(AvatarArt), null, false);
            Center(cAvatar.rectTransform, Vector2.zero, new Vector2(116f, 116f));
            // text column x -260..150; EDIT at 105; score block 220..440 - long names shrink, then ellipsize
            TextMeshProUGUI cName = Label(card.transform, "Name", "Commander", 40f, MainText, TextAlignmentOptions.Left, new Vector2(-110f, 58f), new Vector2(300f, 50f), "Fredoka_Title");
            FitSingleLine(cName, 26f);
            Button edit = SmallButton(card.transform, "Edit", "Kit_Button_Blue", "EDIT", 20f, new Vector2(102f, 58f), new Vector2(92f, 46f), "rank.edit");
            TextMeshProUGUI level = Label(card.transform, "Level", "Level 4 cleared", 26f, MainText, TextAlignmentOptions.Left, new Vector2(-55f, 12f), new Vector2(410f, 34f), "Fredoka_HUD");
            FitSingleLine(level, 20f);
            TextMeshProUGUI perfect = Label(card.transform, "Perfect", "1 Perfect Clears", 24f, Green2, TextAlignmentOptions.Left, new Vector2(-55f, -24f), new Vector2(410f, 32f), "Fredoka_HUD");
            FitSingleLine(perfect, 18f);
            TextMeshProUGUI best = Label(card.transform, "Best", "Best: Level 4", 22f, SubText, TextAlignmentOptions.Left, new Vector2(-55f, -62f), new Vector2(410f, 30f), "Fredoka_SmallLabel");
            FitSingleLine(best, 16f);
            TextMeshProUGUI scoreLabel = Label(card.transform, "ScoreLabel", "LOCAL CAMPAIGN", 20f, Holo, TextAlignmentOptions.Center, new Vector2(334f, 50f), new Vector2(220f, 28f), "Fredoka_SmallLabel");
            FitSingleLine(scoreLabel, 14f);
            TextMeshProUGUI score = Label(card.transform, "Score", "0", 56f, Gold, TextAlignmentOptions.Center, new Vector2(334f, 2f), new Vector2(220f, 66f), "Fredoka_Title");
            FitSingleLine(score, 32f);
            Image visDot = Image(card.transform, "VisDot", Kit("Kit_Dot"), Green, false);
            Center(visDot.rectTransform, new Vector2(282f, -54f), new Vector2(16f, 16f));
            TextMeshProUGUI vis = Label(card.transform, "Visibility", "PUBLIC", 20f, SubText, TextAlignmentOptions.Left, new Vector2(354f, -54f), new Vector2(128f, 28f), "Fredoka_SmallLabel");
            FitSingleLine(vis, 14f);
            commander = card.gameObject.AddComponent<CommanderCardView>();
            W(commander, ("_button", cardButton), ("_editButton", edit), ("_avatar", cAvatar), ("_name", cName), ("_visibility", vis), ("_visibilityDot", visDot),
                ("_score", score), ("_scoreLabel", scoreLabel), ("_level", level), ("_perfect", perfect), ("_best", best), ("_ring", cRing.rectTransform));

            // ---- top 3 personal records (2 - 1 - 3)
            podiumTitle = TopLabel(page, "PodiumTitle", "TOP 3 PERSONAL RECORDS", 28f, Holo, TextAlignmentOptions.Center, new Vector2(0f, -262f), new Vector2(900f, 38f), "Fredoka_Title");
            FitSingleLine(podiumTitle, 20f);
            podium = BuildPodium(page, new Vector2(0f, -490f), true);

            // ---- level records
            listTitle = TopLabel(page, "ListTitle", "YOUR LEVEL RECORDS", 24f, Green2, TextAlignmentOptions.Left, new Vector2(-200f, -722f), new Vector2(520f, 34f), "Fredoka_HUD");
            FitSingleLine(listTitle, 18f);
            list = BuildList(page, 26f, 30f, 750f, true, out _);

            Image emptyCard = Image(page, "Empty", Gal("Gal2_Plate"));
            Place(emptyCard.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -520f), new Vector2(900f, 420f));
            Image eIcon = Image(emptyCard.transform, "Icon", Gal("Gal_Trophy"), new Color(1f, 1f, 1f, 0.8f), false);
            Center(eIcon.rectTransform, new Vector2(0f, 90f), new Vector2(150f, 150f));
            emptyText = Label(emptyCard.transform, "Text", "No records yet", 30f, MainText, TextAlignmentOptions.Center, new Vector2(0f, -70f), new Vector2(820f, 140f), "Fredoka_Subtitle");
            empty = emptyCard.gameObject;
            empty.SetActive(false);
        }

        private struct GlobalRefs
        {
            public GameObject NetworkCard, OnlineRoot, StickyRoot, OfflineIcon;
            public TextMeshProUGUI NetworkTitle, NetworkMessage, StickyRank, StickyName, StickyDetail, StickyScore, SyncText;
            public CanvasGroup ListGroup;
            public RectTransform Sweep, Spinner;
            public Button Retry, StickyButton;
            public LeaderboardPodiumView Podium;
            public LeaderboardRecycledList List;
            public Image StickyAvatar;
            public SeasonTierGalleryView Gallery;
        }

        private static void BuildGlobalPage(RectTransform page, out GlobalRefs g)
        {
            g = new GlobalRefs();
            Image net = Image(page, "NetworkCard", Gal("Gal2_Plate"));
            Place(net.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -300f), new Vector2(948f, 560f));
            Image radar = Image(net.transform, "Radar", Gal("Gal2_Radar"), null, false);
            Center(radar.rectTransform, new Vector2(0f, 110f), new Vector2(280f, 280f));
            Image sweep = Image(net.transform, "Sweep", Gal("Gal2_RadarSweep"), null, false);
            Center(sweep.rectTransform, new Vector2(0f, 110f), new Vector2(280f, 280f));
            Image off = Image(net.transform, "Offline", Gal("Gal_Offline"), new Color(1f, 1f, 1f, 0.9f), false);
            Center(off.rectTransform, new Vector2(0f, 110f), new Vector2(110f, 110f));
            Image spinner = Image(net.transform, "Spinner", Gal("Gal_Spinner"), Holo, false);
            Center(spinner.rectTransform, new Vector2(0f, 110f), new Vector2(150f, 150f));
            g.NetworkTitle = Label(net.transform, "Title", "GLOBAL NETWORK NOT CONNECTED", 40f, new Color(1f, 0.45f, 0.5f, 1f), TextAlignmentOptions.Center, new Vector2(0f, -70f), new Vector2(880f, 56f), "Fredoka_Title");
            FitSingleLine(g.NetworkTitle, 26f);
            g.NetworkMessage = Label(net.transform, "Message", "...", 27f, SubText, TextAlignmentOptions.Center, new Vector2(0f, -170f), new Vector2(860f, 140f), "Fredoka_Subtitle");
            g.Retry = SmallButton(net.transform, "Retry", "Kit_Button_Green", "RETRY", 30f, new Vector2(0f, -212f), new Vector2(240f, 80f), "common.retry");
            g.NetworkCard = net.gameObject;
            g.OfflineIcon = off.gameObject;
            g.Sweep = sweep.rectTransform;
            g.Spinner = spinner.rectTransform;

            // online board (real Unity Leaderboards data only). Sync line: LIVE / SYNCING / NOT LIVE + time.
            RectTransform online = Stretch(Node(page, "Online"));
            g.SyncText = TopLabel(online, "SyncLine", "LIVE  -  SYNCED 00:00  -  TOP 100", 24f, Green2, TextAlignmentOptions.Center, new Vector2(0f, -24f), new Vector2(900f, 34f), "Fredoka_SmallLabel");
            FitSingleLine(g.SyncText, 18f);
            g.Podium = BuildPodium(online, new Vector2(0f, -248f), false);
            g.List = BuildList(online, 26f, 190f, 466f, false, out _);
            g.ListGroup = g.List.gameObject.AddComponent<CanvasGroup>();
            // Sticky "you" bar sits on the page (not under Online) so it can also show UNRANKED on an empty board.
            Image sticky = Image(page, "StickyPlayer", Gal("Gal2_Card_Done"), null, true, true);
            Place(sticky.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 104f), new Vector2(948f, 150f));
            g.StickyButton = sticky.gameObject.AddComponent<Button>();
            g.StickyRank = Label(sticky.transform, "Rank", "-", 44f, White, TextAlignmentOptions.Center, new Vector2(-400f, 0f), new Vector2(110f, 60f), "Fredoka_Title");
            FitSingleLine(g.StickyRank, 26f);
            Image sFrame = Image(sticky.transform, "AvatarFrame", Art(AvatarFrame), null, false);
            Center(sFrame.rectTransform, new Vector2(-290f, 0f), new Vector2(108f, 108f));
            g.StickyAvatar = Image(sFrame.transform, "Avatar", Art(AvatarArt), null, false);
            Center(g.StickyAvatar.rectTransform, Vector2.zero, new Vector2(88f, 88f));
            g.StickyName = Label(sticky.transform, "Name", "Commander", 36f, White, TextAlignmentOptions.Left, new Vector2(-30f, 22f), new Vector2(400f, 46f), "Fredoka_HUD");
            FitSingleLine(g.StickyName, 24f);
            g.StickyDetail = Label(sticky.transform, "Detail", "", 22f, SubText, TextAlignmentOptions.Left, new Vector2(-30f, -24f), new Vector2(400f, 40f), "Fredoka_SmallLabel");
            FitSingleLine(g.StickyDetail, 16f);
            g.StickyScore = Label(sticky.transform, "Score", "0", 42f, Gold, TextAlignmentOptions.Right, new Vector2(330f, 0f), new Vector2(230f, 60f), "Fredoka_Title");
            FitSingleLine(g.StickyScore, 26f);
            g.StickyRoot = sticky.gameObject;
            g.OnlineRoot = online.gameObject;
            online.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ SEASON page: hero + SEASON RANKS gallery

        private static readonly Color SeasonPurple = new Color(0.65f, 0.46f, 1f, 1f);

        /// <summary>Season hero (state from the server answer only) and the tier gallery: snap carousel of the seven
        /// badges + a detail panel. Used for every non-live state and, on a live season, behind the RANKS button.</summary>
        private static void BuildSeasonPage(RectTransform page, ref GlobalRefs g)
        {
            // ---- hero
            Image hero = Image(page, "SeasonHero", Gal("Gal2_Plate"));
            Place(hero.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -260f), new Vector2(948f, 480f));
            var heroGroup = hero.gameObject.AddComponent<CanvasGroup>();
            Image rays = Image(hero.transform, "Rays", Kit("Kit_Rays"), new Color(SeasonPurple.r, SeasonPurple.g, SeasonPurple.b, 0.16f), false);
            Center(rays.rectTransform, new Vector2(0f, 92f), new Vector2(400f, 400f));
            Image halo = Image(hero.transform, "Halo", Kit("Kit_Glow"), new Color(SeasonPurple.r, SeasonPurple.g, SeasonPurple.b, 0.3f), false);
            Center(halo.rectTransform, new Vector2(0f, 92f), new Vector2(330f, 330f));
            Image ring = Image(hero.transform, "Ring", Gal("Gal2_RingTrack"), new Color(SeasonPurple.r, SeasonPurple.g, SeasonPurple.b, 0.75f), false);
            Center(ring.rectTransform, new Vector2(0f, 92f), new Vector2(256f, 256f));
            Image emblem = Image(hero.transform, "Emblem", Gal("Tier_6"), null, false);
            Center(emblem.rectTransform, new Vector2(0f, 92f), new Vector2(210f, 210f));
            TextMeshProUGUI title = Label(hero.transform, "Title", "GALACTIC SEASONS", 38f, MainText, TextAlignmentOptions.Center, new Vector2(0f, -60f), new Vector2(880f, 52f), "Fredoka_Title");
            FitSingleLine(title, 26f);
            Image pill = Image(hero.transform, "StatusPill", Gal("Gal2_Pill"), new Color(1f, 1f, 1f, 0.9f));
            Center(pill.rectTransform, new Vector2(0f, -116f), new Vector2(620f, 54f));
            Image dot = Image(pill.transform, "Dot", Kit("Kit_Dot"), SeasonPurple, false);
            Center(dot.rectTransform, new Vector2(-282f, 0f), new Vector2(18f, 18f));
            TextMeshProUGUI status = Label(pill.transform, "Status", "SYNCING...", 24f, new Color(0.66f, 0.94f, 1f, 1f), TextAlignmentOptions.Center, new Vector2(10f, 0f), new Vector2(540f, 40f), "Fredoka_HUD");
            FitSingleLine(status, 16f);
            TextMeshProUGUI message = Label(hero.transform, "Message", string.Empty, 24f, SubText, TextAlignmentOptions.Center, new Vector2(0f, -182f), new Vector2(860f, 70f), "Fredoka_SmallLabel");
            message.textWrappingMode = TextWrappingModes.Normal;
            message.enableAutoSizing = true;
            message.fontSizeMax = 24f;
            message.fontSizeMin = 18f;

            // ---- SEASON RANKS
            TextMeshProUGUI section = TopLabel(page, "RanksTitle", "SEASON RANKS", 28f, Holo, TextAlignmentOptions.Center, new Vector2(0f, -542f), new Vector2(900f, 38f), "Fredoka_Title");
            FitSingleLine(section, 20f);

            const float cardW = 180f, cardH = 286f, gap = 18f;
            Image well = Image(page, "TierCarousel", Kit("Kit_PanelInsetDark"), new Color(1f, 1f, 1f, 0.55f));
            Place(well.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -735f), new Vector2(948f, 330f));
            RectTransform viewport = Stretch(Node(well.transform, "Viewport"), 6f, 6f, 6f, 6f);
            viewport.gameObject.AddComponent<RectMask2D>();
            Image hit = viewport.gameObject.AddComponent<Image>(); // drag surface
            hit.color = new Color(0f, 0f, 0f, 0f);
            float viewportW = 948f - 12f;
            float pad = (viewportW - cardW) * 0.5f;
            RectTransform content = Node(viewport, "Content");
            content.anchorMin = content.anchorMax = new Vector2(0f, 0.5f);
            content.pivot = new Vector2(0f, 0.5f);
            content.sizeDelta = new Vector2(pad * 2f + 7f * cardW + 6f * gap, cardH + 20f);
            content.anchoredPosition = Vector2.zero;
            var scroll = well.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = true;
            scroll.vertical = false;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.inertia = false;
            scroll.scrollSensitivity = 30f;

            var cards = new SeasonTierGalleryView.Card[7];
            for (int i = 0; i < 7; i++)
            {
                var tier = (AlienDefense.Leaderboards.SeasonRankTier)(i + 1);
                Color tint = SeasonTierGalleryView.TierColor(tier);
                RectTransform root = Node(content, "Tier_" + (i + 1));
                root.anchorMin = root.anchorMax = new Vector2(0f, 0.5f);
                root.pivot = new Vector2(0.5f, 0.5f);
                root.anchoredPosition = new Vector2(pad + i * (cardW + gap) + cardW * 0.5f, 0f);
                root.sizeDelta = new Vector2(cardW, cardH);
                Image bg = Image(root, "Card", Gal("Gal2_Card"), Color.white, true, true);
                Stretch(bg.rectTransform);
                var button = bg.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                Image glow = Image(root, "Glow", Kit("Kit_Glow"), new Color(tint.r, tint.g, tint.b, 0f), false);
                Center(glow.rectTransform, new Vector2(0f, 34f), new Vector2(236f, 236f));
                Image accent = null;
                if (tier == AlienDefense.Leaderboards.SeasonRankTier.GalacticElite)
                {
                    accent = Image(root, "EnergyRing", Gal("Tier_Arc"), new Color(tint.r, tint.g, tint.b, 0.55f), false);
                    Center(accent.rectTransform, new Vector2(0f, 34f), new Vector2(178f, 178f));
                }
                else if (tier == AlienDefense.Leaderboards.SeasonRankTier.CosmicLegend)
                {
                    accent = Image(root, "LegendGlow", Kit("Kit_Glow"), new Color(tint.r, tint.g, tint.b, 0.35f), false);
                    Center(accent.rectTransform, new Vector2(0f, 34f), new Vector2(210f, 210f));
                }

                Image icon = Image(root, "Icon", Gal("Tier_" + (i + 1)), Color.white, false);
                Center(icon.rectTransform, new Vector2(0f, 34f), new Vector2(156f, 156f));
                if (tier == AlienDefense.Leaderboards.SeasonRankTier.Diamond)
                {
                    // shimmer streak over the crystal, masked by the card's RectMask
                    RectTransform shimmerMask = Center(Node(root, "ShimmerMask"), new Vector2(0f, 34f), new Vector2(150f, 150f));
                    shimmerMask.gameObject.AddComponent<RectMask2D>();
                    accent = Image(shimmerMask, "Shimmer", Gal("Tier_Sweep"), new Color(1f, 1f, 1f, 0f), false);
                    Center(accent.rectTransform, new Vector2(-90f, 10f), new Vector2(36f, 190f));
                    accent.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -20f);
                }

                TextMeshProUGUI name = Label(root, "Name", SeasonScreenModel.ShortName(tier), 24f, SubText, TextAlignmentOptions.Center, new Vector2(0f, -98f), new Vector2(170f, 34f), "Fredoka_HUD");
                FitSingleLine(name, 16f);
                Image you = Image(root, "YouTag", Kit("Kit_Ribbon"), Green);
                Center(you.rectTransform, new Vector2(0f, -128f), new Vector2(120f, 30f));
                Label(you.transform, "Text", "YOU", 18f, White, TextAlignmentOptions.Center, new Vector2(0f, 2f), new Vector2(110f, 26f), "Fredoka_Button");
                you.gameObject.SetActive(false);
                cards[i] = new SeasonTierGalleryView.Card { Root = root, Button = button, Background = bg, Icon = icon, Glow = glow, Name = name, YouTag = you.gameObject, Accent = accent };
            }

            Image sweep = Image(content, "SelectSweep", Gal("Tier_Sweep"), new Color(1f, 1f, 1f, 0.55f), false);
            Center(sweep.rectTransform, Vector2.zero, new Vector2(56f, 260f));
            sweep.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -18f);
            sweep.gameObject.SetActive(false);

            // ---- detail of the selected tier
            Image detail = Image(page, "TierDetail", Gal("Gal2_Card"));
            Place(detail.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -1050f), new Vector2(948f, 230f));
            var detailGroup = detail.gameObject.AddComponent<CanvasGroup>();
            Image dIcon = Image(detail.transform, "Icon", Gal("Tier_1"), null, false);
            Center(dIcon.rectTransform, new Vector2(-370f, 0f), new Vector2(150f, 150f));
            TextMeshProUGUI dName = Label(detail.transform, "Name", "BRONZE COMMANDER", 36f, Gold, TextAlignmentOptions.Left, new Vector2(80f, 58f), new Vector2(700f, 48f), "Fredoka_Title");
            FitSingleLine(dName, 24f);
            TextMeshProUGUI dReq = Label(detail.transform, "Requirement", "Reach 1,000 season points", 26f, MainText, TextAlignmentOptions.Left, new Vector2(80f, 8f), new Vector2(700f, 38f), "Fredoka_HUD");
            FitSingleLine(dReq, 18f);
            TextMeshProUGUI dState = Label(detail.transform, "State", "", 22f, Green2, TextAlignmentOptions.Left, new Vector2(80f, -44f), new Vector2(700f, 32f), "Fredoka_HUD");
            FitSingleLine(dState, 16f);

            TextMeshProUGUI note = TopLabel(page, "Note", "Galactic Elite and Cosmic Legend are positions on the season board - final when the season ends.", 22f, SubText,
                TextAlignmentOptions.Center, new Vector2(0f, -1222f), new Vector2(900f, 64f), "Fredoka_SmallLabel");
            note.textWrappingMode = TextWrappingModes.Normal;

            var gallery = well.gameObject.AddComponent<SeasonTierGalleryView>();
            var so = new SerializedObject(gallery);
            SerializedProperty arr = so.FindProperty("_cards");
            arr.arraySize = cards.Length;
            for (int i = 0; i < cards.Length; i++)
            {
                SerializedProperty c = arr.GetArrayElementAtIndex(i);
                c.FindPropertyRelative("Root").objectReferenceValue = cards[i].Root;
                c.FindPropertyRelative("Button").objectReferenceValue = cards[i].Button;
                c.FindPropertyRelative("Background").objectReferenceValue = cards[i].Background;
                c.FindPropertyRelative("Icon").objectReferenceValue = cards[i].Icon;
                c.FindPropertyRelative("Glow").objectReferenceValue = cards[i].Glow;
                c.FindPropertyRelative("Name").objectReferenceValue = cards[i].Name;
                c.FindPropertyRelative("YouTag").objectReferenceValue = cards[i].YouTag;
                c.FindPropertyRelative("Accent").objectReferenceValue = cards[i].Accent;
            }

            SerializedProperty icons = so.FindProperty("_tierIcons");
            icons.arraySize = 8;
            for (int i = 1; i <= 7; i++) icons.GetArrayElementAtIndex(i).objectReferenceValue = Gal("Tier_" + i);
            so.ApplyModifiedPropertiesWithoutUndo();
            W(gallery, ("_heroGroup", heroGroup), ("_heroRing", ring.rectTransform), ("_heroRingImage", ring), ("_heroRays", rays.rectTransform), ("_heroEmblem", emblem),
                ("_heroTitle", title), ("_heroStatus", status), ("_heroStatusDot", dot), ("_heroMessage", message),
                ("_scroll", scroll), ("_content", content), ("_cardIdle", Gal("Gal2_Card")), ("_cardSelected", Gal("Gal2_Card_Active")), ("_sweep", sweep.rectTransform),
                ("_detailGroup", detailGroup), ("_detailIcon", dIcon), ("_detailName", dName), ("_detailRequirement", dReq), ("_detailState", dState), ("_sectionTitle", section));
            g.Gallery = gallery;
        }

        private static LeaderboardRecycledList BuildList(RectTransform page, float sides, float bottom, float top, bool mapThumbs, out Image well)
        {
            well = Image(page, "ListWell", Kit("Kit_PanelInsetDark"), new Color(1f, 1f, 1f, 0.75f));
            Stretch(well.rectTransform, sides, bottom, sides, top);
            RectTransform viewport = Stretch(Node(well.transform, "Viewport"), 8f, 10f, 8f, 10f);
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0f);
            RectTransform content = ContentNode(viewport, "Content");
            var scroll = well.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 40f;
            scroll.decelerationRate = 0.12f;
            LeaderboardRowView row = BuildRow(content, mapThumbs);
            var list = well.gameObject.AddComponent<LeaderboardRecycledList>();
            W(list, ("_scroll", scroll), ("_content", content), ("_template", row));
            WFloat(list, "_rowHeight", RowHeight);
            WFloat(list, "_spacing", RowSpacing);
            row.gameObject.SetActive(false);
            return list;
        }

        /// <summary>Thumbnail: rounded frame + mask + art. Maps keep their own aspect and cover the 4:3 frame (no
        /// stretch, even trim); avatars sit whole in a square frame.</summary>
        private static Image Thumbnail(Transform parent, string name, Vector2 pos, Vector2 size, bool map, bool raycast)
        {
            Image frame = Image(parent, name, Gal("Gal3_ThumbFrame"), Color.white, true, false);
            Center(frame.rectTransform, pos, size);
            Image maskImage = Image(frame.transform, "Mask", Gal("Gal3_ThumbMask"), Color.white, true, false);
            Stretch(maskImage.rectTransform, 5f, 5f, 5f, 5f);
            maskImage.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            Image art = Image(maskImage.transform, map ? "Map" : "Avatar", Art(AvatarArt), Color.white, false, raycast);
            Stretch(art.rectTransform);
            if (map)
            {
                art.gameObject.AddComponent<AspectRatioFitter>();
                art.gameObject.AddComponent<SpriteAspectEnvelope>();
            }
            else
            {
                art.preserveAspect = true;
            }

            Image rim = Image(frame.transform, "Rim", Gal("Gal3_ThumbRim"), new Color(0.6f, 0.92f, 1f, 0.9f), true, false);
            Stretch(rim.rectTransform);
            return art;
        }

        private static LeaderboardRowView BuildRow(RectTransform content, bool mapThumbs)
        {
            Image bg = Image(content, "RowTemplate", Gal("Gal_Row_Standard"), null, true, true);
            RectTransform row = bg.rectTransform;
            row.anchorMin = row.anchorMax = new Vector2(0.5f, 1f);
            row.pivot = new Vector2(0.5f, 1f);
            row.sizeDelta = new Vector2(904f, RowHeight);
            var button = bg.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            // LEFT: rank / medal + thumbnail; CENTRE: name + one line; RIGHT: score (+ record badge)
            TextMeshProUGUI rank = Label(row, "Rank", "4", 42f, White, TextAlignmentOptions.Center, new Vector2(-404f, 0f), new Vector2(84f, 56f), "Fredoka_Title");
            FitSingleLine(rank, 24f);
            Image medal = Image(row, "Medal", Gal("Gal_Medal_Gold"), null, false);
            Center(medal.rectTransform, new Vector2(-404f, 0f), new Vector2(64f, 64f));
            Vector2 thumbSize = mapThumbs ? RowMapThumb : RowAvatarThumb;
            Image avatar = Thumbnail(row, "Thumb", new Vector2(-296f, 0f), thumbSize, mapThumbs, false);
            TextMeshProUGUI name = Label(row, "Name", "Level 1 - First Contact", 30f, White, TextAlignmentOptions.Left, new Vector2(-22f, 20f), new Vector2(404f, 40f), "Fredoka_HUD");
            FitSingleLine(name, 22f);
            TextMeshProUGUI detail = Label(row, "Detail", "Perfect Clear  -  22 wins", 24f, SubText, TextAlignmentOptions.Left, new Vector2(-22f, -20f), new Vector2(404f, 34f), "Fredoka_SmallLabel");
            FitSingleLine(detail, 17f);
            TextMeshProUGUI extra = Label(row, "Extra", string.Empty, 18f, Green2, TextAlignmentOptions.Left, new Vector2(-22f, -46f), new Vector2(404f, 24f), "Fredoka_SmallLabel");
            FitSingleLine(extra, 14f);
            extra.gameObject.SetActive(false);
            Image badge = Image(row, "Badge", Gal("Ic_Perfect"), null, false);
            Center(badge.rectTransform, new Vector2(216f, 0f), new Vector2(48f, 48f));
            TextMeshProUGUI score = Label(row, "Score", "0", 40f, Gold, TextAlignmentOptions.Right, new Vector2(332f, 0f), new Vector2(180f, 52f), "Fredoka_Title");
            FitSingleLine(score, 26f);
            TextMeshProUGUI change = Label(row, "RankChange", "+2", 20f, Green2, TextAlignmentOptions.Right, new Vector2(376f, -36f), new Vector2(120f, 26f), "Fredoka_SmallLabel");
            Image newTag = Image(row, "NewRecord", Kit("Kit_Ribbon"), Epic);
            Center(newTag.rectTransform, new Vector2(340f, 44f), new Vector2(150f, 32f));
            Label(newTag.transform, "Text", "NEW RECORD", 16f, White, TextAlignmentOptions.Center, new Vector2(0f, 2f), new Vector2(140f, 28f), "Fredoka_Button", "rank.newrecord");
            newTag.gameObject.SetActive(false);

            var view = bg.gameObject.AddComponent<LeaderboardRowView>();
            W(view, ("_button", button), ("_background", bg), ("_rankText", rank), ("_medal", medal), ("_avatar", avatar), ("_name", name), ("_detail", detail),
                ("_score", score), ("_badge", badge), ("_rankChange", change), ("_extra", extra), ("_newTag", newTag.gameObject),
                ("_rowGold", Gal("Gal_Row_Gold")), ("_rowSilver", Gal("Gal_Row_Silver")), ("_rowBronze", Gal("Gal_Row_Bronze")), ("_rowTop10", Gal("Gal_Row_Top10")),
                ("_rowStandard", Gal("Gal_Row_Standard")), ("_rowCurrent", Gal("Gal_Row_Current")),
                ("_medalGold", Gal("Gal_Medal_Gold")), ("_medalSilver", Gal("Gal_Medal_Silver")), ("_medalBronze", Gal("Gal_Medal_Bronze")));
            return view;
        }

        /// <summary>Podium 2 - 1 - 3 (winner in the middle, a little higher). Each place: medal on the platform edge, a
        /// compact thumbnail (personal: 4:3 map, global: square avatar), short name, score. Gold gets a soft glow, the
        /// crown and four sparkles - nothing else. Fits a 948 x 400 box; never overlaps the summary or the list.</summary>
        private static LeaderboardPodiumView BuildPodium(RectTransform parent, Vector2 topAnchoredCentre, bool thumbnails)
        {
            RectTransform root = Node(parent, thumbnails ? "PersonalPodium" : "GlobalPodium");
            Place(root, new Vector2(0.5f, 1f), topAnchoredCentre, new Vector2(948f, 400f));
            Image rays = Image(root, "Rays", Kit("Kit_Rays"), new Color(1f, 0.85f, 0.35f, 0.12f), false);
            Center(rays.rectTransform, new Vector2(0f, 56f), new Vector2(430f, 430f));
            Image baseRing = Image(root, "BaseRing", Gal("Gal2_RingTrack"), new Color(1f, 0.85f, 0.35f, 0.3f), false);
            Center(baseRing.rectTransform, new Vector2(0f, -186f), new Vector2(720f, 60f));
            baseRing.preserveAspect = false;
            float[] xs = { 0f, -296f, 296f };
            float[] widths = { 270f, 236f, 236f };
            float[] platformH = { 156f, 128f, 112f };
            string[] platforms = { "Gal_Podium_Gold", "Gal_Podium_Silver", "Gal_Podium_Bronze" };
            string[] medals = { "Gal_Medal_Gold", "Gal_Medal_Silver", "Gal_Medal_Bronze" };
            Vector2[] thumbs = thumbnails
                ? new[] { new Vector2(176f, 132f), new Vector2(148f, 111f), new Vector2(148f, 111f) }
                : new[] { new Vector2(140f, 140f), new Vector2(118f, 118f), new Vector2(118f, 118f) };
            var slots = new LeaderboardPodiumView.Slot[3];
            RectTransform crown = null;
            float goldArtY = 0f;
            for (int i = 0; i < 3; i++)
            {
                RectTransform col = Node(root, "Place_" + (i + 1));
                col.anchorMin = col.anchorMax = new Vector2(0.5f, 0.5f);
                col.pivot = new Vector2(0.5f, 0f);
                col.anchoredPosition = new Vector2(xs[i], -200f);
                col.sizeDelta = new Vector2(widths[i], 400f);
                float h = platformH[i];
                float Bot(float y) => y - 200f;
                Image platform = Image(col, "Platform", Gal(platforms[i]));
                Center(platform.rectTransform, new Vector2(0f, Bot(h * 0.5f)), new Vector2(widths[i] - 10f, h));
                Image medal = Image(col, "Medal", Gal(medals[i]), null, false);
                Center(medal.rectTransform, new Vector2(0f, Bot(h)), new Vector2(i == 0 ? 60f : 52f, i == 0 ? 60f : 52f));
                RectTransform filled = Stretch(Node(col, "Filled"));
                float artY = h + 34f + thumbs[i].y * 0.5f;
                if (i == 0) goldArtY = artY;
                Image glow = Glow(filled, "Glow", i == 0 ? "Kit_GlowGold" : "Kit_Glow", new Vector2(0f, Bot(artY)), thumbs[i].x * 1.45f, false);
                glow.color = new Color(glow.color.r, glow.color.g, glow.color.b, i == 0 ? 0.35f : 0.18f);
                Image avatar = Thumbnail(filled, "Frame", new Vector2(0f, Bot(artY)), thumbs[i], thumbnails, true);
                var button = avatar.gameObject.AddComponent<Button>();
                button.targetGraphic = avatar;
                TextMeshProUGUI name = Label(filled, "Name", "LEVEL 4", i == 0 ? 26f : 24f, PodiumInk, TextAlignmentOptions.Center, new Vector2(0f, Bot(h - 53f)), new Vector2(widths[i] - 34f, 30f), "Fredoka_HUD");
                FitSingleLine(name, 16f);
                TextMeshProUGUI score = Label(filled, "Score", "0", i == 0 ? 36f : 30f, PodiumInk, TextAlignmentOptions.Center, new Vector2(0f, Bot(h - 85f)), new Vector2(widths[i] - 30f, 36f), "Fredoka_Title");
                FitSingleLine(score, 20f);
                TextMeshProUGUI detail = Label(filled, "Detail", "", 18f, SubText, TextAlignmentOptions.Center, new Vector2(0f, Bot(h - 118f)), new Vector2(widths[i] - 30f, 22f), "Fredoka_SmallLabel");
                detail.gameObject.SetActive(false); // the list + history popup carry the details; the podium stays clean
                RectTransform empty = Stretch(Node(col, "Empty"));
                Image ring = Image(empty, "Ring", Kit("Kit_Card_Locked"), new Color(1f, 1f, 1f, 0.35f));
                Center(ring.rectTransform, new Vector2(0f, Bot(artY)), thumbs[i] * 0.9f);
                // An empty podium place reads as an invitation, not a blank ("Open" looked like a button).
                TextMeshProUGUI awaiting = Label(empty, "Text", "AWAITING COMMANDER", 18f, new Color(PodiumInk.r, PodiumInk.g, PodiumInk.b, 0.75f), TextAlignmentOptions.Center, new Vector2(0f, Bot(h - 62f)), new Vector2(widths[i] - 36f, 30f), "Fredoka_SmallLabel", "rank.podium.open");
                FitSingleLine(awaiting, 12f);
                empty.gameObject.SetActive(false);
                if (i == 0)
                {
                    Image crownImg = Image(col, "Crown", Gal("Gal_Crown"), null, false);
                    Center(crownImg.rectTransform, new Vector2(0f, Bot(artY + thumbs[i].y * 0.5f + 28f)), new Vector2(76f, 76f));
                    crown = crownImg.rectTransform;
                }

                slots[i] = new LeaderboardPodiumView.Slot { Root = col, Button = button, Avatar = avatar, Name = name, Score = score, Detail = detail, Filled = filled.gameObject, Empty = empty.gameObject, Glow = glow };
            }

            RectTransform sparkles = Node(root, "Sparkles");
            Center(sparkles, new Vector2(0f, goldArtY - 200f), new Vector2(300f, 300f));
            for (int s = 0; s < 4; s++)
            {
                float a = s * Mathf.PI / 2f + Mathf.PI / 4f;
                Image sp = Image(sparkles, "Sparkle_" + s, Kit("Kit_Sparkle"), new Color(1f, 0.9f, 0.5f, 0.75f), false);
                Center(sp.rectTransform, new Vector2(Mathf.Cos(a) * 128f, Mathf.Sin(a) * 100f), Vector2.one * (s % 2 == 0 ? 24f : 16f));
            }

            sparkles.SetSiblingIndex(2);
            var view = root.gameObject.AddComponent<LeaderboardPodiumView>();
            var so = new SerializedObject(view);
            SerializedProperty arr = so.FindProperty("_slots");
            arr.arraySize = 3;
            for (int i = 0; i < 3; i++)
            {
                SerializedProperty s = arr.GetArrayElementAtIndex(i);
                s.FindPropertyRelative("Root").objectReferenceValue = slots[i].Root;
                s.FindPropertyRelative("Button").objectReferenceValue = slots[i].Button;
                s.FindPropertyRelative("Avatar").objectReferenceValue = slots[i].Avatar;
                s.FindPropertyRelative("Name").objectReferenceValue = slots[i].Name;
                s.FindPropertyRelative("Score").objectReferenceValue = slots[i].Score;
                s.FindPropertyRelative("Detail").objectReferenceValue = slots[i].Detail;
                s.FindPropertyRelative("Filled").objectReferenceValue = slots[i].Filled;
                s.FindPropertyRelative("Empty").objectReferenceValue = slots[i].Empty;
                s.FindPropertyRelative("Glow").objectReferenceValue = slots[i].Glow;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            W(view, ("_crown", crown), ("_sparkles", sparkles));
            return view;
        }

        private static LeaderboardProfilePopupView BuildProfilePopup(RectTransform popupRoot)
        {
            RectTransform root = Stretch(Node(popupRoot, "CommanderProfile"));
            Image dim = Image(root, "Dim", Kit("Kit_Vignette"), new Color(0f, 0f, 0f, 0.8f), false, true);
            Stretch(dim.rectTransform);
            dim.preserveAspect = false;
            var backdrop = dim.gameObject.AddComponent<Button>();
            backdrop.transition = Selectable.Transition.None;
            RectTransform safe = Stretch(Node(root, "SafeFrame"));
            safe.gameObject.AddComponent<SafeAreaFitter>();
            Image window = Image(safe, "Window", Gal("Gal2_Window"), null, true, true);
            Center(window.rectTransform, new Vector2(0f, -10f), new Vector2(940f, 1820f));
            Image header = Image(window.transform, "Header", Gal("Gal2_HeaderPlate"));
            Place(header.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(640f, 112f));
            Label(header.transform, "Title", "COMMANDER PROFILE", 42f, MainText, TextAlignmentOptions.Center, new Vector2(0f, 4f), new Vector2(580f, 70f), "Fredoka_Title", "rank.profile.title");
            Button close = CloseButton(window.transform, Vector2.zero);
            Place((RectTransform)close.transform, new Vector2(1f, 1f), new Vector2(-62f, -62f), new Vector2(96f, 96f));

            Image frame = Image(window.transform, "AvatarFrame", Art(AvatarFrame), null, false);
            Center(frame.rectTransform, new Vector2(0f, 650f), new Vector2(180f, 180f));
            Image avatar = Image(frame.transform, "Avatar", Art(AvatarArt), null, false);
            Center(avatar.rectTransform, Vector2.zero, new Vector2(150f, 150f));
            TextMeshProUGUI name = Label(window.transform, "Name", "Commander", 46f, MainText, TextAlignmentOptions.Center, new Vector2(0f, 520f), new Vector2(820f, 60f), "Fredoka_Title");
            TextMeshProUGUI rank = Label(window.transform, "Rank", "Global rank: not connected", 26f, Gold, TextAlignmentOptions.Center, new Vector2(0f, 474f), new Vector2(820f, 36f), "Fredoka_HUD");
            TextMeshProUGUI source = Label(window.transform, "Source", "PERSONAL RECORDS - OFFLINE", 22f, SubText, TextAlignmentOptions.Center, new Vector2(0f, 438f), new Vector2(820f, 30f), "Fredoka_SmallLabel");

            RectTransform nameRow = Center(Node(window.transform, "NameEdit"), new Vector2(0f, 368f), new Vector2(840f, 120f));
            TMP_InputField input = MakeInput(nameRow, "Input", new Vector2(-110f, 16f), new Vector2(560f, 78f), "Nickname");
            Button save = SmallButton(nameRow, "Save", "Kit_Button_Green", "SAVE", 30f, new Vector2(300f, 16f), new Vector2(190f, 78f), "rank.name.save");
            TextMeshProUGUI hint = Label(nameRow, "Hint", "3-18 characters", 21f, SubText, TextAlignmentOptions.Center, new Vector2(0f, -44f), new Vector2(820f, 30f), "Fredoka_SmallLabel");

            var stats = new LeaderboardProfilePopupView.Stat[6];
            for (int i = 0; i < 6; i++)
            {
                int c = i % 2, r = i / 2;
                Image cell = Image(window.transform, "Stat_" + i, Gal("Gal2_Card"));
                Center(cell.rectTransform, new Vector2(c == 0 ? -212f : 212f, 216f - r * 112f), new Vector2(400f, 100f));
                TextMeshProUGUI l = Label(cell.transform, "Label", "Label", 22f, SubText, TextAlignmentOptions.Center, new Vector2(0f, 22f), new Vector2(370f, 30f), "Fredoka_SmallLabel");
                TextMeshProUGUI v = Label(cell.transform, "Value", "0", 36f, White, TextAlignmentOptions.Center, new Vector2(0f, -16f), new Vector2(370f, 46f), "Fredoka_Title");
                stats[i] = new LeaderboardProfilePopupView.Stat { Label = l, Value = v };
            }

            // The stat grid's last row ends at y -58: the honors title sits clear below it.
            Label(window.transform, "HonorsTitle", "HONORS", 24f, Gold, TextAlignmentOptions.Center, new Vector2(0f, -88f), new Vector2(400f, 30f), "Fredoka_HUD", "rank.profile.honors");
            var honors = new Object[7];
            for (int i = 0; i < 7; i++)
            {
                Image e = Image(window.transform, "Honor_" + i, null, null, false);
                Center(e.rectTransform, new Vector2(-330f + i * 110f, -146f), new Vector2(88f, 88f));
                e.gameObject.SetActive(false);
                honors[i] = e;
            }

            RectTransform privacy = Center(Node(window.transform, "Privacy"), new Vector2(0f, -330f), new Vector2(860f, 300f));
            Label(privacy, "Title", "PUBLIC LEADERBOARD VISIBILITY", 28f, Holo, TextAlignmentOptions.Center, new Vector2(0f, 122f), new Vector2(840f, 40f), "Fredoka_Title", "rank.privacy.title");
            Button pub = SmallButton(privacy, "Public", "Kit_Tab_Idle", "PUBLIC", 30f, new Vector2(-160f, 56f), new Vector2(300f, 84f), "rank.visibility.public");
            Button priv = SmallButton(privacy, "Private", "Kit_Tab_Idle", "PRIVATE", 30f, new Vector2(160f, 56f), new Vector2(300f, 84f), "rank.visibility.private");
            TextMeshProUGUI status = Label(privacy, "Status", "Saved on this device", 22f, Gold, TextAlignmentOptions.Center, new Vector2(0f, -8f), new Vector2(840f, 32f), "Fredoka_SmallLabel");
            TextMeshProUGUI explain = Label(privacy, "Explain", "...", 21f, SubText, TextAlignmentOptions.Center, new Vector2(0f, -80f), new Vector2(840f, 100f), "Fredoka_SmallLabel");

            Image recordsWell = Image(window.transform, "RecordsWell", Kit("Kit_PanelInsetDark"));
            Center(recordsWell.rectTransform, new Vector2(0f, -680f), new Vector2(840f, 320f));
            TopLabel(recordsWell.transform, "Title", "BEST RECORDS", 24f, Holo, TextAlignmentOptions.Center, new Vector2(0f, -24f), new Vector2(600f, 34f), "Fredoka_HUD", "rank.profile.records");
            TextMeshProUGUI records = Text(recordsWell.transform, "Records", "", 24f, White, TextAlignmentOptions.TopLeft, "Fredoka_SmallLabel", false);
            Stretch(records.rectTransform, 30f, 16f, 30f, 56f);
            records.richText = true;
            TextMeshProUGUI empty = Text(recordsWell.transform, "Empty", "No public records yet - win a level to set your first record.", 24f, SubText, TextAlignmentOptions.Center, "Fredoka_SmallLabel");
            Stretch(empty.rectTransform, 30f, 16f, 30f, 56f);
            Loc(empty, "rank.profile.empty");

            var view = root.gameObject.AddComponent<LeaderboardProfilePopupView>();
            var so = new SerializedObject(view);
            SerializedProperty arr = so.FindProperty("_stats");
            arr.arraySize = 6;
            for (int i = 0; i < 6; i++)
            {
                arr.GetArrayElementAtIndex(i).FindPropertyRelative("Label").objectReferenceValue = stats[i].Label;
                arr.GetArrayElementAtIndex(i).FindPropertyRelative("Value").objectReferenceValue = stats[i].Value;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            WArray(view, "_honorEmblems", honors);
            W(view, ("_window", window.rectTransform), ("_closeButton", close), ("_backdrop", backdrop), ("_avatar", avatar), ("_name", name), ("_rank", rank),
                ("_source", source), ("_records", records), ("_emptyRoot", empty.gameObject), ("_nameEditRoot", nameRow.gameObject), ("_nameInput", input),
                ("_nameSave", save), ("_nameHint", hint), ("_privacyRoot", privacy.gameObject), ("_publicButton", pub), ("_privateButton", priv),
                ("_publicBackground", pub.GetComponent<Image>()), ("_privateBackground", priv.GetComponent<Image>()), ("_optionOn", Gal("Gal2_Tab_Active")),
                ("_optionOff", Gal("Gal2_Tab_Idle")), ("_privacyStatus", status), ("_privacyExplain", explain));
            root.gameObject.SetActive(false);
            return view;
        }

        private static LevelHistoryPopupView BuildHistoryPopup(RectTransform popupRoot)
        {
            RectTransform root = Stretch(Node(popupRoot, "LevelHistory"));
            Image dim = Image(root, "Dim", Kit("Kit_Vignette"), new Color(0f, 0f, 0f, 0.8f), false, true);
            Stretch(dim.rectTransform);
            dim.preserveAspect = false;
            var backdrop = dim.gameObject.AddComponent<Button>();
            backdrop.transition = Selectable.Transition.None;
            Image window = Image(root, "Window", Gal("Gal2_Window"), null, true, true);
            Center(window.rectTransform, new Vector2(0f, 0f), new Vector2(920f, 1340f));
            Button close = CloseButton(window.transform, Vector2.zero);
            Place((RectTransform)close.transform, new Vector2(1f, 1f), new Vector2(-62f, -62f), new Vector2(96f, 96f));
            Image frame = Image(window.transform, "ThumbFrame", Gal("Gal2_Plate"));
            Center(frame.rectTransform, new Vector2(0f, 480f), new Vector2(380f, 240f));
            RectTransform mask = Stretch(Node(frame.transform, "Mask"), 8f, 8f, 8f, 8f);
            mask.gameObject.AddComponent<RectMask2D>();
            Image thumb = Image(mask, "Thumb", null, null, false);
            Stretch(thumb.rectTransform);
            thumb.preserveAspect = false;
            TextMeshProUGUI title = Label(window.transform, "Title", "LEVEL 1 - FIRST CONTACT", 38f, MainText, TextAlignmentOptions.Center, new Vector2(0f, 320f), new Vector2(840f, 50f), "Fredoka_Title");
            // summary carries the details the compact record card leaves out (previous best, server best)
            TextMeshProUGUI summary = Label(window.transform, "Summary", "Best 2,500", 25f, Gold, TextAlignmentOptions.Center, new Vector2(0f, 232f), new Vector2(840f, 124f), "Fredoka_HUD");
            summary.enableAutoSizing = true;
            summary.fontSizeMax = 25f;
            summary.fontSizeMin = 18f;
            TopLabel(window.transform, "RunsTitle", "BEST RUNS", 24f, Holo, TextAlignmentOptions.Center, new Vector2(0f, -470f), new Vector2(600f, 32f), "Fredoka_HUD", "rank.history.runs");
            var rows = new Object[10];
            for (int i = 0; i < 10; i++)
            {
                TextMeshProUGUI r = Label(window.transform, "Run_" + i, "#1", 23f, White, TextAlignmentOptions.Left, new Vector2(0f, 150f - i * 62f), new Vector2(820f, 52f), "Fredoka_SmallLabel");
                r.richText = true;
                rows[i] = r;
            }

            TextMeshProUGUI empty = Label(window.transform, "Empty", "No runs recorded yet.", 26f, SubText, TextAlignmentOptions.Center, new Vector2(0f, 0f), new Vector2(820f, 60f), "Fredoka_Subtitle");
            var view = root.gameObject.AddComponent<LevelHistoryPopupView>();
            WArray(view, "_rows", rows);
            W(view, ("_window", window.rectTransform), ("_closeButton", close), ("_backdrop", backdrop), ("_thumbnail", thumb), ("_title", title), ("_summary", summary), ("_empty", empty));
            root.gameObject.SetActive(false);
            return view;
        }
    }
}
