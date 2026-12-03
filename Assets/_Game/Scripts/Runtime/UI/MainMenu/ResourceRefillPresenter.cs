using System;
using AlienDefense.Core;
using AlienDefense.Economy;
using UnityEngine;

namespace AlienDefense.UI.MainMenu
{
    /// <summary>The TopHUD "+" popups. Coins "+" opens RESOURCE REFILL (where coins really come from: Resource Packs,
    /// campaign, missions, daily rewards), Play Energy "+" opens ENERGY REFILL (real PlayEnergyService amount and
    /// timers, real friend energy gifts when Social is on). Paid / ad refills are gated by ResourceRefillConfig. The
    /// only approved one is energy for Gems (in-game currency, never real money), bought with a two-tap confirm; the
    /// other rows only navigate (close the popup, then route). Lives next to MainMenuPresenter, which hands it the routes.</summary>
    public sealed class ResourceRefillPresenter : MonoBehaviour
    {
        /// <summary>Where each row's button leads. A null route hides that row (feature not in this scene).</summary>
        public sealed class Routes
        {
            public Action OpenResourcePacks;
            public Action GoToCampaign;
            public Action OpenMissions;
            public Action OpenDailyRewards;
            public Action OpenFriends;
            public Func<bool> FriendsAvailable;
            public Action WalletChanged;
        }

        [SerializeField] private RefillPopupView _coinPopup;
        [SerializeField, Tooltip("The ENERGY REFILL panel (two offer cards).")] private EnergyRefillPanelView _energyPanel;
        [SerializeField] private ResourceRefillConfig _config;

        [Header("Icons")]
        [SerializeField] private Sprite _coinIcon;
        [SerializeField] private Sprite _gemIcon;
        [SerializeField] private Sprite _energyIcon;
        [SerializeField] private Sprite _packIcon;
        [SerializeField] private Sprite _campaignIcon;
        [SerializeField] private Sprite _missionIcon;
        [SerializeField] private Sprite _dailyIcon;
        [SerializeField] private Sprite _friendIcon;
        [SerializeField] private Sprite _adIcon;
        [SerializeField] private Sprite _exchangeIcon;
        [SerializeField] private Sprite _clockIcon;

        private ResourceRefillService _service;
        private Routes _routes = new Routes();
        private float _confirmUntil = -1f;
        private float _flashUntil = -1f;
        private float _nextTick;
        private int _shownSeconds = -1;

        public ResourceRefillService Service => _service;
        public RefillPopupView CoinPopup => _coinPopup;
        public EnergyRefillPanelView EnergyPanel => _energyPanel;
        public bool IsOpen => (_coinPopup != null && _coinPopup.IsOpen) || (_energyPanel != null && _energyPanel.IsOpen);

        private static bool IsDevelopmentBuild => Application.isEditor || Debug.isDebugBuild;

        public void Initialize(ApplicationServices services, Routes routes)
        {
            var service = new ResourceRefillService(services?.PlayerProfileService, services?.PlayEnergy, _config);
            service.UseServerWallet(services?.Wallet);
            InitializeWithService(service, routes);
        }

        /// <summary>Same, with a ready service (tests). The service's config must be this presenter's config.</summary>
        public void InitializeWithService(ResourceRefillService service, Routes routes)
        {
            _service = service;
            _routes = routes ?? new Routes();
        }

        public ResourceRefillConfig Config => _config;

        // ------------------------------------------------------------------ coins

