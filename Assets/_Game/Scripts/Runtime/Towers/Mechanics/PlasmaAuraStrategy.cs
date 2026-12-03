using AlienDefense.Combat;
using AlienDefense.Enemies;
using UnityEngine;

namespace AlienDefense.Towers
{
    /// <summary>Plasma Reactor: every attack (a 0.5 s tick) burns everything within range of the tower - no projectile,
    /// no target choice. Each enemy burned adds 1 energy; at PulseEnergy (and off cooldown) the reactor fires a Plasma
    /// Pulse for PulseDamageMultiplier x the tick damage (slowing too with the PulseSlow perk). One registry pass per
    /// tick (2-10 per second, never per frame), nothing allocated.</summary>
    public sealed class PlasmaAuraStrategy : IAttackStrategy, ITickableAttack, IMechanicRefresh
    {
        private readonly TowerMechanicContext _context;
        private readonly TowerMechanics _mechanics;
        private readonly EnemyController[] _buffer = new EnemyController[64];
        private float _energy;
        private float _cooldown;
        private float _shownRadius = -1f;

        public PlasmaAuraStrategy(TowerMechanicContext context)
        {
            _context = context;
            _mechanics = context.Mechanics;
        }

        public void Refresh()
        {
            _shownRadius = -1f;
        }

        public bool TryAttack(EnemyController target, DamageInfo damage, Transform firePoint, bool isFollowUpShot = false)
        {
            if (isFollowUpShot)
            {
                return false;
            }

            Vector3 center = _context.Tower.transform.position;
            float radius = _context.Range;
            ShowRing(radius);
            _context.LastDamage = damage.Amount;
            int count = EnemyQuery.CollectInRadius(_context.Enemies, center, radius, _buffer);
            if (_mechanics.MaxTargets > 0 && count > _mechanics.MaxTargets)
            {
                ClearBuffer(count, _mechanics.MaxTargets);
                count = _mechanics.MaxTargets;
            }

            for (int i = 0; i < count; i++)
            {
                Vector3 p = _buffer[i].AimPoint.position;
                _buffer[i].Damageable?.TryApplyDamage(_context.MakeDamage(damage.Amount, p, DamagePopupStyle.None));
            }

            _energy += count;
            if (_energy >= _mechanics.PulseEnergy && _cooldown <= 0f && _mechanics.PulseEnergy > 0f)
            {
                Pulse(center, radius, damage.Amount * _mechanics.PulseDamageMultiplier, count);
            }

            ClearBuffer(count);
            return count > 0;
        }

        private void Pulse(Vector3 center, float radius, float amount, int count)
        {
            _energy = 0f;
            _cooldown = Mathf.Max(0.5f, _mechanics.PulseCooldown - _context.Perk(TowerPerkKind.PulseCooldown));
            bool slow = _mechanics.PulseStatus != null && _context.HasPerk(TowerPerkKind.PulseSlow);
            for (int i = 0; i < count; i++)
            {
                EnemyController enemy = _buffer[i];
                if (enemy == null || !enemy.IsTargetable)
                {
                    continue;
                }

                enemy.Damageable?.TryApplyDamage(_context.MakeDamage(amount, enemy.AimPoint.position));
                if (slow)
                {
                    enemy.StatusController?.ApplyStatus(_mechanics.PulseStatus, _context.Tower);
                }
            }

            _context.Visuals?.PlayPulse(radius, _mechanics.EffectColorSecondary);
            _context.PlayVfx(_mechanics.SpecialVfx, center + Vector3.up * 0.6f, 1.3f);
        }

        public void Tick(float deltaTime)
        {
            if (_cooldown > 0f)
            {
                _cooldown -= deltaTime;
            }

            if (_shownRadius < 0f && _context.Range > 0f)
            {
                ShowRing(_context.Range);
            }
        }

        private void ShowRing(float radius)
        {
            if (Mathf.Abs(radius - _shownRadius) < 0.01f || _context.Visuals == null)
            {
                return;
            }

            _shownRadius = radius;
            _context.Visuals.ShowAura(radius, _mechanics.EffectColor);
        }

        private void ClearBuffer(int count, int from = 0)
        {
            for (int i = from; i < count; i++)
            {
                _buffer[i] = null;
            }
        }
    }
}
