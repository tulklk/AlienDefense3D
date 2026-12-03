using System;
using System.Collections.Generic;

namespace AlienDefense.Save
{
    /// <summary>Galactic Saucer Collection (added 2026-11-28, no version bump: an absent record = only the default
    /// saucer, equipped). Lives in the account-bound save, so it follows the account like every other record.</summary>
    [Serializable]
    public sealed class SaucerSaveData
    {
        /// <summary>Saucer ids the player owns besides the default one (which is always owned).</summary>
        public List<string> Owned = new List<string>();

        /// <summary>The equipped saucer. Empty = the default saucer.</summary>
        public string EquippedId;

        /// <summary>Star level per owned saucer (2026-11-29, additive). Absent = 1 star for an owned saucer.</summary>
        public List<SaucerStarSaveData> Stars = new List<SaucerStarSaveData>();
    }

    [Serializable]
    public sealed class SaucerStarSaveData
    {
        public string Id;
        public int Stars;
    }
}
