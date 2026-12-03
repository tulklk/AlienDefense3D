using System.IO;
using AlienDefense.Shop;
using AlienDefense.UI.Shop;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.EditorTools.Shop
{
    /// <summary>AlienDefense/Setup/58. Apply Construction Queue Shop Card (user art). Restyles the Shop's large feature
    /// card (ShopLargePackCard - only the Construction Queue pack uses it) after the user's reference: the user's
    /// illustration (Assets/_Game/Art/Shop/ConstructionQueue/1.png) fills the upper part of the card behind the title
    /// and description (rounded to the card, a soft dark band at the top for readable text, a fade into the card at
    /// the bottom), the gold value strip overlaps the art's lower edge with the crystal-safe icon next to the gem
    /// amount, then the rewards, "Purchase Limit" and the green price button. The value ribbon stays hidden while
    /// ShopCatalog.ShowValueClaims is off (no unapproved % claims). Only the art's import settings are touched.
    /// Idempotent; menu 55 calls it at its end so its procedural hero never replaces the user's art.</summary>
    public static class ShopConstructionCardBuilder
    {
        public const string ArtPath = "Assets/_Game/Art/Shop/ConstructionQueue/1.png";
        public const string PrefabPath = "Assets/_Game/Prefabs/UI/Shop/ShopLargePackCard.prefab";
        public const string ItemPath = "Assets/_Game/Data/Shop/ConstructionQueue.asset";
        private const string CardArtDir = "Assets/_Game/Art/UI/ShopV2/Card";
        private const string SafeIconPath = "Assets/_Game/Art/Shop/Crystals/05_gem_vault.png"; // the user's gem vault
        private const string CqDir = "Assets/_Game/Art/Shop/ConstructionQueue/";

        // card 1008 x 1880 (reaches down to the category bar like the reference): the art covers the top 1420,
        // the value strip (y 1180..1540) overlaps its bottom edge, then the limit line and the price button
        private const float CardHeight = 1900f;
        private const float Inset = 14f;
        private const float ArtBottom = 1420f; // from the card top
        private const float ArtWidth = 980f;
        private const float ArtTopCrop = 40f; // pixels (card units) of the image hidden above the card
        private const float StripTop = 1120f;
        private const float StripHeight = 492f; // gem line + two rows of five reward tiles
        private const float LimitTop = 1636f;
        private const float BuyTop = 1700f;

        [MenuItem("AlienDefense/Setup/58. Apply Construction Queue Shop Card (user art)")]
        private static void Menu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[ShopCQ] exit Play mode first"); return; }
            Debug.Log(Apply());
        }

        public static string Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "ABORT: exit Play mode first";
            Sprite art = ImportArt();
            if (art == null) return "ABORT: missing " + ArtPath;
            Directory.CreateDirectory(CardArtDir);
            Sprite topShade = Gradient("T_Card_TopShade", true);
            Sprite bottomFade = Gradient("T_Card_BottomFade", false);
            Sprite safe = ImportIcon(SafeIconPath);
            Sprite queueIcon = ImportIcon(CqDir + "9.png"), woodIcon = ImportIcon(CqDir + "10.png");
            Sprite mushroomIcon = ImportIcon(CqDir + "11.png"), speedIcon = ImportIcon(CqDir + "12.png");
            var gray = new Color(0.55f, 0.6f, 0.68f, 1f);

            // data: the pack shows the user's illustration
            var item = AssetDatabase.LoadAssetAtPath<ShopItemData>(ItemPath);
            if (item == null) return "ABORT: missing " + ItemPath;
            var itemSo = new SerializedObject(item);
            itemSo.FindProperty("_art").objectReferenceValue = art;
            itemSo.FindProperty("_secondaryArt").objectReferenceValue = null;
            // the reference pack's rewards (speed-ups, mushrooms) PLUS more (user requests 2026-11-30), same 99,000 VND
            WriteRewards(itemSo.FindProperty("_rewards"), new[]
            {
                (ShopRewardType.Gems, "", 250, "", (Sprite)null, default(Color)),
                (ShopRewardType.ConstructionQueue, "", 1, "Forever", queueIcon, default(Color)),
                (ShopRewardType.Item, "speedup_5m", 25, "5m", speedIcon, default(Color)),
                (ShopRewardType.Item, "speedup_1m", 55, "1m", speedIcon, gray),
                (ShopRewardType.Item, "wood", 5000, "", woodIcon, default(Color)),
                (ShopRewardType.Item, "blue_mushroom", 500, "", mushroomIcon, default(Color)),
                (ShopRewardType.Coins, "", 25000, "", (Sprite)null, default(Color)),
                (ShopRewardType.Item, "volt_drip", 500, "", (Sprite)null, default(Color)),
                (ShopRewardType.Item, "microcircuit", 20, "", (Sprite)null, default(Color)),
                (ShopRewardType.Item, "rare_atom", 5, "", (Sprite)null, default(Color)),
                (ShopRewardType.Item, "key_equipment", 3, "", (Sprite)null, default(Color)),
            });
            itemSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(item);

            GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var card = root.GetComponent<ShopPackCardView>();
                if (card == null) return "ABORT: ShopPackCardView missing on " + PrefabPath;
                Transform frame = root.transform.Find("Frame");
                Image frameImage = frame != null ? frame.GetComponent<Image>() : null;

                Transform old = root.transform.Find("Backdrop");
                if (old != null) Object.DestroyImmediate(old.gameObject);

                // rounded window onto the art (same sliced panel sprite as the card frame, used as a stencil mask)
                var backdrop = new GameObject("Backdrop", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Mask));
                var bRt = (RectTransform)backdrop.transform;
                bRt.SetParent(root.transform, false);
                bRt.SetSiblingIndex(frame != null ? frame.GetSiblingIndex() + 1 : 0);
                bRt.anchorMin = new Vector2(0f, 1f);
                bRt.anchorMax = new Vector2(1f, 1f);
                bRt.pivot = new Vector2(0.5f, 1f);
                bRt.offsetMin = new Vector2(Inset, -ArtBottom);
                bRt.offsetMax = new Vector2(-Inset, -Inset);
                var maskImage = backdrop.GetComponent<Image>();
                maskImage.sprite = frameImage != null ? frameImage.sprite : null;
                maskImage.type = Image.Type.Sliced;
                maskImage.raycastTarget = false;
                backdrop.GetComponent<Mask>().showMaskGraphic = false;

                Image artImage = Child(bRt, "BackdropArt", art);
                var aRt = artImage.rectTransform;
                aRt.anchorMin = aRt.anchorMax = new Vector2(0.5f, 1f);
                aRt.pivot = new Vector2(0.5f, 1f);
                aRt.anchoredPosition = new Vector2(0f, ArtTopCrop);
                aRt.sizeDelta = new Vector2(ArtWidth, ArtWidth * 1.5f); // the illustration is 2:3
                artImage.preserveAspect = false;

                Image shade = Child(bRt, "TopShade", topShade);
                Band(shade.rectTransform, true, 330f);
                shade.color = new Color(0.05f, 0.08f, 0.22f, 0.62f);

                Image fade = Child(bRt, "BottomFade", bottomFade);
                Band(fade.rectTransform, false, 220f);
                fade.color = frameImage != null ? new Color(0.72f, 0.86f, 0.97f, 1f) : Color.white;

                // the old framed art box gives way to the full-bleed illustration
                Transform artFrame = root.transform.Find("ArtFrame");
                if (artFrame != null) artFrame.gameObject.SetActive(false);
                var so = new SerializedObject(card);
                so.FindProperty("_art").objectReferenceValue = artImage;
                so.ApplyModifiedPropertiesWithoutUndo();

                // text over the art
                StyleText(root.transform.Find("Title"), 62f);
                StyleText(root.transform.Find("Description"), 34f);

                // value strip overlapping the art's lower edge; crystal safe next to the gem amount
                Transform strip = root.transform.Find("ValueStrip");
                if (strip != null)
                {
                    strip.SetAsLastSibling(); // above the art
                    if (strip.GetComponent<Image>() is Image stripImage)
                    {
                        Color c = stripImage.color;
                        c.a = 0.94f;
                        stripImage.color = c;
                    }

                    if (strip.Find("ValueArt")?.GetComponent<Image>() is Image valueArt && safe != null)
                    {
                        valueArt.sprite = safe;
                        valueArt.preserveAspect = true;
                    }
                }

                foreach (string top in new[] { "Limit", "BuyButton" })
                {
                    Transform t = root.transform.Find(top);
                    if (t != null) t.SetAsLastSibling();
                }

                // taller card: everything below the art moves down with it
                var rootRt = (RectTransform)root.transform;
                rootRt.sizeDelta = new Vector2(rootRt.sizeDelta.x, CardHeight);
                if (root.GetComponent<LayoutElement>() is LayoutElement le)
                {
                    le.preferredHeight = CardHeight;
                    le.minHeight = CardHeight;
                }

                SetTop(strip, StripTop);
                SetTop(root.transform.Find("Limit"), LimitTop);
                SetTop(root.transform.Find("BuyButton"), BuyTop);

                // ten reward tiles: two centred rows of five in the gold strip
                if (strip is RectTransform stripRt) stripRt.sizeDelta = new Vector2(stripRt.sizeDelta.x, StripHeight);
                if (strip != null && strip.Find("Rewards") is RectTransform rewards)
                {
                    rewards.localScale = Vector3.one;
                    rewards.sizeDelta = new Vector2(904f, 280f);
                    rewards.anchoredPosition = new Vector2(0f, -196f);
                    if (rewards.GetComponent<HorizontalLayoutGroup>() is HorizontalLayoutGroup hl) Object.DestroyImmediate(hl);
                    GridLayoutGroup grid = rewards.GetComponent<GridLayoutGroup>() ?? rewards.gameObject.AddComponent<GridLayoutGroup>();
                    grid.cellSize = new Vector2(150f, 130f);
                    grid.spacing = new Vector2(14f, 16f);
                    grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                    grid.constraintCount = 5;
                    grid.childAlignment = TextAnchor.UpperCenter;
                }

                AddFlair(root.transform, strip);

                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
            return "[ShopCQ] Construction Queue card: user art full-bleed (" + ArtPath + "), top shade + bottom fade, crystal-safe value icon; prefab " + PrefabPath + ", item art set";
        }

        private static Image Child(RectTransform parent, string name, Sprite sprite)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.raycastTarget = false;
            return img;
        }

        private static Sprite ImportIcon(string path)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) return null;
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.maxTextureSize = 512;
            TextureImporterPlatformSettings android = imp.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = 256;
            android.format = TextureImporterFormat.ASTC_6x6;
            imp.SetPlatformTextureSettings(android);
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static void WriteRewards(SerializedProperty array, (ShopRewardType type, string id, int amount, string tag, Sprite icon, Color tint)[] rewards)
        {
            array.arraySize = rewards.Length;
            for (int i = 0; i < rewards.Length; i++)
            {
                SerializedProperty e = array.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("Type").intValue = (int)rewards[i].type;
                e.FindPropertyRelative("ItemId").stringValue = rewards[i].id;
                e.FindPropertyRelative("Amount").intValue = rewards[i].amount;
                e.FindPropertyRelative("Icon").objectReferenceValue = rewards[i].icon;
                e.FindPropertyRelative("Tag").stringValue = rewards[i].tag;
                e.FindPropertyRelative("Label").stringValue = string.Empty;
                e.FindPropertyRelative("Tint").colorValue = rewards[i].tint;
            }
        }

        /// <summary>Premium touches: a soft gold glow pulsing behind the buy button and three twinkling sparkles
        /// around the crystal safe. Decoration only (no raycasts).</summary>
        private static void AddFlair(Transform card, Transform strip)
        {
            foreach (string old in new[] { "BuyGlow", "Sparkles" })
            {
                Transform t = card.Find(old) ?? (strip != null ? strip.Find(old) : null);
                if (t != null) Object.DestroyImmediate(t.gameObject);
            }

            Sprite glowSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Game/Art/UI/Kit/Kit_GlowGold.png");
            Sprite sparkle = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Game/Art/UI/Kit/Kit_Sparkle.png");
            Transform buy = card.Find("BuyButton");
            if (buy != null && glowSprite != null)
            {
                var glow = new GameObject("BuyGlow", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(AlienDefense.UI.Kit.UiPulse));
                var g = (RectTransform)glow.transform;
                g.SetParent(card, false);
                g.SetSiblingIndex(buy.GetSiblingIndex()); // right under the button
                var b = (RectTransform)buy;
                g.anchorMin = g.anchorMax = b.anchorMin;
                g.pivot = b.pivot;
                g.anchoredPosition = b.anchoredPosition;
                g.sizeDelta = b.sizeDelta + new Vector2(150f, 110f);
                var img = glow.GetComponent<Image>();
                img.sprite = glowSprite;
                img.color = new Color(1f, 0.9f, 0.45f, 0.75f);
                img.raycastTarget = false;
                glow.GetComponent<AlienDefense.UI.Kit.UiPulse>().Configure(img, 0.07f, 1.3f);
            }

            if (strip != null && sparkle != null)
            {
                var root = new GameObject("Sparkles", typeof(RectTransform));
                var r = (RectTransform)root.transform;
                r.SetParent(strip, false);
                r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
                r.pivot = new Vector2(0f, 1f);
                r.anchoredPosition = Vector2.zero;
                r.sizeDelta = new Vector2(280f, 220f);
                (Vector2 pos, float size, float period)[] spots = { (new Vector2(40f, -30f), 46f, 1.1f), (new Vector2(210f, -24f), 34f, 1.5f), (new Vector2(230f, -150f), 40f, 1.3f) };
                foreach (var s in spots)
                {
                    var go = new GameObject("Sparkle", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(AlienDefense.UI.Kit.UiPulse));
                    var rt = (RectTransform)go.transform;
                    rt.SetParent(r, false);
                    rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
                    rt.anchoredPosition = s.pos;
                    rt.sizeDelta = new Vector2(s.size, s.size);
                    var img = go.GetComponent<Image>();
                    img.sprite = sparkle;
                    img.color = new Color(1f, 1f, 1f, 0.9f);
                    img.raycastTarget = false;
                    go.GetComponent<AlienDefense.UI.Kit.UiPulse>().Configure(img, 0.25f, s.period);
                }
            }
        }

        /// <summary>Top-anchored element: its top edge goes <paramref name="fromTop"/> below the card's top.</summary>
        private static void SetTop(Transform t, float fromTop)
        {
            if (!(t is RectTransform rt)) return;
            float pivotOffset = (1f - rt.pivot.y) * rt.sizeDelta.y; // anchoredPosition is the pivot, not the top edge
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, -fromTop - pivotOffset);
        }

        private static void Band(RectTransform rt, bool top, float height)
        {
            rt.anchorMin = new Vector2(0f, top ? 1f : 0f);
            rt.anchorMax = new Vector2(1f, top ? 1f : 0f);
            rt.pivot = new Vector2(0.5f, top ? 1f : 0f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(0f, height);
        }

        private static void StyleText(Transform t, float size)
        {
            if (t == null || !(t.GetComponent<TMP_Text>() is TMP_Text text)) return;
            text.color = Color.white;
            text.fontSize = size;
            text.raycastTarget = false;
            t.SetAsLastSibling(); // over the art and its shade
        }

        private static Sprite ImportArt()
        {
            var imp = AssetImporter.GetAtPath(ArtPath) as TextureImporter;
            if (imp == null) return null;
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.mipmapEnabled = false;
            imp.maxTextureSize = 2048; // keeps the full 1024 x 1536 in the Editor
            TextureImporterPlatformSettings android = imp.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = 1024; // the card shows it ~980 px wide on a 1080 screen
            android.format = TextureImporterFormat.ASTC_6x6;
            imp.SetPlatformTextureSettings(android);
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(ArtPath);
        }

        /// <summary>White vertical alpha ramp (tinted by the Image colour): top = opaque at the top edge, else at the
        /// bottom edge.</summary>
        private static Sprite Gradient(string name, bool top)
        {
            const int w = 8, h = 256;
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h; // 0 bottom .. 1 top
                float a = top ? Mathf.SmoothStep(0f, 1f, v) : Mathf.SmoothStep(0f, 1f, 1f - v);
                for (int x = 0; x < w; x++) px[x + y * w] = new Color(1f, 1f, 1f, a);
            }

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            tex.Apply();
            string path = CardArtDir + "/" + name + ".png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
