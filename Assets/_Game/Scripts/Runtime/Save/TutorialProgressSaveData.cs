using System;
using System.Collections.Generic;

namespace AlienDefense.Save
{
    /// <summary>Serializable tutorial completion flag. Phase 17 will expand this if per-step tracking is needed.</summary>
    [Serializable]
    public sealed class TutorialProgressSaveData
    {
        public bool IsCompleted;

        /// <summary>One-time hints already shown (ids such as "advanced_tower_energy"). Older saves simply have none.</summary>
        public List<string> SeenTips = new List<string>();
    }
}
