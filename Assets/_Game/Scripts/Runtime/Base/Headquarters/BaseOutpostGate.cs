using AlienDefense.Towers;
using UnityEngine;

namespace AlienDefense.Base.Headquarters
{
    /// <summary>Security gate of the UFO Base outpost (decoration only: no collider, never blocks anything). The two
    /// leaves slide apart, stay open a while, then slide shut and stay closed a while - a calm cycle, not a gate that
    /// keeps flapping. While the gate is off screen the timer runs but the leaves are not re-posed. No allocations,
    /// no Find / GetComponent per frame.</summary>
    public sealed class BaseOutpostGate : MonoBehaviour, IVisualOnlyComponent
    {
        [SerializeField]
        private Transform _leafLeft;

        [SerializeField]
        private Transform _leafRight;

        [SerializeField]
        [Tooltip("Local X distance each leaf slides sideways when open.")]
        private float _slide = 1.45f;

        [SerializeField, Min(0.5f)]
        private float _closedSeconds = 9f;

        [SerializeField, Min(0.5f)]
        private float _openSeconds = 7f;

        [SerializeField, Min(0.2f)]
        private float _moveSeconds = 2.2f;

        [SerializeField, Range(0f, 1f)]
        private float _startOffset;

        [SerializeField]
        [Tooltip("Visibility probe (the gate's own renderer).")]
        private Renderer _visibility;

        private Vector3 _leftClosed;
        private Vector3 _rightClosed;
        private float _cycle;
        private float _time;

        private void Awake()
        {
            if (_leafLeft != null) _leftClosed = _leafLeft.localPosition;
            if (_leafRight != null) _rightClosed = _leafRight.localPosition;
            _cycle = _closedSeconds + _openSeconds + _moveSeconds * 2f;
            _time = _startOffset * _cycle;
            Apply(Openness(_time));
        }

        private void Update()
        {
            _time += Time.deltaTime;
            if (_time >= _cycle)
            {
                _time -= _cycle;
            }

            if (_visibility != null && !_visibility.isVisible)
            {
                return;
            }

            Apply(Openness(_time));
        }

        /// <summary>0 = shut, 1 = fully open, eased in and out.</summary>
        private float Openness(float t)
        {
            if (t < _closedSeconds) return 0f;
            t -= _closedSeconds;
            if (t < _moveSeconds) return Mathf.SmoothStep(0f, 1f, t / _moveSeconds);
            t -= _moveSeconds;
            if (t < _openSeconds) return 1f;
            t -= _openSeconds;
            return Mathf.SmoothStep(1f, 0f, Mathf.Clamp01(t / _moveSeconds));
        }

        private void Apply(float open)
        {
            if (_leafLeft != null) _leafLeft.localPosition = _leftClosed + new Vector3(-_slide * open, 0f, 0f);
            if (_leafRight != null) _leafRight.localPosition = _rightClosed + new Vector3(_slide * open, 0f, 0f);
        }

#if UNITY_EDITOR
        public void EditorSetup(Transform leafLeft, Transform leafRight, float slide, Renderer visibility, float startOffset)
        {
            _leafLeft = leafLeft;
            _leafRight = leafRight;
            _slide = slide;
            _visibility = visibility;
            _startOffset = startOffset;
        }
#endif
    }
}
