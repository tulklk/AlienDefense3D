using System.Linq;
using AlienDefense.UI.Leaderboard;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static AlienDefense.EditorTools.Galactic.GalacticBuild;
using static AlienDefense.EditorTools.MenuUi.MenuUiFactory;

namespace AlienDefense.EditorTools.Galactic
{
    /// <summary>GALACTIC RANKINGS V5 polish (2026-12-03), in place on the built MainMenu Rankings popup:
    ///  * the rank filters become two labelled rows - RANKING TYPE (Campaign / Power / Zombies) and TIME PERIOD (Week / Month /
    ///    All-time, + Season on the Friends campaign board while a season is live, replacing the separate ALL-TIME button);
    ///  * LEGACY / RANKS / REWARDS become one Season panel under the tabs (they looked like sub-labels of the tabs);
    ///  * podium nameplates: dark navy plate with a gold / silver / bronze rim, white name, gold score (artwork kept);
    ///    an open slot shows a dimmed alien silhouette instead of a grey box (never a made-up player);
    ///  * the Personal commander card text is larger.
    /// No data, scoring, tie-break or ranking rule changes. Absolute values: re-running gives the same scene. Run by
    /// Social/UI 2 at its end (it rebuilds the filter row) and by menu Galactic/3j.</summary>
    public static class GalacticRankingsV5
    {
        private const string ScenePath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        private const string TileRing = "Assets/_Game/Art/UI/Profile/T_Prof_TileRing.png";
        private const string AlienAvatar = "Assets/_Game/Art/Sprite/MainMenu/Avatar/Avatar.png";
        private static readonly Color Navy = new Color(0.13f, 0.2f, 0.48f, 1f);
        private static readonly Color Gold = new Color(1f, 0.84f, 0.36f, 1f);
        private static readonly Color Cyan = new Color(0.62f, 0.95f, 1f, 1f);

        // filter rows (GlobalPage coordinates, top-anchored): 136 high block, label column 218, chips share the rest
        // V5.1: one dark plate holds both rows; idle chips are dark capsules, only the selected one is green (segmented look)
        private const float SelectorY = -118f, SelectorH = 136f, RowDy = 34f, ChipH = 52f, ChipsLeft = -232f, ChipsWidth = 690f;
        private const float LabelX = -474f + 22f + 100f, LabelW = 200f;
        private const float RankShift = 144f;      // podium / list / status card move under the two rows
        private const float SeasonPanelY = -414f, SeasonPanelH = 124f, SeasonShift = 136f;

        [MenuItem("AlienDefense/Galactic/3j. Rankings V5 polish (in place)", false, 41)]
        private static void Menu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[RankingsV5] exit Play mode first"); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Scene scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Debug.Log("[RankingsV5] " + Apply(scene));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        public static string Apply(Scene scene)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "ABORT: Play mode";
            LeaderboardPanelView view = Object.FindObjectsByType<LeaderboardPanelView>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(v => v.gameObject.scene == scene);
            if (view == null) return "Rankings popup not found";
            Transform w = view.transform.Find("SafeFrame/Window");
            return string.Join("; ", Filters(view, w), SeasonActions(view, w), Podiums(w), PersonalCard(w), Sheets(view));
        }

        // ------------------------------------------------------------------ helpers

        private static TMP_Text Txt(Transform t, string path) => t != null && t.Find(path) is Transform x ? x.GetComponent<TMP_Text>() : null;

        private static void Font(TMP_Text t, float max, float min, Color color, bool bold = false)
        {
            if (t == null) return;
            t.enableAutoSizing = true;
            t.fontSizeMax = max;
            t.fontSizeMin = min;
            t.color = color;
            t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Ellipsis;
        }

        private static void Skin(Image img, string kit, Color color, float ppu = 1f)
        {
            if (img == null) return;
            img.sprite = Kit(kit);
            img.type = UnityEngine.UI.Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = ppu;
            img.color = color;
        }

