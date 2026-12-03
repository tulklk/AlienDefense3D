using System;
using UnityEngine;

namespace AlienDefense.Shop
{
    /// <summary>Gem-equivalent of every reward the Shop sells, used to compute an offer's "% Value" from real data
    /// (user decision 2026-11-30: the badge is calculated, never a free-typed marketing number).
    /// Value % = gem-equivalent of the rewards / Gems the same money buys in the Crystals tab (best Crystals rate at or
    /// below the offer's price), rounded DOWN to 10 %. Offers at 100 % or less show no badge. Edit the rates here only.</summary>
    [CreateAssetMenu(menuName = "AlienDefense/Shop/Shop Value Table", fileName = "ShopValueTable")]
    public sealed class ShopValueTable : ScriptableObject
    {
        [Serializable]
        public struct Rate
        {
            [Tooltip("Exact item id, or a prefix ending with '*' (e.g. \"card_*\" = every tower / Base card).")]
            public string ItemId;

            [Min(0f)]
            public float GemsPerUnit;

            [Tooltip("Where the number comes from (shown nowhere in game; for reviewers).")]
            public string Source;
        }

        [SerializeField, Min(0f), Tooltip("Gems per coin. Source: the game's Gem -> Coin exchange (70 Gems = 1,000 coins).")]
        private float _gemsPerCoin = 0.07f;

        [SerializeField]
        private Rate[] _itemRates = new Rate[0];

        public float GemsPerCoin => _gemsPerCoin;

        /// <summary>Gem-equivalent of one reward line. Unknown items count as 0 (never inflates the value).</summary>
        public float GetGemValue(in ShopRewardData reward)
        {
            switch (reward.Type)
            {
                case ShopRewardType.Gems:
                    return reward.Amount;
                case ShopRewardType.Coins:
                    return reward.Amount * _gemsPerCoin;
                case ShopRewardType.Item:
                    return reward.Amount * GetItemRate(reward.ItemId);
            }

            return 0f;
        }

        public float GetItemRate(string itemId)
        {
            if (string.IsNullOrEmpty(itemId) || _itemRates == null)
            {
                return 0f;
            }

            float prefixRate = 0f;
            int prefixLength = -1;
            for (int i = 0; i < _itemRates.Length; i++)
            {
                string id = _itemRates[i].ItemId;
                if (string.IsNullOrEmpty(id))
                {
                    continue;
                }

                if (id == itemId)
                {
                    return _itemRates[i].GemsPerUnit;
                }

                if (id.EndsWith("*", StringComparison.Ordinal))
                {
                    string prefix = id.Substring(0, id.Length - 1);
                    if (itemId.StartsWith(prefix, StringComparison.Ordinal) && prefix.Length > prefixLength)
                    {
                        prefixLength = prefix.Length;
                        prefixRate = _itemRates[i].GemsPerUnit;
                    }
                }
            }

            return prefixRate;
        }
    }
}
