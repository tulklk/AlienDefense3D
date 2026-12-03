namespace AlienDefense.Towers
{
    /// <summary>How rare a tower is (Tower Collection card look only - no gameplay effect). Serialized by number,
    /// append only.</summary>
    public enum TowerRarity
    {
        Common = 0,
        Rare = 1,
        Epic = 2,
        Legendary = 3,
    }

    /// <summary>A tower's element, for the card's badge and the glow behind the tower. Separate from
    /// Combat.DamageType (armour counters). Serialized by number, append only.</summary>
    public enum TowerElement
    {
        Physical = 0,
        Fire = 1,
        Ice = 2,
        Electric = 3,
        Void = 4,
        Plasma = 5,
        Poison = 6,
    }

    /// <summary>Where a locked tower comes from. Serialized by number, append only.</summary>
    public enum TowerUnlockSource
    {
        /// <summary>Bought with coins on the Defense tab (TowerUnlockService).</summary>
        Coins = 0,
        EngineerHouse = 1,
        Campaign = 2,
        Event = 3,
        Boss = 4,
        Research = 5,
    }

    /// <summary>State of an event-only tower's event. Serialized by number, append only.</summary>
    public enum TowerEventState
    {
        Active = 0,
        ComingSoon = 1,
        Ended = 2,
    }
}