        public void OpenCoins()
        {
            if (_coinPopup == null || _service == null || IsOpen) return;
            _coinPopup.SetHeader(_coinIcon, CurrencyFormatter.Format(_service.Coins), "Coins upgrade towers, the Base and research.");
            _coinPopup.BeginRows();
            Row(_coinPopup, _packIcon, "Coin Packs", "Resource Packs in the Shop include coins.", "View Packs", _routes.OpenResourcePacks);
            Row(_coinPopup, _campaignIcon, "Campaign Rewards", "Win campaign levels and open their chests.", "Go to", _routes.GoToCampaign);
            Row(_coinPopup, _missionIcon, "Mission Rewards", "Complete Galactic Missions for coin rewards.", "Go to", _routes.OpenMissions);
            Row(_coinPopup, _dailyIcon, "Daily Rewards", "Log in every day to claim free rewards.", "Go to", _routes.OpenDailyRewards);

            if (_service.GemToCoinApproved)
            {
                RefillRowView ex = _coinPopup.AddRow();
                ex?.Bind(_exchangeIcon, "Gems to Coins",
                    _config.GemToCoinGems + " Gems = " + CurrencyFormatter.Format(_config.GemToCoinCoins) + " Coins",
                    "Exchange", _service.CanExchangeGemsForCoins(), null, HandleExchange);
            }
            else
            {
                _coinPopup.AddRow()?.Bind(_exchangeIcon, "Gems to Coins", "Exchange is not available yet.", "Exchange", false, "COMING SOON", null);
            }

            AddAdConcept(_coinPopup);
            _coinPopup.EndRows();
            _coinPopup.SetFootnote("Nothing is bought from this window: each button opens an existing screen.");
            _coinPopup.Open();
        }

        private void HandleExchange()
        {
            if (_service != null && _service.TryExchangeGemsForCoins())
            {
                _routes.WalletChanged?.Invoke();
                _coinPopup?.SetHeader(_coinIcon, CurrencyFormatter.Format(_service.Coins), "Exchange complete.");
            }
        }

        // ------------------------------------------------------------------ energy

        /// <summary>Seconds the "Confirm" state waits for the second tap before going back to the price.</summary>
        private const float ConfirmWindow = 3f;

        /// <summary>Opens the ENERGY REFILL panel: status line (real PlayEnergyService amount + next natural point), the
        /// free-with-ad card (Editor / development builds only, disabled: no Ads SDK) and the Gem card (approved
        /// price, two-tap confirm, "Left today"), plus the Friend Gifts link while Social is available.</summary>
        public void OpenEnergy()
        {
            if (_energyPanel == null || _service == null || !_service.HasEnergy || IsOpen) return;
            _confirmUntil = -1f;
            _flashUntil = -1f;
            bool friends = _routes.OpenFriends != null && (_routes.FriendsAvailable == null || _routes.FriendsAvailable());
            _energyPanel.SetFriendLink(friends ? _routes.OpenFriends : null);
            _energyPanel.SetAdCardVisible(_service.ShowDevAdConcept(IsDevelopmentBuild));
            RefreshEnergyPanel(DateTime.UtcNow);
            _shownSeconds = -1;
            _nextTick = 0f;
            _energyPanel.Open();
            RecoverPendingRefill();
        }

        /// <summary>A refill whose answer was lost (app closed) is settled from the server ledger: delivered once if it was charged.</summary>
        private async void RecoverPendingRefill()
        {
            if (_serverBusy || _service == null || !_service.UsesServerWallet) return;
            _serverBusy = true;
            try
            {
                int before = _service.GetEnergy(DateTime.UtcNow).Current;
                AlienDefense.Economy.WalletSpendResult r = await _service.RecoverPendingRefillAsync();
                if (this == null || r != AlienDefense.Economy.WalletSpendResult.AlreadyApplied) return;
                _routes.WalletChanged?.Invoke();
                _energyPanel?.SetStatus("+" + (_service.GetEnergy(DateTime.UtcNow).Current - before) + " Energy (earlier refill completed)");
                _flashUntil = Time.unscaledTime + 2f;
                RefreshEnergyPanel(DateTime.UtcNow);
            }
            finally
            {
                _serverBusy = false;
            }
        }

        private void RefreshEnergyPanel(DateTime nowUtc)
        {
            if (_energyPanel == null || _service == null) return;
            if (Time.unscaledTime >= _flashUntil) _energyPanel.SetStatus(PanelStatus(_service.GetEnergy(nowUtc)));
            if (_energyPanel.AdCard != null && _energyPanel.AdCard.gameObject.activeSelf)
            {
                // concept only: no Ads SDK, no reward amount - never pressable
                _energyPanel.AdCard.Bind(_energyIcon, "Watch Ad", "Coming soon", _adIcon, "Free", false, null);
            }

            RefreshGemCard(nowUtc);
        }

