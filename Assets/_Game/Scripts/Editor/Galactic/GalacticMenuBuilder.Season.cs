using AlienDefense.UI;
using AlienDefense.UI.Leaderboard;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static AlienDefense.EditorTools.Galactic.GalacticBuild;
using static AlienDefense.EditorTools.MenuUi.MenuUiFactory;

namespace AlienDefense.EditorTools.Galactic
{
    /// <summary>Galactic Season extras of the rankings screen: REWARDS / LEGACY buttons on the Season tab, three sheet
    /// popups (GALACTIC SEASON REWARDS, GALACTIC LEGACY ARCHIVE, ALIEN COMMANDER DOSSIER - one GalacticSheetView each)
    /// and the GALACTIC RANK ASCENSION popup. Called by BuildRankingsPanel (menu 3, full rebuild) and by menu 3d (adds /
    /// replaces them in the open MainMenu). Idempotent. Palette: deep navy #081526, galactic navy #102B4A, holo cyan
    /// #31DBFF, alien green #38F252, plasma purple #AB65FF, champion gold #FFD45B.</summary>
    public static partial class GalacticMenuBuilder
    {
        private const string RewardsSheetNode = "GalacticSeasonRewards";
        private const string HistorySheetNode = "GalacticLegacyArchive";
        private const string DossierSheetNode = "CommanderDossier";
        private const string PromotionNode = "RankAscension";
        private const string SeasonRewardsButtonNode = "SeasonRewardsButton";
        private const string SeasonHistoryButtonNode = "SeasonHistoryButton";
        private const string SeasonRanksButtonNode = "SeasonRanksButton";

        private static readonly Color DeepNavy = new Color(0.031f, 0.082f, 0.149f, 0.92f);

        [MenuItem("AlienDefense/Galactic/3d. Add Galactic Season Panels (MainMenu)")]
        private static void AddSeasonPanelsToOpenScene()
        {
            var view = Object.FindFirstObjectByType<LeaderboardPanelView>(FindObjectsInactive.Include);
            if (view == null)
            {
                Debug.LogWarning("[GalacticSeason] No LeaderboardPanelView in the open scene - open MainMenu and run menu 3 first.");
                return;
            }

            var so = new SerializedObject(view);
            var close = so.FindProperty("_closeButton").objectReferenceValue as Button;
            RectTransform window = close != null ? close.transform.parent as RectTransform : null;
            if (window == null)
            {
                Debug.LogWarning("[GalacticSeason] Rankings window not found.");
                return;
            }

            BuildSeasonExtrasInto(view, (RectTransform)view.transform, window);
            EditorSceneManager.MarkSceneDirty(view.gameObject.scene);
            EditorSceneManager.SaveScene(view.gameObject.scene);
            Debug.Log("[GalacticSeason] Season rewards / legacy / dossier / ascension built into " + view.gameObject.scene.path);
        }

