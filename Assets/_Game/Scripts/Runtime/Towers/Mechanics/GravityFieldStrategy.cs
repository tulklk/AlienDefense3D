using System;
using AlienDefense.Combat;
using AlienDefense.Enemies;
using UnityEngine;

namespace AlienDefense.Towers
{
    /// <summary>Singularity: each attack opens a mini black hole on the target (Largest Crowd). For FieldDuration it
    /// damages everything inside every FieldTick and keeps it heavily slowed (FieldStatus - weaker on bosses through
    /// EnemyStatusController's resistance). Kills inside feed it a little more time, up to FieldMaxExtend. No physics
    /// pull: enemies keep their path, they just crawl. One field per tower, reused.</summary>
    public sealed class GravityFieldStrategy : IAttackStrategy, ITickableAttack, IDisposable
    {
        private readonly TowerMechanicContext _context;
        private readonly TowerMechanics _mechanics;
        private readonly EnemyController[] _buffer = new EnemyController[64];
        private Vector3 _center;
        private float _remaining;
        private float _tickTimer;
        private float _tickDamage;
        private float _extended;
        private float _radius;

        public GravityFieldStrategy(TowerMechanicContext context)
        {
            _context = context;
            _mechanics = context.Mechanics;
            EnemyController.AnyResolved += HandleEnemyResolved;
        }

        public bool TryAttack(EnemyController target, DamageInfo damage, Transform firePoint, bool isFollowUpShot = false)
        {
            if (isFollowUpShot || target == null || !target.IsTargetable)
            {
                return false;
            }

            _center = target.transform.position;
            _radius = _mechanics.FieldRadius * (1f + _context.Perk(TowerPerkKind.FieldRadius));
            _remaining = _mechanics.FieldDuration;
            _extended = 0f;
            _tickTimer = 0f;
            _tickDamage = damage.Amount;
            _context.LastDamage = damage.Amount;
            _context.Visuals?.ShowField(_center, _radius, _mechanics.EffectColor, _mechanics.EffectColorSecondary, _remaining);
            if (_context.Visuals != null && firePoint != null)
            {
                _context.Visuals.PlayArc(firePoint.position, _center + Vector3.up * 0.4f, _mechanics.EffectColorSecondary, 0.12f, 0.25f);
            }

            _context.PlayAreaVfx(_mechanics.SpecialVfx, _center + Vector3.up * 0.3f, _radius / 2.5f);
            return true;
        }

        public void Tick(float deltaTime)
        {
            if (_remaining <= 0f)
            {
                return;
            }

            _remaining -= deltaTime;
            _tickTimer -= deltaTime;
            if (_tickTimer <= 0f)
            {
                _tickTimer += _mechanics.FieldTick;
                Pull();
            }

            if (_remaining <= 0f)
            {
                _context.Visuals?.HideField();
            }
        }

        private void Pull()
        {
            int count = EnemyQuery.CollectInRadius(_context.Enemies, _center, _radius, _buffer);
            int cap = _mechanics.MaxTargets > 0 ? _mechanics.MaxTargets : int.MaxValue;
            for (int i = 0; i < count; i++)
            {
                EnemyController enemy = _buffer[i];
                Vector3 p = enemy.AimPoint.position;
                if (i < cap)
                {
                    enemy.Damageable?.TryApplyDamage(_context.MakeDamage(_tickDamage * _context.TargetMultiplier(enemy), p, DamagePopupStyle.None));
                }

                if (_mechanics.FieldStatus != null)
                {
                    enemy.StatusController?.ApplyStatus(_mechanics.FieldStatus, _context.Tower);
                }

                _buffer[i] = null;
            }
        }

        private void HandleEnemyResolved(EnemyController enemy, EnemyResolveReason reason)
        {
            if (_remaining <= 0f || reason != EnemyResolveReason.Defeated || !EnemyQuery.WithinRadius(enemy, _center, _radius))
            {
                return;
            }

            float scale = 1f + _context.Perk(TowerPerkKind.FieldExtension);
            float cap = _mechanics.FieldMaxExtend * scale;
            float add = Mathf.Min(_mechanics.FieldExtendPerKill * scale, cap - _extended);
            if (add <= 0f)
            {
                return;
            }

            _extended += add;
            _remaining += add;
            _context.Visuals?.ExtendField(add);
        }

        public void Dispose()
        {
            EnemyController.AnyResolved -= HandleEnemyResolved;
        }
    }
}
