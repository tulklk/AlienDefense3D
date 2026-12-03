using System;
using AlienDefense.Meta.Modifiers;
using UnityEngine;

namespace AlienDefense.Meta.Research
{
    /// <summary>Research Center tabs. Serialized by number - append only.</summary>
    public enum ResearchCategory
    {
        Biology = 0,
        UfoTechnology = 1,
        DefenseTechnology = 2,
        ResourceTechnology = 3,
    }

    /// <summary>One material a level costs: amount(level) = round(BaseAmount x level ^ Exponent), only for levels
    /// >= FromLevel (lets a node add Mutant DNA / Boss Cores later in its track).</summary>
    [Serializable]
    public struct ResearchCost
    {
        [Tooltip("MetaItem id (zombie_dna, mutant_dna, boss_core, bio_sample, alien_tech, scrap...).")]
        public string ItemId;

        [Min(0)]
        public int BaseAmount;

        [Min(0f)]
        public float Exponent;

        [Min(1)]
        public int FromLevel;

        public int AmountFor(int level)
        {
            if (string.IsNullOrEmpty(ItemId) || BaseAmount <= 0 || level < Mathf.Max(1, FromLevel))
            {
                return 0;
            }

            return Mathf.Max(1, Mathf.RoundToInt(BaseAmount * Mathf.Pow(level, Exponent)));
        }
    }

    /// <summary>Another node that must reach a level first.</summary>
    [Serializable]
    public struct ResearchRequirement
    {
        public ResearchNodeData Node;

        [Min(1)]
        public int Level;
    }

    /// <summary>What each level gives. Total = ValuePerLevel x level (percent ops: 0.02 = +2% per level).</summary>
    [Serializable]
    public struct ResearchEffect
    {
        public MetaStat Stat;
        public ModifierOp Op;
        public float ValuePerLevel;
    }

    /// <summary>One research track in the Research Center (ScriptableObject, listed in ResearchCatalog).</summary>
    [CreateAssetMenu(fileName = "Research_", menuName = "AlienDefense/Meta/Research Node")]
    public sealed class ResearchNodeData : ScriptableObject
    {
        [SerializeField]
        private string _id;

        [SerializeField]
        private string _displayName;

        [SerializeField, TextArea(2, 4)]
        private string _description;

        [SerializeField]
        private Sprite _icon;

        [SerializeField]
        private ResearchCategory _category;

        [SerializeField, Min(1)]
        private int _maxLevel = 10;

        [SerializeField]
        private ResearchCost[] _costs = Array.Empty<ResearchCost>();

        [SerializeField, Min(0)]
        [Tooltip("Coins per level: CoinCostPerLevel x level.")]
        private int _coinCostPerLevel;

        [SerializeField]
        private ResearchRequirement[] _requirements = Array.Empty<ResearchRequirement>();

        [SerializeField, Min(0)]
        [Tooltip("Research Center level needed for the first level (the catalog also caps levels per center level).")]
        private int _requiredCenterLevel = 1;

        [SerializeField]
        private ResearchEffect[] _effects = Array.Empty<ResearchEffect>();

        public string Id => _id;
        public string DisplayName => _displayName;
        public string Description => _description;
        public Sprite Icon => _icon;
        public ResearchCategory Category => _category;
        public int MaxLevel => Mathf.Max(1, _maxLevel);
        public ResearchCost[] Costs => _costs ?? Array.Empty<ResearchCost>();
        public int CoinCostPerLevel => Mathf.Max(0, _coinCostPerLevel);
        public ResearchRequirement[] Requirements => _requirements ?? Array.Empty<ResearchRequirement>();
        public int RequiredCenterLevel => Mathf.Max(0, _requiredCenterLevel);
        public ResearchEffect[] Effects => _effects ?? Array.Empty<ResearchEffect>();
    }
}
