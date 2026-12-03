using UnityEngine;
using UnityEngine.EventSystems;

namespace AlienDefense.UI.Defense
{
    /// <summary>Put on the review's preview picture (a raycast-target RawImage): a horizontal drag turns the 3D model
    /// around Y. Releasing hands control back to the renderer's slow auto-rotation after a short pause. No zoom.</summary>
    public sealed class TowerPreviewDragArea : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [SerializeField] private TowerPreviewRenderer _renderer;

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (_renderer != null)
            {
                _renderer.BeginDrag();
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (_renderer != null)
            {
                _renderer.Drag(eventData.delta.x);
            }
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (_renderer != null)
            {
                _renderer.EndDrag();
            }
        }

        private void OnDisable()
        {
            if (_renderer != null)
            {
                _renderer.EndDrag();
            }
        }
    }
}
