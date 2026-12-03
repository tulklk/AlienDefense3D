using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.LiveOps
{
    /// <summary>Contextual hint overlay (own canvas): dim, a pulsing ring placed over the real UI element the hint is about, a
    /// speech bubble with title + text, GOT IT and SKIP TUTORIAL. Used in MainMenu (modal) and, without the dim, in battles
    /// (BattleHint: never blocks the game, auto-hides). Texts are plain (rich text off).</summary>
    public sealed class OnboardingOverlayView : MonoBehaviour
    {
        [SerializeField] private GameObject _root;
        [SerializeField] private RectTransform _canvasRect;
        [SerializeField] private Image _dim;
        [SerializeField] private RectTransform _ring;
        [SerializeField] private RectTransform _bubble;
        [SerializeField] private TextMeshProUGUI _title;
        [SerializeField] private TextMeshProUGUI _body;
        [SerializeField] private Button _okButton;
        [SerializeField] private Button _skipButton;

        public event Action OkClicked;
        public event Action SkipClicked;

        public bool IsShowing => _root != null && _root.activeSelf;

        private void Awake()
        {
            if (_okButton != null) _okButton.onClick.AddListener(() => OkClicked?.Invoke());
            if (_skipButton != null) _skipButton.onClick.AddListener(() => SkipClicked?.Invoke());
            if (_root != null) _root.SetActive(false);
        }

        public void Show(string title, string body, RectTransform target, bool skippable, bool modal)
        {
            if (_root == null) return;
            _root.SetActive(true);
            if (_dim != null)
            {
                _dim.gameObject.SetActive(modal);
                _dim.raycastTarget = modal;
            }

            if (_title != null)
            {
                _title.richText = false;
                _title.text = title;
            }

            if (_body != null)
            {
                _body.richText = false;
                _body.text = body;
            }

            if (_skipButton != null) _skipButton.gameObject.SetActive(skippable);
            PlaceRing(target);
        }

        public void Hide()
        {
            if (_root != null) _root.SetActive(false);
        }

        /// <summary>Ring over the target (screen-space canvases: positions map 1:1); bubble above or below it, kept on screen.</summary>
        private void PlaceRing(RectTransform target)
        {
            if (_ring == null || _canvasRect == null) return;
            bool has = target != null && target.gameObject.activeInHierarchy;
            _ring.gameObject.SetActive(has);
            if (_bubble == null) return;
            if (!has)
            {
                _bubble.anchoredPosition = new Vector2(0f, 0f);
                return;
            }

            Vector3[] corners = new Vector3[4];
            target.GetWorldCorners(corners);
            Camera cam = null;
            Canvas targetCanvas = target.GetComponentInParent<Canvas>();
            if (targetCanvas != null && targetCanvas.renderMode != RenderMode.ScreenSpaceOverlay) cam = targetCanvas.worldCamera;
            Vector2 min = RectTransformUtility.WorldToScreenPoint(cam, corners[0]);
            Vector2 max = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, (min + max) * 0.5f, null, out Vector2 center);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, min, null, out Vector2 lmin);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, max, null, out Vector2 lmax);
            Vector2 size = new Vector2(Mathf.Abs(lmax.x - lmin.x), Mathf.Abs(lmax.y - lmin.y)) + new Vector2(36f, 36f);
            _ring.anchoredPosition = center;
            _ring.sizeDelta = size;
            float half = _canvasRect.rect.height * 0.5f;
            bool above = center.y < 0f;
            float y = above ? center.y + size.y * 0.5f + _bubble.rect.height * 0.5f + 20f : center.y - size.y * 0.5f - _bubble.rect.height * 0.5f - 20f;
            y = Mathf.Clamp(y, -half + _bubble.rect.height * 0.5f + 40f, half - _bubble.rect.height * 0.5f - 40f);
            _bubble.anchoredPosition = new Vector2(0f, y);
        }
    }
}
