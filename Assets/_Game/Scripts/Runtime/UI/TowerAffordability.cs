namespace AlienDefense.UI
{
    /// <summary>Why a Choose Tower card can or cannot be built right now. Shown on the card and in the tap feedback,
    /// so "not enough Energy yet" never looks like "locked".</summary>
    public enum TowerAffordability
    {
        /// <summary>Node Energy + carried Energy covers the cost.</summary>
        Affordable = 0,

        /// <summary>Reachable by collecting more Energy and charging the node further.</summary>
        NotEnoughEnergy = 1,

        /// <summary>More than the node can store plus the player can carry - the Capacity skill must grow first.</summary>
        CapacityTooLow = 2,

        /// <summary>Not unlocked through progression (never dealt today; kept so the card can say so if it ever is).</summary>
        Locked = 3,
    }
}
