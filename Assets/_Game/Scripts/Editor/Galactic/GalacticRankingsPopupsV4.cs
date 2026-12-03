using System;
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
using Object = UnityEngine.Object;

namespace AlienDefense.EditorTools.Galactic
{
    /// <summary>GALACTIC RANKINGS V4.0 (2026-12-02): Commander Profile, Level Record and How Ranking Works rebuilt on the
    /// shared kit (glossy blue header with icon + red close, rounded navy window, rounded cards, green buttons) with the
    /// official Rankings / Missions art. Content sits in vertical layout groups inside scroll views, so dynamic text never
    /// overlaps. Existing interactive objects (close, nickname input, SAVE, PUBLIC / PRIVATE, GOT IT) are kept and moved, so
    /// their wiring stays. Runs once per layout revision (marker object), therefore idempotent; called by menu 3h.</summary>
    public static class GalacticRankingsPopupsV4
    {
        public const string Revision = "V4Layout_r2";
        private const string ScenePath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        private const string HonorArtPath = "Assets/_Game/Data/Meta/Missions/MissionArtworkCatalog.asset";

        private static readonly Color Navy = new Color(0.20f, 0.27f, 0.58f, 1f);
        private static readonly Color CardTint = new Color(0.74f, 0.84f, 1f, 1f);
        private static readonly Color StatTint = new Color(0.62f, 0.75f, 1f, 1f);
        private static readonly Color Cyan = new Color(0.62f, 0.95f, 1f, 1f);
        private static readonly Color Gold = new Color(1f, 0.84f, 0.36f, 1f);
        private static readonly Color Soft = new Color(0.84f, 0.92f, 1f, 1f);
        private static readonly Color Dark = new Color(0.03f, 0.07f, 0.2f, 0.82f);

        public const float HeaderHeight = 140f;
        public const float ContentWidth = 860f;

        [MenuItem("AlienDefense/Galactic/3i. Rankings popups V4 (profile / level record / help)", false, 39)]
        private static void Menu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[RankingsPopupsV4] exit Play mode first"); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (EditorSceneManager.GetActiveScene().path != ScenePath) EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var view = Object.FindFirstObjectByType<LeaderboardPanelView>(FindObjectsInactive.Include);
            if (view == null) return;
            Debug.Log(Apply(view));
            EditorSceneManager.MarkSceneDirty(view.gameObject.scene);
            EditorSceneManager.SaveScene(view.gameObject.scene);
        }

        private static Sprite RankArt(string path) => Art(GalacticRankingsPremium.ArtRoot + "/" + path);

        private static Sprite MissionArt(string path) => Art("Assets/_Game/Art/GalacticMissions/" + path);

        public static string Apply(LeaderboardPanelView view)
        {
            var notes = new List<string>();
            // one modal backdrop for the three popups: solid dark dim (the vignette left the panel behind readable)
            var vso = new SerializedObject(view);
            var helpRoot = vso.FindProperty("_helpRoot").objectReferenceValue as GameObject;
            foreach (Transform popup in new[] { view.ProfilePopup != null ? view.ProfilePopup.transform : null, view.HistoryPopup != null ? view.HistoryPopup.transform : null, helpRoot != null ? helpRoot.transform : null })
            {
                if (popup == null || !(popup.Find("Dim") is Transform dim) || !dim.TryGetComponent(out UnityEngine.UI.Image di)) continue;
                di.sprite = null;
                di.color = new Color(0.01f, 0.02f, 0.08f, 0.8f);
                di.raycastTarget = true; // blocks clicks to the Rankings panel below
            }

            notes.Add(Profile(view));
            notes.Add(History(view));
            notes.Add(Help(view));
            // honor badges: the Galactic Missions artwork catalog (same mapping as the Missions screen)
            foreach (LeaderboardPresenter p in Object.FindObjectsByType<LeaderboardPresenter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (p.gameObject.scene != view.gameObject.scene) continue;
                var art = AssetDatabase.LoadAssetAtPath<AlienDefense.UI.Missions.MissionArtworkCatalog>(HonorArtPath);
                if (art != null) W(p, ("_honorArt", art));
                notes.Add(art != null ? "honor art = MissionArtworkCatalog" : "honor art MISSING (emblem fallback)");
            }

            return "[RankingsPopupsV4] " + string.Join("; ", notes);
        }

        // ------------------------------------------------------------------ shared chrome

        private static bool Current(Transform window) => window.Find(Revision) != null;

        private static void Mark(Transform window) => Node(window, Revision).gameObject.SetActive(false);

        /// <summary>Removes every child of the window except the named ones (kept objects are re-parented first by the caller).</summary>
        private static void Clear(Transform window, params string[] keep)
        {
            var kill = new List<GameObject>();
            foreach (Transform c in window)
            {
                if (Array.IndexOf(keep, c.name) < 0) kill.Add(c.gameObject);
            }

            foreach (GameObject g in kill) Object.DestroyImmediate(g);
        }

