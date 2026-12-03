using AlienDefense.Towers;
using UnityEngine;

namespace AlienDefense.UI.Defense
{
    /// <summary>Card states the Tower Collection can show. One prefab draws every state from TowerCardData.</summary>
    public enum TowerCardState
    {
        Locked,
        Unlocked,
        EventLocked,
        EventActive,
        EventExpired,
        ComingSoon,
    }

    /// <summary>Everything one Tower Collection card shows (view model). Built by DefenseScreenPresenter from the real
    /// tower / base data or from an announced card in DefenseMetaConfig; the card only displays it.</summary>
    public sealed class TowerCardData
    {
        public string TowerId;
        public string DisplayName;
        public Sprite Picture;
        public Sprite ElementIcon;
        public TowerRarity Rarity;
        public TowerElement Element;
        public TowerCardState State;
        public bool IsBase;

        /// <summary>1-based permanent level (unlocked cards).</summary>
        public int Level;
        public bool IsMaxLevel;
        public bool IsNew;

        /// <summary>Every cost of the next level is affordable (coins AND cards - TowerMetaUpgradeService).</summary>
        public bool CanUpgrade;

        public TowerUnlockSource UnlockSource;
        public string RequirementTitle;
        public string RequirementValue;

        /// <summary>Index of the real entry (tower / base) or -1 for an announced card.</summary>
        public int EntryIndex = -1;

        public bool IsUnlocked => State == TowerCardState.Unlocked;
        public bool IsEvent => State == TowerCardState.EventActive || State == TowerCardState.EventLocked
            || State == TowerCardState.EventExpired || State == TowerCardState.ComingSoon;
    }
}