        internal static void BuildSeasonExtrasInto(LeaderboardPanelView view, RectTransform popupRoot, RectTransform window)
        {
            foreach (string n in new[] { RewardsSheetNode, HistorySheetNode, DossierSheetNode, PromotionNode })
            {
                Transform old = popupRoot.Find(n);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }

            foreach (string n in new[] { SeasonRewardsButtonNode, SeasonHistoryButtonNode, SeasonRanksButtonNode })
            {
                Transform old = window.Find(n);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }

            // Season-tab buttons: the same row as the "LIVE - SYNCED" line (ALLIANCE / filter use it on the Friends tab).
            Button rewards = SmallButton(window, SeasonRewardsButtonNode, "Kit_Button_Gold", "REWARDS", 24f, Vector2.zero, new Vector2(220f, 58f), "season.btn.rewards");
            Place((RectTransform)rewards.transform, new Vector2(0.5f, 1f), new Vector2(345f, -342f), new Vector2(220f, 58f));
            rewards.gameObject.SetActive(false);
            Button legacy = SmallButton(window, SeasonHistoryButtonNode, "Kit_Button_Purple", "LEGACY", 24f, Vector2.zero, new Vector2(200f, 58f), "season.btn.legacy");
            Place((RectTransform)legacy.transform, new Vector2(0.5f, 1f), new Vector2(-360f, -342f), new Vector2(200f, 58f));
            legacy.gameObject.SetActive(false);
            // UI 8.0: RANKS / BOARD toggle between them (the live Season tab hides its sync text, so the row is free)
            Button ranks = SmallButton(window, SeasonRanksButtonNode, "Kit_Button_Blue", "RANKS", 24f, Vector2.zero, new Vector2(200f, 58f), null);
            Place((RectTransform)ranks.transform, new Vector2(0.5f, 1f), new Vector2(-140f, -342f), new Vector2(200f, 58f));
            TextMeshProUGUI ranksLabel = ranks.GetComponentInChildren<TextMeshProUGUI>(true);
            ranks.gameObject.SetActive(false);
            W(view, ("_seasonRanksButton", ranks), ("_seasonRanksLabel", ranksLabel));

            GalacticSheetView rewardsSheet = BuildSheet(popupRoot, RewardsSheetNode, "GALACTIC SEASON REWARDS", "rewards.title", true);
            GalacticSheetView historySheet = BuildSheet(popupRoot, HistorySheetNode, "GALACTIC LEGACY ARCHIVE", "legacy.title", false);
            GalacticSheetView dossierSheet = BuildSheet(popupRoot, DossierSheetNode, "ALIEN COMMANDER DOSSIER", "dossier.title", false);
            RankPromotionPopupView promotion = BuildPromotion(popupRoot);
            W(view, ("_seasonRewardsButton", rewards), ("_seasonHistoryButton", legacy), ("_rewardsSheet", rewardsSheet),
                ("_historySheet", historySheet), ("_dossierSheet", dossierSheet), ("_promotion", promotion));
            GalacticRankingsV5.Sheets(view); // V5.1: the sheets wear the shared game kit after a full rebuild too
        }

        private static GalacticSheetView BuildSheet(RectTransform popupRoot, string node, string title, string titleKey, bool progressBar)
        {
            RectTransform root = Stretch(Node(popupRoot, node));
            Image dim = Image(root, "Dim", null, DeepNavy, false, true); // solid: a vignette sprite is clear in the middle
            Stretch(dim.rectTransform);
            dim.preserveAspect = false;
            var backdrop = dim.gameObject.AddComponent<Button>();
            backdrop.transition = Selectable.Transition.None;
            RectTransform safe = Stretch(Node(root, "SafeFrame"));
            safe.gameObject.AddComponent<SafeAreaFitter>();
            Image window = Image(safe, "Window", Gal("Gal2_Window"), null, true, true);
            Center(window.rectTransform, new Vector2(0f, -10f), new Vector2(940f, 1820f));
            var group = window.gameObject.AddComponent<CanvasGroup>();
            Transform w = window.transform;
            Image header = Image(w, "Header", Gal("Gal2_HeaderPlate"));
            Place(header.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(720f, 112f));
            TextMeshProUGUI titleText = Label(header.transform, "Title", title, 38f, MainText, TextAlignmentOptions.Center, new Vector2(0f, 4f), new Vector2(660f, 70f), "Fredoka_Title", titleKey);
            FitSingleLine(titleText, 24f);
            TextMeshProUGUI subtitle = Label(w, "Subtitle", string.Empty, 26f, Holo, TextAlignmentOptions.Center, new Vector2(0f, 760f), new Vector2(780f, 44f), "Fredoka_SmallLabel");
            FitSingleLine(subtitle, 18f);
            Button close = CloseButton(w, Vector2.zero);
            Place((RectTransform)close.transform, new Vector2(1f, 1f), new Vector2(-62f, -62f), new Vector2(96f, 96f));

            // banner: headline (tier / score), line, optional progress bar
            Image banner = Image(w, "Banner", Gal("Gal2_Card_Active"), null, true, false);
            Center(banner.rectTransform, new Vector2(0f, 610f), new Vector2(860f, 210f));
            TextMeshProUGUI headline = Label(banner.transform, "Headline", "-", 52f, Gold, TextAlignmentOptions.Center, new Vector2(0f, 46f), new Vector2(800f, 74f), "Fredoka_Title");
            FitSingleLine(headline, 28f);
            TextMeshProUGUI line = Label(banner.transform, "Line", string.Empty, 26f, SubText, TextAlignmentOptions.Center, new Vector2(0f, -16f), new Vector2(800f, 40f), "Fredoka_SmallLabel");
            FitSingleLine(line, 16f);
            Image track = Image(banner.transform, "ProgressTrack", Gal("Gal2_BarTrack"));
            Center(track.rectTransform, new Vector2(0f, -66f), new Vector2(700f, 30f));
            Image fill = Image(track.transform, "Fill", Gal("Gal2_BarFill"), Holo);
            Stretch(fill.rectTransform, 3f, 3f, 3f, 3f);
            fill.type = UnityEngine.UI.Image.Type.Filled;
            fill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            fill.fillOrigin = 0;
            fill.fillAmount = 0f;
            track.gameObject.SetActive(progressBar);

            TextMeshProUGUI status = Label(w, "Status", string.Empty, 24f, SubText, TextAlignmentOptions.Center, new Vector2(0f, 455f), new Vector2(820f, 70f), "Fredoka_HUD");
            status.textWrappingMode = TextWrappingModes.Normal;

            RectTransform viewport = Stretch(Node(w, "Viewport"), 40f, 60f, 40f, 520f);
            viewport.gameObject.AddComponent<RectMask2D>();
            Image hit = viewport.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0.001f);
            RectTransform content = Node(viewport, "Content");
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;
            var vl = content.gameObject.AddComponent<VerticalLayoutGroup>();
            vl.spacing = 12f;
            vl.childControlWidth = vl.childControlHeight = true;
            vl.childForceExpandWidth = true;
            vl.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;
            AllianceRowView row = BuildAllianceRow(content);
            TextMeshProUGUI empty = Label(w, "Empty", string.Empty, 30f, SubText, TextAlignmentOptions.Center, new Vector2(0f, -60f), new Vector2(760f, 240f), "Fredoka_Subtitle");
            empty.textWrappingMode = TextWrappingModes.Normal;
            empty.gameObject.SetActive(false);

