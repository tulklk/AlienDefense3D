using AlienDefense.Core;
using AlienDefense.UI.MainMenu;
using AlienDefense.UI.Profile;
using UnityEngine;

namespace AlienDefense.UI
{
    /// <summary>MainMenu's scene entry point. Receives application services via IApplicationServicesReceiver
    /// (never a global lookup), then hands them to each child presenter — MainMenuLevelSelectionPresenter
    /// (title/status/objectives/preview/Prev-Next/Play), MainMenuResourcePresenter (TopHUD),
    /// BottomNavigationPresenter (5 tabs), MainMenuRewardsPresenter (Quest banner / Daily Reward / VIP — all real
    /// persisted systems now), and ProfilePresenter (fullscreen overlay; does not steal IApplicationServicesReceiver).
    /// FeatureButton_02/03 (left rail) still have no backing system and stay disabled
    /// placeholders. Contains no business logic of its own: never computes progression, never spends currency.</summary>
    public sealed class MainMenuPresenter : MonoBehaviour, IApplicationServicesReceiver
    {
        [SerializeField]
        private MainMenuView _view;

        [SerializeField]
        private MainMenuLevelSelectionPresenter _levelSelectionPresenter;

        [SerializeField]
        private MainMenuResourcePresenter _resourcePresenter;

        [SerializeField]
        private BottomNavigationPresenter _bottomNavigationPresenter;

        [SerializeField]
        private MainMenuRewardsPresenter _rewardsPresenter;

        [SerializeField]
        [Tooltip("Optional. Completion Rewards list (left rail slot 2).")]
        private CompletionRewardsPresenter _completionRewardsPresenter;

        [SerializeField]
        [Tooltip("Optional. Deals hub (right rail FreeRewardButton). Without it that button opens the daily popup.")]
        private DealsHubPresenter _dealsHubPresenter;

        [SerializeField]
        [Tooltip("Optional. Galactic Mail Center (Play-screen Mail button + full-screen mailbox).")]
        private AlienDefense.UI.Mail.MailCenterPresenter _mailPresenter;

        [SerializeField]
        [Tooltip("Optional. Flies the rewards a just-finished level granted into the TopHUD. Does nothing when the " +
            "menu was not reached from a win.")]
        private MainMenuRewardFlyPresenter _rewardFlyPresenter;

        [SerializeField]
        [Tooltip("Optional. Galactic Missions (left rail slot 3 + quest banner).")]
        private AlienDefense.UI.Missions.MissionsPresenter _missionsPresenter;

        [SerializeField]
        [Tooltip("Optional. Resource Refill / Energy Refill popups (TopHUD Coin and Energy \"+\").")]
        private ResourceRefillPresenter _refillPresenter;

        [SerializeField]
        [Tooltip("Optional. Galactic Leaderboard (right rail Leaderboard button).")]
        private AlienDefense.UI.Leaderboard.LeaderboardPresenter _leaderboardPresenter;

        [SerializeField]
        [Tooltip("Right rail Leaderboard button (scene-built by GalacticMenuBuilder).")]
        private FeatureButtonView _leaderboardButton;

        [SerializeField]
        [Tooltip("Optional. Friends Center, public profiles, social privacy (built by AlienDefense/Social/UI). Hidden where Social is not enabled.")]
        private AlienDefense.UI.Social.SocialMenuPresenter _socialPresenter;

        [SerializeField]
        [Tooltip("Optional. Phase 4 Event Center (built by AlienDefense/LiveOps/5). Hidden where events are not enabled.")]
        private AlienDefense.UI.LiveOps.EventCenterPresenter _eventCenterPresenter;

        [SerializeField]
        [Tooltip("Optional. Phase 4 contextual onboarding hints (built by AlienDefense/LiveOps/5).")]
        private AlienDefense.UI.LiveOps.OnboardingPresenter _onboardingPresenter;

        [SerializeField]
        private MenuShellPresenter _menuShellPresenter;

