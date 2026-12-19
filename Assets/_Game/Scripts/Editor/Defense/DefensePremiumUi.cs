using System.Collections.Generic;
using System.Linq;
using AlienDefense.UI;
using AlienDefense.UI.Defense;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static AlienDefense.EditorTools.Galactic.GalacticBuild;
using static AlienDefense.EditorTools.MenuUi.MenuUiFactory;

namespace AlienDefense.EditorTools.DefenseUi
{
    /// <summary>GALACTIC DEFENSE V2.0 (2026-12-03): restyles the built Defense tab IN PLACE with the shared game kit
    /// (Mail / Missions / Rankings / Friends / Profile / Base) and binds the official Galactic Defense stat icons
    /// (Art/StatIconsPack/StatIcons) to the stat meanings they show.
    ///  * Collection: glossy blue header with the Defense shield, navy crit bar with the Critical Damage icon, kit Upgrade
    ///    Cards header, green Get Card, and enough bottom padding that Get Card scrolls above the bottom navigation.
    ///  * Tower detail popup: navy window, glossy header with the red close inside, kit preview frame, LEVEL capsule, blue
    ///    stat cards (white text), UPGRADE REQUIREMENTS with Coins / Tower Cards bars and the blocking reason, green / grey
    ///    LEVEL UP, kit tabs, About with a Combat Characteristics card (real Full / Core lines only).
    /// Tower cards (prefab art), 3D preview, stats, costs, upgrade flow and every rule stay as they are. Absolute values,
    /// Ensure-by-name: re-running gives the same scene. Run at the end of 31. Build Defense Tab and 38. Build Tower 3D Review.</summary>
    public static class DefensePremiumUi
    {
        private const string ScenePath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        public const string IconDir = "Assets/_Game/Art/StatIconsPack/StatIcons/";

        private static readonly Color Navy = new Color(0.20f, 0.27f, 0.58f, 1f);
        private static readonly Color HeaderTint = new Color(0.8f, 0.88f, 1f, 1f);
        private static readonly Color PanelTint = new Color(0.16f, 0.24f, 0.58f, 1f);
        private static readonly Color SectionTint = new Color(0.34f, 0.48f, 0.95f, 1f);
        private static readonly Color RowTint = new Color(0.30f, 0.43f, 0.88f, 1f);
        private static readonly Color ListWell = new Color(0.15f, 0.21f, 0.50f, 1f);
        private static readonly Color Cyan = new Color(0.62f, 0.95f, 1f, 1f);
        private static readonly Color Gold = new Color(1f, 0.84f, 0.36f, 1f);
        private static readonly Color Soft = new Color(0.86f, 0.93f, 1f, 1f);
        private static readonly Color Salmon = new Color(1f, 0.6f, 0.52f, 1f);

        // popup core page layout (Content coordinates, top-anchored)
        private const float PreviewH = 460f, LevelY = 460f, StripTop = 508f, UpgradeTop = 850f, UpgradeH = 360f, BonusTop = 1222f;
        private static readonly Vector2 CellsNormal = new Vector2(526f, 300f), CellsWithStatus = new Vector2(572f, 262f);

        /// <summary>DefenseStatIcons field -> official sprite (file name without the T_DefenseStat_ prefix).</summary>
        public static readonly (string field, string icon)[] IconMap =
        {
            ("Damage", "ShotDamage"), ("Interval", "AttackInterval"), ("Range", "FireRange"), ("Area", "AreaDamage"),
            ("Freeze", "FreezeChance"), ("Crit", "CriticalChance"), ("Health", "Health"),
            ("MissileDamage", "MissileDamage"), ("SplashDamage", "SplashDamage"), ("ChainDamage", "ChainDamage"),
            ("ChainTargets", "ChainTargets"), ("DotDamage", "DOTDamage"), ("Radius", "Radius"), ("Duration", "Duration"),
            ("FieldDuration", "FieldDuration"), ("PulseInterval", "PulseInterval"), ("FreezeChance", "FreezeChance"),
            ("FreezeDuration", "FreezeDuration"), ("SlowingGravity", "SlowingGravity"), ("CritDamage", "CriticalDamage"),
            ("HealthBonus", "HealthBonus"), ("LargestCrowd", "LargestCrowd"), ("Blast", "Blast"), ("Mastery", "Defense"),
        };

