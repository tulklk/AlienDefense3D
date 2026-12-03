using System;
using AlienDefense.Missions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Missions
{
    /// <summary>Holographic mission card (V2). LEFT: unique mission icon + category stripe. CENTER: title, description,
    /// Alien Energy progress bar (deep track, tinted fill, travelling glint, "32/50", completion burst). RIGHT: reward
    /// slots + CLAIM button or a state label. States always carry text (IN PROGRESS / READY TO CLAIM / CLAIMED / LOCKED)
    /// so colour is never the only signal. Animation runs on unscaled time only while something moves.</summary>
    public sealed class MissionCardView : MonoBehaviour
    {
        [Serializable]
        public struct RewardSlot
        {
            public GameObject Root;
            public Image Icon;
            public TMP_Text Amount;
        }

        [SerializeField] private RectTransform _body;
        [SerializeField] private Image _background;
        [SerializeField] private Image _accent;
        [SerializeField] private Image _categoryStrip;
        [SerializeField] private TMP_Text _categoryText;
        [SerializeField] private Image _iconFrame;
        [SerializeField] private Image _icon;
        [SerializeField] private TMP_Text _tierText;
        [SerializeField] private TMP_Text _title;
        [SerializeField] private TMP_Text _description;
        [SerializeField] private RectTransform _progressFill;
        [SerializeField] private Image _progressFillImage;
        [SerializeField] private RectTransform _glint;
        [SerializeField] private Image _burst;
        [SerializeField] private TMP_Text _progressText;
        [SerializeField] private RewardSlot[] _rewards = Array.Empty<RewardSlot>();
        [SerializeField] private Button _claimButton;
        [SerializeField] private TMP_Text _claimLabel;
        [SerializeField] private GameObject _claimedMark;
        [SerializeField] private TMP_Text _stateText;
        [SerializeField] private GameObject _lockIcon;
        [SerializeField] private TMP_Text _requirementText;
        [SerializeField] private Image _glow;
        [SerializeField] private RectTransform _sparkle;
        [SerializeField] private CanvasGroup _group;
        [SerializeField] private Button _detailsButton;

        [Header("Styles")]
        [SerializeField] private Sprite _cardNormal;
        [SerializeField] private Sprite _cardReady;
        [SerializeField] private Sprite _cardClaimed;
        [SerializeField] private Sprite _cardLocked;
        [SerializeField] private Color _activeAccent = new Color(0.19f, 0.86f, 1f, 1f);
        [SerializeField] private Color _readyAccent = new Color(1f, 0.83f, 0.36f, 1f);
        [SerializeField] private Color _doneAccent = new Color(0.22f, 0.95f, 0.32f, 1f);
        [SerializeField] private Color _lockedAccent = new Color(0.5f, 0.56f, 0.66f, 1f);

        [Tooltip("Card background tint per state (premium kit: one rounded panel sprite, state read from tint + label).")]
        [SerializeField] private Color _tintNormal = Color.white;
        [SerializeField] private Color _tintReady = Color.white;
        [SerializeField] private Color _tintClaimed = Color.white;
        [SerializeField] private Color _tintLocked = Color.white;

        private string _missionId;
        private float _shownFill;
        private float _targetFill;
        private float _appearDelay = -1f;
        private float _appearT = 1f;
        private float _pulseT;
        private float _burstT = 1f;
        private bool _ready;
        private bool _animating;
        private float _restAlpha = 1f;

        public event Action<string> ClaimClicked;
        public event Action<string> DetailsClicked;

        public string MissionId => _missionId;
        public int RewardSlotCount => _rewards.Length;

        private void Awake()
        {
            if (_claimButton != null) _claimButton.onClick.AddListener(HandleClaim);
            if (_detailsButton != null) _detailsButton.onClick.AddListener(() => { if (!string.IsNullOrEmpty(_missionId)) DetailsClicked?.Invoke(_missionId); });
        }

        /// <summary>Fills the card. Title / description / tier / requirement are already localized by the presenter.</summary>
        public void Bind(in MissionStatus status, string title, string description, Sprite icon, string tierLabel, bool animateFill,
            string stateLabel = null, string lockRequirement = null)
        {
            _missionId = status.Definition != null ? status.Definition.Id : null;
            MissionState state = status.State;
            _ready = state == MissionState.ReadyToClaim;

            if (_title != null) _title.text = title;
            if (_description != null) _description.text = description;
            if (_icon != null)
            {
                _icon.sprite = icon;
                _icon.enabled = icon != null;
                _icon.color = state == MissionState.Locked ? new Color(0.55f, 0.6f, 0.7f, 0.8f) : Color.white;
            }

            if (_tierText != null)
            {
                _tierText.gameObject.SetActive(!string.IsNullOrEmpty(tierLabel));
                _tierText.text = tierLabel;
            }

            if (_progressText != null)
            {
                _progressText.text = state == MissionState.Locked ? "-" : FormatProgress(status.ShownProgress, status.Target);
            }

            float target = state == MissionState.Locked ? 0f : status.Progress01;
            if (animateFill && target >= 1f && _shownFill < 1f && state == MissionState.ReadyToClaim) _burstT = 0f; // completion burst
            _targetFill = target;
            if (!animateFill) _shownFill = _targetFill;
            ApplyFill();

            Color accent;
            Sprite card;
            string fallbackLabel;
            switch (state)
            {
                case MissionState.ReadyToClaim: accent = _readyAccent; card = _cardReady; fallbackLabel = "READY TO CLAIM"; break;
                case MissionState.Claimed: accent = _doneAccent; card = _cardClaimed; fallbackLabel = "CLAIMED"; break;
                case MissionState.Locked: accent = _lockedAccent; card = _cardLocked; fallbackLabel = "LOCKED"; break;
                default: accent = _activeAccent; card = _cardNormal; fallbackLabel = "IN PROGRESS"; break;
            }

            if (_accent != null) _accent.color = accent;
            if (_iconFrame != null) _iconFrame.color = Color.Lerp(Color.white, accent, 0.25f);
            if (_progressFillImage != null) _progressFillImage.color = state == MissionState.Claimed ? _doneAccent : state == MissionState.ReadyToClaim ? _readyAccent : _activeAccent;
            if (_background != null && card != null) _background.sprite = card;
            if (_background != null)
            {
                _background.color = state == MissionState.ReadyToClaim ? _tintReady : state == MissionState.Claimed ? _tintClaimed
                    : state == MissionState.Locked ? _tintLocked : _tintNormal;
            }
            if (_claimButton != null)
            {
                _claimButton.gameObject.SetActive(_ready);
                _claimButton.interactable = true;
            }

            if (_claimLabel != null) _claimLabel.text = "CLAIM";
            if (_claimedMark != null) _claimedMark.SetActive(state == MissionState.Claimed);
            if (_lockIcon != null) _lockIcon.SetActive(state == MissionState.Locked);
            if (_requirementText != null)
            {
                bool showReq = state == MissionState.Locked && !string.IsNullOrEmpty(lockRequirement);
                _requirementText.gameObject.SetActive(showReq);
                _requirementText.text = lockRequirement;
            }

            if (_stateText != null)
            {
                _stateText.gameObject.SetActive(!_ready);
                _stateText.text = string.IsNullOrEmpty(stateLabel) ? fallbackLabel : stateLabel;
                _stateText.color = accent;
            }

            if (_glow != null) _glow.gameObject.SetActive(_ready);
            if (_sparkle != null) _sparkle.gameObject.SetActive(_ready);
            if (_glint != null) _glint.gameObject.SetActive(state == MissionState.InProgress && target > 0.02f || _ready);
            _restAlpha = state == MissionState.Claimed ? 0.72f : 1f;
            if (_group != null && _appearT >= 1f) _group.alpha = _restAlpha;
            _animating = true;
        }

        public void SetCategory(Color color, string label)
        {
            if (_categoryStrip != null) _categoryStrip.color = color;
            if (_categoryText != null)
            {
                _categoryText.text = label;
                _categoryText.color = color;
            }
        }

        /// <summary>Claim in progress: the button cannot be pressed twice (the service also refuses re-entry).</summary>
        public void SetClaimBusy(bool busy)
        {
            if (_claimButton != null) _claimButton.interactable = !busy;
            if (_claimLabel != null && busy) _claimLabel.text = "...";
        }

        public void SetReward(int index, Sprite icon, int amount)
        {
            if (index < 0 || index >= _rewards.Length) return;
            RewardSlot slot = _rewards[index];
            if (slot.Root != null) slot.Root.SetActive(true);
            if (slot.Icon != null)
            {
                slot.Icon.sprite = icon;
                slot.Icon.enabled = icon != null;
            }

            if (slot.Amount != null) slot.Amount.text = "x" + FormatAmount(amount);
        }

        public void HideRewardsFrom(int index)
        {
            for (int i = Mathf.Max(0, index); i < _rewards.Length; i++)
            {
                if (_rewards[i].Root != null) _rewards[i].Root.SetActive(false);
            }
        }

        /// <summary>Staggered entrance (slide + fade) starting after <paramref name="delay"/> seconds.</summary>
        public void PlayEntrance(float delay)
        {
            _appearDelay = delay;
            _appearT = 0f;
            _animating = true;
            if (_body != null) _body.anchoredPosition = new Vector2(70f, 0f);
            if (_group != null) _group.alpha = 0f;
        }

        private void OnDisable()
        {
            // finish any entrance instantly so a reused card never stays invisible
            _appearT = 1f;
            if (_body != null) _body.anchoredPosition = Vector2.zero;
            if (_group != null) _group.alpha = _restAlpha;
            _shownFill = _targetFill;
            ApplyFill();
        }

        private void Update()
        {
            if (!_animating) return;
            float dt = Time.unscaledDeltaTime;
            bool busy = false;
            if (_appearT < 1f)
            {
                busy = true;
                if (_appearDelay > 0f) _appearDelay -= dt;
                else
                {
                    _appearT = Mathf.Min(1f, _appearT + dt / 0.28f);
                    float e = 1f - Mathf.Pow(1f - _appearT, 3f);
                    if (_body != null) _body.anchoredPosition = new Vector2(Mathf.Lerp(70f, 0f, e), 0f);
                    if (_group != null) _group.alpha = e * _restAlpha;
                }
            }

            if (!Mathf.Approximately(_shownFill, _targetFill))
            {
                busy = true;
                _shownFill = Mathf.MoveTowards(_shownFill, _targetFill, dt * 1.4f);
                ApplyFill();
            }

            if (_burstT < 1f && _burst != null)
            {
                busy = true;
                _burstT = Mathf.Min(1f, _burstT + dt / 0.5f);
                _burst.gameObject.SetActive(_burstT < 1f);
                _burst.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.4f, 1.6f, _burstT);
                Color c = _burst.color;
                c.a = 1f - _burstT;
                _burst.color = c;
            }

            if (_glint != null && _glint.gameObject.activeSelf && _progressFill != null)
            {
                busy = true;
                _pulseT += dt;
                float u = Mathf.Repeat(_pulseT * 0.55f, 1.3f) - 0.15f;
                _glint.anchorMin = _glint.anchorMax = new Vector2(Mathf.Clamp(u, 0f, 1f) * _shownFill, 0.5f);
            }

            if (_ready)
            {
                busy = true;
                _pulseT += dt * 0.5f;
                float p = 0.5f + 0.5f * Mathf.Sin(_pulseT * 4f);
                if (_glow != null)
                {
                    Color c = _glow.color;
                    c.a = Mathf.Lerp(0.2f, 0.6f, p);
                    _glow.color = c;
                }

                if (_claimButton != null) _claimButton.transform.localScale = Vector3.one * (1f + 0.04f * p);
                if (_sparkle != null) _sparkle.localRotation = Quaternion.Euler(0f, 0f, _pulseT * 40f);
            }

            _animating = busy;
        }

        private void ApplyFill()
        {
            if (_progressFill != null) _progressFill.anchorMax = new Vector2(Mathf.Clamp01(_shownFill), 1f);
        }

        private void HandleClaim()
        {
            if (!string.IsNullOrEmpty(_missionId)) ClaimClicked?.Invoke(_missionId);
        }

        public static string FormatProgress(long shown, long target) => FormatAmount(shown) + "/" + FormatAmount(target);

        public static string FormatAmount(long value)
        {
            if (value >= 1000000) return (value / 100000 / 10f).ToString("0.#") + "M";
            if (value >= 10000) return (value / 100 / 10f).ToString("0.#") + "K";
            return value.ToString();
        }
    }
}
