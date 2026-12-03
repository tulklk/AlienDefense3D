using System;
using System.Collections.Generic;
using AlienDefense.Core;
using AlienDefense.Progression;
using AlienDefense.Save;
using AlienDefense.Shop;
using AlienDefense.UI.Shop;
using UnityEngine;

namespace AlienDefense.UI.MainMenu
{
    /// <summary>Deals hub: one place that shows what is going on in every reward/offer system and routes to the real
    /// screen. Every number comes from an existing service: daily check-in streak (profile + DailyRewardCalculator),
    /// VIP tiers (profile.VipTier + VipTierTable), Shop limited offers / campaign packs / premium pass (ShopService:
    /// item state + the real offer-cycle countdown). Gachapon Workshop has no backend, so its tile is a locked
    /// "Coming soon" preview without button, timer or price.</summary>
    public sealed class DealsHubPresenter : MonoBehaviour
    {
        public enum Tile
        {
            DailyCheckIn = 0,
            VipTiers = 1,
            LimitedOffers = 2,
            CampaignPacks = 3,
            PremiumPass = 4,
            Gachapon = 5,
        }

        [SerializeField]
        private DealsHubPanelView _view;

        [SerializeField]
        private MainMenuRewardsPresenter _rewardsPresenter;

        [SerializeField]
        private MenuShellPresenter _menuShell;

        [SerializeField]
        private ShopScreenPresenter _shopPresenter;

        private ApplicationServices _services;
        private readonly List<ShopItemData> _scratch = new List<ShopItemData>(16);
        private float _tickTimer;
        private ShopCategory _limitedCategory = ShopCategory.ResourcePacks;

        /// <summary>True when a tile has something to do (daily claim ready, offers available...). Drives the rail dot.</summary>
        public event Action<bool> AttentionChanged;

        public bool IsOpen => _view != null && _view.IsOpen;

        public void Initialize(ApplicationServices services)
        {
            _services = services;
            if (_view == null)
            {
                return;
            }

            _view.CloseClicked += Close;
            if (_rewardsPresenter != null) _rewardsPresenter.DailyRewardClaimed += HandleDailyClaimed;
            Hook(Tile.DailyCheckIn, () => CloseThen(() => _rewardsPresenter?.OpenDailyRewardPanel()));
            Hook(Tile.VipTiers, () => CloseThen(() => _rewardsPresenter?.OpenVipPanel()));
            Hook(Tile.LimitedOffers, () => CloseThen(() => OpenShop(_limitedCategory)));
            Hook(Tile.CampaignPacks, () => CloseThen(() => OpenShop(ShopCategory.CampaignPacks)));
            Hook(Tile.PremiumPass, () => CloseThen(() => OpenShop(ShopCategory.Vip)));
            AttentionChanged?.Invoke(Refresh(DateTime.UtcNow));
        }

        public void Open()
        {
            if (_view == null)
            {
                return;
            }

            Refresh(DateTime.UtcNow);
            _tickTimer = 0f;
            _view.Show();
        }

        public void Close()
        {
            _view?.Hide();
            AttentionChanged?.Invoke(Refresh(DateTime.UtcNow));
        }

        public bool TryHandleBack()
        {
            if (!IsOpen)
            {
                return false;
            }

            Close();
            return true;
        }

        private void Update()
        {
            if (!IsOpen)
            {
                return;
            }

            // countdowns tick once per second while the hub is open
            _tickTimer += Time.unscaledDeltaTime;
            if (_tickTimer >= 1f)
            {
                _tickTimer = 0f;
                Refresh(DateTime.UtcNow);
            }
        }

        private void Hook(Tile tile, Action action)
        {
            DealTileView view = _view.GetTile((int)tile);
            if (view != null)
            {
                view.Clicked += action;
            }
        }

        private void CloseThen(Action next)
        {
            _view?.Hide(); // frees the modal queue first so the next popup opens right away
            next?.Invoke();
        }

        private void OpenShop(ShopCategory category)
        {
            if (_menuShell == null)
            {
                return;
            }

            _menuShell.SwitchTab(MenuTab.Shop);
            _shopPresenter?.SelectCategory(category, false);
        }

        /// <summary>Rebinds all tiles; returns true when any tile wants attention.</summary>
        private bool Refresh(DateTime now)
        {
            if (_view == null)
            {
                return false;
            }

            bool attention = false;
            attention |= BindDaily(now);
            BindVip();
            attention |= BindLimitedOffers(now);
            BindCampaignPacks(now);
            BindPremium(now);
            BindGachapon();
            return attention;
        }

        private bool BindDaily(DateTime now)
        {
            DealTileView tile = _view.GetTile((int)Tile.DailyCheckIn);
            PlayerProfileService profile = _services?.PlayerProfileService;
            if (tile == null) return false;
            if (profile == null)
            {
                tile.SetLocked(true);
                return false;
            }

            tile.SetLocked(false);
            bool ready = DailyRewardCalculator.CanClaim(profile.LastDailyRewardClaimUtc, now);
            int day = ready
                ? DailyRewardCalculator.ComputeNextStreakDay(profile.LastDailyRewardClaimUtc, profile.DailyRewardStreakDay, now)
                : Mathf.Max(1, profile.DailyRewardStreakDay);
            tile.SetContent("Daily Check-in",
                ready ? $"Day {day}/7 reward is ready!" : $"Day {day}/7 claimed. Come back tomorrow.",
                ready ? "CLAIM" : "VIEW");
            tile.SetTimer(null);
            tile.SetAttention(ready);
            return ready;
        }