        private static TMP_Text Label(Transform parent, string name, string text, string key)
        {
            TMP_Text t = parent.Find(name) is Transform x ? x.GetComponent<TMP_Text>() : Text(parent, name, text, 22f, Cyan, TextAlignmentOptions.Left, "Fredoka_SmallLabel", false);
            t.text = text;
            t.alignment = TextAlignmentOptions.Left;
            t.raycastTarget = false;
            Font(t, 23f, 16f, Cyan, true);
            var loc = t.GetComponent<AlienDefense.UI.Localization.LocalizedLabel>() ?? t.gameObject.AddComponent<AlienDefense.UI.Localization.LocalizedLabel>();
            loc.Configure(key, text);
            return t;
        }

        // ------------------------------------------------------------------ filters

        private static string Filters(LeaderboardPanelView view, Transform w)
        {
            var bar = w.Find("GlobalPage/RankSelector") as RectTransform;
            if (bar == null) return "filters: RankSelector missing (run Social/UI 2)";
            Place(bar, new Vector2(0.5f, 1f), new Vector2(0f, SelectorY), new Vector2(948f, SelectorH));
            if (bar.Find("Divider") is Transform div) div.gameObject.SetActive(false);
            // V5.1: both rows on one dark rounded plate (same style as the Season actions panel)
            Image plate = bar.Find("Backplate") is Transform bp ? bp.GetComponent<Image>() : Image(bar, "Backplate", Kit("Kit_PanelInsetDark"), null, true, false);
            Skin(plate, "Kit_PanelInsetDark", new Color(0.06f, 0.11f, 0.3f, 0.92f), 1.2f);
            plate.raycastTarget = false;
            Stretch(plate.rectTransform);
            plate.transform.SetAsFirstSibling();
            TMP_Text type = Label(bar, "TypeLabel", "RANKING TYPE", "rank.filter.type");
            Center(type.rectTransform, new Vector2(LabelX, RowDy), new Vector2(LabelW, ChipH));
            TMP_Text period = Label(bar, "PeriodLabel", "TIME PERIOD", "rank.filter.period");
            Center(period.rectTransform, new Vector2(LabelX, -RowDy), new Vector2(LabelW, ChipH));

            void Row(string[] names, float y)
            {
                const float gap = 10f;
                float wdt = (ChipsWidth - gap * (names.Length - 1)) / names.Length;
                for (int i = 0; i < names.Length; i++)
                {
                    if (!(bar.Find(names[i]) is RectTransform chip)) continue;
                    Center(chip, new Vector2(ChipsLeft + wdt * 0.5f + i * (wdt + gap), y), new Vector2(wdt, ChipH));
                    Skin(chip.GetComponent<Image>(), i == 0 ? "Kit_Button_Green" : "Kit_Capsule", Color.white);
                    Font(Txt(chip, "Label"), 24f, 15f, Color.white, true);
                }
            }

            Row(new[] { "Cat_CAMPAIGN", "Cat_POWER", "Cat_ZOMBIES" }, RowDy);
            Row(new[] { "Period_WEEK", "Period_MONTH", "Period_ALL-TIME" }, -RowDy);

            // SEASON chip (Friends campaign board while a season is live) - a copy of ALL-TIME, hidden until the presenter shows it
            Transform season = bar.Find("Period_SEASON");
            if (season == null && bar.Find("Period_ALL-TIME") is Transform allTime)
            {
                season = Object.Instantiate(allTime.gameObject, bar).transform;
                season.name = "Period_SEASON";
            }

            if (season != null)
            {
                TMP_Text l = Txt(season, "Label");
                if (l != null)
                {
                    l.text = "SEASON";
                    if (l.GetComponent<AlienDefense.UI.Localization.LocalizedLabel>() is AlienDefense.UI.Localization.LocalizedLabel loc) loc.Configure("rank.chip.season", "SEASON");
                }

                Center((RectTransform)season, new Vector2(ChipsLeft + ChipsWidth - 80f, -RowDy), new Vector2(160f, ChipH));
                season.gameObject.SetActive(false);
                var b = season.GetComponent<Button>();
                if (b != null) b.onClick.RemoveAllListeners(); // the view wires it (no copied persistent listener)
            }

            W(view, ("_rankSeasonChip", season != null ? season.GetComponent<Button>() : null), ("_rankSeasonImage", season != null ? season.GetComponent<Image>() : null),
                ("_chipActive", Kit("Kit_Button_Green")), ("_chipIdle", Kit("Kit_Capsule")));
            var so = new SerializedObject(view);
            so.FindProperty("_periodLeft").floatValue = ChipsLeft;
            so.FindProperty("_periodWidth").floatValue = ChipsWidth;
            so.FindProperty("_rankShiftAmount").floatValue = RankShift;
            so.ApplyModifiedPropertiesWithoutUndo();
            // ALLIANCE (Friends tab) sat under the FRIENDS tab like a sub-label: now at the right end of the status line
            if (w.Find("AllianceButton") is RectTransform alliance)
            {
                Place(alliance, new Vector2(0.5f, 1f), new Vector2(ChipsLeft + ChipsWidth - 92f, -370f), new Vector2(184f, 50f)); // right edge = the chips' right edge
                Font(Txt(alliance, "Label"), 22f, 15f, Color.white, true);
            }

            return "filters: 2 labelled rows + SEASON chip, alliance button on the status line";
        }

