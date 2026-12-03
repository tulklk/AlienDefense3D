using AlienDefense.UI;
using AlienDefense.UI.Kit;
using AlienDefense.UI.LiveOps;
using AlienDefense.UI.Social;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static AlienDefense.EditorTools.Galactic.GalacticBuild;
using static AlienDefense.EditorTools.MenuUi.MenuUiFactory;

namespace AlienDefense.EditorTools.LiveOps
{
    /// <summary>Phase 5 screens (Clan Center, Arena, Season Pass) as Phase5PanelView overlays above the Event Center, plus the CLAN / ARENA /
    /// SEASON PASS hub row inside the Event Center. Art = existing project sprites (Hall of Honor emblems, kit, map icons) - documented as
    /// reused, no new final art. Called by LiveOps/5.</summary>
    public static partial class LiveOpsUiBuilder
    {
        private const string ClanNode = "ClanCenterPanel", ArenaNode = "ArenaPanel", PassNode = "SeasonPassPanel";
        private const int ClanOrder = 427, ArenaOrder = 428, PassOrder = 429;
        private static readonly string[] EmblemArt = { "Emb_UfoEngineer", "Emb_EarthDefender", "Emb_ZombieExterminator", "Emb_GalacticWarrior", null, "Emb_BaseCommander", "Emb_AlienScientist", "Emb_EliteCommander" };

        private static string BuildPhase5(Transform canvas, EventCenterPresenter events, Transform eventWindow)
        {
            foreach (string n in new[] { ClanNode, ArenaNode, PassNode }) DestroyAll(canvas, n);
            Phase5PanelView clanView = BuildPhase5Panel(canvas, ClanNode, ClanOrder, "ALIEN CLANS", "clan.title");
            Phase5PanelView arenaView = BuildPhase5Panel(canvas, ArenaNode, ArenaOrder, "GALACTIC ARENA", "arena.title");
            Phase5PanelView passView = BuildPhase5Panel(canvas, PassNode, PassOrder, "SEASON PASS", "pass.title");

            GameObject host = events.gameObject;
            var clan = host.GetComponent<ClanCenterPresenter>() ?? host.AddComponent<ClanCenterPresenter>();
            var arena = host.GetComponent<ArenaPresenter>() ?? host.AddComponent<ArenaPresenter>();
            var pass = host.GetComponent<SeasonPassPresenter>() ?? host.AddComponent<SeasonPassPresenter>();
            var emblems = new Sprite[EmblemArt.Length];
            for (int i = 0; i < EmblemArt.Length; i++) emblems[i] = EmblemArt[i] != null ? Gal(EmblemArt[i]) : Art(RocketArt);
            W(clan, ("_view", clanView), ("_clanIcon", Gal("Emb_SocialCommander")), ("_bossIcon", Gal("Emb_BossDestroyer")));
            WArray(clan, "_emblems", emblems);
            W(arena, ("_view", arenaView), ("_arenaIcon", Gal("Emb_PerfectCommander")));
            W(pass, ("_view", passView), ("_passIcon", Gal("Gal_Trophy")), ("_coinIcon", Art(CoinArt)), ("_gemIcon", Art(GemArt)));

            // hub row inside the Event Center window (between the announcement strip and the featured banner)
            Button clanButton = HubButton(eventWindow, "HubClan", "CLAN", "events.hub.clan", Gal("Emb_SocialCommander"), -300f, "Kit_Button_Blue");
            Button arenaButton = HubButton(eventWindow, "HubArena", "ARENA", "events.hub.arena", Gal("Emb_PerfectCommander"), 0f, "Kit_Button_Purple");
            Button passButton = HubButton(eventWindow, "HubPass", "SEASON PASS", "events.hub.pass", Gal("Gal_Trophy"), 300f, "Kit_Button_Gold");
            W(events, ("_clanButton", clanButton), ("_arenaButton", arenaButton), ("_passButton", passButton), ("_clanPresenter", clan), ("_arenaPresenter", arena), ("_passPresenter", pass));
            return "Phase 5 screens: Clan Center, Arena, Season Pass + Event Center hub row";
        }

