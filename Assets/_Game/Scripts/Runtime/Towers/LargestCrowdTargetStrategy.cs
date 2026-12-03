using AlienDefense.Enemies;
using UnityEngine;

namespace AlienDefense.Towers
{
    /// <summary>Targets the in-range enemy with the most neighbours within <see cref="CrowdRadius"/> (ties: the one
    /// furthest along the path). Only the first <see cref="MaxCandidates"/> in-range enemies are scored so a huge wave
    /// stays cheap; runs at TowerTargeting's refresh rate (5 per second), never per frame. No allocation.</summary>
    public sealed class LargestCrowdTargetStrategy : ITargetingStrategy
    {
        private const int MaxCandidates = 24;
        private const float CrowdRadius = 2.6f;
        private readonly EnemyController[] _candidates = new EnemyController[MaxCandidates];

        public EnemyController SelectTarget(EnemyRegistry registry, Vector3 origin, float range)
        {
            if (registry == null)
            {
                return null;
            }

            float rangeSq = range * range;
            int count = 0;
            for (int i = 0; i < registry.Count && count < MaxCandidates; i++)
            {
                EnemyController candidate = registry.GetAt(i);
                if (candidate == null || !candidate.IsTargetable)
                {
                    continue;
                }

                Vector3 p = candidate.AimPoint.position;
                float dx = p.x - origin.x;
                float dz = p.z - origin.z;
                if (dx * dx + dz * dz <= rangeSq)
                {
                    _candidates[count++] = candidate;
                }
            }

            EnemyController best = null;
            int bestScore = -1;
            float bestProgress = float.NegativeInfinity;
            float crowdSq = CrowdRadius * CrowdRadius;
            for (int i = 0; i < count; i++)
            {
                Vector3 a = _candidates[i].AimPoint.position;
                int score = 0;
                for (int j = 0; j < registry.Count; j++)
                {
                    EnemyController other = registry.GetAt(j);
                    if (other == null || other == _candidates[i] || !other.IsTargetable)
                    {
                        continue;
                    }

                    Vector3 b = other.AimPoint.position;
                    float dx = a.x - b.x;
                    float dz = a.z - b.z;
                    if (dx * dx + dz * dz <= crowdSq)
                    {
                        score++;
                    }
                }

                float progress = _candidates[i].Movement != null ? _candidates[i].Movement.PathProgress : 0f;
                if (score > bestScore || (score == bestScore && progress > bestProgress))
                {
                    best = _candidates[i];
                    bestScore = score;
                    bestProgress = progress;
                }
            }

            for (int i = 0; i < count; i++)
            {
                _candidates[i] = null;
            }

            return best;
        }
    }
}