        [SerializeField]
        [Tooltip("Optional. Built by AlienDefense/Setup/48 (Account Center).")]
        private AlienDefense.UI.Account.AccountCenterPresenter _accountCenterPresenter;

        [SerializeField]
        private ProfilePresenter _profilePresenter;

        [SerializeField]
        [Tooltip("Optional.")]
        private BackNavigationController _backNavigation;

        // Settings > Reduced motion: every looping UiPulse of the menu holds still (collected once, never per frame).
        private AlienDefense.Settings.SettingsService _motionSettings;
        private AlienDefense.UI.Kit.UiPulse[] _pulses = System.Array.Empty<AlienDefense.UI.Kit.UiPulse>();

        private void ApplyReducedMotion(AlienDefense.Save.GameSettings settings)
        {
            for (int i = 0; i < _pulses.Length; i++)
            {
                if (_pulses[i] != null) _pulses[i].Still = settings.ReducedMotion;
            }
        }

        public void ReceiveApplicationServices(ApplicationServices services)
        {
            _motionSettings = services != null ? services.SettingsService : null;
            if (_motionSettings != null)
            {
                _pulses = FindObjectsByType<AlienDefense.UI.Kit.UiPulse>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                ApplyReducedMotion(_motionSettings.Current);
                _motionSettings.SettingsChanged += ApplyReducedMotion;
            }

            _menuShellPresenter?.Initialize(services);
            _levelSelectionPresenter?.Initialize(services);
            if (_levelSelectionPresenter != null)
            {
                // objective chests grant coins / gems / items: refresh the top bar right away
                _levelSelectionPresenter.ObjectiveClaimed += HandleObjectiveClaimed;
            }

            _resourcePresenter?.Initialize(services, _menuShellPresenter);
            _bottomNavigationPresenter?.Initialize(_menuShellPresenter);
            _rewardsPresenter?.Initialize(services);
            if (_completionRewardsPresenter != null)
            {
                _completionRewardsPresenter.ClaimableChanged += HandleCompletionClaimableChanged;
                _completionRewardsPresenter.Initialize(services, _levelSelectionPresenter);
            }

            if (_dealsHubPresenter != null)
            {
                _dealsHubPresenter.AttentionChanged += HandleDealsAttentionChanged;
                _dealsHubPresenter.Initialize(services);
            }

            _mailPresenter?.Initialize(services);

            if (_profilePresenter == null)
            {
                _profilePresenter = GetComponent<ProfilePresenter>(); // the screen is scene-built (menu 44), never at runtime
            }

            _profilePresenter?.Initialize(services);

            // Account Center (Unity Authentication): opened from Profile > Settings > Account.
            if (_accountCenterPresenter != null)
            {
                _accountCenterPresenter.Initialize(services);
                if (_profilePresenter != null && _profilePresenter.Settings != null && _accountCenterPresenter.IsAvailable)
                {
                    _profilePresenter.Settings.AccountHandler = _accountCenterPresenter.Open;
                }
            }

            if (_missionsPresenter != null)
            {
                _missionsPresenter.ClaimableChanged += HandleMissionsClaimableChanged;
                _missionsPresenter.RewardsGranted += HandleMissionRewardsGranted;
                _missionsPresenter.Initialize(services);
            }

            _leaderboardPresenter?.Initialize(services);
            SetupSocial(services);
            if (_eventCenterPresenter != null)
            {
                _eventCenterPresenter.Initialize(services);
                _eventCenterPresenter.RewardsGranted += HandleMissionRewardsGranted; // HUD currencies
            }

            // EVENT missions tab: honest empty state + "Open Event Center" through the one existing Event Center
            if (_missionsPresenter != null && _eventCenterPresenter != null && _eventCenterPresenter.IsAvailable)
            {
                _missionsPresenter.EventAvailability = () => _eventCenterPresenter.MissionAvailability;
                _missionsPresenter.OpenEventCenter = () =>
                {
                    _missionsPresenter.Close();
                    _eventCenterPresenter.Open();
                };
            }

            _onboardingPresenter?.Initialize(services);
            SetupRefill(services);
            if (_rewardsPresenter != null)
            {
                _rewardsPresenter.MissionsRequested += HandleMissionsClicked;
                if (_missionsPresenter != null)
                {
                    _rewardsPresenter.MissionIconResolver = _missionsPresenter.IconFor;
                    _rewardsPresenter.RefreshBanner();
                }
            }

            AnnouncePersonalBest(services);
            OpenRequestedScreen(services);

            // Last, so the HUD it counts up has already been filled with the real totals. Cards, blueprints and
            // loot fly down into the Inventory tab, so the resource presenter needs to know where it is.
            _resourcePresenter?.SetInventoryTab(_view != null && _view.BottomNavigation != null
                ? _view.BottomNavigation.UpgradeTab
                : null);
            _rewardFlyPresenter?.Initialize(services, _resourcePresenter);

            SetupFeatureRails();
            WireProfileAvatar();

            _backNavigation?.SetHandler(HandleBackRequested);
        }

