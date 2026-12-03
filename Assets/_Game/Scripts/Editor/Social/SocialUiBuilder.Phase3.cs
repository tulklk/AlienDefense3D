using System.Collections.Generic;
using AlienDefense.EditorTools.Galactic;
using AlienDefense.UI.Kit;
using AlienDefense.UI.Leaderboard;
using AlienDefense.UI.MainMenu;
using AlienDefense.UI.Missions;
using AlienDefense.UI.Social;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static AlienDefense.EditorTools.Galactic.GalacticBuild;
using static AlienDefense.EditorTools.MenuUi.MenuUiFactory;

namespace AlienDefense.EditorTools.Social
{
    /// <summary>Social Phase 3 parts of the social screens: cosmetic art library, avatar frame overlays (rows, profile, menu HUD,
    /// ranking rows), the HALL OF HONOR popup (AchievementCenterPanel), the rank category / period selector on GALACTIC
    /// RANKINGS and the new achievement emblems on the Missions and Rankings presenters. Called by Build (UI 2), so the whole
    /// social UI keeps one rebuild command.</summary>
    public static partial class SocialUiBuilder
    {
        private const string HonorNode = "AchievementCenterPanel", SelectorNode = "RankSelector", OverlayNode = "CosmeticFrame", MenuFrameNode = "SocialFrame";
        private const string ArtLibraryPath = "Assets/_Game/Data/Social/CosmeticArt.asset";
        private const int HonorOrder = 434;

        /// <summary>Cosmetic frame sprite size for an avatar ring of this size (the painted ring is 156 of 256 px).</summary>
        // Galactic Commanders Collection frames (portrait opening 74%) once the collection art exists; the original Phase 3 frames before
        private static float FrameSize(float ring) => AssetDatabase.LoadAssetAtPath<CosmeticArtLibrary>(ArtLibraryPath) is CosmeticArtLibrary l && l.FrameGeometry >= 2
            ? AlienDefense.EditorTools.Cosmetics.CosmeticsUiBuilder.OverlayFor(ring) : ring * 256f / 156f;

        // ================================================================== art library

        private static CosmeticArtLibrary EnsureArtLibrary()
        {
            if (Gal("Frame_f_basic") == null || Gal("Soc_GiftChest") == null || Gal("Emb_GenerousCommander") == null) SocialRewardsArt.PaintAll();
            if (!AssetDatabase.IsValidFolder("Assets/_Game/Data/Social")) AssetDatabase.CreateFolder("Assets/_Game/Data", "Social");
            var lib = AssetDatabase.LoadAssetAtPath<CosmeticArtLibrary>(ArtLibraryPath);
            if (lib == null)
            {
                lib = ScriptableObject.CreateInstance<CosmeticArtLibrary>();
                AssetDatabase.CreateAsset(lib, ArtLibraryPath);
            }

            var frames = new List<CosmeticArtLibrary.Entry>();
            foreach (string id in SocialRewardsArt.FrameIds) frames.Add(new CosmeticArtLibrary.Entry { Id = id, Sprite = Gal("Frame_" + id) });
            var emblems = new List<CosmeticArtLibrary.Entry>();
            for (int i = 0; i < GalacticMenuBuilder.EmblemGroups.Length; i++) emblems.Add(new CosmeticArtLibrary.Entry { Id = GalacticMenuBuilder.EmblemGroups[i], Sprite = Gal(GalacticMenuBuilder.EmblemNames[i]) });
            foreach (var e in SocialRewardsArt.NewEmblems) emblems.Add(new CosmeticArtLibrary.Entry { Id = e.group, Sprite = Gal(e.sprite) });
            int geometry = lib.FrameGeometry;
            lib.EditorSet(frames.ToArray(), emblems.ToArray(), Gal("Soc_TitlePlate"), Gal("Soc_GiftChest"), Gal("Soc_Bolt"), Gal("Soc_Lock"), Gal("Soc_Pin"), Gal("Gal_Trophy"));
            if (geometry >= 2) AlienDefense.EditorTools.Cosmetics.CosmeticsUiBuilder.ApplyLibrary(lib); // never restore the old frame art
            EditorUtility.SetDirty(lib);
            return lib;
        }

