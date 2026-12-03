using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Social
{
    public enum AchievementCardAction
    {
        None,
        Claim,
        Equip,
        Equipped,
        Locked,
        Claimed
    }

    /// <summary>Everything one Hall of Honor card shows (achievement tier, title or avatar frame), as a value.</summary>
    public sealed class AchievementCardModel : IEquatable<AchievementCardModel>
    {
        public string Key;
        public Sprite Icon;

        /// <summary>Frames: the frame sprite drawn over the own avatar (Icon = avatar).</summary>
        public Sprite Overlay;

        /// <summary>Titles: the title name drawn on the plate instead of an icon.</summary>
        public string PlateText;
        public Color Accent = Color.white;
        public string Ribbon;
        public string Title;
        public string Description;

        /// <summary>0..1; negative hides the bar.</summary>
        public float Progress = -1f;
        public string ProgressText;
        public string Reward;

        /// <summary>Premium V2.1 reward row: official Coin / Gem icons with the amounts, plus anything else as text.</summary>
        public int RewardCoins;
        public int RewardGems;
        public string RewardExtra;
        public AchievementCardAction Action;
        public bool Busy;

        /// <summary>Showcase pin: null = no pin button (not server-verified / not unlocked).</summary>
        public bool? Pinned;
        public bool Dimmed;

        public bool Equals(AchievementCardModel o) =>
            o != null && Key == o.Key && Icon == o.Icon && Overlay == o.Overlay && PlateText == o.PlateText && Accent == o.Accent && Ribbon == o.Ribbon && Title == o.Title &&
            Description == o.Description && Mathf.Approximately(Progress, o.Progress) && ProgressText == o.ProgressText && Reward == o.Reward && RewardCoins == o.RewardCoins && RewardGems == o.RewardGems && RewardExtra == o.RewardExtra && Action == o.Action &&
            Busy == o.Busy && Pinned == o.Pinned && Dimmed == o.Dimmed;

        public override bool Equals(object obj) => Equals(obj as AchievementCardModel);
        public override int GetHashCode() => Key != null ? Key.GetHashCode() : 0;
    }

    /// <summary>One Hall of Honor card (child template of AchievementCenterPanel). Dumb: raises Action / Pin only.</summary>
    public sealed class AchievementCardView : MonoBehaviour
    {
        [SerializeField] private CanvasGroup _group;
        [SerializeField] private Image _accentBar;
        [SerializeField] private Image _icon;
        [SerializeField] private Image _overlay;
        [SerializeField] private GameObject _plateRoot;
        [SerializeField] private Image _plate;
        [SerializeField] private TMP_Text _plateText;
        [SerializeField] private GameObject _ribbonRoot;
        [SerializeField] private Image _ribbon;
        [SerializeField] private TMP_Text _ribbonText;
        [SerializeField] private TMP_Text _title;
        [SerializeField] private TMP_Text _description;
        [SerializeField] private GameObject _progressRoot;
        [SerializeField] private RectTransform _progressFill;
        [SerializeField] private TMP_Text _progressText;
        [SerializeField] private TMP_Text _reward;

        [Header("Reward row V2.1 (optional; replaces the reward text line)")]
        [SerializeField] private GameObject _rewardRow;
        [SerializeField] private GameObject _coinRoot;
        [SerializeField] private TMP_Text _coinText;
        [SerializeField] private GameObject _gemRoot;
        [SerializeField] private TMP_Text _gemText;
        [SerializeField] private TMP_Text _rewardExtra;
        [SerializeField] private Button _action;
        [SerializeField] private Image _actionImage;
        [SerializeField] private TMP_Text _actionLabel;
        [SerializeField] private GameObject _actionSpinner;
        [SerializeField] private Button _pin;
        [SerializeField] private Image _pinImage;

        [Header("Button sprites")]
        [SerializeField] private Sprite _green;
        [SerializeField] private Sprite _blue;
        [SerializeField] private Sprite _gray;
        [SerializeField] private Sprite _purple;

        private AchievementCardModel _model;
        private Func<string, string, string> _t;

        public event Action<AchievementCardModel> ActionClicked;
        public event Action<AchievementCardModel> PinClicked;

        private void Awake()
        {
            if (_action != null) _action.onClick.AddListener(() => { if (_model != null) ActionClicked?.Invoke(_model); });
            if (_pin != null) _pin.onClick.AddListener(() => { if (_model != null) PinClicked?.Invoke(_model); });
        }

        public void Bind(AchievementCardModel m, Func<string, string, string> localize)
        {
            _t = localize ?? ((k, f) => f);
            if (m.Equals(_model) && gameObject.activeSelf) return;
            _model = m;
            bool plate = !string.IsNullOrEmpty(m.PlateText);
            if (_icon != null)
            {
                _icon.gameObject.SetActive(!plate && m.Icon != null);
                _icon.sprite = m.Icon;
                _icon.color = m.Dimmed ? new Color(0.45f, 0.5f, 0.6f, 1f) : Color.white;
            }

            if (_overlay != null)
            {
                _overlay.gameObject.SetActive(!plate && m.Overlay != null);
                _overlay.sprite = m.Overlay;
                _overlay.color = m.Dimmed ? new Color(0.55f, 0.58f, 0.66f, 1f) : Color.white;
            }

            if (_plateRoot != null) _plateRoot.SetActive(plate);
            if (_plate != null) _plate.color = m.Dimmed ? new Color(0.5f, 0.54f, 0.62f, 1f) : m.Accent;
            Set(_plateText, m.PlateText);
            if (_accentBar != null) _accentBar.color = m.Accent;
            if (_ribbonRoot != null) _ribbonRoot.SetActive(!string.IsNullOrEmpty(m.Ribbon));
            if (_ribbon != null) _ribbon.color = m.Accent;
            Set(_ribbonText, m.Ribbon);
            Set(_title, m.Title);
            Set(_description, m.Description);
            if (_progressRoot != null) _progressRoot.SetActive(m.Progress >= 0f);
            if (_progressFill != null && m.Progress >= 0f)
            {
                _progressFill.gameObject.SetActive(m.Progress > 0f);
                _progressFill.anchorMax = new Vector2(Mathf.Clamp(m.Progress, 0.04f, 1f), 1f);
            }

            Set(_progressText, m.ProgressText);
            if (_rewardRow != null)
            {
                bool any = m.RewardCoins > 0 || m.RewardGems > 0 || !string.IsNullOrEmpty(m.RewardExtra);
                _rewardRow.SetActive(any);
                if (_reward != null) _reward.gameObject.SetActive(false);
                if (_coinRoot != null) _coinRoot.SetActive(m.RewardCoins > 0);
                if (_gemRoot != null) _gemRoot.SetActive(m.RewardGems > 0);
                Set(_coinText, m.RewardCoins > 0 ? m.RewardCoins.ToString("N0") : string.Empty);
                Set(_gemText, m.RewardGems > 0 ? m.RewardGems.ToString("N0") : string.Empty);
                Set(_rewardExtra, m.RewardExtra);
                if (_rewardExtra != null) _rewardExtra.gameObject.SetActive(!string.IsNullOrEmpty(m.RewardExtra));
            }
            else
            {
                Set(_reward, m.Reward);
                if (_reward != null) _reward.gameObject.SetActive(!string.IsNullOrEmpty(m.Reward));
            }
            if (_group != null) _group.alpha = m.Dimmed ? 0.82f : 1f;
            BindAction(m);
            if (_pin != null)
            {
                _pin.gameObject.SetActive(m.Pinned.HasValue);
                _pin.interactable = !m.Busy;
            }

            if (_pinImage != null) _pinImage.color = m.Pinned == true ? new Color(1f, 0.82f, 0.3f, 1f) : new Color(0.55f, 0.66f, 0.8f, 1f);
        }

        private void BindAction(AchievementCardModel m)
        {
            if (_action == null) return;
            bool show = m.Action != AchievementCardAction.None;
            _action.gameObject.SetActive(show);
            if (!show) return;
            _action.interactable = !m.Busy && (m.Action == AchievementCardAction.Claim || m.Action == AchievementCardAction.Equip);
            if (_actionImage != null)
            {
                _actionImage.sprite = m.Action == AchievementCardAction.Claim ? _green : m.Action == AchievementCardAction.Equip ? _blue
                    : m.Action == AchievementCardAction.Equipped ? _purple : _gray;
            }

            string label;
            switch (m.Action)
            {
                case AchievementCardAction.Claim: label = _t("honor.btn.claim", "CLAIM"); break;
                case AchievementCardAction.Equip: label = _t("honor.btn.equip", "EQUIP"); break;
                case AchievementCardAction.Equipped: label = _t("honor.btn.equipped", "EQUIPPED"); break;
                case AchievementCardAction.Claimed: label = _t("honor.btn.claimed", "DONE"); break;
                default: label = _t("honor.btn.locked", "LOCKED"); break;
            }

            Set(_actionLabel, label);
            if (_actionLabel != null) _actionLabel.enabled = !m.Busy;
            if (_actionSpinner != null) _actionSpinner.SetActive(m.Busy);
        }

        private static void Set(TMP_Text label, string value)
        {
            if (label != null) label.text = value ?? string.Empty;
        }
    }
}
