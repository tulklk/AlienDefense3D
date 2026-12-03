using System.Collections.Generic;
using AlienDefense.UI.MainMenu;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static AlienDefense.EditorTools.MenuUi.MenuUiFactory;

namespace AlienDefense.EditorTools.MenuUi
{
    /// <summary>MainMenu HUD layout pass (2026-11-23). Runs at the end of MainMenuHudPolishBuilder (so a rebuild keeps it)
    /// or alone from its menu. Only moves / resizes / re-skins existing objects - every view, presenter reference and
    /// button callback stays as it was. Fixes found in the audit:
    ///  * Resource capsules: Kit_Capsule has 46 px borders but was drawn 54 px tall (92 px of borders) -> Unity squashed
    ///    the rounded ends unevenly. Now pixelsPerUnitMultiplier keeps the borders inside the height; all three bars
    ///    share one geometry (icon, text area, add button).
    ///  * Player identity: square avatar (it was 98x91, stretched), level plate, a wider XP bar, power row.
    ///  * Notification badges with NO sprite rendered as red squares: they now use the kit's round Kit_Badge, sit on
    ///    the button's corner and never block taps (raycast off).
    ///  * The daily directive banner ended 16 px above the navigation slot, under the selected tab's pop (the tile grows
    ///    to 1.25x height): the centre column now reserves that pop + a gap.
    ///  * HUD icons were 1254 px images drawn at 24-90 px (no mipmaps): heavy minification shimmer and wasted memory.
    ///    Their import max size is lowered to ~3x the largest size they are drawn at anywhere in MainMenu.
    /// Canvas: 1080x2280, match height -> on 20:9 phones the canvas is only ~1026 wide; the HUD fits in 960.</summary>
    public static class MainMenuHudLayout
    {
        private const string ScenePath = "Assets/_Game/Scenes/Menu/MainMenu.unity";

        // Bottom navigation: slot height 250, the selected tile grows to 1.25x (BottomNavTabView._selectedScale).
        private const float NavSlotHeight = 250f;
        private const float NavSelectedScale = 1.25f;
        private const float BannerGap = 18f;

        [MenuItem("AlienDefense/UI Kit/Main Menu HUD Layout (resource bars, badges, directive)")]
        private static void Menu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (EditorSceneManager.GetActiveScene().path != ScenePath) EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Debug.Log(Apply());
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        }

        /// <summary>Applies the layout to the open MainMenu scene. Returns a short report.</summary>
        public static string Apply()
        {
            var report = new List<string>();
            report.Add("sprites resized: " + FixSpriteImport());
            report.Add("profile: " + LayoutProfile());
            report.Add("resources: " + LayoutResources());
            report.Add("badges: " + StyleBadges());
            report.Add("directive: " + ReserveNavPop());
            report.Add("close buttons: " + FixSpritelessCloseButtons());
            report.Add("rails: " + AlignTopHudToRails());
            report.Add("directive: " + QuestBannerPolish.Apply(Object.FindFirstObjectByType<QuestBannerView>(FindObjectsInactive.Include)));
            return "[MainMenuHudLayout] " + string.Join(" | ", report);
        }