        /// <summary>The new groups' emblems on the Missions screen and the Rankings profile honors (appended once).</summary>
        private static string AppendEmblems()
        {
            int changed = 0;
            foreach (MonoBehaviour m in new MonoBehaviour[]
                     {
                         Object.FindFirstObjectByType<MissionsPresenter>(FindObjectsInactive.Include),
                         Object.FindFirstObjectByType<LeaderboardPresenter>(FindObjectsInactive.Include)
                     })
            {
                if (m == null) continue;
                var so = new SerializedObject(m);
                SerializedProperty groups = so.FindProperty("_emblemGroups"), sprites = so.FindProperty("_emblems");
                if (groups == null || sprites == null) continue;
                foreach (var e in SocialRewardsArt.NewEmblems)
                {
                    bool found = false;
                    for (int i = 0; i < groups.arraySize; i++) found |= groups.GetArrayElementAtIndex(i).stringValue == e.group;
                    if (found) continue;
                    int n = Mathf.Min(groups.arraySize, sprites.arraySize);
                    groups.arraySize = n + 1;
                    sprites.arraySize = n + 1;
                    groups.GetArrayElementAtIndex(n).stringValue = e.group;
                    sprites.GetArrayElementAtIndex(n).objectReferenceValue = Gal(e.sprite);
                    changed++;
                }

                so.ApplyModifiedPropertiesWithoutUndo();
            }

            return changed + " emblems appended";
        }

        // ================================================================== overlays

        /// <summary>Centered, non-raycast frame overlay over an avatar box (disabled until a frame is known).</summary>
        private static Image FrameOverlay(Transform avatarBox, float ring, Vector2 offset)
        {
            Transform old = avatarBox.Find(OverlayNode);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            Image img = Image(avatarBox, OverlayNode, Gal("Frame_f_basic"), null, false);
            Center(img.rectTransform, offset, new Vector2(FrameSize(ring), FrameSize(ring)));
            img.raycastTarget = false;
            img.enabled = false;
            return img;
        }

        private static string BuildMenuFrame(SocialMenuPresenter presenter)
        {
            Transform widget = GameObject.Find("Canvas")?.transform.Find("SafeArea/TopHUD/TopHUD/PlayerProfileWidget");
            Transform frame = widget != null ? widget.Find("AvatarFrame") : null;
            if (frame == null) return "NO HUD avatar";
            Transform old = widget.Find(MenuFrameNode);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var f = (RectTransform)frame;
            Image img = Image(widget, MenuFrameNode, Gal("Frame_f_basic"), null, false);
            Place(img.rectTransform, f.anchorMin, f.anchoredPosition + new Vector2((0.5f - f.pivot.x) * f.sizeDelta.x, (0.5f - f.pivot.y) * f.sizeDelta.y),
                new Vector2(FrameSize(f.sizeDelta.x), FrameSize(f.sizeDelta.y)));
            img.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            img.raycastTarget = false;
            img.enabled = false;
            img.transform.SetSiblingIndex(frame.GetSiblingIndex() + 1);
            W(presenter, ("_menuAvatarFrame", img));
            return "HUD avatar frame";
        }

        // ================================================================== rankings selector + row frames

