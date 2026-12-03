using System.Collections.Generic;
using AlienDefense.Meta;
using AlienDefense.Shop;
using AlienDefense.UI.Shop;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.EditorTools.Shop
{
    /// <summary>AlienDefense/Setup/61. Apply Campaign Packs + Items (user art). User decisions 2026-11-30:
    /// - Campaign Gift Packs 1-7 follow the reference picture: rewards (Gems / coins / silver key / gold key /
    ///   wrench as pictured; prices stay on the game's ladder), the alien-with-gems art from
    ///   Assets/_Game/Art/Shop/CampaignPackage (13..17), item icons 18..22 on purple / blue / green tiles with the
    ///   amount under each tile, coloured gradient cards. No % ribbon / crossed-out price (catalog policy);
    /// - new inventory items: Tower Wrench (tower_wrench), Blue Mushroom (blue_mushroom), Speed-Up 5m / 1m
    ///   (speedup_5m / speedup_1m) - kept in the inventory, their uses arrive later (the descriptions say so);
    /// - the key items take the user's key icons (20 silver = Equipment Chest Key, 21 gold = Artifact Epic Key).
    /// Only import settings of the user's art are touched. Idempotent; refuses in Play mode. Run after 60.</summary>
    public static class ShopCampaignPackBuilder
    {
        private const string DataDir = "Assets/_Game/Data/Shop";
        private const string ItemDir = "Assets/_Game/Data/Meta/Items";
        private const string ItemCatalogPath = "Assets/_Game/Data/Meta/MetaItemCatalog.asset";
        private const string PrefabPath = "Assets/_Game/Prefabs/UI/Shop/ShopCampaignPackCard.prefab";
        private const string Art = "Assets/_Game/Art/Shop/CampaignPackage/";
        private const string CqArt = "Assets/_Game/Art/Shop/ConstructionQueue/";
        private const string Shade = "Assets/_Game/Art/UI/ShopV2/Card/T_Card_TopShade.png";

        private static readonly Color Purple = new Color(0.62f, 0.32f, 0.92f, 1f);
        private static readonly Color Blue = new Color(0.16f, 0.55f, 0.93f, 1f);

        [MenuItem("AlienDefense/Setup/61. Apply Campaign Packs + Items (user art)")]
        private static void Menu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[ShopCampaign] exit Play mode first"); return; }
            Debug.Log(Apply());
        }

        public static string Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "ABORT: exit Play mode first";
            var report = new List<string> { "[ShopCampaign]" };
            Sprite gem = Icon(Art + "18_item_gem.png"), coins = Icon(Art + "19_item_coins.png");
            Sprite silver = Icon(Art + "20_item_silver_key.png"), gold = Icon(Art + "21_item_gold_key.png"), wrench = Icon(Art + "22_item_wrench.png");
            Sprite mushroom = Icon(CqArt + "11.png"), speed = Icon(CqArt + "12.png");
            if (gem == null || silver == null || wrench == null) return "ABORT: user art missing in " + Art;

            // ---- items
            var catalog = AssetDatabase.LoadAssetAtPath<ShopCatalog>(DataDir + "/ShopCatalog.asset");
            var cso = new SerializedObject(catalog);
            report.Add("  " + Item(cso, "tower_wrench", "Tower Wrench", "Tower upgrade part. Tower upgrades with wrenches arrive in a future update - wrenches are kept until then.", wrench, 3, new Color(0.62f, 0.32f, 0.92f)));
            report.Add("  " + Item(cso, "blue_mushroom", "Blue Mushroom", "Rare Base building material. Base buildings that use it arrive in a future update - mushrooms are kept until then.", mushroom, 2, new Color(0.25f, 0.6f, 1f)));
            report.Add("  " + Item(cso, "speedup_5m", "Speed-Up 5m", "Cuts 5 minutes off a Base construction. Construction speed-ups arrive in a future update - kept until then.", speed, 1, new Color(1f, 0.75f, 0.15f)));
            report.Add("  " + Item(cso, "speedup_1m", "Speed-Up 1m", "Cuts 1 minute off a Base construction. Construction speed-ups arrive in a future update - kept until then.", speed, 0, new Color(1f, 0.75f, 0.15f)));
            report.Add("  " + Item(cso, ShopPacksBuilder.KeyEquipment, "Equipment Chest Key", null, silver, -1, default));
            report.Add("  " + Item(cso, ShopPacksBuilder.KeyArtifact, "Artifact Epic Key", null, gold, -1, default));
            cso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(catalog);

            // ---- the seven campaign packs (prices unchanged)
            (ShopRewardType, string, int, Sprite, Color) G(int n) => (ShopRewardType.Gems, "", n, gem, Blue);
            (ShopRewardType, string, int, Sprite, Color) C(int n) => (ShopRewardType.Coins, "", n, coins, default);
            (ShopRewardType, string, int, Sprite, Color) S(int n) => (ShopRewardType.Item, ShopPacksBuilder.KeyEquipment, n, silver, Blue);
            (ShopRewardType, string, int, Sprite, Color) K(int n) => (ShopRewardType.Item, ShopPacksBuilder.KeyArtifact, n, gold, Purple);
            (ShopRewardType, string, int, Sprite, Color) W(int n) => (ShopRewardType.Item, "tower_wrench", n, wrench, Purple);
            int packs = 0;
            packs += Pack("CampaignPack01", "15_pack_key_crate", "F08A2C", "B5520F", G(200), C(50000), S(10));
            packs += Pack("CampaignPack02", "14_pack_coins_gems", "2E86F0", "1A4FA0", G(300), C(75000), K(5));
            packs += Pack("CampaignPack03", "13_pack_tech_gems", "3FAE3A", "1F6E1E", G(500), C(90000), K(8));
            packs += Pack("CampaignPack04", "16_pack_upgrade_tools", "8A55E8", "4B2A9C", G(1200), C(150000), W(10));
            packs += Pack("CampaignPack05", "17_pack_blueprint_radar", "F5A623", "B56A0F", G(1200), C(150000), K(10));
            packs += Pack("CampaignPack06", "14_pack_coins_gems", "1FC7B4", "0B6F78", G(1200), C(150000), K(10));
            packs += Pack("CampaignPack07", "15_pack_key_crate", "2E7BFF", "123F9C", G(1200), C(150000), S(15), K(15));
            report.Add("  " + packs + " campaign packs: reference rewards + alien art (prices unchanged)");

            report.Add("  " + RestyleCard());
            AssetDatabase.SaveAssets();
            return string.Join("\n", report);
        }

        // ================================================================== data

        private static string Item(SerializedObject shopCatalog, string id, string name, string description, Sprite icon, int rarity, Color header)
        {
            string path = ItemDir + "/MetaItem_" + id + ".asset";
            var def = AssetDatabase.LoadAssetAtPath<MetaItemDefinition>(path);
            bool isNew = def == null;
            if (isNew)
            {
                if (description == null) return "item " + id + " missing (run menu 60 first)";
                def = ScriptableObject.CreateInstance<MetaItemDefinition>();
                AssetDatabase.CreateAsset(def, path);
            }

            var so = new SerializedObject(def);
            so.FindProperty("_id").stringValue = id;
            so.FindProperty("_displayName").stringValue = name;
            if (description != null) so.FindProperty("_description").stringValue = description;
            so.FindProperty("_icon").objectReferenceValue = icon;
            if (rarity >= 0) so.FindProperty("_rarity").intValue = rarity;
            so.FindProperty("_kind").intValue = (int)MetaItemKind.Material;
            if (header.a > 0f) so.FindProperty("_headerColor").colorValue = header;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(def);

            var items = AssetDatabase.LoadAssetAtPath<MetaItemCatalog>(ItemCatalogPath);
            var iso = new SerializedObject(items);
            SerializedProperty list = iso.FindProperty("_items");
            bool listed = false;
            for (int i = 0; i < list.arraySize; i++) listed |= list.GetArrayElementAtIndex(i).objectReferenceValue == def;
            if (!listed)
            {
                list.InsertArrayElementAtIndex(list.arraySize);
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = def;
                iso.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(items);
            }

            // shop catalog icon + name for reward tiles / popup
            SerializedProperty icons = shopCatalog.FindProperty("_itemIcons");
            SerializedProperty entry = null;
            for (int i = 0; i < icons.arraySize && entry == null; i++)
            {
                if (icons.GetArrayElementAtIndex(i).FindPropertyRelative("ItemId").stringValue == id) entry = icons.GetArrayElementAtIndex(i);
            }

            if (entry == null)
            {
                icons.InsertArrayElementAtIndex(icons.arraySize);
                entry = icons.GetArrayElementAtIndex(icons.arraySize - 1);
                entry.FindPropertyRelative("ItemId").stringValue = id;
            }

            entry.FindPropertyRelative("Icon").objectReferenceValue = icon;
            entry.FindPropertyRelative("Name").stringValue = name;
            return "item " + id + (isNew ? " created" : " updated") + " (icon " + AssetDatabase.GetAssetPath(icon) + ")";
        }

        private static int Pack(string asset, string art, string theme, string dark, params (ShopRewardType type, string id, int amount, Sprite icon, Color tint)[] rewards)
        {
            var item = AssetDatabase.LoadAssetAtPath<ShopItemData>(DataDir + "/" + asset + ".asset");
            if (item == null) return 0;
            var so = new SerializedObject(item);
            so.FindProperty("_art").objectReferenceValue = Icon(Art + art + ".png", 512);
            so.FindProperty("_secondaryArt").objectReferenceValue = null;
            so.FindProperty("_theme").colorValue = Hex(theme);
            so.FindProperty("_themeDark").colorValue = Hex(dark);
            SerializedProperty array = so.FindProperty("_rewards");
            array.arraySize = rewards.Length;
            for (int i = 0; i < rewards.Length; i++)
            {
                SerializedProperty e = array.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("Type").intValue = (int)rewards[i].type;
                e.FindPropertyRelative("ItemId").stringValue = rewards[i].id;
                e.FindPropertyRelative("Amount").intValue = rewards[i].amount;
                e.FindPropertyRelative("Icon").objectReferenceValue = rewards[i].icon;
                e.FindPropertyRelative("Tag").stringValue = string.Empty;
                e.FindPropertyRelative("Label").stringValue = string.Empty;
                e.FindPropertyRelative("Tint").colorValue = rewards[i].tint;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(item);
            return 1;
        }

        // ================================================================== card prefab

        /// <summary>Reference layout: title, "One-time only", reward tiles with the amount under each, price bar,
        /// the alien with gems standing in the bottom-right corner, a soft top-to-bottom sheen.</summary>
        private static string RestyleCard()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                const float h = 470f;
                var rt = (RectTransform)root.transform;
                rt.sizeDelta = new Vector2(1008f, h);
                if (root.GetComponent<LayoutElement>() is LayoutElement le)
                {
                    le.preferredHeight = h;
                    le.minHeight = h;
                }

                Transform bg = root.transform.Find("Background");
                Transform oldSheen = root.transform.Find("Sheen");
                if (oldSheen != null) Object.DestroyImmediate(oldSheen.gameObject);
                Sprite shade = AssetDatabase.LoadAssetAtPath<Sprite>(Shade);
                if (bg != null && shade != null)
                {
                    var sheen = new GameObject("Sheen", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    var sRt = (RectTransform)sheen.transform;
                    sRt.SetParent(root.transform, false);
                    sRt.SetSiblingIndex(bg.GetSiblingIndex() + 1);
                    sRt.anchorMin = new Vector2(0f, 0.35f);
                    sRt.anchorMax = new Vector2(1f, 1f);
                    sRt.offsetMin = new Vector2(14f, 0f);
                    sRt.offsetMax = new Vector2(-14f, -14f);
                    var img = sheen.GetComponent<Image>();
                    img.sprite = shade;
                    img.color = new Color(1f, 1f, 1f, 0.22f);
                    img.raycastTarget = false;
                }

                Place(root.transform.Find("Title"), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(64f, -26f), new Vector2(600f, 72f));
                Place(root.transform.Find("Subtitle"), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(64f, -96f), new Vector2(560f, 48f));
                if (root.transform.Find("Subtitle")?.GetComponent<TMP_Text>() is TMP_Text sub) sub.alignment = TextAlignmentOptions.Center;
                if (root.transform.Find("Title")?.GetComponent<TMP_Text>() is TMP_Text title) title.alignment = TextAlignmentOptions.Center;

                // character standing in the corner
                Transform character = root.transform.Find("Character");
                Place(character, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-14f, 14f), new Vector2(390f, 343f));
                if (character != null && character.GetComponent<Image>() is Image ch) ch.preserveAspect = true;
                Transform crystals = root.transform.Find("Crystals");
                if (crystals != null) crystals.gameObject.SetActive(false);
                var so = new SerializedObject(root.GetComponent<ShopPackCardView>());
                so.FindProperty("_secondaryArt").objectReferenceValue = null;
                so.ApplyModifiedPropertiesWithoutUndo();

                // reward tiles: 110 px tile, the amount under it
                Transform rewards = root.transform.Find("Rewards");
                Place(rewards, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(64f, -150f), new Vector2(560f, 170f));
                if (rewards != null && rewards.GetComponent<HorizontalLayoutGroup>() is HorizontalLayoutGroup hl)
                {
                    hl.spacing = 18f;
                    hl.childAlignment = TextAnchor.UpperCenter;
                }

                ShopRewardIconView template = rewards != null ? rewards.GetComponentInChildren<ShopRewardIconView>(true) : null;
                if (template != null)
                {
                    var tRt = (RectTransform)template.transform;
                    tRt.sizeDelta = new Vector2(112f, 166f);
                    if (template.GetComponent<LayoutElement>() is LayoutElement tle)
                    {
                        tle.preferredWidth = tle.minWidth = 112f;
                        tle.preferredHeight = tle.minHeight = 166f;
                    }

                    Transform tile = template.transform.Find("Tile");
                    Place(tile, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(112f, 112f));
                    Transform amount = tile != null ? tile.Find("Amount") : template.transform.Find("Amount");
                    if (amount != null)
                    {
                        // nested prefab: it stays a child of the tile, but sits just under the tile's bottom edge
                        Place(amount, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, -2f), new Vector2(150f, 52f));
                        if (amount.GetComponent<TMP_Text>() is TMP_Text a)
                        {
                            a.alignment = TextAlignmentOptions.Center;
                            a.enableAutoSizing = false;
                            a.fontSize = 42f;
                        }
                    }
                }

                // price bar under the tiles, crossed price (hidden by policy) just above it
                Place(root.transform.Find("OriginalPrice"), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(64f, -322f), new Vector2(560f, 40f));
                Place(root.transform.Find("PriceBar"), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(50f, -366f), new Vector2(590f, 80f));
                // locked campaigns: darker veil so the lock line never fights with the reward amounts
                Transform lockOverlay = root.transform.Find("LockOverlay");
                if (lockOverlay != null)
                {
                    if (lockOverlay.GetComponent<Image>() is Image veil) veil.color = new Color(0.04f, 0.05f, 0.14f, 0.84f);
                    // lock badge in the free top-right corner (above the alien), never over a reward tile
                    Place(lockOverlay.Find("Lock"), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-34f, -22f), new Vector2(96f, 96f));
                    // the "Coming with Campaign N" line moves onto the price bar (ShopPackCardView does that
                    // when _lockText is empty), so it never sits on top of the reward amounts
                    Transform lockLine = lockOverlay.Find("Text");
                    if (lockLine != null) lockLine.gameObject.SetActive(false);
                    so.Update();
                    so.FindProperty("_lockText").objectReferenceValue = null;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }

                // the price bar stays above the veil so the unlock hint reads clearly
                foreach (string top in new[] { "Character", "Rewards", "ShopDiscountRibbon", "LockOverlay", "PriceBar" })
                {
                    Transform t = root.transform.Find(top);
                    if (t != null) t.SetAsLastSibling();
                }

                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            return "campaign card: 470 tall, sheen, 112 px tiles with the amount below, alien in the corner";
        }

        // ================================================================== helpers

        private static Sprite Icon(string path, int androidMax = 128)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) return null;
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.maxTextureSize = 512;
            TextureImporterPlatformSettings android = imp.GetPlatformTextureSettings("Android");
            if (!android.overridden || android.maxTextureSize > androidMax) android.maxTextureSize = androidMax;
            android.overridden = true;
            android.format = TextureImporterFormat.ASTC_6x6;
            imp.SetPlatformTextureSettings(android);
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Color Hex(string h) => ColorUtility.TryParseHtmlString("#" + h, out Color c) ? c : Color.white;

        private static void Place(Transform t, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            if (!(t is RectTransform rt)) return;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }
    }
}
