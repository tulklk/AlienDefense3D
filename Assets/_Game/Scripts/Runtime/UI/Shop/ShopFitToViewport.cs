using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Shop
{
    /// <summary>Keeps a fixed-design Shop panel (e.g. Premium) centred in the visible content area with even margins:
    /// the element's layout height becomes the viewport height minus the content padding, and the designed body is
    /// scaled down only when the screen is too small for it. Re-evaluates only when the viewport size changes.</summary>
    [RequireComponent(typeof(LayoutElement))]
    public sealed class ShopFitToViewport : MonoBehaviour
    {
        [SerializeField, Tooltip("The scroll viewport the panel should sit centred in.")]
        private RectTransform _viewport;

        [SerializeField, Tooltip("Child holding the designed layout (anchored in the centre).")]
        private RectTransform _body;

        [SerializeField]
        private Vector2 _designSize = new Vector2(1008f, 1540f);

        [SerializeField, Tooltip("Vertical padding of the scroll content (top + bottom) that is not available to the panel.")]
        private float _reservedHeight = 106f;

        private LayoutElement _layout;
        private Vector2 _lastViewport = new Vector2(-1f, -1f);

        private void OnEnable() => Apply(true);

        private void LateUpdate() => Apply(false);

        private void Apply(bool force)
        {
            if (_viewport == null || _body == null)
            {
                return;
            }

            Vector2 size = _viewport.rect.size;
            if (!force && size == _lastViewport)
            {
                return;
            }

            _lastViewport = size;
            _layout ??= GetComponent<LayoutElement>();
            float availH = Mathf.Max(200f, size.y - _reservedHeight);
            float width = ((RectTransform)transform).rect.width;
            float scale = Mathf.Min(1f, availH / _designSize.y, width > 1f ? width / _designSize.x : 1f);
            _body.localScale = new Vector3(scale, scale, 1f);
            _layout.preferredHeight = _layout.minHeight = Mathf.Max(availH, _designSize.y * scale);
            if (transform.parent is RectTransform parent)
            {
                LayoutRebuilder.MarkLayoutForRebuild(parent);
            }
        }
    }
}
