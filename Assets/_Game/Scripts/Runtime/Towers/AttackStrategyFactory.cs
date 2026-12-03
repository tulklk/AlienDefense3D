using AlienDefense.Combat;
using UnityEngine;

namespace AlienDefense.Towers
{
    /// <summary>Creates the IAttackStrategy instance matching a TowerDefinition: its mechanic (the collection
    /// towers) when it has one, otherwise the classic AttackBehavior (Blaster / Frost / Mortar, unchanged).</summary>
    public static class AttackStrategyFactory
    {
        public static IAttackStrategy Create(TowerDefinition definition, ProjectileFactory projectileFactory, AreaDamageResolver areaDamageResolver)
        {
            return Create(definition, projectileFactory, areaDamageResolver, null);
        }

        public static IAttackStrategy Create(TowerDefinition definition, ProjectileFactory projectileFactory,
            AreaDamageResolver areaDamageResolver, TowerMechanicContext context)
        {
            TowerMechanics mechanics = definition.Mechanics;
            if (context != null && mechanics != null && mechanics.IsActive)
            {
                switch (mechanics.Kind)
                {
                    case TowerMechanicKind.Projectile:
                        return new MechanicProjectileStrategy(context, definition.ProjectileDefinition);
                    case TowerMechanicKind.Chain:
                        return new ChainLightningStrategy(context);
                    case TowerMechanicKind.Aura:
                        return new PlasmaAuraStrategy(context);
                    case TowerMechanicKind.Field:
                        return new GravityFieldStrategy(context);
                }
            }

            switch (definition.AttackBehavior)
            {
                case TowerAttackBehavior.Standard:
                    return new ProjectileAttackStrategy(projectileFactory, definition.ProjectileDefinition);
                case TowerAttackBehavior.Status:
                    return new StatusProjectileAttackStrategy(projectileFactory, definition.ProjectileDefinition, definition.StatusEffectOnHit);
                case TowerAttackBehavior.Splash:
                    return new SplashAttackStrategy(projectileFactory, definition.ProjectileDefinition, areaDamageResolver, definition.SplashRadius);
                default:
                    Debug.LogError($"[AttackStrategyFactory] Unhandled TowerAttackBehavior '{definition.AttackBehavior}'; defaulting to ProjectileAttackStrategy.");
                    return new ProjectileAttackStrategy(projectileFactory, definition.ProjectileDefinition);
            }
        }
    }
}