        public static Sprite Icon(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(IconDir + "T_DefenseStat_" + name + ".png");

        [MenuItem("AlienDefense/Setup/Defense UI 1. Galactic Defense Premium V2 (in place)", false, 401)]
        private static void Menu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[DefensePremiumUi] exit Play mode first");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Scene scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Debug.Log("[DefensePremiumUi] " + Apply(scene));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        public static string Apply(Scene scene)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "ABORT: Play mode";
            T Find<T>() where T : Component => Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(v => v.gameObject.scene == scene);
            var notes = new List<string> { ImportIcons() };
            DefenseScreenPresenter presenter = Find<DefenseScreenPresenter>();
            notes.Add(presenter != null ? BindIcons(presenter) : "presenter not found");
            DefenseScreenView view = Find<DefenseScreenView>();
            notes.Add(view != null ? Page(view) : "collection view not found");
            TowerDetailPopupView popup = Find<TowerDetailPopupView>();
            notes.Add(popup != null ? Popup(popup) : "popup not found");
            return "Galactic Defense V2: " + string.Join("; ", notes);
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

        private static TMP_Text EnsureText(Transform parent, string name, string text, float size, Color color, TextAlignmentOptions align, bool upper = false)
        {
            TMP_Text t = parent.Find(name) is Transform x ? x.GetComponent<TMP_Text>() : Text(parent, name, text, size, color, align, "Fredoka_HUD", false);
            t.text = text;
            Font(t, size, size * 0.6f, color, true, upper);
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

        private static Image Img(Transform t, string path) => t != null && t.Find(path) is Transform x ? x.GetComponent<Image>() : null;

        private static RectTransform Rt(Transform t, string path) => t != null ? t.Find(path) as RectTransform : null;

        private static void TopBox(RectTransform rect, float top, float height)
        {
            if (rect == null) return;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -top);
            rect.sizeDelta = new Vector2(rect.sizeDelta.x, height);
        }

        private static void Height(Component c, float h)
        {
            LayoutElement le = c.GetComponent<LayoutElement>() ?? c.gameObject.AddComponent<LayoutElement>();
            le.minHeight = le.preferredHeight = h;
        }

        private static void Width(Component c, float w, float flexible = 0f)
        {
            LayoutElement le = c.GetComponent<LayoutElement>() ?? c.gameObject.AddComponent<LayoutElement>();
            le.minWidth = le.preferredWidth = w;
            le.flexibleWidth = flexible;
        }

        private static Image Bar(Transform parent, string name, out Image fill)
        {
            Image track = Ensure(parent, name, Kit("Kit_PanelInsetDark"), new Color(0.55f, 0.62f, 0.85f, 1f));
            track.pixelsPerUnitMultiplier = 3f;
            fill = Ensure(track.transform, "Fill", Gal("Gal2_BarFill"), new Color(0.45f, 0.95f, 0.3f, 1f));
            fill.type = UnityEngine.UI.Image.Type.Filled;
            fill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            fill.fillOrigin = 0;
            fill.preserveAspect = false;
            Stretch(fill.rectTransform, 3f, 3f, 3f, 3f);
            return track;
        }

        // ------------------------------------------------------------------ icons

        /// <summary>Only the 25 standalone stat icons: 256 max size, clamp (they are 256 x 256 UI sprites). GUIDs untouched.</summary>
        private static string ImportIcons()
        {
            int changed = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { IconDir.TrimEnd('/') }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) continue;
                if (ti.maxTextureSize == 256 && ti.wrapMode == TextureWrapMode.Clamp && !ti.mipmapEnabled && ti.textureType == TextureImporterType.Sprite) continue;
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = false;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.maxTextureSize = 256;
                ti.SaveAndReimport();
                changed++;
            }

            return "stat icon imports adjusted: " + changed;
        }

