using AlienDefense.Enemies;
using UnityEngine;

namespace AlienDefense.Towers
{
    /// <summary>Allocation-free registry scans for the mechanic towers (flat XZ distance, like the rest of combat).
    /// No physics queries: a linear pass over the live enemies, only when an attack or a tick actually happens.</summary>
    public static class EnemyQuery
    {
        /// <summary>Fills <paramref name="buffer"/> with targetable enemies within <paramref name="radius"/> of
        /// <paramref name="center"/>; returns how many (capped at the buffer size).</summary>
        public static int CollectInRadius(EnemyRegistry registry, Vector3 center, float radius, EnemyController[] buffer)
        {
            if (registry == null || buffer == null || radius <= 0f)
            {
                return 0;
            }

            float radiusSq = radius * radius;
            int count = 0;
            for (int i = 0; i < registry.Count && count < buffer.Length; i++)
            {
                EnemyController enemy = registry.GetAt(i);
                if (enemy == null || !enemy.IsTargetable)
                {
                    continue;
                }

                Vector3 p = enemy.AimPoint.position;
                float dx = p.x - center.x;
                float dz = p.z - center.z;
                if (dx * dx + dz * dz <= radiusSq)
                {
                    buffer[count++] = enemy;
                }
            }

            return count;
        }

        /// <summary>The targetable enemy nearest <paramref name="from"/> within <paramref name="radius"/>, skipping
        /// the first <paramref name="excludedCount"/> entries of <paramref name="excluded"/>.</summary>
        public static EnemyController NearestExcluding(EnemyRegistry registry, Vector3 from, float radius,
            EnemyController[] excluded, int excludedCount)
        {
            if (registry == null)
            {
                return null;
            }

            float bestSq = radius * radius;
            EnemyController best = null;
            for (int i = 0; i < registry.Count; i++)
            {
                EnemyController enemy = registry.GetAt(i);
                if (enemy == null || !enemy.IsTargetable || Contains(excluded, excludedCount, enemy))
                {
                    continue;
                }

                Vector3 p = enemy.AimPoint.position;
                float dx = p.x - from.x;
                float dz = p.z - from.z;
                float sq = dx * dx + dz * dz;
                if (sq <= bestSq)
                {
                    bestSq = sq;
                    best = enemy;
                }
            }

            return best;
        }

        public static bool WithinRadius(EnemyController enemy, Vector3 center, float radius)
        {
            if (enemy == null)
            {
                return false;
            }

            Vector3 p = enemy.transform.position;
            float dx = p.x - center.x;
            float dz = p.z - center.z;
            return dx * dx + dz * dz <= radius * radius;
        }

        private static bool Contains(EnemyController[] list, int count, EnemyController enemy)
        {
            for (int i = 0; i < count; i++)
            {
                if (list[i] == enemy)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