        /// <summary>Glossy header bar (icon, title, red close inside the bar) + a vertical scroll view below it. Returns the
        /// scroll content (vertical layout + size fitter).</summary>
        private static RectTransform Chrome(RectTransform window, string title, Sprite icon, Button close, float bottom, out ScrollRect scroll)
        {
            var wi = window.GetComponent<UnityEngine.UI.Image>();
            if (wi == null) wi = window.gameObject.AddComponent<UnityEngine.UI.Image>();
            wi.sprite = Kit("Kit_Panel");
            wi.type = UnityEngine.UI.Image.Type.Sliced;
            wi.pixelsPerUnitMultiplier = 0.6f;
            wi.color = Navy;

            UnityEngine.UI.Image bar = Image(window, "Header", Kit("Kit_Header_Blue"), new Color(0.8f, 0.88f, 1f, 1f));
            bar.pixelsPerUnitMultiplier = 0.9f;
            RectTransform h = bar.rectTransform;
            h.anchorMin = new Vector2(0f, 1f);
            h.anchorMax = new Vector2(1f, 1f);
            h.pivot = new Vector2(0.5f, 1f);
            h.offsetMin = new Vector2(16f, -16f - HeaderHeight);
            h.offsetMax = new Vector2(-16f, -16f);
            TextMeshProUGUI t = Text(h, "Title", title, 50f, Color.white);
            t.fontSizeMin = 38f;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            Stretch(t.rectTransform, 150f, 14f, 140f, 12f);
            if (icon != null)
            {
                UnityEngine.UI.Image ic = Image(h, "Icon", icon, null, false);
                Place(ic.rectTransform, new Vector2(0f, 0.5f), new Vector2(84f, 2f), new Vector2(108f, 108f));
            }

            if (close != null)
            {
                close.transform.SetParent(h, false);
                Place((RectTransform)close.transform, new Vector2(1f, 0.5f), new Vector2(-70f, 2f), new Vector2(104f, 104f));
            }

            RectTransform s = Node(window, "Scroll");
            Stretch(s, 22f, bottom, 22f, 16f + HeaderHeight + 14f);
            s.gameObject.AddComponent<RectMask2D>();
            scroll = s.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;
            scroll.viewport = s;
            RectTransform content = Node(s, "Content");
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.offsetMin = content.offsetMax = Vector2.zero;
            VerticalLayoutGroup v = content.gameObject.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(8, 8, 8, 28);
            v.spacing = 22f;
            v.childAlignment = TextAnchor.UpperCenter;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = content;
            // the bar and the scroll area sit above the window background, below the header
            h.SetAsLastSibling();
            return content;
        }

        private static RectTransform Block(Transform parent, string name, float height)
        {
            RectTransform r = Node(parent, name);
            LayoutElement le = r.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;
            le.flexibleWidth = 1f;
            return r;
        }