        private static string BindIcons(DefenseScreenPresenter presenter)
        {
            var so = new SerializedObject(presenter);
            SerializedProperty icons = so.FindProperty("_statIcons");
            int bound = 0;
            foreach (var (field, icon) in IconMap)
            {
                SerializedProperty p = icons.FindPropertyRelative(field);
                Sprite s = Icon(icon);
                if (p == null || s == null) continue;
                p.objectReferenceValue = s;
                bound++;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            return "stat icons bound: " + bound + "/" + IconMap.Length;
        }

        // ------------------------------------------------------------------ collection page

        private static string Page(DefenseScreenView view)
        {
            Transform root = view.transform.Find("DefenseRoot");
            Transform content = root != null ? root.Find("Scroll/Viewport/Content") : null;
            if (content == null) return "collection: DefenseRoot/Scroll/Viewport/Content missing";
            var vl = content.GetComponent<VerticalLayoutGroup>();
            vl.padding = new RectOffset(36, 36, 26, 340); // Get Card ends above the bottom navigation
            vl.spacing = 22f;

            if (content.Find("Title") is RectTransform title)
            {
                Height(title, 128f);
                if (Img(title, "Bar") is Image bar)
                {
                    Skin(bar, "Kit_Header_Blue", HeaderTint, 0.9f);
                    Stretch(bar.rectTransform, 0f, 0f, 0f, 0f);
                }

                Image icon = Ensure(title, "Icon", Icon("Defense"), Color.white, false);
                Place(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(84f, 4f), new Vector2(96f, 96f));
                if (Txt(title, "Label") is TMP_Text label)
                {
                    Font(label, 56f, 36f, Color.white, true, true);
                    label.alignment = TextAlignmentOptions.Center;
                    Stretch(label.rectTransform, 150f, 10f, 150f, 10f);
                }
            }

            if (content.Find("CritPanel") is RectTransform crit)
            {
                Height(crit, 92f);
                Skin(Img(crit, "Bar"), "Kit_Panel", Navy, 1.4f);
                if (Img(crit, "Row/Icon") is Image ci)
                {
                    ci.sprite = Icon("CriticalDamage") ?? ci.sprite;
                    ci.preserveAspect = true;
                    ci.rectTransform.sizeDelta = new Vector2(64f, 64f);
                    if (ci.GetComponent<LayoutElement>() is LayoutElement le) { le.preferredWidth = le.minWidth = 64f; le.preferredHeight = le.minHeight = 64f; }
                }

                Font(Txt(crit, "Row/Label"), 40f, 26f, Color.white);
                Font(Txt(crit, "Row/Value"), 46f, 30f, Gold);
                if (crit.Find("InfoButton") is RectTransform info)
                {
                    Skin(info.GetComponent<Image>(), "Kit_Button_Blue", Color.white);
                    Place(info, new Vector2(1f, 0.5f), new Vector2(-48f, 0f), new Vector2(66f, 66f));
                    info.pivot = new Vector2(0.5f, 0.5f);
                    Font(Txt(info, "Label"), 38f, 26f, Color.white);
                }
            }

            if (content.Find("UpgradeCardsHeader") is RectTransform cards)
            {
                Height(cards, 84f);
                Skin(Img(cards, "Bar"), "Kit_Header_Blue", HeaderTint, 1.2f);
                if (Txt(cards, "Label") is TMP_Text l)
                {
                    Font(l, 42f, 28f, Color.white, true, true);
                    l.alignment = TextAlignmentOptions.Center;
                }
            }

            if (content.Find("NoCardsLabel") is RectTransform noCards && Txt(noCards, "Label") is TMP_Text nl)
            {
                Height(noCards, 80f);
                Font(nl, 32f, 22f, Soft);
                nl.textWrappingMode = TextWrappingModes.Normal;
                nl.alignment = TextAlignmentOptions.Center;
            }

            if (content.Find("GetCards/Button") is RectTransform get)
            {
                Skin(get.GetComponent<Image>(), "Kit_Button_Green", Color.white);
                get.sizeDelta = new Vector2(540f, 128f);
                if (Txt(get, "Label") is TMP_Text gl) Font(gl, 50f, 32f, Color.white, true, true);
            }

            if (root.Find("CritTooltip/Bubble") is RectTransform bubble)
            {
                Skin(bubble.GetComponent<Image>(), "Kit_Panel", Navy, 0.8f);
                Font(Txt(bubble, "Text"), 34f, 24f, Color.white, false);
                if (Txt(bubble, "Text") is TMP_Text bt) bt.textWrappingMode = TextWrappingModes.Normal;
            }

            return "collection restyled";
        }

        // ------------------------------------------------------------------ popup

        private static string Popup(TowerDetailPopupView view)
        {
            var so = new SerializedObject(view);
            var panel = so.FindProperty("_panel").objectReferenceValue as RectTransform;
            if (panel == null) return "popup: panel missing";
            Transform frame = panel.Find("Frame");
            Skin(frame.GetComponent<Image>(), "Kit_Panel", Navy, 0.6f);
            var contentRt = (RectTransform)frame.Find("Content");
            contentRt.offsetMin = new Vector2(30f, 30f);
            contentRt.offsetMax = new Vector2(-30f, -170f);

            // header + close inside it
            if (panel.Find("TitleBar") is RectTransform header)
            {
                Skin(header.GetComponent<Image>(), "Kit_Header_Blue", HeaderTint, 0.9f);
                header.anchorMin = new Vector2(0f, 1f);
                header.anchorMax = new Vector2(1f, 1f);
                header.pivot = new Vector2(0.5f, 1f);
                header.offsetMin = new Vector2(16f, -156f);
                header.offsetMax = new Vector2(-16f, -16f);
                if (Txt(header, "Title") is TMP_Text title)
                {
                    Font(title, 52f, 30f, Color.white, true, true);
                    title.alignment = TextAlignmentOptions.Center;
                    Stretch(title.rectTransform, 150f, 14f, 150f, 12f);
                }
            }

            if (so.FindProperty("_closeButton").objectReferenceValue is Button close)
            {
                var ci = close.GetComponent<Image>();
                ci.sprite = Kit("Kit_Close");
                ci.type = UnityEngine.UI.Image.Type.Simple;
                ci.preserveAspect = true;
                Place((RectTransform)close.transform, new Vector2(1f, 1f), new Vector2(-90f, -86f), new Vector2(108f, 108f));
                if (panel.Find("TitleBar") is Transform hb && close.transform.GetSiblingIndex() < hb.GetSiblingIndex()) close.transform.SetSiblingIndex(hb.GetSiblingIndex());
            }

            // previous / next: blue kit buttons on the preview's sides (were green arrows sticking out of the window)
            float previewMid = 170f + PreviewH * 0.5f;
            foreach (var (field, left) in new[] { ("_previousButton", true), ("_nextButton", false) })
            {
                if (!(so.FindProperty(field).objectReferenceValue is Button b)) continue;
                var rt = (RectTransform)b.transform;
                Skin(b.GetComponent<Image>(), "Kit_Button_Blue", Color.white);
                rt.localScale = Vector3.one;
                Place(rt, new Vector2(left ? 0f : 1f, 1f), new Vector2(left ? 74f : -74f, -previewMid), new Vector2(76f, 104f));
                TMP_Text glyph = EnsureText(rt, "Label", left ? "<" : ">", 56f, Color.white, TextAlignmentOptions.Center);
                Stretch(glyph.rectTransform, 0f, 6f, 0f, 0f);
                if (b.GetComponent<UiPressScale>() == null) b.gameObject.AddComponent<UiPressScale>();
                if (panel.Find("TitleBar") is Transform hb && rt.GetSiblingIndex() < hb.GetSiblingIndex()) rt.SetSiblingIndex(hb.GetSiblingIndex());
            }

            Transform core = contentRt.Find("CorePage");
            CorePage(view, so, core);
            FullPage(contentRt.Find("FullPage"));
            AboutPage(view, contentRt.Find("AboutPage"));

            // tabs
            if (panel.Find("TabBar") is RectTransform tabBar)
            {
                Skin(tabBar.GetComponent<Image>(), "Kit_Panel", Navy, 0.8f);
                SerializedProperty tabs = so.FindProperty("_tabImages");
                for (int i = 0; i < tabs.arraySize; i++)
                {
                    if (!(tabs.GetArrayElementAtIndex(i).objectReferenceValue is Image ti)) continue;
                    Skin(ti, i == 0 ? "Kit_Button_Green" : "Kit_Button_Blue", Color.white);
                    Font(Txt(ti.transform, "Label"), 38f, 24f, Color.white, true, true);
                }
            }

            if (panel.Find("Tooltip/Bubble") is RectTransform tip)
            {
                Skin(tip.GetComponent<Image>(), "Kit_Panel", Navy, 0.8f);
                Font(Txt(tip, "Text"), 34f, 24f, Color.white, false);
                if (Txt(tip, "Text") is TMP_Text tt) tt.textWrappingMode = TextWrappingModes.Normal;
            }

            if (panel.Find("Toast") is RectTransform toast) Skin(toast.GetComponent<Image>(), "Kit_PanelInsetDark", Color.white, 1.2f);

            so.FindProperty("_tabSelected").objectReferenceValue = Kit("Kit_Button_Green");
            so.FindProperty("_tabNormal").objectReferenceValue = Kit("Kit_Button_Blue");
            so.FindProperty("_previewFrameNormal").objectReferenceValue = Kit("Kit_Panel");
            so.FindProperty("_previewFrameSpecial").objectReferenceValue = Kit("Kit_PanelPurple");
            so.FindProperty("_cellRowNormal").vector2Value = CellsNormal;
            so.FindProperty("_cellRowWithStatus").vector2Value = CellsWithStatus;
            SerializedProperty arrowY = so.FindProperty("_arrowYByPage");
            arrowY.arraySize = 3;
            arrowY.GetArrayElementAtIndex(0).floatValue = -previewMid;   // Core: middle of the 3D picture
            arrowY.GetArrayElementAtIndex(1).floatValue = -(170f + 53f); // Full: beside the LEVEL heading
            arrowY.GetArrayElementAtIndex(2).floatValue = -(170f + 53f); // About: beside the ABOUT TOWER heading
            so.FindProperty("_levelUpReadySprite").objectReferenceValue = Kit("Kit_Button_Green");
            so.FindProperty("_levelUpBlockedSprite").objectReferenceValue = Kit("Kit_Button_Gray");
            so.ApplyModifiedPropertiesWithoutUndo();
            return "popup restyled (header, preview, stats, requirements, about traits, tabs)";
        }

        private static void CorePage(TowerDetailPopupView view, SerializedObject so, Transform core)
        {
            if (core == null) return;
            if (core.Find("PreviewFrame") is RectTransform frame)
            {
                TopBox(frame, 0f, PreviewH);
                Skin(frame.GetComponent<Image>(), "Kit_Panel", Color.white, 1.4f);
                if (Img(frame, "Glow") is Image glow) glow.color = new Color(1f, 1f, 1f, 0.25f);
                if (frame.Find("TypeBadge") is RectTransform badge) Place(badge, new Vector2(1f, 0f), new Vector2(-62f, 62f), new Vector2(84f, 84f));
            }

            if (core.Find("LevelPlate") is RectTransform plate)
            {
                Skin(plate.GetComponent<Image>(), "Kit_Capsule", Color.white);
                plate.anchorMin = plate.anchorMax = new Vector2(0.5f, 1f);
                plate.pivot = new Vector2(0.5f, 0.5f);
                plate.anchoredPosition = new Vector2(0f, -LevelY);
                plate.sizeDelta = new Vector2(320f, 64f);
                Font(Txt(plate, "Level"), 38f, 24f, Color.white, true, true);
            }

            if (core.Find("StatusStrip") is RectTransform strip) strip.anchoredPosition = new Vector2(strip.anchoredPosition.x, -StripTop);
            if (core.Find("CoreCells") is RectTransform cells)
            {
                TopBox(cells, CellsNormal.x, CellsNormal.y);
                if (cells.GetComponent<HorizontalLayoutGroup>() is HorizontalLayoutGroup hl) hl.spacing = 16f;
            }

            if (so.FindProperty("_coreCellTemplate").objectReferenceValue is TowerStatCellView cell)
            {
                Transform c = cell.transform;
                Skin(c.GetComponent<Image>(), "Kit_Panel", RowTint, 1.3f);
                if (Rt(c, "Icon") is RectTransform ic) Place(ic, new Vector2(0.5f, 1f), new Vector2(0f, -76f), new Vector2(108f, 108f));
                if (Txt(c, "Label") is TMP_Text l)
                {
                    Font(l, 30f, 20f, Soft);
                    l.textWrappingMode = TextWrappingModes.Normal;
                    l.alignment = TextAlignmentOptions.Center;
                    l.rectTransform.anchoredPosition = new Vector2(0f, -136f);
                    l.rectTransform.sizeDelta = new Vector2(-16f, 70f);
                }

                if (Txt(c, "Value") is TMP_Text v)
                {
                    Font(v, 48f, 28f, Color.white);
                    v.alignment = TextAlignmentOptions.Center;
                    v.richText = true;
                    v.rectTransform.anchoredPosition = new Vector2(0f, 18f);
                    v.rectTransform.sizeDelta = new Vector2(-12f, 66f);
                }
            }

            // UPGRADE REQUIREMENTS: title, Coins / Tower Cards rows with bars, reason, LEVEL UP
            foreach (string name in new[] { "UpgradePanel", "StatusPanel" })
            {
                if (!(core.Find(name) is RectTransform p)) continue;
                TopBox(p, UpgradeTop, UpgradeH);
                Skin(p.GetComponent<Image>(), "Kit_Panel", PanelTint, 1.2f);
            }

            if (core.Find("UpgradePanel") is RectTransform up)
            {
                TMP_Text head = EnsureText(up, "Title", DefenseStrings.UpgradeRequirements, 28f, Cyan, TextAlignmentOptions.Center, true);
                TopBox(head.rectTransform, 16f, 40f);
                if (up.Find("CostRow") is RectTransform row)
                {
                    row.anchorMin = new Vector2(0f, 1f);
                    row.anchorMax = new Vector2(1f, 1f);
                    row.pivot = new Vector2(0.5f, 1f);
                    row.anchoredPosition = new Vector2(0f, -62f);
                    row.sizeDelta = new Vector2(-56f, 134f);
                    if (row.GetComponent<HorizontalLayoutGroup>() is HorizontalLayoutGroup old) Object.DestroyImmediate(old);
                    var vl = row.GetComponent<VerticalLayoutGroup>() ?? row.gameObject.AddComponent<VerticalLayoutGroup>();
                    vl.spacing = 10f;
                    vl.childAlignment = TextAnchor.UpperCenter;
                    vl.childControlWidth = vl.childControlHeight = true;
                    vl.childForceExpandWidth = true;
                    vl.childForceExpandHeight = false;
                    CostLine(row.Find("Coins"), "Coins", out Image coinBar);
                    CostLine(row.Find("Cards"), "Upgrade Cards", out Image cardBar);
                    W(view, ("_coinBar", coinBar), ("_cardBar", cardBar));
                }

                TMP_Text reason = EnsureText(up, "Reason", DefenseStrings.NotEnoughCards, 26f, Salmon, TextAlignmentOptions.Center);
                Place(reason.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 140f), new Vector2(760f, 36f));
                reason.gameObject.SetActive(false);
                W(view, ("_reasonText", reason));

                if (up.Find("LevelUpButton") is RectTransform lb)
                {
                    lb.anchorMin = lb.anchorMax = new Vector2(0.5f, 0f);
                    lb.pivot = new Vector2(0.5f, 0f);
                    lb.anchoredPosition = new Vector2(0f, 20f);
                    lb.sizeDelta = new Vector2(480f, 102f);
                    Skin(lb.GetComponent<Image>(), "Kit_Button_Green", Color.white);
                    W(view, ("_levelUpImage", lb.GetComponent<Image>()));
                    Font(Txt(lb, "Row/Label"), 44f, 28f, Color.white, true, true);
                }

                if (Txt(up, "MaxLabel") is TMP_Text max) Font(max, 56f, 34f, Gold, true, true);
            }

            if (Txt(core, "UpgradeBonus") is TMP_Text bonus)
            {
                Image bonusPlate = Ensure(core, "UpgradeBonusPlate", Kit("Kit_PanelInsetDark"), Color.white);
                bonusPlate.pixelsPerUnitMultiplier = 2f;
                TopBox(bonusPlate.rectTransform, BonusTop, 58f);
                bonusPlate.rectTransform.sizeDelta = new Vector2(-260f, 58f);
                if (bonusPlate.transform.GetSiblingIndex() > bonus.transform.GetSiblingIndex()) bonusPlate.transform.SetSiblingIndex(bonus.transform.GetSiblingIndex());
                TopBox(bonus.rectTransform, BonusTop, 58f);
                Font(bonus, 34f, 22f, Color.white);
                bonus.richText = true;
                bonus.alignment = TextAlignmentOptions.Center;
                bonusPlate.gameObject.SetActive(bonus.gameObject.activeSelf);
                W(view, ("_bonusPlate", bonusPlate.gameObject));
            }
        }