            RectTransform confirm = Stretch(Node(w, "Confirm"));
            Image cDim = Image(confirm, "Dim", Kit("Kit_Vignette"), new Color(0f, 0f, 0f, 0.75f), false, true);
            Stretch(cDim.rectTransform);
            cDim.preserveAspect = false;
            Image cPanel = Image(confirm, "Panel", Gal("Gal2_Window"), null, true, true);
            Center(cPanel.rectTransform, Vector2.zero, new Vector2(780f, 440f));
            TextMeshProUGUI cText = Label(cPanel.transform, "Text", "Are you sure?", 32f, MainText, TextAlignmentOptions.Center, new Vector2(0f, 60f), new Vector2(680f, 200f), "Fredoka_Subtitle");
            cText.textWrappingMode = TextWrappingModes.Normal;
            Button yes = SmallButton(cPanel.transform, "Yes", "Kit_Button_Red", "CONFIRM", 30f, new Vector2(-150f, -120f), new Vector2(250f, 90f), "alliance.confirm");
            Button no = SmallButton(cPanel.transform, "No", "Kit_Button_Gray", "CANCEL", 30f, new Vector2(150f, -120f), new Vector2(250f, 90f), "alliance.cancelconfirm");
            confirm.gameObject.SetActive(false);

            var sheet = root.gameObject.AddComponent<GalacticSheetView>();
            W(sheet, ("_root", root.gameObject), ("_window", window.rectTransform), ("_group", group), ("_closeButton", close), ("_backdrop", backdrop),
                ("_title", titleText), ("_subtitle", subtitle), ("_headline", headline), ("_line", line), ("_progressFill", fill),
                ("_progressRoot", track.gameObject), ("_status", status), ("_listContent", content), ("_rowTemplate", row), ("_emptyText", empty),
                ("_confirmRoot", confirm.gameObject), ("_confirmText", cText), ("_confirmYes", yes), ("_confirmNo", no));
            root.gameObject.SetActive(false);
            return sheet;
        }

