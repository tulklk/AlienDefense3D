using System.Collections.Generic;
using System.IO;
using System.Linq;
using AlienDefense.Base;
using AlienDefense.Towers;
using AlienDefense.UI.BaseBuilding;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static AlienDefense.EditorTools.Galactic.GalacticBuild;
using static AlienDefense.EditorTools.MenuUi.MenuUiFactory;

namespace AlienDefense.EditorTools.BaseUi
{
    /// <summary>PREMIUM BASE UI V2 (2026-12-03), in place on the MainMenu Base world UI built by BaseSceneSetupTool:
    ///  * the building popup (Central Building / Weapon Workshop / Genetics Research Center / ...) moves from the white panel
    ///    to the shared game kit - navy rounded window, glossy blue header with the red close inside, the building's own
    ///    artwork on a holo platform with a "Lv. 0 > Lv. 1" chip, Upgrade Bonus / Construction Time / Requirements cards,
    ///    "Complete the requirements to continue." hint, a construction progress bar, blue START / green FINISH buttons
    ///    (grey when not available), a grey MAX LEVEL plate;
    ///  * the Base objective tracker becomes a card: icon tile, BASE OBJECTIVE, goal title, progress bar, 0/1, green arrow.
    /// Objects, bindings, listeners and every rule (requirements, costs, timers, gem prices) stay as they are - presentation
    /// only. Absolute values and Ensure-by-name: re-running gives the same scene. Menu Base/UI 1 (the building artwork comes
    /// from menu Base/UI 0, which photographs each building's own 3D model - no generated art).</summary>
    public static class BasePremiumUi
    {
        private const string ScenePath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        private const string ArrowGreen = "Assets/_Game/Art/Sprite/Play/HUD/icon-arrow-up-green.png";
        private const string GemIcon = "Assets/_Game/Art/Sprite/MainMenu/Avatar/diamondicon.png";
        private const string TickIcon = "Assets/_Game/Art/Sprite/MainMenu/Reward/tick-icon.png";
        private const string CrossIcon = "Assets/_Game/Art/Sprite/Play/PausePanel/closebtn.png";
        private const string ClockIcon = "Assets/_Game/Art/UI/ShopV2/Icons/Refill_Clock.png"; // used when the presenter has no time icon

        private static readonly Color Navy = new Color(0.20f, 0.27f, 0.58f, 1f);
        private static readonly Color HeaderTint = new Color(0.8f, 0.88f, 1f, 1f);
        private static readonly Color SectionTint = new Color(0.34f, 0.48f, 0.95f, 1f);
        private static readonly Color RowTint = new Color(0.30f, 0.43f, 0.88f, 1f);
        private static readonly Color Inset = Color.white; // Kit_PanelInsetDark is already navy: no extra darkening
        private static readonly Color Cyan = new Color(0.62f, 0.95f, 1f, 1f);
        private static readonly Color Gold = new Color(1f, 0.84f, 0.36f, 1f);
        private static readonly Color Green = new Color(0.45f, 1f, 0.5f, 1f);
        private static readonly Color Salmon = new Color(1f, 0.55f, 0.48f, 1f);
        private static readonly Color Soft = new Color(0.86f, 0.93f, 1f, 1f);

        [MenuItem("AlienDefense/Base/UI 1. Premium Base UI V2 (in place)", false, 301)]
        private static void Menu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[BasePremiumUi] exit Play mode first");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Scene scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Debug.Log("[BasePremiumUi] " + Apply(scene));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        public static string Apply(Scene scene)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "ABORT: Play mode";
            T Find<T>() where T : Component => Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(v => v.gameObject.scene == scene);
            var notes = new List<string>();
            BaseWorldPresenter presenter = Find<BaseWorldPresenter>();
            Sprite clock = presenter != null ? new SerializedObject(presenter).FindProperty("_timeIcon").objectReferenceValue as Sprite : null;
            if (clock == null) clock = Art(ClockIcon);
            BaseBuildingPopupView popup = Find<BaseBuildingPopupView>();
            notes.Add(popup != null ? Popup(popup, clock) : "popup not found");
            BaseQuestTrackerView tracker = Find<BaseQuestTrackerView>();
            notes.Add(tracker != null ? Tracker(tracker) : "tracker not found");
            return "Premium Base UI V2: " + string.Join("; ", notes);
        }

        // ------------------------------------------------------------------ helpers

