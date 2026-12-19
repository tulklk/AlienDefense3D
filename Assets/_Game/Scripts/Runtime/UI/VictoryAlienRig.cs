using System;
using UnityEngine;

namespace AlienDefense.UI
{
    /// <summary>The victory mascot (PF_VictoryAlien_UpperBody): the green alien in the purple suit, upper body only, rigged with
    /// Unity 2D Animation (Sprite Skin on body / arms; head, eyes and mouth ride the Head bone and are never deformed).
    /// The body language is in the AC_VictoryAlien clips; this component owns the face (sprite swaps: blink, happy eyes, mouth),
    /// the cheers that keep coming while the panel is open, and forwards the clips' animation events. Unscaled time throughout.</summary>
    public sealed class VictoryAlienRig : MonoBehaviour
    {
        private static readonly int EnterState = Animator.StringToHash("Victory_Enter");
        private static readonly int IdleState = Animator.StringToHash("Victory_HappyIdle");
        private static readonly int SpecialCheerTrigger = Animator.StringToHash("SpecialCheer");
        private static readonly int CelebrateTrigger = Animator.StringToHash("Celebrate");

        [SerializeField] private Animator _animator;
        [SerializeField] private Transform _handLeft;
        [SerializeField] private Transform _handRight;
        [SerializeField] private Transform _head;

        [Header("Face (sprite swap on the Head bone)")]
        [SerializeField] private SpriteRenderer _eyes;
        [SerializeField] private SpriteRenderer _mouth;
        [SerializeField] private Sprite _eyesOpen;
        [SerializeField] private Sprite _eyesClosed;
        [SerializeField] private Sprite _mouthOpen;
        [SerializeField] private Sprite _mouthSmile;

        [Header("Timing (seconds, unscaled)")]
        [SerializeField] private Vector2 _blinkInterval = new Vector2(1.8f, 4.2f);
        [SerializeField] private Vector2 _laughTime = new Vector2(3.5f, 6f);
        [SerializeField] private Vector2 _smileTime = new Vector2(1.2f, 2.2f);
        [SerializeField, Tooltip("Happy idle time between two cheers; he keeps celebrating until the panel closes.")] private Vector2 _cheerPause = new Vector2(0.8f, 1.6f);

        private const float BlinkTime = 0.16f;

        private float _nextBlink, _blink = -1f, _happyEyes;
        private float _nextMouth;
        private bool _laughing = true;
        private float _idleTime, _cheerAt;
        private int _extraCheers;
        private bool _inCheer;

        /// <summary>The arms are at their highest. Argument: 0.. for the celebration's peaks, 10.. for the special cheer.</summary>
        public event Action<int> CheerPeak;

        /// <summary>Middle of the fists (the Hand bones start at the wrist and point along the hand).</summary>
        public Vector3 FistLeft => _handLeft.TransformPoint(0.42f, 0f, 0f);
        public Vector3 FistRight => _handRight.TransformPoint(0.42f, 0f, 0f);
        public Transform Head => _head;
        public Animator Animator => _animator;
        public int ExtraCheers => _extraCheers;

        /// <summary>From the first frame of Victory_Enter.</summary>
        public void Restart()
        {
            _animator.Rebind();
            _animator.Play(EnterState, 0, 0f);
            _animator.Update(0f);
            _blink = -1f;
            _happyEyes = 0f;
            _nextBlink = 0.9f;
            _nextMouth = float.MaxValue; // laughs through the whole celebration
            _idleTime = 0f;
            _cheerAt = UnityEngine.Random.Range(_cheerPause.x, _cheerPause.y);
            _extraCheers = 0;
            _inCheer = false;
            SetMouth(true);
            ApplyEyes(false, 1f);
        }

        private void Update()
        {
            Tick(Mathf.Min(Time.unscaledDeltaTime, 0.05f));
        }

