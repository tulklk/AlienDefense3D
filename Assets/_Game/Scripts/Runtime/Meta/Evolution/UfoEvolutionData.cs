using System;
using AlienDefense.Meta.Modifiers;
using UnityEngine;

namespace AlienDefense.Meta.Evolution
{
    /// <summary>Evolution paths. Serialized by number - append only.</summary>
    public enum UfoEvolutionBranch
    {
        /// <summary>MK-I -> MK-II -> MK-III, shared by everyone.</summary>
        Core = 0,

        /// <summary>Faster captures, boss focus.</summary>
        Hunter = 1,

        /// <summary>More DNA / samples / scrap / coins.</summary>
        Collector = 2,

        /// <summary>Stronger towers, boss damage.</summary>
        Warship = 3,
    }

    /// <summary>One material an evolution costs (MetaItem id + amount).</summary>
    [Serializable]
    public struct EvolutionCost
    {
        [Tooltip("MetaItem id (zombie_dna, mutant_dna, boss_core, bio_sample, alien_tech, scrap...).")]
        public string ItemId;

        [Min(0)]
        public int Amount;
    }

    /// <summary>One UFO evolution stage (ScriptableObject, listed in UfoEvolutionCatalog). Reaching it spends its
    /// cost once; its modifiers then stay for good and stack with every earlier stage on the path. Branches
    /// (Hunter / Collector / Warship) are exclusive: the first one evolved is the UFO's path.</summary>
    [CreateAssetMenu(fileName = "UfoEvolution_", menuName = "AlienDefense/Meta/UFO Evolution")]
    public sealed class UfoEvolutionData : ScriptableObject
    {
        [SerializeField]
        private string _id;

        [SerializeField]
        private string _displayName;

        [SerializeField, TextArea(2, 4)]
        private string _description;

        [SerializeField]
        private Sprite _previewSprite;

        [SerializeField]
        private UfoEvolutionBranch _branch;

        [SerializeField, Min(1)]
        [Tooltip("1 = MK-I, 2 = MK-II, 3 = MK-III, 4 = branch.")]
        private int _tier = 1;

        [SerializeField]
        [Tooltip("Stage that must be reached first. Empty only for the starting stage.")]
        private UfoEvolutionData _previous;

        [SerializeField, Min(1)]
        private int _requiredPlayerLevel = 1;

        [SerializeField]
        private EvolutionCost[] _costs = Array.Empty<EvolutionCost>();

        [SerializeField, Min(0)]
        private int _coinCost;

        [SerializeField]
        [Tooltip("Permanent bonuses this stage adds (on top of the earlier stages). Percent ops: 0.05 = +5%.")]
        private StatModifier[] _modifiers = Array.Empty<StatModifier>();

        [Header("Visual")]
        [SerializeField]
        [Tooltip("Optional full model replacement. Empty = keep the base UFO model.")]
        private GameObject _modelPrefab;

        [SerializeField]
        [Tooltip("Optional extra parts (rings, fins, cannons) added on top of the UFO model, sized to it.")]
        private GameObject _accentPrefab;

        [SerializeField, Min(0.5f)]
        [Tooltip("Model scale relative to the base UFO.")]
        private float _visualScale = 1f;

        [SerializeField]
        [Tooltip("Optional beam effect slot for this stage (not used by the current beam yet).")]
        private GameObject _beamVfx;

        [Header("Skill")]
        [SerializeField]
        private string _skillName;

        [SerializeField, TextArea(2, 3)]
        [Tooltip("Branch active skill text. The skill itself is a later sub-phase.")]
        private string _skillDescription;

        public string Id => _id;
        public string DisplayName => string.IsNullOrEmpty(_displayName) ? _id : _displayName;
        public string Description => _description;
        public Sprite PreviewSprite => _previewSprite;
        public UfoEvolutionBranch Branch => _branch;
        public int Tier => Mathf.Max(1, _tier);
        public UfoEvolutionData Previous => _previous;
        public int RequiredPlayerLevel => Mathf.Max(1, _requiredPlayerLevel);
        public EvolutionCost[] Costs => _costs ?? Array.Empty<EvolutionCost>();
        public int CoinCost => Mathf.Max(0, _coinCost);
        public StatModifier[] Modifiers => _modifiers ?? Array.Empty<StatModifier>();
        public GameObject ModelPrefab => _modelPrefab;
        public GameObject AccentPrefab => _accentPrefab;
        public float VisualScale => Mathf.Max(0.5f, _visualScale);
        public GameObject BeamVfx => _beamVfx;
        public string SkillName => _skillName;
        public string SkillDescription => _skillDescription;
        public bool IsBranch => _branch != UfoEvolutionBranch.Core;

#if UNITY_EDITOR
        public void EditorSetup(string id, string displayName, string description, Sprite preview, UfoEvolutionBranch branch,
            int tier, UfoEvolutionData previous, int requiredPlayerLevel, EvolutionCost[] costs, int coinCost,
            StatModifier[] modifiers, GameObject accentPrefab, float visualScale, string skillName, string skillDescription)
        {
            _id = id;
            _displayName = displayName;
            _description = description;
            _previewSprite = preview;
            _branch = branch;
            _tier = tier;
            _previous = previous;
            _requiredPlayerLevel = requiredPlayerLevel;
            _costs = costs;
            _coinCost = coinCost;
            _modifiers = modifiers;
            _accentPrefab = accentPrefab;
            _visualScale = visualScale;
            _skillName = skillName;
            _skillDescription = skillDescription;
        }
#endif
    }
}