        private static void Skin(Image img, string kit, Color color, float ppu = 1f)
        {
            if (img == null) return;
            img.sprite = Kit(kit);
            img.type = UnityEngine.UI.Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = ppu;
            img.color = color;
            img.preserveAspect = false;
        }

        private static Image Ensure(Transform parent, string name, Sprite sprite, Color color, bool sliced = true)
        {
            Image img = parent.Find(name) is Transform t ? t.GetComponent<Image>() : Image(parent, name, sprite, color, sliced);
            img.sprite = sprite;
            img.color = color;
            img.type = sliced && sprite != null && sprite.border != Vector4.zero ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            img.preserveAspect = !sliced;
            img.raycastTarget = false;
            return img;
        }

        private static RectTransform EnsureNode(Transform parent, string name) => parent.Find(name) is RectTransform r ? r : Node(parent, name);

        private static TMP_Text EnsureText(Transform parent, string name, string text, float size, Color color, TextAlignmentOptions align, bool bold = true)
        {
            TMP_Text t = parent.Find(name) is Transform x ? x.GetComponent<TMP_Text>() : Text(parent, name, text, size, color, align, "Fredoka_HUD", false);
            t.text = text;
            Font(t, size, size * 0.6f, color, bold);
            t.alignment = align;
            t.raycastTarget = false;
            return t;
        }

        private static void Font(TMP_Text t, float max, float min, Color color, bool bold = true, bool upper = false)
        {
            if (t == null) return;
            t.enableAutoSizing = true;
            t.fontSizeMax = max;
            t.fontSizeMin = min;
            t.fontSize = max;
            t.color = color;
            t.fontStyle = (bold ? FontStyles.Bold : FontStyles.Normal) | (upper ? FontStyles.UpperCase : FontStyles.Normal);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Ellipsis;
        }

        private static TMP_Text Txt(Transform t, string path) => t != null && t.Find(path) is Transform x ? x.GetComponent<TMP_Text>() : null;

        private static RectTransform Rt(Transform t, string path) => t != null ? t.Find(path) as RectTransform : null;

        private static void Height(Component c, float h)
        {
            LayoutElement le = c.GetComponent<LayoutElement>() ?? c.gameObject.AddComponent<LayoutElement>();
            le.minHeight = le.preferredHeight = h;
        }

        /// <summary>Kit button: blue / green glossy, grey when not interactable (sprite swap, so the label stays white).</summary>
        private static void KitButton(Button b, string kit)
        {
            if (b == null) return;
            var img = b.GetComponent<Image>();
            Skin(img, kit, Color.white);
            b.transition = Selectable.Transition.SpriteSwap;
            SpriteState st = b.spriteState;
            st.disabledSprite = Kit("Kit_Button_Gray");
            st.pressedSprite = null;
            st.highlightedSprite = null;
            st.selectedSprite = null;
            b.spriteState = st;
            if (b.GetComponent<AlienDefense.UI.UiPressScale>() == null) b.gameObject.AddComponent<AlienDefense.UI.UiPressScale>();
        }

        private static Image Bar(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color fill, out Image fillImage)
        {
            Image track = Ensure(parent, name, Kit("Kit_PanelInsetDark"), new Color(0.55f, 0.62f, 0.85f, 1f));
            track.pixelsPerUnitMultiplier = 3f;
            Place(track.rectTransform, anchor, pos, size);
            fillImage = Ensure(track.transform, "Fill", Gal("Gal2_BarFill"), fill);
            fillImage.type = UnityEngine.UI.Image.Type.Filled;
            fillImage.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            fillImage.fillOrigin = 0;
            fillImage.preserveAspect = false;
            Stretch(fillImage.rectTransform, 3f, 3f, 3f, 3f);
            return track;
        }

        // ------------------------------------------------------------------ popup

