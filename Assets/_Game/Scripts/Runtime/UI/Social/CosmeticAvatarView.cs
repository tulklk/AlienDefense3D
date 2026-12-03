using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Social
{
    /// <summary>Shared avatar display: the portrait and the frame are independent layers (portrait inside the frame opening, frame over
    /// the full rect), so any avatar combines with any frame at runtime. Layout comes from the builder (portrait = 74% of the rect).</summary>
    public sealed class CosmeticAvatarView : MonoBehaviour
    {
        [SerializeField] private Image _portrait;
        [SerializeField] private Image _frame;
        [SerializeField] private Image _plate;
        [SerializeField] private CosmeticFxPlayer _fx;
        [Tooltip("> 0: with no frame (collection grid, Avatar tab) the portrait grows to this fraction of the rect instead of the frame opening.")]
        [SerializeField, Range(0f, 1f)] private float _soloPortraitFraction;
        [Tooltip("Tint of a locked (not owned) item; brighter keeps the art recognisable.")]
        [SerializeField] private Color _dimColor = new Color(0.55f, 0.58f, 0.66f, 1f);

        private bool _hasOpening;
        private Vector2 _openingMin, _openingMax;

        public CosmeticFxPlayer Fx => _fx;

        private void FitPortrait(bool solo)
        {
            if (_portrait == null || _soloPortraitFraction <= 0f) return;
            RectTransform rt = _portrait.rectTransform;
            if (!_hasOpening)
            {
                _openingMin = rt.anchorMin;
                _openingMax = rt.anchorMax;
                _hasOpening = true;
            }

            float h = _soloPortraitFraction * 0.5f;
            rt.anchorMin = solo ? new Vector2(0.5f - h, 0.5f - h) : _openingMin;
            rt.anchorMax = solo ? new Vector2(0.5f + h, 0.5f + h) : _openingMax;
        }

        /// <summary>Plays the animation profiles of the shown avatar / frame (premium slots 11-20); other ids are static.</summary>
        public void SetEffects(string avatarId, string frameId)
        {
            if (_fx != null) _fx.Play(avatarId, frameId);
        }

        public void Set(Sprite portrait, Sprite frame)
        {
            if (_portrait != null)
            {
                _portrait.sprite = portrait;
                _portrait.enabled = portrait != null;
            }

            if (_plate != null) _plate.enabled = portrait == null; // neutral plate behind an empty frame (frame tab)
            if (_frame != null)
            {
                _frame.sprite = frame;
                _frame.enabled = frame != null;
            }

            FitPortrait(portrait != null && frame == null);
        }

        public void SetDimmed(bool dimmed)
        {
            Color c = dimmed ? _dimColor : Color.white;
            if (_portrait != null) _portrait.color = c;
            if (_frame != null) _frame.color = c;
        }
    }
}
