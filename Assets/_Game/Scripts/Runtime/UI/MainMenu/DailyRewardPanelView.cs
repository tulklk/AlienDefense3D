using System;
using AlienDefense.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.MainMenu
{
    /// <summary>Daily-login-streak popup. Dumb view: shows whatever streak/reward state it's given and forwards
    /// Claim/Close clicks — never reads/writes save data itself.</summary>
    public sealed class DailyRewardPanelView : MonoBehaviour
    {
        [SerializeField]
        private TMP_Text _streakDayText;

        [SerializeField]
        private TMP_Text _rewardPreviewText;

        [SerializeField]
        private Button _claimButton;

        [SerializeField]
        private TMP_Text _claimButtonLabel;

        [SerializeField]
        private Button _closeButton;

        [Serializable]
        public sealed class DayCell
        {
            public Image Frame;
            public TMP_Text DayLabel;
            public TMP_Text CoinText;
            public GameObject GemGroup;
            public TMP_Text GemText;
            public GameObject Check;
            public GameObject TodayGlow;
            public CanvasGroup Group;
        }

        [SerializeField]
        [Tooltip("Optional 7-day strip (redesigned popup). Day 1..7 in order.")]
        private DayCell[] _days = Array.Empty<DayCell>();

        [SerializeField]
        private Sprite _frameUpcoming;

        [SerializeField]
        private Sprite _frameToday;

        [SerializeField]
        private Sprite _frameClaimed;

        [SerializeField]
        private Image _claimButtonImage;

        [SerializeField]
        private Sprite _claimSprite;

        [SerializeField]
        private Sprite _claimedSprite;

        [SerializeField]
        [Tooltip("Optional: routes Show() through the menu modal queue (one popup at a time).")]
        private MenuModal _modal;

        public event Action ClaimClicked;
        public event Action CloseClicked;

        private void Awake()
        {
            if (_claimButton != null)
            {
                _claimButton.onClick.AddListener(HandleClaimClicked);
            }

            if (_closeButton != null)
            {
                _closeButton.onClick.AddListener(HandleCloseClicked);
            }
        }

        public void Show()
        {
            if (_modal != null) _modal.RequestOpen();
            else gameObject.SetActive(true);
        }

        public void Hide()
        {
            if (_modal != null) _modal.Close();
            else gameObject.SetActive(false);
        }

        /// <summary>Fills the 7-day strip. todayDay = the streak day being offered (or claimed today); days before it
        /// are claimed, days after it are upcoming.</summary>
        public void SetWeek(int[] coins, int[] gems, int todayDay, bool todayClaimed)
        {
            for (int i = 0; i < _days.Length; i++)
            {
                DayCell cell = _days[i];
                if (cell == null) continue;
                int day = i + 1;
                bool claimed = day < todayDay || (day == todayDay && todayClaimed);
                bool today = day == todayDay;
                if (cell.DayLabel != null) cell.DayLabel.text = "Day " + day;
                if (cell.CoinText != null && coins != null && i < coins.Length) cell.CoinText.text = CurrencyFormatter.Format(coins[i]);
                int gem = gems != null && i < gems.Length ? gems[i] : 0;
                if (cell.GemGroup != null) cell.GemGroup.SetActive(gem > 0);
                if (cell.GemText != null) cell.GemText.text = "+" + gem;
                if (cell.Check != null) cell.Check.SetActive(claimed);
                if (cell.TodayGlow != null) cell.TodayGlow.SetActive(today && !todayClaimed);
                if (cell.Frame != null)
                {
                    Sprite s = claimed ? _frameClaimed : today ? _frameToday : _frameUpcoming;
                    if (s != null) cell.Frame.sprite = s;
                }

                if (cell.Group != null) cell.Group.alpha = claimed && !today ? 0.7f : 1f;
            }

            if (_claimButtonImage != null)
            {
                Sprite s = todayClaimed ? _claimedSprite : _claimSprite;
                if (s != null) _claimButtonImage.sprite = s;
            }
        }

        public void SetAvailable(int nextStreakDay, int coinReward, int gemReward)
        {
            if (_streakDayText != null)
            {
                _streakDayText.text = $"Day {nextStreakDay}/7";
            }

            if (_rewardPreviewText != null)
            {
                _rewardPreviewText.text = gemReward > 0 ? $"+{coinReward} Coin, +{gemReward} Gem" : $"+{coinReward} Coin";
            }

            if (_claimButtonLabel != null)
            {
                _claimButtonLabel.text = "Claim";
            }

            if (_claimButton != null)
            {
                _claimButton.interactable = true;
            }
        }

        public void SetAlreadyClaimedToday(int currentStreakDay)
        {
            if (_streakDayText != null)
            {
                _streakDayText.text = $"Day {currentStreakDay}/7";
            }

            if (_rewardPreviewText != null)
            {
                _rewardPreviewText.text = "Already claimed today, come back tomorrow.";
            }

            if (_claimButtonLabel != null)
            {
                _claimButtonLabel.text = "Claimed";
            }

            if (_claimButton != null)
            {
                _claimButton.interactable = false;
            }
        }

        private void HandleClaimClicked()
        {
            ClaimClicked?.Invoke();
        }

        private void HandleCloseClicked()
        {
            CloseClicked?.Invoke();
        }

        private void OnDestroy()
        {
            if (_claimButton != null)
            {
                _claimButton.onClick.RemoveListener(HandleClaimClicked);
            }

            if (_closeButton != null)
            {
                _closeButton.onClick.RemoveListener(HandleCloseClicked);
            }
        }
    }
}
