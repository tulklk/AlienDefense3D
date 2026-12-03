using UnityEngine;

namespace AlienDefense.Towers
{
    /// <summary>Visual missile magazine for launcher towers (Quantum Missile). The active phase model's rockets
    /// (children named "Rocket_*", built by ShowcaseTowerBuilder) sit on the turret; every shot launches the rocket its
    /// muzzle is parked on - the muzzle follows a loaded rocket's nose, so the warhead visibly leaves from it - and that
    /// rocket disappears. When the last one is gone the whole rack reloads (rockets rise back in, staggered).
    ///
    /// Purely visual: listens to <see cref="TowerAttackController.FiredFromMuzzle"/>; never changes damage, fire rate,
    /// targeting or which muzzle fires - it only moves the muzzle transforms of its own instance to a rocket's nose
    /// (restored on phase change / disable). Fixed arrays, no allocation per shot.</summary>
    [DisallowMultipleComponent]
    public sealed class TowerMissileMagazine : MonoBehaviour
    {
        private const int MaxRockets = 32;
        private const int MaxMuzzles = 8;

        private enum Slot : byte { Ready, Launching, Spent, Reloading }

        [SerializeField] private TowerAttackController _attack;
        [SerializeField] private TowerPhaseVisualController _phases;

        [SerializeField, Tooltip("Rocket parts are the active model's children whose name starts with this.")]
        private string _rocketPrefix = "Rocket_";

        [SerializeField, Tooltip("Nose of a rocket in its own local space (rockets point along local +Y).")]
        private Vector3 _noseLocal = new Vector3(0f, 0.47f, 0f);

        [SerializeField, Range(0.04f, 0.4f)] private float _launchTime = 0.12f;
        [SerializeField, Min(0f), Tooltip("Distance (rocket local units) a rocket slides out while it launches.")]
        private float _launchSlide = 0.45f;
        [SerializeField, Range(0f, 3f), Tooltip("Pause between the last launch and the reload.")]
        private float _reloadDelay = 0.55f;
        [SerializeField, Range(0f, 0.3f)] private float _reloadStagger = 0.06f;
        [SerializeField, Range(0.05f, 0.6f)] private float _reloadTime = 0.24f;

        private readonly Transform[] _rockets = new Transform[MaxRockets];
        private readonly Vector3[] _restPos = new Vector3[MaxRockets];
        private readonly Vector3[] _restScale = new Vector3[MaxRockets];
        private readonly Slot[] _state = new Slot[MaxRockets];
        private readonly float[] _time = new float[MaxRockets];
        private readonly bool[] _claimed = new bool[MaxRockets];
        private int _count;
        private int _next;

        private readonly Transform[] _muzzles = new Transform[MaxMuzzles];
        private readonly Vector3[] _muzzleRest = new Vector3[MaxMuzzles];
        private readonly int[] _muzzleRocket = new int[MaxMuzzles];
        private int _muzzleCount;

        private float _reloadTimer = -1f;
        private bool _animating;

        public int Capacity => _count;

