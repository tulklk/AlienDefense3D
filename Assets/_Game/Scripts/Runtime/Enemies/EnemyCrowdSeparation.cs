using Unity.Profiling;
using UnityEngine;

namespace AlienDefense.Enemies
{
    /// <summary>Keeps walking enemies from standing inside each other, in every level. Once per frame, after every
    /// EnemyMovement has moved (LateUpdate), each pair of enemies closer than their two body radii plus a small gap
    /// is pushed apart:
    ///  - sideways: both shift to parallel lanes across the road (kept inside the path's lane width), split by body
    ///    size so a boss or a heavy barely moves and small enemies make way. One directly behind another steps to
    ///    the side with more room, so a fast enemy can overtake a slow one instead of walking through it;
    ///  - along the path: the one behind waits (is held back) instead of walking into the one in front. Nobody is
    ///    ever pushed forward, so spacing can never bring an enemy to the base sooner.
    /// Enemies held for a boss intro are solid but never moved; captured / resolved / pooled ones are ignored.
    /// Owned and initialized by LevelCompositionRoot with the level's EnemyRegistry; no per-frame lookups, no
    /// allocations after the buffers have grown to the level's crowd size.</summary>
    public sealed class EnemyCrowdSeparation : MonoBehaviour
    {
        [SerializeField, Min(0f)]
        [Tooltip("Free space kept between two bodies, in metres (0 = touching).")]
        private float _gap = 0.12f;

        [SerializeField, Min(0.1f)]
        [Tooltip("How fast a sideways overlap is resolved (1/s). Higher = snappier, lower = smoother.")]
        private float _sidewaysResponse = 10f;

        [SerializeField, Range(0f, 1f)]
        [Tooltip("For one enemy right behind another: how strongly it steps to the side to overtake (0 = it only " +
            "queues behind).")]
        private float _sidestep = 0.6f;

        [SerializeField, Min(0.1f)]
        [Tooltip("Enemies further apart vertically than this never push each other (a bridge over a road).")]
        private float _maxHeightDifference = 1.5f;

        private const float HeldMass = 1e6f;

        private static readonly ProfilerMarker TickMarker = new ProfilerMarker("AlienDefense.EnemyCrowdSeparation");

        private EnemyRegistry _registry;
        private EnemyMovement[] _movers = new EnemyMovement[64];
        private Vector3[] _positions = new Vector3[64];
        private Vector3[] _forwards = new Vector3[64];
        private float[] _radii = new float[64];
        private float[] _masses = new float[64];
        private float[] _lanes = new float[64];
        private float[] _laneDeltas = new float[64];
        private float[] _backs = new float[64];
        private bool[] _held = new bool[64];

        public void Initialize(EnemyRegistry registry)
        {
            _registry = registry;
        }

        private void LateUpdate()
        {
            if (_registry == null || _registry.Count < 2 || Time.deltaTime <= 0f)
            {
                return;
            }

            using (TickMarker.Auto())
            {
                int count = Gather();
                if (count < 2)
                {
                    return;
                }

                Resolve(count);
                Apply(count);
            }
        }

        private int Gather()
        {
            int total = _registry.Count;
            EnsureCapacity(total);

            int count = 0;
            for (int i = 0; i < total; i++)
            {
                EnemyController enemy = _registry.GetAt(i);
                EnemyMovement mover = enemy != null ? enemy.Movement : null;
                if (mover == null || !mover.IsOnPath || mover.Path == null)
                {
                    continue;
                }

                float radius = mover.BodyRadius;
                _movers[count] = mover;
                _positions[count] = mover.transform.position;
                _forwards[count] = mover.PathForward;
                _radii[count] = radius;
                _held[count] = !mover.IsWalking;
                _masses[count] = _held[count] ? HeldMass : radius * radius;
                _lanes[count] = mover.LaneOffset;
                _laneDeltas[count] = 0f;
                _backs[count] = 0f;
                count++;
            }

            return count;
        }

