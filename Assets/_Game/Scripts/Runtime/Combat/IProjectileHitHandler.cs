using UnityEngine;

namespace AlienDefense.Combat
{
    /// <summary>Optional callback a projectile makes after its normal hit (damage, splash, status) has resolved - lets
    /// a tower add its own on-hit mechanics (freeze chance, a damage-over-time seed, a slow on everything in the blast)
    /// without the projectile knowing about them. <paramref name="tag"/> is whatever the shooter passed in the spawn
    /// request (e.g. which step of a shot cycle fired it). The target may already be dead: check IsValid.</summary>
    public interface IProjectileHitHandler
    {
        void OnProjectileHit(int tag, CombatTargetHandle target, Vector3 position, DamageInfo damage);
    }
}
