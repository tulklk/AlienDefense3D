using UnityEngine;

namespace AlienDefense.UI.Rewards
{
    /// <summary>Display data of one granted reward (already resolved to icon / name / rarity look). The popup never
    /// grants anything: callers pass what the reward service actually granted.</summary>
    public readonly struct RewardRevealEntry
    {
        public Sprite Icon { get; }
        public string Name { get; }
        public int Amount { get; }
        /// <summary>0 Common .. 4 Legendary (MetaItemRarity); currencies use their own frame.</summary>
        public int RarityIndex { get; }
        public bool IsCurrency { get; }
        public Color CurrencyGlow { get; }

        public RewardRevealEntry(Sprite icon, string name, int amount, int rarityIndex, bool isCurrency, Color currencyGlow)
        {
            Icon = icon;
            Name = name;
            Amount = amount;
            RarityIndex = rarityIndex;
            IsCurrency = isCurrency;
            CurrencyGlow = currencyGlow;
        }
    }
}