        // ------------------------------------------------------------------ season actions

        private static string SeasonActions(LeaderboardPanelView view, Transform w)
        {
            Transform panel = w.Find("SeasonActions");
            if (panel == null) panel = Node(w, "SeasonActions");
            var prt = (RectTransform)panel;
            Place(prt, new Vector2(0.5f, 1f), new Vector2(0f, SeasonPanelY), new Vector2(948f, SeasonPanelH));
            Image bg = panel.GetComponent<Image>() ?? panel.gameObject.AddComponent<Image>();
            Skin(bg, "Kit_PanelInsetDark", new Color(0.06f, 0.11f, 0.3f, 0.92f), 1.2f);
            bg.raycastTarget = false;
            if (w.Find("Tabs") is Transform tabs && panel.GetSiblingIndex() < tabs.GetSiblingIndex()) panel.SetSiblingIndex(tabs.GetSiblingIndex());

            var actions = new[] { ("SeasonHistoryButton", -310f, "Kit_Button_Purple"), ("SeasonRanksButton", 0f, "Kit_Button_Blue"), ("SeasonRewardsButton", 310f, "Kit_Button_Gold") };
            foreach (var (name, x, kit) in actions)
            {
                Transform b = panel.Find(name) ?? w.Find(name);
                if (b == null) continue;
                if (b.parent != panel) b.SetParent(panel, false);
                Center((RectTransform)b, new Vector2(x, 0f), new Vector2(292f, 90f));
                Skin(b.GetComponent<Image>(), kit, Color.white);
                Font(Txt(b, "Label"), 30f, 18f, kit == "Kit_Button_Gold" ? new Color(0.33f, 0.16f, 0.02f, 1f) : Color.white, true);
            }

            panel.gameObject.SetActive(false);
            var shift = new System.Collections.Generic.List<Object>();
            foreach (string p in new[] { "GlobalPage/Online/SyncLine", "GlobalPage/Online/GlobalPodium", "GlobalPage/Online/ListWell", "GlobalPage/NetworkCard",
                         "SeasonPage/SeasonHero", "SeasonPage/RanksTitle", "SeasonPage/TierCarousel", "SeasonPage/TierDetail", "SeasonPage/Note" })
            {
                if (w.Find(p) is RectTransform rt) shift.Add(rt);
            }

            W(view, ("_seasonActions", panel.gameObject));
            WArray(view, "_seasonShift", shift.ToArray());
            WFloat(view, "_seasonShiftAmount", SeasonShift);
            return "season actions panel (" + shift.Count + " items move)";
        }

        // ------------------------------------------------------------------ podiums