        private static UnityEngine.UI.Image Card(Transform parent, string name, float height, Color tint, string kit = "Kit_Panel")
        {
            RectTransform r = Block(parent, name, height);
            UnityEngine.UI.Image img = r.gameObject.AddComponent<UnityEngine.UI.Image>();
            img.sprite = Kit(kit);
            img.type = UnityEngine.UI.Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 1.4f;
            img.color = tint;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>Card that grows with its text: vertical layout with padding (title, body, extra rows).</summary>
        private static RectTransform FlowCard(Transform parent, string name, Color tint, RectOffset padding, float spacing = 10f, string kit = "Kit_Panel")
        {
            RectTransform r = Node(parent, name);
            UnityEngine.UI.Image img = r.gameObject.AddComponent<UnityEngine.UI.Image>();
            img.sprite = Kit(kit);
            img.type = UnityEngine.UI.Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 1.4f;
            img.color = tint;
            img.raycastTarget = false;
            VerticalLayoutGroup v = r.gameObject.AddComponent<VerticalLayoutGroup>();
            v.padding = padding;
            v.spacing = spacing;
            v.childAlignment = TextAnchor.UpperLeft;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            return r;
        }

        /// <summary>Wrapping text whose height comes from its content (no auto-size shrinking).</summary>
        private static TextMeshProUGUI Flow(Transform parent, string name, string text, float size, Color color, TextAlignmentOptions align = TextAlignmentOptions.TopLeft)
        {
            TextMeshProUGUI t = Text(parent, name, text, size, color, align, "Fredoka_HUD", false);
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Overflow;
            t.richText = true;
            return t;
        }

        private static TextMeshProUGUI Line(Transform parent, string name, string text, float size, Color color, TextAlignmentOptions align, Vector2 anchor, Vector2 pos, Vector2 boxSize, float min = 0f)
        {
            TextMeshProUGUI t = Text(parent, name, text, size, color, align);
            t.fontSizeMin = min > 0f ? min : Mathf.Max(18f, size * 0.8f);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Ellipsis;
            Place(t.rectTransform, anchor, pos, boxSize);
            return t;
        }

        private static UnityEngine.UI.Image Icon(Transform parent, string name, Sprite sprite, Vector2 anchor, Vector2 pos, float size)
        {
            UnityEngine.UI.Image i = Image(parent, name, sprite, null, false);
            i.preserveAspect = true;
            Place(i.rectTransform, anchor, pos, new Vector2(size, size));
            return i;
        }

        private static TextMeshProUGUI SectionTitle(Transform parent, string name, string text, Color color)
        {
            RectTransform b = Block(parent, name, 46f);
            TextMeshProUGUI t = Text(b, "Text", text, 32f, color);
            t.fontSizeMin = 26f;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            Stretch(t.rectTransform);
            return t;
        }

        private static void Style(Button b, string kit, Vector2 size)
        {
            if (b == null) return;
            var img = b.GetComponent<UnityEngine.UI.Image>();
            if (img != null)
            {
                img.sprite = Kit(kit);
                img.type = UnityEngine.UI.Image.Type.Sliced;
                img.color = Color.white;
            }

            ((RectTransform)b.transform).sizeDelta = size;
            TextMeshProUGUI label = b.GetComponentInChildren<TextMeshProUGUI>(true);
            if (label != null)
            {
                label.color = Color.white;
                label.enableAutoSizing = true;
                label.fontSizeMax = 34f;
                label.fontSizeMin = 24f;
            }
        }

        private static void SetStructs(Object target, string field, int count, Action<SerializedProperty, int> fill)
        {
            var so = new SerializedObject(target);
            SerializedProperty arr = so.FindProperty(field);
            arr.arraySize = count;
            for (int i = 0; i < count; i++) fill(arr.GetArrayElementAtIndex(i), i);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Rel(SerializedProperty e, string name, Object value) => e.FindPropertyRelative(name).objectReferenceValue = value;

        /// <summary>The list-row sprites of the Personal records template (same gold / silver / bronze / blue cards).</summary>
        private static (Sprite gold, Sprite silver, Sprite bronze, Sprite blue) RowSprites(LeaderboardPanelView view)
        {
            LeaderboardRowView row = view.PersonalList != null ? new SerializedObject(view.PersonalList).FindProperty("_template").objectReferenceValue as LeaderboardRowView : null;
            if (row == null) return (Kit("Kit_Panel"), Kit("Kit_Panel"), Kit("Kit_Panel"), Kit("Kit_Panel"));
            var so = new SerializedObject(row);
            Sprite S(string n) => so.FindProperty(n).objectReferenceValue as Sprite;
            return (S("_rowGold"), S("_rowSilver"), S("_rowBronze"), S("_rowTop10") ?? S("_rowStandard"));
        }

        // ------------------------------------------------------------------ A. Commander Profile

        private static string Profile(LeaderboardPanelView view)
        {
            LeaderboardProfilePopupView pv = view.ProfilePopup;
            if (pv == null) return "profile: none";
            var so = new SerializedObject(pv);
            var window = so.FindProperty("_window").objectReferenceValue as RectTransform;
            if (window == null) return "profile: no window";
            if (Current(window)) return "profile: up to date";

            var close = so.FindProperty("_closeButton").objectReferenceValue as Button;
            var input = so.FindProperty("_nameInput").objectReferenceValue as TMP_InputField;
            var save = so.FindProperty("_nameSave").objectReferenceValue as Button;
            var pub = so.FindProperty("_publicButton").objectReferenceValue as Button;
            var priv = so.FindProperty("_privateButton").objectReferenceValue as Button;
            foreach (Component keep in new Component[] { close, input, save, pub, priv })
            {
                if (keep != null) keep.transform.SetParent(window, false);
            }

            Clear(window, close != null ? close.name : "-", input != null ? input.name : "-", save != null ? save.name : "-", pub != null ? pub.name : "-", priv != null ? priv.name : "-");
            window.sizeDelta = new Vector2(940f, 1860f);
            window.anchoredPosition = new Vector2(0f, -10f);
            RectTransform content = Chrome(window, "COMMANDER PROFILE", RankArt("CommonIcons/T_Ranking_Players.png") ?? RankArt("CommonIcons/T_Ranking_Trophy.png"), close, 26f, out ScrollRect scroll);

            // identity card: portrait (+ real equipped frame or the neutral ranking plate), name, rank, source, name editor
            UnityEngine.UI.Image idCard = Card(content, "IdentityCard", 470f, CardTint);
            RectTransform id = idCard.rectTransform;
            RectTransform holder = Node(id, "Avatar");
            Place(holder, new Vector2(0f, 1f), new Vector2(150f, -146f), new Vector2(230f, 230f));
            UnityEngine.UI.Image plate = Icon(holder, "RankingPlate", RankArt("AvatarFrames/T_Ranking_Frame_Default.png"), new Vector2(0.5f, 0.5f), Vector2.zero, 244f);
            UnityEngine.UI.Image portrait = Icon(holder, "Portrait", null, new Vector2(0.5f, 0.5f), Vector2.zero, 170f);
            UnityEngine.UI.Image equipped = Icon(holder, "EquippedFrame", null, new Vector2(0.5f, 0.5f), Vector2.zero, 230f);
            equipped.enabled = false;
            TextMeshProUGUI name = Line(id, "Name", "Commander", 52f, Color.white, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(565f, -82f), new Vector2(530f, 66f), 34f);
            TextMeshProUGUI rank = Line(id, "Rank", "Global rank", 32f, Gold, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(565f, -142f), new Vector2(530f, 44f), 24f);
            TextMeshProUGUI source = Line(id, "Source", "GLOBAL PROFILE", 24f, Cyan, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(565f, -190f), new Vector2(530f, 34f), 20f);
            RectTransform edit = Node(id, "NameEdit");
            Place(edit, new Vector2(0.5f, 0f), new Vector2(0f, 104f), new Vector2(ContentWidth - 30f, 190f));
            if (input != null)
            {
                input.transform.SetParent(edit, false);
                Place((RectTransform)input.transform, new Vector2(0f, 1f), new Vector2(296f, -48f), new Vector2(572f, 88f));
                var ii = input.GetComponent<UnityEngine.UI.Image>();
                if (ii != null)
                {
                    ii.sprite = Kit("Kit_Capsule");
                    ii.type = UnityEngine.UI.Image.Type.Sliced;
                    ii.color = Dark;
                }

                if (input.textComponent != null)
                {
                    input.textComponent.fontSize = 32f;
                    input.textComponent.enableAutoSizing = false;
                    input.textComponent.color = Color.white;
                }

                if (input.placeholder is TMP_Text ph)
                {
                    ph.fontSize = 30f;
                    ph.color = new Color(0.7f, 0.8f, 0.95f, 0.6f);
                }
            }

            if (save != null)
            {
                save.transform.SetParent(edit, false);
                Style(save, "Kit_Button_Green", new Vector2(222f, 92f));
                Place((RectTransform)save.transform, new Vector2(1f, 1f), new Vector2(-124f, -48f), new Vector2(222f, 92f));
            }

            TextMeshProUGUI hint = Text(edit, "Hint", "3-16 characters", 25f, Soft);
            hint.fontSizeMin = 21f;
            Place(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(ContentWidth - 40f, 72f));

            // statistics: 2 columns of rounded cards with official icons
            SectionTitle(content, "StatsTitle", "COMMANDER STATISTICS", Cyan);
            RectTransform grid = Node(content, "Stats");
            GridLayoutGroup g = grid.gameObject.AddComponent<GridLayoutGroup>();
            g.cellSize = new Vector2(421f, 134f);
            g.spacing = new Vector2(18f, 18f);
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            g.constraintCount = 2;
            g.childAlignment = TextAnchor.UpperCenter;
            Sprite[] statArt =
            {
                RankArt("CommonIcons/T_Ranking_Leaderboard.png"),            // campaign score
                MissionArt("MissionIcons/T_Mission_CampaignDefender.png"),  // campaign progress
                RankArt("CommonIcons/T_Ranking_Trophy.png"),                 // victories
                RankArt("CommonIcons/T_Ranking_PerfectClear.png"),           // perfect clears
                RankArt("CommonIcons/T_Ranking_Star.png"),                   // honors
                RankArt("CommonIcons/T_Ranking_SeasonCalendar.png"),         // season rank (runtime: the official rank badge)
            };
            var statLabels = new TextMeshProUGUI[6];
            var statValues = new TextMeshProUGUI[6];
            var statIcons = new UnityEngine.UI.Image[6];
            for (int i = 0; i < 6; i++)
            {
                RectTransform c = Node(grid, "Stat_" + i);
                UnityEngine.UI.Image ci = c.gameObject.AddComponent<UnityEngine.UI.Image>();
                ci.sprite = Kit("Kit_Panel");
                ci.type = UnityEngine.UI.Image.Type.Sliced;
                ci.pixelsPerUnitMultiplier = 1.4f;
                ci.color = StatTint;
                ci.raycastTarget = false;
                statIcons[i] = Icon(c, "Icon", statArt[i], new Vector2(0f, 0.5f), new Vector2(68f, 0f), 86f);
                statLabels[i] = Line(c, "Label", "Label", 25f, Soft, TextAlignmentOptions.Left, new Vector2(0f, 0.5f), new Vector2(273f, 29f), new Vector2(282f, 36f), 19f);
                statValues[i] = Line(c, "Value", "0", 44f, i == 0 ? Gold : Color.white, TextAlignmentOptions.Left, new Vector2(0f, 0.5f), new Vector2(273f, -19f), new Vector2(282f, 58f), 28f);
            }

            // honors: official badges of the earned honors (grid, no nested horizontal scroll)
            RectTransform honors = FlowCard(content, "Honors", CardTint, new RectOffset(26, 26, 18, 24), 12f);
            RectTransform hhead = Block(honors, "Head", 48f);
            Line(hhead, "Title", "GALACTIC HONORS", 32f, Gold, TextAlignmentOptions.Left, new Vector2(0f, 0.5f), new Vector2(200f, 0f), new Vector2(400f, 46f), 26f);
            TextMeshProUGUI honorsCount = Line(hhead, "Count", "", 24f, Soft, TextAlignmentOptions.Right, new Vector2(1f, 0.5f), new Vector2(-180f, 0f), new Vector2(360f, 40f), 18f);
            RectTransform hgrid = Node(honors, "Badges");
            GridLayoutGroup hg = hgrid.gameObject.AddComponent<GridLayoutGroup>();
            hg.cellSize = new Vector2(118f, 118f);
            hg.spacing = new Vector2(16f, 14f);
            hg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            hg.constraintCount = 6;
            hg.childAlignment = TextAnchor.UpperCenter;
            var honorSlots = new Object[15];
            for (int i = 0; i < honorSlots.Length; i++)
            {
                UnityEngine.UI.Image b = Image(hgrid, "Honor_" + i, null, null, false);
                b.preserveAspect = true;
                b.gameObject.SetActive(false);
                honorSlots[i] = b;
            }

            TextMeshProUGUI honorsEmpty = Flow(honors, "Empty", "No honors yet", 25f, Soft, TextAlignmentOptions.Center);
            honorsEmpty.gameObject.SetActive(false);

            // public leaderboard visibility + sync strip
            RectTransform privacy = FlowCard(content, "Visibility", CardTint, new RectOffset(26, 26, 18, 24), 14f);
            Flow(privacy, "Title", "PUBLIC LEADERBOARD VISIBILITY", 30f, Cyan, TextAlignmentOptions.Center);
            RectTransform options = Block(privacy, "Options", 100f);
            var checks = new GameObject[2];
            Button[] opts = { pub, priv };
            for (int i = 0; i < 2; i++)
            {
                if (opts[i] == null) continue;
                opts[i].transform.SetParent(options, false);
                Style(opts[i], i == 0 ? "Kit_Button_Green" : "Kit_Tab_Idle", new Vector2(390f, 96f));
                Place((RectTransform)opts[i].transform, new Vector2(0.5f, 0.5f), new Vector2(i == 0 ? -204f : 204f, 0f), new Vector2(390f, 96f));
                if (opts[i].transform.Find("Check") is Transform oldCheck) Object.DestroyImmediate(oldCheck.gameObject);
                UnityEngine.UI.Image ck = Icon(opts[i].transform, "Check", RankArt("StatusIcons/T_Ranking_Completed.png"), new Vector2(0f, 0.5f), new Vector2(48f, 6f), 46f);
                checks[i] = ck.gameObject;
            }

            UnityEngine.UI.Image strip = Card(privacy, "SyncStrip", 92f, Dark, "Kit_Capsule");
            UnityEngine.UI.Image syncIcon = Icon(strip.transform, "Icon", RankArt("StatusIcons/T_Ranking_Information.png"), new Vector2(0f, 0.5f), new Vector2(52f, 0f), 50f);
            TextMeshProUGUI status = Text(strip.transform, "Status", "Saved on this device", 24f, Color.white, TextAlignmentOptions.Left);
            status.fontSizeMin = 19f;
            Stretch(status.rectTransform, 92f, 6f, 26f, 6f);
            TextMeshProUGUI explain = Flow(privacy, "Explain", "...", 24f, Soft);

            // best records: Personal-records style cards
            SectionTitle(content, "RecordsTitle", "BEST RECORDS", Cyan);
            (Sprite gold, Sprite silver, Sprite bronze, Sprite blue) rows = RowSprites(view);
            Sprite mg = RankArt("Medals/T_Ranking_Medal_Gold.png"), ms = RankArt("Medals/T_Ranking_Medal_Silver.png"), mb = RankArt("Medals/T_Ranking_Medal_Bronze.png");
            const int recordCount = 5;
            var recordParts = new (GameObject root, UnityEngine.UI.Image bg, UnityEngine.UI.Image medal, TextMeshProUGUI rank, UnityEngine.UI.Image thumb, TextMeshProUGUI name, TextMeshProUGUI detail, TextMeshProUGUI score, GameObject perfect)[recordCount];
            for (int i = 0; i < recordCount; i++)
            {
                UnityEngine.UI.Image row = Card(content, "Record_" + i, 124f, Color.white);
                row.sprite = i == 0 ? rows.gold : i == 1 ? rows.silver : i == 2 ? rows.bronze : rows.blue;
                RectTransform r = row.rectTransform;
                UnityEngine.UI.Image medal = Icon(r, "Medal", mg, new Vector2(0f, 0.5f), new Vector2(54f, 0f), 70f);
                TextMeshProUGUI rk = Line(r, "Rank", "4", 40f, Color.white, TextAlignmentOptions.Center, new Vector2(0f, 0.5f), new Vector2(54f, 0f), new Vector2(80f, 56f));
                RectTransform mask = Node(r, "Thumb");
                Place(mask, new Vector2(0f, 0.5f), new Vector2(166f, 0f), new Vector2(126f, 96f));
                mask.gameObject.AddComponent<RectMask2D>();
                UnityEngine.UI.Image thumb = Image(mask, "Art", null, null, false);
                thumb.preserveAspect = false;
                Stretch(thumb.rectTransform);
                TextMeshProUGUI nm = Line(r, "Name", "Level", 29f, Color.white, TextAlignmentOptions.Left, new Vector2(0f, 0.5f), new Vector2(424f, 20f), new Vector2(380f, 42f), 22f);
                TextMeshProUGUI dt = Line(r, "Detail", "", 23f, Soft, TextAlignmentOptions.Left, new Vector2(0f, 0.5f), new Vector2(424f, -24f), new Vector2(380f, 34f), 18f);
                TextMeshProUGUI sc = Line(r, "Score", "0", 38f, Gold, TextAlignmentOptions.Right, new Vector2(1f, 0.5f), new Vector2(-116f, 0f), new Vector2(170f, 56f), 26f);
                UnityEngine.UI.Image pf = Icon(r, "Perfect", RankArt("CommonIcons/T_Ranking_PerfectClear.png"), new Vector2(1f, 0.5f), new Vector2(-232f, 0f), 46f);
                recordParts[i] = (row.gameObject, row, medal, rk, thumb, nm, dt, sc, pf.gameObject);
            }

            TextMeshProUGUI recordsEmpty = Flow(content, "RecordsEmpty", "No public records yet - win a level to set your first record.", 26f, Soft, TextAlignmentOptions.Center);

            // wiring (existing fields + V4 fields)
            W(pv, ("_avatar", portrait), ("_name", name), ("_rank", rank), ("_source", source), ("_records", null), ("_emptyRoot", recordsEmpty.gameObject),
                ("_nameEditRoot", edit.gameObject), ("_nameHint", hint), ("_privacyRoot", privacy.gameObject),
                ("_publicBackground", pub != null ? pub.GetComponent<UnityEngine.UI.Image>() : null), ("_privateBackground", priv != null ? priv.GetComponent<UnityEngine.UI.Image>() : null),
                ("_optionOn", Kit("Kit_Button_Green")), ("_optionOff", Kit("Kit_Tab_Idle")), ("_privacyStatus", status), ("_privacyExplain", explain),
                ("_framePlate", plate), ("_equippedFrame", equipped), ("_seasonNeutralIcon", statArt[5]), ("_honorsCount", honorsCount), ("_honorsEmpty", honorsEmpty),
                ("_rowGold", rows.gold), ("_rowSilver", rows.silver), ("_rowBronze", rows.bronze), ("_rowStandard", rows.blue),
                ("_medalGold", mg), ("_medalSilver", ms), ("_medalBronze", mb),
                ("_syncIcon", syncIcon), ("_syncInfo", RankArt("StatusIcons/T_Ranking_Information.png")), ("_syncPending", RankArt("StatusIcons/T_Ranking_Countdown.png")),
                ("_syncDone", RankArt("StatusIcons/T_Ranking_Completed.png")), ("_syncProblem", RankArt("StatusIcons/T_Ranking_Alert.png")),
                ("_publicCheck", checks[0]), ("_privateCheck", checks[1]), ("_scroll", scroll));
            WArray(pv, "_honorEmblems", honorSlots);
            WArray(pv, "_statIcons", statIcons);
            SetStructs(pv, "_stats", 6, (e, i) =>
            {
                Rel(e, "Label", statLabels[i]);
                Rel(e, "Value", statValues[i]);
            });
            SetStructs(pv, "_recordRows", recordCount, (e, i) =>
            {
                var p = recordParts[i];
                Rel(e, "Root", p.root);
                Rel(e, "Background", p.bg);
                Rel(e, "Medal", p.medal);
                Rel(e, "Rank", p.rank);
                Rel(e, "Thumb", p.thumb);
                Rel(e, "Name", p.name);
                Rel(e, "Detail", p.detail);
                Rel(e, "Score", p.score);
                Rel(e, "Perfect", p.perfect);
            });
            Mark(window);
            return "profile rebuilt";
        }

        // ------------------------------------------------------------------ B. Level Record

        private static string History(LeaderboardPanelView view)
        {
            LevelHistoryPopupView hv = view.HistoryPopup;
            if (hv == null) return "history: none";
            var so = new SerializedObject(hv);
            var window = so.FindProperty("_window").objectReferenceValue as RectTransform;
            if (window == null) return "history: no window";
            if (Current(window)) return "history: up to date";
            var close = so.FindProperty("_closeButton").objectReferenceValue as Button;
            if (close != null) close.transform.SetParent(window, false); // a previous revision put it in the header
            Clear(window, close != null ? close.name : "-");
            window.sizeDelta = new Vector2(920f, 1500f);
            window.anchoredPosition = Vector2.zero;
            const float bottom = 30f;
            RectTransform content = Chrome(window, "LEVEL RECORD", RankArt("CommonIcons/T_Ranking_Leaderboard.png"), close, bottom, out ScrollRect scroll);

            RectTransform artRow = Block(content, "ArtRow", 262f);
            UnityEngine.UI.Image frame = Image(artRow, "Frame", Kit("Kit_Panel"), new Color(0.55f, 0.72f, 1f, 1f));
            Center(frame.rectTransform, Vector2.zero, new Vector2(420f, 262f));
            RectTransform mask = Node(frame.rectTransform, "Mask");
            Stretch(mask, 12f, 12f, 12f, 12f);
            mask.gameObject.AddComponent<RectMask2D>();
            UnityEngine.UI.Image thumb = Image(mask, "Art", null, null, false);
            thumb.preserveAspect = true;
            Stretch(thumb.rectTransform);
            TextMeshProUGUI title = Flow(content, "Title", "LEVEL", 40f, Color.white, TextAlignmentOptions.Center);

            RectTransform grid = Node(content, "Stats");
            GridLayoutGroup g = grid.gameObject.AddComponent<GridLayoutGroup>();
            g.cellSize = new Vector2(421f, 124f);
            g.spacing = new Vector2(18f, 16f);
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            g.constraintCount = 2;
            g.childAlignment = TextAnchor.UpperCenter;
            string[] labels = { "BEST SCORE", "BEST BASE HP", "WINS", "PERFECT CLEARS" };
            var values = new Object[4];
            for (int i = 0; i < 4; i++)
            {
                RectTransform c = Node(grid, "Stat_" + i);
                UnityEngine.UI.Image ci = c.gameObject.AddComponent<UnityEngine.UI.Image>();
                ci.sprite = Kit("Kit_Panel");
                ci.type = UnityEngine.UI.Image.Type.Sliced;
                ci.pixelsPerUnitMultiplier = 1.4f;
                ci.color = StatTint;
                ci.raycastTarget = false;
                Line(c, "Label", labels[i], 24f, Soft, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0f, 30f), new Vector2(390f, 34f), 19f);
                values[i] = Line(c, "Value", "0", i == 0 ? 50f : 44f, i == 0 ? Gold : Color.white, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0f, -18f), new Vector2(390f, 60f), 28f);
            }

            RectTransform prov = FlowCard(content, "Provenance", Dark, new RectOffset(92, 26, 18, 18), 4f, "Kit_Capsule");
            prov.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft; // the capsule sprite can be taller than one line
            UnityEngine.UI.Image info = Icon(prov, "Icon", RankArt("StatusIcons/T_Ranking_Information.png"), new Vector2(0f, 0.5f), new Vector2(50f, 0f), 48f);
            info.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            TextMeshProUGUI provText = Flow(prov, "Text", "", 25f, Soft);

            UnityEngine.UI.Image runsBar = Card(content, "RunsTitle", 76f, Color.white, "Kit_Tab_Idle");
            TextMeshProUGUI runsTitle = Text(runsBar.transform, "Text", "BEST RUNS", 32f, Color.white);
            Stretch(runsTitle.rectTransform, 20f, 10f, 20f, 6f);

            (Sprite gold, Sprite silver, Sprite bronze, Sprite blue) rows = RowSprites(view);
            Sprite mg = RankArt("Medals/T_Ranking_Medal_Gold.png"), ms = RankArt("Medals/T_Ranking_Medal_Silver.png"), mb = RankArt("Medals/T_Ranking_Medal_Bronze.png");
            const int runCount = 10;
            var parts = new (GameObject root, UnityEngine.UI.Image bg, UnityEngine.UI.Image medal, TextMeshProUGUI rank, TextMeshProUGUI when, TextMeshProUGUI detail, TextMeshProUGUI score, GameObject perfect)[runCount];
            for (int i = 0; i < runCount; i++)
            {
                UnityEngine.UI.Image row = Card(content, "Run_" + i, 118f, Color.white);
                row.sprite = rows.blue;
                RectTransform r = row.rectTransform;
                UnityEngine.UI.Image medal = Icon(r, "Medal", mg, new Vector2(0f, 0.5f), new Vector2(56f, 0f), 68f);
                TextMeshProUGUI rk = Line(r, "Rank", "#4", 34f, Color.white, TextAlignmentOptions.Center, new Vector2(0f, 0.5f), new Vector2(56f, 0f), new Vector2(96f, 52f), 24f);
                TextMeshProUGUI when = Line(r, "When", "", 27f, Color.white, TextAlignmentOptions.Left, new Vector2(0f, 0.5f), new Vector2(345f, 19f), new Vector2(470f, 40f), 20f);
                TextMeshProUGUI dt = Line(r, "Detail", "", 23f, Soft, TextAlignmentOptions.Left, new Vector2(0f, 0.5f), new Vector2(345f, -22f), new Vector2(470f, 34f), 18f);
                TextMeshProUGUI sc = Line(r, "Score", "0", 38f, Gold, TextAlignmentOptions.Right, new Vector2(1f, 0.5f), new Vector2(-116f, 0f), new Vector2(170f, 56f), 26f);
                UnityEngine.UI.Image pf = Icon(r, "Perfect", RankArt("CommonIcons/T_Ranking_PerfectClear.png"), new Vector2(1f, 0.5f), new Vector2(-232f, 0f), 46f);
                parts[i] = (row.gameObject, row, medal, rk, when, dt, sc, pf.gameObject);
            }

            TextMeshProUGUI empty = Flow(content, "Empty", "No runs recorded yet.", 26f, Soft, TextAlignmentOptions.Center);
            empty.gameObject.SetActive(false);

            W(hv, ("_thumbnail", thumb), ("_title", title), ("_summary", null), ("_provenanceRoot", prov.gameObject), ("_provenance", provText),
                ("_rowTop", rows.gold), ("_rowStandard", rows.blue), ("_medalGold", mg), ("_medalSilver", ms), ("_medalBronze", mb),
                ("_scroll", scroll), ("_content", content), ("_empty", empty));
            WFloat(hv, "_chromeHeight", 16f + HeaderHeight + 14f + bottom + 12f);
            WArray(hv, "_statValues", values);
            WArray(hv, "_rows");
            SetStructs(hv, "_runRows", runCount, (e, i) =>
            {
                var p = parts[i];
                Rel(e, "Root", p.root);
                Rel(e, "Background", p.bg);
                Rel(e, "Medal", p.medal);
                Rel(e, "Rank", p.rank);
                Rel(e, "When", p.when);
                Rel(e, "Detail", p.detail);
                Rel(e, "Score", p.score);
                Rel(e, "Perfect", p.perfect);
            });
            Mark(window);
            return "level record rebuilt";
        }

