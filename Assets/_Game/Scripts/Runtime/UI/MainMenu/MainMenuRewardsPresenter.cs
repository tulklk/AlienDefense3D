using System;
using AlienDefense.Core;
using AlienDefense.Economy;
using AlienDefense.Progression;
using AlienDefense.Save;
using UnityEngine;

namespace AlienDefense.UI.MainMenu
{
    /// <summary>Drives the 3 small engagement features that ARE real, persisted systems: the Quest banner
    /// (1 fixed daily quest), the Daily Reward popup (7-day login streak), and the VIP popup (Gem-purchased
    /// permanent Coin bonus). Grouped in one presenter because each is a handful of calls into
    /// PlayerProfileService/VipService — not enough independent responsibility to justify 3 separate classes.</summary>
    public sealed class MainMenuRewardsPresenter : MonoBehaviour
    {
        [SerializeField]
        private QuestBannerView _questBanner;

        [SerializeField]
        private DailyRewardPanelView _dailyRewardPanel;

        [SerializeField]
        private VipPanelView _vipPanel;

        private ApplicationServices _services;
        private VipService _vipService;

        /// <summary>Raised after a successful daily check-in claim (Deals hub refreshes its rail dot).</summary>
        public event Action DailyRewardClaimed;

        public void Initialize(ApplicationServices services)
        {
            _services = services;
            _vipService = services.PlayerProfileService != null ? new VipService(services.PlayerProfileService) : null;

            if (_questBanner != null)
            {
                _questBanner.Clicked += HandleQuestClicked;
            }

            if (_dailyRewardPanel != null)
            {
                _dailyRewardPanel.ClaimClicked += HandleDailyRewardClaimClicked;
                _dailyRewardPanel.CloseClicked += HandleDailyRewardCloseClicked;
                _dailyRewardPanel.Hide();
            }

            if (_vipPanel != null)
            {
                _vipPanel.TierBuyClicked += HandleVipTierBuyClicked;
                _vipPanel.CloseClicked += HandleVipCloseClicked;
                _vipPanel.Hide();
            }

            if (Missions != null)
            {
                Missions.Changed += RefreshQuestBanner;
            }

            RefreshQuestBanner();
        }

        // ---------------------------------------------------------------- Quest banner

        /// <summary>Raised when the quest banner is tapped while Galactic Missions exist (opens the Missions screen).</summary>
        public event Action MissionsRequested;

        /// <summary>Set by MainMenuPresenter: the mission icon for the banner (owned by MissionsPresenter).</summary>
        public Func<AlienDefense.Missions.MissionIcon, Sprite> MissionIconResolver { get; set; }

        /// <summary>Re-reads the banner (after the icon resolver is set).</summary>
        public void RefreshBanner() => RefreshQuestBanner();

        private AlienDefense.Missions.MissionService Missions => _services != null ? _services.Missions : null;

        private void RefreshQuestBanner()
        {
            AlienDefense.Missions.MissionService missions = Missions;
            if (missions != null && missions.IsAvailable && _questBanner != null)
            {
                // DAILY ALIEN DIRECTIVE: the daily mission ready to claim, else the closest to done.
                AlienDefense.UI.Localization.TextLocalizer loc = _services.Localization;
                string L(string key, string fallback) => loc != null ? loc.Get(key, fallback) : fallback;
                _questBanner.SetHeader(L("menu.directive", "DAILY ALIEN DIRECTIVE"));
                bool claimable = missions.CountClaimable() > 0 || missions.IsLegacyQuestClaimable(out _);
                if (missions.TryGetHomeHighlight(out AlienDefense.Missions.MissionStatus status))
                {
                    bool ready = status.State == AlienDefense.Missions.MissionState.ReadyToClaim;
                    string progress = ready ? L("menu.directive.claim", "Reward ready - tap to claim!") : status.ShownProgress + "/" + status.Target;
                    _questBanner.SetQuest(L("mission." + status.Definition.Id + ".title", status.Definition.Title), progress, status.Progress01);
                    if (MissionIconResolver != null) _questBanner.SetIcon(MissionIconResolver(status.Definition.Icon));
                }
                else
                {
                    _questBanner.SetQuest(L("menu.directive.done", "All daily directives complete!"), L("menu.directive.donesub", "New directives at reset"), 1f);
                }

                _questBanner.SetNotification(claimable);
                return;
            }

            PlayerProfileService profile = _services?.PlayerProfileService;
            if (profile == null || _questBanner == null)
            {
                _questBanner?.SetUnavailable();
                return;
            }

            DateTime now = DateTime.UtcNow;
            bool claimed = profile.IsDailyQuestClaimed(now);
            bool completed = profile.IsDailyQuestCompleted(now);

            string progressText = claimed ? "Reward claimed" : completed ? "Ready to claim" : "0/1";
            _questBanner.SetQuest("Complete 1 level today", progressText, completed ? 1f : 0f);
        }

        private void HandleQuestClicked()
        {
            if (Missions != null && Missions.IsAvailable)
            {
                MissionsRequested?.Invoke();
                return;
            }

            PlayerProfileService profile = _services?.PlayerProfileService;
            if (profile == null)
            {
                return;
            }

            DateTime now = DateTime.UtcNow;
            if (profile.TryClaimDailyQuest(now, DailyQuestRewardTable.CoinReward, out _))
            {
                RefreshQuestBanner();
            }
        }

        // ---------------------------------------------------------------- Daily Reward popup