        private void Tick(float dt)
        {
            AnimatorStateInfo state = _animator.GetCurrentAnimatorStateInfo(0);
            bool idle = state.shortNameHash == IdleState && !_animator.IsInTransition(0);
            if (idle)
            {
                if (_inCheer || _nextMouth == float.MaxValue)
                {
                    _inCheer = false;
                    _nextMouth = UnityEngine.Random.Range(0.4f, 1.2f); // now and then a quiet smile between two cheers
                    if (_extraCheers % 3 != 2) _nextMouth = 60f;
                }

                _idleTime += dt;
                if (_idleTime >= _cheerAt)
                {
                    CheerAgain();
                }
            }

            UpdateMouth(dt, idle);
            UpdateEyes(dt);
        }

        public void CheerAgain()
        {
            _extraCheers++;
            _inCheer = true;
            _idleTime = 0f;
            _nextMouth = float.MaxValue;
            SetMouth(true);
            _cheerAt = UnityEngine.Random.Range(_cheerPause.x, _cheerPause.y);
            _animator.SetTrigger(_extraCheers % 2 == 1 ? SpecialCheerTrigger : CelebrateTrigger);
        }

        private void UpdateMouth(float dt, bool idle)
        {
            if (!idle || _nextMouth == float.MaxValue) return;
            _nextMouth -= dt;
            if (_nextMouth > 0f) return;
            SetMouth(!_laughing);
            Vector2 range = _laughing ? _laughTime : _smileTime;
            _nextMouth = UnityEngine.Random.Range(range.x, range.y);
        }

        private void SetMouth(bool laughing)
        {
            _laughing = laughing;
            _mouth.sprite = laughing ? _mouthOpen : _mouthSmile;
        }

        private void UpdateEyes(float dt)
        {
            if (_happyEyes > 0f)
            {
                _happyEyes -= dt;
                _nextBlink = Mathf.Max(_nextBlink, 0.6f);
                ApplyEyes(_happyEyes > 0f, 1f);
                return;
            }

            if (_blink >= 0f)
            {
                _blink += dt;
                float u = _blink / BlinkTime;
                if (u >= 1f)
                {
                    _blink = -1f;
                    _nextBlink = UnityEngine.Random.Range(_blinkInterval.x, _blinkInterval.y);
                    ApplyEyes(false, 1f);
                    return;
                }

                // lids come down (only the eye sprite flattens, never the face), shut, open again
                if (u < 0.25f) ApplyEyes(false, 1f - 0.55f * (u / 0.25f));
                else if (u < 0.7f) ApplyEyes(true, 1f);
                else ApplyEyes(false, 0.45f + 0.55f * ((u - 0.7f) / 0.3f));
                return;
            }

            _nextBlink -= dt;
            if (_nextBlink <= 0f) _blink = 0f;
        }

        private void ApplyEyes(bool closed, float openness)
        {
            Sprite sprite = closed ? _eyesClosed : _eyesOpen;
            if (_eyes.sprite != sprite) _eyes.sprite = sprite;
            _eyes.transform.localScale = new Vector3(1f, openness, 1f);
        }

        // ------------------------------------------------------------------ animation events (names are in the clips)

        /// <summary>Clip event at the top of every arm raise.</summary>
        public void OnCheerPeak(int index) => CheerPeak?.Invoke(index);

        /// <summary>Clip event: joyful closed eyes for a moment.</summary>
        public void OnHappyEyes(float seconds)
        {
            _blink = -1f;
            _happyEyes = seconds;
            ApplyEyes(true, 1f);
        }

#if UNITY_EDITOR
        public void EditorSetup(Animator animator, Transform handLeft, Transform handRight, Transform head, SpriteRenderer eyes, SpriteRenderer mouth,
            Sprite eyesOpen, Sprite eyesClosed, Sprite mouthOpen, Sprite mouthSmile)
        {
            _animator = animator;
            _handLeft = handLeft;
            _handRight = handRight;
            _head = head;
            _eyes = eyes;
            _mouth = mouth;
            _eyesOpen = eyesOpen;
            _eyesClosed = eyesClosed;
            _mouthOpen = mouthOpen;
            _mouthSmile = mouthSmile;
        }
#endif
    }
}