        /// <summary>The Gem card: "+30", "Left today: N" or why it cannot be bought (full / not enough room for the
        /// whole +30 / daily limit / Gems), and the price on the button ("Confirm" after the first tap).</summary>
        private void RefreshGemCard(DateTime nowUtc)
        {
            EnergyRefillCardView card = _energyPanel != null ? _energyPanel.GemCard : null;
            if (card == null || _service == null) return;
            ResourceRefillService.GemRefillState state = _service.GetGemRefillState(nowUtc);
            if (state == ResourceRefillService.GemRefillState.NotApproved)
            {
                card.Bind(_energyIcon, "+?", "Coming soon", _gemIcon, "Soon", false, null);
                return;
            }

            int amount = _service.GemRefillAmount(nowUtc);
            string gain = _config != null && _config.GemEnergyRefillAmount > 0 ? "+" + amount : "Fill";
            int left = _service.GemRefillsLeftToday(nowUtc);
            string leftLine = _service.GemRefillDailyLimit > 0 ? "Left today: " + left : "No daily limit";
            string info;
            switch (state)
            {
                case ResourceRefillService.GemRefillState.Full:
                    info = "Energy is full";
                    break;
                case ResourceRefillService.GemRefillState.NotEnoughRoom:
                    info = "Use at " + (_service.GetEnergy(nowUtc).Max - amount) + " or less";
                    break;
                case ResourceRefillService.GemRefillState.NotEnoughGems:
                    info = "Need " + _service.GemRefillCost + " Gems";
                    break;
                default:
                    info = leftLine; // Available, or the daily limit reached ("Left today: 0")
                    break;
            }

            bool available = state == ResourceRefillService.GemRefillState.Available;
            bool confirming = available && _confirmUntil > Time.unscaledTime;
            card.Bind(_energyIcon, gain, info, confirming ? null : _gemIcon, confirming ? "Confirm" : _service.GemRefillCost.ToString(), available, HandleGemRefill);
        }

        private void HandleGemRefill()
        {
            if (_service == null) return;
            DateTime now = DateTime.UtcNow;
            if (_confirmUntil <= Time.unscaledTime)
            {
                _confirmUntil = Time.unscaledTime + ConfirmWindow; // first tap: ask to confirm, nothing spent
                RefreshGemCard(now);
                return;
            }

            _confirmUntil = -1f;
            if (_service.UsesServerWallet)
            {
                RefillOnServer(now); // server-owned Gems: the server charges, the energy follows its confirmation
                return;
            }

            int before = _service.GetEnergy(now).Current;
            if (_service.TryRefillEnergyWithGems(now))
            {
                _routes.WalletChanged?.Invoke();
                int added = _service.GetEnergy(now).Current - before;
                _energyPanel?.SetStatus("+" + added + " Energy added!");
                _flashUntil = Time.unscaledTime + 2f; // keep the "added" line on screen for a moment
                _shownSeconds = -1;
            }

            RefreshGemCard(now);
        }

        private bool _serverBusy;

