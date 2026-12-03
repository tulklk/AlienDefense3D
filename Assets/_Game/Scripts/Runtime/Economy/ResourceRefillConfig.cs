using UnityEngine;

namespace AlienDefense.Economy
{
    /// <summary>Approval gates for the Resource Refill / Energy Refill popups (TopHUD "+" buttons). A paid or ad-based
    /// refill stays OFF and carries no number until the user approves one. While a gate is off its row is shown
    /// disabled ("Coming soon") and no resource is ever spent. The values in the reference screenshots (+5, +15,
    /// 100 Gems, 3 uses) are NOT approved numbers.
    ///
    /// Approved by the user on 2026-11-29: Energy refill with Gems = +30 energy for 50 Gems, 3 per local day.
    /// Gems -> Coins and the ads row are still not approved.</summary>
    [CreateAssetMenu(fileName = "ResourceRefillConfig", menuName = "AlienDefense/Economy/Resource Refill Config")]
    public sealed class ResourceRefillConfig : ScriptableObject
    {
        [Header("Energy refill with Gems (OFF until approved)")]
        [SerializeField] private bool _gemEnergyRefillApproved;
        [SerializeField, Min(0), Tooltip("Gems per refill. 0 = no approved price (the row stays disabled).")]
        private int _gemEnergyRefillCost;
        [SerializeField, Min(0), Tooltip("Energy added per refill. 0 = fill to max.")]
        private int _gemEnergyRefillAmount;
        [SerializeField, Min(0), Tooltip("Gem refills per local day (resets at the device's midnight). 0 = no limit.")]
        private int _gemEnergyRefillDailyLimit;

        [Header("Gems -> Coins exchange (OFF until approved)")]
        [SerializeField] private bool _gemToCoinApproved;
        [SerializeField, Min(0)] private int _gemToCoinGems;
        [SerializeField, Min(0)] private int _gemToCoinCoins;

        [Header("Development")]
        [SerializeField, Tooltip("Shows the 'free refill via ads' concept row, disabled and labelled DEV CONCEPT, in the " +
            "Editor and development builds only. No Ads SDK exists in the project; release builds never show it.")]
        private bool _showDevAdConcept = true;

        public bool GemEnergyRefillApproved => _gemEnergyRefillApproved && _gemEnergyRefillCost > 0;
        public int GemEnergyRefillCost => _gemEnergyRefillCost;
        public int GemEnergyRefillAmount => _gemEnergyRefillAmount;
        public int GemEnergyRefillDailyLimit => _gemEnergyRefillDailyLimit;
        public bool GemToCoinApproved => _gemToCoinApproved && _gemToCoinGems > 0 && _gemToCoinCoins > 0;
        public int GemToCoinGems => _gemToCoinGems;
        public int GemToCoinCoins => _gemToCoinCoins;
        public bool ShowDevAdConcept => _showDevAdConcept;

#if UNITY_EDITOR
        /// <summary>Tests only.</summary>
        public void EditorSet(bool gemEnergyApproved, int gemEnergyCost, int gemEnergyAmount, bool gemToCoinApproved, int gems, int coins,
            int gemEnergyDailyLimit = 0)
        {
            _gemEnergyRefillApproved = gemEnergyApproved;
            _gemEnergyRefillCost = gemEnergyCost;
            _gemEnergyRefillAmount = gemEnergyAmount;
            _gemEnergyRefillDailyLimit = gemEnergyDailyLimit;
            _gemToCoinApproved = gemToCoinApproved;
            _gemToCoinGems = gems;
            _gemToCoinCoins = coins;
        }
#endif
    }
}
