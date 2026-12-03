using System.Collections.Generic;
using AlienDefense.Shop;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.EditorTools.Shop
{
    /// <summary>AlienDefense/Setup/63. Apply Shop Prices (reference, slightly lower). The ONE place Shop prices come
    /// from (user decision 2026-11-30, replacing the earlier "own price ladder" rule): every product costs a little
    /// less than the matching pack in the user's reference screenshots (about 4-7 % lower, whole thousands).
    /// Menus 35 and 60 read their prices from here, menu 55 re-applies it last. Crossed-out reference prices are
    /// cleared (no unapproved "was" price). Idempotent; refuses in Play mode.</summary>
    public static class ShopPriceTable
    {
        private const string DataDir = "Assets/_Game/Data/Shop";

        /// <summary>Product id -> price in VND. Comment = the reference screenshot's price.</summary>
        private static readonly Dictionary<string, int> Prices = new Dictionary<string, int>
        {
            // Crystals (reference 12K / 29K / 58K / 116K / 290K / 580K)
            { "alien.crystals_160", 11000 }, { "alien.crystals_1000", 27000 }, { "alien.crystals_2400", 55000 },
            { "alien.crystals_5000", 110000 }, { "alien.crystals_13000", 279000 }, { "alien.crystals_28000", 559000 },
            // Campaign packs (reference 12K / 17K / 29K / 58K x4)
            { "alien.campaign_pack_01", 11000 }, { "alien.campaign_pack_02", 16000 }, { "alien.campaign_pack_03", 27000 },
            { "alien.campaign_pack_04", 55000 }, { "alien.campaign_pack_05", 55000 }, { "alien.campaign_pack_06", 55000 },
            { "alien.campaign_pack_07", 55000 },
            // Premium (reference 46K for 10 days, 93K for 30 days)
            { "alien.vip_10days", 44000 }, { "alien.vip_30days", 89000 },
            // Weekly / Monthly cards (reference 29K each)
            { "alien.monthly_combat", 27000 }, { "alien.monthly_object_rush", 27000 }, { "alien.monthly_patrol", 27000 },
            { "alien.monthly_animals", 27000 }, { "alien.weekly_base_development", 27000 },
            // Resource packs (reference 29K each)
            { "alien.resource_city_construction", 27000 }, { "alien.resource_tower_wrench", 27000 },
            { "alien.resource_volt_drip", 27000 }, { "alien.resource_evolution", 27000 }, { "alien.resource_base_cards", 27000 },
            { "alien.resource_equipment_keys", 27000 }, { "alien.resource_artifact_keys", 27000 },
            { "alien.resource_city_lifeline", 27000 },
            // Construction Queue (reference 17K)
            { "alien.construction_queue", 16000 },
            // Special Offers (reference 6K / 12K / 17K, all three 29K)
            { "alien.special_base_t1", 5000 }, { "alien.special_base_t2", 11000 }, { "alien.special_base_t3", 16000 },
            { "alien.special_base_all", 27000 },
        };

        public static bool Has(string productId) => productId != null && Prices.ContainsKey(productId);

        public static int For(string productId, int fallback) =>
            productId != null && Prices.TryGetValue(productId, out int price) ? price : fallback;

        [MenuItem("AlienDefense/Setup/63. Apply Shop Prices (reference, slightly lower)")]
        private static void Menu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[ShopPrices] exit Play mode first"); return; }
            Debug.Log(Apply());
        }

        public static string Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "ABORT: exit Play mode first";
            int changed = 0, missing = 0;
            var seen = new HashSet<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:ShopItemData", new[] { DataDir }))
            {
                var item = AssetDatabase.LoadAssetAtPath<ShopItemData>(AssetDatabase.GUIDToAssetPath(guid));
                if (item == null) continue;
                if (!Prices.TryGetValue(item.ProductId, out int price))
                {
                    missing++;
                    continue;
                }

                seen.Add(item.ProductId);
                var so = new SerializedObject(item);
                if (so.FindProperty("_priceVnd").intValue == price && so.FindProperty("_originalPriceVnd").intValue == 0) continue;
                so.FindProperty("_priceVnd").intValue = price;
                so.FindProperty("_originalPriceVnd").intValue = 0;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(item);
                changed++;
            }

            AssetDatabase.SaveAssets();
            return "[ShopPrices] " + changed + " products repriced, " + seen.Count + "/" + Prices.Count + " table rows matched, "
                   + missing + " products without a table price";
        }

        /// <summary>The real saving of the Special Offers bundle against its three tiers.</summary>
        public static int SpecialBundleSaving() =>
            For("alien.special_base_t1", 0) + For("alien.special_base_t2", 0) + For("alien.special_base_t3", 0) - For("alien.special_base_all", 0);
    }
}
