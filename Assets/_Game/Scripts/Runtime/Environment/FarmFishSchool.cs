using UnityEngine;

namespace AlienDefense.Environment
{
    /// <summary>Decorative fish for the Level 02 fish lake. ONE component drives every fish: each swims its own
    /// slowly drifting loop inside the lake ellipse, wags its tail child, dips and rises, and now and then comes up
    /// to the surface. On every feeding beat (the zombie on the pier throws feed) the fish nearest the pier swim to
    /// the feeding spot and a few ripple rings spread on the water. Ripples are opaque rings that grow while they
    /// sink under the surface, so the lake needs no extra transparent draws. Pure Transform math, no physics, no
    /// allocation per frame; nothing runs while the water renderer is off screen.</summary>
    public sealed class FarmFishSchool : MonoBehaviour
    {
        [SerializeField]
        private Transform[] _fish = new Transform[0];

        [SerializeField]
        private Transform[] _tails = new Transform[0];

        [SerializeField]
        private Transform[] _ripples = new Transform[0];

        [SerializeField]
        private Renderer _visibilityRenderer;

        [SerializeField]
        [Tooltip("Lake centre (world) and radii on X / Z; fish stay inside radii * 0.8.")]
        private Vector3 _centre;

        [SerializeField]
        private Vector2 _radii = new Vector2(5f, 6f);

        [SerializeField]
        private float _surfaceY;

        [SerializeField, Min(0.1f)]
        private float _depth = 0.45f;

        [SerializeField]
        private Vector3 _feedPoint;

        [SerializeField, Min(0.5f)]
        [Tooltip("Seconds between two throws of feed (match the feeding zombie's clip length).")]
        private float _feedPeriod = 2.4f;

        [SerializeField, Range(0f, 1f)]
        [Tooltip("Where in the feeding period the feed lands on the water.")]
        private float _feedPhase = 0.55f;

        [SerializeField, Min(0)]
        private int _feedersCount = 4;

        [SerializeField, Min(0.1f)]
        private float _swimSpeed = 0.7f;

        private float[] _angle;
        private float[] _orbit;
        private float[] _speed;
        private float[] _phase;
        private const float Inactive = -100f;
        private float[] _rippleAge;
        private int _nextRipple;
        private float _feedClock;
        private bool _ready;

        public void Configure(Transform[] fish, Transform[] tails, Transform[] ripples, Renderer visibility, Vector3 centre, Vector2 radii,
            float surfaceY, float depth, Vector3 feedPoint, float feedPeriod, float feedPhase, int feeders)
        {
            _fish = fish;
            _tails = tails;
            _ripples = ripples;
            _visibilityRenderer = visibility;
            _centre = centre;
            _radii = radii;
            _surfaceY = surfaceY;
            _depth = depth;
            _feedPoint = feedPoint;
            _feedPeriod = feedPeriod;
            _feedPhase = feedPhase;
            _feedersCount = feeders;
        }

        private void Awake()
        {
            int n = _fish.Length;
            _angle = new float[n];
            _orbit = new float[n];
            _speed = new float[n];
            _phase = new float[n];
            var random = new System.Random(1777);
            for (int i = 0; i < n; i++)
            {
                _angle[i] = (float)random.NextDouble() * Mathf.PI * 2f;
                _orbit[i] = 0.35f + 0.45f * (float)random.NextDouble();
                _speed[i] = (0.75f + 0.5f * (float)random.NextDouble()) * (i % 3 == 0 ? -1f : 1f);
                _phase[i] = (float)random.NextDouble() * 10f;
            }

            _rippleAge = new float[_ripples.Length];
            for (int i = 0; i < _ripples.Length; i++)
            {
                _rippleAge[i] = Inactive;
                if (_ripples[i] != null) _ripples[i].gameObject.SetActive(false);
            }

            _ready = n > 0;
        }

