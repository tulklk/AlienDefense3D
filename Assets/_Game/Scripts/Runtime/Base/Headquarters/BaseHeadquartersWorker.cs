using AlienDefense.Towers;
using UnityEngine;

namespace AlienDefense.Base.Headquarters
{
    /// <summary>One alien crew member inside the headquarters dome (decoration only: no collider, no NavMesh, never
    /// seen by enemies, towers or the tractor beam). Three routines:
    /// - Work: loops its work clip at its station.
    /// - LookAround: loops its clip and slowly turns its head-and-body a few degrees left and right (the commander
    ///   watching the hologram and the windows).
    /// - Shuttle: works at station A, walks a short straight line to station B, works there, walks back. Positions
    ///   are in the parent's local space so the whole base can be moved, rotated or scaled.
    /// No allocations, no Find/GetComponent per frame; the Animator culls itself when the base is off screen.</summary>
    public sealed class BaseHeadquartersWorker : MonoBehaviour, IVisualOnlyComponent
    {
        public enum Routine
        {
            Work = 0,
            LookAround = 1,
            Shuttle = 2,
        }

        [SerializeField]
        private Animator _animator;

        [SerializeField]
        private Routine _routine = Routine.Work;

        [SerializeField]
        [Tooltip("Animator state looped while standing (Work / Idle).")]
        private string _stationState = "Work";

        [SerializeField]
        [Tooltip("Animator state used while walking (Shuttle only).")]
        private string _walkState = "Walk";

        [SerializeField, Range(0.5f, 1.5f)]
        private float _animationSpeed = 1f;

        [SerializeField, Range(0f, 1f)]
        [Tooltip("Normalized start time, so workers sharing a clip do not move in sync.")]
        private float _startOffset;

        [Header("Look Around")]
        [SerializeField, Range(0f, 60f)]
        private float _lookYaw = 28f;

        [SerializeField, Min(1f)]
        private float _lookPeriod = 9f;

        [Header("Shuttle (parent local space)")]
        [SerializeField]
        private Vector3 _stationA;

        [SerializeField]
        private float _yawAtA;

        [SerializeField]
        private Vector3 _stationB;

        [SerializeField]
        private float _yawAtB;

        [SerializeField, Min(0.1f)]
        private float _walkSpeed = 0.55f;

        [SerializeField]
        private Vector2 _pauseSeconds = new Vector2(3f, 6f);

        [SerializeField, Min(30f)]
        private float _turnSpeed = 220f;

        private int _stationHash;
        private int _walkHash;
        private float _restYaw;
        private float _phase;

        // Shuttle state
        private bool _walking;
        private bool _towardsB;
        private float _timer;
        private float _targetYaw;

        private void Awake()
        {
            _stationHash = Animator.StringToHash(_stationState);
            _walkHash = Animator.StringToHash(_walkState);
            _restYaw = transform.localEulerAngles.y;
            _phase = _startOffset * Mathf.PI * 2f;
        }

        private void OnEnable()
        {
            if (_animator != null)
            {
                _animator.speed = _animationSpeed;
                _animator.Play(_stationHash, 0, _startOffset);
            }

            if (_routine == Routine.Shuttle)
            {
                transform.localPosition = _stationA;
                _targetYaw = _yawAtA;
                SetYaw(_yawAtA);
                _walking = false;
                _towardsB = true;
                _timer = Mathf.Lerp(_pauseSeconds.x, _pauseSeconds.y, _startOffset);
            }
        }

        private void Update()
        {
            switch (_routine)
            {
                case Routine.LookAround:
                    float yaw = _restYaw + Mathf.Sin(Time.time * (Mathf.PI * 2f / _lookPeriod) + _phase) * _lookYaw;
                    SetYaw(yaw);
                    break;
                case Routine.Shuttle:
                    UpdateShuttle(Time.deltaTime);
                    break;
            }
        }

        private void UpdateShuttle(float deltaTime)
        {
            float currentYaw = transform.localEulerAngles.y;
            SetYaw(Mathf.MoveTowardsAngle(currentYaw, _targetYaw, _turnSpeed * deltaTime));

            if (!_walking)
            {
                _timer -= deltaTime;
                if (_timer > 0f)
                {
                    return;
                }

                Vector3 to = (_towardsB ? _stationB : _stationA) - transform.localPosition;
                to.y = 0f;
                _targetYaw = to.sqrMagnitude > 0.0001f ? Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg : currentYaw;
                _walking = true;
                CrossFade(_walkHash);
                return;
            }

            Vector3 target = _towardsB ? _stationB : _stationA;
            transform.localPosition = Vector3.MoveTowards(transform.localPosition, target, _walkSpeed * deltaTime);
            if ((transform.localPosition - target).sqrMagnitude > 0.0004f)
            {
                return;
            }

            transform.localPosition = target;
            _walking = false;
            _targetYaw = _towardsB ? _yawAtB : _yawAtA;
            _towardsB = !_towardsB;
            _timer = Random.Range(_pauseSeconds.x, _pauseSeconds.y);
            CrossFade(_stationHash);
        }

        private void CrossFade(int hash)
        {
            if (_animator != null && _animator.isActiveAndEnabled)
            {
                _animator.CrossFadeInFixedTime(hash, 0.25f, 0);
            }
        }

        private void SetYaw(float yaw)
        {
            transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        }

#if UNITY_EDITOR
        public void EditorSetup(Animator animator, Routine routine, string stationState, string walkState, float animationSpeed,
            float startOffset, Vector3 stationA, float yawAtA, Vector3 stationB, float yawAtB)
        {
            _animator = animator;
            _routine = routine;
            _stationState = stationState;
            _walkState = walkState;
            _animationSpeed = animationSpeed;
            _startOffset = startOffset;
            _stationA = stationA;
            _yawAtA = yawAtA;
            _stationB = stationB;
            _yawAtB = yawAtB;
        }
#endif
    }
}