        private static string Podiums(Transform w)
        {
            int n = 0;
            foreach (string podium in new[] { "GlobalPage/Online/GlobalPodium", "PersonalPage/PersonalPodium" })
            {
                Transform p = w.Find(podium);
                if (p == null) continue;
                var places = new[] { ("Place_1", new Color(1f, 0.8f, 0.3f, 1f)), ("Place_2", new Color(0.75f, 0.86f, 1f, 1f)), ("Place_3", new Color(0.96f, 0.6f, 0.32f, 1f)) };
                foreach (var (name, rim) in places)
                {
                    Transform place = p.Find(name);
                    if (place == null) continue;
                    if (place.Find("Platform") is RectTransform plate)
                    {
                        Skin(plate.GetComponent<Image>(), "Kit_Panel", Navy, 1.2f);
                        Image ring = plate.Find("PlateRim") is Transform r ? r.GetComponent<Image>() : Image(plate, "PlateRim", Art(TileRing), rim, true, false);
                        ring.sprite = Art(TileRing);
                        ring.type = UnityEngine.UI.Image.Type.Sliced;
                        ring.pixelsPerUnitMultiplier = 1.4f;
                        ring.color = rim;
                        ring.raycastTarget = false;
                        Stretch(ring.rectTransform, -3f, -3f, -3f, -3f);
                    }

                    bool first = name == "Place_1";
                    Font(Txt(place, "Filled/Name"), first ? 28f : 25f, 15f, Color.white, true);
                    Font(Txt(place, "Filled/Score"), first ? 38f : 34f, 22f, Gold, true);
                    Font(Txt(place, "Filled/Detail"), 20f, 14f, Cyan, true);
                    if (place.Find("Empty/Ring") is Transform er && er.GetComponent<Image>() is Image silhouette)
                    {
                        silhouette.sprite = Art(AlienAvatar) ?? silhouette.sprite; // an alien silhouette, not a player
                        silhouette.type = UnityEngine.UI.Image.Type.Simple;
                        silhouette.preserveAspect = true;
                        silhouette.color = new Color(0.08f, 0.14f, 0.34f, 0.9f);
                    }

                    Font(Txt(place, "Empty/Text"), 24f, 16f, new Color(0.8f, 0.88f, 1f, 0.8f), true);
                    n++;
                }
            }

            return "podium plates " + n;
        }

        // ------------------------------------------------------------------ season sheets (V5.1)

        private const string TrophyIcon = "Assets/_Game/Art/GalacticRankings/CommonIcons/T_Ranking_Trophy.png";
        private const string CalendarIcon = "Assets/_Game/Art/GalacticRankings/CommonIcons/T_Ranking_SeasonCalendar.png";
        private const string PlayersIcon = "Assets/_Game/Art/GalacticRankings/CommonIcons/T_Ranking_Players.png";
        private static readonly Color WindowNavy = new Color(0.20f, 0.27f, 0.58f, 1f);   // Friends / Profile window
        private static readonly Color HeaderTint = new Color(0.8f, 0.88f, 1f, 1f);
        private static readonly Color BannerTint = new Color(0.42f, 0.53f, 1f, 1f);
        private static readonly Color ListWell = new Color(0.15f, 0.21f, 0.50f, 1f);
        private static readonly Color RowTint = new Color(0.30f, 0.43f, 0.88f, 1f);
        private static readonly Color Soft = new Color(0.86f, 0.93f, 1f, 1f);
        private const float SheetW = 960f, SheetH = 1800f, SheetTop = SheetH * 0.5f;

        internal static string Sheets(LeaderboardPanelView view)
        {
            var so = new SerializedObject(view);
            int n = 0;
            foreach (var (field, icon) in new[] { ("_rewardsSheet", TrophyIcon), ("_historySheet", CalendarIcon), ("_dossierSheet", PlayersIcon) })
            {
                if (!(so.FindProperty(field)?.objectReferenceValue is GalacticSheetView sheet)) continue;
                Sheet(sheet, Art(icon));
                n++;
            }

            return "season sheets in the game kit: " + n;
        }

