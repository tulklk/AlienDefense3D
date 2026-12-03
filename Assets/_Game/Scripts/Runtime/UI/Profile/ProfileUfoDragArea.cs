using UnityEngine;
using UnityEngine.EventSystems;

namespace AlienDefense.UI.Profile
{
    /// <summary>Transparent hit area over the profile UFO: a horizontal drag turns the model (ProfileUfoPreviewController),
    /// which eases back to its showcase angle after release. Horizontal only, no zoom.</summary>
    public sealed class ProfileUfoDragArea : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [SerializeField] private ProfileUfoPreviewController _preview;
        [SerializeField, Range(90f, 720f)] private float _degreesPerScreenWidth = 360f;

        public void Wire(ProfileUfoPreviewController preview)
        {
            _preview = preview;
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            _preview?.BeginDrag();
        }

        public void OnDrag(PointerEventData eventData)
        {
            _preview?.Drag(-eventData.delta.x / Mathf.Max(1f, Screen.width) * _degreesPerScreenWidth);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            _preview?.EndDrag();
        }
    }
}