        public int Loaded
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _count; i++) if (_state[i] == Slot.Ready) n++;
                return n;
            }
        }

        private void Awake()
        {
            if (_attack == null) _attack = GetComponent<TowerAttackController>();
            if (_phases == null) _phases = GetComponent<TowerPhaseVisualController>();
            if (_attack != null) _attack.FiredFromMuzzle += HandleFired;
            if (_phases != null) _phases.PhaseChanged += HandlePhaseChanged;
        }

        private bool _started;

        private void Start()
        {
            _started = true;
            Bind();
        }

        private void OnDestroy()
        {
            if (_attack != null) _attack.FiredFromMuzzle -= HandleFired;
            if (_phases != null) _phases.PhaseChanged -= HandlePhaseChanged;
        }

        private void OnDisable() => Release();

        private void OnEnable()
        {
            if (_started) Bind(); // Start binds the first time (anchors are ready by then)
        }

        private void HandlePhaseChanged(int previous, int phase)
        {
            Release();
            Bind();
        }

        /// <summary>Collects the active model's rockets and muzzles and parks each muzzle on a loaded rocket.</summary>
        private void Bind()
        {
            _count = 0;
            _muzzleCount = 0;
            _next = 0;
            _reloadTimer = -1f;
            _animating = false;
            TowerVisualAnchors anchors = _phases != null ? _phases.ActiveAnchors : null;
            Transform model = anchors != null ? anchors.transform : transform;
            Collect(model);
            for (int i = 0; i < _count; i++)
            {
                _restPos[i] = _rockets[i].localPosition;
                _restScale[i] = _rockets[i].localScale;
                _state[i] = Slot.Ready;
                _claimed[i] = false;
            }

            Transform[] muzzles = anchors != null ? anchors.Muzzles : null;
            if (muzzles != null)
            {
                for (int i = 0; i < muzzles.Length && _muzzleCount < MaxMuzzles; i++)
                {
                    if (muzzles[i] == null) continue;
                    _muzzles[_muzzleCount] = muzzles[i];
                    _muzzleRest[_muzzleCount] = muzzles[i].localPosition;
                    _muzzleRocket[_muzzleCount] = -1;
                    _muzzleCount++;
                }
            }

            for (int m = 0; m < _muzzleCount; m++) Park(m);
        }

        private void Collect(Transform node)
        {
            for (int i = 0; i < node.childCount && _count < MaxRockets; i++)
            {
                Transform child = node.GetChild(i);
                if (child.name.StartsWith(_rocketPrefix, System.StringComparison.Ordinal))
                {
                    _rockets[_count++] = child;
                }

                Collect(child);
            }
        }

        /// <summary>Puts every rocket back and returns the muzzles to their authored positions.</summary>
        private void Release()
        {
            for (int i = 0; i < _count; i++)
            {
                if (_rockets[i] == null) continue;
                _rockets[i].gameObject.SetActive(true);
                _rockets[i].localPosition = _restPos[i];
                _rockets[i].localScale = _restScale[i];
            }

            for (int m = 0; m < _muzzleCount; m++)
            {
                if (_muzzles[m] != null) _muzzles[m].localPosition = _muzzleRest[m];
            }

            _count = 0;
            _muzzleCount = 0;
        }

        private void Park(int m)
        {
            if (_muzzleRocket[m] >= 0) _claimed[_muzzleRocket[m]] = false;
            _muzzleRocket[m] = -1;
            for (int k = 0; k < _count; k++)
            {
                int r = (_next + k) % _count;
                if (_state[r] != Slot.Ready || _claimed[r]) continue;
                _muzzleRocket[m] = r;
                _claimed[r] = true;
                _next = (r + 1) % _count;
                return;
            }
        }

        private void HandleFired(Transform muzzle)
        {
            if (_count == 0) return;
            int m = 0;
            while (m < _muzzleCount && _muzzles[m] != muzzle) m++;
            if (m == _muzzleCount) return;

            int r = _muzzleRocket[m];
            if (r >= 0 && _state[r] == Slot.Ready)
            {
                _state[r] = Slot.Launching;
                _time[r] = 0f;
                _claimed[r] = false;
                _animating = true;
            }

            _muzzleRocket[m] = -1;
            Park(m);

            if (_reloadTimer < 0f && !AnyLoaded())
            {
                _reloadTimer = _reloadDelay;
            }
        }

        private bool AnyLoaded()
        {
            for (int i = 0; i < _count; i++) if (_state[i] == Slot.Ready || _state[i] == Slot.Reloading) return true;
            return false;
        }

        private void LateUpdate()
        {
            if (_count == 0) return;
            float dt = Time.deltaTime;

            if (_reloadTimer >= 0f)
            {
                _reloadTimer -= dt;
                if (_reloadTimer < 0f) StartReload();
            }

            if (_animating) Animate(dt);

            // Muzzles ride on their rocket's nose (the turret keeps turning between shots).
            for (int m = 0; m < _muzzleCount; m++)
            {
                int r = _muzzleRocket[m];
                if (r >= 0 && _muzzles[m] != null) _muzzles[m].position = _rockets[r].TransformPoint(_noseLocal);
            }
        }

        private void StartReload()
        {
            for (int i = 0; i < _count; i++)
            {
                _state[i] = Slot.Reloading;
                _time[i] = -i * _reloadStagger;
                _rockets[i].localScale = Vector3.zero;
                _rockets[i].gameObject.SetActive(true);
            }

            _animating = true;
        }

        private void Animate(float dt)
        {
            bool busy = false;
            for (int i = 0; i < _count; i++)
            {
                Transform rocket = _rockets[i];
                switch (_state[i])
                {
                    case Slot.Launching:
                    {
                        _time[i] += dt;
                        float p = Mathf.Clamp01(_time[i] / _launchTime);
                        rocket.localPosition = _restPos[i] + rocket.localRotation * Vector3.up * (_launchSlide * p * _restScale[i].y);
                        rocket.localScale = _restScale[i] * (1f - p);
                        if (p >= 1f)
                        {
                            _state[i] = Slot.Spent;
                            rocket.gameObject.SetActive(false);
                            rocket.localPosition = _restPos[i];
                            rocket.localScale = _restScale[i];
                        }
                        else
                        {
                            busy = true;
                        }

                        break;
                    }
                    case Slot.Reloading:
                    {
                        _time[i] += dt;
                        float p = Mathf.Clamp01(_time[i] / _reloadTime);
                        // Rises out of the rack with a small overshoot.
                        float s = p < 1f ? 1f + 2.2f * Mathf.Pow(p - 1f, 3f) + 1.2f * Mathf.Pow(p - 1f, 2f) : 1f;
                        rocket.localScale = _restScale[i] * Mathf.Max(0f, s);
                        rocket.localPosition = _restPos[i] - rocket.localRotation * Vector3.up * (0.25f * (1f - p) * _restScale[i].y);
                        if (p >= 1f)
                        {
                            _state[i] = Slot.Ready;
                            rocket.localScale = _restScale[i];
                            rocket.localPosition = _restPos[i];
                        }
                        else
                        {
                            busy = true;
                        }

                        break;
                    }
                }
            }

            if (!busy)
            {
                _animating = false;
                for (int m = 0; m < _muzzleCount; m++) if (_muzzleRocket[m] < 0) Park(m);
            }
        }

#if UNITY_EDITOR
        public void EditorSetup(TowerAttackController attack, TowerPhaseVisualController phases)
        {
            _attack = attack;
            _phases = phases;
        }
#endif
    }
}
