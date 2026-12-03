using UnityEngine;

namespace AlienDefense.Environment
{
    /// <summary>Tiny decorative farm animal (pig, chicken) with no Animator: wanders inside its pen rectangle, stops
    /// to peck / sniff (the body pitches down and back up), trots with a little bob, and chickens flap now and then.
    /// Pure Transform animation, one seeded random per animal, nothing runs while it is off screen. Never touches
    /// gameplay; the pen rectangle keeps it off the enemy road and away from build nodes.</summary>
    public sealed class FarmCritter : MonoBehaviour
    {
        [SerializeField]
        private Transform _body;

        [SerializeField]
        private Transform[] _wings = new Transform[0];

        [SerializeField]
        private Renderer _visibilityRenderer;

        [SerializeField]
        private Vector3 _penCenter;

        [SerializeField]
        private Vector2 _penHalfSize = new Vector2(2f, 2f);

        [SerializeField, Min(0.05f)]
        private float _speed = 0.6f;

        [SerializeField, Range(0f, 80f)]
        private float _peckPitch = 35f;

        [SerializeField, Min(0.5f)]
        private float _stepRate = 6f;

        [SerializeField, Min(0f)]
        private float _bob = 0.04f;

        [SerializeField]
        private int _seed = 1;

        [SerializeField, Range(0f, 1f)]
        [Tooltip("Chance that an idle pick becomes a long rest (lying down). 0 = never.")]
        private float _restChance;

        [SerializeField, Range(0f, 90f)]
        private float _restRoll = 80f;

        [SerializeField]
        [Tooltip("Body offset while lying on its side (keeps the rolled body above the ground).")]
        private Vector3 _restOffset = new Vector3(0f, 0.28f, 0f);

        private enum State { Idle, Walk, Peck, Rest }

        private State _state;
        private float _timer;
        private Vector3 _target;
        private System.Random _random;
        private float _phase;
        private float _flap;
        private Vector3 _bodyRest;

        public void Configure(Transform body, Transform[] wings, Renderer visibility, Vector3 penCenter, Vector2 penHalfSize, float speed, float peckPitch, float bob, int seed)
        {
            _body = body;
            _wings = wings ?? new Transform[0];
            _visibilityRenderer = visibility;
            _penCenter = penCenter;
            _penHalfSize = penHalfSize;
            _speed = speed;
            _peckPitch = peckPitch;
            _bob = bob;
            _seed = seed;
        }

        public void ConfigureRest(float chance, float roll, Vector3 offset)
        {
            _restChance = chance;
            _restRoll = roll;
            _restOffset = offset;
        }

        private void Awake()
        {
            _random = new System.Random(_seed);
            _bodyRest = _body != null ? _body.localPosition : Vector3.zero;
            _timer = Rand(0.2f, 2f);
            _state = State.Idle;
        }

        private float Rand(float a, float b) => a + (float)_random.NextDouble() * (b - a);

        private void Update()
        {
            if (_visibilityRenderer != null && !_visibilityRenderer.isVisible)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            _timer -= dt;
            switch (_state)
            {
                case State.Walk:
                    Walk(dt);
                    break;
                case State.Peck:
                    Peck();
                    break;
                case State.Rest:
                    Rest(dt);
                    break;
                default:
                    Settle(dt);
                    break;
            }

            if (_timer <= 0f)
            {
                NextState();
            }

            if (_wings.Length > 0)
            {
                _flap = Mathf.Max(0f, _flap - dt);
                float a = _flap > 0f ? Mathf.Sin(_flap * 40f) * 45f : 0f;
                for (int i = 0; i < _wings.Length; i++)
                {
                    if (_wings[i] != null) _wings[i].localRotation = Quaternion.Euler(0f, 0f, (i % 2 == 0 ? 1f : -1f) * a);
                }
            }
        }

        private void NextState()
        {
            float r = (float)_random.NextDouble();
            if (_state == State.Rest)
            {
                // stand back up smoothly before doing anything else
                _state = State.Idle;
                _timer = Rand(1.4f, 2.2f);
                return;
            }

            if (_restChance > 0f && _random.NextDouble() < _restChance)
            {
                _state = State.Rest;
                _timer = Rand(6f, 12f);
                return;
            }

            if (r < 0.45f)
            {
                _state = State.Walk;
                _target = _penCenter + new Vector3(Rand(-_penHalfSize.x, _penHalfSize.x), 0f, Rand(-_penHalfSize.y, _penHalfSize.y));
                _timer = 6f;
            }
            else if (r < 0.85f)
            {
                _state = State.Peck;
                _timer = Rand(1.2f, 3f);
                _phase = 0f;
            }
            else
            {
                _state = State.Idle;
                _timer = Rand(0.8f, 2.2f);
                if (_wings.Length > 0 && _random.NextDouble() < 0.5) _flap = 0.6f;
            }
        }

        private void Walk(float dt)
        {
            Transform t = transform;
            Vector3 to = _target - t.position;
            to.y = 0f;
            float d = to.magnitude;
            if (d < 0.08f)
            {
                _timer = 0f;
                Settle(dt);
                return;
            }

            Vector3 dir = to / d;
            t.rotation = Quaternion.RotateTowards(t.rotation, Quaternion.LookRotation(dir, Vector3.up), 300f * dt);
            t.position += dir * Mathf.Min(d, _speed * dt);
            _phase += dt * _stepRate;
            if (_body != null)
            {
                _body.localPosition = _bodyRest + Vector3.up * (Mathf.Abs(Mathf.Sin(_phase)) * _bob);
                _body.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(_phase) * 4f);
            }
        }

        private void Peck()
        {
            _phase += Time.deltaTime * 5f;
            float dip = Mathf.Clamp01(Mathf.Sin(_phase) * 1.4f);
            if (_body != null)
            {
                _body.localPosition = _bodyRest;
                _body.localRotation = Quaternion.Euler(dip * _peckPitch, 0f, 0f);
            }
        }

        /// <summary>Lie down on one side (roll), breathe slowly; NextState makes it get back up via Settle.</summary>
        private void Rest(float dt)
        {
            if (_body == null) return;
            _phase += dt * 1.6f;
            Vector3 target = _bodyRest + _restOffset + Vector3.up * (Mathf.Sin(_phase) * 0.01f);
            _body.localPosition = Vector3.MoveTowards(_body.localPosition, target, dt * 0.8f);
            _body.localRotation = Quaternion.RotateTowards(_body.localRotation, Quaternion.Euler(0f, 0f, _restRoll), 140f * dt);
        }

        private void Settle(float dt)
        {
            if (_body == null) return;
            _body.localPosition = Vector3.MoveTowards(_body.localPosition, _bodyRest, dt);
            _body.localRotation = Quaternion.RotateTowards(_body.localRotation, Quaternion.identity, 120f * dt);
        }
    }
}
