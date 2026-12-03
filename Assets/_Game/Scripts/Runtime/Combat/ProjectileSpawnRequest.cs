using UnityEngine;

namespace AlienDefense.Combat
{
    /// <summary>Everything ProjectileFactory needs to spawn and initialize one projectile.</summary>
    public readonly struct ProjectileSpawnRequest
    {
        public readonly Vector3 SpawnPosition;
        public readonly Quaternion SpawnRotation;
        public readonly CombatTargetHandle Target;
        public readonly DamageInfo Damage;
        public readonly StatusEffectDefinition StatusEffectOnHit;
        public readonly AreaDamageResolver AreaDamageResolver;
        public readonly float SplashRadius;

        /// <summary>0 = the splash deals Damage to everything in range (and there is no separate direct hit).
        /// Above 0 = the target takes Damage directly and everything else in SplashRadius takes this amount.</summary>
        public readonly float SplashDamage;

        /// <summary>Optional: told about the hit after it resolved (see IProjectileHitHandler).</summary>
        public readonly IProjectileHitHandler HitHandler;
        public readonly int HitTag;

        public ProjectileSpawnRequest(
            Vector3 spawnPosition,
            Quaternion spawnRotation,
            CombatTargetHandle target,
            DamageInfo damage,
            StatusEffectDefinition statusEffectOnHit = null,
            AreaDamageResolver areaDamageResolver = null,
            float splashRadius = 0f,
            float splashDamage = 0f,
            IProjectileHitHandler hitHandler = null,
            int hitTag = 0)
        {
            HitHandler = hitHandler;
            HitTag = hitTag;
            SpawnPosition = spawnPosition;
            SpawnRotation = spawnRotation;
            Target = target;
            Damage = damage;
            StatusEffectOnHit = statusEffectOnHit;
            AreaDamageResolver = areaDamageResolver;
            SplashRadius = splashRadius;
            SplashDamage = splashDamage;
        }
    }
}
