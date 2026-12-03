using System;
using System.Collections.Generic;

namespace AlienDefense.Meta.Modifiers
{
    /// <summary>Account-wide stats that permanent progression (Research, later UFO evolution, crew) can raise.
    /// Serialized by number in ScriptableObjects - append only, never renumber.</summary>
    public enum MetaStat
    {
        CaptureSpeed = 0,
        BeamRadius = 1,
        DnaYield = 2,
        BioSampleYield = 3,
        ScrapYield = 4,
        TowerDamage = 5,
        CoinBonus = 6,

        /// <summary>UFO move speed in levels (phase 3 evolutions).</summary>
        MoveSpeed = 7,

        /// <summary>Damage taken by mini bosses and final bosses (phase 3 evolutions).</summary>
        BossDamage = 8,
    }

    /// <summary>How a modifier combines. Final multiplier for a stat:
    /// (1 + sum of PercentAdd, capped) x product of (1 + PercentMultiply). Flat is reported separately (GetFlat) for
    /// stats that are counts rather than rates.</summary>
    public enum ModifierOp
    {
        Flat = 0,
        PercentAdd = 1,
        PercentMultiply = 2,
    }

    [Serializable]
    public struct StatModifier
    {
        public MetaStat Stat;
        public ModifierOp Op;

        /// <summary>Percent ops use fractions: 0.02 = +2%.</summary>
        public float Value;

        public StatModifier(MetaStat stat, ModifierOp op, float value)
        {
            Stat = stat;
            Op = op;
            Value = value;
        }
    }

    /// <summary>Upper bound on the total PercentAdd bonus a stat can reach from all sources together, so stacking
    /// research + crew + evolution can never run away.</summary>
    [Serializable]
    public struct StatCap
    {
        public MetaStat Stat;

        /// <summary>0.5 = at most +50% from PercentAdd modifiers.</summary>
        public float MaxPercentBonus;
    }

    /// <summary>Anything that grants permanent modifiers (ResearchService now; crew, UFO evolution later).</summary>
    public interface IMetaModifierSource
    {
        /// <summary>Raised when this source's modifiers changed (research completed, crew reassigned...).</summary>
        event Action ModifiersChanged;

        void CollectModifiers(List<StatModifier> into);
    }
}