        [MenuItem("AlienDefense/UI Kit/Main Menu HUD - Align Top Bar To Side Rails")]
        private static void AlignMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[MainMenuHudLayout] exit Play mode first"); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (EditorSceneManager.GetActiveScene().path != ScenePath) EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Debug.Log("[MainMenuHudLayout] " + AlignTopHudToRails());
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        }

        /// <summary>User request 2026-11-27: the top bar spreads to the screen sides so its outer edges line up with the two event
        /// rails - the avatar's left edge with the left rail plate, the coin bar's right edge with the right rail plate. The rails
        /// are edge-anchored (PlayRow layout, padding 8), so the measured insets hold on every screen width.</summary>
        public static string AlignTopHudToRails()
        {
            var profile = Object.FindFirstObjectByType<PlayerProfileWidgetView>(FindObjectsInactive.Include);
            if (profile == null) return "no PlayerProfileWidgetView";
            var inner = profile.transform.parent as RectTransform; // SafeArea/TopHUD/TopHUD
            RectTransform safe = FindUp(inner, "SafeArea");
            Transform play = safe != null ? safe.Find("MenuContentRoot/PlayPanel/PlayRow") : null;
            var leftBg = play != null ? play.Find("LeftRailSlot/LeftFeatureRail/RailBackground") as RectTransform : null;
            var rightBg = play != null ? play.Find("RightRailSlot/RightFeatureRail/RailBackground") as RectTransform : null;
            RectTransform resources = Child(inner, "ResourceRow");
            if (safe == null || leftBg == null || rightBg == null || resources == null) return "rails / resource row not found - unchanged";

            Canvas.ForceUpdateCanvases();
            UnityEngine.Rect s = LocalRect(safe, safe), l = LocalRect(leftBg, safe), r = LocalRect(rightBg, safe);
            float leftInset = l.xMin - s.xMin, rightInset = s.xMax - r.xMax;

            // leftmost visible HUD piece: the animated avatar (it overhangs the widget by a few px) or the widget itself
            var avatar = profile.transform.Find("HudCosmetic") as RectTransform;
            float hudLeft = Mathf.Min(LocalRect((RectTransform)profile.transform, safe).xMin, avatar != null ? LocalRect(avatar, safe).xMin : float.MaxValue);
            float hudRight = LocalRect(resources, safe).xMax;
            float dl = (s.xMin + leftInset) - hudLeft, dr = (s.xMax - rightInset) - hudRight;
            inner.offsetMin = new Vector2(inner.offsetMin.x + dl, inner.offsetMin.y);
            inner.offsetMax = new Vector2(inner.offsetMax.x + dr, inner.offsetMax.y);
            EditorUtility.SetDirty(inner);
            return "top bar edges at " + leftInset.ToString("F0") + " / " + rightInset.ToString("F0") + " px from the screen sides (moved " + dl.ToString("F0") + " / " + dr.ToString("F0") + ")";
        }

        private static RectTransform FindUp(Transform t, string name)
        {
            for (; t != null; t = t.parent) if (t.name == name) return t as RectTransform;
            return null;
        }

        /// <summary>Rect of <paramref name="rt"/> in the local space of <paramref name="space"/>.</summary>
        private static UnityEngine.Rect LocalRect(RectTransform rt, RectTransform space)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            Vector3 a = space.InverseTransformPoint(c[0]), b = space.InverseTransformPoint(c[2]);
            return UnityEngine.Rect.MinMaxRect(a.x, a.y, b.x, b.y);
        }

        // ------------------------------------------------------------------ player identity
        /// <summary>Extra width given to the (animated) HUD avatar, user request 2026-11-27: everything right of it moves by this.</summary>
        public const float AvatarGrow = 28f;

        public static string LayoutProfile()
        {
            var profile = Object.FindFirstObjectByType<PlayerProfileWidgetView>(FindObjectsInactive.Include);
            if (profile == null) return "no PlayerProfileWidgetView";
            var root = (RectTransform)profile.transform;
            Rect(root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(430f + AvatarGrow, 120f));

            RectTransform frame = Child(root, "AvatarFrame");
            RectTransform avatar = Child(root, "AvatarImage");
            if (frame != null)
            {
                Rect(frame, TopLeft, TopLeft, TopLeft, new Vector2(0f, -6f), new Vector2(104f, 104f));
                Aspect(frame);
            }

            if (avatar != null)
            {
                Rect(avatar, TopLeft, TopLeft, TopLeft, new Vector2(0f, -4f), new Vector2(104f + AvatarGrow, 104f + AvatarGrow)); // square tap target over the animated HUD avatar
                Aspect(avatar);
            }

            // Level number on its own navy plate (no longer squeezed between avatar and XP bar).
            RectTransform level = Child(root, "PlayerLevelText");
            if (level != null)
            {
                Image plate = EnsurePlate(root, "LevelPlate", level.GetSiblingIndex());
                Rect(plate.rectTransform, TopLeft, TopLeft, TopLeft, new Vector2(112f + AvatarGrow, -10f), new Vector2(58f, 40f));
                Capsule(plate, 40f);
                level.SetParent(plate.transform, false);
                Rect(level, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                Text(level, 28f, 16f, TextAlignmentOptions.Center);
            }
            else if (Child(root, "LevelPlate") is RectTransform existingPlate)
            {
                // later runs: the level text already lives inside the plate - still move the plate
                Rect(existingPlate, TopLeft, TopLeft, TopLeft, new Vector2(112f + AvatarGrow, -10f), new Vector2(58f, 40f));
            }

            RectTransform xp = Child(root, "XPProgress");
            if (xp != null)
            {
                Rect(xp, TopLeft, TopLeft, TopLeft, new Vector2(176f + AvatarGrow, -14f), new Vector2(196f, 32f));
                if (xp.TryGetComponent(out Image xpBg)) Capsule(xpBg, 32f);
                RectTransform fill = Child(xp, "Fill");
                if (fill != null) Rect(fill, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-8f, -8f));
                RectTransform xpText = Child(xp, "XpText");
                if (xpText != null)
                {
                    Rect(xpText, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-16f, 0f));
                    Text(xpText, 20f, 13f, TextAlignmentOptions.Center);
                }
            }

            RectTransform edit = Child(root, "ProfileExtraButton");
            if (edit != null)
            {
                Rect(edit, TopLeft, TopLeft, TopLeft, new Vector2(382f + AvatarGrow, -12f), new Vector2(38f, 38f));
                Aspect(edit);
            }

            RectTransform power = Child(root, "PowerIcon");
            if (power != null)
            {
                Rect(power, TopLeft, TopLeft, TopLeft, new Vector2(112f + AvatarGrow, -56f), new Vector2(50f, 44f));
                Aspect(power);
            }

            RectTransform powerText = Child(root, "SecondaryProgressText");
            if (powerText != null)
            {
                Rect(powerText, TopLeft, TopLeft, TopLeft, new Vector2(166f + AvatarGrow, -58f), new Vector2(170f, 40f));
                Text(powerText, 30f, 18f, TextAlignmentOptions.MidlineLeft);
            }

            return "ok";
        }

        // ------------------------------------------------------------------ energy / gems / coins
        private const float BarWidth = 170f;
        private const float BarHeight = 60f;

        private static string LayoutResources()
        {
            int n = 0;
            ResourceWidgetView[] widgets = Object.FindObjectsByType<ResourceWidgetView>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            RectTransform row = null;
            foreach (ResourceWidgetView widget in widgets)
            {
                var w = (RectTransform)widget.transform;
                if (w.parent == null || w.parent.name != "ResourceRow") continue; // only the HUD row
                row = (RectTransform)w.parent;
                w.sizeDelta = new Vector2(BarWidth, BarHeight);
                if (w.TryGetComponent(out LayoutElement le))
                {
                    le.preferredWidth = le.minWidth = BarWidth;
                    le.preferredHeight = le.minHeight = BarHeight;
                    le.flexibleWidth = 0f;
                }

                RectTransform bg = Child(w, "BG");
                if (bg != null)
                {
                    // Capsule behind the text; its left cap tucks under the icon.
                    Rect(bg, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(9f, 0f), new Vector2(-18f, -8f));
                    if (bg.TryGetComponent(out Image bgImage)) Capsule(bgImage, BarHeight - 8f);
                }

                RectTransform icon = Child(w, "Icon");
                if (icon != null)
                {
                    Rect(icon, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(28f, 0f), new Vector2(58f, 58f));
                    Aspect(icon);
                    RectTransform add = Child(icon, "AddButton");
                    if (add != null)
                    {
                        Rect(add, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-6f, 8f), new Vector2(24f, 24f));
                        Aspect(add);
                    }
                }

                RectTransform amount = Child(w, "AmountText");
                if (amount != null)
                {
                    Rect(amount, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(30f, 0f), new Vector2(-76f, 0f));
                    Text(amount, 28f, 16f, TextAlignmentOptions.Center);
                }

                n++;
            }

            if (row != null)
            {
                Rect(row, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0f, -6f), new Vector2(3 * BarWidth + 2 * 8f, BarHeight + 4f));
                if (row.TryGetComponent(out HorizontalLayoutGroup h))
                {
                    h.spacing = 8f;
                    h.childAlignment = TextAnchor.UpperRight;
                    h.childForceExpandWidth = h.childForceExpandHeight = false;
                    h.childControlWidth = h.childControlHeight = false;
                    h.padding = new RectOffset(0, 0, 0, 0);
                }
            }

            return n + " bars";
        }

        // ------------------------------------------------------------------ badges
        private static string StyleBadges()
        {
            Sprite badge = Kit("Kit_Badge");
            if (badge == null) return "Kit_Badge missing";
            int n = 0;
            foreach (NotificationBadgeView view in Object.FindObjectsByType<NotificationBadgeView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!view.TryGetComponent(out Image img) || img.sprite != null) continue; // nav badges / mission tabs already have art
                img.sprite = badge;
                img.type = UnityEngine.UI.Image.Type.Simple;
                img.preserveAspect = true;
                img.color = Color.white;
                img.raycastTarget = false; // never steals the button's tap
                var rt = (RectTransform)view.transform;
                bool avatar = rt.parent != null && rt.parent.name == "AvatarImage";
                Rect(rt, Vector2.one, Vector2.one, new Vector2(0.5f, 0.5f), avatar ? new Vector2(-6f, -6f) : new Vector2(-14f, -14f), new Vector2(30f, 30f));
                var count = view.GetComponentInChildren<TMP_Text>(true);
                if (count != null)
                {
                    var crt = (RectTransform)count.transform;
                    Rect(crt, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), Vector2.zero);
                    count.fontSize = 18f;
                    count.enableAutoSizing = true;
                    count.fontSizeMin = 11f;
                    count.fontSizeMax = 18f;
                    count.alignment = TextAlignmentOptions.Center;
                    count.color = Color.white;
                    count.fontStyle = FontStyles.Bold;
                    count.raycastTarget = false;
                }

                n++;
            }

            return n + " restyled";
        }

        // ------------------------------------------------------------------ directive banner vs navigation
        private static string ReserveNavPop()
        {
            GameObject column = GameObject.Find("Canvas/SafeArea/MenuContentRoot/PlayPanel/PlayRow/CenterColumn");
            GameObject content = GameObject.Find("Canvas/SafeArea/MenuContentRoot");
            GameObject slot = GameObject.Find("Canvas/SafeArea/BottomNavigationSlot");
            if (column == null || content == null || slot == null || !column.TryGetComponent(out VerticalLayoutGroup v)) return "nodes missing";
            // Space between the content's bottom edge and the top of the selected (popped) tile, plus a gap.
            var c = (RectTransform)content.transform;
            var s = (RectTransform)slot.transform;
            float contentBottom = c.offsetMin.y; // distance from the safe area's bottom
            float popTop = s.sizeDelta.y * NavSelectedScale;
            int padding = Mathf.CeilToInt(Mathf.Max(0f, popTop + BannerGap - contentBottom));
            v.padding = new RectOffset(v.padding.left, v.padding.right, v.padding.top, padding);
            return "column bottom padding " + padding + " (nav " + s.sizeDelta.y + " x" + NavSelectedScale + ", content bottom " + contentBottom + ")";
        }

        // ------------------------------------------------------------------ red sprite-less close buttons
        private static string FixSpritelessCloseButtons()
        {
            int n = 0;
            foreach (Button b in Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (b.name != "CloseButton" || !b.TryGetComponent(out Image img) || img.sprite != null) continue;
                img.sprite = Kit("Kit_Close");
                img.type = UnityEngine.UI.Image.Type.Simple;
                img.preserveAspect = true;
                img.color = Color.white;
                n++;
            }

            return n.ToString();
        }

        // ------------------------------------------------------------------ sprite import quality
        /// <summary>For every sprite drawn in the HUD, rails and directive banner whose texture is far larger than it is
        /// ever drawn in MainMenu: import max size = next power of two of 3x the largest drawn size (min 256, max 1024),
        /// default and Android. Bilinear, no mipmaps (UI). Shared sprites keep enough resolution for their biggest use.</summary>
        private static int FixSpriteImport()
        {
            var roots = new[] { "Canvas/SafeArea/TopHUD", "Canvas/SafeArea/MenuContentRoot/PlayPanel/PlayRow/LeftRailSlot",
                "Canvas/SafeArea/MenuContentRoot/PlayPanel/PlayRow/RightRailSlot", "Canvas/SafeArea/MenuContentRoot/PlayPanel/PlayRow/CenterColumn/QuestBanner" };
            var hudSprites = new HashSet<Sprite>();
            foreach (string path in roots)
            {
                GameObject root = GameObject.Find(path);
                if (root == null) continue;
                foreach (Image img in root.GetComponentsInChildren<Image>(true))
                {
                    if (img.sprite != null) hudSprites.Add(img.sprite);
                }
            }

            // Largest drawn size of each of those sprites anywhere in the scene (shared icons appear in other panels).
            var largest = new Dictionary<Sprite, float>();
            foreach (Image img in Object.FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (img.sprite == null || !hudSprites.Contains(img.sprite)) continue;
                Vector2 size = img.rectTransform.rect.size * img.rectTransform.lossyScale.x / Mathf.Max(0.0001f, CanvasScale(img));
                float drawn = Mathf.Max(size.x, size.y);
                largest[img.sprite] = largest.TryGetValue(img.sprite, out float d) ? Mathf.Max(d, drawn) : drawn;
            }

            int changed = 0;
            foreach (KeyValuePair<Sprite, float> pair in largest)
            {
                string path = AssetDatabase.GetAssetPath(pair.Key.texture);
                if (!(AssetImporter.GetAtPath(path) is TextureImporter importer) || !path.StartsWith("Assets/_Game/Art/Sprite/MainMenu")) continue;
                int target = Mathf.Clamp(Mathf.NextPowerOfTwo(Mathf.CeilToInt(pair.Value * 3f)), 256, 1024);
                float source = Mathf.Max(pair.Key.texture.width, pair.Key.texture.height);
                if (importer.maxTextureSize <= target && source <= target) continue;
                importer.maxTextureSize = target;
                importer.mipmapEnabled = false;
                importer.filterMode = FilterMode.Bilinear;
                importer.alphaIsTransparency = true;
                TextureImporterPlatformSettings android = importer.GetPlatformTextureSettings("Android");
                if (android.overridden)
                {
                    android.maxTextureSize = target;
                    importer.SetPlatformTextureSettings(android);
                }

                importer.SaveAndReimport();
                changed++;
            }

            return changed;
        }

        private static float CanvasScale(Graphic g)
        {
            Canvas c = g.canvas != null ? g.canvas.rootCanvas : null;
            return c != null ? c.transform.lossyScale.x : 1f;
        }

        // ------------------------------------------------------------------ helpers
        private static readonly Vector2 TopLeft = new Vector2(0f, 1f);

        private static RectTransform Child(Transform parent, string name) => parent.Find(name) as RectTransform;

        private static void Rect(RectTransform rt, Vector2 min, Vector2 max, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            rt.localScale = Vector3.one;
        }

        private static void Aspect(RectTransform rt)
        {
            if (rt.TryGetComponent(out Image img)) img.preserveAspect = true;
        }

        /// <summary>Kit_Capsule (256x96, 46 px borders) drawn at <paramref name="height"/>: the multiplier keeps both
        /// borders inside the height so the rounded ends stay round and identical on every bar.</summary>
        private static void Capsule(Image img, float height)
        {
            img.sprite = Kit("Kit_Capsule");
            img.type = UnityEngine.UI.Image.Type.Sliced;
            img.fillCenter = true;
            img.pixelsPerUnitMultiplier = Mathf.Max(1f, 92f / Mathf.Max(1f, height));
        }

        private static Image EnsurePlate(RectTransform parent, string name, int sibling)
        {
            Transform existing = parent.Find(name);
            Image img = existing != null ? existing.GetComponent<Image>() : null;
            if (img == null)
            {
                var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                go.transform.SetParent(parent, false);
                go.transform.SetSiblingIndex(sibling);
                img = go.GetComponent<Image>();
            }

            img.raycastTarget = false;
            img.color = Color.white;
            return img;
        }

        private static void Text(RectTransform rt, float max, float min, TextAlignmentOptions align)
        {
            if (!rt.TryGetComponent(out TMP_Text t)) return;
            t.enableAutoSizing = true;
            t.fontSizeMax = max;
            t.fontSizeMin = min;
            t.fontSize = max;
            t.alignment = align;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            t.margin = Vector4.zero;
            t.raycastTarget = false;
        }
    }
}
