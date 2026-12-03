using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AlienDefense.UI.Shop
{
    /// <summary>One tab of the Shop's bottom category bar: blue when idle, darker blue while pressed, orange with a
    /// soft glow when selected (icon slightly larger, warm label), a red "!" badge only for real news
    /// (ShopService.HasBadge).</summary>
    public sealed class ShopCategoryButtonView : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        [SerializeField]
        private Button _button;

        [SerializeField]
        private Image _background;

        [SerializeField]
        private Sprite _normalSprite;

        [SerializeField]
        private Sprite _selectedSprite;

        [SerializeField, Tooltip("Optional. Shown while an unselected tab is held down.")]
        private Sprite _pressedSprite;

        [SerializeField]
        private Color _labelColor = Color.white;

        [SerializeField]
        private Color _selectedLabelColor = new Color(1f, 0.97f, 0.84f, 1f);

        [SerializeField, Min(1f)]
        private float _selectedIconScale = 1.08f;

        [SerializeField]
        private GameObject _glow;

        [SerializeField]
        private RectTransform _iconRoot;

        [SerializeField]
        private TMP_Text _label;

        [SerializeField]
        private GameObject _badge;

        private bool _selected;

        public event Action Clicked;

        public RectTransform Rect => (RectTransform)transform;

        private void Awake()
        {
            if (_button != null)
            {
                _button.onClick.AddListener(() => Clicked?.Invoke());
            }
        }

        public void SetSelected(bool selected, bool animate)
        {
            bool changed = selected != _selected;
            _selected = selected;
            if (_background != null)
            {
                _background.sprite = selected ? _selectedSprite : _normalSprite;
            }

            if (_glow != null)
            {
                _glow.SetActive(selected);
            }

            if (_label != null)
            {
                _label.color = selected ? _selectedLabelColor : _labelColor;
            }

            if (_iconRoot != null && !(selected && changed && animate))
            {
                _iconRoot.localScale = Vector3.one * (selected ? _selectedIconScale : 1f);
            }

            if (selected && changed && animate && _iconRoot != null)
            {
                _iconRoot.DOKill();
                _iconRoot.localScale = Vector3.one;
                float rest = _selectedIconScale;
                _iconRoot.localScale = Vector3.one * rest;
                _iconRoot.DOPunchScale(Vector3.one * 0.14f, 0.25f, 6, 0.6f).SetUpdate(true).SetLink(gameObject)
                    .OnComplete(() => _iconRoot.localScale = Vector3.one * (_selected ? _selectedIconScale : 1f));
            }
        }

        public bool IsSelected => _selected;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!_selected && _pressedSprite != null && _background != null && (_button == null || _button.interactable))
            {
                _background.sprite = _pressedSprite;
            }
        }

        public void OnPointerUp(PointerEventData eventData) => RestoreBackground();

        public void OnPointerExit(PointerEventData eventData) => RestoreBackground();

        private void RestoreBackground()
        {
            if (_background != null)
            {
                _background.sprite = _selected ? _selectedSprite : _normalSprite;
            }
        }

        public void SetBadge(bool visible)
        {
            if (_badge != null && _badge.activeSelf != visible)
            {
                _badge.SetActive(visible);
            }
        }
    }
}
