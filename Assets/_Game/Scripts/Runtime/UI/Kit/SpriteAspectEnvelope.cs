using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Kit
{
    /// <summary>Thumbnail fit for artwork of different aspect ratios inside one fixed frame: keeps the sprite's own
    /// aspect (never stretched) and covers the frame (AspectRatioFitter EnvelopeParent); the parent RectMask2D trims the
    /// overflow evenly on both sides. Re-reads the aspect only when the Image's sprite changes (no per-frame work
    /// otherwise). Used by the rankings map thumbnails (Map1 3:2, Map2 1:1, Map3-5 4:3 in one 4:3 frame).</summary>
    [RequireComponent(typeof(Image), typeof(AspectRatioFitter))]
    public sealed class SpriteAspectEnvelope : MonoBehaviour
    {
        private Image _image;
        private AspectRatioFitter _fitter;
        private Sprite _applied;

        private void Awake()
        {
            _image = GetComponent<Image>();
            _fitter = GetComponent<AspectRatioFitter>();
            _fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            Apply();
        }

        private void OnEnable() => Apply();

        private void LateUpdate()
        {
            if (_image != null && _image.sprite != _applied) Apply();
        }

        private void Apply()
        {
            if (_image == null || _fitter == null) return;
            _applied = _image.sprite;
            Rect r = _applied != null ? _applied.rect : new Rect(0f, 0f, 1f, 1f);
            _fitter.aspectRatio = r.height > 0f ? r.width / r.height : 1f;
            _image.preserveAspect = false; // the fitter keeps the aspect; the image fills its own rect
        }
    }
}
