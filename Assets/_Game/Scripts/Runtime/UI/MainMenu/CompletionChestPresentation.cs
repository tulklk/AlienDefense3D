using UnityEngine;

namespace AlienDefense.UI.MainMenu
{
    /// <summary>Display state of one objective chest on the Completion Rewards list.</summary>
    public enum CompletionChestState
    {
        /// <summary>The level itself is still locked.</summary>
        LevelLocked = 0,
        /// <summary>Level open, objective not reached yet.</summary>
        NotAchieved = 1,
        Claimable = 2,
        Claimed = 3
    }

    /// <summary>One reward icon + amount shown under a chest (icon may be the mystery sprite).</summary>
    public readonly struct CompletionRewardIcon
    {
        public Sprite Icon { get; }
        public int Amount { get; }

        public CompletionRewardIcon(Sprite icon, int amount)
        {
            Icon = icon;
            Amount = amount;
        }
    }
}