        private static string BuildRankSelector()
        {
            var view = Object.FindFirstObjectByType<LeaderboardPanelView>(FindObjectsInactive.Include);
            if (view == null) return "NO Rankings panel - run menu 3 first";
            Transform page = view.transform.Find("SafeFrame/Window/GlobalPage");
            Transform online = page != null ? page.Find("Online") : null;
            if (page == null || online == null) return "NO GlobalPage";
            Transform old = page.Find(SelectorNode);
            if (old != null) Object.DestroyImmediate(old.gameObject);

            RectTransform bar = Node(page, SelectorNode);
            Place(bar, new Vector2(0.5f, 1f), new Vector2(0f, -78f), new Vector2(948f, 60f));
            string[] cats = { "CAMPAIGN", "POWER", "ZOMBIES" };
            string[] catKeys = { "rank.chip.campaign", "rank.chip.power", "rank.chip.zombies" };
            string[] periods = { "WEEK", "MONTH", "ALL-TIME" };
            string[] periodKeys = { "rank.chip.week", "rank.chip.month", "rank.chip.alltime" };
            var catButtons = new Object[3];
            var catImages = new Object[3];
            var perButtons = new Object[3];
            var perImages = new Object[3];
            for (int i = 0; i < 3; i++)
            {
                catButtons[i] = Chip(bar, "Cat_" + cats[i], cats[i], catKeys[i], new Vector2(-388f + i * 154f, 0f), 148f, out Image ci);
                catImages[i] = ci;
                perButtons[i] = Chip(bar, "Period_" + periods[i], periods[i], periodKeys[i], new Vector2(96f + i * 144f, 0f), 138f, out Image pi);
                perImages[i] = pi;
            }

            Image divider = Image(bar, "Divider", Kit("Kit_Dot"), new Color(0.5f, 0.8f, 1f, 0.5f), false);
            Center(divider.rectTransform, new Vector2(-1f, 0f), new Vector2(4f, 44f));

            var shift = new List<Object>();
            foreach (string n in new[] { "GlobalPodium", "ListWell" })
            {
                Transform t = online.Find(n);
                if (t != null) shift.Add(t);
            }

            Transform card = page.Find("NetworkCard");
            if (card != null) shift.Add(card);
            W(view, ("_rankSelector", bar.gameObject), ("_chipActive", Gal("Soc_Chip")), ("_chipIdle", Gal("Soc_ChipIdle")));
            WArray(view, "_rankCategoryButtons", catButtons);
            WArray(view, "_rankCategoryImages", catImages);
            WArray(view, "_rankPeriodButtons", perButtons);
            WArray(view, "_rankPeriodImages", perImages);
            WArray(view, "_rankShift", shift.ToArray());
            WFloat(view, "_rankShiftAmount", 66f);
            bar.gameObject.SetActive(false);

            // avatar frame on the global ranking rows (template)
            Transform row = online.Find("ListWell/Viewport/Content/RowTemplate");
            Transform thumb = row != null ? row.Find("Thumb") : null;
            if (thumb != null)
            {
                Image overlay = FrameOverlay(row, ((RectTransform)thumb).sizeDelta.x, ((RectTransform)thumb).anchoredPosition);
                overlay.transform.SetSiblingIndex(thumb.GetSiblingIndex() + 1);
                W(row.GetComponent<LeaderboardRowView>(), ("_frame", overlay));
            }

            return "rank selector + row frames";
        }

        private static Button Chip(Transform parent, string name, string text, string key, Vector2 pos, float width, out Image image)
        {
            image = Image(parent, name, Gal("Soc_ChipIdle"), null, true, true);
            Center(image.rectTransform, pos, new Vector2(width, 56f));
            var b = image.gameObject.AddComponent<Button>();
            b.targetGraphic = image;
            ColorBlock cb = b.colors;
            cb.disabledColor = new Color(1f, 1f, 1f, 0.5f);
            b.colors = cb;
            image.gameObject.AddComponent<UiPressScale>();
            TextMeshProUGUI l = Text(image.transform, "Label", text, 24f, White, TextAlignmentOptions.Center, "Fredoka_Button");
            Stretch(l.rectTransform, 10f, 6f, 10f, 4f);
            l.fontSizeMin = 15f;
            l.textWrappingMode = TextWrappingModes.NoWrap;
            Loc(l, key);
            return b;
        }

        // ================================================================== hall of honor

