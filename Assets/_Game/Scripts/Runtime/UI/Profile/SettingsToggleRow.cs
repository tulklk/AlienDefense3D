using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Profile
{
    /// <summary>"[icon] TITLE ...... (o==)" row of the Settings card (prefab Prefabs/UI/Profile/SettingsToggleRow).
    /// A custom pill switch - green track + knob right when on, grey + knob left when off - instead of Unity's
    /// default Toggle graphics. The whole row is the hit area. Dumb view: raises Clicked, shows what it is told.</summary>
    public sealed class SettingsToggleRow : MonoBehaviour
    {
        [SerializeField] private Button _button;
        [SerializeField] private Image _icon;
        [SerializeField] private TMP_Text _title;
        [SerializeField] private Image _track;
        [SerializeField] private RectTransform _knob;
        [SerializeField] private Color _onColor = new Color(0.27f, 0.85f, 0.3f);
        [SerializeField] private Color _offColor = new Color(0.55f, 0.6f, 0.68f);
        [SerializeField, Min(0f)] private float _knobTravel = 46f;

        private Tween _slide;
        private bool _isOn;
        private bool _hasValue;

        public event Action Clicked;

        public bool IsOn => _isOn;

        public void Wire(Button button, Image icon, TMP_Text title, Image track, RectTransform knob)
        {
            _button = button;
            _icon = icon;
            _title = title;
            _track = track;
            _knob = knob;
        }

        private void Awake()
        {
            if (_button != null)
            {
                _button.onClick.AddListener(HandleClick);
            }
        }

        private void OnDestroy()
        {
            if (_button != null)
            {
                _button.onClick.RemoveListener(HandleClick);
            }

            _slide?.Kill();
        }

        private void HandleClick()
        {
            Clicked?.Invoke();
        }

        public void SetContent(Sprite icon, string title)
        {
            if (_icon != null)
            {
                _icon.sprite = icon;
                _icon.enabled = icon != null;
            }

            if (_title != null)
            {
                _title.text = title;
            }
        }

        public void SetOn(bool on, bool animate)
        {
            bool changed = !_hasValue || on != _isOn;
            _isOn = on;
            _hasValue = true;
            if (_track != null)
            {
                _track.color = on ? _onColor : _offColor;
            }

            if (_knob == null)
            {
                return;
            }

            float x = on ? _knobTravel : -_knobTravel;
            _slide?.Kill();
            if (animate && changed && isActiveAndEnabled)
            {
                RectTransform knob = _knob; // generic tween: the DOTween UI module is not referenced here
                _slide = DOTween.To(() => knob.anchoredPosition.x, v => knob.anchoredPosition = new Vector2(v, knob.anchoredPosition.y), x, 0.14f)
                    .SetEase(Ease.OutQuad).SetUpdate(true).SetLink(gameObject);
            }
            else
            {
                Vector2 p = _knob.anchoredPosition;
                p.x = x;
                _knob.anchoredPosition = p;
            }
        }
    }
}
