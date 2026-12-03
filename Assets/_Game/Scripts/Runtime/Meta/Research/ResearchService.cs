using System;
using System.Collections.Generic;
using AlienDefense.Base;
using AlienDefense.Meta.Modifiers;
using AlienDefense.Save;
using UnityEngine;

namespace AlienDefense.Meta.Research
{
    public enum ResearchState
    {
        Available,
        Maxed,

        /// <summary>The Research Center is not built / not high enough for the next level.</summary>
        CenterLocked,

        /// <summary>Another node must reach a level first.</summary>
        RequirementLocked,

        NotAffordable,
    }

    /// <summary>Result of <see cref="ResearchService.Evaluate"/> - everything a research card needs to draw.</summary>
    public readonly struct ResearchCheck
    {
        public readonly ResearchState State;
        public readonly int Level;
        public readonly int ReachableMax;
        public readonly string Reason;

        public ResearchCheck(ResearchState state, int level, int reachableMax, string reason)
        {
            State = state;
            Level = level;
            ReachableMax = reachableMax;
            Reason = reason;
        }
    }

    /// <summary>Research Center rules: levels (saved on the profile), costs (meta items + coins, spent all-or-nothing in
    /// one save), requirements (Research Center level, other nodes) and the permanent stat bonuses the levels give
    /// (IMetaModifierSource -> MetaModifierService). Research is instant; the Research Center level gates how far it
    /// can go (ResearchCatalog.LevelsPerCenterLevel).</summary>
    public sealed class ResearchService : IMetaModifierSource
    {
        public const string CoinsId = "coins";

        private readonly PlayerProfileService _profile;
        private readonly ResearchCatalog _catalog;
        private readonly BaseProgressionService _base;
        private readonly List<KeyValuePair<string, int>> _costBuffer = new List<KeyValuePair<string, int>>(4);

        public event Action ModifiersChanged;

        /// <summary>(node, new level) after a successful research.</summary>
        public event Action<ResearchNodeData, int> ResearchCompleted;

        public ResearchService(PlayerProfileService profile, ResearchCatalog catalog, BaseProgressionService baseProgression)
        {
            _profile = profile;
            _catalog = catalog;
            _base = baseProgression;
        }

        public ResearchCatalog Catalog => _catalog;

        public int GetLevel(ResearchNodeData node)
        {
            return node != null && _profile != null ? Mathf.Min(_profile.GetResearchLevel(node.Id), node.MaxLevel) : 0;
        }

        /// <summary>Research Center level (0 = not built yet).</summary>
        public int CenterLevel
        {
            get
            {
                if (_base == null || _catalog == null || string.IsNullOrEmpty(_catalog.CenterBuildingId))
                {
                    return 1; // no base system: research is not gated by the building
                }

                return Mathf.Max(0, _base.GetState(_catalog.CenterBuildingId).Level);
            }
        }

        /// <summary>Highest level this node can reach with the current Research Center level.</summary>
        public int GetReachableMax(ResearchNodeData node)
        {
            if (node == null)
            {
                return 0;
            }

            int perCenter = _catalog != null ? _catalog.LevelsPerCenterLevel : 0;
            return perCenter > 0 ? Mathf.Min(node.MaxLevel, CenterLevel * perCenter) : node.MaxLevel;
        }

        /// <summary>Fills <paramref name="into"/> with (item id or "coins", amount) for researching
        /// <paramref name="targetLevel"/>. Cleared first.</summary>
        public void GetCosts(ResearchNodeData node, int targetLevel, List<KeyValuePair<string, int>> into)
        {
            into.Clear();
            if (node == null || targetLevel <= 0)
            {
                return;
            }

            ResearchCost[] costs = node.Costs;
            for (int i = 0; i < costs.Length; i++)
            {
                int amount = costs[i].AmountFor(targetLevel);
                if (amount > 0)
                {
                    into.Add(new KeyValuePair<string, int>(costs[i].ItemId, amount));
                }
            }

            if (node.CoinCostPerLevel > 0)
            {
                into.Add(new KeyValuePair<string, int>(CoinsId, node.CoinCostPerLevel * targetLevel));
            }
        }

        public int GetOwned(string costId)
        {
            if (_profile == null)
            {
                return 0;
            }

            return costId == CoinsId ? _profile.MetaCurrency : _profile.GetItemAmount(costId);
        }