        /// <summary>GALACTIC SEASON REWARDS / LEGACY ARCHIVE / COMMANDER DOSSIER in the shared kit (navy rounded window, glossy
        /// blue header with icon + red close, list well, kit row cards). Only sprites, colours and rects; same objects and
        /// bindings. Also called after a full rebuild of the sheets (GalacticMenuBuilder.BuildSeasonExtrasInto).</summary>
        internal static void Sheet(GalacticSheetView sheet, Sprite icon)
        {
            Transform w = sheet.transform.Find("SafeFrame/Window");
            if (w == null) return;
            var wr = (RectTransform)w;
            Skin(w.GetComponent<Image>(), "Kit_Panel", WindowNavy, 0.6f);
            Center(wr, new Vector2(0f, -10f), new Vector2(SheetW, SheetH));

            // header: glossy blue plate across the top, icon left, title centred, red close inside on the right
            if (w.Find("Header") is RectTransform header)
            {
                Skin(header.GetComponent<Image>(), "Kit_Header_Blue", HeaderTint, 0.9f);
                header.anchorMin = new Vector2(0f, 1f);
                header.anchorMax = new Vector2(1f, 1f);
                header.pivot = new Vector2(0.5f, 1f);
                header.offsetMin = new Vector2(16f, -156f);
                header.offsetMax = new Vector2(-16f, -16f);
                if (Txt(header, "Title") is TMP_Text title)
                {
                    Font(title, 50f, 30f, Color.white, true);
                    title.alignment = TextAlignmentOptions.Center;
                    Stretch(title.rectTransform, 170f, 16f, 170f, 12f);
                }

                Image ic = header.Find("HeaderIcon") is Transform hi ? hi.GetComponent<Image>() : Image(header, "HeaderIcon", icon, Color.white, false, false);
                ic.sprite = icon;
                ic.type = UnityEngine.UI.Image.Type.Simple;
                ic.preserveAspect = true;
                ic.raycastTarget = false;
                ic.gameObject.SetActive(icon != null);
                Place(ic.rectTransform, new Vector2(0f, 0.5f), new Vector2(96f, 4f), new Vector2(112f, 112f));
            }

            if (w.Find("CloseButton") is RectTransform close)
            {
                Place(close, new Vector2(1f, 1f), new Vector2(-90f, -86f), new Vector2(108f, 108f));
                close.SetAsLastSibling(); // above the header
                if (w.Find("Confirm") is Transform confirm) confirm.SetAsLastSibling(); // the confirm dialog stays on top of everything
            }

            if (Txt(w, "Subtitle") is TMP_Text sub)
            {
                Center(sub.rectTransform, new Vector2(0f, SheetTop - 192f), new Vector2(840f, 44f));
                Font(sub, 27f, 18f, Cyan, true);
                sub.alignment = TextAlignmentOptions.Center;
            }

            // banner card (tier / season / score)
            if (w.Find("Banner") is RectTransform banner)
            {
                Skin(banner.GetComponent<Image>(), "Kit_Panel", BannerTint, 1.1f);
                Center(banner, new Vector2(0f, SheetTop - 330f), new Vector2(880f, 200f));
                if (Txt(banner, "Headline") is TMP_Text head)
                {
                    Center(head.rectTransform, new Vector2(0f, 42f), new Vector2(820f, 74f));
                    head.enableAutoSizing = true;
                    head.fontSizeMax = 54f;
                    head.fontSizeMin = 30f;
                    head.fontStyle = FontStyles.Bold;
                }

                if (Txt(banner, "Line") is TMP_Text line)
                {
                    Center(line.rectTransform, new Vector2(0f, -16f), new Vector2(820f, 40f));
                    Font(line, 27f, 17f, Color.white, true);
                    line.alignment = TextAlignmentOptions.Center;
                }

                if (banner.Find("ProgressTrack") is RectTransform track)
                {
                    Skin(track.GetComponent<Image>(), "Kit_PanelInsetDark", new Color(0.12f, 0.2f, 0.5f, 1f), 2.4f);
                    Center(track, new Vector2(0f, -64f), new Vector2(720f, 28f));
                }
            }

            if (Txt(w, "Status") is TMP_Text status)
            {
                Center(status.rectTransform, new Vector2(0f, SheetTop - 478f), new Vector2(860f, 70f));
                status.enableAutoSizing = true;
                status.fontSizeMax = 25f;
                status.fontSizeMin = 17f;
                status.textWrappingMode = TextWrappingModes.Normal;
                status.alignment = TextAlignmentOptions.Center;
            }

            // list: navy well under the rows (the Friends Center list style)
            const float wellTop = 530f;
            if (w.Find("Viewport") is RectTransform viewport)
            {
                Image well = w.Find("ListWell") is Transform lw ? lw.GetComponent<Image>() : Image(w, "ListWell", Kit("Kit_Panel"), null, true, false);
                Skin(well, "Kit_Panel", ListWell, 1.2f);
                well.raycastTarget = false;
                Stretch(well.rectTransform, 28f, 40f, 28f, wellTop);
                if (well.transform.GetSiblingIndex() > viewport.GetSiblingIndex()) well.transform.SetSiblingIndex(viewport.GetSiblingIndex());
                Stretch(viewport, 44f, 56f, 44f, wellTop + 16f);
                if (viewport.Find("Content") is RectTransform content && content.GetComponent<VerticalLayoutGroup>() is VerticalLayoutGroup vl)
                {
                    vl.spacing = 14f;
                    vl.padding = new RectOffset(0, 0, 4, 12);
                    if (content.Find("RowTemplate") is Transform row) Row(row);
                }
            }

            if (Txt(w, "Empty") is TMP_Text empty)
            {
                Center(empty.rectTransform, new Vector2(0f, -120f), new Vector2(780f, 260f));
                empty.enableAutoSizing = true;
                empty.fontSizeMax = 32f;
                empty.fontSizeMin = 22f;
                empty.color = Soft;
                empty.fontStyle = FontStyles.Bold;
                empty.textWrappingMode = TextWrappingModes.Normal;
                // dimmed header icon above the message (child of the text: shown / hidden with it)
                Sprite emptyIcon = w.Find("Header/HeaderIcon") is Transform hi2 ? hi2.GetComponent<Image>().sprite : null;
                Image ei = empty.transform.Find("Icon") is Transform eit ? eit.GetComponent<Image>() : Image(empty.transform, "Icon", emptyIcon, Color.white, false, false);
                ei.sprite = emptyIcon;
                ei.type = UnityEngine.UI.Image.Type.Simple;
                ei.preserveAspect = true;
                ei.color = new Color(1f, 1f, 1f, 0.35f);
                ei.raycastTarget = false;
                ei.gameObject.SetActive(emptyIcon != null);
                Place(ei.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 110f), new Vector2(180f, 180f));
            }

