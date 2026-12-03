using System.Collections.Generic;
using AlienDefense.UI.MainMenu;
using AlienDefense.UI.Missions;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static AlienDefense.EditorTools.Galactic.GalacticBuild;
using static AlienDefense.EditorTools.MenuUi.MenuUiFactory;

namespace AlienDefense.EditorTools.Galactic
{
    /// <summary>GALACTIC MISSIONS premium cartoon pass (2026-12-02). Restyles the popup built by menu 3 with the shared UI
    /// kit of Galactic Mail / Shop / MainMenu: glossy blue header bar + red close, rounded Kit_Panel window and cards, green
    /// active / blue idle tabs (Kit_Tab_*), lime-green primary actions, real chest art on the reward track, larger type,
    /// fewer nested cyan outlines, and a complete EVENT empty state (existing saucer art, no particles). Layout / colours /
    /// sprites only: mission data, rules, rewards and the presenter flow are untouched. Idempotent; Edit mode only; called
    /// at the end of menu 3 so a rebuild keeps the premium look.</summary>
    public static class GalacticMissionsPremium
    {
        private const string ScenePath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        private const string ChestClosed = "Assets/_Game/Art/Sprite/MainMenu/Reward/chest.png";
        private const string ChestOpen = "Assets/_Game/Art/Sprite/MainMenu/Reward/openchest.png";
        private const string SaucerArt = "Assets/_Game/Art/UFO/Saucers/Icons/Icon_Saucer_001_GalacticScout.png";

        // layout (window 1000 x 1880, top-anchored)
        public const float HeaderHeight = 150f;
        public const float TabY = -270f;
        public const float TabHeight = 100f;
        public const float BlockTop = 352f;      // objectives / honors / chapter bar start below the tab row
        public const float ObjectivesHeight = 360f; // V2.1: +16 for larger chests, still 5 cards visible on 20:9
        public const float HonorsHeight = 132f;
        public const float ChapterBarHeight = 68f;

        private static readonly Color CardText = new Color(0.97f, 0.99f, 1f, 1f);
        private static readonly Color CardSub = new Color(0.82f, 0.92f, 1f, 1f);
        private static readonly Color Cyan = new Color(0.62f, 0.95f, 1f, 1f);
        private static readonly Color Lime = new Color(0.55f, 1f, 0.4f, 1f);
        private static readonly Color Done = new Color(0.36f, 0.95f, 0.5f, 1f);

        [MenuItem("AlienDefense/Galactic/3g. Premium Missions UI (after 3)", false, 37)]
        private static void Menu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[MissionsPremium] exit Play mode first");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Debug.Log(ApplyToScene(true));
        }