        // ------------------------------------------------------------------ C. How Ranking Works

        private static string Help(LeaderboardPanelView view)
        {
            var vso = new SerializedObject(view);
            var help = vso.FindProperty("_helpRoot").objectReferenceValue as GameObject;
            if (help == null || !(help.transform.Find("Panel") is RectTransform window)) return "help: none";
            if (Current(window)) return "help: up to date";
            var gotIt = vso.FindProperty("_helpClose").objectReferenceValue as Button;
            if (gotIt != null) gotIt.transform.SetParent(window, false);
            Clear(window, gotIt != null ? gotIt.name : "-");
            window.sizeDelta = new Vector2(900f, 1760f);
            window.anchoredPosition = new Vector2(0f, -10f);
            Button close = CloseButton(window, Vector2.zero, 104f);
            const float footer = 150f;
            RectTransform content = Chrome(window, "HOW RANKING WORKS", RankArt("StatusIcons/T_Ranking_Information.png"), close, footer, out ScrollRect scroll);
            if (gotIt != null)
            {
                gotIt.transform.SetAsLastSibling();
                Style(gotIt, "Kit_Button_Green", new Vector2(320f, 104f));
                Place((RectTransform)gotIt.transform, new Vector2(0.5f, 0f), new Vector2(0f, 76f), new Vector2(320f, 104f));
            }

            RankingsHelpView hv = help.GetComponent<RankingsHelpView>() ?? help.AddComponent<RankingsHelpView>();
            var pad = new RectOffset(28, 28, 20, 24);

            // level points table
            RectTransform points = FlowCard(content, "LevelPoints", CardTint, pad, 12f);
            TextMeshProUGUI pointsTitle = Flow(points, "Title", "LEVEL POINTS", 32f, Gold);
            RectTransform cells = Block(points, "Cells", 100f);
            HorizontalLayoutGroup hl = cells.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 10f;
            hl.childControlWidth = hl.childControlHeight = true;
            hl.childForceExpandWidth = hl.childForceExpandHeight = true;
            const int cellCount = 8;
            var cellParts = new (GameObject root, TextMeshProUGUI label, TextMeshProUGUI value)[cellCount];
            for (int i = 0; i < cellCount; i++)
            {
                RectTransform c = Node(cells, "Cell_" + i);
                UnityEngine.UI.Image ci = c.gameObject.AddComponent<UnityEngine.UI.Image>();
                ci.sprite = Kit("Kit_Capsule");
                ci.type = UnityEngine.UI.Image.Type.Sliced;
                ci.color = Dark;
                ci.raycastTarget = false;
                TextMeshProUGUI l = Line(c, "Label", "L" + (i + 1), 24f, Cyan, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0f, 22f), new Vector2(150f, 32f), 18f);
                TextMeshProUGUI v = Line(c, "Value", "0", 32f, Color.white, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0f, -16f), new Vector2(150f, 42f), 20f);
                cellParts[i] = (c.gameObject, l, v);
            }

            const int sectionCount = 6;
            var secParts = new (GameObject root, TextMeshProUGUI title, TextMeshProUGUI body)[sectionCount];
            GameObject exampleRoot = null;
            TextMeshProUGUI exLabel = null, exValue = null;
            for (int i = 0; i < sectionCount; i++)
            {
                RectTransform card = FlowCard(content, "Section_" + i, CardTint, pad, 10f);
                TextMeshProUGUI t = Flow(card, "Title", "", 32f, Gold);
                TextMeshProUGUI b = Flow(card, "Body", "", 27f, Color.white);
                b.lineSpacing = 6f;
                secParts[i] = (card.gameObject, t, b);
                if (i == 0)
                {
                    UnityEngine.UI.Image ex = Card(card, "Example", 92f, Dark, "Kit_Capsule");
                    exampleRoot = ex.gameObject;
                    exLabel = Text(ex.transform, "Label", "", 25f, Soft, TextAlignmentOptions.Left);
                    exLabel.fontSizeMin = 19f;
                    Stretch(exLabel.rectTransform, 30f, 8f, 190f, 8f);
                    exValue = Line(ex.transform, "Value", "0", 42f, Gold, TextAlignmentOptions.Right, new Vector2(1f, 0.5f), new Vector2(-100f, 0f), new Vector2(170f, 60f), 28f);
                }
            }

            W(hv, ("_pointsTitle", pointsTitle), ("_exampleRoot", exampleRoot), ("_exampleLabel", exLabel), ("_exampleValue", exValue), ("_scroll", scroll));
            SetStructs(hv, "_points", cellCount, (e, i) =>
            {
                Rel(e, "Root", cellParts[i].root);
                Rel(e, "Label", cellParts[i].label);
                Rel(e, "Value", cellParts[i].value);
            });
            SetStructs(hv, "_sections", sectionCount, (e, i) =>
            {
                Rel(e, "Root", secParts[i].root);
                Rel(e, "Title", secParts[i].title);
                Rel(e, "Body", secParts[i].body);
            });
            W(view, ("_helpView", hv), ("_helpHeaderClose", close), ("_helpText", null));
            Mark(window);
            return "help rebuilt";
        }
    }
}