        private static string Popup(BaseBuildingPopupView view, Sprite clock)
        {
            var so = new SerializedObject(view);
            var panel = so.FindProperty("_panel").objectReferenceValue as RectTransform;
            if (panel == null) return "popup: panel missing";

            // window + header + close
            Skin(panel.GetComponent<Image>(), "Kit_Panel", Navy, 0.6f);
            panel.sizeDelta = new Vector2(940f, panel.sizeDelta.y);
            if (Rt(panel, "Header") is RectTransform header)
            {
                Skin(header.GetComponent<Image>(), "Kit_Header_Blue", HeaderTint, 0.9f);
                header.anchorMin = new Vector2(0f, 1f);
                header.anchorMax = new Vector2(1f, 1f);
                header.pivot = new Vector2(0.5f, 1f);
                header.offsetMin = new Vector2(16f, -156f);
                header.offsetMax = new Vector2(-16f, -16f);
                if (Txt(header, "Title") is TMP_Text title)
                {
                    Font(title, 50f, 30f, Color.white, true, true);
                    title.alignment = TextAlignmentOptions.Center;
                    Stretch(title.rectTransform, 150f, 14f, 150f, 12f);
                }
            }

            if (so.FindProperty("_closeButton").objectReferenceValue is Button close)
            {
                var img = close.GetComponent<Image>();
                img.sprite = Kit("Kit_Close");
                img.preserveAspect = true;
                img.type = UnityEngine.UI.Image.Type.Simple;
                Place((RectTransform)close.transform, new Vector2(1f, 1f), new Vector2(-90f, -86f), new Vector2(108f, 108f));
                close.transform.SetAsLastSibling();
                if (close.GetComponent<AlienDefense.UI.UiPressScale>() == null) close.gameObject.AddComponent<AlienDefense.UI.UiPressScale>();
            }

            var body = so.FindProperty("_body").objectReferenceValue as RectTransform;
            if (body == null) return "popup: body missing";
            body.offsetMin = new Vector2(36f, 196f);
            body.offsetMax = new Vector2(-36f, -176f);
            var layout = body.GetComponent<VerticalLayoutGroup>();
            layout.spacing = 16f;
            layout.padding = new RectOffset(0, 0, 0, 0);

            // hero: building artwork on a holo platform + level chip
            RectTransform hero = EnsureNode(body, "Hero");
            hero.SetSiblingIndex(0);
            Height(hero, 330f);
            Image glow = Ensure(hero, "Glow", Kit("Kit_Glow"), new Color(0.35f, 0.85f, 1f, 0.32f), false);
            glow.preserveAspect = false;
            Center(glow.rectTransform, new Vector2(0f, 40f), new Vector2(420f, 360f));
            Image platform = Ensure(hero, "Platform", Kit("Kit_Glow"), new Color(0.3f, 0.85f, 1f, 0.75f), false);
            platform.preserveAspect = false;
            Center(platform.rectTransform, new Vector2(0f, -62f), new Vector2(420f, 110f));
            Image ring = Ensure(hero, "PlatformRing", Kit("Kit_EnergyRing"), new Color(0.55f, 0.95f, 1f, 0.9f), false);
            ring.preserveAspect = false;
            Center(ring.rectTransform, new Vector2(0f, -62f), new Vector2(360f, 84f));
            Image icon = Ensure(hero, "BuildingIcon", null, Color.white, false);
            icon.preserveAspect = true;
            Center(icon.rectTransform, new Vector2(0f, 36f), new Vector2(260f, 260f));
            Image chip = Ensure(hero, "LevelChip", Kit("Kit_Capsule"), Color.white);
            Center(chip.rectTransform, new Vector2(0f, -136f), new Vector2(320f, 60f));
            var hl = chip.GetComponent<HorizontalLayoutGroup>() ?? chip.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.childAlignment = TextAnchor.MiddleCenter;
            hl.spacing = 8f;
            hl.childControlWidth = hl.childControlHeight = false;
            hl.childForceExpandWidth = hl.childForceExpandHeight = false;
            TMP_Text from = EnsureText(chip.transform, "From", "Lv. 0", 32f, Color.white, TextAlignmentOptions.Center);
            from.rectTransform.sizeDelta = new Vector2(110f, 50f);
            Image arrow = Ensure(chip.transform, "Arrow", Art(ArrowGreen), Color.white, false);
            arrow.rectTransform.sizeDelta = new Vector2(38f, 38f);
            arrow.rectTransform.localEulerAngles = new Vector3(0f, 0f, -90f);
            TMP_Text to = EnsureText(chip.transform, "To", "Lv. 1", 32f, Green, TextAlignmentOptions.Center);
            to.rectTransform.sizeDelta = new Vector2(110f, 50f);
            from.transform.SetSiblingIndex(0);
            arrow.transform.SetSiblingIndex(1);
            to.transform.SetSiblingIndex(2);

            if (so.FindProperty("_descriptionText").objectReferenceValue is TMP_Text description)
            {
                description.transform.SetSiblingIndex(1);
                description.enableAutoSizing = false;
                description.fontSize = 28f;
                description.color = Soft;
                description.fontStyle = FontStyles.Bold;
                description.alignment = TextAlignmentOptions.Center;
                description.textWrappingMode = TextWrappingModes.Normal;
            }

            foreach (string s in new[] { "BonusSection", "ProductionSection", "RequirementsSection" }) Section(body, s);

            // construction time row (after bonus / production)
            Image timeRow = Ensure(body, "TimeRow", Kit("Kit_Panel"), SectionTint);
            Skin(timeRow, "Kit_Panel", SectionTint, 1.4f);
            Height(timeRow, 88f);
            Image clockIcon = Ensure(timeRow.transform, "Icon", clock, Color.white, false);
            Place(clockIcon.rectTransform, new Vector2(0f, 0.5f), new Vector2(56f, 0f), new Vector2(54f, 54f));
            clockIcon.enabled = clock != null;
            TMP_Text timeLabel = EnsureText(timeRow.transform, "Label", "Construction Time", 30f, Color.white, TextAlignmentOptions.MidlineLeft);
            Place(timeLabel.rectTransform, new Vector2(0f, 0.5f), new Vector2(104f + 230f, 0f), new Vector2(460f, 56f));
            TMP_Text timeValue = EnsureText(timeRow.transform, "Value", "5s", 34f, Color.white, TextAlignmentOptions.MidlineRight);
            Place(timeValue.rectTransform, new Vector2(1f, 0.5f), new Vector2(-130f, 0f), new Vector2(220f, 56f));
            timeRow.gameObject.SetActive(false);

            // construction progress (under construction)
            Image progress = Ensure(body, "Progress", Kit("Kit_Panel"), SectionTint);
            Skin(progress, "Kit_Panel", SectionTint, 1.4f);
            Height(progress, 124f);
            TMP_Text pLabel = EnsureText(progress.transform, "Label", "Construction progress", 28f, Color.white, TextAlignmentOptions.MidlineLeft);
            Place(pLabel.rectTransform, new Vector2(0f, 1f), new Vector2(28f + 230f, -36f), new Vector2(460f, 44f));
            TMP_Text pRemaining = EnsureText(progress.transform, "Remaining", "2s remaining", 28f, Gold, TextAlignmentOptions.MidlineRight);
            Place(pRemaining.rectTransform, new Vector2(1f, 1f), new Vector2(-28f - 170f, -36f), new Vector2(340f, 44f));
            Bar(progress.transform, "Track", new Vector2(0.5f, 0f), new Vector2(0f, 34f), new Vector2(800f, 30f), new Color(0.45f, 0.95f, 0.3f, 1f), out Image pFill);
            progress.gameObject.SetActive(false);

            // requirements hint
            Image hint = Ensure(body, "RequirementsHint", Kit("Kit_PanelInsetDark"), new Color(0.12f, 0.2f, 0.48f, 0.95f));
            hint.pixelsPerUnitMultiplier = 1.6f;
            Height(hint, 72f);
            TMP_Text hintText = EnsureText(hint.transform, "Text", "Complete the requirements to continue.", 28f, Salmon, TextAlignmentOptions.Center);
            Stretch(hintText.rectTransform, 20f, 6f, 20f, 6f);
            hint.gameObject.SetActive(false);

            // body order: Hero, Description, Bonus, Production, TimeRow, Progress, Requirements, Hint
            string[] order = { "Hero", "Description", "BonusSection", "ProductionSection", "TimeRow", "Progress", "RequirementsSection", "RequirementsHint" };
            for (int i = 0; i < order.Length; i++)
            {
                if (body.Find(order[i]) is Transform t) t.SetSiblingIndex(i);
            }

            // MAX LEVEL: a grey plate in the footer (was a line of orange text in the body)
            var maxLabel = so.FindProperty("_maxLevelLabel").objectReferenceValue as GameObject;
            Image maxPlate = Ensure(panel, "MaxLevelPlate", Kit("Kit_Button_Gray"), Color.white);
            Place(maxPlate.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 96f), new Vector2(860f, 120f));
            if (maxLabel != null && maxLabel != maxPlate.gameObject && maxLabel.GetComponent<TMP_Text>() is TMP_Text maxText)
            {
                maxText.transform.SetParent(maxPlate.transform, false);
                if (maxText.GetComponent<LayoutElement>() is LayoutElement mle) Object.DestroyImmediate(mle);
                Stretch(maxText.rectTransform, 20f, 10f, 20f, 10f);
            }