        private static Button HubButton(Transform window, string name, string label, string key, Sprite icon, float x, string kit)
        {
            Button b = Button(window, name, kit, label, 26f, new Vector2(280f, 104f), out TextMeshProUGUI text);
            Place((RectTransform)b.transform, new Vector2(0.5f, 1f), new Vector2(x, -278f), new Vector2(280f, 104f));
            text.rectTransform.offsetMin = new Vector2(84f, text.rectTransform.offsetMin.y);
            Loc(text, key);
            Image img = Image(b.transform, "Icon", icon, null, false, false);
            Place(img.rectTransform, new Vector2(0f, 0.5f), new Vector2(50f, 4f), new Vector2(70f, 70f));
            img.preserveAspect = true;
            return b;
        }

        private static Phase5PanelView BuildPhase5Panel(Transform canvas, string node, int order, string title, string titleKey)
        {
            RectTransform window = Overlay(canvas, node, order, new Vector2(1010f, 1960f), titleKey, title, out RectTransform root, out Button backdrop, out SocialFade fade);
            Button close = CloseButton(window, new Vector2(445f, 905f), 104f);
            TextMeshProUGUI titleText = window.Find("Header/Title") != null ? window.Find("Header/Title").GetComponent<TextMeshProUGUI>() : null;

            // header: icon, headline, subline, progress
            Image headerBg = Image(window, "HeaderCard", Gal("Gal2_Card_Active"), null, true, false);
            Place(headerBg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -255f), new Vector2(930f, 210f));
            Image icon = Image(headerBg.transform, "Icon", Gal("Gal_Trophy"), null, false, false);
            Place(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(100f, 0f), new Vector2(150f, 150f));
            icon.preserveAspect = true;
            TextMeshProUGUI headline = Text(headerBg.transform, "Headline", "HEADLINE", 36f, MainText, TextAlignmentOptions.Left, "Fredoka_Title");
            Place(headline.rectTransform, new Vector2(0f, 1f), new Vector2(530f, -44f), new Vector2(700f, 52f));
            TextMeshProUGUI subline = Text(headerBg.transform, "Subline", "Subline", 22f, SubText, TextAlignmentOptions.TopLeft, "Fredoka_SmallLabel", false);
            Place(subline.rectTransform, new Vector2(0f, 1f), new Vector2(530f, -104f), new Vector2(700f, 60f));
            subline.textWrappingMode = TextWrappingModes.Normal;
            RectTransform progress = FillBar(headerBg.transform, "Progress", new Vector2(85f, -72f), new Vector2(680f, 30f), Green, out Image fill);
            TextMeshProUGUI progressText = Text(progress, "Value", "0 / 0", 20f, White, TextAlignmentOptions.Center, "Fredoka_SmallLabel");
            Stretch(progressText.rectTransform);

            // tabs
            var tabs = new Button[4];
            var tabLabels = new TextMeshProUGUI[4];
            var tabBgs = new Image[4];
            for (int i = 0; i < 4; i++)
            {
                tabs[i] = Button(window, "Tab" + i, "Kit_Tab_Idle", "TAB", 24f, new Vector2(222f, 88f), out tabLabels[i]);
                tabs[i].GetComponent<Image>().sprite = Gal("Gal2_Tab_Idle");
                Place((RectTransform)tabs[i].transform, new Vector2(0.5f, 1f), new Vector2(-348f + i * 232f, -412f), new Vector2(222f, 88f));
                tabLabels[i].fontSizeMin = 16f;
                tabBgs[i] = tabs[i].GetComponent<Image>();
            }

            // input row (search / create)
            RectTransform inputRow = Node(window, "InputRow");
            Place(inputRow, new Vector2(0.5f, 1f), new Vector2(0f, -510f), new Vector2(930f, 96f));
            TMP_InputField input = MakeInput(inputRow, "Input", new Vector2(-180f, 0f), new Vector2(560f, 90f), "Search");
            input.characterLimit = 20;
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.richText = false;
            TMP_InputField input2 = MakeInput(inputRow, "Input2", new Vector2(290f, 0f), new Vector2(340f, 90f), "TAG");
            input2.characterLimit = 5;
            input2.lineType = TMP_InputField.LineType.SingleLine;
            input2.richText = false;

