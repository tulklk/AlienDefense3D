using UnityEngine;

namespace AlienDefense.Environment
{
    /// <summary>Decorative farm machine (tractor, combine harvester, farm truck) driving a baked closed loop of world
    /// points - never touches gameplay, no physics, no NavMesh, no raycasts (heights are baked into the points).
    /// Slows down into corners and steers smoothly, spins its wheels by the real distance travelled, optionally
    /// pauses at stop points (truck loading), and can swap "work strips" as it passes them: standing wheat to stubble
    /// for the harvester, flat soil to fresh furrows for the plough. When the loop wraps every strip is reset, as if
    /// the field had been re-sown. Off screen it still advances (so it never freezes out of view) but only re-poses
    /// itself a few times a second. Zero allocation per frame.</summary>
    public sealed class FarmMachineRoute : MonoBehaviour
    {
        [SerializeField]
        private Vector3[] _points = new Vector3[0];

        [SerializeField, Min(0.1f)]
        private float _speed = 2f;

        [SerializeField, Range(0.1f, 1f)]
        [Tooltip("Speed multiplier at the apex of a sharp corner.")]
        private float _cornerSpeedFactor = 0.35f;

        [SerializeField, Min(0.5f)]
        private float _cornerSlowDistance = 3f;

        [SerializeField, Min(10f)]
        private float _turnRate = 70f;

        [SerializeField, Min(0.2f)]
        private float _lookAhead = 1.4f;

        [SerializeField]
        private Transform[] _wheels = new Transform[0];

        [SerializeField]
        private float[] _wheelRadii = new float[0];

        [SerializeField]
        private float _startDistance;

        [SerializeField]
        private Renderer _visibilityRenderer;

        [SerializeField]
        [Tooltip("Route distances at which the strips below switch from Before to After (sorted ascending).")]
        private float[] _swapDistances = new float[0];

        [SerializeField]
        private GameObject[] _swapBefore = new GameObject[0];

        [SerializeField]
        private GameObject[] _swapAfter = new GameObject[0];

        [SerializeField]
        private float[] _stopDistances = new float[0];

        [SerializeField, Min(0f)]
        private float _stopDuration = 2.5f;

        [Header("Gears (3-point turns)")]
        [SerializeField]
        [Tooltip("Per segment (point i -> i + 1): true = driven in reverse. Empty = always forward.")]
        private bool[] _reverse = new bool[0];

        [SerializeField, Min(0f)]
        [Tooltip("Pause at every forward / reverse change.")]
        private float _gearChangePause = 0.8f;

        [SerializeField, Range(0.2f, 1f)]
        private float _reverseSpeedFactor = 0.6f;

        [SerializeField, Min(0f)]
        [Tooltip("> 0: heading = chord between two points this far behind / ahead on the path, kept inside the current " +
            "gear run (both axles stay on the path, no corner cutting). 0 = legacy look-ahead heading.")]
        private float _axleHalfSpan;

        private float[] _cumulative;
        private float[] _cusps;      // route distances where the gear changes (sorted)
        private float[] _stopAt;     // every pause: loading stops + gear changes (sorted)
        private float[] _stopFor;
        private float _length;
        private float _distance;
        private float _stopTimer;
        private int _nextSwap;
        private int _nextStop;
        private float _offscreenTimer;
        private bool _ready;

        public void Configure(Vector3[] points, float speed, float startDistance, Transform[] wheels, float[] wheelRadii, Renderer visibility)
        {
            _points = points;
            _speed = speed;
            _startDistance = startDistance;
            _wheels = wheels;
            _wheelRadii = wheelRadii;
            _visibilityRenderer = visibility;
        }

        public void ConfigureSwaps(float[] distances, GameObject[] before, GameObject[] after)
        {
            _swapDistances = distances;
            _swapBefore = before;
            _swapAfter = after;
        }

