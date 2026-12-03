using System;
using AlienDefense.Combat;
using AlienDefense.Enemies;
using UnityEngine;

namespace AlienDefense.Towers
{
    /// <summary>Projectile towers with a signature: a shot cycle (Pumpkin's Soul Burst, Omega's beam / burst / blast),
    /// splash with an area status, on-hit effects (Cryo chill + freeze chance, Bloom seed), a boss bonus (Quantum
    /// Missile), a burst rhythm (Gatling heat) and seed explosions when a seeded enemy dies. The projectile does the
    /// normal hit; everything extra runs in OnProjectileHit. Pooled projectiles, no per-shot allocation.</summary>
    public sealed class MechanicProjectileStrategy : IAttackStrategy, IProjectileHitHandler, IAttackRhythm, IMechanicRefresh, IDisposable
    {
        private const int SpecialFlag = 1 << 8;
        private const int EmpoweredFlag = 1 << 9;

        private readonly TowerMechanicContext _context;
        private readonly TowerMechanics _mechanics;
        private readonly ProjectileDefinition _projectile;
        private readonly EnemyController[] _buffer = new EnemyController[48];
        private TowerShotStep[] _cycle = Array.Empty<TowerShotStep>();
        private int _cycleIndex;
        private int _specialCount;
        private int _burstCount;
        private bool _subscribed;

        public MechanicProjectileStrategy(TowerMechanicContext context, ProjectileDefinition projectile)
        {
            _context = context;
            _mechanics = context.Mechanics;
            _projectile = projectile;
            Refresh();
            if (_mechanics.DotStatus != null && _mechanics.DeathBurstFraction > 0f)
            {
                EnemyController.AnyResolved += HandleEnemyResolved;
                _subscribed = true;
            }
        }

        /// <summary>Rebuilds the effective cycle: the CycleShorter perk drops normal shots before the special.</summary>
        public void Refresh()
        {
            TowerShotStep[] source = _mechanics.Cycle ?? Array.Empty<TowerShotStep>();
            int drop = Mathf.RoundToInt(_context.Perk(TowerPerkKind.CycleShorter));
            int normals = 0;
            for (int i = 0; i < source.Length; i++)
            {
                if (!source[i].Special)
                {
                    normals++;
                }
            }

            drop = Mathf.Clamp(drop, 0, Mathf.Max(0, normals - 1));
            _cycle = new TowerShotStep[source.Length - drop];
            int skipped = 0;
            int write = 0;
            for (int i = 0; i < source.Length; i++)
            {
                if (!source[i].Special && skipped < drop)
                {
                    skipped++;
                    continue;
                }

                _cycle[write++] = source[i];
            }

            _cycleIndex = 0;
        }

        public bool TryAttack(EnemyController target, DamageInfo damage, Transform firePoint, bool isFollowUpShot = false)
        {
            if (target == null || !target.IsTargetable || firePoint == null || _context.Projectiles == null)
            {
                return false;
            }

            int stepIndex = _cycle.Length > 0 ? _cycleIndex % _cycle.Length : -1;
            TowerShotStep step = stepIndex >= 0 ? _cycle[stepIndex] : default;
            float stepDamage = stepIndex >= 0 ? step.DamageMultiplier : 1f;
            float stepRadius = stepIndex >= 0 ? step.RadiusMultiplier : 1f;
            bool special = stepIndex >= 0 && step.Special;
            bool empowered = false;
            if (special)
            {
                stepRadius *= 1f + _context.Perk(TowerPerkKind.SpecialRadius);
                float empower = _context.Perk(TowerPerkKind.EmpoweredSpecial);
                empowered = empower > 0f && (_specialCount + 1) % 3 == 0;
                if (empowered)
                {
                    stepDamage *= 1f + empower;
                }
            }

            float amount = damage.Amount * stepDamage * _context.TargetMultiplier(target);
            float radius = _mechanics.SplashRadius * stepRadius;
            DamageInfo info = damage.WithAmount(amount, _mechanics.DamageType);
            int tag = Mathf.Max(0, stepIndex) | (special ? SpecialFlag : 0) | (empowered ? EmpoweredFlag : 0);
            var request = new ProjectileSpawnRequest(firePoint.position, firePoint.rotation, new CombatTargetHandle(target), info,
                null,
                radius > 0f ? _context.Area : null,
                radius,
                radius > 0f && _mechanics.SplashFraction > 0f ? amount * _mechanics.SplashFraction : 0f,
                this,
                tag);
            ProjectileDefinition projectile = special && step.Projectile != null ? step.Projectile
                : stepIndex >= 0 && step.Projectile != null ? step.Projectile : _projectile;
            if (_context.Projectiles.Spawn(projectile, request) == null)
            {
                return false;
            }

            if (!isFollowUpShot)
            {
                _context.LastDamage = damage.Amount;
                if (_cycle.Length > 0)
                {
                    _cycleIndex = (_cycleIndex + 1) % _cycle.Length;
                }

                if (special)
                {
                    _specialCount++;
                }

                _burstCount++;
            }

            return true;
        }

