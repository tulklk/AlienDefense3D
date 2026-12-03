using UnityEngine;

namespace AlienDefense.UI.Kit
{
    /// <summary>Marks a popup root as a queued main-menu modal. Views call RequestOpen() instead of SetActive(true);
    /// closing is a plain SetActive(false) (OnDisable tells the queue, which opens the next waiting popup). Also plays
    /// a short pop-in on the window when it opens (unscaled time, stops when done).</summary>
    public sealed class MenuModal : MonoBehaviour
    {
        [SerializeField]
        private MenuModalQueue _queue;

        [SerializeField]
        [Tooltip("The window that pops in (scale 0.86 -> 1); the dim backdrop stays still.")]
        private RectTransform _window;

        [SerializeField, Min(0.01f)]
        private float _popDuration = 0.18f;

        private float _popTime = -1f;

        public void Configure(MenuModalQueue queue, RectTransform window)
        {
            _queue = queue;
            _window = window;
        }

        public void RequestOpen()
        {
            if (_queue != null)
            {
                _queue.Request(this);
            }
            else
            {
                gameObject.SetActive(true);
            }
        }

        public void Close()
        {
            _queue?.Cancel(this);
            gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            _popTime = 0f;
            if (_window != null) _window.localScale = Vector3.one * 0.86f;
        }

        private void OnDisable()
        {            if (_window != null) _window.localScale = Vector3.one;
            _queue?.NotifyClosed(this);
        }

        private void Update()
        {
            if (_popTime < 0f || _window == null)
            {
                return;
            }

            _popTime += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(_popTime / _popDuration);
            // ease-out back: a little overshoot reads as "pop"
            float s = 1f + 2.2f * Mathf.Pow(t - 1f, 3f) + 1.2f * Mathf.Pow(t - 1f, 2f);
            _window.localScale = Vector3.one * Mathf.LerpUnclamped(0.86f, 1f, s);
            if (t >= 1f)
            {
                _window.localScale = Vector3.one;
                _popTime = -1f;
            }
        }
    }
}
