using System;
using System.Collections.Generic;

namespace AlienDefense.Save
{
    /// <summary>Research levels the player has completed (Research Center). Added in save version 7; older saves
    /// get an empty record (nothing researched).</summary>
    [Serializable]
    public sealed class ResearchSaveData
    {
        public List<ResearchLevelSaveData> Levels = new List<ResearchLevelSaveData>();
    }

    [Serializable]
    public sealed class ResearchLevelSaveData
    {
        public string NodeId;
        public int Level;
    }
}