        private void BindVip()
        {
            DealTileView tile = _view.GetTile((int)Tile.VipTiers);
            PlayerProfileService profile = _services?.PlayerProfileService;
            if (tile == null) return;
            if (profile == null)
            {
                tile.SetLocked(true);
                return;
            }

            tile.SetLocked(false);
            int tier = profile.VipTier;
            int bonus = 0;
            for (int i = 0; i < VipTierTable.Tiers.Length; i++)
            {
                if (VipTierTable.Tiers[i].Tier == tier) bonus = Mathf.RoundToInt(VipTierTable.Tiers[i].CoinBonusMultiplier * 100f);
            }

            tile.SetContent("VIP Tiers",
                tier > 0 ? $"VIP {tier}: +{bonus}% coins per win" : "Gems unlock +coins per win",
                "OPEN");
            tile.SetTimer(null);
            tile.SetAttention(false);
        }

        private bool BindLimitedOffers(DateTime now)
        {
            DealTileView tile = _view.GetTile((int)Tile.LimitedOffers);
            ShopService shop = _shopPresenter != null ? _shopPresenter.Service : null;
            if (tile == null) return false;
            if (shop == null)
            {
                tile.SetLocked(true);
                return false;
            }

            shop.RollOfferCycleIfNeeded(now);
            int available = 0;
            int total = 0;
            bool categorySet = false;
            for (int c = 0; c <= (int)ShopCategory.Crystals; c++)
            {
                shop.Catalog.GetItems((ShopCategory)c, _scratch);
                for (int i = 0; i < _scratch.Count; i++)
                {
                    ShopItemData item = _scratch[i];
                    if (item == null || !item.LimitedTime) continue;
                    total++;
                    if (!categorySet)
                    {
                        _limitedCategory = (ShopCategory)c;
                        categorySet = true;
                    }

                    if (shop.GetState(item, now) == ShopItemState.Available) available++;
                }
            }

            if (total == 0)
            {
                tile.SetLocked(true);
                tile.SetContent("Limited Offers", "No limited offers right now", string.Empty);
                return false;
            }

            tile.SetLocked(false);
            tile.SetContent("Limited Offers",
                available > 0 ? $"{available} of {total} offers available" : "All offers bought this cycle",
                "SHOP");
            tile.SetTimer(shop.Catalog.ShowOfferCountdown ? ShopFormat.Countdown(shop.GetOfferTimeLeft(now)) : null); // no urgency timer unless approved
            tile.SetAttention(false); // a sale is not a task: no red dot
            return false;
        }

        private void BindCampaignPacks(DateTime now)
        {
            DealTileView tile = _view.GetTile((int)Tile.CampaignPacks);
            ShopService shop = _shopPresenter != null ? _shopPresenter.Service : null;
            if (tile == null) return;
            if (shop == null)
            {
                tile.SetLocked(true);
                return;
            }

            shop.Catalog.GetItems(ShopCategory.CampaignPacks, _scratch);
            int unlocked = 0;
            int owned = 0;
            for (int i = 0; i < _scratch.Count; i++)
            {
                ShopItemState state = shop.GetState(_scratch[i], now);
                if (state != ShopItemState.Locked) unlocked++;
                if (state == ShopItemState.SoldOut) owned++;
            }

            tile.SetLocked(false);
            tile.SetContent("Campaign Packs",
                _scratch.Count == 0 ? "No packs yet" : $"{unlocked}/{_scratch.Count} unlocked · {owned} owned",
                "SHOP");
            tile.SetTimer(null);
            tile.SetAttention(false);
        }

        private void BindPremium(DateTime now)
        {
            DealTileView tile = _view.GetTile((int)Tile.PremiumPass);
            ShopService shop = _shopPresenter != null ? _shopPresenter.Service : null;
            if (tile == null) return;
            if (shop == null)
            {
                tile.SetLocked(true);
                return;
            }

            tile.SetLocked(false);
            bool active = shop.IsVipActive(now);
            bool daily = shop.CanClaimVipDaily(now);
            tile.SetContent("Premium Pass",
                active ? (daily ? "Active · daily gems ready" : "Active · " + ShopFormat.Remaining(shop.GetVipTimeLeft(now)) + " left") : "Not active",
                daily ? "CLAIM" : "SHOP");
            tile.SetTimer(null);
            tile.SetAttention(daily);
        }

        private void BindGachapon()
        {
            DealTileView tile = _view.GetTile((int)Tile.Gachapon);
            if (tile == null) return;
            tile.SetContent("Gachapon Workshop", "Coming soon", string.Empty);
            tile.SetLocked(true);
        }

        private void HandleDailyClaimed()
        {
            AttentionChanged?.Invoke(Refresh(DateTime.UtcNow));
        }

        private void OnDestroy()
        {
            if (_rewardsPresenter != null) _rewardsPresenter.DailyRewardClaimed -= HandleDailyClaimed;
            if (_view != null)
            {
                _view.CloseClicked -= Close;
            }
        }
    }
}