            if (w.Find("Confirm/Panel") is RectTransform cPanel) Skin(cPanel.GetComponent<Image>(), "Kit_Panel", WindowNavy, 0.8f);
        }

        /// <summary>Row template: kit card, white title, gold detail (reward amounts / rank lines), cyan section headers.</summary>
        private static void Row(Transform row)
        {
            Skin(row.GetComponent<Image>(), "Kit_Panel", RowTint, 1.2f);
            if (row.GetComponent<LayoutElement>() is LayoutElement le) le.minHeight = le.preferredHeight = 116f;
            if (row.GetComponent<AllianceRowView>() is AllianceRowView view) WFloat(view, "_headerHeight", 64f); // section titles: no card-sized gap
            if (Txt(row, "Name") is TMP_Text name)
            {
                Place(name.rectTransform, new Vector2(0f, 0.5f), new Vector2(34f + 250f, 19f), new Vector2(500f, 44f));
                Font(name, 32f, 22f, Color.white, true);
                name.alignment = TextAlignmentOptions.Left;
            }

            if (Txt(row, "Detail") is TMP_Text detail)
            {
                Place(detail.rectTransform, new Vector2(0f, 0.5f), new Vector2(34f + 250f, -24f), new Vector2(500f, 36f));
                Font(detail, 25f, 16f, Gold, true);
                detail.alignment = TextAlignmentOptions.Left;
            }

            if (Txt(row, "Header") is TMP_Text h)
            {
                Place(h.rectTransform, new Vector2(0f, 0.5f), new Vector2(20f + 410f, -4f), new Vector2(820f, 50f));
                Font(h, 28f, 18f, Cyan, true);
                h.alignment = TextAlignmentOptions.Left;
            }
        }

        // ------------------------------------------------------------------ personal card

        private static string PersonalCard(Transform w)
        {
            Transform c = w.Find("PersonalPage/CommanderCard");
            if (c == null) return "personal card missing";
            Font(Txt(c, "Level"), 30f, 22f, Color.white);
            Font(Txt(c, "Perfect"), 28f, 20f, new Color(0.45f, 1f, 0.55f, 1f));
            Font(Txt(c, "Best"), 28f, 18f, Gold, true); // ONLINE RANK (the server board) - clearly apart from the device score
            if (c.Find("Best") is RectTransform best) Center(best, new Vector2(-55f, -64f), new Vector2(410f, 36f));
            Font(Txt(c, "ScoreLabel"), 23f, 16f, Cyan, true);
            Font(Txt(c, "Visibility"), 23f, 16f, Color.white);
            return "personal card text";
        }
    }
}
