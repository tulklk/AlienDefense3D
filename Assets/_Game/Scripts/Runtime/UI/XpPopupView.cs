using DG.Tweening;
using TMPro;
using UnityEngine;

namespace AlienDefense.UI
{
    /// <summary>Short-lived floating "+N XP" label, one instance spawned per XP-granting absorption (an Energy
    /// Pickup collected, or an Environment Prop/animal absorbed) - see UFOTractorBeamVisual.HandleEnergyPickupCollected
    /// / HandlePropAbsorbed, its only two callers. Rises and fades out over Duration, then destroys itself.
    ///
    /// Screen Space - Overlay by design (its own Canvas, not the world-space kind EnemyHealthBarView uses): a
    /// World Space version of this was tried first and reliably got hidden behind the tractor beam's own
    /// semi-transparent cone/particles (both draw in the same Transparent queue, and relative sort order between
    /// two transparent things is never guaranteed) - Overlay sidesteps that entirely by never compositing against
    /// 3D world geometry at all, at the cost of tracking its world position manually every frame via
    /// Camera.WorldToScreenPoint.
    ///
    /// The rise and the fade are one DOTween on a 0-1 progress value (eased, so it drifts up and thins out
    /// instead of moving linearly), but the screen position is still recomputed every frame from that value:
    /// the camera follows the UFO, so a tween straight to a fixed screen point would visibly slide sideways
    /// whenever the player moves mid-popup.
    ///
    /// Pooled: when Show is given a release callback the popup hides itself and hands itself back instead of being
    /// destroyed, so a stream of absorptions (~15 per second on Level 2/3) does not build and tear down a Canvas each
    /// time. Without a callback it still destroys itself, as before.</summary>
    public sealed class XpPopupView : MonoBehaviour
    {
        [SerializeField]
        private RectTransform _rectTransform;

        [SerializeField]
        private TextMeshProUGUI _label;

        [SerializeField]
        private CanvasGroup _canvasGroup;

        [SerializeField]
        [Tooltip("Optional. Number + XP badge, scaled up on spawn.")]
        private RectTransform _content;

        [SerializeField, Min(0.1f)]
        [Tooltip("Seconds from spawn to fully faded/destroyed.")]
        private float _duration = 0.9f;

        [SerializeField, Min(0f)]
        [Tooltip("World-space distance risen over Duration - reprojected to screen space every frame, not a " +
            "fixed screen-pixel drift, so it still reads as \"coming from that point in the world\".")]
        private float _riseDistance = 0.6f;

        [Header("Badge (optional - loot popups swap it for the resource icon)")]
        [SerializeField]
        private UnityEngine.UI.Image _badge;

        [SerializeField]
        [Tooltip("The 'XP' text on the badge; hidden while a resource icon is shown.")]
        private TextMeshProUGUI _badgeLabel;

        private Sprite _defaultBadgeSprite;
        private Color _defaultBadgeColor = Color.white;
        private bool _defaultPreserveAspect;
        private bool _badgeCached;
        private float _progress;
        private Vector3 _worldPosition;
        private Camera _camera;
        private Tweener _progressTween;
        private Tweener _popTween;
        private System.Action<XpPopupView> _release;

        // Cached once so Show does not allocate new delegates every time.
        private DG.Tweening.Core.DOGetter<float> _getProgress;
        private DG.Tweening.Core.DOSetter<float> _setProgress;
        private TweenCallback _applyProgress;
        private TweenCallback _finish;

        private void CacheCallbacks()
        {
            _getProgress = () => _progress;
            _setProgress = p => _progress = p;
            _applyProgress = ApplyProgress;
            _finish = Finish;
        }

        /// <summary>camera may be null (e.g. Camera.main not resolved yet) - the popup then just sits at
        /// whatever screen position WorldToScreenPoint last produced (or the RectTransform's own placement) and
        /// still fades/destroys itself on schedule; it simply won't track position without a camera.</summary>
        public void Show(int amount, Vector3 worldPosition, Camera camera, System.Action<XpPopupView> release = null)
        {
            SetBadge(null);
            ShowInternal(amount, worldPosition, camera, release);
        }

        /// <summary>Battle-loot variant: "+N" next to the resource's icon instead of the XP badge (same pooled popup).
        /// A null icon falls back to the XP badge look.</summary>
        public void ShowLoot(int amount, Sprite icon, Vector3 worldPosition, Camera camera, System.Action<XpPopupView> release = null)
        {
            SetBadge(icon);
            ShowInternal(amount, worldPosition, camera, release);
        }

        private void SetBadge(Sprite icon)
        {
            if (_badge == null)
            {
                return;
            }

            if (!_badgeCached)
            {
                _defaultBadgeSprite = _badge.sprite;
                _defaultBadgeColor = _badge.color;
                _defaultPreserveAspect = _badge.preserveAspect;
                _badgeCached = true;
            }

            bool loot = icon != null;
            _badge.sprite = loot ? icon : _defaultBadgeSprite;
            _badge.color = loot ? Color.white : _defaultBadgeColor;
            _badge.preserveAspect = loot || _defaultPreserveAspect;
            if (_badgeLabel != null)
            {
                _badgeLabel.enabled = !loot;
            }
        }

        private void ShowInternal(int amount, Vector3 worldPosition, Camera camera, System.Action<XpPopupView> release)
        {
            if (_getProgress == null)
            {
                CacheCallbacks();
            }

            _release = release;
            _worldPosition = worldPosition;
            _camera = camera;
            _progress = 0f;

            if (_label != null)
            {
                // "XP" is the badge next to the number, not part of the label.
                _label.SetText("+{0}", amount);
            }

            if (_content != null)
            {
                _content.localScale = Vector3.one * 0.6f;
                _popTween?.Kill();
                _popTween = _content.DOScale(1f, 0.18f).SetEase(Ease.OutBack).SetLink(gameObject);
            }

            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = 1f;
            }

            UpdateScreenPosition();

            _progressTween?.Kill();
            _progressTween = DOTween.To(_getProgress, _setProgress, 1f, _duration)
                .SetEase(Ease.OutCubic)
                .OnUpdate(_applyProgress)
                .OnComplete(_finish);
        }

        private void Finish()
        {
            _progressTween = null;
            if (_release == null)
            {
                Destroy(gameObject);
                return;
            }

            _popTween?.Kill();
            _popTween = null;
            gameObject.SetActive(false);
            System.Action<XpPopupView> release = _release;
            _release = null;
            release(this);
        }

        private void LateUpdate()
        {
            // Re-projected every frame (not just on tween ticks) so the label stays pinned to its world point
            // even while the follow camera is moving.
            UpdateScreenPosition();
        }

        private void ApplyProgress()
        {
            if (_canvasGroup != null)
            {
                // Stays fully readable for the first part of its life, then fades out.
                _canvasGroup.alpha = 1f - Mathf.InverseLerp(0.45f, 1f, _progress);
            }
        }

        private void UpdateScreenPosition()
        {
            if (_camera == null || _rectTransform == null)
            {
                return;
            }

            Vector3 worldPos = _worldPosition + Vector3.up * (_riseDistance * _progress);
            _rectTransform.position = _camera.WorldToScreenPoint(worldPos);
        }

        private void OnDestroy()
        {
            _progressTween?.Kill();
            _popTween?.Kill();
        }
    }
}
