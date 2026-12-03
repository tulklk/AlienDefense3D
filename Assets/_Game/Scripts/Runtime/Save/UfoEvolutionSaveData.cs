using System;
using System.Collections.Generic;

namespace AlienDefense.Save
{
    /// <summary>UFO evolution (meta roadmap phase 3). Added in save version 8; older saves get an empty record, which
    /// means the starting UFO (UfoEvolutionCatalog.DefaultEvolution).</summary>
    [Serializable]
    public sealed class UfoEvolutionSaveData
    {
        /// <summary>The evolution the UFO currently is. Empty = the catalog's default (MK-I).</summary>
        public string CurrentId;

        /// <summary>Every evolution reached so far (their bonuses stack along the path).</summary>
        public List<string> Unlocked = new List<string>();
    }
}