        public void OnProjectileHit(int tag, CombatTargetHandle target, Vector3 position, DamageInfo damage)
        {
            int stepIndex = tag & 0xFF;
            bool special = (tag & SpecialFlag) != 0;
            TowerShotStep step = _cycle.Length > 0 && stepIndex < _cycle.Length ? _cycle[stepIndex] : default;
            float radius = _mechanics.SplashRadius * (_cycle.Length > 0 ? step.RadiusMultiplier : 1f);
            if (special)
            {
                radius *= 1f + _context.Perk(TowerPerkKind.SpecialRadius);
                _context.PlayAreaVfx(_mechanics.SpecialVfx, position, Mathf.Max(1f, radius / Mathf.Max(0.5f, _mechanics.SplashRadius)));
            }

            GameObject source = _context.Tower;
            if (radius > 0f && _mechanics.AreaStatus != null)
            {
                int count = EnemyQuery.CollectInRadius(_context.Enemies, position, radius, _buffer);
                for (int i = 0; i < count; i++)
                {
                    _buffer[i].StatusController?.ApplyStatus(_mechanics.AreaStatus, source);
                    _buffer[i] = null;
                }
            }

            float secondary = _context.Perk(TowerPerkKind.SecondaryExplosion);
            if (secondary > 0f && radius > 0f && _context.Area != null)
            {
                float splash = damage.Amount * Mathf.Max(0.2f, _mechanics.SplashFraction) * secondary;
                _context.Area.ResolveSplash(position, radius * 1.5f, _context.MakeDamage(splash, position));
                _context.PlayAreaVfx(_mechanics.SpecialVfx, position, radius * 1.5f / Mathf.Max(0.5f, _mechanics.SplashRadius)); // ring = the real 1.5x splash
            }

            if (!target.IsValid || target.StatusController == null)
            {
                return;
            }

            IStatusApplicable status = target.StatusController;
            if (_mechanics.HitStatus != null)
            {
                status.ApplyStatus(_mechanics.HitStatus, source);
            }

            if (_cycle.Length > 0 && step.Status != null)
            {
                status.ApplyStatus(step.Status, source);
            }

            if (_mechanics.FreezeStatus != null && _mechanics.FreezeChance > 0f && UnityEngine.Random.value < _mechanics.FreezeChance)
            {
                StatusEffectDefinition freeze = _mechanics.MasteryFreezeStatus != null && _context.HasPerk(TowerPerkKind.FrozenVulnerability)
                    ? _mechanics.MasteryFreezeStatus : _mechanics.FreezeStatus;
                status.ApplyStatus(freeze, source, -1f, _context.Perk(TowerPerkKind.FreezeDuration));
            }

            if (_mechanics.DotStatus != null && _mechanics.DotFractionPerTick > 0f)
            {
                status.ApplyStatus(_mechanics.DotStatus, source, damage.Amount * _mechanics.DotFractionPerTick, 0f);
            }
        }

        public float ConsumeExtraDelay()
        {
            if (_mechanics.BurstShots <= 0)
            {
                return 0f;
            }

            int shots = Mathf.RoundToInt(_mechanics.BurstShots * (1f + _context.Perk(TowerPerkKind.BurstShots)));
            if (_burstCount < shots)
            {
                return 0f;
            }

            _burstCount = 0;
            return _mechanics.BurstCooldown * Mathf.Max(0f, 1f - _context.Perk(TowerPerkKind.BurstCooldown));
        }

        /// <summary>Bloom: a seeded enemy that dies bursts, hurting what stands around it; with the SeedSpread perk
        /// the nearest neighbour inherits a seed (one that cannot spread again).</summary>
        private void HandleEnemyResolved(EnemyController enemy, EnemyResolveReason reason)
        {
            if (reason != EnemyResolveReason.Defeated || enemy == null || enemy.StatusController == null || _context.Tower == null)
            {
                return;
            }

            GameObject source = _context.Tower;
            bool seeded = enemy.StatusController.HasStatusFrom(_mechanics.DotStatus, source);
            bool spreadSeed = !seeded && _mechanics.DotSpreadStatus != null && enemy.StatusController.HasStatusFrom(_mechanics.DotSpreadStatus, source);
            if (!seeded && !spreadSeed)
            {
                return;
            }

            Vector3 position = enemy.AimPoint.position;
            float burst = _context.LastDamage * _mechanics.DeathBurstFraction * (1f + _context.Perk(TowerPerkKind.DeathBurst));
            _context.Area?.ResolveSplash(position, _mechanics.DeathBurstRadius, _context.MakeDamage(burst, position));
            _context.PlayAreaVfx(_mechanics.SpecialVfx, position, 1.2f);

            if (seeded && _mechanics.DotSpreadStatus != null && _context.HasPerk(TowerPerkKind.SeedSpread))
            {
                _buffer[0] = enemy;
                EnemyController next = EnemyQuery.NearestExcluding(_context.Enemies, position, _mechanics.DeathBurstRadius * 1.5f, _buffer, 1);
                _buffer[0] = null;
                next?.StatusController?.ApplyStatus(_mechanics.DotSpreadStatus, source, _context.LastDamage * _mechanics.DotFractionPerTick, 0f);
            }
        }

        public void Dispose()
        {
            if (_subscribed)
            {
                EnemyController.AnyResolved -= HandleEnemyResolved;
                _subscribed = false;
            }
        }
    }
}