        /// <summary>[icon] Name / bar  ...  owned/required - one requirement line (the group keeps its Icon and Text).</summary>
        private static void CostLine(Transform group, string name, out Image fill)
        {
            fill = null;
            if (group == null) return;
            Height(group, 62f);
            var hl = group.GetComponent<HorizontalLayoutGroup>();
            hl.spacing = 16f;
            hl.childAlignment = TextAnchor.MiddleLeft;
            hl.childControlWidth = hl.childControlHeight = true;
            hl.childForceExpandWidth = false;
            hl.childForceExpandHeight = false;
            Image icon = Img(group, "Icon");
            if (icon != null)
            {
                Width(icon, 60f);
                Height(icon, 60f);
                icon.transform.SetSiblingIndex(0);
            }

            RectTransform body = EnsureNode(group, "Body");
            body.SetSiblingIndex(1);
            Width(body, 300f, 1f);
            Height(body, 60f);
            var bl = body.GetComponent<VerticalLayoutGroup>() ?? body.gameObject.AddComponent<VerticalLayoutGroup>();
            bl.spacing = 4f;
            bl.childControlWidth = bl.childControlHeight = true;
            bl.childForceExpandWidth = true;
            bl.childForceExpandHeight = false;
            TMP_Text label = EnsureText(body, "Name", name, 28f, Color.white, TextAlignmentOptions.Left);
            Height(label, 32f);
            Image track = Bar(body, "Bar", out fill);
            Height(track, 18f);
            if (Txt(group, "Text") is TMP_Text amount)
            {
                amount.transform.SetSiblingIndex(2);
                Font(amount, 36f, 24f, Color.white);
                amount.richText = true;
                amount.alignment = TextAlignmentOptions.Right;
                Width(amount, 230f);
                if (amount.GetComponent<ContentSizeFitter>() is ContentSizeFitter csf) Object.DestroyImmediate(csf);
            }
        }

