using System.Collections.Generic;
using System.IO;
using System.Linq;
using AlienDefense.Meta;
using AlienDefense.Shop;
using AlienDefense.UI.Shop;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.EditorTools.Shop
{
    /// <summary>AlienDefense/Setup/60. Add Shop Packs (reference set). Adds the packs from the user's reference
    /// pictures (user decisions 2026-11-29: prices on the game's existing ladder, privilege cards give REAL rewards,
    /// new key items):
    /// - items: Equipment Chest Key, Artifact Epic Key (inventory materials; no chest opens them yet - the item text
    ///   says so);
    /// - Campaign 5 / 6 / 7 Gift Packs (6 and 7 stay locked until those campaigns exist);
    /// - Equipment Chest Keys Pack, Artifact Epic Keys Pack (Resource Packs, user chest art 06 / 07);
    /// - Object Rush / Patrol / Animals Monthly Cards and the Base Development Weekly Card: 500 Gems + a daily claim
    ///   of real resources while the card runs (user art WeeklyMonthly/2..5);
    /// - Special Offers "Base Special Pack": three tiers + an "all three" bundle that really costs less than the
    ///   three tiers together (no % claim).
    /// Builds the Special Offers tier / bundle card prefabs and the privilege card's daily-claim block, wires them to
    /// the Shop view. Existing products, prices and rewards are never changed. Idempotent; refuses in Play mode.
    /// Run after 59 (menu 55 runs it at its end).</summary>
    public static class ShopPacksBuilder
    {
        private const string ScenePath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        private const string DataDir = "Assets/_Game/Data/Shop";
        private const string ItemDir = "Assets/_Game/Data/Meta/Items";
        private const string ItemCatalogPath = "Assets/_Game/Data/Meta/MetaItemCatalog.asset";
        private const string IconDir = "Assets/_Game/Art/UI/ShopV2/Icons";
        private const string PrefabDir = "Assets/_Game/Prefabs/UI/Shop";
        private const string ArtRoot = "Assets/_Game/Art/Shop";

        public const string KeyEquipment = "key_equipment";
        public const string KeyArtifact = "key_artifact_epic";

        // ================================================================== product table

        private sealed class Pack
        {
            public string Asset, Id, Name, Template, Art, Unlock, Locked, Subtitle = "", Benefits = "";
            public ShopCategory Category;
            public ShopCardLayout Layout;
            public int Price, Limit;
            public bool OneTime, Limited, TowerChoice;
            public Color Theme, ThemeDark;
            public ShopRewardData[] Rewards = new ShopRewardData[0];
            public ShopRewardData[] Daily = new ShopRewardData[0];
        }

        private static ShopRewardData G(int n) => new ShopRewardData { Type = ShopRewardType.Gems, Amount = n };
        private static ShopRewardData C(int n) => new ShopRewardData { Type = ShopRewardType.Coins, Amount = n };
        private static ShopRewardData I(string id, int n) => new ShopRewardData { Type = ShopRewardType.Item, ItemId = id, Amount = n };
        private static ShopRewardData P(int days) => new ShopRewardData { Type = ShopRewardType.PrivilegeDays, Amount = days };
        private static Color Hex(string h) => ColorUtility.TryParseHtmlString("#" + h, out Color c) ? c : Color.white;

        public static readonly string[] NewProductAssets =
        {
            "CampaignPack05", "CampaignPack06", "CampaignPack07", "EquipmentKeysPack", "ArtifactKeysPack",
            "ObjectRushMonthly", "PatrolMonthly", "AnimalsMonthly", "BaseDevelopmentWeekly",
            "SpecialBaseBundle", "SpecialBaseTier1", "SpecialBaseTier2", "SpecialBaseTier3",
        };

        private static List<Pack> Packs()
        {
            // Special Offers (user reference 2026-11-30): tower card (follows "Tap to change the Tower"), Tower Wrench
            // 1 / 2 / 3 (user-approved addition), Equipment keys, Gems
            ShopRewardData[] t1 = { Tint(I("card_ufo", 30), CardTint), Tint(I(TowerWrench, 1), WrenchTint), Tint(I(KeyEquipment, 4), KeyTint), Tint(G(80), GemTint) };
            ShopRewardData[] t2 = { Tint(I("card_ufo", 70), CardTint), Tint(I(TowerWrench, 2), WrenchTint), Tint(I(KeyEquipment, 5), KeyTint), Tint(G(160), GemTint) };
            ShopRewardData[] t3 = { Tint(I("card_ufo", 120), CardTint), Tint(I(TowerWrench, 3), WrenchTint), Tint(I(KeyEquipment, 9), KeyTint), Tint(G(260), GemTint) };
            // prices come from ShopPriceTable (menu 63); the saving line is the real difference
            int bundlePrice = ShopPriceTable.For("alien.special_base_all", 299000);
            int tierSum = bundlePrice + ShopPriceTable.SpecialBundleSaving();
            return new List<Pack>
            {
                Campaign("CampaignPack05", "alien.campaign_pack_05", 5, 179000, "F5A623", "B56A0F", G(1200), C(150000), I(KeyArtifact, 10)),
                Campaign("CampaignPack06", "alien.campaign_pack_06", 6, 199000, "1FC7B4", "0B6F78", G(1200), C(150000), I(KeyArtifact, 10)),
                Campaign("CampaignPack07", "alien.campaign_pack_07", 7, 229000, "2E7BFF", "123F9C", G(1200), C(150000), I(KeyEquipment, 15), I(KeyArtifact, 15)),
                new Pack
                {
                    Asset = "EquipmentKeysPack", Id = "alien.resource_equipment_keys", Name = "Equipment Chest Keys Pack", Template = "VoltDripPack",
                    Category = ShopCategory.ResourcePacks, Layout = ShopCardLayout.Resource, Price = 119000, Limit = 1, Limited = true,
                    Art = "ResourcePackage/06_equipment_chest_keys", Theme = Hex("D9822B"), ThemeDark = Hex("8A4513"),
                    Rewards = new[] { G(500), I(KeyEquipment, 10), C(20000), I("wood", 1000) },
                },
                new Pack
                {
                    Asset = "ArtifactKeysPack", Id = "alien.resource_artifact_keys", Name = "Artifact Epic Keys Pack", Template = "VoltDripPack",
                    Category = ShopCategory.ResourcePacks, Layout = ShopCardLayout.Resource, Price = 119000, Limit = 1, Limited = true,
                    Art = "ResourcePackage/07_artifact_epic_keys", Theme = Hex("2F86E8"), ThemeDark = Hex("1A4FA0"),
                    Rewards = new[] { G(500), I(KeyArtifact, 10), C(20000), I("wood", 1000) },
                },
                Card("ObjectRushMonthly", "alien.monthly_object_rush", "Object Rush Monthly Card", 119000, 30, "WeeklyMonthly/2", "E0742A", "8C3A16", C(20000)),
                Card("PatrolMonthly", "alien.monthly_patrol", "Patrol Monthly Card", 119000, 30, "WeeklyMonthly/3", "A24BD8", "5B2387", I("volt_drip", 500), C(10000)),
                Card("AnimalsMonthly", "alien.monthly_animals", "Animals Monthly Card", 119000, 30, "WeeklyMonthly/4", "E0485E", "8E1F36", I("wood", 1000), I("microcircuit", 5)),
                Card("BaseDevelopmentWeekly", "alien.weekly_base_development", "Base Development Weekly Card", 59000, 7, "WeeklyMonthly/5", "2F86E8", "1A4FA0",
                    I("wood", 2000), I("volt_drip", 300), I("rare_atom", 1)),
                new Pack
                {
                    Asset = "SpecialBaseBundle", Id = "alien.special_base_all", Name = "Get all at a discount!", Template = "VoltDripPack", TowerChoice = true,
                    Subtitle = "Save " + (tierSum - bundlePrice).ToString("N0") + " VND vs. buying each tier",
                    Category = ShopCategory.SpecialOffers, Layout = ShopCardLayout.SpecialBundle, Price = bundlePrice, Limit = 1, Limited = true,
                    Art = "SpecialOffer/1", Theme = Hex("9C33E0"), ThemeDark = Hex("5A1890"),
                    Rewards = t1.Concat(t2).Concat(t3).GroupBy(r => r.Type + r.ItemId)
                        .Select(g => new ShopRewardData { Type = g.First().Type, ItemId = g.First().ItemId, Amount = g.Sum(r => r.Amount) }).ToArray(),
                },
                Tier("SpecialBaseTier1", "alien.special_base_t1", "Tier I", 59000, t1),
                Tier("SpecialBaseTier2", "alien.special_base_t2", "Tier II", 119000, t2),
                Tier("SpecialBaseTier3", "alien.special_base_t3", "Tier III", 179000, t3),
            };
        }

        private static Pack Campaign(string asset, string id, int n, int price, string theme, string dark, params ShopRewardData[] rewards) => new Pack
        {
            Asset = asset, Id = id, Name = "Campaign " + n + " Gift Pack", Template = "CampaignPack04", Category = ShopCategory.CampaignPacks,
            Layout = ShopCardLayout.Campaign, Price = price, Limit = 1, OneTime = true, Subtitle = "One-time only",
            Unlock = "level_" + n.ToString("00"), Locked = "Coming with Campaign " + n, Theme = Hex(theme), ThemeDark = Hex(dark), Rewards = rewards,
        };

        private static Pack Card(string asset, string id, string name, int price, int days, string art, string theme, string dark, params ShopRewardData[] daily) => new Pack
        {
            Asset = asset, Id = id, Name = name, Template = "CombatMonthly", Category = ShopCategory.WeeklyMonthlyCards, Layout = ShopCardLayout.Privilege,
            Price = price, Subtitle = "Purchase and get:", Art = art, Theme = Hex(theme), ThemeDark = Hex(dark),
            Rewards = new[] { G(500), P(days) }, Daily = daily,
        };

        private static Pack Tier(string asset, string id, string name, int price, ShopRewardData[] rewards) => new Pack
        {
            Asset = asset, Id = id, Name = name, Template = "VoltDripPack", Category = ShopCategory.SpecialOffers, Layout = ShopCardLayout.SpecialTier,
            Price = price, Limit = 1, Limited = true, TowerChoice = true, Theme = Hex("1D3F8F"), ThemeDark = Hex("12285E"), Rewards = rewards,
        };

        public const string TowerWrench = "tower_wrench";
        private static readonly Color CardTint = new Color(0.42f, 0.32f, 0.92f), WrenchTint = new Color(0.56f, 0.3f, 0.9f);
        private static readonly Color KeyTint = new Color(0.16f, 0.5f, 0.9f), GemTint = new Color(0.5f, 0.28f, 0.88f);

        private static ShopRewardData Tint(ShopRewardData r, Color c)
        {
            r.Tint = c;
            return r;
        }

        // ================================================================== entry

        [MenuItem("AlienDefense/Setup/60. Add Shop Packs (reference set)")]
        private static void Menu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[ShopPacks] exit Play mode first"); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Debug.Log(Apply());
        }

        public static string Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "ABORT: exit Play mode first";
            var report = new List<string> { "[ShopPacks]" };
            Sprite equipmentKey = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Game/Art/Shop/CampaignPackage/20_item_silver_key.png") ?? KeyIcon("Key_Equipment", Hex("FFD24A"), Hex("C9771A"), Hex("4FE6FF"));
            Sprite artifactKey = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Game/Art/Shop/CampaignPackage/21_item_gold_key.png") ?? KeyIcon("Key_ArtifactEpic", Hex("FF6FD0"), Hex("A0207A"), Hex("FFD24A"));
            report.Add("  " + Item(KeyEquipment, "Equipment Chest Key", "Opens Equipment Chests. Chests arrive in a future update - keys are kept until then.", equipmentKey, 2, Hex("FFB82E")));
            report.Add("  " + Item(KeyArtifact, "Artifact Epic Key", "Opens Epic Artifact Chests. Chests arrive in a future update - keys are kept until then.", artifactKey, 3, Hex("E040B0")));

            var catalog = AssetDatabase.LoadAssetAtPath<ShopCatalog>(DataDir + "/ShopCatalog.asset");
            var cso = new SerializedObject(catalog);
            AddIcon(cso, KeyEquipment, equipmentKey, "Equipment Chest Key");
            AddIcon(cso, KeyArtifact, artifactKey, "Artifact Epic Key");

            int created = 0, updated = 0;
            foreach (Pack p in Packs())
            {
                ShopItemData item = Product(p, out bool isNew);
                if (isNew) created++;
                else updated++;
                SerializedProperty items = cso.FindProperty("_items");
                bool listed = false;
                for (int i = 0; i < items.arraySize; i++) listed |= items.GetArrayElementAtIndex(i).objectReferenceValue == item;
                if (!listed)
                {
                    items.InsertArrayElementAtIndex(items.arraySize);
                    items.GetArrayElementAtIndex(items.arraySize - 1).objectReferenceValue = item;
                }
            }

            cso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(catalog);
            report.Add("  products: " + created + " created, " + updated + " updated (existing products untouched)");

            ShopPackCardView tier = BuildTierPrefab(), bundle = BuildBundlePrefab();
            report.Add("  prefabs: " + AssetDatabase.GetAssetPath(tier) + ", " + AssetDatabase.GetAssetPath(bundle));
            report.Add("  " + AddDailyBlock());

            if (EditorSceneManager.GetActiveScene().path != ScenePath) EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            ShopScreenView view = Object.FindObjectsByType<ShopScreenView>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .OrderByDescending(v => v.CategoryButtons != null ? v.CategoryButtons.Count(x => x != null) : 0).FirstOrDefault();
            if (view == null) return "ABORT: MainMenu Shop not found";
            var vso = new SerializedObject(view);
            vso.FindProperty("_specialTierCardPrefab").objectReferenceValue = tier;
            vso.FindProperty("_specialBundleCardPrefab").objectReferenceValue = bundle;
            vso.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            return string.Join("\n", report);
        }

        // ================================================================== items

        private static string Item(string id, string name, string description, Sprite icon, int rarity, Color header)
        {
            string path = ItemDir + "/MetaItem_" + id + ".asset";
            var def = AssetDatabase.LoadAssetAtPath<MetaItemDefinition>(path);
            bool isNew = def == null;
            if (isNew)
            {
                def = ScriptableObject.CreateInstance<MetaItemDefinition>();
                AssetDatabase.CreateAsset(def, path);
            }

            var so = new SerializedObject(def);
            so.FindProperty("_id").stringValue = id;
            so.FindProperty("_displayName").stringValue = name;
            so.FindProperty("_description").stringValue = description;
            so.FindProperty("_icon").objectReferenceValue = icon;
            so.FindProperty("_rarity").intValue = rarity;
            so.FindProperty("_kind").intValue = (int)MetaItemKind.Material;
            so.FindProperty("_headerColor").colorValue = header;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(def);

            var catalog = AssetDatabase.LoadAssetAtPath<MetaItemCatalog>(ItemCatalogPath);
            var cso = new SerializedObject(catalog);
            SerializedProperty items = cso.FindProperty("_items");
            bool listed = false;
            for (int i = 0; i < items.arraySize; i++) listed |= items.GetArrayElementAtIndex(i).objectReferenceValue == def;
            if (!listed)
            {
                items.InsertArrayElementAtIndex(items.arraySize);
                items.GetArrayElementAtIndex(items.arraySize - 1).objectReferenceValue = def;
                cso.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(catalog);
            }

            return "item " + id + (isNew ? " created" : " updated") + (listed ? "" : ", added to MetaItemCatalog");
        }

        private static void AddIcon(SerializedObject cso, string id, Sprite icon, string name)
        {
            SerializedProperty icons = cso.FindProperty("_itemIcons");
            for (int i = 0; i < icons.arraySize; i++)
            {
                SerializedProperty e = icons.GetArrayElementAtIndex(i);
                if (e.FindPropertyRelative("ItemId").stringValue != id) continue;
                e.FindPropertyRelative("Icon").objectReferenceValue = icon;
                e.FindPropertyRelative("Name").stringValue = name;
                return;
            }

            icons.InsertArrayElementAtIndex(icons.arraySize);
            SerializedProperty n = icons.GetArrayElementAtIndex(icons.arraySize - 1);
            n.FindPropertyRelative("ItemId").stringValue = id;
            n.FindPropertyRelative("Icon").objectReferenceValue = icon;
            n.FindPropertyRelative("Name").stringValue = name;
        }

        // ================================================================== products

        private static ShopItemData Product(Pack p, out bool isNew)
        {
            string path = DataDir + "/" + p.Asset + ".asset";
            var item = AssetDatabase.LoadAssetAtPath<ShopItemData>(path);
            isNew = item == null;
            if (isNew)
            {
                var template = AssetDatabase.LoadAssetAtPath<ShopItemData>(DataDir + "/" + p.Template + ".asset");
                item = Object.Instantiate(template);
                AssetDatabase.CreateAsset(item, path);
            }

            var so = new SerializedObject(item);
            so.FindProperty("_productId").stringValue = p.Id;
            so.FindProperty("_category").intValue = (int)p.Category;
            so.FindProperty("_layout").intValue = (int)p.Layout;
            so.FindProperty("_displayName").stringValue = p.Name;
            so.FindProperty("_subtitle").stringValue = p.Subtitle;
            so.FindProperty("_description").stringValue = string.Empty;
            so.FindProperty("_benefits").stringValue = p.Benefits;
            Sprite art = p.Art != null ? Import(ArtRoot + "/" + p.Art + ".png", p.Layout == ShopCardLayout.Resource ? 256 : 1024) : null;
            if (art != null || isNew) so.FindProperty("_art").objectReferenceValue = art; // campaign heroes come from menu 55
            so.FindProperty("_secondaryArt").objectReferenceValue = null;
            so.FindProperty("_theme").colorValue = p.Theme;
            so.FindProperty("_themeDark").colorValue = p.ThemeDark;
            so.FindProperty("_priceVnd").intValue = ShopPriceTable.For(p.Id, p.Price);
            so.FindProperty("_originalPriceVnd").intValue = 0;
            so.FindProperty("_discountPercent").intValue = 0;
            so.FindProperty("_purchaseLimit").intValue = p.Limit;
            so.FindProperty("_oneTime").boolValue = p.OneTime;
            so.FindProperty("_limitedTime").boolValue = p.Limited;
            so.FindProperty("_firstPurchaseDouble").boolValue = false;
            so.FindProperty("_unlockLevelId").stringValue = p.Unlock ?? string.Empty;
            so.FindProperty("_lockedLabel").stringValue = p.Locked ?? string.Empty;
            so.FindProperty("_towerChoice").boolValue = p.TowerChoice;
            Write(so.FindProperty("_rewards"), p.Rewards);
            Write(so.FindProperty("_dailyRewards"), p.Daily);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(item);
            return item;
        }

        private static void Write(SerializedProperty array, ShopRewardData[] rewards)
        {
            array.arraySize = rewards.Length;
            for (int i = 0; i < rewards.Length; i++)
            {
                SerializedProperty e = array.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("Type").intValue = (int)rewards[i].Type;
                e.FindPropertyRelative("ItemId").stringValue = rewards[i].ItemId ?? string.Empty;
                e.FindPropertyRelative("Amount").intValue = rewards[i].Amount;
                e.FindPropertyRelative("Icon").objectReferenceValue = null;
                e.FindPropertyRelative("Tag").stringValue = string.Empty;
                e.FindPropertyRelative("Label").stringValue = string.Empty;
                e.FindPropertyRelative("Tint").colorValue = rewards[i].Tint;
            }
        }

        private static Sprite Import(string path, int androidMax)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) return null;
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.maxTextureSize = 2048;
            TextureImporterPlatformSettings android = imp.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = androidMax;
            android.format = TextureImporterFormat.ASTC_6x6;
            imp.SetPlatformTextureSettings(android);
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        // ================================================================== card prefabs

        /// <summary>Pieces copied from the Resource card so the new cards share its fonts, button and reward tiles.</summary>
        private sealed class Parts
        {
            public GameObject Root;
            public Transform Background, Title, Rewards, Buy, Remaining;
        }

        private static Parts LoadParts()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PrefabDir + "/ShopHorizontalPackCard.prefab");
            return new Parts
            {
                Root = root, Background = root.transform.Find("Background"), Title = root.transform.Find("Title"),
                Rewards = root.transform.Find("Rewards"), Buy = root.transform.Find("BuyButton"), Remaining = root.transform.Find("Remaining"),
            };
        }

        private static ShopPackCardView BuildTierPrefab()
        {
            Parts parts = LoadParts();
            var root = new GameObject("ShopSpecialTierCard", typeof(RectTransform), typeof(LayoutElement));
            try
            {
                const float w = 1008f, h = 250f;
                var rt = (RectTransform)root.transform;
                rt.sizeDelta = new Vector2(w, h);
                var le = root.GetComponent<LayoutElement>();
                le.preferredWidth = w;
                le.preferredHeight = le.minHeight = h;

                Image bg = Copy(parts.Background, rt).GetComponent<Image>();
                bg.color = Hex("15306E");
                Transform title = Copy(parts.Title, rt);
                Place(title, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -14f), new Vector2(400f, 50f));
                Font(title, 36f, Hex("FFD24A"));
                Transform rewards = Copy(parts.Rewards, rt);
                Place(rewards, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -72f), new Vector2(600f, 140f));
                Transform buy = Copy(parts.Buy, rt);
                Place(buy, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -62f), new Vector2(320f, 112f));
                Transform remaining = Copy(parts.Remaining, rt);
                Place(remaining, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -180f), new Vector2(320f, 44f));

                Wire(root, title, null, rewards, buy, remaining);
                return Save(root, "ShopSpecialTierCard");
            }
            finally
            {
                Object.DestroyImmediate(root);
                PrefabUtility.UnloadPrefabContents(parts.Root);
            }
        }

        private static ShopPackCardView BuildBundlePrefab()
        {
            Parts parts = LoadParts();
            var root = new GameObject("ShopSpecialBundleCard", typeof(RectTransform), typeof(LayoutElement));
            try
            {
                const float w = 1008f, h = 190f;
                var rt = (RectTransform)root.transform;
                rt.sizeDelta = new Vector2(w, h);
                var le = root.GetComponent<LayoutElement>();
                le.preferredWidth = w;
                le.preferredHeight = le.minHeight = h;

                Image bg = Copy(parts.Background, rt).GetComponent<Image>();
                bg.color = Hex("9C33E0");
                Transform title = Copy(parts.Title, rt);
                Place(title, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -26f), new Vector2(580f, 70f));
                Font(title, 44f, Color.white);
                Transform subtitle = Copy(parts.Title, rt);
                subtitle.name = "Subtitle";
                Place(subtitle, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, -100f), new Vector2(580f, 50f));
                Font(subtitle, 30f, Hex("FFE08A"));
                Transform buy = Copy(parts.Buy, rt);
                Place(buy, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -22f), new Vector2(320f, 112f));
                Transform remaining = Copy(parts.Remaining, rt);
                Place(remaining, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -138f), new Vector2(320f, 40f));

                Wire(root, title, subtitle, null, buy, remaining);
                return Save(root, "ShopSpecialBundleCard");
            }
            finally
            {
                Object.DestroyImmediate(root);
                PrefabUtility.UnloadPrefabContents(parts.Root);
            }
        }

        private static void Wire(GameObject root, Transform title, Transform subtitle, Transform rewards, Transform buy, Transform remaining)
        {
            var card = root.AddComponent<ShopPackCardView>();
            var so = new SerializedObject(card);
            so.FindProperty("_title").objectReferenceValue = title.GetComponent<TMP_Text>();
            so.FindProperty("_subtitle").objectReferenceValue = subtitle != null ? subtitle.GetComponent<TMP_Text>() : null;
            if (rewards != null)
            {
                so.FindProperty("_rewardRow").objectReferenceValue = rewards;
                so.FindProperty("_rewardTemplate").objectReferenceValue = rewards.GetComponentInChildren<ShopRewardIconView>(true);
            }

            so.FindProperty("_gemsInRow").boolValue = true;
            so.FindProperty("_hideDurationRewards").boolValue = true;
            so.FindProperty("_buyButton").objectReferenceValue = buy.GetComponent<Button>();
            so.FindProperty("_buyImage").objectReferenceValue = buy.GetComponent<Image>();
            so.FindProperty("_buyLabel").objectReferenceValue = buy.GetComponentInChildren<TMP_Text>(true);
            so.FindProperty("_limitText").objectReferenceValue = remaining.GetComponent<TMP_Text>();
            so.FindProperty("_limitFormat").stringValue = "Remaining: {0}";
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static ShopPackCardView Save(GameObject root, string name)
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabDir + "/" + name + ".prefab");
            return prefab.GetComponent<ShopPackCardView>();
        }

        /// <summary>Privilege card: "Claim EVERY day" label + reward tiles, and a Claim button where Buy sits.</summary>
        private static string AddDailyBlock()
        {
            Parts parts = LoadParts();
            string path = PrefabDir + "/ShopPrivilegeCard.prefab";
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                foreach (string old in new[] { "DailyRoot", "ClaimButton", "RewardTemplate" })
                {
                    Transform t = root.transform.Find(old);
                    if (t != null) Object.DestroyImmediate(t.gameObject);
                }

                var rt = (RectTransform)root.transform;
                ShopRewardIconView source = parts.Rewards.GetComponentInChildren<ShopRewardIconView>(true);
                GameObject template = Object.Instantiate(source.gameObject, rt, false);
                template.name = "RewardTemplate";
                template.SetActive(false);

                var daily = new GameObject("DailyRoot", typeof(RectTransform));
                var dRt = (RectTransform)daily.transform;
                dRt.SetParent(rt, false);
                Place(dRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(48f, -268f), new Vector2(640f, 132f));
                Transform label = Copy(root.transform.Find("Subtitle"), dRt);
                label.name = "Label";
                Place(label, new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(420f, 44f));
                label.GetComponent<TMP_Text>().text = "Claim EVERY day";
                var row = new GameObject("DailyRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
                var rowRt = (RectTransform)row.transform;
                rowRt.SetParent(dRt, false);
                Place(rowRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -46f), new Vector2(600f / 0.66f, 130f));
                rowRt.localScale = Vector3.one * 0.66f; // 130 px tiles drawn ~86 px
                var hl = row.GetComponent<HorizontalLayoutGroup>();
                hl.spacing = 14f;
                hl.childAlignment = TextAnchor.UpperLeft;
                hl.childControlWidth = hl.childControlHeight = false;
                hl.childForceExpandWidth = hl.childForceExpandHeight = false;
                daily.SetActive(false);

                Transform buy = root.transform.Find("BuyButton");
                Transform claim = Copy(buy, rt);
                claim.name = "ClaimButton";
                claim.GetComponentInChildren<TMP_Text>(true).text = "Claim";
                claim.gameObject.SetActive(false);

                var so = new SerializedObject(root.GetComponent<ShopPackCardView>());
                so.FindProperty("_rewardTemplate").objectReferenceValue = template.GetComponent<ShopRewardIconView>();
                so.FindProperty("_dailyRoot").objectReferenceValue = daily;
                so.FindProperty("_dailyRow").objectReferenceValue = rowRt;
                so.FindProperty("_claimButton").objectReferenceValue = claim.GetComponent<Button>();
                so.FindProperty("_claimLabel").objectReferenceValue = null;
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
                PrefabUtility.UnloadPrefabContents(parts.Root);
            }

            return "privilege card: daily-claim block (\"Claim EVERY day\" + tiles) and Claim button";
        }

        // ================================================================== key icons

        /// <summary>Chunky gear-headed key with a gem in the bow, dark outline (256 px).</summary>
        private static Sprite KeyIcon(string name, Color light, Color dark, Color gem)
        {
            const int n = 256;
            var px = new Color[n * n];
            float ang = 38f * Mathf.Deg2Rad, ca = Mathf.Cos(ang), sa = Mathf.Sin(ang);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Color acc = new Color(0f, 0f, 0f, 0f);
                for (int sy = 0; sy < 2; sy++)
                for (int sx = 0; sx < 2; sx++)
                {
                    float u = (x + 0.25f + sx * 0.5f) / n * 2f - 1f, v = (y + 0.25f + sy * 0.5f) / n * 2f - 1f;
                    float kx = (u * ca + v * sa) * 1.12f, ky = (-u * sa + v * ca) * 1.12f; // key along +x
                    Color c = new Color(0f, 0f, 0f, 0f);
                    float rr = new Vector2(kx + 0.5f, ky).magnitude;
                    if (rr < 0.135f)
                    {
                        float hl = Mathf.Clamp01(1f - new Vector2(kx + 0.54f, ky - 0.05f).magnitude / 0.08f);
                        c = Color.Lerp(gem * 0.8f, Color.white, hl * 0.8f);
                        c.a = 1f;
                    }
                    else if (KeyShape(kx, ky, 0f))
                    {
                        float t = Mathf.InverseLerp(-0.35f, 0.35f, ky);
                        c = Color.Lerp(dark, light, t);
                        if (KeyShape(kx, ky, -0.035f) == false) c = Color.Lerp(c, Color.white, 0.35f); // bevel
                        c.a = 1f;
                    }
                    else if (KeyShape(kx, ky, 0.05f))
                    {
                        c = new Color(0.12f, 0.06f, 0.18f, 1f);
                    }

                    acc += c * 0.25f;
                }

                px[x + y * n] = acc.a > 0f ? new Color(acc.r / acc.a, acc.g / acc.a, acc.b / acc.a, acc.a) : acc;
            }

            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            tex.Apply();
            string path = IconDir + "/" + name + ".png";
            Directory.CreateDirectory(IconDir);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            TextureImporterPlatformSettings android = imp.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = 128;
            android.format = TextureImporterFormat.ASTC_6x6;
            imp.SetPlatformTextureSettings(android);
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        /// <summary>Key silhouette grown by <paramref name="e"/> (negative = shrunk).</summary>
        private static bool KeyShape(float x, float y, float e)
        {
            float rr = new Vector2(x + 0.5f, y).magnitude;
            float a = Mathf.Repeat(Mathf.Atan2(y, x + 0.5f) / (Mathf.PI * 2f) * 8f, 1f);
            bool bow = rr < 0.3f + e && rr > 0.14f - e;
            bool teeth = a < 0.42f && rr < 0.37f + e && rr > 0.2f;
            bool shaft = x > -0.25f - e && x < 0.8f + e && Mathf.Abs(y) < 0.075f + e;
            bool bits = ((x > 0.44f - e && x < 0.56f + e) || (x > 0.64f - e && x < 0.78f + e)) && y < 0.02f && y > -0.27f - e;
            return bow || teeth || shaft || bits;
        }

        // ================================================================== ui helpers

        private static Transform Copy(Transform source, RectTransform parent)
        {
            GameObject go = Object.Instantiate(source.gameObject, parent, false);
            go.name = source.name;
            return go.transform;
        }

        private static void Place(Transform t, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            if (!(t is RectTransform rt)) return;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        private static void Font(Transform t, float size, Color color)
        {
            if (!(t.GetComponent<TMP_Text>() is TMP_Text text)) return;
            text.fontSize = size;
            text.enableAutoSizing = false;
            text.color = color;
            text.alignment = TextAlignmentOptions.Left;
        }
    }
}