        private void SetupRefill(ApplicationServices services)
        {
            if (_refillPresenter == null) return;
            var routes = new ResourceRefillPresenter.Routes
            {
                OpenResourcePacks = _menuShellPresenter != null
                    ? () => _menuShellPresenter.OpenShopAt(AlienDefense.Shop.ShopCategory.ResourcePacks)
                    : (System.Action)null,
                GoToCampaign = _menuShellPresenter != null ? () => _menuShellPresenter.SwitchTab(MenuTab.Play) : (System.Action)null,
                OpenMissions = _missionsPresenter != null ? () => _missionsPresenter.Open() : (System.Action)null,
                OpenDailyRewards = _rewardsPresenter != null ? _rewardsPresenter.OpenDailyRewardPanel : (System.Action)null,
                OpenFriends = _socialPresenter != null ? _socialPresenter.OpenFriends : (System.Action)null,
                FriendsAvailable = () => _socialPresenter != null && _socialPresenter.IsAvailable, // Social signs in later
                WalletChanged = () => _menuShellPresenter?.RefreshHud(),
            };
            _refillPresenter.Initialize(services, routes);
        }

        private void SetupSocial(ApplicationServices services)
        {
            if (_socialPresenter == null) return;
            if (_missionsPresenter != null) _socialPresenter.EmblemResolver = _missionsPresenter.EmblemFor;
            _socialPresenter.WalletRefresh = () => _resourcePresenter?.Refresh(); // cosmetic purchases spend coins / diamonds
            _socialPresenter.Initialize(services, _missionsPresenter != null ? (System.Func<AlienDefense.UI.Missions.GalacticNotification, bool>)_missionsPresenter.Notify : null);
            if (!_socialPresenter.IsAvailable) return;
            _socialPresenter.EditProfileRequested += HandleAvatarClicked;
            _socialPresenter.EditNameRequested += HandleEditNameRequested;
            if (_missionsPresenter != null) _missionsPresenter.SocialBannerTapped += HandleSocialBanner;
            if (_leaderboardPresenter != null)
            {
                _leaderboardPresenter.PublicProfileOpener = _socialPresenter.OpenProfile;
                _leaderboardPresenter.FriendsCenterOpener = _socialPresenter.OpenFriends;
                _leaderboardPresenter.AttachSocialRankings(services.Social, _socialPresenter.Art); // Phase 3 categories / periods
            }
        }

        private void HandleEditNameRequested()
        {
            if (_accountCenterPresenter != null && _accountCenterPresenter.IsAvailable && _accountCenterPresenter.HasNameEditor) _accountCenterPresenter.OpenEditName();
            else _profilePresenter?.Open();
        }

        /// <summary>One menu popup at a time: a friends banner over another popup waits for the player to close that first.</summary>
        private void HandleSocialBanner() => _socialPresenter?.HandleBannerTapped();