        private static AchievementCenterView BuildHonor(Transform canvas)
        {
            RectTransform w = Overlay(canvas, HonorNode, HonorOrder, new Vector2(960f, 1760f), "honor.title", "HALL OF HONOR", out RectTransform root, out Button backdrop, out SocialFade fade);
            Button close = CloseButton(w, Vector2.zero);
            Place((RectTransform)close.transform, new Vector2(1f, 1f), new Vector2(-64f, -64f), new Vector2(100f, 100f));
            Image glow = Glow(w, "HeaderGlow", "Kit_GlowGold", Vector2.zero, 210f, false);
            Place(glow.rectTransform, new Vector2(0.5f, 1f), new Vector2(-330f, -70f), new Vector2(210f, 210f));
            Image trophy = Image(w, "HeaderIcon", Gal("Gal_Trophy"), null, false);
            Place(trophy.rectTransform, new Vector2(0.5f, 1f), new Vector2(-330f, -70f), new Vector2(140f, 140f));

            // commander strip
            Image strip = Image(w, "Commander", Gal("Gal2_Card_Active"), null, true);
            FromTop(strip.rectTransform, 0f, 236f, 890f, 176f);
            RectTransform avatarBox = Node(strip.transform, "Avatar");
            Place(avatarBox, new Vector2(0f, 0.5f), new Vector2(110f, 0f), new Vector2(132f, 132f));
            Image back = Image(avatarBox, "Back", Gal("Gal3_ThumbFrame"));
            Stretch(back.rectTransform);
            Image avatar = Image(avatarBox, "Portrait", Art(AvatarArt), null, false);
            Stretch(avatar.rectTransform, 2f, 4f, 2f, -4f);
            Image avatarFrame = FrameOverlay(avatarBox, 132f, Vector2.zero);
            TextMeshProUGUI name = Untrusted(Line(strip.transform, "Name", "Commander", 40f, MainText, TextAlignmentOptions.Left, "Fredoka_Title"));
            Place(name.rectTransform, new Vector2(0f, 1f), new Vector2(470f, -40f), new Vector2(500f, 52f));
            FitSingleLine(name, 24f);
            Image plate = Image(strip.transform, "TitlePlate", Gal("Soc_TitlePlate"), Gold, true);
            Place(plate.rectTransform, new Vector2(0f, 1f), new Vector2(390f, -92f), new Vector2(340f, 50f));
            TextMeshProUGUI plateText = Line(plate.transform, "Text", "Recruit", 26f, TextDark, TextAlignmentOptions.Center, "Fredoka_Button");
            Stretch(plateText.rectTransform, 24f, 4f, 24f, 4f);
            FitSingleLine(plateText, 16f);
            TextMeshProUGUI summary = Line(strip.transform, "Summary", "Achievements 0/0", 24f, SubText, TextAlignmentOptions.Left, "Fredoka_SmallLabel");
            Place(summary.rectTransform, new Vector2(0f, 1f), new Vector2(500f, -140f), new Vector2(560f, 34f));
            FitSingleLine(summary, 16f);

            // tabs
            string[] titles = { "ACHIEVEMENTS", "TITLES", "FRAMES" };
            string[] keys = { "honor.tab.achievements", "honor.tab.titles", "honor.tab.frames" };
            var tabs = new Object[3];
            var tabImages = new Object[3];
            var tabLabels = new Object[3];
            NotificationBadgeView badge = null;
            for (int i = 0; i < 3; i++)
            {
                Image tab = Image(w, "Tab_" + titles[i], Gal(i == 0 ? "Gal2_Tab_Active" : "Gal2_Tab_Idle"), null, true, true);
                FromTop(tab.rectTransform, -298f + i * 298f, 380f, 290f, 90f);
                var b = tab.gameObject.AddComponent<Button>();
                b.targetGraphic = tab;
                tab.gameObject.AddComponent<UiPressScale>();
                TextMeshProUGUI l = Text(tab.transform, "Label", titles[i], 28f, White, TextAlignmentOptions.Center, "Fredoka_Button");
                Stretch(l.rectTransform, 14f, 16f, 14f, 12f);
                l.textWrappingMode = TextWrappingModes.NoWrap;
                l.fontSizeMin = 18f;
                Loc(l, keys[i]);
                if (i == 0) badge = Badge(tab.transform, new Vector2(1f, 1f), new Vector2(-14f, -8f), 50f);
                tabs[i] = b;
                tabImages[i] = tab;
                tabLabels[i] = l;
            }

            // category chips
            RectTransform chips = Node(w, "Categories");
            FromTop(chips, 0f, 478f, 900f, 60f);
            string[] cats = { "ALL", "COMBAT", "CAMPAIGN", "BASE", "SOCIAL" };
            var chipButtons = new Object[5];
            var chipImages = new Object[5];
            for (int i = 0; i < 5; i++)
            {
                chipButtons[i] = Chip(chips, "Chip_" + cats[i], cats[i], "honor.cat." + i, new Vector2(-356f + i * 178f, 0f), 170f, out Image ci);
                chipImages[i] = ci;
            }

            TextMeshProUGUI hint = Text(w, "Hint", "Pin up to 3 achievements to your public profile.", 24f, SubText, TextAlignmentOptions.Center, "Fredoka_SmallLabel");
            FromTop(hint.rectTransform, 0f, 540f, 860f, 40f);

            // list
            RectTransform body = Stretch(Node(w, "Body"), 34f, 44f, 34f, 572f);
            Image well = Image(body, "Well", Kit("Kit_PanelInsetDark"), new Color(1f, 1f, 1f, 0.7f));
            Stretch(well.rectTransform);
            RectTransform viewport = Stretch(Node(body, "Viewport"), 12f, 12f, 12f, 12f);
            viewport.gameObject.AddComponent<RectMask2D>();
            Image hit = viewport.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0.001f);
            RectTransform content = Node(viewport, "Content");
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = Vector2.zero;
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(8, 8, 10, 10);
            layout.spacing = 14f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;
            AchievementCardView template = BuildHonorCard(content);