            // list
            RectTransform listArea = Node(window, "List");
            Stretch(listArea, 30f, 210f, 30f, 570f);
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
            layout.spacing = 12f;
            layout.padding = new RectOffset(10, 10, 10, 24);
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport;
            scroll.content = content;
            TextMeshProUGUI section = Text(content, "SectionTemplate", "SECTION", 28f, Gold, TextAlignmentOptions.Left, "Fredoka_Subtitle");
            section.gameObject.AddComponent<LayoutElement>().preferredHeight = 50f;
            Phase5RowView row = BuildPhase5Row(content);

            // status + footer
            TextMeshProUGUI status = Text(window, "Status", "Loading...", 26f, GoldText, TextAlignmentOptions.Center, "Fredoka_SmallLabel", false);
            Place(status.rectTransform, new Vector2(0.5f, 0f), new Vector2(40f, 178f), new Vector2(820f, 52f));
            status.textWrappingMode = TextWrappingModes.Normal;
            Image spinner = Image(window, "Spinner", Gal("Gal_Spinner"), Holo, false, false);
            Place(spinner.rectTransform, new Vector2(0.5f, 0f), new Vector2(-420f, 178f), new Vector2(50f, 50f));
            WFloat(spinner.gameObject.AddComponent<UiConstantRotate>(), "_degreesPerSecond", -260f);
            Button retry = Button(window, "Retry", "Kit_Button_Blue", "RETRY", 26f, new Vector2(220f, 80f), out TextMeshProUGUI retryLabel);
            Place((RectTransform)retry.transform, new Vector2(0.5f, 0f), new Vector2(360f, 178f), new Vector2(220f, 80f));
            Loc(retryLabel, "events.retry");
            string[] footerKits = { "Kit_Button_Blue", "Kit_Button_Green", "Kit_Button_Red" };
            var footer = new Button[3];
            var footerLabels = new TextMeshProUGUI[3];
            for (int i = 0; i < 3; i++)
            {
                footer[i] = Button(window, "Footer" + i, footerKits[i], "ACTION", 28f, new Vector2(290f, 120f), out footerLabels[i]);
                Place((RectTransform)footer[i].transform, new Vector2(0.5f, 0f), new Vector2(-305f + i * 305f, 80f), new Vector2(290f, 120f));
                footerLabels[i].fontSizeMin = 16f;
            }

            // confirmation dialog
            RectTransform confirm = Stretch(Node(window, "Confirm"));
            Image cDim = Image(confirm, "Dim", Kit("Kit_Vignette"), new Color(0f, 0f, 0f, 0.8f), false, true);
            Stretch(cDim.rectTransform);
            cDim.preserveAspect = false;
            Image cWin = Image(confirm, "Window", Gal("Gal2_Window"), null, true, true);
            Center(cWin.rectTransform, Vector2.zero, new Vector2(840f, 480f));
            TextMeshProUGUI cText = Text(cWin.transform, "Text", "Are you sure?", 32f, MainText, TextAlignmentOptions.Center, "Fredoka_SmallLabel", false);
            Place(cText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(740f, 220f));
            cText.textWrappingMode = TextWrappingModes.Normal;
            Button ok = Button(cWin.transform, "Ok", "Kit_Button_Red", "CONFIRM", 30f, new Vector2(300f, 110f), out TextMeshProUGUI okLabel);
            Place((RectTransform)ok.transform, new Vector2(0.5f, 0f), new Vector2(170f, 90f), new Vector2(300f, 110f));
            Loc(okLabel, "common.confirm");
            Button cancel = Button(cWin.transform, "Cancel", "Kit_Button_Gray", "CANCEL", 30f, new Vector2(300f, 110f), out TextMeshProUGUI cancelLabel);
            Place((RectTransform)cancel.transform, new Vector2(0.5f, 0f), new Vector2(-170f, 90f), new Vector2(300f, 110f));
            Loc(cancelLabel, "common.cancel");