        private async void RefillOnServer(DateTime now)
        {
            if (_serverBusy) return;
            _serverBusy = true;
            _energyPanel?.SetStatus("Processing...");
            try
            {
                int before = _service.GetEnergy(now).Current;
                AlienDefense.Economy.WalletSpendResult r = await _service.TryRefillEnergyWithGemsServerAsync(now);
                if (this == null) return;
                switch (r)
                {
                    case AlienDefense.Economy.WalletSpendResult.Applied:
                    case AlienDefense.Economy.WalletSpendResult.AlreadyApplied:
                        _routes.WalletChanged?.Invoke();
                        _energyPanel?.SetStatus("+" + (_service.GetEnergy(DateTime.UtcNow).Current - before) + " Energy added!");
                        break;
                    case AlienDefense.Economy.WalletSpendResult.Offline: _energyPanel?.SetStatus("Connection lost. Try again."); break;
                    case AlienDefense.Economy.WalletSpendResult.NotEnoughGems: _energyPanel?.SetStatus("Not enough Gems."); break;
                    case AlienDefense.Economy.WalletSpendResult.DailyLimit: _energyPanel?.SetStatus("Daily limit reached."); break;
                    default: _energyPanel?.SetStatus("Refill unavailable right now."); break;
                }

                _flashUntil = Time.unscaledTime + 2f;
                _shownSeconds = -1;
                RefreshGemCard(DateTime.UtcNow);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
            finally
            {
                _serverBusy = false;
            }
        }

        /// <summary>1 Hz while the Energy panel is open: the status follows the real clock; the Gem card follows the
        /// amount (regen can make room for the whole +30) and drops an unanswered "Confirm".</summary>
        private void Update()
        {
            if (_energyPanel == null || !_energyPanel.IsOpen || _service == null) return;
            if (_confirmUntil > 0f && Time.unscaledTime >= _confirmUntil)
            {
                _confirmUntil = -1f; // no second tap: back to the price
                RefreshGemCard(DateTime.UtcNow);
            }

            if (Time.unscaledTime < _nextTick) return;
            _nextTick = Time.unscaledTime + 1f;
            DateTime now = DateTime.UtcNow;
            ResourceRefillService.EnergyStatus status = _service.GetEnergy(now);
            int key = status.Current * 100000 + status.SecondsToNext;
            if (key == _shownSeconds && Time.unscaledTime >= _flashUntil + 1f) return;
            bool amountChanged = _shownSeconds < 0 || _shownSeconds / 100000 != status.Current;
            _shownSeconds = key;
            if (Time.unscaledTime >= _flashUntil) _energyPanel.SetStatus(PanelStatus(status));
            if (amountChanged && _confirmUntil < 0f) RefreshGemCard(now);
        }

        /// <summary>"Energy 29/60   Next +1 in 5m 10s" / "Energy 60/60   Full".</summary>
        public static string PanelStatus(ResourceRefillService.EnergyStatus s)
        {
            if (s.Max <= 0) return string.Empty;
            return "Energy " + s.Current + "/" + s.Max + "   " + (s.IsFull ? "Full" : "Next +1 in " + MainMenuResourcePresenter.FormatCountdown(s.SecondsToNext));
        }

        public static string StatusLine(ResourceRefillService.EnergyStatus s)
        {
            if (s.Max <= 0) return string.Empty;
            return s.IsFull ? "Energy is full" : "Next +1 in " + MainMenuResourcePresenter.FormatCountdown(s.SecondsToNext);
        }

        public static string RecoveryLine(ResourceRefillService.EnergyStatus s)
        {
            string rate = "+1 every " + MainMenuResourcePresenter.FormatCountdown(Mathf.Max(1, s.RegenSeconds));
            return s.IsFull ? rate + ". Full now." : rate + ". Full in " + MainMenuResourcePresenter.FormatCountdown(s.SecondsToFull) + ".";
        }

        // ------------------------------------------------------------------ shared

        private void Row(RefillPopupView popup, Sprite icon, string title, string description, string label, Action route)
        {
            if (route == null) return; // feature not present in this build / scene: no dead row
            RefillPopupView owner = popup;
            popup.AddRow()?.Bind(icon, title, description, label, true, null, () =>
            {
                owner.Close();
                route();
            });
        }

        private void AddAdConcept(RefillPopupView popup)
        {
            if (_service == null || !_service.ShowDevAdConcept(IsDevelopmentBuild)) return;
            popup.AddRow()?.Bind(_adIcon, "Free Refill (Ads)", "Concept only: no ads are integrated.", "Watch", false, "DEV CONCEPT", null);
        }

        /// <summary>Android back: closes an open refill popup.</summary>
        public bool TryHandleBack()
        {
            if (_energyPanel != null && _energyPanel.IsOpen)
            {
                _energyPanel.Close();
                return true;
            }

            if (_coinPopup != null && _coinPopup.IsOpen)
            {
                _coinPopup.Close();
                return true;
            }

            return false;
        }
    }
}
