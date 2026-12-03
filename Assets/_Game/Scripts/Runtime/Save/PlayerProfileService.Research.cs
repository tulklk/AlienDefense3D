using UnityEngine;

namespace AlienDefense.Save
{
    /// <summary>Research levels (Research Center, meta roadmap phase 2). The only place the save's research record is
    /// read or changed; ResearchService owns the rules (costs, requirements) and calls in here.</summary>
    public sealed partial class PlayerProfileService
    {
        private ResearchSaveData Research
        {
            get
            {
                if (_data.Research == null)
                {
                    _data.Research = new ResearchSaveData();
                }

                _data.Research.Levels ??= new System.Collections.Generic.List<ResearchLevelSaveData>();
                return _data.Research;
            }
        }

        /// <summary>0 when the node was never researched.</summary>
        public int GetResearchLevel(string nodeId)
        {
            ResearchLevelSaveData entry = FindResearch(nodeId);
            return entry != null ? Mathf.Max(0, entry.Level) : 0;
        }

        /// <summary>Sets a node's level and saves (inside the caller's batch if one is open).</summary>
        public void SetResearchLevel(string nodeId, int level)
        {
            if (string.IsNullOrWhiteSpace(nodeId))
            {
                return;
            }

            level = Mathf.Max(0, level);
            ResearchLevelSaveData entry = FindResearch(nodeId);
            if (entry == null)
            {
                if (level == 0)
                {
                    return;
                }

                entry = new ResearchLevelSaveData { NodeId = nodeId };
                Research.Levels.Add(entry);
            }

            if (entry.Level == level)
            {
                return;
            }

            entry.Level = level;
            RequestImmediateSave();
        }

        /// <summary>Total researched levels across every node (feature unlocks, analytics).</summary>
        public int GetTotalResearchLevels()
        {
            int total = 0;
            var levels = Research.Levels;
            for (int i = 0; i < levels.Count; i++)
            {
                total += levels[i] != null ? Mathf.Max(0, levels[i].Level) : 0;
            }

            return total;
        }

        private ResearchLevelSaveData FindResearch(string nodeId)
        {
            if (string.IsNullOrEmpty(nodeId))
            {
                return null;
            }

            var levels = Research.Levels;
            for (int i = 0; i < levels.Count; i++)
            {
                if (levels[i] != null && levels[i].NodeId == nodeId)
                {
                    return levels[i];
                }
            }

            return null;
        }
    }
}