        private void Update()
        {
            if (!_ready || (_visibilityRenderer != null && !_visibilityRenderer.isVisible))
            {
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            float t = Time.time;
            float previousClock = _feedClock;
            _feedClock = Mathf.Repeat(_feedClock + dt / _feedPeriod, 1f);
            bool feedLanded = previousClock < _feedPhase && _feedClock >= _feedPhase
                || previousClock > _feedClock && _feedPhase <= _feedClock;
            if (feedLanded)
            {
                Ripple(_feedPoint, 0f);
                Ripple(_feedPoint + new Vector3(0.45f, 0f, -0.3f), 0.15f);
            }

            float feeding = Mathf.Clamp01(Mathf.Sin(_feedClock * Mathf.PI * 2f) * 0.5f + 0.5f);
            for (int i = 0; i < _fish.Length; i++)
            {
                Transform f = _fish[i];
                if (f == null) continue;
                _angle[i] += _speed[i] * _swimSpeed * dt / Mathf.Max(0.6f, _orbit[i] * Mathf.Max(_radii.x, _radii.y));
                float drift = 0.12f * Mathf.Sin(t * 0.13f + _phase[i]);
                float r = Mathf.Clamp(_orbit[i] + drift, 0.2f, 0.8f);
                var target = new Vector3(_centre.x + Mathf.Cos(_angle[i]) * _radii.x * r, 0f, _centre.z + Mathf.Sin(_angle[i]) * _radii.y * r);
                if (i < _feedersCount)
                {
                    // feeders hover around the feeding spot, crowding in when feed lands
                    Vector3 feed = _feedPoint + new Vector3(Mathf.Cos(_angle[i] * 2f) * 0.9f, 0f, Mathf.Sin(_angle[i] * 2f) * 0.7f);
                    target = Vector3.Lerp(target, feed, 0.55f + 0.4f * feeding);
                }

                // surface now and then, otherwise cruise below it
                float rise = Mathf.Max(0f, Mathf.Sin(t * 0.35f + _phase[i] * 1.7f) - 0.75f) * 4f;
                if (i < _feedersCount) rise = Mathf.Max(rise, feeding * 0.8f);
                target.y = Mathf.Lerp(_surfaceY - _depth, _surfaceY - 0.06f, Mathf.Clamp01(rise)) + 0.04f * Mathf.Sin(t * 1.3f + _phase[i]);

                Vector3 position = f.position;
                Vector3 to = target - position;
                Vector3 step = Vector3.ClampMagnitude(to, _swimSpeed * 1.6f * dt);
                f.position = position + step;
                Vector3 heading = new Vector3(to.x, 0f, to.z);
                if (heading.sqrMagnitude > 1e-4f)
                {
                    f.rotation = Quaternion.RotateTowards(f.rotation, Quaternion.LookRotation(heading.normalized, Vector3.up), 120f * dt);
                }

                if (i < _tails.Length && _tails[i] != null)
                {
                    float wag = Mathf.Sin(t * (7f + i % 3) + _phase[i]) * (22f + 18f * Mathf.Clamp01(step.magnitude / Mathf.Max(1e-4f, dt) / _swimSpeed));
                    _tails[i].localRotation = Quaternion.Euler(0f, wag, 0f);
                }

                if (rise > 0.95f && Mathf.Repeat(t + _phase[i], 3.1f) < dt)
                {
                    Ripple(new Vector3(f.position.x, 0f, f.position.z), 0f);
                }
            }

            for (int i = 0; i < _ripples.Length; i++)
            {
                if (_rippleAge[i] <= Inactive || _ripples[i] == null) continue;
                _rippleAge[i] += dt;
                float k = Mathf.Max(0f, _rippleAge[i]) / 1.6f;
                if (k >= 1f)
                {
                    _rippleAge[i] = Inactive;
                    _ripples[i].gameObject.SetActive(false);
                    continue;
                }

                Transform ring = _ripples[i];
                float s = Mathf.Lerp(0.25f, 1.3f, k);
                ring.localScale = new Vector3(s, 1f, s);
                Vector3 p = ring.position;
                p.y = _surfaceY + 0.015f - k * k * 0.05f; // sinks below the surface as it fades
                ring.position = p;
            }
        }

        private void Ripple(Vector3 at, float delay)
        {
            if (_ripples.Length == 0) return;
            int i = _nextRipple;
            _nextRipple = (_nextRipple + 1) % _ripples.Length;
            if (_ripples[i] == null) return;
            _rippleAge[i] = -delay;
            _ripples[i].position = new Vector3(at.x, _surfaceY + 0.015f, at.z);
            _ripples[i].localScale = new Vector3(0.25f, 1f, 0.25f);
            _ripples[i].gameObject.SetActive(true);
        }
    }
}