        public void ConfigureStops(float[] distances, float duration)
        {
            _stopDistances = distances;
            _stopDuration = duration;
        }

        /// <summary>Reverse flags per segment, the pause at each gear change, the reverse speed factor and the axle
        /// half span used for the heading (see the fields).</summary>
        public void ConfigureGears(bool[] reverse, float gearChangePause, float reverseSpeedFactor, float axleHalfSpan)
        {
            _reverse = reverse;
            _gearChangePause = gearChangePause;
            _reverseSpeedFactor = reverseSpeedFactor;
            _axleHalfSpan = axleHalfSpan;
        }

        /// <summary>Body turn rate (degrees / second) and legacy look-ahead.</summary>
        public void ConfigureSteering(float turnRate, float lookAhead)
        {
            _turnRate = turnRate;
            _lookAhead = lookAhead;
        }

        public Vector3[] Points => _points;

        public bool IsReverseSegment(int segment) => segment >= 0 && segment < _reverse.Length && _reverse[segment];

        public float AxleHalfSpan => _axleHalfSpan;

        public float LookAhead => _lookAhead;

        public float RouteLength
        {
            get
            {
                float l = 0f;
                for (int i = 0; i < _points.Length; i++) l += Vector3.Distance(_points[i], _points[(i + 1) % _points.Length]);
                return l;
            }
        }

        private void Awake()
        {
            int n = _points.Length;
            if (n < 2)
            {
                enabled = false;
                return;
            }

            _cumulative = new float[n + 1];
            for (int i = 0; i < n; i++)
            {
                _cumulative[i + 1] = _cumulative[i] + Vector3.Distance(_points[i], _points[(i + 1) % n]);
            }

            _length = Mathf.Max(0.01f, _cumulative[n]);
            _distance = Mathf.Repeat(_startDistance, _length);
            BuildStops(n);
            ResetStrips();
            for (int i = 0; i < _swapDistances.Length && _swapDistances[i] <= _distance; i++)
            {
                Swap(i);
                _nextSwap = i + 1;
            }

            _nextStop = 0;
            while (_nextStop < _stopAt.Length && _stopAt[_nextStop] <= _distance) _nextStop++;
            Pose(true, 0f, 0f);
            _ready = true;
        }

        /// <summary>Gear-change points (cusps) and the merged, sorted pause list. Runs once (Awake).</summary>
        private void BuildStops(int n)
        {
            int cuspCount = 0;
            for (int i = 0; i < n; i++)
            {
                if (IsReverseSegment(i) != IsReverseSegment((i - 1 + n) % n)) cuspCount++;
            }

            _cusps = new float[cuspCount];
            for (int i = 0, k = 0; i < n; i++)
            {
                if (IsReverseSegment(i) != IsReverseSegment((i - 1 + n) % n)) _cusps[k++] = _cumulative[i];
            }

            int total = cuspCount + _stopDistances.Length;
            _stopAt = new float[total];
            _stopFor = new float[total];
            int a = 0, b = 0;
            for (int k = 0; k < total; k++)
            {
                bool takeCusp = b >= _stopDistances.Length || (a < cuspCount && _cusps[a] <= _stopDistances[b]);
                if (takeCusp)
                {
                    _stopAt[k] = _cusps[a++];
                    _stopFor[k] = _gearChangePause;
                }
                else
                {
                    _stopAt[k] = _stopDistances[b++];
                    _stopFor[k] = _stopDuration;
                }
            }
        }