        /// <summary>Opens MainMenu if needed, restyles the Missions popup, saves when asked.</summary>
        public static string ApplyToScene(bool save)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "ABORT: exit Play mode first";
            if (EditorSceneManager.GetActiveScene().path != ScenePath) EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var view = Object.FindFirstObjectByType<MissionsPanelView>(FindObjectsInactive.Include);
            if (view == null) return "[MissionsPremium] MissionsPanelView not found - run Galactic menu 3 first";
            string r = Apply(view);
            EditorSceneManager.MarkSceneDirty(view.gameObject.scene);
            if (save) EditorSceneManager.SaveScene(view.gameObject.scene);
            return r;
        }

        public static string Apply(MissionsPanelView view)
        {
            var notes = new List<string>();
            var so = new SerializedObject(view);
            Transform root = view.transform;
            Transform window = root.Find("SafeFrame/Window");
            if (window == null) return "[MissionsPremium] SafeFrame/Window not found";

            Window(window, notes);
            Header(window, so, notes);
            Tabs(window, view, notes);
            Objectives(so, notes);
            HonorsAndChapters(window, notes);
            ListWell(view, so, notes);
            MissionCard(so.FindProperty("_cardTemplate").objectReferenceValue as MissionCardView, notes);
            ChapterTemplate(so.FindProperty("_chapterTemplate").objectReferenceValue as ChapterHeaderView, notes);
            BadgeTemplate(so.FindProperty("_badgeTemplate").objectReferenceValue as AchievementBadgeView, notes);
            DetailsPopup(root.Find("HonorDetails"), notes);
            EventEmpty(view, notes);
            OfficialArtwork(view, notes); // after Objectives / templates: official art wins over the kit fallbacks

            WFloat(view, "_listTopDaily", BlockTop + ObjectivesHeight + 14f);
            WFloat(view, "_listTopAchievements", BlockTop + HonorsHeight + 14f);
            WFloat(view, "_listTopCampaign", BlockTop + ChapterBarHeight + 10f);
            return "[MissionsPremium] " + string.Join("; ", notes);
        }

        // ------------------------------------------------------------------ chrome

        private static void Window(Transform window, List<string> notes)
        {
            var img = window.GetComponent<Image>();
            img.sprite = Kit("Kit_Panel");
            img.type = UnityEngine.UI.Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 0.6f; // a soft, large corner on the 1000-unit window
            img.color = new Color(0.20f, 0.27f, 0.58f, 1f); // deep navy body, the glossy rim reads as a soft edge
            Off(window, "Scanlines");
            Off(window, "HeaderIconGlow");
            notes.Add("window = Kit_Panel navy (scanlines / icon glow off)");
        }

        private static void Header(Transform window, SerializedObject so, List<string> notes)
        {
            Transform header = window.Find("Header");
            var bar = header.GetComponent<Image>();
            bar.sprite = Kit("Kit_Header_Blue");
            bar.type = UnityEngine.UI.Image.Type.Sliced;
            bar.pixelsPerUnitMultiplier = 0.9f;
            bar.color = new Color(0.8f, 0.88f, 1f, 1f);
            var rt = (RectTransform)header;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(16f, -16f - HeaderHeight);
            rt.offsetMax = new Vector2(-16f, -16f);

            TextMeshProUGUI title = header.GetComponentInChildren<TextMeshProUGUI>(true);
            if (title != null)
            {
                Stretch(title.rectTransform, 160f, 18f, 150f, 14f);
                title.alignment = TextAlignmentOptions.Center;
                title.color = Color.white;
                title.enableAutoSizing = true;
                title.fontSizeMax = 60f;
                title.fontSizeMin = 46f;
                title.textWrappingMode = TextWrappingModes.NoWrap;
            }

            var icon = window.Find("HeaderIcon") as RectTransform;
            if (icon != null)
            {
                icon.SetParent(header, false);
                Place(icon, new Vector2(0f, 0.5f), new Vector2(92f, 4f), new Vector2(124f, 124f));
            }

            var close = window.Find("CloseButton") as RectTransform;
            if (close == null) close = header.Find("CloseButton") as RectTransform;
            if (close != null)
            {
                close.SetParent(header, false);
                Place(close, new Vector2(1f, 0.5f), new Vector2(-78f, 2f), new Vector2(112f, 112f));
            }

            Line(so, "_countdownText", 30f, Cyan, new Vector2(-232f, -16f - HeaderHeight - 25f), new Vector2(440f, 44f));
            Line(so, "_summaryText", 30f, CardText, new Vector2(232f, -16f - HeaderHeight - 25f), new Vector2(440f, 44f));
            Chip(so, "_countdownText", "_countdownChip");
            Chip(so, "_summaryText", "_summaryChip");
            Line(so, "_balanceTag", 22f, new Color(1f, 0.85f, 0.4f, 0.95f), new Vector2(330f, TabY - TabHeight * 0.5f - 18f), new Vector2(300f, 30f));
            notes.Add("header = Kit_Header_Blue bar with icon + centred title + red close (Mail style)");
        }

        /// <summary>V2.1: a soft navy capsule behind a status line (reset countdown / completed counter), text centred.</summary>
        private static void Chip(SerializedObject so, string field, string chipField)
        {
            var t = so.FindProperty(field).objectReferenceValue as TextMeshProUGUI;
            if (t == null) return;
            Transform parent = t.transform.parent;
            string name = t.name + "Chip";
            Transform old = parent.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            Image chip = Image(parent, name, Kit("Kit_Capsule"), new Color(0.03f, 0.07f, 0.2f, 0.7f), true, false);
            var rt = chip.rectTransform;
            rt.anchorMin = t.rectTransform.anchorMin;
            rt.anchorMax = t.rectTransform.anchorMax;
            rt.pivot = t.rectTransform.pivot;
            rt.anchoredPosition = t.rectTransform.anchoredPosition;
            rt.sizeDelta = t.rectTransform.sizeDelta + new Vector2(0f, 4f);
            chip.transform.SetSiblingIndex(t.transform.GetSiblingIndex());
            t.alignment = TextAlignmentOptions.Center;
            t.margin = new Vector4(18f, 0f, 18f, 0f);
            W(so.targetObject, (chipField, chip.gameObject));
        }

        private static void Line(SerializedObject so, string field, float size, Color color, Vector2 pos, Vector2 box)
        {
            var t = so.FindProperty(field).objectReferenceValue as TextMeshProUGUI;
            if (t == null) return;
            Place(t.rectTransform, new Vector2(0.5f, 1f), pos, box);
            t.enableAutoSizing = false;
            t.fontSize = size;
            t.color = color;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Ellipsis;
        }

        private static void Tabs(Transform window, MissionsPanelView view, List<string> notes)
        {
            string[] names = { "Tab_DAILY", "Tab_WEEKLY", "Tab_CAMPAIGN", "Tab_HONORS", "Tab_EVENT" };
            const float w = 184f, gap = 6f;
            for (int i = 0; i < names.Length; i++)
            {
                Transform tab = window.Find(names[i]);
                if (tab == null) continue;
                var img = tab.GetComponent<Image>();
                img.sprite = Kit("Kit_Tab_Idle");
                img.type = UnityEngine.UI.Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 1.4f;
                img.color = Color.white;
                Place((RectTransform)tab, new Vector2(0.5f, 1f), new Vector2((i - 2) * (w + gap), TabY), new Vector2(w, TabHeight));
                foreach (TextMeshProUGUI label in tab.GetComponentsInChildren<TextMeshProUGUI>(true))
                {
                    if (label.name == "Count") continue; // badge number
                    label.font = FontOf(label, "Fredoka_Button");
                    label.enableAutoSizing = true;
                    label.fontSizeMax = 32f;
                    label.fontSizeMin = 26f;
                    label.color = Color.white;
                    label.textWrappingMode = TextWrappingModes.NoWrap;
                    label.overflowMode = TextOverflowModes.Overflow;
                    Stretch(label.rectTransform, 8f, 14f, 8f, 8f);
                }

                NotificationBadgeView badge = tab.GetComponentInChildren<NotificationBadgeView>(true);
                if (badge != null) Center((RectTransform)badge.transform, new Vector2(w * 0.5f - 20f, TabHeight * 0.5f - 22f), new Vector2(48f, 48f)); // inside the tab corner, clear of the counters
            }

            W(view, ("_tabActive", Kit("Kit_Tab_Active")), ("_tabIdle", Kit("Kit_Tab_Idle")));
            notes.Add("tabs = Kit_Tab_Active (green) / Kit_Tab_Idle (blue), 184x100, labels 26-32");
        }

        private static TMP_FontAsset FontOf(TextMeshProUGUI label, string preset)
        {
            TextMeshProUGUI probe = Text(label.transform.parent, "__probe", "x", 10f, Color.white, TextAlignmentOptions.Center, preset);
            TMP_FontAsset f = probe.font;
            Material m = probe.fontSharedMaterial;
            Object.DestroyImmediate(probe.gameObject);
            if (m != null) label.fontSharedMaterial = m;
            return f != null ? f : label.font;
        }

        // ------------------------------------------------------------------ daily / weekly block

        private static void Objectives(SerializedObject so, List<string> notes)
        {
            var header = so.FindProperty("_objectives").objectReferenceValue as MissionObjectivesHeaderView;
            if (header == null) return;
            var panel = (RectTransform)header.transform;
            Panel(panel.GetComponent<Image>(), new Color(0.62f, 0.74f, 1f, 1f));
            Place(panel, new Vector2(0.5f, 1f), new Vector2(0f, -BlockTop - ObjectivesHeight * 0.5f), new Vector2(948f, ObjectivesHeight));
            Off(panel, "Accent");

            var hso = new SerializedObject(header);
            Txt(hso, "_title", 34f, Color.white);
            Txt(hso, "_claimsLine", 28f, CardText);
            Txt(hso, "_nextLine", 26f, Cyan);
            MoveY(hso, "_title", 128f);
            MoveY(hso, "_claimsLine", 86f);
            MoveY(hso, "_nextLine", 50f);
            Txt(hso, "_ringValue", 56f, Color.white);
            Txt(hso, "_ringCaption", 24f, Cyan);
            var orbit = hso.FindProperty("_ringOrbit").objectReferenceValue as RectTransform;
            if (orbit != null) orbit.GetComponent<Image>().color = new Color(0.55f, 0.9f, 1f, 0.28f);
            var claimAll = hso.FindProperty("_claimAllButton").objectReferenceValue as Button;
            if (claimAll != null)
            {
                Primary(claimAll);
                Center((RectTransform)claimAll.transform, new Vector2(334f, 122f), new Vector2(248f, 90f)); // >= 88-unit touch target
            }

            var track = hso.FindProperty("_track").objectReferenceValue as MilestoneBarView;
            if (track != null)
            {
                Sprite closed = Art(ChestClosed), open = Art(ChestOpen);
                W(track, ("_chestClosed", closed), ("_chestOpen", open));
                var tso = new SerializedObject(track);
                tso.FindProperty("_lockedChestTint").colorValue = new Color(0.84f, 0.88f, 1f, 1f); // dimmed, still clearly a chest
                var trackRoot = (RectTransform)track.transform;
                Center(trackRoot, new Vector2(70f, -100f), new Vector2(600f, 160f));
                var fill = tso.FindProperty("_fill").objectReferenceValue as RectTransform;
                if (fill != null && fill.parent is RectTransform bar)
                {
                    Center(bar, new Vector2(0f, -14f), new Vector2(580f, 30f));
                    var barImg = bar.GetComponent<Image>();
                    if (barImg != null)
                    {
                        barImg.sprite = Kit("Kit_Capsule");
                        barImg.type = UnityEngine.UI.Image.Type.Sliced;
                        barImg.color = Color.white;
                    }
                }

                SerializedProperty nodes = tso.FindProperty("_nodes");
                for (int i = 0; i < nodes.arraySize; i++)
                {
                    SerializedProperty n = nodes.GetArrayElementAtIndex(i);
                    var node = n.FindPropertyRelative("Root").objectReferenceValue as RectTransform;
                    if (node != null)
                    {
                        node.sizeDelta = new Vector2(116f, 116f);
                        node.anchoredPosition = new Vector2(node.anchoredPosition.x, 80f); // chests sit above the bar
                    }

                    var chest = n.FindPropertyRelative("Chest").objectReferenceValue as Image;
                    if (chest != null)
                    {
                        chest.sprite = closed;
                        Center(chest.rectTransform, Vector2.zero, new Vector2(116f, 116f));
                    }

                    var glowImg = n.FindPropertyRelative("Glow").objectReferenceValue as Image;
                    if (glowImg != null) Center(glowImg.rectTransform, Vector2.zero, new Vector2(190f, 190f));
                    var check = n.FindPropertyRelative("Check").objectReferenceValue as GameObject;
                    if (check != null) Center((RectTransform)check.transform, new Vector2(40f, -36f), new Vector2(46f, 46f));
                    var pts = n.FindPropertyRelative("PointsLabel").objectReferenceValue as TextMeshProUGUI;
                    if (pts != null)
                    {
                        pts.enableAutoSizing = false;
                        pts.fontSize = 30f;
                        pts.color = Color.white;
                        Center(pts.rectTransform, new Vector2(0f, -114f), new Vector2(130f, 46f)); // below the bar; a box shorter than one 30-pt line renders nothing
                    }
                }

                tso.ApplyModifiedPropertiesWithoutUndo();
                Txt(tso, "_pointsText", 30f, new Color(1f, 0.86f, 0.4f, 1f));
                var points = tso.FindProperty("_pointsText").objectReferenceValue as TextMeshProUGUI;
                if (points != null)
                {
                    Center(points.rectTransform, new Vector2(-406f, -10f), new Vector2(240f, 40f)); // under the ring, clear of the chests
                    points.alignment = TextAlignmentOptions.Center;
                    points.textWrappingMode = TextWrappingModes.NoWrap;
                }

                foreach (TextMeshProUGUI t in track.GetComponentsInChildren<TextMeshProUGUI>(true))
                {
                    if (t.name == "TrackTitle") t.gameObject.SetActive(false); // the panel title already says it
                }
            }

            notes.Add("objectives = rounded blue panel, chest.png / openchest.png on the track (locked tint, glow when ready), green CLAIM ALL");
        }

        private static void HonorsAndChapters(Transform window, List<string> notes)
        {
            var honors = window.Find("HonorsHeader") as RectTransform;
            if (honors != null)
            {
                Panel(honors.GetComponent<Image>(), new Color(0.62f, 0.74f, 1f, 1f));
                Place(honors, new Vector2(0.5f, 1f), new Vector2(0f, -BlockTop - HonorsHeight * 0.5f), new Vector2(948f, HonorsHeight));
                foreach (TextMeshProUGUI t in honors.GetComponentsInChildren<TextMeshProUGUI>(true))
                {
                    t.enableAutoSizing = false;
                    t.fontSize = t.name == "Title" ? 36f : 34f;
                    t.color = t.name == "Title" ? new Color(1f, 0.86f, 0.4f, 1f) : Color.white;
                }
            }

            var chapter = window.Find("ChapterBar") as RectTransform;
            if (chapter != null)
            {
                Place(chapter, new Vector2(0.5f, 1f), new Vector2(0f, -BlockTop - ChapterBarHeight * 0.5f), new Vector2(948f, ChapterBarHeight));
                foreach (TextMeshProUGUI t in chapter.GetComponentsInChildren<TextMeshProUGUI>(true))
                {
                    if (t.name != "Text") continue;
                    t.fontSize = 30f;
                    t.color = Color.white;
                }
            }

            notes.Add("honors / chapter headers = same panel, larger type");
        }

        private static void ListWell(MissionsPanelView view, SerializedObject so, List<string> notes)
        {
            var well = so.FindProperty("_listArea").objectReferenceValue as RectTransform;
            if (well == null) return;
            var img = well.GetComponent<Image>();
            img.sprite = Kit("Kit_PanelInsetDark");
            img.color = new Color(1f, 1f, 1f, 0.42f); // a soft tray, not another outlined box
            well.offsetMin = new Vector2(24f, 28f);
            well.offsetMax = new Vector2(-24f, well.offsetMax.y);
            var empty = so.FindProperty("_emptyText").objectReferenceValue as TextMeshProUGUI;
            if (empty != null)
            {
                empty.fontSize = 34f;
                empty.color = CardSub;
            }

            notes.Add("list tray softened");
        }

        // ------------------------------------------------------------------ cards

        private const float TextX = -18f, TextW = 424f;

        private static void MissionCard(MissionCardView card, List<string> notes)
        {
            if (card == null) return;
            Transform body = card.transform.Find("Body");
            var bg = body.Find("Background").GetComponent<Image>();
            Panel(bg, Color.white);
            Off(body, "CategoryStrip");
            Off(body, "Accent");
            var glow = body.Find("ReadyGlow").GetComponent<Image>();
            glow.color = new Color(0.6f, 1f, 0.45f, 0.32f);

            var frame = body.Find("IconFrame").GetComponent<Image>();
            frame.sprite = Kit("Kit_PanelInsetDark");
            frame.type = UnityEngine.UI.Image.Type.Sliced;
            frame.pixelsPerUnitMultiplier = 1.6f;
            Center(frame.rectTransform, new Vector2(-352f, 6f), new Vector2(160f, 160f));
            Center((RectTransform)frame.transform.Find("Icon"), Vector2.zero, new Vector2(128f, 128f));
            Center((RectTransform)frame.transform.Find("ClaimedMark"), new Vector2(54f, -54f), new Vector2(64f, 64f));

            SetCardText(body, "Tier", 22f, new Color(1f, 0.86f, 0.4f, 1f), new Vector2(-352f, -96f), new Vector2(190f, 30f), false);
            // text column -230..194: 42 px clear of the 160 icon holder (-432..-272); it touched the icon before (-275)
            SetCardText(body, "Category", 22f, Cyan, new Vector2(TextX, 84f), new Vector2(TextW, 28f), false);
            SetCardText(body, "Title", 40f, CardText, new Vector2(TextX, 50f), new Vector2(TextW, 50f), false);
            SetCardText(body, "Description", 26f, CardSub, new Vector2(TextX, -2f), new Vector2(TextW, 62f), true);

            var trackRt = body.Find("ProgressTrack") as RectTransform;
            if (trackRt != null)
            {
                Center(trackRt, new Vector2(TextX, -66f), new Vector2(TextW, 50f));
                foreach (TextMeshProUGUI t in trackRt.GetComponentsInChildren<TextMeshProUGUI>(true))
                {
                    t.enableAutoSizing = false;
                    t.fontSize = 28f;
                    t.color = Color.white;
                }
            }

            Transform rewards = body.Find("Rewards");
            if (rewards != null)
            {
                Center((RectTransform)rewards, new Vector2(318f, 44f), new Vector2(276f, 110f));
                foreach (Transform slot in rewards)
                {
                    ((RectTransform)slot).sizeDelta = new Vector2(88f, 110f);
                    Off(slot, "Back"); // no plate behind each reward: the 3D icon carries it
                    Center((RectTransform)slot.Find("Icon"), new Vector2(0f, 14f), new Vector2(78f, 78f));
                    var amount = slot.Find("Amount").GetComponent<TextMeshProUGUI>();
                    amount.enableAutoSizing = false;
                    amount.fontSize = 28f;
                    amount.color = Color.white;
                    Center(amount.rectTransform, new Vector2(0f, -40f), new Vector2(96f, 34f));
                }
            }

            var claim = body.Find("ClaimButton").GetComponent<Button>();
            Primary(claim);
            Center((RectTransform)claim.transform, new Vector2(318f, -60f), new Vector2(232f, 88f));
            SetCardText(body, "State", 26f, Cyan, new Vector2(318f, -54f), new Vector2(260f, 36f), false);
            SetCardText(body, "Requirement", 22f, CardSub, new Vector2(318f, -90f), new Vector2(276f, 30f), false);

            var cso = new SerializedObject(card);
            cso.FindProperty("_cardNormal").objectReferenceValue = Kit("Kit_Panel");
            cso.FindProperty("_cardReady").objectReferenceValue = Kit("Kit_Panel");
            cso.FindProperty("_cardClaimed").objectReferenceValue = Kit("Kit_Panel");
            cso.FindProperty("_cardLocked").objectReferenceValue = Kit("Kit_Panel");
            cso.FindProperty("_tintNormal").colorValue = new Color(0.78f, 0.86f, 1f, 1f);
            cso.FindProperty("_tintReady").colorValue = new Color(0.9f, 1f, 0.92f, 1f);
            cso.FindProperty("_tintClaimed").colorValue = new Color(0.56f, 0.86f, 0.7f, 1f); // subtle green, no glow
            cso.FindProperty("_tintLocked").colorValue = new Color(0.52f, 0.57f, 0.7f, 1f); // muted blue-grey
            cso.FindProperty("_activeAccent").colorValue = Cyan;
            cso.FindProperty("_readyAccent").colorValue = Lime;
            cso.FindProperty("_doneAccent").colorValue = Done;
            cso.FindProperty("_lockedAccent").colorValue = new Color(0.72f, 0.78f, 0.9f, 1f);
            cso.ApplyModifiedPropertiesWithoutUndo();
            notes.Add("mission card = one rounded Kit_Panel (state tint), 160 icon holder, title 40 / description 26 (2 lines) / progress 28, plate-free rewards 78, green CLAIM");
        }

        private static void SetCardText(Transform body, string name, float size, Color color, Vector2 pos, Vector2 box, bool twoLines)
        {
            var t = body.Find(name)?.GetComponent<TextMeshProUGUI>();
            if (t == null) return;
            Center(t.rectTransform, pos, box);
            t.enableAutoSizing = false;
            t.fontSize = size;
            t.color = color;
            t.textWrappingMode = twoLines ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Ellipsis;
            t.lineSpacing = twoLines ? -6f : 0f;
        }

        private static void ChapterTemplate(ChapterHeaderView chapter, List<string> notes)
        {
            if (chapter == null) return;
            var bg = chapter.GetComponent<Image>();
            Panel(bg, new Color(0.8f, 0.87f, 1f, 1f));
            var frame = chapter.transform.Find("ThumbFrame")?.GetComponent<Image>();
            if (frame != null)
            {
                frame.sprite = Kit("Kit_PanelInsetDark");
                frame.pixelsPerUnitMultiplier = 1.6f;
            }

            foreach (TextMeshProUGUI t in chapter.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                switch (t.name)
                {
                    case "Number": t.fontSize = 24f; t.color = Cyan; break;
                    case "Title": t.fontSize = 38f; t.color = Color.white; break;
                    case "Theme": t.fontSize = 26f; t.color = CardSub; break;
                    case "ProgressText": t.fontSize = 24f; t.color = Done; break;
                }
            }

            W(chapter, ("_plateNormal", Kit("Kit_Panel")), ("_plateMastered", Kit("Kit_Panel")));
            notes.Add("chapter cards = Kit_Panel, thumbnail in a rounded inset, larger labels (art + structure kept)");
        }

        private static void BadgeTemplate(AchievementBadgeView badge, List<string> notes)
        {
            if (badge == null) return;
            Panel(badge.GetComponent<Image>(), new Color(0.66f, 0.76f, 1f, 1f));
            foreach (TextMeshProUGUI t in badge.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                switch (t.name)
                {
                    case "Name":
                        t.enableAutoSizing = true;
                        t.fontSizeMax = 32f;
                        t.fontSizeMin = 26f;
                        t.rectTransform.sizeDelta = new Vector2(276f, 42f);
                        t.color = Color.white;
                        t.textWrappingMode = TextWrappingModes.NoWrap;
                        t.overflowMode = TextOverflowModes.Ellipsis;
                        break;
                    case "Tier": t.fontSize = 26f; break;
                    case "Value": t.fontSize = 22f; t.color = Color.white; break;
                }
            }

            Transform progress = badge.transform.Find("Progress");
            if (progress != null) ((RectTransform)progress).sizeDelta = new Vector2(250f, 30f);
            notes.Add("honor tiles = Kit_Panel, hex badges kept, name 26-32 / tier 26 / progress 22");
        }

        private static void DetailsPopup(Transform details, List<string> notes)
        {
            if (details == null) return;
            Transform window = details.Find("Window");
            if (window != null) Panel(window.GetComponent<Image>(), new Color(0.20f, 0.27f, 0.58f, 1f), 0.6f);
            for (int i = 0; i < 4; i++)
            {
                Transform row = window != null ? window.Find("Tier_" + i) : null;
                if (row == null) continue;
                Panel(row.GetComponent<Image>(), new Color(0.72f, 0.8f, 1f, 1f));
                Button claim = row.Find("Claim")?.GetComponent<Button>();
                if (claim != null) Primary(claim);
            }

            notes.Add("honor details = navy window, Kit_Panel tier rows, green CLAIM");
        }

        // ------------------------------------------------------------------ EVENT empty state

        private static void EventEmpty(MissionsPanelView view, List<string> notes)
        {
            var so = new SerializedObject(view);
            var well = so.FindProperty("_listArea").objectReferenceValue as RectTransform;
            if (well == null) return;
            Transform old = well.Find("EventEmpty");
            if (old != null) Object.DestroyImmediate(old.gameObject);

            RectTransform rootRt = Stretch(Node(well, "EventEmpty"));
            Image glow = Image(rootRt, "HoloGlow", Kit("Kit_Glow"), new Color(0.35f, 0.9f, 1f, 0.28f), false);
            glow.preserveAspect = false;
            Center(glow.rectTransform, new Vector2(0f, 200f), new Vector2(660f, 240f));
            Image saucer = Image(rootRt, "Saucer", Art(SaucerArt), Color.white, false);
            saucer.preserveAspect = true;
            Center(saucer.rectTransform, new Vector2(0f, 290f), new Vector2(430f, 430f));
            TextMeshProUGUI title = Text(rootRt, "Title", "Ready for a Mission?", 52f, Color.white, TextAlignmentOptions.Center, "Fredoka_Title");
            Center(title.rectTransform, new Vector2(0f, 40f), new Vector2(820f, 72f));
            TextMeshProUGUI body = Text(rootRt, "Body", "Explore the Event Center to unlock new galactic objectives.", 32f, CardSub, TextAlignmentOptions.Center, "Fredoka_HUD");
            Center(body.rectTransform, new Vector2(0f, -56f), new Vector2(780f, 110f));
            body.textWrappingMode = TextWrappingModes.Normal;
            Button button = Button(rootRt, "OpenEventCenter", "Kit_Button_Green", "Open Event Center", 38f, new Vector2(460f, 124f), out TextMeshProUGUI label);
            Center((RectTransform)button.transform, new Vector2(0f, -200f), new Vector2(480f, 128f));
            button.gameObject.AddComponent<AlienDefense.UI.Kit.UiPressScale>();
            rootRt.gameObject.SetActive(false);

            W(view, ("_eventEmpty", rootRt.gameObject), ("_eventEmptyTitle", title), ("_eventEmptyBody", body), ("_eventEmptyButton", button),
                ("_eventEmptyButtonLabel", label), ("_eventEmptyIcon", saucer.rectTransform));
            notes.Add("EVENT empty state = saucer art + soft glow + title / reason / Open Event Center (state-specific text from the presenter)");
        }

        // ------------------------------------------------------------------ official Galactic Missions artwork (2026-12-02)

        /// <summary>Wires the owner's official art (MissionArtworkCatalog, built by UI > Galactic Missions > Rebind Official
        /// Artwork) into the presenter and the templates: reward chests per state, status marks, honor "ready" mark, chapter
        /// arrow, header + MainMenu rail icon. Sprites only; no state logic. Without the catalog the kit fallbacks stay.</summary>
        private static void OfficialArtwork(MissionsPanelView view, List<string> notes)
        {
            var art = AssetDatabase.LoadAssetAtPath<MissionArtworkCatalog>(GalacticMissionsArtwork.CatalogPath);
            if (art == null)
            {
                notes.Add("official artwork: catalog missing (run UI > Galactic Missions > Rebind Official Artwork)");
                return;
            }

            var presenter = Object.FindFirstObjectByType<MissionsPresenter>(FindObjectsInactive.Include);
            if (presenter != null) W(presenter, ("_artwork", art));

            MilestoneBarView track = view.Milestones;
            if (track != null)
            {
                W(track, ("_chestClosed", art.ChestLocked), ("_chestReady", art.ChestClaimable), ("_chestOpen", art.ChestClaimed));
                var tso = new SerializedObject(track);
                tso.FindProperty("_lockedChestTint").colorValue = Color.white; // the Locked chest art is already designed muted
                SerializedProperty nodes = tso.FindProperty("_nodes");
                for (int i = 0; i < nodes.arraySize; i++)
                {
                    SerializedProperty n = nodes.GetArrayElementAtIndex(i);
                    if (n.FindPropertyRelative("Chest").objectReferenceValue is Image chest) chest.sprite = art.ChestLocked;
                    if (n.FindPropertyRelative("Check").objectReferenceValue is GameObject check && check.TryGetComponent(out Image tick))
                    {
                        tick.sprite = art.StatusCompleted;
                        tick.preserveAspect = true;
                    }
                }

                tso.ApplyModifiedPropertiesWithoutUndo();
            }

            var so = new SerializedObject(view);
            if (so.FindProperty("_cardTemplate").objectReferenceValue is MissionCardView card)
            {
                SetSprite(card.transform.Find("Body/IconFrame/ClaimedMark"), art.StatusCompleted);
                SetSprite(card.transform.Find("Body/IconFrame/Lock"), art.StatusLocked);
                var icon = card.transform.Find("Body/IconFrame/Icon")?.GetComponent<Image>();
                if (icon != null)
                {
                    icon.preserveAspect = true; // official icons: never stretched, never sliced
                    icon.type = UnityEngine.UI.Image.Type.Simple;
                    Center(icon.rectTransform, Vector2.zero, new Vector2(132f, 132f));
                }
            }

            if (so.FindProperty("_badgeTemplate").objectReferenceValue is AchievementBadgeView badge)
            {
                Transform ready = badge.transform.Find("Ready");
                if (ready != null)
                {
                    SetSprite(ready, art.StatusNotification);
                    ready.GetComponent<Image>().color = Color.white;
                    Center((RectTransform)ready, new Vector2(106f, 150f), new Vector2(52f, 52f));
                    Transform mark = ready.Find("Text");
                    if (mark != null) mark.gameObject.SetActive(false); // the official "!" art carries the mark
                }

                var frame = badge.transform.Find("Frame")?.GetComponent<Image>();
                if (frame != null)
                {
                    frame.preserveAspect = true; // complete badges (wings / crowns) keep their shape
                    frame.color = Color.white;
                    Center(frame.rectTransform, new Vector2(0f, 62f), new Vector2(236f, 236f));
                }
            }

            if (so.FindProperty("_chapterTemplate").objectReferenceValue is ChapterHeaderView chapter)
            {
                Transform chevron = chapter.transform.Find("Arrow/Chevron");
                if (chevron != null)
                {
                    SetSprite(chevron, art.StatusNext);
                    chevron.localRotation = Quaternion.identity; // ">>" points right; the arrow root turns it down when expanded
                }
            }

            Sprite checklist = art.ResolveLegacy(AlienDefense.Missions.MissionIcon.Checklist);
            Transform headerIcon = view.transform.Find("SafeFrame/Window/Header/HeaderIcon");
            if (headerIcon != null && checklist != null) SetSprite(headerIcon, checklist);
            int rail = 0;
            foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (t.name != "MissionsButton" || t.gameObject.scene != view.gameObject.scene) continue;
                Transform ic = t.Find("Icon");
                if (ic != null && checklist != null)
                {
                    SetSprite(ic, checklist);
                    rail++;
                }
            }

            notes.Add($"official artwork bound (chests 3 states, status marks, honor ready mark, chapter arrow, header + {rail} MainMenu rail icon)");
        }

        private static void SetSprite(Transform t, Sprite s)
        {
            if (t == null || s == null || !t.TryGetComponent(out Image img)) return;
            img.sprite = s;
            img.type = UnityEngine.UI.Image.Type.Simple;
            img.preserveAspect = true;
        }

        // ------------------------------------------------------------------ helpers

        private static void Panel(Image img, Color tint, float ppu = 1.2f)
        {
            if (img == null) return;
            img.sprite = Kit("Kit_Panel");
            img.type = UnityEngine.UI.Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = ppu;
            img.color = tint;
        }

        private static void Primary(Button b)
        {
            var img = b.GetComponent<Image>();
            if (img != null)
            {
                img.sprite = Kit("Kit_Button_Green");
                img.type = UnityEngine.UI.Image.Type.Sliced;
            }

            foreach (TextMeshProUGUI t in b.GetComponentsInChildren<TextMeshProUGUI>(true)) t.color = Color.white;
        }

        private static void MoveY(SerializedObject so, string field, float y)
        {
            var t = so.FindProperty(field)?.objectReferenceValue as TextMeshProUGUI;
            if (t != null) t.rectTransform.anchoredPosition = new Vector2(t.rectTransform.anchoredPosition.x, y);
        }

        private static void Txt(SerializedObject so, string field, float size, Color color)
        {
            var t = so.FindProperty(field)?.objectReferenceValue as TextMeshProUGUI;
            if (t == null) return;
            if (t.enableAutoSizing) t.fontSizeMax = size;
            else t.fontSize = size;
            t.color = color;
        }

        private static void Off(Transform parent, string child)
        {
            Transform t = parent.Find(child);
            if (t != null) t.gameObject.SetActive(false);
        }
    }
}