        private static void FullPage(Transform full)
        {
            if (full == null) return;
            Skin(Img(full, "Background"), "Kit_Panel", ListWell, 1.2f);
            if (full.Find("Glow") is Transform g) g.gameObject.SetActive(false);
            if (Txt(full, "Level") is TMP_Text level)
            {
                Font(level, 44f, 28f, Color.white, true, true);
                TopBox(level.rectTransform, 18f, 70f);
            }

            if (full.Find("Grid") is RectTransform grid)
            {
                TopBox(grid, 100f, 1170f);
                grid.offsetMin = new Vector2(20f, grid.offsetMin.y);
                grid.offsetMax = new Vector2(-20f, grid.offsetMax.y);
                if (grid.Find("FullCellTemplate") is Transform cell) StatCard(cell);
            }
        }

        private static void StatCard(Transform cell)
        {
            Skin(cell.GetComponent<Image>(), "Kit_Panel", RowTint, 1.3f);
            if (Rt(cell, "Icon") is RectTransform ic) Place(ic, new Vector2(0f, 0.5f), new Vector2(68f, 0f), new Vector2(92f, 92f));
            if (Txt(cell, "Label") is TMP_Text l) Font(l, 30f, 20f, Soft);
            if (Txt(cell, "Value") is TMP_Text v)
            {
                Font(v, 38f, 24f, Color.white);
                v.richText = true;
            }

            if (cell.Find("HelpButton") is RectTransform help)
            {
                Skin(help.GetComponent<Image>(), "Kit_Button_Blue", Color.white);
                help.sizeDelta = new Vector2(50f, 50f);
                Font(Txt(help, "Label"), 32f, 22f, Color.white);
            }
        }

