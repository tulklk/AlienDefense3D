using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AlienDefense.UI.Mail
{
    /// <summary>Layout height of the Mail Detail banner frame: the inner (masked) area keeps the banner aspect (4:1) at the
    /// real width, so official 2048x512 artwork is shown whole on every phone - never stretched, squashed or cropped.
    /// Pure layout (no allocation, no texture work); the vertical layout group asks it for its height after widths are set.</summary>
    [ExecuteAlways]
    [RequireComponent(typeof(RectTransform))]
    public sealed class MailBannerFrame : UIBehaviour, ILayoutElement
    {
        [SerializeField, Min(1f)]
        private float _aspect = 4f;

        [SerializeField, Min(0f), Tooltip("Frame border around the masked banner (the Mask child's inset), in canvas units.")]
        private float _inset = 12f;

        public float Aspect
        {
            get => _aspect;
            set
            {
                _aspect = Mathf.Max(1f, value);
                SetDirty();
            }
        }

        public float Inset
        {
            get => _inset;
            set
            {
                _inset = Mathf.Max(0f, value);
                SetDirty();
            }
        }

        /// <summary>Height for a given frame width (also used by tests and the Editor preview).</summary>
        public float HeightFor(float width) => Mathf.Max(0f, width - 2f * _inset) / Mathf.Max(1f, _aspect) + 2f * _inset;

        public float minWidth => -1f;
        public float preferredWidth => -1f;
        public float flexibleWidth => -1f;
        public float minHeight => preferredHeight;
        public float preferredHeight => HeightFor(((RectTransform)transform).rect.width);
        public float flexibleHeight => -1f;
        public int layoutPriority => 2; // above a plain LayoutElement on the same object

        public void CalculateLayoutInputHorizontal()
        {
        }

        public void CalculateLayoutInputVertical()
        {
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            SetDirty();
        }

        protected override void OnDisable()
        {
            SetDirty();
            base.OnDisable();
        }

        // No OnRectTransformDimensionsChange hook: the parent layout group sets our width (SetLayoutHorizontal) before it asks
        // for our height (CalculateLayoutInputVertical) in the same pass, and a screen resize already rebuilds the whole group.

        private void SetDirty()
        {
            if (!IsActive()) return;
            LayoutRebuilder.MarkLayoutForRebuild((RectTransform)transform);
        }

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            base.OnValidate();
            SetDirty();
        }
#endif
    }
}
