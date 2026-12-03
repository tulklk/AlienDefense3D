using System;
using AlienDefense.Combat;
using AlienDefense.Enemies;
using UnityEngine;

namespace AlienDefense.Towers
{
    /// <summary>Instant lightning: the target takes the hit, then the bolt jumps to the nearest enemy not hit yet
    /// within ChainRange, each jump dealing its ChainMultipliers share. Storm Coil = many jumps + Overcharge; Arc
    /// Tesla = one strong arc + a Supercharged special every few attacks (shot cycle, stun). Damage lands at once
    /// (no projectile); the arcs are pooled lines on the tower. No allocation per attack.</summary>
    public sealed class ChainLightningStrategy : IAttackStrategy, IMechanicRefresh
    {
        private const int MaxJumps = 8;

        private readonly TowerMechanicContext _context;
        private readonly TowerMechanics _mechanics;
        private readonly EnemyController[] _hit = new EnemyController[MaxJumps + 1];
        private TowerShotStep[] _cycle = Array.Empty<TowerShotStep>();
        private int _cycleIndex;

        public ChainLightningStrategy(TowerMechanicContext context)
        {
            _context = context;
            _mechanics = context.Mechanics;
            Refresh();
        }

        public void Refresh()
        {
            TowerShotStep[] source = _mechanics.Cycle ?? Array.Empty<TowerShotStep>();
            int drop = Mathf.Clamp(Mathf.RoundToInt(_context.Perk(TowerPerkKind.CycleShorter)), 0, Mathf.Max(0, source.Length - 1));
            _cycle = new TowerShotStep[source.Length - drop];
            int write = 0;
            int skipped = 0;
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
            if (target == null || !target.IsTargetable || firePoint == null)
            {
                return false;
            }

            TowerShotStep step = _cycle.Length > 0 ? _cycle[_cycleIndex % _cycle.Length] : default;
            bool special = _cycle.Length > 0 && step.Special;
            float stepDamage = _cycle.Length > 0 ? step.DamageMultiplier : 1f;
            _context.LastDamage = damage.Amount;

            bool overcharged = _mechanics.OverchargeChance > 0f && UnityEngine.Random.value < _mechanics.OverchargeChance;
            int targets = _mechanics.ChainTargets + Mathf.RoundToInt(_context.Perk(TowerPerkKind.ChainTargets));
            if (overcharged)
            {
                targets++;
            }

            if (special)
            {
                targets += Mathf.RoundToInt(_context.Perk(TowerPerkKind.SpecialChains));
            }

            targets = Mathf.Clamp(targets, 1, MaxJumps + 1);
            float jumpBonus = overcharged ? 1f + _mechanics.OverchargeBonus : 1f;
            Color color = special || overcharged ? Color.Lerp(_mechanics.EffectColor, Color.white, 0.55f) : _mechanics.EffectColor;
            float width = (special || overcharged ? 0.16f : 0.09f) * _context.VisualScale;

            // Primary target.
            float primary = damage.Amount * stepDamage * _context.TargetMultiplier(target);
            Strike(target, primary, firePoint.position, color, width);
            if (special && step.Status != null)
            {
                target.StatusController?.ApplyStatus(step.Status, _context.Tower);
            }

            if (special)
            {
                _context.PlayVfx(_mechanics.SpecialVfx, target.AimPoint.position, 1.2f);
            }

            _hit[0] = target;
            int hitCount = 1;
            Vector3 from = target.AimPoint.position;
            float finalBonus = _context.Perk(TowerPerkKind.FinalChainBonus);
            for (int jump = 1; jump < targets; jump++)
            {
                EnemyController next = EnemyQuery.NearestExcluding(_context.Enemies, from, _mechanics.ChainRange, _hit, hitCount);
                if (next == null)
                {
                    break;
                }

                float share = JumpShare(jump - 1) * jumpBonus;
                if (jump == targets - 1 && finalBonus > 0f)
                {
                    share *= 1f + finalBonus;
                }

                Strike(next, damage.Amount * stepDamage * share * _context.TargetMultiplier(next), from, color, width * 0.8f);
                _hit[hitCount++] = next;
                from = next.AimPoint.position;
            }

            for (int i = 0; i < hitCount; i++)
            {
                _hit[i] = null;
            }

            if (_cycle.Length > 0)
            {
                _cycleIndex = (_cycleIndex + 1) % _cycle.Length;
            }

            return true;
        }

        private float JumpShare(int index)
        {
            float[] shares = _mechanics.ChainMultipliers;
            if (shares == null || shares.Length == 0)
            {
                return 0.5f;
            }

            return shares[Mathf.Min(index, shares.Length - 1)];
        }

        private void Strike(EnemyController enemy, float amount, Vector3 from, Color color, float width)
        {
            Vector3 to = enemy.AimPoint.position;
            enemy.Damageable?.TryApplyDamage(_context.MakeDamage(amount, to));
            if (_context.Visuals != null)
            {
                _context.Visuals.PlayArc(from, to, color, width);
            }

            _context.PlayVfx(_mechanics.ImpactVfx, to, 0.7f);
        }
    }
}
