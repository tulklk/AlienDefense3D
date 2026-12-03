using AlienDefense.Towers;
using UnityEngine;

namespace AlienDefense.Player.Cockpit
{
    /// <summary>AlienDrive pilot behaviour (visual only). The Animator (AC_AlienDrive_Pilot) loops "Piloting"; every few
    /// seconds (random, never a fixed beat) this fires the FlipSwitches trigger once, the one-shot "PilotFlipsSwitches"
    /// clip plays and returns to Piloting by exit time. While that clip plays, the right-hand switch panel reacts in sync
    /// with the authored reach (normalised-time windows measured from the clip: the hand is on the panel ~0.22-0.55):
    /// each lever flips and its status light comes on, then they reset after the clip.
    ///
    /// Profile showcase: unscaled time (runs whatever the battle pause state). Gameplay: scaled time, so pause freezes the
    /// pilot like the rest of combat. Never touches input, movement, cooldowns or combat; root motion is off.</summary>
    [DisallowMultipleComponent]
    public sealed class UfoPilotAnimationController : MonoBehaviour, IVisualOnlyComponent
    {
        public enum Context { Gameplay, Profile }

        private static readonly int FlipHash = Animator.StringToHash("FlipSwitches");
        private static readonly int FlipStateHash = Animator.StringToHash("PilotFlipsSwitches");

        [SerializeField] private Animator _animator;
        [SerializeField] private Context _context = Context.Gameplay;
        [SerializeField, Tooltip("Seconds between switch interactions in gameplay (min, max).")] private Vector2 _gameplayInterval = new Vector2(8f, 16f);
        [SerializeField, Tooltip("Seconds between switch interactions in the Profile showcase (min, max).")] private Vector2 _profileInterval = new Vector2(6f, 12f);

        [Header("Switch panel feedback (optional)")]
        [SerializeField] private Transform[] _switchLevers = System.Array.Empty<Transform>();
        [SerializeField] private GameObject[] _switchLights = System.Array.Empty<GameObject>();
        [SerializeField, Tooltip("Normalised time of the flip clip at which each lever flips (one per lever).")]
        private float[] _flipTimes = { 0.26f, 0.36f, 0.46f };
        [SerializeField] private float _leverAngle = 32f;

        private float _next;
        private Quaternion[] _leverRest;
        private bool[] _flipped;
        private bool _panelDirty;

        public Context CurrentContext => _context;
        public Animator Animator => _animator;

        private float Now => _context == Context.Profile ? Time.unscaledTime : Time.time;

        private void Awake()
        {
            if (_animator == null) _animator = GetComponentInChildren<Animator>(true);
            _leverRest = new Quaternion[_switchLevers.Length];
            for (int i = 0; i < _switchLevers.Length; i++) _leverRest[i] = _switchLevers[i] != null ? _switchLevers[i].localRotation : Quaternion.identity;
            _flipped = new bool[_switchLevers.Length];
            SetContext(_context);
        }

        private void OnEnable()
        {
            Schedule(0.35f); // first interaction comes a little sooner after the screen / level opens
            ResetPanel();
        }

        /// <summary>Profile showcase = unscaled time; gameplay = scaled time (pause freezes the pilot).</summary>
        public void SetContext(Context context)
        {
            _context = context;
            if (_animator != null)
            {
                _animator.applyRootMotion = false; // the pilot never moves the UFO
                _animator.updateMode = context == Context.Profile ? AnimatorUpdateMode.UnscaledTime : AnimatorUpdateMode.Normal;
                _animator.cullingMode = context == Context.Profile ? AnimatorCullingMode.AlwaysAnimate : AnimatorCullingMode.CullUpdateTransforms;
            }

            Schedule(1f);
        }

        /// <summary>Optional hook: an ability fired - the pilot reacts if he is not already flipping switches.</summary>
        public void RequestSwitchInteraction()
        {
            if (!IsFlipping()) Trigger();
        }

        private void Schedule(float scale)
        {
            Vector2 r = _context == Context.Profile ? _profileInterval : _gameplayInterval;
            _next = Now + Random.Range(r.x, r.y) * scale;
        }

        private bool IsFlipping()
        {
            if (_animator == null || !_animator.isActiveAndEnabled || _animator.runtimeAnimatorController == null) return false;
            AnimatorStateInfo s = _animator.GetCurrentAnimatorStateInfo(0);
            return s.shortNameHash == FlipStateHash || _animator.IsInTransition(0) && _animator.GetNextAnimatorStateInfo(0).shortNameHash == FlipStateHash;
        }

        private void Trigger()
        {
            if (_animator == null || _animator.runtimeAnimatorController == null) return;
            _animator.ResetTrigger(FlipHash);
            _animator.SetTrigger(FlipHash);
        }

        private void Update()
        {
            if (_animator == null || !_animator.isActiveAndEnabled) return;
            if (_context == Context.Gameplay && Time.timeScale <= 0f) return; // paused battle: no scheduling

            bool flipping = IsFlipping();
            if (!flipping && Now >= _next)
            {
                Trigger();
                Schedule(1f);
            }

            UpdatePanel(flipping);
        }

        private void UpdatePanel(bool flipping)
        {
            if (_switchLevers.Length == 0 && _switchLights.Length == 0) return;
            AnimatorStateInfo s = _animator.GetCurrentAnimatorStateInfo(0);
            if (flipping && s.shortNameHash == FlipStateHash)
            {
                float t = s.normalizedTime % 1f;
                for (int i = 0; i < _flipped.Length && i < _flipTimes.Length; i++)
                {
                    if (!_flipped[i] && t >= _flipTimes[i])
                    {
                        _flipped[i] = true;
                        _panelDirty = true;
                        if (_switchLevers[i] != null) _switchLevers[i].localRotation = _leverRest[i] * Quaternion.Euler(_leverAngle * 2f, 0f, 0f);
                        if (i < _switchLights.Length && _switchLights[i] != null) _switchLights[i].SetActive(true);
                    }
                }
            }
            else if (_panelDirty && !flipping)
            {
                ResetPanel();
            }
        }

        private void ResetPanel()
        {
            _panelDirty = false;
            if (_flipped == null) return;
            for (int i = 0; i < _flipped.Length; i++)
            {
                _flipped[i] = false;
                if (_switchLevers[i] != null && _leverRest != null && i < _leverRest.Length) _switchLevers[i].localRotation = _leverRest[i];
            }

            for (int i = 0; i < _switchLights.Length; i++)
            {
                if (_switchLights[i] != null) _switchLights[i].SetActive(false);
            }
        }

#if UNITY_EDITOR
        public void EditorSetup(Animator animator, Transform[] levers, GameObject[] lights, Context context)
        {
            _animator = animator;
            _switchLevers = levers ?? System.Array.Empty<Transform>();
            _switchLights = lights ?? System.Array.Empty<GameObject>();
            _context = context;
        }
#endif
    }
}
