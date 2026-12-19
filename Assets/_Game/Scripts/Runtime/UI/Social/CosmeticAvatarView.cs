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

        private string _avatarId;
        private bool _characterMotion = true;

        /// <summary>Plays the animation of the shown avatar / frame (premium slots 11-20) in three layers: the character itself
        /// (AvatarCharacterAnimator on the portrait), the background VFX and the frame VFX (CosmeticFxPlayer). Other ids are static.</summary>
        public void SetEffects(string avatarId, string frameId)
        {
            if (_fx != null) _fx.Play(avatarId, frameId);
            _avatarId = avatarId;
            ApplyCharacter();
        }

        /// <summary>Character motion switch (reduced motion); the effect player's own reduced-motion flag also freezes it.</summary>
        public void SetCharacterMotion(bool on)
        {
            _characterMotion = on;
            ApplyCharacter();
        }

        public AvatarCharacterAnimator Character => _portrait != null ? _portrait.GetComponent<AvatarCharacterAnimator>() : null;

        private void ApplyCharacter()
        {
            if (_portrait == null) return;
            CosmeticFxLibrary library = _fx != null ? _fx.Library : null;
            AvatarAnimationProfile profile = library != null && library.Characters != null && _portrait.sprite != null && _portrait.enabled
                ? library.Characters.Find(_avatarId) : null;
            AvatarCharacterAnimator anim = _portrait.GetComponent<AvatarCharacterAnimator>();
            if (profile == null)
            {
                if (anim != null) anim.Stop();
                return;
            }

            if (anim == null) anim = _portrait.gameObject.AddComponent<AvatarCharacterAnimator>();
            AvatarCharacterAnimator.Quality quality = _fx.CurrentTier == CosmeticFxPlayer.Tier.Full ? AvatarCharacterAnimator.Quality.Full : AvatarCharacterAnimator.Quality.Lite;
            anim.Play(profile, library, quality, _characterMotion && _fx.CurrentTier != CosmeticFxPlayer.Tier.Static, _fx);
        }

        /// <summary>Adds an effect player on this display when it has none (collection grid tiles), with the same layout rules as the
        /// builder-made ones: the player lives on the display rect and overlays the portrait / frame images.</summary>
        public void EnsureFx(CosmeticFxLibrary library, CosmeticFxPlayer.Tier tier)
        {
            if (_fx != null || library == null) return;
            _fx = gameObject.AddComponent<CosmeticFxPlayer>();
            _fx.Configure(library, (RectTransform)transform, _portrait, _frame, tier);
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