        private void SetupFeatureRails()
        {
            if (_view == null)
            {
                return;
            }

            FeatureButtonView[] leftButtons = _view.LeftFeatureButtons;

            // Slot 0 (left rail) = VIP — a real system now.
            if (leftButtons.Length > 0 && leftButtons[0] != null)
            {
                leftButtons[0].SetInteractable(true);
                leftButtons[0].SetBadgeVisible(false);
                leftButtons[0].SetNotification(false);
                leftButtons[0].SetCountdown(null);
                leftButtons[0].Clicked += HandleVipButtonClicked;
            }

            // Slot 1 (left rail) = Completion Rewards (objective chests of every campaign level).
            int firstPlaceholder = 1;
            if (_completionRewardsPresenter != null && leftButtons.Length > 1 && leftButtons[1] != null)
            {
                leftButtons[1].SetInteractable(true);
                leftButtons[1].SetCountdown(null);
                leftButtons[1].SetNotification(_completionRewardsPresenter.CountClaimable() > 0);
                leftButtons[1].Clicked += HandleCompletionRewardsClicked;
                firstPlaceholder = 2;
            }

            // Slot 2 (left rail) = Galactic Missions.
            if (firstPlaceholder == 2 && _missionsPresenter != null && _missionsPresenter.IsAvailable && leftButtons.Length > 2 && leftButtons[2] != null)
            {
                leftButtons[2].SetInteractable(true);
                leftButtons[2].SetCountdown(null);
                leftButtons[2].SetNotification(_missionsPresenter.CountClaimable() > 0);
                leftButtons[2].Clicked += HandleMissionsClicked;
                firstPlaceholder = 3;
            }

            // Remaining left-rail slots have no backing feature yet.
            for (int i = firstPlaceholder; i < leftButtons.Length; i++)
            {
                SetFeaturePlaceholder(leftButtons[i]);
            }

            // Right rail slot 3 = Galactic Leaderboard.
            if (_leaderboardButton != null)
            {
                bool available = _leaderboardPresenter != null && _leaderboardPresenter.IsAvailable;
                _leaderboardButton.gameObject.SetActive(available);
                if (available)
                {
                    _leaderboardButton.SetInteractable(true);
                    _leaderboardButton.SetCountdown(null);
                    _leaderboardButton.SetNotification(false); // rank rewards need an online season (none yet)
                    _leaderboardButton.Clicked += HandleLeaderboardClicked;
                }
            }

            // Daily Reward — this project has no separate "watch ad for a free gift" system, so both slots open
            // the same daily-login popup (see MainMenuRewardsPresenter.OpenDailyRewardPanel's doc comment).
            SetupDailyRewardButton(_view.DailyButton);
            if (_dealsHubPresenter != null && _view.FreeRewardButton != null)
            {
                // Right rail slot 2 = Deals hub (offers, VIP, check-in, campaign packs in one place).
                _view.FreeRewardButton.SetInteractable(true);
                _view.FreeRewardButton.SetCountdown(null);
                _view.FreeRewardButton.Clicked += HandleDealsClicked;
            }
            else
            {
                SetupDailyRewardButton(_view.FreeRewardButton);
            }
        }

        private void WireProfileAvatar()
        {
            PlayerProfileWidgetView profileWidget = _view != null ? _view.PlayerProfileWidget : null;
            if (profileWidget == null)
            {
                return;
            }

            profileWidget.AvatarClicked -= HandleAvatarClicked;
            profileWidget.AvatarClicked += HandleAvatarClicked;
        }

        private void SetupDailyRewardButton(FeatureButtonView button)
        {
            if (button == null)
            {
                return;
            }

            button.SetInteractable(true);
            button.SetNotification(false);
            button.SetCountdown(null);
            button.Clicked += HandleDailyRewardButtonClicked;
        }

        private static void SetFeaturePlaceholder(FeatureButtonView button)
        {
            if (button == null)
            {
                return;
            }

            button.SetInteractable(false);
            button.SetNotification(false);
            button.SetCountdown(null);
        }