            RectTransform state = Stretch(Node(body, "State"));
            Image spin = Spinner(state, "Spinner", 110f, Holo);
            Center(spin.rectTransform, new Vector2(0f, 90f), new Vector2(110f, 110f));
            TextMeshProUGUI stateText = Text(state, "Text", "Loading your collection...", 32f, MainText, TextAlignmentOptions.Center, "Fredoka_Subtitle");
            Center(stateText.rectTransform, new Vector2(0f, -40f), new Vector2(760f, 140f));
            state.gameObject.SetActive(false);

            Image message = Image(w, "Message", Gal("Gal2_Pill"));
            Place(message.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 74f), new Vector2(860f, 60f));
            TextMeshProUGUI messageText = Line(message.transform, "Text", string.Empty, 26f, SocialText.Online, TextAlignmentOptions.Center);
            Stretch(messageText.rectTransform, 20f, 4f, 20f, 4f);
            FitSingleLine(messageText, 17f);
            message.gameObject.SetActive(false);

            var view = root.gameObject.AddComponent<AchievementCenterView>();
            W(view, ("_fade", fade), ("_close", close), ("_backdrop", backdrop), ("_avatar", avatar), ("_avatarFrame", avatarFrame), ("_name", name), ("_titlePlate", plate),
                ("_titleText", plateText), ("_summary", summary), ("_tabActive", Gal("Gal2_Tab_Active")), ("_tabIdle", Gal("Gal2_Tab_Idle")), ("_claimBadge", badge),
                ("_chipsRoot", chips.gameObject), ("_chipActive", Gal("Soc_Chip")), ("_chipIdle", Gal("Soc_ChipIdle")), ("_scroll", scroll), ("_content", content),
                ("_template", template), ("_hint", hint), ("_stateRoot", state.gameObject), ("_stateText", stateText), ("_stateSpinner", spin.gameObject),
                ("_messageRoot", message.gameObject), ("_messageText", messageText));
            WArray(view, "_tabs", tabs);
            WArray(view, "_tabImages", tabImages);
            WArray(view, "_tabLabels", tabLabels);
            WArray(view, "_chips", chipButtons);
            WArray(view, "_chipImages", chipImages);
            root.gameObject.SetActive(false);
            return view;
        }

        private static AchievementCardView BuildHonorCard(Transform content)
        {
            Image bg = Image(content, "CardTemplate", Gal("Gal2_Card"), null, true);
            var le = bg.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = le.minHeight = 210f;
            var group = bg.gameObject.AddComponent<CanvasGroup>();
            Transform c = bg.transform;
            Image accent = Image(c, "Accent", Kit("Kit_Dot"), Gold, false);
            Place(accent.rectTransform, new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(10f, 160f));
            accent.type = UnityEngine.UI.Image.Type.Simple;

            RectTransform iconBox = Node(c, "IconBox");
            Place(iconBox, new Vector2(0f, 0.5f), new Vector2(112f, 0f), new Vector2(150f, 150f));
            Image icon = Image(iconBox, "Icon", Gal("Gal_Trophy"), null, false);
            icon.preserveAspect = true;
            Center(icon.rectTransform, Vector2.zero, new Vector2(150f, 150f));
            Image overlay = Image(iconBox, "Overlay", Gal("Frame_f_basic"), null, false);
            Center(overlay.rectTransform, Vector2.zero, new Vector2(FrameSize(118f), FrameSize(118f)));
            overlay.raycastTarget = false;
            RectTransform plateRoot = Node(iconBox, "Plate");
            Center(plateRoot, Vector2.zero, new Vector2(196f, 60f));
            Image plate = Image(plateRoot, "Image", Gal("Soc_TitlePlate"), Gold, true);
            Stretch(plate.rectTransform);
            TextMeshProUGUI plateText = Line(plate.transform, "Text", "Title", 22f, TextDark, TextAlignmentOptions.Center, "Fredoka_Button");
            Stretch(plateText.rectTransform, 18f, 4f, 18f, 4f);
            FitSingleLine(plateText, 13f);

            const float tx = 220f;
            Image ribbon = Image(c, "Ribbon", Gal("Soc_TitlePlate"), Gold, true);
            Place(ribbon.rectTransform, new Vector2(0f, 1f), new Vector2(tx + 70f, -30f), new Vector2(140f, 34f));
            TextMeshProUGUI ribbonText = Line(ribbon.transform, "Text", "GOLD", 18f, TextDark, TextAlignmentOptions.Center, "Fredoka_SmallLabel");
            Stretch(ribbonText.rectTransform, 12f, 2f, 12f, 2f);
            TextMeshProUGUI title = Line(c, "Title", "Achievement", 31f, MainText, TextAlignmentOptions.Left);
            Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(tx + 220f, -74f), new Vector2(440f, 42f));
            FitSingleLine(title, 20f);
            TextMeshProUGUI desc = Text(c, "Description", "Description", 23f, SubText, TextAlignmentOptions.TopLeft, "Fredoka_SmallLabel");
            Place(desc.rectTransform, new Vector2(0f, 1f), new Vector2(tx + 220f, -122f), new Vector2(440f, 56f));
            RectTransform progressRoot = Node(c, "Progress");
            Place(progressRoot, new Vector2(0f, 0f), new Vector2(tx + 165f, 50f), new Vector2(330f, 30f));
            RectTransform fill = Bar(progressRoot, "Bar", Vector2.zero, new Vector2(330f, 24f), Green, out Image _);
            TextMeshProUGUI progressText = Line(c, "ProgressText", "0/0", 22f, Gold, TextAlignmentOptions.Left, "Fredoka_SmallLabel");
            Place(progressText.rectTransform, new Vector2(0f, 0f), new Vector2(tx + 400f, 50f), new Vector2(120f, 30f));
            TextMeshProUGUI reward = Line(c, "Reward", "Reward:", 21f, new Color(1f, 0.9f, 0.6f, 1f), TextAlignmentOptions.Left, "Fredoka_SmallLabel");
            Place(reward.rectTransform, new Vector2(0f, 0f), new Vector2(tx + 300f, 18f), new Vector2(600f, 28f));
            FitSingleLine(reward, 14f);

            Button action = Button(c, "Action", "Kit_Button_Green", "CLAIM", 30f, new Vector2(186f, 82f), out TextMeshProUGUI actionLabel);
            Place((RectTransform)action.transform, new Vector2(1f, 0.5f), new Vector2(-112f, 10f), new Vector2(186f, 82f));
            Image actionSpin = Spinner(action.transform, "Spinner", 46f, White);
            Button pin = IconButton(c, "Pin", "Kit_Button_Gray", Gal("Soc_Pin"), Vector2.zero, new Vector2(70f, 62f), 44f);
            Place((RectTransform)pin.transform, new Vector2(1f, 1f), new Vector2(-48f, -40f), new Vector2(70f, 62f));
            Image pinImage = pin.transform.Find("Icon").GetComponent<Image>();

            var view = bg.gameObject.AddComponent<AchievementCardView>();
            W(view, ("_group", group), ("_accentBar", accent), ("_icon", icon), ("_overlay", overlay), ("_plateRoot", plateRoot.gameObject), ("_plate", plate), ("_plateText", plateText),
                ("_ribbonRoot", ribbon.gameObject), ("_ribbon", ribbon), ("_ribbonText", ribbonText), ("_title", title), ("_description", desc), ("_progressRoot", progressRoot.gameObject),
                ("_progressFill", fill), ("_progressText", progressText), ("_reward", reward), ("_action", action), ("_actionImage", action.GetComponent<Image>()),
                ("_actionLabel", actionLabel), ("_actionSpinner", actionSpin.gameObject), ("_pin", pin), ("_pinImage", pinImage),
                ("_green", Kit("Kit_Button_Green")), ("_blue", Kit("Kit_Button_Blue")), ("_gray", Kit("Kit_Button_Gray")), ("_purple", Kit("Kit_Button_Purple")));
            bg.gameObject.SetActive(false);
            return view;
        }
    }
}
