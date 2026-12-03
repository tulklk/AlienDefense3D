using UnityEngine;

namespace AlienDefense.Environment
{
    /// <summary>Decorative city residents: walks a group of alien models along one sidewalk (a polyline in world
    /// space), either round a closed loop or back and forth along an open street. One component updates all of its
    /// walkers - no per-walker scripts, no Find, no allocation per frame. Walkers going the other way keep to the
    /// other side of the path, so they pass instead of walking through each other. The walk clip plays in place
    /// (AmbientInPlaceAnimation on the model) at a speed matched to the pace. Purely visual: no colliders, never touches
    /// gameplay; time scale 0 freezes them.</summary>
    [DisallowMultipleComponent]
    public sealed class AmbientPedestrianRoute : MonoBehaviour
    {
        private static readonly int WalkingState = Animator.StringToHash("Walking");

        [SerializeField]
        [Tooltip("Path points (world space). Closed loop: the last point connects back to the first.")]
        private Vector3[] _points = System.Array.Empty<Vector3>();

        [SerializeField]
        private bool _loop;

        [SerializeField]
        private Transform[] _walkers = System.Array.Empty<Transform>();

        [SerializeField]
        private Animator[] _animators = System.Array.Empty<Animator>();

        [SerializeField]
        [Tooltip("Start position of each walker along the path, metres.")]
        private float[] _startDistances = System.Array.Empty<float>();

        [SerializeField]
        [Tooltip("+1 walks with the point order, -1 against it (open paths turn round at the ends).")]
        private int[] _directions = System.Array.Empty<int>();

        [SerializeField, Min(0.1f)]
        [Tooltip("Metres per second at walk-animation speed 1.")]
        private float _speed = 1.2f;

        [SerializeField, Range(0f, 1.5f)]
        [Tooltip("Sideways offset to each walker's right, so walkers going opposite ways pass each other.")]
        private float _passOffset = 0.45f;

        [SerializeField, Min(30f)]
        private float _turnSpeed = 240f;

        private float[] _cumulative;
        private float _length;
        private float[] _distance;
        private float[] _pace;
        private int[] _dir;

        public void Configure(Vector3[] points, bool loop, Transform[] walkers, Animator[] animators, float[] startDistances, int[] directions, float speed)
        {
            _points = points;
            _loop = loop;
            _walkers = walkers;
            _animators = animators;
            _startDistances = startDistances;
            _directions = directions;
            _speed = speed;
        }

        private void Awake()
        {
            int n = _points.Length;
            int segments = _loop ? n : n - 1;
            _cumulative = new float[Mathf.Max(1, segments + 1)];
            for (int i = 0; i < segments; i++)
            {
                _cumulative[i + 1] = _cumulative[i] + Vector3.Distance(_points[i], _points[(i + 1) % n]);
            }

            _length = Mathf.Max(0.01f, _cumulative[Mathf.Max(0, segments)]);
            _distance = new float[_walkers.Length];
            _pace = new float[_walkers.Length];
            _dir = new int[_walkers.Length];
            var random = new System.Random(GetInstanceID());
            for (int w = 0; w < _walkers.Length; w++)
            {
                _distance[w] = w < _startDistances.Length ? _startDistances[w] : w * _length / Mathf.Max(1, _walkers.Length);
                _dir[w] = w < _directions.Length && _directions[w] < 0 ? -1 : 1;
                _pace[w] = 1f + ((float)random.NextDouble() * 2f - 1f) * 0.1f;
                if (w < _animators.Length && _animators[w] != null)
                {
                    _animators[w].applyRootMotion = false;
                    _animators[w].Play(WalkingState, 0, (float)random.NextDouble());
                    _animators[w].speed = _pace[w];
                }

                Place(w, true, 0f);
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || _points.Length < 2)
            {
                return;
            }

            for (int w = 0; w < _walkers.Length; w++)
            {
                if (_walkers[w] == null)
                {
                    continue;
                }

                float d = _distance[w] + _dir[w] * _speed * _pace[w] * dt;
                if (_loop)
                {
                    d = Mathf.Repeat(d, _length);
                }
                else if (d > _length || d < 0f)
                {
                    // turn round at the end of the street
                    d = Mathf.Clamp(d, 0f, _length);
                    _dir[w] = -_dir[w];
                }

                _distance[w] = d;
                Place(w, false, dt);
            }
        }

        private void Place(int w, bool snap, float dt)
        {
            Sample(_distance[w], out Vector3 position, out Vector3 tangent);
            Vector3 forward = tangent * _dir[w];
            if (forward.sqrMagnitude < 1e-6f)
            {
                return;
            }

            forward.Normalize();
            Vector3 right = new Vector3(forward.z, 0f, -forward.x);
            Transform t = _walkers[w];
            t.position = position + right * _passOffset;
            Quaternion look = Quaternion.LookRotation(new Vector3(forward.x, 0f, forward.z), Vector3.up);
            t.rotation = snap ? look : Quaternion.RotateTowards(t.rotation, look, _turnSpeed * dt);
        }

        private void Sample(float distance, out Vector3 position, out Vector3 tangent)
        {
            int n = _points.Length;
            int segments = _cumulative.Length - 1;
            int lo = 0, hi = segments - 1;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) >> 1;
                if (_cumulative[mid] <= distance)
                {
                    lo = mid;
                }
                else
                {
                    hi = mid - 1;
                }
            }

            Vector3 a = _points[lo], b = _points[(lo + 1) % n];
            float segment = _cumulative[lo + 1] - _cumulative[lo];
            float t = segment > 1e-5f ? (distance - _cumulative[lo]) / segment : 0f;
            position = Vector3.Lerp(a, b, Mathf.Clamp01(t));
            tangent = b - a;
        }
    }
}
