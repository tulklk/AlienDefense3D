using System.Collections.Generic;
using System.IO;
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
    /// <summary>GALACTIC RANKINGS premium cartoon pass V2.0 (2026-12-02), same kit as Galactic Missions / Mail: glossy blue
    /// header bar with the official golden trophy, red close inside the bar, rounded navy window, green / blue tabs,
    /// rounded Kit_Panel cards, larger podium art and type, readable OPEN SLOT podium places, softer trays, season rank
    /// cards on the kit. Layout / sprites / type only: rankings, scores, ranks, thresholds and the presenter flow are
    /// untouched. Run after menu 3f (it calls this); idempotent; Edit mode only.</summary>
    public static class GalacticRankingsPremium
    {
        private const string ScenePath = "Assets/_Game/Scenes/Menu/MainMenu.unity";

        /// <summary>Owner trophy (preferred) -> the official Missions trophy (transparent, no blue tile) -> the old trophy.</summary>
        public static readonly string[] TrophyCandidates =
        {
            "Assets/_Game/Art/GalacticRankings/CommonIcons/T_Ranking_Trophy.png",
            "Assets/_Game/Art/Rankings/T_Rank_Trophy.png",
            "Assets/_Game/Art/GalacticMissions/MissionIcons/T_Mission_Ranking.png",
        };

        public const string BadgeDir = "Assets/_Game/Art/GalacticRankings/RankBadges";
        public static readonly string[] BadgeNames = { "Bronze", "Silver", "Gold", "Platinum", "Diamond", "GalacticElite", "CosmicLegend" };

        public const float HeaderHeight = 150f;
        public const float PageTop = 346f;

        private static readonly Color Navy = new Color(0.20f, 0.27f, 0.58f, 1f);
        private static readonly Color PanelTint = new Color(0.66f, 0.76f, 1f, 1f);
        private static readonly Color CardSub = new Color(0.82f, 0.92f, 1f, 1f);
        private static readonly Color Cyan = new Color(0.62f, 0.95f, 1f, 1f);

        [MenuItem("AlienDefense/Galactic/3h. Premium Rankings UI V2 (after 3e / 3f)", false, 38)]
        private static void Menu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[RankingsPremium] exit Play mode first"); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Debug.Log(ApplyToScene(true));
        }

        public static string ApplyToScene(bool save)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "ABORT: exit Play mode first";
            if (EditorSceneManager.GetActiveScene().path != ScenePath) EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var view = Object.FindFirstObjectByType<LeaderboardPanelView>(FindObjectsInactive.Include);
            if (view == null) return "[RankingsPremium] LeaderboardPanelView not found";
            string r = Apply(view);
            EditorSceneManager.MarkSceneDirty(view.gameObject.scene);
            if (save) EditorSceneManager.SaveScene(view.gameObject.scene);
            return r;
        }

        public static Sprite Trophy()
        {
            foreach (string p in TrophyCandidates)
            {
                if (File.Exists(p)) return AssetDatabase.LoadAssetAtPath<Sprite>(p);
            }

            return Gal("Gal_Trophy");
        }

        public static string Apply(LeaderboardPanelView view)
        {
            var notes = new List<string>();
            Transform w = view.transform.Find("SafeFrame/Window");
            if (w == null) return "[RankingsPremium] no Window";
            var so = new SerializedObject(view);

            // ---- window + header
            Panel(w.GetComponent<UnityEngine.UI.Image>(), Navy, 0.6f);
            Off(w, "Scanlines");
            Off(w, "HeaderIconGlow");
            Off(w, "TrophyRing");
            var header = (RectTransform)w.Find("Header");
            var bar = header.GetComponent<UnityEngine.UI.Image>();
            bar.sprite = Kit("Kit_Header_Blue");
            bar.type = UnityEngine.UI.Image.Type.Sliced;
            bar.pixelsPerUnitMultiplier = 0.9f;
            bar.color = new Color(0.8f, 0.88f, 1f, 1f);
            header.anchorMin = new Vector2(0f, 1f);
            header.anchorMax = new Vector2(1f, 1f);
            header.pivot = new Vector2(0.5f, 1f);
            header.offsetMin = new Vector2(16f, -16f - HeaderHeight);
            header.offsetMax = new Vector2(-16f, -16f);
            TextMeshProUGUI title = header.Find("Title")?.GetComponent<TextMeshProUGUI>();
            if (title != null)
            {
                Stretch(title.rectTransform, 160f, 18f, 150f, 14f);
                title.alignment = TextAlignmentOptions.Center;
                title.color = Color.white;
                title.enableAutoSizing = true;
                title.fontSizeMax = 58f;
                title.fontSizeMin = 44f;
            }

            Sprite trophy = Trophy();
            if (w.Find("HeaderIcon") is RectTransform icon)
            {
                icon.SetParent(header, false);
                Place(icon, new Vector2(0f, 0.5f), new Vector2(92f, 4f), new Vector2(124f, 124f));
            }

            if (header.Find("HeaderIcon") is RectTransform hi && hi.TryGetComponent(out UnityEngine.UI.Image hiImg))
            {
                hiImg.sprite = trophy;
                hiImg.preserveAspect = true;
            }

            RectTransform close = (w.Find("CloseButton") ?? header.Find("CloseButton")) as RectTransform;
            if (close != null)
            {
                close.SetParent(header, false);
                Place(close, new Vector2(1f, 0.5f), new Vector2(-78f, 2f), new Vector2(112f, 112f));
            }

            // status pill + help
            if (w.Find("Connection") is RectTransform pill)
            {
                Place(pill, new Vector2(0.5f, 1f), new Vector2(-44f, -16f - HeaderHeight - 34f), new Vector2(812f, 58f)); // left edge = tab row left edge
                var pi = pill.GetComponent<UnityEngine.UI.Image>();
                pi.sprite = Kit("Kit_Capsule");
                pi.type = UnityEngine.UI.Image.Type.Sliced;
                pi.color = new Color(0.03f, 0.07f, 0.2f, 0.75f);
                TextMeshProUGUI pt = pill.Find("Text")?.GetComponent<TextMeshProUGUI>();
                if (pt != null) { pt.fontSizeMax = pt.enableAutoSizing ? 30f : pt.fontSizeMax; if (!pt.enableAutoSizing) pt.fontSize = 28f; }
            }

            if (w.Find("HelpButton") is RectTransform help) Place(help, new Vector2(0.5f, 1f), new Vector2(408f, -16f - HeaderHeight - 34f), new Vector2(84f, 84f)); // right edge = tab row right edge

            // ---- tabs
            if (w.Find("Tabs") is RectTransform tabs)
            {
                Place(tabs, new Vector2(0.5f, 1f), new Vector2(0f, -290f), new Vector2(900f, 100f));
                foreach (Transform tab in tabs)
                {
                    if (!tab.TryGetComponent(out UnityEngine.UI.Image ti)) continue;
                    ti.sprite = Kit("Kit_Tab_Idle");
                    ti.type = UnityEngine.UI.Image.Type.Sliced;
                    ti.pixelsPerUnitMultiplier = 1.4f;
                    ti.color = Color.white;
                    ((RectTransform)tab).sizeDelta = new Vector2(((RectTransform)tab).sizeDelta.x, 100f);
                    TextMeshProUGUI label = tab.Find("Label")?.GetComponent<TextMeshProUGUI>();
                    if (label != null)
                    {
                        label.enableAutoSizing = true;
                        label.fontSizeMax = 34f;
                        label.fontSizeMin = 26f;
                        label.color = Color.white;
                    }
                }
            }

            W(view, ("_tabActive", Kit("Kit_Tab_Active")), ("_tabIdle", Kit("Kit_Tab_Idle")));
            var vso = new SerializedObject(view);
            vso.FindProperty("_tabActiveText").colorValue = Color.white;
            vso.FindProperty("_tabIdleText").colorValue = new Color(0.86f, 0.94f, 1f, 1f);
            vso.ApplyModifiedPropertiesWithoutUndo();

            // pages start under the tab row
            foreach (string page in new[] { "PersonalPage", "GlobalPage", "SeasonPage" })
            {
                if (w.Find(page) is RectTransform pr) pr.offsetMax = new Vector2(pr.offsetMax.x, -PageTop);
            }

            notes.Add("header = Kit_Header_Blue + official trophy + red close; tabs = Kit_Tab_*; pages below the tab row");

            // ---- personal
            Transform personal = w.Find("PersonalPage");
            if (personal != null)
            {
                Transform card = personal.Find("CommanderCard");
                if (card != null)
                {
                    Panel(card.GetComponent<UnityEngine.UI.Image>(), new Color(0.74f, 0.84f, 1f, 1f));
                    Off(card, "Ring");
                    Size(card, "Name", 42f, Color.white);
                    Size(card, "Level", 28f, CardSub);
                    Size(card, "Perfect", 26f, new Color(0.55f, 1f, 0.5f, 1f));
                    Size(card, "Best", 24f, Cyan);
                    Size(card, "ScoreLabel", 22f, Cyan);
                    Size(card, "Score", 60f, null);
                    Size(card, "Visibility", 22f, null);
                }

                Size(personal, "PodiumTitle", 30f, Cyan);
                Size(personal, "ListTitle", 26f, Cyan);
                MakeRoomForPodium(personal, "PersonalPodium", "ListTitle", "ListWell");
                Podium(personal.Find("PersonalPodium"), false);
                if (personal.Find("Empty/Icon") is Transform emptyIcon && RankArt("Season/T_Ranking_EmptyUFO.png") is Sprite ufo)
                {
                    emptyIcon.GetComponent<UnityEngine.UI.Image>().sprite = ufo;
                    emptyIcon.GetComponent<UnityEngine.UI.Image>().preserveAspect = true;
                }
                Tray(personal.Find("ListWell"));
                if (personal.Find("Empty") is Transform empty) Panel(empty.GetComponent<UnityEngine.UI.Image>(), PanelTint);
            }

            // ---- global
            Transform global = w.Find("GlobalPage");
            if (global != null)
            {
                if (global.Find("NetworkCard") is Transform net) Panel(net.GetComponent<UnityEngine.UI.Image>(), PanelTint);
                Transform online = global.Find("Online");
                if (online != null)
                {
                    Size(online, "SyncLine", 28f, null);
                    MakeRoomForPodium(online, "GlobalPodium", null, "ListWell", 24f); // clear of the LIVE / SYNCED line
                    Podium(online.Find("GlobalPodium"), true);
                    Tray(online.Find("ListWell"));
                }

                if (global.Find("StickyPlayer") is Transform sticky)
                {
                    Panel(sticky.GetComponent<UnityEngine.UI.Image>(), new Color(0.62f, 0.94f, 0.72f, 1f)); // subtle green "you" card, no glow
                    Size(sticky, "Rank", 48f, null);
                    Size(sticky, "Name", 38f, Color.white);
                    Size(sticky, "Detail", 24f, CardSub);
                    Size(sticky, "Score", 46f, null);
                }
            }

            int rows = 0;
            foreach (LeaderboardRecycledList list in view.GetComponentsInChildren<LeaderboardRecycledList>(true))
            {
                if (!(new SerializedObject(list).FindProperty("_template").objectReferenceValue is LeaderboardRowView row)) continue;
                var rso = new SerializedObject(row);
                Grow(rso, "_rankText", 40f);
                Grow(rso, "_name", 30f);
                Grow(rso, "_detail", 22f);
                Grow(rso, "_score", 38f);
                Sprite mg = RankArt("Medals/T_Ranking_Medal_Gold.png"), ms = RankArt("Medals/T_Ranking_Medal_Silver.png"), mb = RankArt("Medals/T_Ranking_Medal_Bronze.png");
                if (mg != null && ms != null && mb != null) W(row, ("_medalGold", mg), ("_medalSilver", ms), ("_medalBronze", mb));
                rows++;
            }

            notes.Add($"personal / global: Kit_Panel cards, larger podium art + type, OPEN SLOT places, softer trays, {rows} row template(s) larger type");

            // ---- season
            Transform season = w.Find("SeasonPage");
            if (season != null)
            {
                if (season.Find("SeasonHero") is Transform hero)
                {
                    Panel(hero.GetComponent<UnityEngine.UI.Image>(), PanelTint);
                    Off(hero, "Ring");
                    if (hero.Find("Rays") is Transform rays && rays.TryGetComponent(out UnityEngine.UI.Image ri)) ri.color = new Color(ri.color.r, ri.color.g, ri.color.b, 0.35f);
                    Size(hero, "Title", 42f, Color.white);
                    if (hero.Find("Emblem") is Transform em && RankArt("Season/T_Ranking_SeasonEmblem.png") is Sprite emblem)
                    {
                        em.GetComponent<UnityEngine.UI.Image>().sprite = emblem;
                        em.GetComponent<UnityEngine.UI.Image>().preserveAspect = true;
                    }
                    Size(hero, "Message", 28f, CardSub);
                    if (hero.Find("StatusPill") is Transform sp && sp.TryGetComponent(out UnityEngine.UI.Image spi))
                    {
                        spi.sprite = Kit("Kit_Capsule");
                        spi.type = UnityEngine.UI.Image.Type.Sliced;
                        spi.color = new Color(0.03f, 0.07f, 0.2f, 0.75f);
                    }
                }

                Size(season, "RanksTitle", 30f, Cyan);
                Tray(season.Find("TierCarousel"));
                if (season.Find("TierCarousel/Viewport/Content") is RectTransform strip)
                {
                    // cards were laid out with a half-viewport lead-in (to centre the first / last rank); pack them from the
                    // edge instead - SeasonTierGalleryView clamps the scroll to the strip, so no blank space at either end
                    const float pad = 18f, step = 198f;
                    int n = 0;
                    float half = 90f;
                    foreach (RectTransform c in strip)
                    {
                        if (!c.name.StartsWith("Tier_")) continue;
                        half = c.sizeDelta.x * 0.5f;
                        c.anchoredPosition = new Vector2(pad + half + n * step, c.anchoredPosition.y);
                        n++;
                    }

                    if (n > 0) strip.sizeDelta = new Vector2(pad * 2f + half * 2f + (n - 1) * step, strip.sizeDelta.y);
                    strip.anchoredPosition = new Vector2(0f, strip.anchoredPosition.y);
                }
                if (season.Find("TierDetail") is Transform detail)
                {
                    Panel(detail.GetComponent<UnityEngine.UI.Image>(), new Color(0.74f, 0.84f, 1f, 1f));
                    Size(detail, "Name", 38f, null);
                    Size(detail, "Requirement", 30f, Color.white);
                    Size(detail, "State", 26f, CardSub);
                }
            }

            SeasonTierGalleryView gallery = view.SeasonGallery;
            int badges = 0;
            if (gallery != null)
            {
                W(gallery, ("_cardIdle", Kit("Kit_Panel")), ("_cardSelected", Kit("Kit_Card_Selected")));
                var gso = new SerializedObject(gallery);
                SerializedProperty icons = gso.FindProperty("_tierIcons");
                for (int i = 0; i < BadgeNames.Length && i + 1 < icons.arraySize; i++) // index = SeasonRankTier: 0 is Unranked, Bronze = 1
                {
                    string p = BadgeDir + "/T_Ranking_" + BadgeNames[i] + ".png";
                    Sprite official = File.Exists(p) ? AssetDatabase.LoadAssetAtPath<Sprite>(p) : null;
                    if (official == null) continue; // keep the existing Tier_N badge (fallback) until the owner art exists
                    icons.GetArrayElementAtIndex(i + 1).objectReferenceValue = official;
                    badges++;
                }

                gso.ApplyModifiedPropertiesWithoutUndo();
                SerializedProperty cards = gso.FindProperty("_cards");
                for (int i = 0; i < cards.arraySize; i++)
                {
                    SerializedProperty c = cards.GetArrayElementAtIndex(i);
                    if (c.FindPropertyRelative("Background").objectReferenceValue is UnityEngine.UI.Image bg)
                    {
                        bg.type = UnityEngine.UI.Image.Type.Sliced;
                        bg.pixelsPerUnitMultiplier = 1.4f;
                    }

                    if (c.FindPropertyRelative("Name").objectReferenceValue is TextMeshProUGUI n)
                    {
                        if (n.enableAutoSizing) n.fontSizeMax = Mathf.Max(n.fontSizeMax, 24f);
                        else n.fontSize = Mathf.Max(n.fontSize, 24f);
                        n.color = Color.white;
                    }
                }
            }

            notes.Add($"season: kit hero / detail / cards (selected = Kit_Card_Selected); official rank badges bound: {badges}/7 (others keep Tier_N fallback)");

            // ---- MainMenu Ranks shortcut icon
            int rail = 0;
            foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (t.name != "LeaderboardButton" || t.gameObject.scene != view.gameObject.scene) continue;
                if (t.Find("Icon") is Transform ic && ic.TryGetComponent(out UnityEngine.UI.Image img))
                {
                    img.sprite = trophy;
                    img.preserveAspect = true;
                    rail++;
                }
            }

            notes.Add("trophy = " + AssetDatabase.GetAssetPath(trophy) + " (header + " + rail + " MainMenu Ranks icon)");
            notes.Add(OfficialArtworkV3(view, w));
            notes.Add(GalacticRankingsPopupsV4.Apply(view)); // V4: profile / level record / help popups
            return "[RankingsPremium] " + string.Join("; ", notes);
        }

        // ------------------------------------------------------------------ V3.0: remaining official artwork (2026-12-02)

        /// <summary>Binds the rest of the owner's GalacticRankings pack where it has a real meaning: Help icon, network alert /
        /// empty-board art, Perfect Clear shield, records heading icon, sticky medal, ranking-only podium frames, season detail
        /// state icons, upcoming-season calendar + status icons, promotion popup badges. Idempotent (holders are created once
        /// and found by name). Every binding falls back to the existing art when a file is missing.</summary>
        private static string OfficialArtworkV3(LeaderboardPanelView view, Transform w)
        {
            var done = new List<string>();
            var vso = new SerializedObject(view);

            // Help: the official purple "?" button art replaces the kit button + TMP "?" (one circle, no double border)
            if (w.Find("HelpButton") is RectTransform help && RankArt("StatusIcons/T_Ranking_Help.png") is Sprite helpArt && help.TryGetComponent(out UnityEngine.UI.Image hb))
            {
                hb.sprite = helpArt;
                hb.type = UnityEngine.UI.Image.Type.Simple;
                hb.preserveAspect = true;
                hb.color = Color.white;
                Off(help, "Label");
                done.Add("help");
            }

            // Global network card: alert for real connection problems, the empty-UFO art for an online board with no score yet
            if (w.Find("GlobalPage/NetworkCard") is RectTransform net)
            {
                if (net.Find("Offline") is RectTransform off && RankArt("StatusIcons/T_Ranking_Alert.png") is Sprite alert)
                {
                    var oi = off.GetComponent<UnityEngine.UI.Image>();
                    oi.sprite = alert;
                    oi.preserveAspect = true;
                    oi.color = Color.white;
                    off.sizeDelta = new Vector2(120f, 120f);
                }

                if (RankArt("Season/T_Ranking_EmptyUFO.png") is Sprite ufo)
                {
                    UnityEngine.UI.Image ei = net.Find("EmptyIcon") is Transform e ? e.GetComponent<UnityEngine.UI.Image>() : Image(net, "EmptyIcon", ufo, Color.white, false);
                    ei.sprite = ufo;
                    ei.preserveAspect = true;
                    Center(ei.rectTransform, new Vector2(0f, 140f), new Vector2(250f, 250f));
                    ei.gameObject.SetActive(false);
                    vso.FindProperty("_networkEmptyIcon").objectReferenceValue = ei.gameObject;
                }

                // the RETRY button used to sit on the message: the card grows 60 down (top edge kept) and the rows stack
                // icon -> title -> message -> retry without overlap (absolute values: idempotent)
                net.sizeDelta = new Vector2(net.sizeDelta.x, 620f);
                net.anchoredPosition = new Vector2(net.anchoredPosition.x, -330f);
                foreach (string art in new[] { "Radar", "Sweep", "Offline", "Spinner", "EmptyIcon" })
                {
                    if (net.Find(art) is RectTransform a) a.anchoredPosition = new Vector2(0f, 140f);
                }

                if (net.Find("Title") is RectTransform nt) nt.anchoredPosition = new Vector2(0f, -40f);
                if (net.Find("Message") is RectTransform nm && nm.TryGetComponent(out TextMeshProUGUI msg))
                {
                    Center(nm, new Vector2(0f, -128f), new Vector2(860f, 110f));
                    msg.enableAutoSizing = true;
                    msg.fontSizeMax = 30f;
                    msg.fontSizeMin = 24f;
                }

                if (net.Find("Retry") is RectTransform rb) rb.anchoredPosition = new Vector2(0f, -240f);
                done.Add("network alert / empty art, card rows without overlap");
            }

            // Perfect Clear shield on personal record rows (only shown for a real 100 % HP clear)
            LeaderboardPresenter presenter = null;
            foreach (LeaderboardPresenter p in Object.FindObjectsByType<LeaderboardPresenter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (p.gameObject.scene == view.gameObject.scene) presenter = p;
            }

            if (presenter != null && RankArt("CommonIcons/T_Ranking_PerfectClear.png") is Sprite perfect)
            {
                W(presenter, ("_perfectBadge", perfect));
                done.Add("perfect clear");
            }

            // "YOUR LEVEL RECORDS" heading: the official ranking-chart icon (child of the title, so it hides with it)
            if (w.Find("PersonalPage/ListTitle") is RectTransform listTitle && RankArt("CommonIcons/T_Ranking_Leaderboard.png") is Sprite chart)
            {
                UnityEngine.UI.Image li;
                if (listTitle.Find("Icon") is Transform existing) li = existing.GetComponent<UnityEngine.UI.Image>();
                else
                {
                    li = Image(listTitle, "Icon", chart, Color.white, false);
                    listTitle.anchoredPosition += new Vector2(46f, 0f); // once: room for the icon
                    listTitle.sizeDelta -= new Vector2(46f, 0f);
                }

                li.sprite = chart;
                li.preserveAspect = true;
                li.rectTransform.anchorMin = li.rectTransform.anchorMax = new Vector2(0f, 0.5f);
                li.rectTransform.pivot = new Vector2(1f, 0.5f);
                li.rectTransform.anchoredPosition = new Vector2(-6f, 0f);
                li.rectTransform.sizeDelta = new Vector2(40f, 40f);
                done.Add("records heading icon");
            }

            // Sticky "your rank" bar: official medal instead of "#1/#2/#3" for a real top-three place
            Sprite mg = RankArt("Medals/T_Ranking_Medal_Gold.png"), ms = RankArt("Medals/T_Ranking_Medal_Silver.png"), mb = RankArt("Medals/T_Ranking_Medal_Bronze.png");
            if (w.Find("GlobalPage/StickyPlayer") is RectTransform sticky && mg != null && ms != null && mb != null)
            {
                UnityEngine.UI.Image medal = sticky.Find("Medal") is Transform m ? m.GetComponent<UnityEngine.UI.Image>() : Image(sticky, "Medal", mg, Color.white, false);
                medal.preserveAspect = true;
                Vector2 rankPos = sticky.Find("Rank") is RectTransform rr ? rr.anchoredPosition : new Vector2(-400f, 0f);
                Center(medal.rectTransform, rankPos, new Vector2(96f, 96f));
                medal.gameObject.SetActive(false);
                vso.FindProperty("_stickyMedal").objectReferenceValue = medal;
                vso.FindProperty("_medalGold").objectReferenceValue = mg;
                vso.FindProperty("_medalSilver").objectReferenceValue = ms;
                vso.FindProperty("_medalBronze").objectReferenceValue = mb;
                done.Add("sticky medal");
            }

            // Help popup: the shared rounded navy kit panel instead of the old HUD window with corner brackets (text unchanged)
            if (vso.FindProperty("_helpRoot").objectReferenceValue is GameObject helpRoot && helpRoot.transform.Find("Panel") is Transform helpPanel
                && helpPanel.TryGetComponent(out UnityEngine.UI.Image hp))
            {
                Panel(hp, Navy, 0.6f);
                done.Add("help popup kit panel");
            }

            vso.ApplyModifiedPropertiesWithoutUndo();

            // Sticky bar: the official Default ranking frame behind the player portrait (replaces the plain blue plate)
            if (w.Find("GlobalPage/StickyPlayer/AvatarFrame") is RectTransform plate)
            {
                done.Add(StickyFrame(plate, 140f));
                // name / detail start clear of the (wider) frame; absolute values keep the builder idempotent
                foreach (var (child, y, h) in new[] { ("Name", 22f, 46f), ("Detail", -24f, 40f) })
                {
                    if (plate.parent.Find(child) is RectTransform t)
                    {
                        t.anchoredPosition = new Vector2(-6f, y);
                        t.sizeDelta = new Vector2(372f, h);
                    }
                }
            }
            if (w.Find("PersonalPage/CommanderCard/AvatarFrame") is RectTransform cplate)
            {
                float cardH = cplate.parent is RectTransform cc ? cc.rect.height : 200f;
                done.Add("commander " + StickyFrame(cplate, cardH - 16f));
            }

            // initial sprites of templates / hidden helpers: the runtime rebinds them, but the saved scene should not keep
            // loading the old placeholders where an official replacement exists
            done.Add(ReplaceInitialSprites(view, w, mg, ms, mb));

            // Season
            SeasonTierGalleryView gallery = view.SeasonGallery;
            if (gallery != null)
            {
                var gso = new SerializedObject(gallery);
                if (gso.FindProperty("_detailState").objectReferenceValue is TMP_Text state)
                {
                    RectTransform sr = state.rectTransform;
                    Transform detail = sr.parent;
                    UnityEngine.UI.Image si;
                    if (detail.Find("StateIcon") is Transform existing) si = existing.GetComponent<UnityEngine.UI.Image>();
                    else
                    {
                        si = Image(detail, "StateIcon", RankArt("StatusIcons/T_Ranking_NotEarned.png"), Color.white, false);
                        sr.anchoredPosition += new Vector2(24f, 0f); // once: room for the icon
                        sr.sizeDelta -= new Vector2(48f, 0f);
                    }

                    si.preserveAspect = true;
                    Center(si.rectTransform, new Vector2(sr.anchoredPosition.x - sr.sizeDelta.x * 0.5f - 24f, sr.anchoredPosition.y), new Vector2(38f, 38f));
                    gso.FindProperty("_detailStateIcon").objectReferenceValue = si;
                    gso.FindProperty("_stateReached").objectReferenceValue = RankArt("StatusIcons/T_Ranking_Completed.png");
                    gso.FindProperty("_stateLocked").objectReferenceValue = RankArt("StatusIcons/T_Ranking_Locked.png");
                    gso.FindProperty("_stateNotEarned").objectReferenceValue = RankArt("StatusIcons/T_Ranking_NotEarned.png");
                }

                if (gso.FindProperty("_detailIcon").objectReferenceValue is UnityEngine.UI.Image di)
                {
                    di.preserveAspect = true;
                    di.color = Color.white;
                    di.rectTransform.sizeDelta = new Vector2(170f, 170f); // a little larger: the official badges carry detail
                    if (RankArt("RankBadges/T_Ranking_Bronze.png") is Sprite bronze) di.sprite = bronze;
                }

                if (gso.FindProperty("_heroStatusDot").objectReferenceValue is UnityEngine.UI.Image dot)
                {
                    Transform pill = dot.transform.parent;
                    UnityEngine.UI.Image hi = pill.Find("StatusIcon") is Transform existing ? existing.GetComponent<UnityEngine.UI.Image>() : Image(pill, "StatusIcon", null, Color.white, false);
                    RectTransform d = dot.rectTransform, h = hi.rectTransform;
                    h.anchorMin = d.anchorMin;
                    h.anchorMax = d.anchorMax;
                    h.pivot = d.pivot;
                    h.anchoredPosition = d.anchoredPosition;
                    h.sizeDelta = new Vector2(42f, 42f);
                    hi.preserveAspect = true;
                    hi.gameObject.SetActive(false);
                    gso.FindProperty("_heroStatusIcon").objectReferenceValue = hi;
                    gso.FindProperty("_statusCountdown").objectReferenceValue = RankArt("StatusIcons/T_Ranking_Countdown.png");
                    gso.FindProperty("_statusAlert").objectReferenceValue = RankArt("StatusIcons/T_Ranking_Alert.png");
                }

                gso.FindProperty("_heroArtUpcoming").objectReferenceValue = RankArt("Season/T_Ranking_ComingSoonCalendar.png");
                gso.ApplyModifiedPropertiesWithoutUndo();
                done.Add("season detail state icons + hero calendar / status icons");

                // Rank promotion popup: the same official badge per SeasonRankTier as the carousel and the detail
                if (view.Promotion != null)
                {
                    SerializedProperty src = gso.FindProperty("_tierIcons");
                    var pso = new SerializedObject(view.Promotion);
                    SerializedProperty dst = pso.FindProperty("_tierEmblems");
                    dst.arraySize = Mathf.Max(dst.arraySize, src.arraySize);
                    int bound = 0;
                    for (int i = 1; i < src.arraySize; i++)
                    {
                        if (src.GetArrayElementAtIndex(i).objectReferenceValue == null) continue;
                        dst.GetArrayElementAtIndex(i).objectReferenceValue = src.GetArrayElementAtIndex(i).objectReferenceValue;
                        bound++;
                    }

                    pso.ApplyModifiedPropertiesWithoutUndo();
                    done.Add($"promotion badges {bound}/7");
                }
            }

            return "V3 artwork: " + string.Join(", ", done);
        }

        public const string RankingFramePath = "AvatarFrames/T_Ranking_Frame_Default.png";

        /// <summary>Ranking-only decoration (never a cosmetic the player owns, never tied to a rank tier): the Default cyan frame
        /// as the portrait plate of the sticky "your rank" bar. Drawn BEHIND the portrait, so it never covers the face; the
        /// portrait is centred in the frame opening measured from the PNG. Not used on the podium: the gold podium art already
        /// carries crown + wings, and the frame border would cover them (see RankingsArtworkMapping.md).</summary>
        private static string ReplaceInitialSprites(LeaderboardPanelView view, Transform w, Sprite mg, Sprite ms, Sprite mb)
        {
            int n = 0;
            Sprite[] medals = { mg, ms, mb };
            foreach (string podium in new[] { "PersonalPage/PersonalPodium", "GlobalPage/Online/GlobalPodium" })
            {
                for (int i = 1; i <= 3; i++)
                {
                    if (w.Find(podium + "/Place_" + i + "/Medal") is Transform m && medals[i - 1] != null) { m.GetComponent<UnityEngine.UI.Image>().sprite = medals[i - 1]; n++; }
                    if (w.Find(podium + "/Place_" + i + "/Crown") is Transform c) { c.GetComponent<UnityEngine.UI.Image>().sprite = null; c.gameObject.SetActive(false); n++; }
                }
            }

            Sprite perfect = RankArt("CommonIcons/T_Ranking_PerfectClear.png");
            foreach (LeaderboardRecycledList list in view.GetComponentsInChildren<LeaderboardRecycledList>(true))
            {
                if (!(new SerializedObject(list).FindProperty("_template").objectReferenceValue is LeaderboardRowView row)) continue;
                var rso = new SerializedObject(row);
                if (rso.FindProperty("_medal").objectReferenceValue is UnityEngine.UI.Image medal && mg != null) { medal.sprite = mg; medal.preserveAspect = true; n++; }
                if (rso.FindProperty("_badge").objectReferenceValue is UnityEngine.UI.Image badge && perfect != null) { badge.sprite = perfect; badge.preserveAspect = true; n++; }
            }

            if (view.SeasonGallery != null)
            {
                var gso = new SerializedObject(view.SeasonGallery);
                SerializedProperty icons = gso.FindProperty("_tierIcons"), cards = gso.FindProperty("_cards");
                for (int i = 0; i < cards.arraySize && i + 1 < icons.arraySize; i++)
                {
                    if (cards.GetArrayElementAtIndex(i).FindPropertyRelative("Icon").objectReferenceValue is UnityEngine.UI.Image ci && icons.GetArrayElementAtIndex(i + 1).objectReferenceValue is Sprite s)
                    {
                        ci.sprite = s;
                        ci.preserveAspect = true;
                        n++;
                    }
                }

                if (view.Promotion != null && new SerializedObject(view.Promotion).FindProperty("_emblemImage").objectReferenceValue is UnityEngine.UI.Image pe
                    && icons.arraySize > 3 && icons.GetArrayElementAtIndex(3).objectReferenceValue is Sprite gold)
                {
                    pe.sprite = gold;
                    pe.preserveAspect = true;
                    n++;
                }
            }

            return "initial sprites " + n;
        }

        private static string StickyFrame(RectTransform plate, float maxHeight)
        {
            Sprite frame = RankArt(RankingFramePath);
            if (frame == null || !(plate.Find("Avatar") is RectTransform portrait)) return "sticky frame: kept the plate (art missing)";
            Rect open = FrameOpening(ArtRoot + "/" + RankingFramePath);
            float face = portrait.sizeDelta.y;
            float size = Mathf.Min(face * 1.04f / open.height, maxHeight / 0.86f); // the frame art fills ~86 % of its canvas height
            face = Mathf.Min(face, size * open.height / 1.04f);      // the portrait shrinks only if the card is too short
            portrait.sizeDelta = new Vector2(face, face);
            var img = plate.GetComponent<UnityEngine.UI.Image>();
            img.sprite = frame;
            img.type = UnityEngine.UI.Image.Type.Simple;
            img.preserveAspect = true;
            img.color = Color.white;
            plate.sizeDelta = new Vector2(size, size);
            portrait.anchorMin = portrait.anchorMax = new Vector2(0.5f, 0.5f);
            portrait.anchoredPosition = new Vector2((open.center.x - 0.5f) * size, (open.center.y - 0.5f) * size);
            return "sticky frame (Default, behind the portrait)";
        }

        /// <summary>Normalised transparent opening of a frame PNG (read from the file bytes; the asset is not modified).</summary>
        public static Rect FrameOpening(string path)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                tex.LoadImage(File.ReadAllBytes(path));
                Color32[] px = tex.GetPixels32();
                int w = tex.width, h = tex.height, cx = w / 2, cy = h / 2, l = cx, r = cx, d = cy, u = cy;
                while (l > 0 && px[l - 1 + cy * w].a <= 24) l--;
                while (r < w - 1 && px[r + 1 + cy * w].a <= 24) r++;
                while (d > 0 && px[cx + (d - 1) * w].a <= 24) d--;
                while (u < h - 1 && px[cx + (u + 1) * w].a <= 24) u++;
                return new Rect((float)l / w, (float)d / h, (float)(r - l + 1) / w, (float)(u - d + 1) / h);
            }
            finally
            {
                Object.DestroyImmediate(tex);
            }
        }

        // ------------------------------------------------------------------ Top 3 podium (V2.1: official podium art)

        public const string ArtRoot = "Assets/_Game/Art/GalacticRankings";
        public const float PodiumHeight = 480f;
        private static readonly Color PodiumInkDark = new Color(0.16f, 0.12f, 0.08f, 1f);

        private static Sprite RankArt(string path) => File.Exists(ArtRoot + "/" + path) ? AssetDatabase.LoadAssetAtPath<Sprite>(ArtRoot + "/" + path) : null;

        /// <summary>Each place, bottom-up: a light rank card (name line, optional YOU line, score line - separate rows, nothing
        /// on a divider), the official podium art (numerals 1 / 2 / 3 and the gold crown are baked in, so no extra medal or
        /// crown is drawn), then the larger map / avatar art on top. Order 2 - 1 - 3 unchanged; first place taller.</summary>
        private static void Podium(Transform podiumT, bool showYouLine)
        {
            if (podiumT == null) return;
            var podium = (RectTransform)podiumT;
            Off(podium, "BaseRing");
            if (podium.Find("Rays") is Transform rays && rays.TryGetComponent(out UnityEngine.UI.Image ri)) ri.color = new Color(ri.color.r, ri.color.g, ri.color.b, 0.22f);
            podium.sizeDelta = new Vector2(podium.sizeDelta.x, PodiumHeight);
            string[] pedestals = { "Podiums/T_Ranking_Podium_Gold.png", "Podiums/T_Ranking_Podium_Silver.png", "Podiums/T_Ranking_Podium_Bronze.png" };
            Color[] cardTints = { new Color(1f, 0.82f, 0.36f, 1f), new Color(0.86f, 0.9f, 0.98f, 1f), new Color(0.96f, 0.68f, 0.46f, 1f) };
            float[] widths = { 300f, 250f, 250f }, xs = { 0f, -322f, 322f }, cardH = { 150f, 138f, 124f }, pedSize = { 270f, 240f, 220f }; // three clear steps: 1 > 2 > 3
            float[] artScale = { 1.15f, 1.12f, 1.08f };
            float goldArtCentre = 0f;
            Sprite panel = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Game/Art/UI/Shop/T_Shop_Panel.png");
            for (int i = 0; i < 3; i++)
            {
                if (!(podium.Find("Place_" + (i + 1)) is RectTransform col)) continue;
                col.anchorMin = col.anchorMax = new Vector2(0.5f, 0.5f);
                col.pivot = new Vector2(0.5f, 0f);
                col.anchoredPosition = new Vector2(xs[i], -PodiumHeight * 0.5f);
                col.sizeDelta = new Vector2(widths[i], PodiumHeight);
                float Y(float fromBottom) => fromBottom - PodiumHeight * 0.5f; // column-centre coordinates

                // rank card (reuses the old platform image)
                if (col.Find("Platform") is RectTransform card && card.TryGetComponent(out UnityEngine.UI.Image ci))
                {
                    ci.sprite = panel != null ? panel : Kit("Kit_Panel");
                    ci.type = UnityEngine.UI.Image.Type.Sliced;
                    ci.pixelsPerUnitMultiplier = 1.4f;
                    ci.color = cardTints[i];
                    Center(card, new Vector2(0f, Y(cardH[i] * 0.5f)), new Vector2(widths[i] - 8f, cardH[i]));
                }

                Off(col, "Medal");  // the podium art carries the numeral
                Off(col, "Crown");  // the gold podium art carries the crown

                // official podium art between the card and the map / avatar
                Sprite pedSprite = RankArt(pedestals[i]);
                Transform pedT = col.Find("Pedestal");
                if (pedSprite != null)
                {
                    UnityEngine.UI.Image ped = pedT != null ? pedT.GetComponent<UnityEngine.UI.Image>() : Image(col, "Pedestal", pedSprite, Color.white, false);
                    ped.sprite = pedSprite;
                    ped.preserveAspect = true;
                    ped.raycastTarget = false;
                    float visBottom = i == 0 ? 0.18f : 0.32f, visTop = i == 0 ? 0.82f : 0.68f;
                    float pedBottom = cardH[i] + 6f - visBottom * pedSize[i];
                    Center(ped.rectTransform, new Vector2(0f, Y(pedBottom + pedSize[i] * 0.5f)), new Vector2(pedSize[i], pedSize[i]));
                    ped.transform.SetSiblingIndex(col.Find("Platform") != null ? col.Find("Platform").GetSiblingIndex() + 1 : 0);
                    float artBottom = pedBottom + visTop * pedSize[i] + 6f;

                    if (col.Find("Filled/Frame") is RectTransform frame)
                    {
                        float h = frame.rect.height;
                        frame.localScale = new Vector3(artScale[i], artScale[i], 1f);
                        float centre = artBottom + h * artScale[i] * 0.5f;
                        frame.anchoredPosition = new Vector2(0f, Y(centre));
                        if (i == 0) goldArtCentre = centre;
                        if (col.Find("Filled/Glow") is RectTransform glow) glow.anchoredPosition = new Vector2(0f, Y(centre));
                        if (col.Find("Empty/Ring") is RectTransform ring)
                        {
                            ring.anchoredPosition = new Vector2(0f, Y(centre));
                            ring.sizeDelta = frame.sizeDelta * artScale[i] * 0.9f;
                            if (ring.TryGetComponent(out UnityEngine.UI.Image rimg)) rimg.color = new Color(1f, 1f, 1f, 0.55f);
                        }
                    }
                }

                // card text: separate rows stacked bottom-up (score, optional YOU, name), the stack centred in the card;
                // the boxes never overlap, so no line can sit on another or on the card edge
                const float nameH = 40f, youH = 26f, gap = 2f;
                float scoreH = showYouLine ? 46f : 54f;
                float stack = scoreH + gap + (showYouLine ? youH + gap : 2f) + nameH;
                float bottom = (cardH[i] - stack) * 0.5f;
                float scoreTop = bottom + scoreH;
                float youTop = showYouLine ? scoreTop + gap + youH : scoreTop + 2f;
                CardLine(col, "Filled/Score", Y(bottom + scoreH * 0.5f), widths[i] - 30f, scoreH, i == 0 ? 44f : 38f, 28f);
                CardLine(col, "Filled/Detail", Y(scoreTop + gap + youH * 0.5f), widths[i] - 34f, youH, 22f, 18f);
                CardLine(col, "Filled/Name", Y(youTop + gap + nameH * 0.5f), widths[i] - 34f, nameH, i == 0 ? 30f : 27f, 22f);
                if (col.Find("Filled/Detail") is Transform det) det.gameObject.SetActive(showYouLine);
                if (col.Find("Empty/Text") is Transform et && et.TryGetComponent(out TextMeshProUGUI empty))
                {
                    var loc = et.GetComponent<AlienDefense.UI.Localization.LocalizedLabel>();
                    if (loc != null) Object.DestroyImmediate(loc); // fixed short label, readable at 26
                    empty.text = "OPEN SLOT";
                    empty.enableAutoSizing = false;
                    empty.fontSize = 26f;
                    empty.color = new Color(PodiumInkDark.r, PodiumInkDark.g, PodiumInkDark.b, 0.7f);
                    Center(empty.rectTransform, new Vector2(0f, Y(cardH[i] * 0.5f)), new Vector2(widths[i] - 30f, 40f));
                }
            }

            // the winner's soft shine follows the art; no crown object (the podium art has it)
            foreach (string n in new[] { "Rays", "Sparkles" })
            {
                if (podium.Find(n) is RectTransform fx) fx.anchoredPosition = new Vector2(0f, goldArtCentre - PodiumHeight * 0.5f);
            }

            // V3: no rotating sparkles (they crossed the headings above the podium); the soft rays stay
            Off(podium, "Sparkles");
            if (podium.TryGetComponent(out LeaderboardPodiumView view)) W(view, ("_crown", null), ("_sparkles", null));
        }

        private static void CardLine(Transform col, string path, float y, float width, float height, float size, float min)
        {
            if (!(col.Find(path) is Transform t) || !t.TryGetComponent(out TextMeshProUGUI txt)) return;
            Center(txt.rectTransform, new Vector2(0f, y), new Vector2(width, height));
            txt.enableAutoSizing = true;
            txt.fontSizeMax = size;
            txt.fontSizeMin = min;
            txt.color = PodiumInkDark;
            txt.alignment = TextAlignmentOptions.Center;
            txt.textWrappingMode = TextWrappingModes.NoWrap;
            txt.overflowMode = TextOverflowModes.Ellipsis;
        }

        /// <summary>Podium grows by (PodiumHeight - 400): the block keeps its top, the list title / tray below move down.</summary>
        private static void MakeRoomForPodium(Transform page, string podiumPath, string listTitle, string listWell, float extraDown = 0f)
        {
            if (!(page.Find(podiumPath) is RectTransform podium)) return;
            float grow = PodiumHeight - podium.sizeDelta.y;
            if (grow <= 0.5f) return; // already applied
            grow += extraDown;
            podium.anchoredPosition -= new Vector2(0f, grow * 0.5f + extraDown * 0.5f);
            if (listTitle != null && page.Find(listTitle) is RectTransform title) title.anchoredPosition -= new Vector2(0f, grow);
            if (page.Find(listWell) is RectTransform well) well.offsetMax -= new Vector2(0f, grow);
        }

        // ------------------------------------------------------------------ official artwork import (importer only)

        /// <summary>Approved importer settings for the owner's GalacticRankings PNGs (PNG bytes, .meta GUIDs unchanged).</summary>
        public static int ApplyArtImport()
        {
            int changed = 0;
            if (!Directory.Exists(ArtRoot)) return 0;
            foreach (string p in Directory.GetFiles(ArtRoot, "*.png", SearchOption.AllDirectories))
            {
                string path = p.Replace('\\', '/');
                if (!(AssetImporter.GetAtPath(path) is TextureImporter imp)) continue;
                byte[] head = new byte[24];
                using (FileStream fs = File.OpenRead(path)) fs.Read(head, 0, 24);
                int w = (head[16] << 24) | (head[17] << 16) | (head[18] << 8) | head[19];
                int max = w <= 256 ? 256 : 512;
                var ts = new TextureImporterSettings();
                imp.ReadTextureSettings(ts);
                TextureImporterPlatformSettings a = imp.GetPlatformTextureSettings("Android");
                bool ok = imp.textureType == TextureImporterType.Sprite && imp.spriteImportMode == SpriteImportMode.Single && ts.spriteMeshType == SpriteMeshType.FullRect
                          && !ts.spriteGenerateFallbackPhysicsShape && imp.alphaIsTransparency && !imp.mipmapEnabled && imp.sRGBTexture && !imp.isReadable
                          && imp.wrapMode == TextureWrapMode.Clamp && imp.filterMode == FilterMode.Bilinear && imp.maxTextureSize == max
                          && a.overridden && a.maxTextureSize == max && a.format == TextureImporterFormat.ASTC_4x4;
                if (ok) continue;
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.ReadTextureSettings(ts);
                ts.spriteMeshType = SpriteMeshType.FullRect;
                ts.spriteGenerateFallbackPhysicsShape = false;
                imp.SetTextureSettings(ts);
                imp.alphaSource = TextureImporterAlphaSource.FromInput;
                imp.alphaIsTransparency = true;
                imp.mipmapEnabled = false;
                imp.sRGBTexture = true;
                imp.isReadable = false;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.filterMode = FilterMode.Bilinear;
                imp.anisoLevel = 1;
                imp.maxTextureSize = max;
                a.overridden = true;
                a.maxTextureSize = max;
                a.format = TextureImporterFormat.ASTC_4x4;
                a.compressionQuality = 100;
                imp.SetPlatformTextureSettings(a);
                imp.SaveAndReimport();
                changed++;
            }

            return changed;
        }

        private static void Tray(Transform well)
        {
            if (well == null || !well.TryGetComponent(out UnityEngine.UI.Image img)) return;
            img.sprite = Kit("Kit_PanelInsetDark");
            img.color = new Color(1f, 1f, 1f, 0.42f);
        }

        private static void Panel(UnityEngine.UI.Image img, Color tint, float ppu = 1.2f)
        {
            if (img == null) return;
            img.sprite = Kit("Kit_Panel");
            img.type = UnityEngine.UI.Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = ppu;
            img.color = tint;
        }

        private static void Size(Transform parent, string child, float size, Color? color)
        {
            if (!(parent.Find(child) is Transform t) || !t.TryGetComponent(out TextMeshProUGUI txt)) return;
            if (txt.enableAutoSizing) txt.fontSizeMax = size;
            else txt.fontSize = size;
            if (color.HasValue) txt.color = color.Value;
        }

        private static void Grow(Transform parent, string path, float size)
        {
            if (!(parent.Find(path) is Transform t) || !t.TryGetComponent(out TextMeshProUGUI txt)) return;
            if (txt.enableAutoSizing) txt.fontSizeMax = Mathf.Max(txt.fontSizeMax, size);
            else txt.fontSize = Mathf.Max(txt.fontSize, size);
        }

        private static void Grow(SerializedObject so, string field, float size)
        {
            if (!(so.FindProperty(field)?.objectReferenceValue is TextMeshProUGUI txt)) return;
            if (txt.enableAutoSizing) txt.fontSizeMax = Mathf.Max(txt.fontSizeMax, size);
            else txt.fontSize = Mathf.Max(txt.fontSize, size);
        }

        private static void Off(Transform parent, string child)
        {
            if (parent.Find(child) is Transform t) t.gameObject.SetActive(false);
        }
    }
}
