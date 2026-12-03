using AlienDefense.Enemies;
using UnityEngine;

namespace AlienDefense.Towers
{
    /// <summary>Boss-aware targeting: the final boss first, then a mini boss, then a fallback - highest current health
    /// (Boss Focus) or furthest along the path (Smart). One linear pass, no allocation.</summary>
    public sealed class PriorityTargetStrategy : ITargetingStrategy
    {
        private readonly bool _fallbackToFirst;

        /// <param name="fallbackToFirst">True = Smart (furthest along the path), false = Boss Focus (highest health).</param>
        public PriorityTargetStrategy(bool fallbackToFirst)
        {
            _fallbackToFirst = fallbackToFirst;
        }

        public EnemyController SelectTarget(EnemyRegistry registry, Vector3 origin, float range)
        {
            if (registry == null)
            {
                return null;
            }

            float rangeSq = range * range;
            EnemyController best = null;
            int bestRank = -1;
            float bestValue = float.NegativeInfinity;
            for (int i = 0; i < registry.Count; i++)
            {
                EnemyController candidate = registry.GetAt(i);
                if (candidate == null || !candidate.IsTargetable)
                {
                    continue;
                }

                Vector3 p = candidate.AimPoint.position;
                float dx = p.x - origin.x;
                float dz = p.z - origin.z;
                if (dx * dx + dz * dz > rangeSq)
                {
                    continue;
                }

                int rank = (int)candidate.Rank;
                float value = _fallbackToFirst
                    ? (candidate.Movement != null ? candidate.Movement.PathProgress : 0f)
                    : (candidate.Health != null ? candidate.Health.CurrentHealth : 0f);
                if (rank > bestRank || (rank == bestRank && value > bestValue))
                {
                    best = candidate;
                    bestRank = rank;
                    bestValue = value;
                }
            }

            return best;
        }
    }
}