        private void Resolve(int count)
        {
            for (int a = 0; a < count - 1; a++)
            {
                Vector3 pa = _positions[a];
                float ra = _radii[a];

                for (int b = a + 1; b < count; b++)
                {
                    if (_held[a] && _held[b])
                    {
                        continue;
                    }

                    Vector3 pb = _positions[b];
                    float minDistance = ra + _radii[b] + _gap;
                    float dx = pb.x - pa.x;
                    if (dx > minDistance || dx < -minDistance)
                    {
                        continue;
                    }

                    float dz = pb.z - pa.z;
                    float sqr = dx * dx + dz * dz;
                    if (sqr >= minDistance * minDistance || Mathf.Abs(pb.y - pa.y) > _maxHeightDifference)
                    {
                        continue;
                    }

                    SeparatePair(a, b, dx, dz, sqr, minDistance);
                }
            }
        }

        private void SeparatePair(int a, int b, float dx, float dz, float sqr, float minDistance)
        {
            Vector3 forwardA = _forwards[a];
            Vector3 rightA = new Vector3(forwardA.z, 0f, -forwardA.x); // = Cross(up, forward)

            float distance = Mathf.Sqrt(sqr);
            Vector3 n = distance > 0.0001f ? new Vector3(dx / distance, 0f, dz / distance) : forwardA; // a -> b
            float overlap = minDistance - distance;

            float massA = _masses[a];
            float massB = _masses[b];
            float shareA = massB / (massA + massB); // the lighter one moves more
            float shareB = 1f - shareA;

            // Sideways. Which side b is on, seen from a; when b is (almost) straight ahead of or behind a, pick a
            // side - by their lanes, or toward the side of the road with more room - so one can pass the other.
            float lateral = Vector3.Dot(n, rightA);
            float side;
            float amount;
            if (Mathf.Abs(lateral) >= 0.35f)
            {
                side = Mathf.Sign(lateral);
                amount = overlap * Mathf.Abs(lateral);
            }
            else
            {
                // side = where b goes (a goes the other way): b to the right of a's lane if it already is; else a
                // toward the middle of the road (more room), b away from it.
                float laneGap = _lanes[b] - _lanes[a];
                side = Mathf.Abs(laneGap) > 0.05f
                    ? Mathf.Sign(laneGap)
                    : (_lanes[a] > 0f ? 1f : (_lanes[a] < 0f ? -1f : (a % 2 == 0 ? 1f : -1f)));
                amount = overlap * Mathf.Max(Mathf.Abs(lateral), _sidestep);
            }

            // a moves to -side along its own right; b to +side along a's right, expressed on b's own right axis
            // (two routes can cross at an angle).
            Vector3 rightB = new Vector3(_forwards[b].z, 0f, -_forwards[b].x);
            _laneDeltas[a] -= side * amount * shareA;
            _laneDeltas[b] += side * Vector3.Dot(rightA, rightB) * amount * shareB;

            // Along the path: whoever is behind (relative to its own direction of travel) waits. A heavy one behind a
            // light one is only partly held - the light one is making way sideways at the same time.
            float aheadOfA = Vector3.Dot(n, forwardA);
            if (aheadOfA > 0f && !_held[a])
            {
                _backs[a] = Mathf.Max(_backs[a], aheadOfA * overlap * Mathf.Min(1f, 2f * shareA));
            }

            float aheadOfB = -Vector3.Dot(n, _forwards[b]);
            if (aheadOfB > 0f && !_held[b])
            {
                _backs[b] = Mathf.Max(_backs[b], aheadOfB * overlap * Mathf.Min(1f, 2f * shareB));
            }
        }

        private void Apply(int count)
        {
            float sideways = 1f - Mathf.Exp(-_sidewaysResponse * Time.deltaTime);
            for (int i = 0; i < count; i++)
            {
                if (!_held[i] && (_laneDeltas[i] != 0f || _backs[i] > 0f))
                {
                    _movers[i].ApplyCrowdCorrection(_laneDeltas[i] * sideways, _backs[i]);
                }

                _movers[i] = null;
            }
        }

        private void EnsureCapacity(int needed)
        {
            if (needed <= _movers.Length)
            {
                return;
            }

            int size = Mathf.NextPowerOfTwo(needed);
            _movers = new EnemyMovement[size];
            _positions = new Vector3[size];
            _forwards = new Vector3[size];
            _radii = new float[size];
            _masses = new float[size];
            _lanes = new float[size];
            _laneDeltas = new float[size];
            _backs = new float[size];
            _held = new bool[size];
        }
    }
}