            var view = root.gameObject.AddComponent<Phase5PanelView>();
            W(view, ("_root", root.gameObject), ("_fade", fade), ("_close", close), ("_backdrop", backdrop), ("_title", titleText), ("_headerIcon", icon), ("_headline", headline),
                ("_subline", subline), ("_progressRoot", progress.gameObject), ("_progressFill", fill), ("_progressText", progressText), ("_tabActive", Gal("Gal2_Tab_Active")),
                ("_tabIdle", Gal("Gal2_Tab_Idle")), ("_inputRow", inputRow.gameObject), ("_input", input), ("_input2", input2), ("_scroll", scroll), ("_content", content),
                ("_rowTemplate", row), ("_sectionTemplate", section), ("_status", status), ("_spinner", spinner.gameObject), ("_retry", retry), ("_confirmRoot", confirm.gameObject),
                ("_confirmText", cText), ("_confirmOk", ok), ("_confirmCancel", cancel));
            WArray(view, "_tabs", tabs);
            WArray(view, "_tabLabels", tabLabels);
            WArray(view, "_tabBackgrounds", tabBgs);
            WArray(view, "_footer", footer);
            WArray(view, "_footerLabels", footerLabels);
            confirm.gameObject.SetActive(false);
            root.gameObject.SetActive(false);
            return view;
        }

        /// <summary>A track + full-width Filled image driven by fillAmount. Returns the TRACK, so hiding it hides the whole bar (GalacticBuild.Bar
        /// returns the half-width fill, meant for anchor-driven bars).</summary>
        internal static RectTransform FillBar(Transform parent, string name, Vector2 pos, Vector2 size, Color color, out Image fill)
        {
            RectTransform f = Bar(parent, name, pos, size, color, out fill);
            f.anchorMax = Vector2.one;
            f.offsetMin = new Vector2(2f, 2f);
            f.offsetMax = new Vector2(-2f, -2f);
            fill.type = UnityEngine.UI.Image.Type.Filled;
            fill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            fill.fillOrigin = 0;
            return (RectTransform)f.parent;
        }

        private static Phase5RowView BuildPhase5Row(Transform content)
        {
            Image bg = Image(content, "RowTemplate", Gal("Gal2_Card"), null, true, true);
            bg.gameObject.AddComponent<LayoutElement>().preferredHeight = 170f;
            Image icon = Image(bg.transform, "Icon", null, null, false, false);
            Place(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(80f, 0f), new Vector2(110f, 110f));
            icon.preserveAspect = true;
            TextMeshProUGUI title = Text(bg.transform, "Title", "Title", 30f, MainText, TextAlignmentOptions.Left, "Fredoka_Subtitle");
            Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(370f, -40f), new Vector2(440f, 44f));
            title.overflowMode = TextOverflowModes.Ellipsis;
            TextMeshProUGUI sub = Text(bg.transform, "Subtitle", "Subtitle", 21f, SubText, TextAlignmentOptions.TopLeft, "Fredoka_SmallLabel", false);
            Place(sub.rectTransform, new Vector2(0f, 1f), new Vector2(370f, -96f), new Vector2(440f, 64f));
            sub.textWrappingMode = TextWrappingModes.Normal;
            sub.overflowMode = TextOverflowModes.Ellipsis;
            TextMeshProUGUI value = Text(bg.transform, "Value", "Value", 24f, Gold, TextAlignmentOptions.Right, "Fredoka_HUD");
            Place(value.rectTransform, new Vector2(1f, 1f), new Vector2(-150f, -36f), new Vector2(260f, 40f));
            RectTransform progress = FillBar(bg.transform, "Progress", new Vector2(-60f, -66f), new Vector2(420f, 20f), Green, out Image fill);
            Button primary = Button(bg.transform, "Primary", "Kit_Button_Green", "GO", 22f, new Vector2(200f, 72f), out TextMeshProUGUI pLabel);
            Place((RectTransform)primary.transform, new Vector2(1f, 0f), new Vector2(-118f, 52f), new Vector2(200f, 72f));
            pLabel.fontSizeMin = 14f;
            Button secondary = Button(bg.transform, "Secondary", "Kit_Button_Gray", "NO", 20f, new Vector2(170f, 64f), out TextMeshProUGUI sLabel);
            Place((RectTransform)secondary.transform, new Vector2(1f, 0f), new Vector2(-318f, 52f), new Vector2(170f, 64f));
            sLabel.fontSizeMin = 14f;
            var view = bg.gameObject.AddComponent<Phase5RowView>();
            W(view, ("_background", bg), ("_icon", icon), ("_title", title), ("_subtitle", sub), ("_value", value), ("_primary", primary), ("_primaryLabel", pLabel),
                ("_secondary", secondary), ("_secondaryLabel", sLabel), ("_progressRoot", progress.gameObject), ("_progressFill", fill));
            return view;
        }
    }
}