        private void HandleAvatarClicked()
        {
            _profilePresenter?.Open();
        }

        private void HandleVipButtonClicked()
        {
            _rewardsPresenter?.OpenVipPanel();
        }

        private void HandleDailyRewardButtonClicked()
        {
            _rewardsPresenter?.OpenDailyRewardPanel();
        }

        private void HandleObjectiveClaimed()
        {
            _menuShellPresenter?.RefreshHud();
        }

        private void HandleDealsClicked()
        {
            _dealsHubPresenter?.Open();
        }

        private void HandleDealsAttentionChanged(bool attention)
        {
            if (_view != null && _view.FreeRewardButton != null)
            {
                _view.FreeRewardButton.SetNotification(attention);
            }
        }

        private void HandleCompletionRewardsClicked()
        {
            _completionRewardsPresenter?.Open();
        }

        private void HandleCompletionClaimableChanged(bool anyClaimable)
        {
            FeatureButtonView[] leftButtons = _view != null ? _view.LeftFeatureButtons : null;
            if (leftButtons != null && leftButtons.Length > 1 && leftButtons[1] != null)
            {
                leftButtons[1].SetNotification(anyClaimable);
            }
        }

        /// <summary>"NEW PERSONAL BEST!" banner for the level the last victory improved (one shot).</summary>
        private void AnnouncePersonalBest(AlienDefense.Core.ApplicationServices services)
        {
            if (services?.Leaderboard == null || _missionsPresenter == null) return;
            if (!services.Leaderboard.TakePendingPersonalBest(out string levelId, out int improvement)) return;
            int number = services.LevelCatalog != null ? services.LevelCatalog.IndexOf(levelId) + 1 : 0;
            var loc = services.Localization;
            string head = loc != null ? loc.Get("notify.best", "NEW PERSONAL BEST!") : "NEW PERSONAL BEST!";
            string text = loc != null ? loc.Format("notify.best.desc", "Level {0}: +{1:N0} ranking points", number, improvement)
                : "Level " + number + ": +" + improvement.ToString("N0") + " ranking points";
            _missionsPresenter.Notify(new AlienDefense.UI.Missions.GalacticNotification(AlienDefense.UI.Missions.NotificationKind.NewPersonalBest,
                "best:" + levelId, head, text, _missionsPresenter.IconFor(AlienDefense.Missions.MissionIcon.Trophy),
                AlienDefense.UI.Missions.NotificationQueue.DefaultPriority(AlienDefense.UI.Missions.NotificationKind.NewPersonalBest)));
        }

        /// <summary>Opens the screen the previous scene asked for (victory panel MISSIONS button). Consumed once.</summary>
        private void OpenRequestedScreen(AlienDefense.Core.ApplicationServices services)
        {
            if (services?.MenuIntent == null) return;
            switch (services.MenuIntent.Consume())
            {
                case AlienDefense.Core.PendingMenuIntent.Target.Missions:
                    _missionsPresenter?.Open();
                    break;
                case AlienDefense.Core.PendingMenuIntent.Target.Leaderboard:
                    _leaderboardPresenter?.Open();
                    break;
                case AlienDefense.Core.PendingMenuIntent.Target.Events:
                    _eventCenterPresenter?.Open();
                    break;
            }
        }

        private void HandleMissionsClicked()
        {
            _missionsPresenter?.Open();
        }

        private void HandleLeaderboardClicked()
        {
            _leaderboardPresenter?.Open();
        }

        private void HandleMissionsClaimableChanged(int count)
        {
            FeatureButtonView[] leftButtons = _view != null ? _view.LeftFeatureButtons : null;
            if (leftButtons != null && leftButtons.Length > 2 && leftButtons[2] != null)
            {
                leftButtons[2].SetNotification(count > 0);
            }
        }

        private void HandleMissionRewardsGranted()
        {
            _menuShellPresenter?.RefreshHud();
        }

