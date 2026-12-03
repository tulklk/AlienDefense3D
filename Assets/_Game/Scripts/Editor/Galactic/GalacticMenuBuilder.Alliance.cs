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
    /// <summary>GALACTIC ALLIANCE popup (friend code + copy, add by code, requests / allies / sent / blocked list,
    /// confirm dialog) and the ALLIANCE button of the rankings Friends tab. Called by BuildRankingsPanel (full rebuild)
    /// and by menu 3c (adds / replaces it in the open MainMenu without rebuilding the other screens). Idempotent.</summary>
    public static partial class GalacticMenuBuilder
    {
        private const string AllianceNode = "GalacticAlliance";
        private const string AllianceButtonNode = "AllianceButton";
        private const string FriendsFilterNode = "FriendsFilterButton";

        [MenuItem("AlienDefense/Galactic/3c. Add Galactic Alliance Panel (MainMenu)")]
        private static void AddAlliancePanelToOpenScene()
        {
            var view = Object.FindFirstObjectByType<LeaderboardPanelView>(FindObjectsInactive.Include);
            if (view == null)
            {
                Debug.LogWarning("[GalacticAlliance] No LeaderboardPanelView in the open scene - open MainMenu and run menu 3 first.");
                return;
            }

            var so = new SerializedObject(view);
            var close = so.FindProperty("_closeButton").objectReferenceValue as Button;
            RectTransform window = close != null ? close.transform.parent as RectTransform : null;
            RectTransform popupRoot = view.transform as RectTransform;
            if (window == null || popupRoot == null)
            {
                Debug.LogWarning("[GalacticAlliance] Rankings window not found.");
                return;
            }

            BuildAllianceInto(view, popupRoot, window);
            EditorSceneManager.MarkSceneDirty(view.gameObject.scene);
            EditorSceneManager.SaveScene(view.gameObject.scene);
            Debug.Log("[GalacticAlliance] Alliance panel + Friends-tab button built into " + view.gameObject.scene.path);
        }

        /// <summary>Builds (or rebuilds) the alliance popup under <paramref name="popupRoot"/> and the ALLIANCE button in
        /// the rankings <paramref name="window"/>, and wires both into the LeaderboardPanelView.</summary>
        internal static void BuildAllianceInto(LeaderboardPanelView view, RectTransform popupRoot, RectTransform window)
        {
            Transform old = popupRoot.Find(AllianceNode);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            Transform oldButton = window.Find(AllianceButtonNode);
            if (oldButton != null) Object.DestroyImmediate(oldButton.gameObject);

            // Friends-tab button, right of the "LIVE - SYNCED" line (hidden on the other tabs by the presenter).
            Button open = SmallButton(window, AllianceButtonNode, "Kit_Button_Purple", "ALLIANCE", 24f, Vector2.zero, new Vector2(220f, 58f), "alliance.open");
            Place((RectTransform)open.transform, new Vector2(0.5f, 1f), new Vector2(345f, -342f), new Vector2(220f, 58f));
            open.gameObject.SetActive(false);

            // ALL-TIME / SEASON chip at the LEFT end of the "LIVE - SYNCED" row (ALLIANCE sits at the right end); shown by the
            // presenter only while seasons are live.
            Transform oldFilter = window.Find(FriendsFilterNode);
            if (oldFilter != null) Object.DestroyImmediate(oldFilter.gameObject);
            Button filter = SmallButton(window, FriendsFilterNode, "Kit_Button_Blue", "ALL-TIME", 22f, Vector2.zero, new Vector2(200f, 58f), null);
            Place((RectTransform)filter.transform, new Vector2(0.5f, 1f), new Vector2(-360f, -342f), new Vector2(200f, 58f));
            filter.gameObject.SetActive(false);
            TMP_Text filterLabel = filter.GetComponentInChildren<TMP_Text>(true);

            GalacticAlliancePanelView panel = BuildAlliancePopup(popupRoot);
            W(view, ("_allianceButton", open), ("_alliance", panel), ("_friendsFilterButton", filter), ("_friendsFilterLabel", filterLabel));
        }

        private static GalacticAlliancePanelView BuildAlliancePopup(RectTransform popupRoot)
        {
            RectTransform root = Stretch(Node(popupRoot, AllianceNode));
            Image dim = Image(root, "Dim", Kit("Kit_Vignette"), new Color(0f, 0f, 0f, 0.8f), false, true);
            Stretch(dim.rectTransform);
            dim.preserveAspect = false;
            var backdrop = dim.gameObject.AddComponent<Button>();
            backdrop.transition = Selectable.Transition.None;
            RectTransform safe = Stretch(Node(root, "SafeFrame"));
            safe.gameObject.AddComponent<SafeAreaFitter>();
            Image window = Image(safe, "Window", Gal("Gal2_Window"), null, true, true);
            Center(window.rectTransform, new Vector2(0f, -10f), new Vector2(940f, 1820f));
            Transform w = window.transform;
            Image header = Image(w, "Header", Gal("Gal2_HeaderPlate"));
            Place(header.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(660f, 112f));
            Label(header.transform, "Title", "GALACTIC ALLIANCE", 42f, MainText, TextAlignmentOptions.Center, new Vector2(0f, 4f), new Vector2(600f, 70f), "Fredoka_Title", "alliance.title");
            Button close = CloseButton(w, Vector2.zero);
            Place((RectTransform)close.transform, new Vector2(1f, 1f), new Vector2(-62f, -62f), new Vector2(96f, 96f));

            // friend code card
            Image card = Image(w, "CodeCard", Gal("Gal2_Card_Active"), null, true, true);
            Center(card.rectTransform, new Vector2(0f, 640f), new Vector2(860f, 190f));
            Label(card.transform, "Caption", "YOUR FRIEND CODE", 26f, SubText, TextAlignmentOptions.Left, new Vector2(-120f, 46f), new Vector2(560f, 40f), "Fredoka_SmallLabel", "alliance.code.caption");
            TextMeshProUGUI code = Label(card.transform, "Code", "-", 44f, Gold, TextAlignmentOptions.Left, new Vector2(-120f, -14f), new Vector2(560f, 64f), "Fredoka_Title");
            FitSingleLine(code, 26f);
            Button copy = SmallButton(card.transform, "Copy", "Kit_Button_Blue", "COPY", 30f, new Vector2(300f, -4f), new Vector2(180f, 84f), "alliance.copy");

            // add by code
            TMP_InputField input = MakeInput(w, "CodeInput", new Vector2(-110f, 480f), new Vector2(620f, 92f), "Enter a code: Name#12345");
            input.characterLimit = 60;
            input.contentType = TMP_InputField.ContentType.Standard;
            Button send = SmallButton(w, "Send", "Kit_Button_Green", "SEND", 32f, new Vector2(310f, 480f), new Vector2(200f, 92f), "alliance.send");

            // status + refresh
            TextMeshProUGUI status = Label(w, "Status", string.Empty, 26f, SubText, TextAlignmentOptions.Left, new Vector2(-110f, 388f), new Vector2(620f, 60f), "Fredoka_HUD");
            status.textWrappingMode = TextWrappingModes.Normal;
            Button refresh = SmallButton(w, "Refresh", "Kit_Button_Blue", "REFRESH", 24f, new Vector2(310f, 388f), new Vector2(200f, 64f), "rank.refresh");

            // list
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

            // confirm dialog
            RectTransform confirm = Stretch(Node(w, "Confirm"));
            Image cDim = Image(confirm, "Dim", Kit("Kit_Vignette"), new Color(0f, 0f, 0f, 0.75f), false, true);
            Stretch(cDim.rectTransform);
            cDim.preserveAspect = false;
            Image cPanel = Image(confirm, "Panel", Gal("Gal2_Window"), null, true, true);
            Center(cPanel.rectTransform, new Vector2(0f, 0f), new Vector2(780f, 440f));
            TextMeshProUGUI cText = Label(cPanel.transform, "Text", "Are you sure?", 32f, MainText, TextAlignmentOptions.Center, new Vector2(0f, 60f), new Vector2(680f, 200f), "Fredoka_Subtitle");
            cText.textWrappingMode = TextWrappingModes.Normal;
            Button yes = SmallButton(cPanel.transform, "Yes", "Kit_Button_Red", "CONFIRM", 30f, new Vector2(-150f, -120f), new Vector2(250f, 90f), "alliance.confirm");
            Button no = SmallButton(cPanel.transform, "No", "Kit_Button_Gray", "CANCEL", 30f, new Vector2(150f, -120f), new Vector2(250f, 90f), "alliance.cancelconfirm");
            confirm.gameObject.SetActive(false);

            var panel = root.gameObject.AddComponent<GalacticAlliancePanelView>();
            W(panel, ("_root", root.gameObject), ("_closeButton", close), ("_backdrop", backdrop), ("_codeText", code), ("_copyButton", copy),
                ("_input", input), ("_sendButton", send), ("_refreshButton", refresh), ("_statusText", status), ("_listContent", content),
                ("_rowTemplate", row), ("_emptyText", empty), ("_confirmRoot", confirm.gameObject), ("_confirmText", cText),
                ("_confirmYes", yes), ("_confirmNo", no));
            root.gameObject.SetActive(false);
            return panel;
        }

        private static AllianceRowView BuildAllianceRow(RectTransform content)
        {
            Image bg = Image(content, "RowTemplate", Gal("Gal_Row_Standard"), null, true, true);
            var le = bg.gameObject.AddComponent<LayoutElement>();
            le.minHeight = le.preferredHeight = 112f;
            TextMeshProUGUI headerText = Label(bg.transform, "Header", "SECTION", 30f, Holo, TextAlignmentOptions.Left, Vector2.zero, new Vector2(820f, 50f), "Fredoka_HUD");
            Place(headerText.rectTransform, new Vector2(0f, 0.5f), new Vector2(430f, 0f), new Vector2(820f, 50f));
            TextMeshProUGUI name = Label(bg.transform, "Name", "Commander", 32f, MainText, TextAlignmentOptions.Left, Vector2.zero, new Vector2(470f, 44f), "Fredoka_HUD");
            Place(name.rectTransform, new Vector2(0f, 0.5f), new Vector2(267f, 18f), new Vector2(470f, 44f));
            FitSingleLine(name, 22f);
            TextMeshProUGUI detail = Label(bg.transform, "Detail", string.Empty, 22f, SubText, TextAlignmentOptions.Left, Vector2.zero, new Vector2(470f, 32f), "Fredoka_SmallLabel");
            Place(detail.rectTransform, new Vector2(0f, 0.5f), new Vector2(267f, -24f), new Vector2(470f, 32f));
            FitSingleLine(detail, 16f);
            Button primary = Button(bg.transform, "Primary", "Kit_Button_Green", "OK", 24f, new Vector2(150f, 70f), out TextMeshProUGUI pLabel);
            Place((RectTransform)primary.transform, new Vector2(1f, 0.5f), new Vector2(-268f, 0f), new Vector2(150f, 70f));
            Button secondary = Button(bg.transform, "Secondary", "Kit_Button_Red", "NO", 24f, new Vector2(150f, 70f), out TextMeshProUGUI sLabel);
            Place((RectTransform)secondary.transform, new Vector2(1f, 0.5f), new Vector2(-108f, 0f), new Vector2(150f, 70f));
            var row = bg.gameObject.AddComponent<AllianceRowView>();
            W(row, ("_background", bg), ("_name", name), ("_detail", detail), ("_header", headerText), ("_primary", primary), ("_primaryLabel", pLabel),
                ("_secondary", secondary), ("_secondaryLabel", sLabel));
            bg.gameObject.SetActive(false);
            return row;
        }
    }
}
