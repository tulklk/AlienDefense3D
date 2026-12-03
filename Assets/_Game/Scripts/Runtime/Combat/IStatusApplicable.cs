using UnityEngine;

namespace AlienDefense.Combat
{
    /// <summary>Anything that can receive a status effect. Kept in Combat (not Enemies) so ICombatTarget never
    /// creates a Combat-to-Enemies dependency; EnemyStatusController is the only implementer.</summary>
    public interface IStatusApplicable
    {
        void ApplyStatus(StatusEffectDefinition definition, GameObject source = null);

        /// <summary>Same, with the applier's own magnitude (below 0 = the definition's) and extra seconds on top of
        /// the definition's duration - e.g. a Bloom seed whose tick damage follows the tower's shot damage.</summary>
        void ApplyStatus(StatusEffectDefinition definition, GameObject source, float magnitudeOverride, float extraDuration);

        /// <summary>True while <paramref name="definition"/> is active and was last applied by
        /// <paramref name="source"/> (null source = applied by anyone).</summary>
        bool HasStatusFrom(StatusEffectDefinition definition, GameObject source);

        /// <summary>True while a Stun holds the target (movement fully stopped).</summary>
        bool IsStunned { get; }
    }
}