        private static RankPromotionPopupView BuildPromotion(RectTransform popupRoot)
        {
            RectTransform root = Stretch(Node(popupRoot, PromotionNode));
            var group = root.gameObject.AddComponent<CanvasGroup>();
            Image dim = Image(root, "Dim", null, new Color(DeepNavy.r, DeepNavy.g, DeepNavy.b, 1f), false, true); // opaque: UI blends in linear space // solid: a vignette sprite is clear in the middle
            Stretch(dim.rectTransform);
            dim.preserveAspect = false;
            RectTransform safe = Stretch(Node(root, "SafeFrame"));
            safe.gameObject.AddComponent<SafeAreaFitter>();

            RectTransform stage = Center(Node(safe, "Stage"), new Vector2(0f, 220f), new Vector2(700f, 700f));
            Image glow = Image(stage, "CoreGlow", Kit("Kit_Glow"), new Color(0.19f, 0.86f, 1f, 0.35f), false); // radial (Gal2_Glint is a horizontal streak)
            Center(glow.rectTransform, Vector2.zero, new Vector2(680f, 680f));
            Image ring = Image(stage, "EnergyRing", Gal("Gal2_Ring"), new Color(0.19f, 0.86f, 1f, 0.9f), false);
            Center(ring.rectTransform, Vector2.zero, new Vector2(520f, 520f));
            var sparks = new RectTransform[10];
            for (int i = 0; i < sparks.Length; i++)
            {
                Image s = Image(stage, "Spark_" + i, Gal("Gal2_Glint"), i % 2 == 0 ? new Color(0.22f, 0.95f, 0.32f, 1f) : new Color(1f, 0.83f, 0.36f, 1f), false);
                Center(s.rectTransform, Vector2.zero, new Vector2(46f, 46f));
                sparks[i] = s.rectTransform;
            }

            RectTransform emblem = Center(Node(stage, "Emblem"), Vector2.zero, new Vector2(360f, 360f));
            Image emblemImage = Image(emblem, "Icon", Gal("Tier_3"), null, false);
            Stretch(emblemImage.rectTransform);
            emblemImage.preserveAspect = true;

            TextMeshProUGUI caption = Label(safe, "Caption", "RANK PROMOTED", 44f, Holo, TextAlignmentOptions.Center, new Vector2(0f, 680f), new Vector2(900f, 70f), "Fredoka_Title", "promo.caption");
            TextMeshProUGUI tierName = Label(safe, "TierName", "GOLD COMMANDER", 72f, Gold, TextAlignmentOptions.Center, new Vector2(0f, -200f), new Vector2(960f, 110f), "Fredoka_Title");
            FitSingleLine(tierName, 40f);
            TextMeshProUGUI fromTo = Label(safe, "FromTo", string.Empty, 32f, MainText, TextAlignmentOptions.Center, new Vector2(0f, -300f), new Vector2(900f, 52f), "Fredoka_HUD");
            FitSingleLine(fromTo, 20f);
            TextMeshProUGUI score = Label(safe, "Score", string.Empty, 36f, Green, TextAlignmentOptions.Center, new Vector2(0f, -370f), new Vector2(900f, 56f), "Fredoka_HUD");
            TextMeshProUGUI note = Label(safe, "Note", string.Empty, 26f, SubText, TextAlignmentOptions.Center, new Vector2(0f, -460f), new Vector2(880f, 100f), "Fredoka_SmallLabel");
            note.textWrappingMode = TextWrappingModes.Normal;
            Button cont = SmallButton(safe, "Continue", "Kit_Button_Green", "CONTINUE", 36f, new Vector2(0f, -620f), new Vector2(420f, 110f), "promo.continue");

            var view = root.gameObject.AddComponent<RankPromotionPopupView>();
            W(view, ("_root", root.gameObject), ("_group", group), ("_emblem", emblem), ("_emblemImage", emblemImage), ("_coreGlow", glow),
                ("_ring", ring.rectTransform), ("_caption", caption), ("_tierName", tierName), ("_fromTo", fromTo), ("_score", score), ("_note", note),
                ("_continue", cont));
            var so = new SerializedObject(view);
            SerializedProperty sp = so.FindProperty("_sparks");
            sp.arraySize = sparks.Length;
            for (int i = 0; i < sparks.Length; i++) sp.GetArrayElementAtIndex(i).objectReferenceValue = sparks[i];
            SerializedProperty em = so.FindProperty("_tierEmblems");
            em.arraySize = 8;
            for (int i = 1; i <= 7; i++) em.GetArrayElementAtIndex(i).objectReferenceValue = Gal("Tier_" + i);
            so.ApplyModifiedPropertiesWithoutUndo();
            root.gameObject.SetActive(false);
            return view;
        }
    }
}
