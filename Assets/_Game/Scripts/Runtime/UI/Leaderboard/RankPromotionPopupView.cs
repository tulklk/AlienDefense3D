using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Leaderboard
{
    /// <summary>GALACTIC RANK ASCENSION popup (built by GalacticMenuBuilder.Season). Shown only from the rankings Season
    /// view - never during a battle. Sequence (unscaled time, ~1.4 s, skippable): fade-in, emblem scale-up with a short
    /// plasma pulse on the core glow, rotating energy ring, burst sparks, text reveal. Continue closes it (fade-out).
    /// All motion lives in Update only while the popup is open.</summary>
    public sealed class RankPromotionPopupView : MonoBehaviour
    {
        [SerializeField] private GameObject _root;
        [SerializeField] private CanvasGroup _group;
        [SerializeField] private RectTransform _emblem;
        [SerializeField] private Image _emblemImage;
        [Tooltip("Emblem per SeasonRankTier value (index 1 = Bronze ... 7 = Cosmic Legend); index 0 unused.")]
        [SerializeField] private Sprite[] _tierEmblems = Array.Empty<Sprite>();
        [SerializeField] private Image _coreGlow;
        [SerializeField] private RectTransform _ring;
        [SerializeField] private RectTransform[] _sparks = Array.Empty<RectTransform>();
        [SerializeField] private TMP_Text _caption;
        [SerializeField] private TMP_Text _tierName;
        [SerializeField] private TMP_Text _fromTo;
        [SerializeField] private TMP_Text _score;
        [SerializeField] private TMP_Text _note;
        [SerializeField] private Button _continue;

        private float _t = -1f;
        private float _closing = -1f;
        private Vector2[] _sparkDirs = Array.Empty<Vector2>();

        public event Action Closed;

        /// <summary>Settings > Reduced motion: shown in its final state (no emblem pop, pulse, ring spin or spark burst).</summary>
        public bool ReducedMotion { get; set; }
        public bool IsOpen => _root != null && _root.activeSelf;

        private void Awake()
        {
            if (_continue != null) _continue.onClick.AddListener(BeginClose);
            _sparkDirs = new Vector2[_sparks.Length];
            for (int i = 0; i < _sparks.Length; i++)
            {
                float a = i * Mathf.PI * 2f / Mathf.Max(1, _sparks.Length);
                _sparkDirs[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            }
        }

        public void Show(string caption, string tierName, Color tierColor, string fromTo, string score, string note, int tier)
        {
            if (_emblemImage != null && tier >= 0 && tier < _tierEmblems.Length && _tierEmblems[tier] != null) _emblemImage.sprite = _tierEmblems[tier];
            if (_caption != null) _caption.text = caption;
            if (_tierName != null)
            {
                _tierName.text = tierName;
                _tierName.color = tierColor;
            }

            if (_fromTo != null) _fromTo.text = fromTo;
            if (_score != null) _score.text = score;
            if (_note != null) _note.text = note;
            if (_coreGlow != null) _coreGlow.color = new Color(tierColor.r, tierColor.g, tierColor.b, 0f);
            if (_root != null) _root.SetActive(true);
            _t = ReducedMotion ? 5f : 0f; // 5 s = every reveal finished
            _closing = -1f;
            Tick(_t);
        }

        public bool TryHandleBack()
        {
            if (!IsOpen) return false;
            BeginClose();
            return true;
        }

        private void BeginClose()
        {
            if (_closing < 0f) _closing = 0f;
        }

        private void Update()
        {
            if (_t < 0f) return;
            float dt = Time.unscaledDeltaTime;
            _t += dt;
            Tick(_t);
            if (_closing >= 0f)
            {
                _closing += dt;
                if (_group != null) _group.alpha = 1f - Mathf.Clamp01(_closing / 0.2f);
                if (_closing >= 0.2f)
                {
                    _t = -1f;
                    _closing = -1f;
                    if (_root != null) _root.SetActive(false);
                    Closed?.Invoke();
                }
            }
        }

        private void Tick(float t)
        {
            if (_closing < 0f && _group != null) _group.alpha = Mathf.Clamp01(t / 0.25f);
            float pop = Mathf.Clamp01((t - 0.1f) / 0.45f);
            float overshoot = 1f + Mathf.Sin(pop * Mathf.PI) * 0.12f;
            if (_emblem != null) _emblem.localScale = Vector3.one * Mathf.Lerp(0.4f, 1f, 1f - (1f - pop) * (1f - pop)) * overshoot;
            if (_ring != null && !ReducedMotion) _ring.localRotation = Quaternion.Euler(0f, 0f, -t * 40f);
            if (_coreGlow != null)
            {
                float pulse = t < 0.9f ? Mathf.Sin(Mathf.Clamp01((t - 0.35f) / 0.55f) * Mathf.PI) : 0f; // one plasma pulse
                Color c = _coreGlow.color;
                c.a = 0.35f + 0.5f * pulse;
                _coreGlow.color = c;
            }

            float burst = Mathf.Clamp01((t - 0.4f) / 0.7f);
            for (int i = 0; i < _sparks.Length; i++)
            {
                if (_sparks[i] == null) continue;
                _sparks[i].anchoredPosition = _sparkDirs[i] * Mathf.Lerp(60f, 330f, burst);
                _sparks[i].localScale = Vector3.one * (1f - burst);
            }

            float reveal = Mathf.Clamp01((t - 0.5f) / 0.5f);
            if (_tierName != null) _tierName.maxVisibleCharacters = Mathf.CeilToInt(reveal * Mathf.Max(1, _tierName.text.Length));
            if (_fromTo != null) _fromTo.alpha = Mathf.Clamp01((t - 0.8f) / 0.3f);
            if (_score != null) _score.alpha = Mathf.Clamp01((t - 0.9f) / 0.3f);
        }
    }
}
