using System.Collections.Generic;
using System.Linq;
using AlienDefense.UI.Shop;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.EditorTools.Shop
{
    /// <summary>AlienDefense/Setup/64. Apply Premium Panel (reference). Re-lays out the Shop's Premium panel after the
    /// user's reference (2026-11-30): every element larger, the whole panel centred in the content area with even
    /// margins (ShopFitToViewport scales it down on short screens), the status avatar in a tilted gold badge
    /// overhanging the top-left corner, the gift box (user art Art/Shop/SpecialOffer/2.png) on the right with its
    /// daily-Gem badge, soft glow bands behind the two headlines. Same objects, same ShopVipView wiring - layout and
    /// style only. Idempotent; refuses in Play mode. Run after 59 (menu 55 runs it last).</summary>
    public static class ShopPremiumPanelBuilder
    {
        private const string ScenePath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        private const string GiftPath = "Assets/_Game/Art/Shop/SpecialOffer/2.png";
        private const string KitDir = "Assets/_Game/Art/UI/Kit/";
        private const string PremiumDir = "Assets/_Game/Art/Shop/Prenium/"; // the user's folder name
        public static readonly Vector2 Design = new Vector2(1008f, 1540f);

        private static readonly string[] Moved =
        {
            "Frame", "TitleBanner", "Subtitle", "Avatar", "Status", "Zzz", "Remaining", "GiftButton",
            "AdFree", "BossPath", "DailyReward", "PurchaseNow", "Plan1", "Plan2",
        };

        [MenuItem("AlienDefense/Setup/64. Apply Premium Panel (reference)")]
        private static void Menu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[Premium] exit Play mode first"); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Debug.Log(Apply());
        }

        public static string Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "ABORT: exit Play mode first";
            if (EditorSceneManager.GetActiveScene().path != ScenePath) EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            ShopScreenView view = Object.FindObjectsByType<ShopScreenView>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .OrderByDescending(v => v.CategoryButtons != null ? v.CategoryButtons.Count(x => x != null) : 0).FirstOrDefault();
            if (view == null || view.VipView == null) return "ABORT: Premium panel not found";
            var panel = (RectTransform)view.VipView.transform;
            if (PrefabUtility.IsPartOfPrefabInstance(panel)) PrefabUtility.UnpackPrefabInstance(PrefabUtility.GetOutermostPrefabInstanceRoot(panel), PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

            // ---- body: the designed layout, centred in the panel element
            RectTransform body = panel.Find("Body") as RectTransform;
            if (body == null)
            {
                body = new GameObject("Body", typeof(RectTransform)).GetComponent<RectTransform>();
                body.SetParent(panel, false);
            }

            body.anchorMin = body.anchorMax = body.pivot = new Vector2(0.5f, 0.5f);
            body.anchoredPosition = Vector2.zero;
            body.sizeDelta = Design;
            body.localScale = Vector3.one;
            foreach (string n in Moved)
            {
                Transform t = panel.Find(n) ?? body.Find(n) ?? body.Find("AvatarBadge/" + n) ?? body.Find("AvatarBadge/ActiveLook/" + n);
                if (t != null && t.parent != body) t.SetParent(body, false);
            }

            foreach (string old in new[] { "AvatarBadge", "SubtitleGlow", "PurchaseGlow", "GiftGlow" })
            {
                Transform t = body.Find(old);
                if (t != null)
                {
                    // keep children that belong to the view (avatar etc.) before removing the old decoration
                    foreach (Transform c in t.GetComponentsInChildren<Transform>(true).Where(c => c != t && Moved.Contains(c.name)).ToArray())
                    {
                        c.SetParent(body, false);
                    }

                    Object.DestroyImmediate(t.gameObject);
                }
            }

            Sprite panelSprite = Sprite(body.Find("Frame"));
            Sprite glow = AssetDatabase.LoadAssetAtPath<Sprite>(KitDir + "Kit_Glow.png");

            // ---- frame + title
            Place(body.Find("Frame"), 32f, 76f, 944f, Design.y - 76f);
            Place(body.Find("TitleBanner"), 224f, 18f, 560f, 126f);
            Font(body.Find("TitleBanner/Title"), 72f);

            // ---- status badge on the top-left corner: the user's sleeping "Deactivated" art while Premium is off,
            //      a gold crown badge with "Premium Active" while it runs
            var badge = new GameObject("AvatarBadge", typeof(RectTransform)).GetComponent<RectTransform>();
            badge.SetParent(body, false);
            Place(badge, -18f, 8f, 250f, 250f);
            Image sleeping = Img(badge, "DeactivatedArt", Art(PremiumDir + "3.png", 512), Color.white, false);
            sleeping.preserveAspect = true;
            Stretch(sleeping.rectTransform, 0f);

            var activeLook = new GameObject("ActiveLook", typeof(RectTransform)).GetComponent<RectTransform>();
            activeLook.SetParent(badge, false);
            Stretch(activeLook, 0f);
            Image gold = Img(activeLook, "Gold", panelSprite, new Color(1f, 0.74f, 0.22f), true);
            Stretch(gold.rectTransform, 14f);
            gold.rectTransform.offsetMax = new Vector2(-14f, -52f);
            Image inner = Img(activeLook, "Inner", panelSprite, new Color(0.56f, 0.28f, 0.86f), true);
            Stretch(inner.rectTransform, 30f);
            inner.rectTransform.offsetMax = new Vector2(-30f, -68f);
            Transform avatar = body.Find("Avatar");
            if (avatar != null)
            {
                avatar.SetParent(activeLook, false);
                Stretch((RectTransform)avatar, 36f);
                ((RectTransform)avatar).offsetMax = new Vector2(-36f, -74f);
                if (avatar.GetComponent<Image>() is Image ai)
                {
                    ai.preserveAspect = true;
                    ai.color = Color.white;
                }
            }

            Transform status = body.Find("Status");
            if (status != null)
            {
                status.SetParent(activeLook, false);
                Place(status, 0f, 0f, 250f, 50f);
                Font(status, 36f);
                if (status.GetComponent<TMP_Text>() is TMP_Text st) st.alignment = TextAlignmentOptions.Center;
            }

            Transform zzz = body.Find("Zzz");
            if (zzz != null) Object.DestroyImmediate(zzz.gameObject); // the user art draws its own "Zzz"
            activeLook.gameObject.SetActive(false);
            var vipSo = new SerializedObject(view.VipView);
            vipSo.FindProperty("_sleepMark").objectReferenceValue = sleeping.gameObject;
            vipSo.FindProperty("_activeMark").objectReferenceValue = activeLook.gameObject;

            Place(body.Find("Remaining"), -6f, 262f, 260f, 46f);
            Font(body.Find("Remaining"), 34f);

            // ---- headline with a warm glow band, gift box on the right
            Image subGlow = Img(body, "SubtitleGlow", glow, new Color(1f, 0.8f, 0.45f, 0.32f), false);
            Place(subGlow.transform, 164f, 156f, 680f, 150f);
            Place(body.Find("Subtitle"), 214f, 160f, 580f, 140f);
            Font(body.Find("Subtitle"), 50f);
            Transform subtitle = body.Find("Subtitle");
            if (subtitle != null && subtitle.GetComponent<TMP_Text>() is TMP_Text sub) sub.text = "Premium Slime gives\ndaily rewards"; // the user's mascot art

            Transform gift = body.Find("GiftButton");
            if (gift != null)
            {
                Image giftGlow = Img(body, "GiftGlow", AssetDatabase.LoadAssetAtPath<Sprite>(KitDir + "Kit_GlowGold.png"), new Color(1f, 0.86f, 0.4f, 0.7f), false);
                Place(giftGlow.transform, 770f, 110f, 230f, 230f);
                giftGlow.transform.SetSiblingIndex(gift.GetSiblingIndex());
                Place(gift, 800f, 140f, 170f, 170f);
                if (gift.GetComponent<Image>() is Image gi)
                {
                    Sprite box = ImportGift();
                    if (box != null) gi.sprite = box;
                    gi.preserveAspect = true;
                    gi.color = Color.white;
                }

                Transform giftBadge = gift.Find("Badge");
                if (giftBadge is RectTransform gb)
                {
                    gb.anchorMin = gb.anchorMax = new Vector2(1f, 1f);
                    gb.pivot = new Vector2(0.5f, 0.5f);
                    gb.anchoredPosition = new Vector2(-16f, -18f);
                    gb.sizeDelta = new Vector2(62f, 62f);
                }
            }

            // ---- perk rows
            float[] rowTops = { 330f, 536f, 742f };
            string[] rows = { "AdFree", "BossPath", "DailyReward" };
            for (int i = 0; i < rows.Length; i++)
            {
                Transform row = body.Find(rows[i]);
                Place(row, 100f, rowTops[i], 808f, 178f);
                Place(row?.Find("Icon"), 30f, 18f, 140f, 140f);
                Place(row?.Find("Label"), 200f, 46f, 580f, 86f);
                Font(row?.Find("Label"), 62f);
            }

            SetIcon(body.Find("AdFree/Icon"), Art(PremiumDir + "1.png", 256));
            SetIcon(body.Find("BossPath/Icon"), Art(PremiumDir + "2.png", 256));
            SetIcon(body.Find("DailyReward/Icon"), Art("Assets/_Game/Art/Shop/Crystals/01_small_gem_pack.png", 256));
            Transform daily = body.Find("DailyReward");
            Place(daily?.Find("Icon"), 14f, -14f, 176f, 176f); // the gem pile art has empty margins
            Place(daily?.Find("Count"), 30f, 112f, 144f, 60f);
            Font(daily?.Find("Count"), 48f);

            // ---- "Purchase now and get!" + the two plans
            Image buyGlow = Img(body, "PurchaseGlow", glow, new Color(1f, 0.8f, 0.45f, 0.28f), false);
            Place(buyGlow.transform, 164f, 944f, 680f, 104f);
            Place(body.Find("PurchaseNow"), 104f, 956f, 800f, 80f);
            Font(body.Find("PurchaseNow"), 54f);

            Sprite greenButton = AssetDatabase.LoadAssetAtPath<Sprite>(KitDir + "Kit_Button_Green.png");
            Sprite clock = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Game/Art/UI/ShopV2/Card/T_SO_Clock.png");
            float[] planX = { 100f, 516f };
            for (int i = 0; i < 2; i++)
            {
                Transform plan = body.Find("Plan" + (i + 1));
                Place(plan, planX[i], 1058f, 392f, 420f);
                Transform info = plan?.Find("Info");
                Place(info, 0f, 0f, 392f, 144f);
                Place(info?.Find("GemTile"), 16f, 16f, 112f, 112f);
                Font(info?.Find("GemTile/Gems"), 38f);
                Place(info?.Find("Label"), 142f, 12f, 240f, 120f);
                Font(info?.Find("Label"), 42f);
                Transform buy = plan?.Find("BuyButton");
                Place(buy, 0f, 176f, 392f, 236f);
                if (buy != null && buy.GetComponent<Image>() is Image bi && greenButton != null)
                {
                    bi.sprite = greenButton;
                    bi.type = Image.Type.Sliced;
                    bi.color = Color.white;
                }

                Place(buy?.Find("Label"), 6f, 34f, 380f, 96f);
                Font(buy?.Find("Label"), 70f);
                TimeRow(buy, i, vipSo, clock);
            }

            vipSo.ApplyModifiedPropertiesWithoutUndo();

            // ---- draw order: frame at the back, decorations, then content
            body.Find("Frame")?.SetAsFirstSibling();
            badge.SetAsLastSibling();
            body.Find("TitleBanner")?.SetAsLastSibling();

            // ---- centred in the content area with even margins
            var layout = panel.GetComponent<LayoutElement>();
            if (layout == null) layout = panel.gameObject.AddComponent<LayoutElement>();
            float reserved = 106f;
            if (view.ContentScroll != null && view.ContentScroll.content.GetComponent<VerticalLayoutGroup>() is VerticalLayoutGroup content)
            {
                reserved = content.padding.top + content.padding.bottom;
                // the content pads more at the bottom than at the top: nudge the body so both visible margins match
                body.anchoredPosition = new Vector2(0f, -(content.padding.bottom - content.padding.top) * 0.5f);
            }

            float viewportH = view.ContentScroll != null && view.ContentScroll.viewport != null ? view.ContentScroll.viewport.rect.height : 1968f;
            layout.preferredHeight = layout.minHeight = Mathf.Max(Design.y, viewportH - reserved);
            panel.sizeDelta = new Vector2(Design.x, layout.preferredHeight);
            var fit = panel.GetComponent<ShopFitToViewport>();
            if (fit == null) fit = panel.gameObject.AddComponent<ShopFitToViewport>();
            var so = new SerializedObject(fit);
            so.FindProperty("_viewport").objectReferenceValue = view.ContentScroll != null ? view.ContentScroll.viewport : null;
            so.FindProperty("_body").objectReferenceValue = body;
            so.FindProperty("_designSize").vector2Value = Design;
            so.FindProperty("_reservedHeight").floatValue = reserved;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            return "[Premium] panel re-laid out at " + Design + " (centred, fit to viewport " + viewportH + " - " + reserved
                   + "), tilted status badge, gift box 2.png, glow bands, larger rows and plans";
        }

        // ================================================================== helpers

        /// <summary>"Time:" [clock] "10d 0h" centred under the price (ShopVipView PlanSlot.Time + Duration).</summary>
        private static void TimeRow(Transform buy, int index, SerializedObject vipSo, Sprite clock)
        {
            if (buy == null) return;
            Transform time = buy.Find("Time") ?? buy.Find("TimeRow/Time");
            if (time == null) return;
            Transform old = buy.Find("TimeRow");
            if (old != null)
            {
                time.SetParent(buy, false);
                Object.DestroyImmediate(old.gameObject);
            }

            var row = new GameObject("TimeRow", typeof(RectTransform), typeof(HorizontalLayoutGroup)).GetComponent<RectTransform>();
            row.SetParent(buy, false);
            Place(row, 6f, 136f, 380f, 60f);
            var hl = row.GetComponent<HorizontalLayoutGroup>();
            hl.childAlignment = TextAnchor.MiddleCenter;
            hl.spacing = 8f;
            hl.childControlWidth = hl.childControlHeight = true;
            hl.childForceExpandWidth = hl.childForceExpandHeight = false;

            time.SetParent(row, false);
            Font(time, 44f);
            Fit(time);
            Image icon = Img(row, "Clock", clock, Color.white, false);
            icon.preserveAspect = true;
            var le = icon.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = le.preferredHeight = 42f;
            GameObject durationGo = Object.Instantiate(time.gameObject, row, false);
            durationGo.name = "Duration";
            Fit(durationGo.transform);

            SerializedProperty slot = vipSo.FindProperty("_plans").GetArrayElementAtIndex(index);
            slot.FindPropertyRelative("Time").objectReferenceValue = time.GetComponent<TMP_Text>();
            slot.FindPropertyRelative("Duration").objectReferenceValue = durationGo.GetComponent<TMP_Text>();
        }

        private static void Fit(Transform t)
        {
            if (!(t.GetComponent<TMP_Text>() is TMP_Text text)) return;
            text.enableWordWrapping = false;
            text.alignment = TextAlignmentOptions.Center;
            var fitter = t.GetComponent<ContentSizeFitter>();
            if (fitter != null) Object.DestroyImmediate(fitter); // the row's layout group sizes the children
        }

        private static void SetIcon(Transform t, Sprite sprite)
        {
            if (t == null || sprite == null || !(t.GetComponent<Image>() is Image img)) return;
            img.sprite = sprite;
            img.color = Color.white;
            img.preserveAspect = true;
        }

        /// <summary>The user's art as a sprite; only import settings change (Android ASTC at the given size).</summary>
        private static Sprite Art(string path, int androidMax)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter imp)) return null;
            TextureImporterPlatformSettings android = imp.GetPlatformTextureSettings("Android");
            bool dirty = imp.textureType != TextureImporterType.Sprite || imp.spriteImportMode != SpriteImportMode.Single || imp.mipmapEnabled
                         || !android.overridden || android.maxTextureSize != androidMax || android.format != TextureImporterFormat.ASTC_6x6;
            if (dirty)
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.alphaIsTransparency = true;
                imp.mipmapEnabled = false;
                android.overridden = true;
                android.maxTextureSize = androidMax;
                android.format = TextureImporterFormat.ASTC_6x6;
                imp.SetPlatformTextureSettings(android);
                imp.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Sprite ImportGift()
        {
            if (AssetImporter.GetAtPath(GiftPath) is TextureImporter imp && imp.textureType != TextureImporterType.Sprite)
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(GiftPath);
        }

        private static Sprite Sprite(Transform t) => t != null && t.GetComponent<Image>() is Image i ? i.sprite : null;

        /// <summary>Top-left placement in body pixels (y grows downwards).</summary>
        private static void Place(Transform t, float x, float y, float w, float h)
        {
            if (!(t is RectTransform rt)) return;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            rt.localEulerAngles = Vector3.zero;
        }

        private static void Stretch(RectTransform rt, float inset)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
            rt.localEulerAngles = Vector3.zero;
        }

        private static void Font(Transform t, float size)
        {
            if (t == null || !(t.GetComponent<TMP_Text>() is TMP_Text text)) return;
            text.enableAutoSizing = false;
            text.fontSize = size;
        }

        private static Image Img(RectTransform parent, string name, Sprite sprite, Color color, bool sliced)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.type = sliced && sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            img.raycastTarget = false;
            return img;
        }
    }
}