        private void Update()
        {
            if (!_ready)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            if (_stopTimer > 0f)
            {
                _stopTimer -= dt;
                return;
            }

            bool reversing = IsReverseSegment(Segment(_distance));
            float step = _speed * CornerFactor(_distance) * (reversing ? _reverseSpeedFactor : 1f) * dt;
            float next = _distance + step;

            if (_nextStop < _stopAt.Length && next >= _stopAt[_nextStop])
            {
                next = _stopAt[_nextStop];
                step = Mathf.Max(0f, next - _distance);
                _stopTimer = _stopFor[_nextStop];
                _nextStop++;
            }

            while (_nextSwap < _swapDistances.Length && next >= _swapDistances[_nextSwap])
            {
                Swap(_nextSwap);
                _nextSwap++;
            }

            if (next >= _length)
            {
                next -= _length;
                _nextSwap = 0;
                _nextStop = 0;
                ResetStrips();
            }

            float travelled = step;
            _distance = next;

            bool visible = _visibilityRenderer == null || _visibilityRenderer.isVisible;
            if (!visible)
            {
                // keep moving the transform now and then so the bounds can come back into view
                _offscreenTimer += dt;
                if (_offscreenTimer < 0.25f)
                {
                    return;
                }

                Pose(true, _offscreenTimer, 0f);
                _offscreenTimer = 0f;
                return;
            }

            _offscreenTimer = 0f;
            Pose(false, dt, travelled);
        }

        /// <summary>Speed multiplier at a route distance (corner slow-down x reverse factor) - what Update uses.</summary>
        public float SpeedFactorAt(float d)
        {
            d = Mathf.Repeat(d, _length);
            return CornerFactor(d) * (IsReverseSegment(Segment(d)) ? _reverseSpeedFactor : 1f);
        }

        public float Speed => _speed;

        public float TurnRate => _turnRate;

        /// <summary>Every pause (route distance, seconds), sorted - loading stops and gear changes.</summary>
        public void GetPauses(out float[] at, out float[] seconds)
        {
            at = _stopAt;
            seconds = _stopFor;
        }

        private float CornerFactor(float d)
        {
            // distance to the next vertex and the turn there
            int n = _points.Length;
            int seg = Segment(d);
            int v = (seg + 1) % n;
            float toCorner = _cumulative[seg + 1] - d;
            float fromCorner = d - _cumulative[seg];
            Vector3 inDir = _points[v] - _points[seg];
            Vector3 outDir = _points[(v + 1) % n] - _points[v];
            Vector3 prevDir = _points[seg] - _points[(seg - 1 + n) % n];
            float turnAhead = Vector3.Angle(new Vector3(inDir.x, 0f, inDir.z), new Vector3(outDir.x, 0f, outDir.z));
            float turnBehind = Vector3.Angle(new Vector3(prevDir.x, 0f, prevDir.z), new Vector3(inDir.x, 0f, inDir.z));
            float f = 1f;
            if (turnAhead > 25f)
            {
                f = Mathf.Min(f, Mathf.Lerp(_cornerSpeedFactor, 1f, Mathf.Clamp01(toCorner / _cornerSlowDistance)));
            }

            if (turnBehind > 25f)
            {
                f = Mathf.Min(f, Mathf.Lerp(_cornerSpeedFactor, 1f, Mathf.Clamp01(fromCorner / _cornerSlowDistance)));
            }

            return f;
        }

        private int Segment(float d)
        {
            int lo = 0, hi = _points.Length - 1;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) >> 1;
                if (_cumulative[mid] <= d) lo = mid;
                else hi = mid - 1;
            }