        public ResearchCheck Evaluate(ResearchNodeData node)
        {
            int level = GetLevel(node);
            if (node == null || _profile == null)
            {
                return new ResearchCheck(ResearchState.RequirementLocked, level, 0, "Unavailable");
            }

            int reachable = GetReachableMax(node);
            if (level >= node.MaxLevel)
            {
                return new ResearchCheck(ResearchState.Maxed, level, reachable, "MAX");
            }

            int center = CenterLevel;
            if (center < node.RequiredCenterLevel || level >= reachable)
            {
                int needed = Mathf.Max(node.RequiredCenterLevel, NextCenterLevelFor(level + 1));
                return new ResearchCheck(ResearchState.CenterLocked, level, reachable, $"Research Center Lv {needed}");
            }

            ResearchRequirement[] requirements = node.Requirements;
            for (int i = 0; i < requirements.Length; i++)
            {
                ResearchRequirement requirement = requirements[i];
                if (requirement.Node != null && GetLevel(requirement.Node) < requirement.Level)
                {
                    return new ResearchCheck(ResearchState.RequirementLocked, level, reachable,
                        $"{requirement.Node.DisplayName} Lv {requirement.Level}");
                }
            }

            GetCosts(node, level + 1, _costBuffer);
            for (int i = 0; i < _costBuffer.Count; i++)
            {
                if (GetOwned(_costBuffer[i].Key) < _costBuffer[i].Value)
                {
                    return new ResearchCheck(ResearchState.NotAffordable, level, reachable, "Not enough resources");
                }
            }

            return new ResearchCheck(ResearchState.Available, level, reachable, string.Empty);
        }

        /// <summary>Spends the next level's cost (all or nothing, one save) and raises the level.</summary>
        public bool TryResearch(ResearchNodeData node)
        {
            if (Evaluate(node).State != ResearchState.Available)
            {
                return false;
            }

            int target = GetLevel(node) + 1;
            GetCosts(node, target, _costBuffer);

            _profile.BeginBatch();
            try
            {
                for (int i = 0; i < _costBuffer.Count; i++)
                {
                    string id = _costBuffer[i].Key;
                    int amount = _costBuffer[i].Value;
                    bool spent = id == CoinsId ? _profile.TrySpendMetaCurrency(amount) : _profile.TrySpendItem(id, amount);
                    if (!spent)
                    {
                        // Evaluate checked every line, so this only happens if something changed in between.
                        Debug.LogError($"[ResearchService] Could not spend {amount} {id} for {node.Id}; research aborted.");
                        return false;
                    }
                }

                _profile.SetResearchLevel(node.Id, target);
            }
            finally
            {
                _profile.EndBatch();
            }

            ResearchCompleted?.Invoke(node, target);
            ModifiersChanged?.Invoke();
            return true;
        }

        /// <summary>Total value of one effect at a level (ValuePerLevel x level).</summary>
        public static float EffectValue(ResearchEffect effect, int level) => effect.ValuePerLevel * Mathf.Max(0, level);

        public void CollectModifiers(List<StatModifier> into)
        {
            if (_catalog == null)
            {
                return;
            }

            ResearchNodeData[] nodes = _catalog.Nodes;
            for (int i = 0; i < nodes.Length; i++)
            {
                ResearchNodeData node = nodes[i];
                int level = GetLevel(node);
                if (level <= 0)
                {
                    continue;
                }

                ResearchEffect[] effects = node.Effects;
                for (int e = 0; e < effects.Length; e++)
                {
                    into.Add(new StatModifier(effects[e].Stat, effects[e].Op, EffectValue(effects[e], level)));
                }
            }
        }

        /// <summary>True when at least one node can be researched right now (red dot on the Research Center).</summary>
        public bool HasAvailableResearch()
        {
            if (_catalog == null)
            {
                return false;
            }

            ResearchNodeData[] nodes = _catalog.Nodes;
            for (int i = 0; i < nodes.Length; i++)
            {
                if (nodes[i] != null && Evaluate(nodes[i]).State == ResearchState.Available)
                {
                    return true;
                }
            }

            return false;
        }

        private int NextCenterLevelFor(int targetLevel)
        {
            int perCenter = _catalog != null ? _catalog.LevelsPerCenterLevel : 0;
            return perCenter > 0 ? Mathf.CeilToInt(targetLevel / (float)perCenter) : 1;
        }
    }
}