        private void HandleBackRequested()
        {
            if (_mailPresenter != null && _mailPresenter.TryHandleBack())
            {
                return; // the mailbox is a full-screen layer above everything else
            }

            if (_levelSelectionPresenter != null && _levelSelectionPresenter.TryHandleBack())
            {
                return; // chest reward reveal: skip, then collect
            }

            if (_onboardingPresenter != null && _onboardingPresenter.TryHandleBack())
            {
                return; // hint first
            }

            if (_refillPresenter != null && _refillPresenter.TryHandleBack())
            {
                return;
            }

            if (_eventCenterPresenter != null && _eventCenterPresenter.TryHandleBack())
            {
                return; // detail -> Event Center
            }

            if (_socialPresenter != null && _socialPresenter.TryHandleBack())
            {
                return; // dialog -> privacy -> public profile -> Friends Center
            }

            if (_accountCenterPresenter != null && _accountCenterPresenter.IsOpen && _accountCenterPresenter.TryHandleBack())
            {
                return; // opened above the Profile screen: close it before the profile handles Back
            }

            if (_missionsPresenter != null && _missionsPresenter.TryHandleBack())
            {
                return;
            }

            if (_leaderboardPresenter != null && _leaderboardPresenter.TryHandleBack())
            {
                return;
            }

            if (_completionRewardsPresenter != null && _completionRewardsPresenter.TryHandleBack())
            {
                return;
            }

            if (_dealsHubPresenter != null && _dealsHubPresenter.TryHandleBack())
            {
                return;
            }

            if (_profilePresenter != null && _profilePresenter.TryHandleBack())
            {
                return; // popup -> Settings page -> Profile screen, one step per Back
            }

            if (_menuShellPresenter != null && _menuShellPresenter.TryHandleBack())
            {
                return; // the Shop closed a popup or returned to the previous tab
            }

            HandleExitRequested();
        }

        private void HandleExitRequested()
        {
#if UNITY_EDITOR
            Debug.Log("[MainMenuPresenter] Exit requested (no-op in the Editor).");
#else
            Application.Quit();
#endif
        }

        private void OnDestroy()
        {
            if (_motionSettings != null) _motionSettings.SettingsChanged -= ApplyReducedMotion;
            if (_levelSelectionPresenter != null)
            {
                _levelSelectionPresenter.ObjectiveClaimed -= HandleObjectiveClaimed;
            }

            if (_socialPresenter != null)
            {
                _socialPresenter.EditProfileRequested -= HandleAvatarClicked;
                _socialPresenter.EditNameRequested -= HandleEditNameRequested;
                if (_missionsPresenter != null) _missionsPresenter.SocialBannerTapped -= HandleSocialBanner;
            }

            if (_view == null)
            {
                return;
            }

            if (_view.PlayerProfileWidget != null)
            {
                _view.PlayerProfileWidget.AvatarClicked -= HandleAvatarClicked;
            }

            FeatureButtonView[] leftButtons = _view.LeftFeatureButtons;
            if (leftButtons.Length > 0 && leftButtons[0] != null)
            {
                leftButtons[0].Clicked -= HandleVipButtonClicked;
            }

            if (leftButtons.Length > 1 && leftButtons[1] != null)
            {
                leftButtons[1].Clicked -= HandleCompletionRewardsClicked;
            }

            if (_completionRewardsPresenter != null)
            {
                _completionRewardsPresenter.ClaimableChanged -= HandleCompletionClaimableChanged;
            }

            if (_dealsHubPresenter != null)
            {
                _dealsHubPresenter.AttentionChanged -= HandleDealsAttentionChanged;
            }

            if (_view.DailyButton != null)
            {
                _view.DailyButton.Clicked -= HandleDailyRewardButtonClicked;
            }

            if (_view.FreeRewardButton != null)
            {
                _view.FreeRewardButton.Clicked -= HandleDailyRewardButtonClicked;
                _view.FreeRewardButton.Clicked -= HandleDealsClicked;
            }
        }
    }
}
