namespace AlienDefense.Towers
{
    /// <summary>Selects which ITargetingStrategy a tower uses. Values are serialized - only ever append.</summary>
    public enum TargetingMode
    {
        First = 0,
        Closest = 1,
        /// <summary>Highest current health.</summary>
        Strongest = 2,
        /// <summary>The in-range enemy with the most other enemies around it (area towers).</summary>
        LargestCrowd = 3,
        /// <summary>Final boss, then mini boss, then highest health.</summary>
        BossFocus = 4,
        /// <summary>Final boss, then mini boss, then the enemy furthest along the path.</summary>
        Smart = 5,
    }
}
