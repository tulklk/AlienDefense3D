using System;
using AlienDefense.Meta.Modifiers;
using UnityEngine;

namespace AlienDefense.Meta.Research
{
    /// <summary>Every research node plus the Research Center rules (MetaContentCatalog.Research).</summary>
    [CreateAssetMenu(fileName = "ResearchCatalog", menuName = "AlienDefense/Meta/Research Catalog")]
    public sealed class ResearchCatalog : ScriptableObject
    {
        [Serializable]
        public struct StatLabel
        {
            public MetaStat Stat;
            public string DisplayName;
        }

        [SerializeField]
        private ResearchNodeData[] _nodes = Array.Empty<ResearchNodeData>();

        [SerializeField]
        [Tooltip("BaseBuildingDefinition id of the Research Center plot.")]
        private string _centerBuildingId = "research_center";

        [SerializeField, Min(0)]
        [Tooltip("Each Research Center level opens this many more levels on every node (0 = no cap). Upgrading the " +
            "building is what lets research go further.")]
        private int _levelsPerCenterLevel = 7;

        [SerializeField]
        private StatLabel[] _statLabels = Array.Empty<StatLabel>();

        public ResearchNodeData[] Nodes => _nodes ?? Array.Empty<ResearchNodeData>();
        public string CenterBuildingId => _centerBuildingId;
        public int LevelsPerCenterLevel => Mathf.Max(0, _levelsPerCenterLevel);

        public string GetStatLabel(MetaStat stat)
        {
            if (_statLabels != null)
            {
                for (int i = 0; i < _statLabels.Length; i++)
                {
                    if (_statLabels[i].Stat == stat && !string.IsNullOrEmpty(_statLabels[i].DisplayName))
                    {
                        return _statLabels[i].DisplayName;
                    }
                }
            }

            return stat.ToString();
        }

        public ResearchNodeData Find(string id)
        {
            ResearchNodeData[] nodes = Nodes;
            for (int i = 0; i < nodes.Length; i++)
            {
                if (nodes[i] != null && nodes[i].Id == id)
                {
                    return nodes[i];
                }
            }

            return null;
        }
    }
}
