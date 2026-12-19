using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AlienDefense.UI.Kit
{
    /// <summary>Press feedback for any button / card: scales down while held, springs back on release. Only
    /// updates while animating; respects Selectable.interactable when a Selectable is present.</summary>
    public sealed class UiPressScale : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        [SerializeField, Range(0.8f, 1f)]
        private float _pressedScale = 0.93f;

        [SerializeField, Min(1f)]
        private float _speed = 18f;

        private Selectable _selectable;
        private Vector3 _rest = Vector3.one;
        private float _target = 1f;
        private float _current = 1f;
        private bool _animating;

        private void Awake()
        {
            _selectable = GetComponent<Selectable>();
            _rest = transform.localScale;
        }

        private void OnDisable()
        {
            _current = _target = 1f;
            _animating = false;
            transform.localScale = _rest;
        }

        /// <summary>Audio hook (Galactic Audio plays the click), raised on every press with whether the button can act.</summary>
        public static event System.Action<Component, bool> AnyPressed;

        public void OnPointerDown(PointerEventData eventData)
        {
            AnyPressed?.Invoke(this, _selectable == null || _selectable.IsInteractable());
            if (_selectable != null && !_selectable.IsInteractable()) return;
            _target = _pressedScale;
            _animating = true;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _target = 1f;
            _animating = true;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _target = 1f;
            _animating = true;
        }

        private void Update()
        {
            if (!_animating) return;
            _current = Mathf.MoveTowards(_current, _target, _speed * Time.unscaledDeltaTime * 0.1f);
            transform.localScale = _rest * _current;
            if (Mathf.Approximately(_current, _target) && Mathf.Approximately(_target, 1f)) _animating = false;
        }
    }

}