        private static void AboutPage(TowerDetailPopupView view, Transform about)
        {
            if (about == null) return;
            Skin(Img(about, "Background"), "Kit_Panel", ListWell, 1.2f);
            if (about.Find("Glow") is Transform g) g.gameObject.SetActive(false);
            if (Txt(about, "Heading") is TMP_Text heading)
            {
                Font(heading, 44f, 28f, Color.white, true, true);
                TopBox(heading.rectTransform, 18f, 70f);
            }

            const float previewTop = 96f, previewH = 420f;
            if (about.Find("PreviewFrame") is RectTransform frame)
            {
                TopBox(frame, previewTop, previewH);
                frame.sizeDelta = new Vector2(-40f, previewH);
                Skin(frame.GetComponent<Image>(), "Kit_Panel", Color.white, 1.4f);
            }

            // description + combat characteristics stacked under the picture
            RectTransform body = EnsureNode(about, "AboutBody");
            body.anchorMin = new Vector2(0f, 0f);
            body.anchorMax = new Vector2(1f, 1f);
            body.offsetMin = new Vector2(20f, 20f);
            body.offsetMax = new Vector2(-20f, -(previewTop + previewH + 18f));
            var vl = body.GetComponent<VerticalLayoutGroup>() ?? body.gameObject.AddComponent<VerticalLayoutGroup>();
            vl.spacing = 16f;
            vl.childAlignment = TextAnchor.UpperCenter;
            vl.childControlWidth = vl.childControlHeight = true;
            vl.childForceExpandWidth = true;
            vl.childForceExpandHeight = false;

            Transform box = about.Find("Box") ?? body.Find("Box");
            if (box != null)
            {
                if (box.parent != body) box.SetParent(body, false);
                box.SetSiblingIndex(0);
                if (box.GetComponent<ContentSizeFitter>() is ContentSizeFitter csf) Object.DestroyImmediate(csf);
                Skin(box.GetComponent<Image>(), "Kit_Panel", RowTint, 1.3f);
                if (box.GetComponent<VerticalLayoutGroup>() is VerticalLayoutGroup bl) bl.padding = new RectOffset(26, 26, 20, 24);
                if (Txt(box, "Text") is TMP_Text t)
                {
                    t.enableAutoSizing = false;
                    t.fontSize = 32f;
                    t.color = Color.white;
                    t.fontStyle = FontStyles.Bold;
                    t.textWrappingMode = TextWrappingModes.Normal;
                }
            }

            Image traits = Ensure(body, "Traits", Kit("Kit_Panel"), SectionTint);
            Skin(traits, "Kit_Panel", SectionTint, 1.4f);
            traits.transform.SetSiblingIndex(1);
            var tl = traits.GetComponent<VerticalLayoutGroup>() ?? traits.gameObject.AddComponent<VerticalLayoutGroup>();
            tl.padding = new RectOffset(22, 22, 14, 20);
            tl.spacing = 8f;
            tl.childControlWidth = tl.childControlHeight = true;
            tl.childForceExpandWidth = true;
            tl.childForceExpandHeight = false;
            TMP_Text th = EnsureText(traits.transform, "Header", DefenseStrings.CombatCharacteristics, 28f, Cyan, TextAlignmentOptions.MidlineLeft, true);
            Height(th, 42f);
            th.transform.SetSiblingIndex(0);
            RectTransform rows = EnsureNode(traits.transform, "Rows");
            rows.SetSiblingIndex(1);
            var rl = rows.GetComponent<VerticalLayoutGroup>() ?? rows.gameObject.AddComponent<VerticalLayoutGroup>();
            rl.spacing = 8f;
            rl.childControlWidth = rl.childControlHeight = true;
            rl.childForceExpandWidth = true;
            rl.childForceExpandHeight = false;

            TowerStatCellView template = rows.Find("TraitTemplate") is Transform tt ? tt.GetComponent<TowerStatCellView>() : null;
            if (template == null)
            {
                Image row = Image(rows, "TraitTemplate", Kit("Kit_PanelInsetDark"), Color.white, true, false);
                template = row.gameObject.AddComponent<TowerStatCellView>();
            }

            Transform r = template.transform;
            Image plate = r.GetComponent<Image>();
            Skin(plate, "Kit_PanelInsetDark", Color.white, 2f);
            plate.raycastTarget = false;
            Height(template, 66f);
            Image icon = Ensure(r, "Icon", null, Color.white, false);
            Place(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(42f, 0f), new Vector2(50f, 50f));
            TMP_Text label = EnsureText(r, "Label", "Stat", 30f, Soft, TextAlignmentOptions.MidlineLeft);
            Place(label.rectTransform, new Vector2(0f, 0.5f), new Vector2(84f + 230f, 0f), new Vector2(460f, 52f));
            TMP_Text value = EnsureText(r, "Value", "0", 32f, Color.white, TextAlignmentOptions.MidlineRight);
            Place(value.rectTransform, new Vector2(1f, 0.5f), new Vector2(-24f - 150f, 0f), new Vector2(300f, 52f));
            value.richText = true;
            W(template, ("_icon", icon), ("_label", label), ("_value", value));
            template.gameObject.SetActive(false);
            W(view, ("_aboutTraitsRoot", rows), ("_aboutTraitTemplate", template));
        }
    }
}