        /// <summary>Called by MainMenuPresenter when DailyButton or FreeRewardButton is clicked — both open the
        /// same daily-login popup (this project has no separate "watch ad for a free gift" system to distinguish
        /// them, see MainMenu report).</summary>
        public void OpenDailyRewardPanel()
        {
            PlayerProfileService profile = _services?.PlayerProfileService;
            if (profile == null || _dailyRewardPanel == null)
            {
                return;
            }

            RefreshDailyRewardPanel();
            _dailyRewardPanel.Show();
        }

        private void RefreshDailyRewardPanel()
        {
            PlayerProfileService profile = _services.PlayerProfileService;
            DateTime now = DateTime.UtcNow;

            if (DailyRewardCalculator.CanClaim(profile.LastDailyRewardClaimUtc, now))
            {
                int nextDay = DailyRewardCalculator.ComputeNextStreakDay(profile.LastDailyRewardClaimUtc, profile.DailyRewardStreakDay, now);
                _dailyRewardPanel.SetAvailable(nextDay, DailyRewardCalculator.CoinReward(nextDay), DailyRewardCalculator.GemReward(nextDay));
                _dailyRewardPanel.SetWeek(WeekCoins(), WeekGems(), nextDay, false);
            }
            else
            {
                _dailyRewardPanel.SetAlreadyClaimedToday(profile.DailyRewardStreakDay);
                _dailyRewardPanel.SetWeek(WeekCoins(), WeekGems(), Mathf.Max(1, profile.DailyRewardStreakDay), true);
            }
        }

        private static int[] _weekCoins;
        private static int[] _weekGems;

        /// <summary>The 7-day table straight from DailyRewardCalculator (same numbers the claim pays).</summary>
        private static int[] WeekCoins()
        {
            if (_weekCoins != null) return _weekCoins;
            _weekCoins = new int[7];
            for (int d = 1; d <= 7; d++) _weekCoins[d - 1] = DailyRewardCalculator.CoinReward(d);
            return _weekCoins;
        }

        private static int[] WeekGems()
        {
            if (_weekGems != null) return _weekGems;
            _weekGems = new int[7];
            for (int d = 1; d <= 7; d++) _weekGems[d - 1] = DailyRewardCalculator.GemReward(d);
            return _weekGems;
        }

        private bool _dailyClaimBusy;

        private void HandleDailyRewardClaimClicked()
        {
            PlayerProfileService profile = _services?.PlayerProfileService;
            if (profile == null)
            {
                return;
            }

            if (profile.GemsAreServerAuthoritative && _services.Wallet != null)
            {
                _ = ClaimDailyOnServerAsync(profile, _services.Wallet); // server day + streak; day-7 Gems into the wallet
                return;
            }

            if (profile.TryClaimDailyReward(DateTime.UtcNow, out _, out _))
            {
                RefreshDailyRewardPanel();
                DailyRewardClaimed?.Invoke();
            }
        }

        private async System.Threading.Tasks.Task ClaimDailyOnServerAsync(PlayerProfileService profile, AlienDefense.Economy.ServerWalletService wallet)
        {
            if (_dailyClaimBusy) return; // double tap: one request in flight
            _dailyClaimBusy = true;
            try
            {
                AlienDefense.Economy.DailyLoginGrantDto grant = await wallet.ClaimDailyLoginAsync();
                if (grant == null || _services == null || profile != _services.PlayerProfileService) return; // offline / account changed: button stays
                DateTime day = DateTime.TryParse(grant.day, System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out DateTime d) ? d : DateTime.UtcNow.Date;
                profile.ApplyServerDailyLogin(grant.tx, grant.coins, grant.streak, day.Date.AddHours(12));
                RefreshDailyRewardPanel();
                DailyRewardClaimed?.Invoke();
            }
            finally
            {
                _dailyClaimBusy = false;
            }
        }

        private void HandleDailyRewardCloseClicked()
        {
            _dailyRewardPanel?.Hide();
        }

        // ---------------------------------------------------------------- VIP popup

        public void OpenVipPanel()
        {
            if (_vipService == null || _vipPanel == null)
            {
                return;
            }

            RefreshVipPanel();
            _vipPanel.Show();
        }

        private void RefreshVipPanel()
        {
            _vipPanel.SetCurrentTier(_vipService.CurrentTier);

            for (int i = 0; i < VipTierTable.Tiers.Length; i++)
            {
                VipTierInfo info = VipTierTable.Tiers[i];
                bool isOwned = _vipService.CurrentTier >= info.Tier;
                bool canAfford = !isOwned && _services.PlayerProfileService.Gems >= info.GemCost;
                _vipPanel.ConfigureRow(i, info.GemCost, Mathf.RoundToInt(info.CoinBonusMultiplier * 100f), isOwned, canAfford);
            }
        }

        private void HandleVipTierBuyClicked(int tier)
        {
            if (_vipService != null && _vipService.TryPurchase(tier))
            {
                RefreshVipPanel();
            }
        }

        private void HandleVipCloseClicked()
        {
            _vipPanel?.Hide();
        }

        private void OnDestroy()
        {
            if (Missions != null)
            {
                Missions.Changed -= RefreshQuestBanner;
            }

            if (_questBanner != null)
            {
                _questBanner.Clicked -= HandleQuestClicked;
            }

            if (_dailyRewardPanel != null)
            {
                _dailyRewardPanel.ClaimClicked -= HandleDailyRewardClaimClicked;
                _dailyRewardPanel.CloseClicked -= HandleDailyRewardCloseClicked;
            }

            if (_vipPanel != null)
            {
                _vipPanel.TierBuyClicked -= HandleVipTierBuyClicked;
                _vipPanel.CloseClicked -= HandleVipCloseClicked;
            }
        }
    }
}