            return lo;
        }

        private Vector3 PointAt(float d)
        {
            d = Mathf.Repeat(d, _length);
            int seg = Segment(d);
            int n = _points.Length;
            float len = _cumulative[seg + 1] - _cumulative[seg];
            float t = len > 1e-5f ? (d - _cumulative[seg]) / len : 0f;
            return Vector3.Lerp(_points[seg], _points[(seg + 1) % n], t);
        }

        /// <summary>Facing direction at a route distance: legacy look-ahead chord, or (axle half span set) the chord
        /// between two path points around it, clamped to the current gear run so it never looks across a 3-point-turn
        /// cusp; reversed on reverse segments (the vehicle faces away from where it is going).</summary>
        public Vector3 FacingAt(float d)
        {
            Vector3 forward;
            if (_axleHalfSpan > 0f && _cusps != null)
            {
                float runStart, runEnd;
                RunBounds(d, out runStart, out runEnd);
                float a = Mathf.Max(runStart, d - _axleHalfSpan), b = Mathf.Min(runEnd, d + _axleHalfSpan);
                if (b - a < 0.05f)
                {
                    a = Mathf.Max(runStart, b - 0.1f);
                    b = Mathf.Min(runEnd, a + 0.1f);
                }

                forward = PointAt(b) - PointAt(a);
            }
            else
            {
                forward = PointAt(d + _lookAhead) - PointAt(d);
            }

            if (IsReverseSegment(Segment(Mathf.Repeat(d, _length))))
            {
                forward = -forward;
            }

            forward.y = 0f;
            return forward;
        }

        public Vector3 PositionAt(float d) => PointAt(d);

        public float Length => _length;

        /// <summary>Initialises the lookup tables outside Play mode (Editor clearance validation).</summary>
        public void EditorPrepare()
        {
            int n = _points.Length;
            if (n < 2) return;
            _cumulative = new float[n + 1];
            for (int i = 0; i < n; i++) _cumulative[i + 1] = _cumulative[i] + Vector3.Distance(_points[i], _points[(i + 1) % n]);
            _length = Mathf.Max(0.01f, _cumulative[n]);
            BuildStops(n);
        }

        private void RunBounds(float d, out float runStart, out float runEnd)
        {
            if (_cusps.Length == 0)
            {
                runStart = float.MinValue;
                runEnd = float.MaxValue;
                return;
            }

            float r = Mathf.Repeat(d, _length);
            float offset = d - r;
            runStart = _cusps[_cusps.Length - 1] - _length;
            runEnd = _cusps[0] + _length;
            for (int i = 0; i < _cusps.Length; i++)
            {
                if (_cusps[i] <= r) runStart = _cusps[i];
            }

            for (int i = _cusps.Length - 1; i >= 0; i--)
            {
                if (_cusps[i] > r) runEnd = _cusps[i];
            }

            runStart += offset;
            runEnd += offset;
        }

        private void Pose(bool snap, float dt, float travelled)
        {
            Vector3 position = PointAt(_distance);
            Vector3 forward = FacingAt(_distance);
            Transform t = transform;
            t.position = position;
            if (forward.sqrMagnitude > 1e-6f)
            {
                Quaternion look = Quaternion.LookRotation(forward.normalized, Vector3.up);
                t.rotation = snap ? look : Quaternion.RotateTowards(t.rotation, look, _turnRate * dt);
            }

            if (travelled > 0f)
            {
                float roll = IsReverseSegment(Segment(_distance)) ? -travelled : travelled;
                for (int i = 0; i < _wheels.Length; i++)
                {
                    if (_wheels[i] == null) continue;
                    // a negative radius marks a wheel mounted mirrored (turned 180 deg): it spins the other way
                    float r = i < _wheelRadii.Length && Mathf.Abs(_wheelRadii[i]) > 0.01f ? _wheelRadii[i] : 0.4f;
                    _wheels[i].Rotate(roll / r * Mathf.Rad2Deg, 0f, 0f, Space.Self);
                }
            }
        }

        private void Swap(int i)
        {
            if (i < _swapBefore.Length && _swapBefore[i] != null) _swapBefore[i].SetActive(false);
            if (i < _swapAfter.Length && _swapAfter[i] != null) _swapAfter[i].SetActive(true);
        }

        private void ResetStrips()
        {
            for (int i = 0; i < _swapBefore.Length; i++)
            {
                if (_swapBefore[i] != null) _swapBefore[i].SetActive(true);
                if (i < _swapAfter.Length && _swapAfter[i] != null) _swapAfter[i].SetActive(false);
            }
        }
    }
}