            if (maxPlate.transform.Find("MaxLevel") is Transform ml && ml.GetComponent<TMP_Text>() is TMP_Text mt)
            {
                mt.text = "MAX LEVEL";
                Font(mt, 42f, 28f, Color.white);
                mt.alignment = TextAlignmentOptions.Center;
            }

            maxPlate.gameObject.SetActive(false);

            // footer buttons
            var start = so.FindProperty("_startButton").objectReferenceValue as Button;
            var finish = so.FindProperty("_finishButton").objectReferenceValue as Button;
            KitButton(start, "Kit_Button_Blue");
            KitButton(finish, "Kit_Button_Green");
            foreach (Button b in new[] { start, finish })
            {
                if (b == null) continue;
                var rt = (RectTransform)b.transform;
                rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, 96f);
                rt.sizeDelta = new Vector2(410f, 120f);
            }

            if (so.FindProperty("_startLabel").objectReferenceValue is TMP_Text startLabel)
            {
                Font(startLabel, 38f, 24f, Color.white);
                Stretch(startLabel.rectTransform, 24f, 14f, 24f, 14f);
            }

            if (so.FindProperty("_finishLabel").objectReferenceValue is TMP_Text finishLabel)
            {
                Font(finishLabel, 38f, 24f, Color.white);
                finishLabel.rectTransform.anchorMin = new Vector2(0f, 0f);
                finishLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
                finishLabel.rectTransform.offsetMin = new Vector2(24f, 14f);
                finishLabel.rectTransform.offsetMax = new Vector2(-96f, -14f);
            }

            if (finish != null && finish.transform.Find("Gem") is RectTransform gem)
            {
                Place(gem, new Vector2(1f, 0.5f), new Vector2(-62f, 4f), new Vector2(62f, 62f));
                if (gem.GetComponent<Image>() is Image gi) gi.sprite = Art(GemIcon) ?? gi.sprite;
            }

            // row templates
            var stat = so.FindProperty("_statRowTemplate").objectReferenceValue as BaseStatRowView;
            if (stat != null) StatRow(stat);
            var req = so.FindProperty("_requirementRowTemplate").objectReferenceValue as BaseRequirementRowView;
            if (req != null) RequirementRow(req);

            W(view, ("_heroRoot", hero.gameObject), ("_heroIcon", icon), ("_levelFrom", from), ("_levelArrow", arrow.gameObject), ("_levelTo", to),
                ("_timeRow", timeRow.gameObject), ("_timeValue", timeValue), ("_progressRoot", progress.gameObject), ("_progressFill", pFill),
                ("_progressRemaining", pRemaining), ("_requirementsHint", hint.gameObject), ("_maxLevelLabel", maxPlate.gameObject));
            var so2 = new SerializedObject(view);
            so2.FindProperty("_footerPairWidth").floatValue = 410f;
            so2.FindProperty("_footerHalfGap").floatValue = 218f;
            so2.FindProperty("_footerSingleWidth").floatValue = 860f;
            so2.FindProperty("_panelChrome").floatValue = 382f;
            so2.FindProperty("_minPanelHeight").floatValue = 760f;
            so2.ApplyModifiedPropertiesWithoutUndo();
            return "popup restyled (hero, time row, progress, hint, max plate, kit buttons)";
        }

        private static void Section(RectTransform body, string name)
        {
            if (!(body.Find(name) is Transform section)) return;
            Skin(section.GetComponent<Image>(), "Kit_Panel", SectionTint, 1.4f);
            var vl = section.GetComponent<VerticalLayoutGroup>();
            vl.padding = new RectOffset(22, 22, 14, 22);
            vl.spacing = 10f;
            if (Txt(section, "Header") is TMP_Text h)
            {
                Font(h, 28f, 20f, Cyan, true, true);
                h.alignment = TextAlignmentOptions.MidlineLeft;
                Height(h, 42f);
            }

            if (section.Find("Rows") is Transform rows && rows.GetComponent<VerticalLayoutGroup>() is VerticalLayoutGroup rl) rl.spacing = 10f;
        }

        private static void StatRow(BaseStatRowView row)
        {
            Transform r = row.transform;
            Image plate = r.GetComponent<Image>() ?? r.gameObject.AddComponent<Image>();
            Skin(plate, "Kit_PanelInsetDark", Inset, 1.8f);
            plate.raycastTarget = false;
            Height(row, 88f);
            if (Rt(r, "Icon") is RectTransform ic) Place(ic, new Vector2(0f, 0.5f), new Vector2(54f, 0f), new Vector2(60f, 60f));
            if (Txt(r, "Label") is TMP_Text l)
            {
                Font(l, 32f, 20f, Color.white);
                l.alignment = TextAlignmentOptions.MidlineLeft;
                Place(l.rectTransform, new Vector2(0f, 0.5f), new Vector2(100f + 220f, 0f), new Vector2(440f, 60f));
            }

            if (Txt(r, "Value") is TMP_Text v)
            {
                Font(v, 36f, 22f, Color.white);
                v.alignment = TextAlignmentOptions.MidlineRight;
                Place(v.rectTransform, new Vector2(1f, 0.5f), new Vector2(-190f, 0f), new Vector2(200f, 60f));
            }

            if (Txt(r, "Delta") is TMP_Text d)
            {
                Font(d, 36f, 22f, Green);
                d.alignment = TextAlignmentOptions.MidlineRight;
                Place(d.rectTransform, new Vector2(1f, 0.5f), new Vector2(-78f, 0f), new Vector2(120f, 60f));
            }
        }

        private static void RequirementRow(BaseRequirementRowView row)
        {
            Transform r = row.transform;
            Image plate = r.GetComponent<Image>() ?? r.gameObject.AddComponent<Image>();
            Skin(plate, "Kit_Panel", RowTint, 1.4f);
            plate.raycastTarget = false;
            Height(row, 132f);

            Image tile = Ensure(r, "IconTile", Kit("Kit_PanelInsetDark"), Inset);
            tile.pixelsPerUnitMultiplier = 2.2f;
            Place(tile.rectTransform, new Vector2(0f, 0.5f), new Vector2(72f, 0f), new Vector2(104f, 104f));
            if (Rt(r, "Icon") is RectTransform ic)
            {
                Place(ic, new Vector2(0f, 0.5f), new Vector2(72f, 0f), new Vector2(82f, 82f));
                if (tile.transform.GetSiblingIndex() > ic.GetSiblingIndex()) tile.transform.SetSiblingIndex(ic.GetSiblingIndex());
            }

            TMP_Text title = EnsureText(r, "Title", "Central Building", 34f, Color.white, TextAlignmentOptions.MidlineLeft);
            Place(title.rectTransform, new Vector2(0f, 0.5f), new Vector2(148f + 230f, 24f), new Vector2(460f, 46f));
            TMP_Text detail = EnsureText(r, "Detail", "Requires Level 2", 28f, Salmon, TextAlignmentOptions.MidlineLeft);
            Place(detail.rectTransform, new Vector2(0f, 0.5f), new Vector2(148f + 230f, -24f), new Vector2(460f, 40f));
            TMP_Text amount = EnsureText(r, "Amount", "0 / 10", 34f, Salmon, TextAlignmentOptions.MidlineRight);
            Place(amount.rectTransform, new Vector2(1f, 0.5f), new Vector2(-220f, 24f), new Vector2(220f, 46f));
            Image track = Bar(r, "Track", new Vector2(0f, 0.5f), new Vector2(148f + 268f, -26f), new Vector2(536f, 26f), Green, out Image fill);
            track.gameObject.SetActive(false);

            if (Rt(r, "Check") is RectTransform check)
            {
                Place(check, new Vector2(1f, 0.5f), new Vector2(-196f, 0f), new Vector2(54f, 54f));
                if (check.GetComponent<Image>() is Image ci) ci.sprite = Art(TickIcon) ?? ci.sprite;
            }

            if (Rt(r, "Cross") is RectTransform cross)
            {
                Place(cross, new Vector2(1f, 0.5f), new Vector2(-196f, 0f), new Vector2(54f, 54f));
                if (cross.GetComponent<Image>() is Image xi) xi.sprite = Art(CrossIcon) ?? xi.sprite;
            }

            if (r.Find("GoButton") is RectTransform go && go.GetComponent<Button>() is Button gb)
            {
                Place(go, new Vector2(1f, 0.5f), new Vector2(-88f, 0f), new Vector2(140f, 84f));
                KitButton(gb, "Kit_Button_Blue");
                if (Txt(go, "Label") is TMP_Text gl)
                {
                    gl.text = "GO";
                    Font(gl, 34f, 24f, Color.white);
                    Stretch(gl.rectTransform, 10f, 8f, 10f, 8f);
                }
            }

            if (Txt(r, "Label") is TMP_Text old) Font(old, 32f, 20f, Color.white); // one-line fallback (detailed Bind hides it)
            W(row, ("_title", title), ("_detail", detail), ("_amount", amount), ("_progressRoot", track.gameObject), ("_progressFill", fill),
                ("_iconTile", tile.gameObject));
            var so = new SerializedObject(row);
            so.FindProperty("_missingColor").colorValue = Salmon;
            so.FindProperty("_satisfiedColor").colorValue = Color.white;
            so.FindProperty("_metColor").colorValue = Green;
            so.FindProperty("_markXWithGo").floatValue = -196f;
            so.FindProperty("_markXAlone").floatValue = -64f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ------------------------------------------------------------------ objective tracker

        private static string Tracker(BaseQuestTrackerView view)
        {
            var so = new SerializedObject(view);
            var body = so.FindProperty("_root").objectReferenceValue as GameObject;
            if (body == null) return "tracker: body missing";
            var tracker = (RectTransform)view.transform;
            tracker.anchoredPosition = new Vector2(0f, 104f);
            tracker.sizeDelta = new Vector2(900f, 156f);
            Transform b = body.transform;
            Skin(body.GetComponent<Image>(), "Kit_Panel", RowTint, 1.1f);

            Image tile = Ensure(b, "IconTile", Kit("Kit_PanelInsetDark"), Inset);
            tile.pixelsPerUnitMultiplier = 2.2f;
            Place(tile.rectTransform, new Vector2(0f, 0.5f), new Vector2(82f, 0f), new Vector2(112f, 112f));
            if (Rt(b, "Icon") is RectTransform ic)
            {
                Place(ic, new Vector2(0f, 0.5f), new Vector2(82f, 0f), new Vector2(84f, 84f));
                if (tile.transform.GetSiblingIndex() > ic.GetSiblingIndex()) tile.transform.SetSiblingIndex(ic.GetSiblingIndex());
            }

            TMP_Text header = EnsureText(b, "Header", "BASE OBJECTIVE", 24f, Gold, TextAlignmentOptions.MidlineLeft);
            Place(header.rectTransform, new Vector2(0f, 0.5f), new Vector2(160f + 280f, 46f), new Vector2(560f, 34f));
            if (so.FindProperty("_label").objectReferenceValue is TMP_Text label)
            {
                Font(label, 34f, 22f, Color.white);
                label.alignment = TextAlignmentOptions.MidlineLeft;
                Place(label.rectTransform, new Vector2(0f, 0.5f), new Vector2(160f + 290f, 6f), new Vector2(580f, 48f));
            }

            Bar(b, "Track", new Vector2(0f, 0.5f), new Vector2(160f + 250f, -42f), new Vector2(500f, 24f), new Color(0.45f, 0.95f, 0.3f, 1f), out Image fill);
            TMP_Text count = EnsureText(b, "Count", "0/1", 28f, Color.white, TextAlignmentOptions.MidlineLeft);
            Place(count.rectTransform, new Vector2(0f, 0.5f), new Vector2(160f + 500f + 16f + 50f, -42f), new Vector2(100f, 36f));
            Image chevron = Ensure(b, "Chevron", Art(ArrowGreen), Color.white, false);
            Place(chevron.rectTransform, new Vector2(1f, 0.5f), new Vector2(-64f, 0f), new Vector2(66f, 66f));
            chevron.rectTransform.localEulerAngles = new Vector3(0f, 0f, -90f);
            W(view, ("_countText", count), ("_progressFill", fill), ("_chevron", chevron.gameObject));
            return "objective tracker card";
        }
    }

    /// <summary>Building artwork for the Premium Base popup: photographs each building's OWN 3D model (its level visual
    /// prefab) on a transparent background, same studio + navy outline as the tower stats icons. New PNGs only
    /// (Art/Base/Icons/Buildings); a definition's icon is set only when it has none, so an owner-chosen icon is never
    /// replaced. Menu Base/UI 0 - run outside Play mode (the studio scene swaps the open scenes and restores them).</summary>
    public static class BaseBuildingIconBaker
    {
        public const string OutputDir = "Assets/_Game/Art/Base/Icons/Buildings";
        private const string DataDir = "Assets/_Game/Data/Base";
        private const int Size = 512;
        private const int OutlineWidth = 4;
        private static readonly Color OutlineColor = new Color(0.04f, 0.07f, 0.18f, 1f);

        [MenuItem("AlienDefense/Base/UI 0. Bake Building Icons (from the 3D models)", false, 300)]
        private static void Menu() => Debug.Log(BakeAll());

        public static string BakeAll()
        {
            if (EditorApplication.isPlaying) return "[BaseBuildingIconBaker] Stop Play mode first.";
            if (!AssetDatabase.IsValidFolder(OutputDir))
            {
                Directory.CreateDirectory(OutputDir);
                AssetDatabase.Refresh();
            }

            var paths = AssetDatabase.FindAssets("t:BaseBuildingDefinition", new[] { DataDir }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p).ToList();
            var report = new List<string>();
            var shots = new List<(string path, Color32[] px)>();
            using (var renderer = new TowerCardPreviewRenderer())
            {
                foreach (string path in paths)
                {
                    var def = AssetDatabase.LoadAssetAtPath<BaseBuildingDefinition>(path);
                    if (def == null) continue;
                    GameObject model = null;
                    for (int i = def.Levels.Count - 1; i >= 0 && model == null; i--) model = def.Levels[i] != null ? def.Levels[i].VisualPrefab : null;
                    if (model == null)
                    {
                        report.Add(def.Id + ": no visual prefab, skipped");
                        continue;
                    }

                    var settings = new TowerCardPreviewSettings { Yaw = 35f, Pitch = 28f, FieldOfView = 24f, Scale = 0.92f };
                    Texture2D shot = renderer.Render(model, settings, Size, false);
                    if (shot == null)
                    {
                        report.Add(def.Id + ": nothing visible, skipped");
                        continue;
                    }

                    shots.Add((path, Polish(shot.GetPixels32())));
                    Object.DestroyImmediate(shot);
                }
            }

            foreach (var (path, px) in shots)
            {
                var def = AssetDatabase.LoadAssetAtPath<BaseBuildingDefinition>(path);
                Sprite sprite = Save("T_Building_" + def.Id, px);
                string note = def.Id + " -> T_Building_" + def.Id + ".png";
                if (def.Icon == null)
                {
                    var so = new SerializedObject(def);
                    so.FindProperty("_icon").objectReferenceValue = sprite;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(def);
                    note += " (icon set)";
                }
                else if (def.Icon != sprite)
                {
                    note += " (kept the existing icon " + def.Icon.name + ")";
                }

                report.Add(note);
            }

            AssetDatabase.SaveAssets();
            return "[BaseBuildingIconBaker] " + shots.Count + " icons -> " + OutputDir + "\n" + string.Join("\n", report);
        }

        /// <summary>Navy outline grown from the silhouette so the model reads on the blue panels (colours untouched).</summary>
        private static Color32[] Polish(Color32[] src)
        {
            var result = new Color32[src.Length];
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float best = 0f;
                    for (int dy = -OutlineWidth - 1; dy <= OutlineWidth + 1; dy++)
                    {
                        int yy = y + dy;
                        if (yy < 0 || yy >= Size) continue;
                        for (int dx = -OutlineWidth - 1; dx <= OutlineWidth + 1; dx++)
                        {
                            int xx = x + dx;
                            if (xx < 0 || xx >= Size) continue;
                            float a = src[yy * Size + xx].a / 255f;
                            if (a <= 0.01f) continue;
                            float cover = Mathf.Clamp01(OutlineWidth + 0.5f - Mathf.Sqrt(dx * dx + dy * dy)) * a;
                            if (cover > best) best = cover;
                        }
                    }

                    int i = y * Size + x;
                    Color top = src[i];
                    Color under = OutlineColor;
                    under.a = best;
                    float alpha = top.a + under.a * (1f - top.a);
                    Color c = alpha > 0f ? (top * top.a + under * under.a * (1f - top.a)) / alpha : Color.clear;
                    c.a = alpha;
                    result[i] = c;
                }
            }

            return result;
        }

        private static Sprite Save(string fileName, Color32[] px)
        {
            string path = OutputDir + "/" + fileName + ".png";
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            texture.SetPixels32(px);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.maxTextureSize = 512;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
