using UnityEngine;

namespace AlienDefense.Environment
{
    /// <summary>Decorative city traffic: drives a set of car models round one closed lane (a baked loop of world
    /// points). One component updates all of its cars - no per-car scripts, no Find, no allocation per frame. A car
    /// keeps a safe gap to the car in front and brakes while something on the yield layers (zombies crossing the
    /// street) is just ahead of it, so traffic visibly stops for the horde at the crossings. Purely visual: no
    /// colliders, never touches gameplay. Pausing the game (time scale 0) freezes the traffic too.</summary>
    [DisallowMultipleComponent]
    public sealed class AmbientTrafficLoop : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("Closed loop in driving order (world space). The last point connects back to the first.")]
        private Vector3[] _points = System.Array.Empty<Vector3>();

        [SerializeField]
        private Transform[] _cars = System.Array.Empty<Transform>();

        [SerializeField]
        [Tooltip("Start position of each car along the loop, metres; must be ascending.")]
        private float[] _startDistances = System.Array.Empty<float>();

        [SerializeField, Min(0.1f)]
        private float _cruiseSpeed = 7f;

        [SerializeField, Min(0.1f)]
        private float _acceleration = 7f;

        [SerializeField, Min(1f)]
        [Tooltip("Bumper-to-bumper target distance (car centre to car centre) behind the car in front.")]
        private float _minGap = 7f;

        [SerializeField]
        [Tooltip("Layers a car stops for (the Enemy layer: zombies crossing the road).")]
        private LayerMask _yieldMask;

        [SerializeField, Min(0.5f)]
        private float _lookAhead = 4.5f;

        [SerializeField, Min(0.2f)]
        private float _probeRadius = 1.8f;

        [SerializeField, Min(0.05f)]
        private float _probeInterval = 0.2f;

        [SerializeField, Min(1f)]
        private float _turnSharpness = 8f;

        private readonly Collider[] _hits = new Collider[4];
        private float[] _cumulative;
        private float _length;
        private float[] _distance;
        private float[] _speed;
        private bool[] _blocked;
        private float _probeTimer;

        public void Configure(Vector3[] points, Transform[] cars, float[] startDistances, float cruiseSpeed, LayerMask yieldMask)
        {
            _points = points;
            _cars = cars;
            _startDistances = startDistances;
            _cruiseSpeed = cruiseSpeed;
            _yieldMask = yieldMask;
        }

        private void Awake()
        {
            int n = _points.Length;
            _cumulative = new float[n + 1];
            for (int i = 0; i < n; i++)
            {
                _cumulative[i + 1] = _cumulative[i] + Vector3.Distance(_points[i], _points[(i + 1) % n]);
            }

            _length = Mathf.Max(0.01f, _cumulative[n]);
            _distance = new float[_cars.Length];
            _speed = new float[_cars.Length];
            _blocked = new bool[_cars.Length];
            for (int c = 0; c < _cars.Length; c++)
            {
                _distance[c] = c < _startDistances.Length ? _startDistances[c] : c * _length / Mathf.Max(1, _cars.Length);
                _speed[c] = _cruiseSpeed;
                Place(c, true);
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || _cars.Length == 0 || _points.Length < 2)
            {
                return;
            }

            _probeTimer -= dt;
            bool probe = _probeTimer <= 0f;
            if (probe)
            {
                _probeTimer = _probeInterval;
            }

            for (int c = 0; c < _cars.Length; c++)
            {
                if (_cars[c] == null)
                {
                    continue;
                }

                if (probe)
                {
                    Vector3 ahead = _cars[c].position + _cars[c].forward * _lookAhead;
                    _blocked[c] = Physics.OverlapSphereNonAlloc(ahead, _probeRadius, _hits, _yieldMask, QueryTriggerInteraction.Collide) > 0;
                }

                // gap to the next car along the loop (cars never overtake, so "next" is the next index)
                float gap = float.MaxValue;
                if (_cars.Length > 1)
                {
                    int next = (c + 1) % _cars.Length;
                    gap = Mathf.Repeat(_distance[next] - _distance[c], _length);
                }

                float target = _blocked[c] ? 0f : _cruiseSpeed * Mathf.Clamp01((gap - _minGap) / _minGap);
                _speed[c] = Mathf.MoveTowards(_speed[c], target, _acceleration * dt);
                _distance[c] = Mathf.Repeat(_distance[c] + _speed[c] * dt, _length);
                Place(c, false);
            }
        }

        private void Place(int c, bool snap)
        {
            Transform car = _cars[c];
            if (car == null)
            {
                return;
            }

            Sample(_distance[c], out Vector3 position, out Vector3 tangent);
            car.position = position;
            if (tangent.sqrMagnitude > 1e-6f)
            {
                Quaternion look = Quaternion.LookRotation(tangent, Vector3.up);
                car.rotation = snap ? look : Quaternion.Slerp(car.rotation, look, 1f - Mathf.Exp(-_turnSharpness * Time.deltaTime));
            }
        }

        private void Sample(float distance, out Vector3 position, out Vector3 tangent)
        {
            int n = _points.Length;
            // binary search the segment
            int lo = 0, hi = n - 1;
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
            position = Vector3.Lerp(a, b, t);
            tangent = b - a;
        }
    }
}
