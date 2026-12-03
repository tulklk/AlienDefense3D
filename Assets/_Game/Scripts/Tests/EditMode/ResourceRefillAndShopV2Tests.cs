using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AlienDefense.Economy;
using AlienDefense.Save;
using AlienDefense.Shop;
using AlienDefense.UI;
using AlienDefense.UI.MainMenu;
using AlienDefense.UI.Shop;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AlienDefense.Tests.EditMode
{
    /// <summary>TopHUD "+" refills (ResourceRefillService gates, Energy status maths, popups + wiring in MainMenu) and
    /// Shop artwork V2 (menu 55: every package hero, resource icons, category bar states, no unapproved value claims or
    /// urgency timers on cards).</summary>
    public class ResourceRefillAndShopV2Tests
    {
        private const string MainMenu = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        private const string ConfigPath = "Assets/_Game/Data/Economy/ResourceRefillConfig.asset";
        private const string CatalogPath = "Assets/_Game/Data/Shop/ShopCatalog.asset";
        private const string ShopV2 = "Assets/_Game/Art/UI/ShopV2/";
        private string _dir;
        private readonly List<UnityEngine.Object> _created = new List<UnityEngine.Object>();

        [SetUp]
        public void SetUp() => _dir = Path.Combine(Application.temporaryCachePath, "RefillTests_" + Guid.NewGuid().ToString("N"));

        [TearDown]
        public void TearDown()
        {
            foreach (UnityEngine.Object o in _created) if (o != null) UnityEngine.Object.DestroyImmediate(o);
            _created.Clear();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private PlayerProfileService Profile()
        {
            var save = new SaveService(new SaveFileRepository(_dir));
            return new PlayerProfileService(save, save.LoadOrCreateDefault(null, "L1"));
        }

        private ResourceRefillConfig Config(bool energy, int cost, int amount, bool exchange, int gems, int coins, int dailyLimit = 0)
        {
            var c = ScriptableObject.CreateInstance<ResourceRefillConfig>();
            c.EditorSet(energy, cost, amount, exchange, gems, coins, dailyLimit);
            _created.Add(c);
            return c;
        }

        private static T Field<T>(UnityEngine.Object o, string name) where T : UnityEngine.Object =>
            new SerializedObject(o).FindProperty(name).objectReferenceValue as T;

        // ------------------------------------------------------------------ gates

        [Test]
        public void ShippedConfig_OnlyTheApprovedGemEnergyRefillIsOn()
        {
            var c = AssetDatabase.LoadAssetAtPath<ResourceRefillConfig>(ConfigPath);
            Assert.IsNotNull(c, ConfigPath);
            // approved by the user on 2026-11-29: +30 energy for 50 Gems, 3 per local day
            Assert.IsTrue(c.GemEnergyRefillApproved);
            Assert.AreEqual(50, c.GemEnergyRefillCost);
            Assert.AreEqual(30, c.GemEnergyRefillAmount);
            Assert.AreEqual(3, c.GemEnergyRefillDailyLimit);
            Assert.IsFalse(c.GemToCoinApproved, "gems-to-coins needs an approved rate");
            Assert.AreEqual(0, c.GemToCoinGems, "no unapproved number is stored");
        }

        [Test]
        public void GemEnergyRefill_AddsThirtyForFifty_OnlyWhenAllFits_ThreeTimesPerDay()
        {
            PlayerProfileService p = Profile();
            p.AddGems(1000);
            int gems = p.Gems;
            var energy = new PlayEnergyService(p, 60, 5, 8f);
            DateTime now = DateTime.UtcNow;
            var s = new ResourceRefillService(p, energy, Config(true, 50, 30, false, 0, 0, 3));

            p.SetPlayEnergyState(45, now.Ticks);
            Assert.AreEqual(ResourceRefillService.GemRefillState.NotEnoughRoom, s.GetGemRefillState(now), "45/60: +30 would be cut short");
            Assert.IsFalse(s.TryRefillEnergyWithGems(now));
            Assert.AreEqual(gems, p.Gems, "never the full price for a partial refill");

            p.SetPlayEnergyState(0, now.Ticks);
            for (int i = 0; i < 3; i++)
            {
                Assert.IsTrue(s.TryRefillEnergyWithGems(now), "refill " + (i + 1));
                Assert.AreEqual(30, energy.GetCurrent(now));
                p.SetPlayEnergyState(0, now.Ticks); // played it away
            }

            Assert.AreEqual(gems - 150, p.Gems);
            Assert.AreEqual(0, s.GemRefillsLeftToday(now));
            Assert.AreEqual(ResourceRefillService.GemRefillState.DailyLimitReached, s.GetGemRefillState(now));
            Assert.IsFalse(s.TryRefillEnergyWithGems(now), "4th refill of the day refused");
            Assert.AreEqual(gems - 150, p.Gems);

            DateTime tomorrow = now.ToLocalTime().Date.AddDays(1).AddHours(1).ToUniversalTime();
            p.SetPlayEnergyState(0, tomorrow.Ticks);
            Assert.AreEqual(3, s.GemRefillsLeftToday(tomorrow), "resets at local midnight");
            Assert.IsTrue(s.TryRefillEnergyWithGems(tomorrow));

            var poor = Profile();
            var poorEnergy = new PlayEnergyService(poor, 60, 5, 8f);
            poor.SetPlayEnergyState(0, now.Ticks);
            var ps = new ResourceRefillService(poor, poorEnergy, Config(true, 50, 30, false, 0, 0, 3));
            if (poor.Gems > 0) poor.TrySpendGems(poor.Gems);
            poor.AddGems(49);
            Assert.AreEqual(ResourceRefillService.GemRefillState.NotEnoughGems, ps.GetGemRefillState(now));
            Assert.IsFalse(ps.TryRefillEnergyWithGems(now));
            Assert.AreEqual(49, poor.Gems);
            Assert.AreEqual(0, poorEnergy.GetCurrent(now));
        }

        [Test]
        public void GemEnergyRefill_DailyCount_IsSaved()
        {
            var save = new SaveService(new SaveFileRepository(_dir));
            var p = new PlayerProfileService(save, save.LoadOrCreateDefault(null, "L1"));
            int day = ResourceRefillService.DayKey(DateTime.UtcNow);
            p.RecordGemEnergyRefill(day);
            p.RecordGemEnergyRefill(day); // written immediately (RequestImmediateSave)
            var reloaded = new SaveService(new SaveFileRepository(_dir));
            var p2 = new PlayerProfileService(reloaded, reloaded.LoadOrCreateDefault(null, "L1"));
            Assert.AreEqual(2, p2.GetGemEnergyRefillsUsed(day), "survives a restart");
            Assert.AreEqual(0, p2.GetGemEnergyRefillsUsed(day + 1), "another day starts at 0");
        }

        [Test]
        public void EnergyPopup_GemRefill_NeedsTwoTaps()
        {
            WithMainMenu(main =>
            {
                var refill = One<ResourceRefillPresenter>(main);
                PlayerProfileService p = Profile();
                p.AddGems(500);
                int gems = p.Gems;
                var energy = new PlayEnergyService(p, 60, 5, 8f);
                p.SetPlayEnergyState(3, DateTime.UtcNow.Ticks);
                refill.InitializeWithService(new ResourceRefillService(p, energy, refill.Config), new ResourceRefillPresenter.Routes());
                refill.OpenEnergy();
                try
                {
                    EnergyRefillPanelView panel = refill.EnergyPanel;
                    Assert.IsTrue(panel.IsOpen);
                    StringAssert.StartsWith("Energy 3/60", panel.Status);
                    EnergyRefillCardView gem = panel.GemCard;
                    Assert.AreEqual("+30", gem.Amount);
                    Assert.AreEqual("Left today: 3", gem.Info);
                    Assert.AreEqual("50", gem.ButtonLabel);
                    Assert.IsTrue(gem.Interactable);
                    gem.Press();
                    Assert.AreEqual("Confirm", gem.ButtonLabel);
                    Assert.AreEqual(gems, p.Gems, "first tap only asks to confirm");
                    Assert.AreEqual(3, energy.GetCurrent(DateTime.UtcNow));
                    gem.Press();
                    Assert.AreEqual(gems - 50, p.Gems, "second tap buys");
                    Assert.AreEqual(33, energy.GetCurrent(DateTime.UtcNow));
                    Assert.AreEqual("+30 Energy added!", panel.Status);
                    Assert.IsFalse(gem.Interactable, "33/60: the next +30 no longer fits");
                    Assert.AreEqual("Use at 30 or less", gem.Info);

                    // the free-with-ad card is a disabled concept (no Ads SDK, no reward number)
                    Assert.IsTrue(panel.AdCard.gameObject.activeSelf, "Editor = development build");
                    Assert.IsFalse(panel.AdCard.Interactable);
                    Assert.AreEqual("Coming soon", panel.AdCard.Info);
                    Assert.IsFalse(panel.FriendLinkShown, "no friends route given: no dead link");
                }
                finally
                {
                    refill.EnergyPanel.gameObject.SetActive(false);
                }
            });
        }

        [Test]
        public void UnapprovedGates_NeverSpend()
        {
            PlayerProfileService p = Profile();
            p.AddGems(1000);
            p.AddMetaCurrency(100);
            var energy = new PlayEnergyService(p, 60, 5, 8f);
            DateTime now = DateTime.UtcNow;
            p.SetPlayEnergyState(10, now.Ticks);
            var s = new ResourceRefillService(p, energy, Config(false, 50, 0, false, 10, 1000));
            Assert.IsFalse(s.TryRefillEnergyWithGems(now));
            Assert.IsFalse(s.TryExchangeGemsForCoins());
            Assert.AreEqual(1000, p.Gems);
            Assert.AreEqual(100, p.MetaCurrency);
            Assert.AreEqual(10, energy.GetCurrent(now));
            Assert.IsFalse(s.ShowDevAdConcept(false), "release builds never show the ad concept row");
        }

        [Test]
        public void ApprovedGates_UseRealServices()
        {
            PlayerProfileService p = Profile();
            p.AddGems(100);
            var energy = new PlayEnergyService(p, 60, 5, 8f);
            DateTime now = DateTime.UtcNow;
            p.SetPlayEnergyState(10, now.Ticks);
            int coins = p.MetaCurrency;
            var s = new ResourceRefillService(p, energy, Config(true, 50, 0, true, 10, 1000));
            Assert.IsTrue(s.TryRefillEnergyWithGems(now));
            Assert.AreEqual(60, energy.GetCurrent(now), "fills to max");
            Assert.AreEqual(50, p.Gems);
            Assert.IsFalse(s.TryRefillEnergyWithGems(now), "full bar: nothing to buy");
            Assert.AreEqual(50, p.Gems);
            Assert.IsTrue(s.TryExchangeGemsForCoins());
            Assert.AreEqual(40, p.Gems);
            Assert.AreEqual(coins + 1000, p.MetaCurrency);
        }

        [Test]
        public void EnergyStatus_FollowsTheClock()
        {
            PlayerProfileService p = Profile();
            var energy = new PlayEnergyService(p, 60, 5, 8f);
            DateTime now = DateTime.UtcNow;
            p.SetPlayEnergyState(10, now.AddMinutes(-3).Ticks);
            var s = new ResourceRefillService(p, energy, null);
            ResourceRefillService.EnergyStatus st = s.GetEnergy(now);
            Assert.AreEqual(10, st.Current);
            Assert.AreEqual(60, st.Max);
            Assert.AreEqual(480, st.RegenSeconds);
            Assert.That(st.SecondsToNext, Is.InRange(299, 301));
            Assert.AreEqual(st.SecondsToNext + 49 * 480, st.SecondsToFull);
            StringAssert.StartsWith("Next +1 in", ResourceRefillPresenter.StatusLine(st));
            p.SetPlayEnergyState(60, now.Ticks);
            Assert.AreEqual("Energy is full", ResourceRefillPresenter.StatusLine(s.GetEnergy(now)));
        }

        // ------------------------------------------------------------------ MainMenu

        private static void WithMainMenu(Action<Scene> body)
        {
            Scene main = SceneManager.GetSceneByPath(MainMenu);
            bool opened = !main.isLoaded;
            if (opened) main = EditorSceneManager.OpenScene(MainMenu, OpenSceneMode.Additive);
            try
            {
                body(main);
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(main, true);
            }
        }

        private static T One<T>(Scene s) where T : Component =>
            s.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).FirstOrDefault();

        [Test]
        public void MainMenu_RefillPopupsAndPlusButtons_AreWired()
        {
            WithMainMenu(main =>
            {
                var refill = One<ResourceRefillPresenter>(main);
                Assert.IsNotNull(refill, "ResourceRefillPresenter in MainMenu");
                Assert.IsNotNull(refill.CoinPopup);
                Assert.IsNotNull(refill.EnergyPanel, "two-card Energy Refill panel");
                Assert.IsNotNull(refill.EnergyPanel.AdCard);
                Assert.IsNotNull(refill.EnergyPanel.GemCard);
                Assert.IsFalse(refill.CoinPopup.gameObject.activeSelf, "closed by default");
                Assert.IsFalse(refill.EnergyPanel.gameObject.activeSelf);
                Assert.IsNotNull(Field<ResourceRefillConfig>(refill, "_config"));
                foreach (string icon in new[] { "_coinIcon", "_gemIcon", "_energyIcon", "_packIcon", "_campaignIcon", "_missionIcon", "_dailyIcon", "_friendIcon", "_adIcon", "_exchangeIcon", "_clockIcon" })
                    Assert.IsNotNull(Field<Sprite>(refill, icon), icon);
                Assert.AreSame(refill, Field<ResourceRefillPresenter>(One<MainMenuPresenter>(main), "_refillPresenter"));
                var hud = One<MainMenuResourcePresenter>(main);
                Assert.AreSame(refill, Field<ResourceRefillPresenter>(hud, "_refill"));
                foreach (string w in new[] { "_coinWidget", "_energyWidget", "_premiumCurrencyWidget" })
                {
                    var widget = Field<ResourceWidgetView>(hud, w);
                    var add = Field<Button>(widget, "_addButton");
                    Assert.IsNotNull(add, w + " has a + button");
                    var hit = add.transform.Find("HitArea") as RectTransform;
                    Assert.IsNotNull(hit, w + " + has an enlarged hit area");
                    Assert.GreaterOrEqual(hit.rect.width, 88f, "thumb-sized target");
                    Assert.IsTrue(hit.GetComponent<Image>().raycastTarget);
                }
            });
        }

        [Test]
        public void CoinPopup_ListsRealRoutes_AndRowsNavigate()
        {
            WithMainMenu(main =>
            {
                var refill = One<ResourceRefillPresenter>(main);
                int packs = 0, campaign = 0;
                refill.Initialize(null, new ResourceRefillPresenter.Routes
                {
                    OpenResourcePacks = () => packs++,
                    GoToCampaign = () => campaign++,
                    OpenMissions = () => { },
                    OpenDailyRewards = () => { },
                });
                refill.OpenCoins();
                try
                {
                    Assert.IsTrue(refill.CoinPopup.IsOpen);
                    string[] titles = refill.CoinPopup.Rows.Select(r => r.Title).ToArray();
                    CollectionAssert.AreEqual(new[] { "Coin Packs", "Campaign Rewards", "Mission Rewards", "Daily Rewards", "Gems to Coins", "Free Refill (Ads)" }, titles);
                    RefillRowView exchange = refill.CoinPopup.Rows[4];
                    Assert.IsFalse(exchange.Interactable, "exchange gated off");
                    Assert.IsFalse(refill.CoinPopup.Rows[5].Interactable, "ad concept never interactive");
                    refill.OpenCoins(); // second tap while open: no duplicate
                    Assert.AreEqual(6, refill.CoinPopup.Rows.Count);
                    refill.CoinPopup.Rows[0].Press();
                    Assert.AreEqual(1, packs, "View Packs -> Shop Resource Packs");
                    Assert.IsFalse(refill.CoinPopup.IsOpen, "row closes the popup before routing");
                }
                finally
                {
                    refill.CoinPopup.gameObject.SetActive(false);
                }

                refill.Initialize(null, new ResourceRefillPresenter.Routes { GoToCampaign = () => campaign++ });
                refill.OpenCoins();
                try
                {
                    string[] titles = refill.CoinPopup.Rows.Select(r => r.Title).ToArray();
                    CollectionAssert.DoesNotContain(titles, "Mission Rewards", "a missing feature has no dead row");
                    CollectionAssert.DoesNotContain(titles, "Coin Packs");
                }
                finally
                {
                    refill.CoinPopup.gameObject.SetActive(false);
                }
            });
        }

        // ------------------------------------------------------------------ Shop V2

        [Test]
        public void EveryShopPackage_UsesItsV2Hero()
        {
            var heroes = new HashSet<Sprite>();
            foreach (string guid in AssetDatabase.FindAssets("t:ShopItemData", new[] { "Assets/_Game/Data/Shop" }))
            {
                var item = AssetDatabase.LoadAssetAtPath<ShopItemData>(AssetDatabase.GUIDToAssetPath(guid));
                if (item.Layout == ShopCardLayout.SpecialTier) continue; // tier rows show reward tiles, no picture
                Assert.IsNotNull(item.Art, item.name);
                string path = AssetDatabase.GetAssetPath(item.Art);
                // the user's own art (menus 58 / 59) where it exists, else the procedural V2 hero
                if (item.name == "ConstructionQueue") Assert.AreEqual("Assets/_Game/Art/Shop/ConstructionQueue/1.png", path);
                else if (item.Layout == ShopCardLayout.Crystal) StringAssert.StartsWith("Assets/_Game/Art/Shop/Crystals/", path, item.name);
                else if (item.Layout == ShopCardLayout.Resource) StringAssert.StartsWith("Assets/_Game/Art/Shop/ResourcePackage/", path, item.name);
                else if (item.name == "CombatMonthly") Assert.AreEqual("Assets/_Game/Art/Shop/WeeklyMonthly/1.png", path);
                else if (item.Layout == ShopCardLayout.Privilege) StringAssert.StartsWith("Assets/_Game/Art/Shop/WeeklyMonthly/", path, item.name);
                else if (item.Layout == ShopCardLayout.SpecialBundle) Assert.AreEqual("Assets/_Game/Art/Shop/SpecialOffer/1.png", path);
                else if (item.Layout == ShopCardLayout.Campaign) StringAssert.StartsWith("Assets/_Game/Art/Shop/CampaignPackage/1", path, item.name + " alien art");
                else StringAssert.StartsWith(ShopV2 + "Heroes/Hero_" + item.name, path, item.name + " hero");
                Assert.IsNull(item.SecondaryArt, item.name + " no old secondary art");
                if (item.Layout != ShopCardLayout.Campaign) Assert.IsTrue(heroes.Add(item.Art), item.name + " hero is unique"); // 5 alien pictures for 7 campaign packs
            }

            Assert.GreaterOrEqual(heroes.Count, 22, "every non-campaign product has its own picture");
        }

        // ------------------------------------------------------------------ reference pack set (menu 60)

        private static ShopItemData Pack(string asset) => AssetDatabase.LoadAssetAtPath<ShopItemData>("Assets/_Game/Data/Shop/" + asset + ".asset");

        [Test]
        public void ReferencePacks_AreListed_OnTheGamePriceLadder_WithRealRewards()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ShopCatalog>(CatalogPath);
            var items = AssetDatabase.LoadAssetAtPath<AlienDefense.Meta.MetaItemCatalog>("Assets/_Game/Data/Meta/MetaItemCatalog.asset");
            string[] added =
            {
                "CampaignPack05", "CampaignPack06", "CampaignPack07", "EquipmentKeysPack", "ArtifactKeysPack",
                "ObjectRushMonthly", "PatrolMonthly", "AnimalsMonthly", "BaseDevelopmentWeekly",
                "SpecialBaseBundle", "SpecialBaseTier1", "SpecialBaseTier2", "SpecialBaseTier3",
            };
            foreach (string asset in added)
            {
                ShopItemData p = Pack(asset);
                Assert.IsNotNull(p, asset);
                Assert.AreSame(p, catalog.Find(p.ProductId), asset + " is in the catalog");
                Assert.GreaterOrEqual(p.PriceVnd, 5000, asset + " priced from the reference table (cheapest product is 5,000)");
                Assert.AreEqual(0, p.DiscountPercent, asset + " no value % claim");
                Assert.AreEqual(0, p.OriginalPriceVnd, asset + " no crossed-out reference price");
                for (int i = 0; i < p.RewardCount; i++)
                {
                    ShopRewardData r = p.GetReward(i);
                    if (r.Type == ShopRewardType.Item) Assert.IsTrue(items.TryGet(r.ItemId, out _), asset + " rewards a real item: " + r.ItemId);
                }

                for (int i = 0; i < p.DailyRewardCount; i++)
                {
                    ShopRewardData r = p.GetDailyReward(i);
                    Assert.That(r.Type, Is.EqualTo(ShopRewardType.Coins).Or.EqualTo(ShopRewardType.Item).Or.EqualTo(ShopRewardType.Gems));
                    if (r.Type == ShopRewardType.Item) Assert.IsTrue(items.TryGet(r.ItemId, out _), asset + " daily item " + r.ItemId);
                }
            }

            // the bundle really costs less than the three tiers together
            int tiers = Pack("SpecialBaseTier1").PriceVnd + Pack("SpecialBaseTier2").PriceVnd + Pack("SpecialBaseTier3").PriceVnd;
            Assert.Less(Pack("SpecialBaseBundle").PriceVnd, tiers);
            StringAssert.Contains((tiers - Pack("SpecialBaseBundle").PriceVnd).ToString("N0"), Pack("SpecialBaseBundle").Subtitle, "the saving shown is the real difference");
            // every new privilege card gives a daily claim
            foreach (string card in new[] { "ObjectRushMonthly", "PatrolMonthly", "AnimalsMonthly", "BaseDevelopmentWeekly" })
                Assert.Greater(Pack(card).DailyRewardCount, 0, card);
            Assert.AreEqual(7, Pack("BaseDevelopmentWeekly").DurationDays);
            // campaigns 6 / 7 stay locked until those levels exist
            Assert.AreEqual("level_06", Pack("CampaignPack06").UnlockLevelId);
            Assert.AreEqual("level_07", Pack("CampaignPack07").UnlockLevelId);
        }

        [Test]
        public void SpecialOffers_ValueIsCalculated_TowerCardFollowsThePick_GiftOncePerLocalDay()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ShopCatalog>(CatalogPath);
            Assert.IsNotNull(catalog.ValueTable, "value badges come from the value table");
            PlayerProfileService p = Profile();
            var shop = new ShopService(catalog, p, new MockShopPurchaseService(), null);

            // % Value = gem-equivalent / Gems the same money buys at the best Crystals rate (<= price), floored to 10
            foreach (string asset in new[] { "SpecialBaseTier1", "SpecialBaseTier2", "SpecialBaseTier3", "SpecialBaseBundle" })
            {
                ShopItemData item = Pack(asset);
                Assert.IsTrue(item.TowerChoice, asset + " follows the tower pick");
                double gems = 0d;
                for (int i = 0; i < item.RewardCount; i++) gems += catalog.ValueTable.GetGemValue(item.GetReward(i));
                double baseline = shop.BestCrystalGemsPerVnd(item.PriceVnd) * item.PriceVnd;
                int expected = (int)Math.Floor(gems / baseline * 10d) * 10;
                Assert.AreEqual(expected > 100 ? expected : 0, shop.GetValuePercent(item), asset);
                Assert.Greater(shop.GetValuePercent(item), 100, asset + " is worth more than its Crystals");
            }

            Assert.AreEqual(0, shop.GetValuePercent(Pack("Crystal1000")), "a Crystals pack is the baseline itself (100 %): no badge");
            Assert.AreEqual(1, Pack("SpecialBaseTier1").GetReward(1).Amount);
            Assert.AreEqual("tower_wrench", Pack("SpecialBaseTier3").GetReward(1).ItemId);
            Assert.AreEqual(3, Pack("SpecialBaseTier3").GetReward(1).Amount, "Tier III adds 3 Tower Wrenches");

            // tower pick: shown and paid as the picked card, the Base card again when reset
            ShopItemData tier = Pack("SpecialBaseTier1");
            Assert.AreEqual("card_ufo", shop.ResolveReward(tier, tier.GetReward(0)).ItemId);
            shop.SetSpecialOfferCard("card_turret");
            Assert.AreEqual("card_turret", shop.ResolveReward(tier, tier.GetReward(0)).ItemId);
            Assert.AreEqual("card_ufo", shop.ResolveReward(Pack("CampaignPack01"), new ShopRewardData { Type = ShopRewardType.Item, ItemId = "card_ufo", Amount = 1 }).ItemId,
                "only tower-choice offers swap the card");
            int turret = p.GetItemAmount("card_turret"), ufo = p.GetItemAmount("card_ufo");
            Assert.IsTrue(shop.Grant(tier, "test-txn-special-t1", DateTime.UtcNow, null));
            Assert.AreEqual(turret + 30, p.GetItemAmount("card_turret"), "paid as the picked tower's cards");
            Assert.AreEqual(ufo, p.GetItemAmount("card_ufo"));
            shop.SetSpecialOfferCard(null);
            Assert.AreEqual("card_ufo", shop.SpecialOfferCardId);

            // gift box: 20 Gems once per local day
            DateTime today = new DateTime(2026, 11, 30, 10, 0, 0, DateTimeKind.Local);
            int before = p.Gems;
            var granted = new List<ShopGrantedReward>();
            Assert.IsTrue(shop.CanClaimSpecialGift(today));
            Assert.IsTrue(shop.HasBadge(ShopCategory.SpecialOffers, DateTime.UtcNow), "fresh profile: the gift waits (tab badge)");
            Assert.IsTrue(shop.TryClaimSpecialGift(today, granted));
            Assert.AreEqual(before + 20, p.Gems);
            Assert.IsFalse(shop.TryClaimSpecialGift(today.AddHours(13), granted), "once per local day");
            Assert.AreEqual(TimeSpan.FromHours(14), shop.GetSpecialGiftTimeLeft(today), "refills at local midnight");
            Assert.IsTrue(shop.TryClaimSpecialGift(today.AddDays(1), granted), "next day again");
            Assert.AreEqual(before + 40, p.Gems);
        }

        [Test]
        public void PremiumPanel_IsCentredAndFitted_WithGiftBoxArt()
        {
            WithMainMenu(main =>
            {
                ShopScreenView view = main.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<ShopScreenView>(true))
                    .OrderByDescending(v => v.CategoryButtons != null ? v.CategoryButtons.Length : 0).First();
                Transform panel = view.VipView.transform;
                var fit = panel.GetComponent<ShopFitToViewport>();
                Assert.IsNotNull(fit, "menu 64: the panel fits the content area");
                var body = panel.Find("Body") as RectTransform;
                Assert.IsNotNull(body, "designed layout lives under Body");
                Assert.AreSame(body, Field<RectTransform>(fit, "_body"));
                Assert.AreSame(view.ContentScroll.viewport, Field<RectTransform>(fit, "_viewport"));
                Assert.AreEqual(new Vector2(0.5f, 0.5f), body.anchorMin, "body centred in the panel");
                foreach (string n in new[] { "Frame", "TitleBanner", "Subtitle", "GiftButton", "AdFree", "BossPath", "DailyReward", "PurchaseNow", "Plan1", "Plan2" })
                    Assert.AreSame(body, body.Find(n)?.parent, n + " under Body");
                Assert.IsNotNull(body.Find("AvatarBadge/ActiveLook/Avatar"), "Premium Active: crown avatar in its badge");
                Image sleeping = body.Find("AvatarBadge/DeactivatedArt").GetComponent<Image>();
                Assert.AreEqual("Assets/_Game/Art/Shop/Prenium/3.png", AssetDatabase.GetAssetPath(sleeping.sprite), "Deactivated = user art");
                Assert.AreSame(sleeping.gameObject, Field<GameObject>(view.VipView, "_sleepMark"));
                Assert.AreEqual("Assets/_Game/Art/Shop/Prenium/1.png", AssetDatabase.GetAssetPath(body.Find("AdFree/Icon").GetComponent<Image>().sprite));
                Assert.AreEqual("Assets/_Game/Art/Shop/Prenium/2.png", AssetDatabase.GetAssetPath(body.Find("BossPath/Icon").GetComponent<Image>().sprite));
                StringAssert.EndsWith("Kit_Button_Green.png", AssetDatabase.GetAssetPath(body.Find("Plan1/BuyButton").GetComponent<Image>().sprite), "3D green buy button");
                Assert.IsNotNull(body.Find("Plan1/BuyButton/TimeRow/Clock"), "Time: (clock) 10d 0h");
                Image gift = body.Find("GiftButton").GetComponent<Image>();
                Assert.AreEqual("Assets/_Game/Art/Shop/SpecialOffer/2.png", AssetDatabase.GetAssetPath(gift.sprite), "gift box = user art");
                Assert.AreSame(gift.GetComponent<Button>(), Field<Button>(view.VipView, "_giftButton"), "the gift still claims the daily Gems");
            });
        }

        [Test]
        public void CampaignAndConstructionPacks_FollowTheReference_WithRealItems()
        {
            var items = AssetDatabase.LoadAssetAtPath<AlienDefense.Meta.MetaItemCatalog>("Assets/_Game/Data/Meta/MetaItemCatalog.asset");
            foreach (string id in new[] { "tower_wrench", "blue_mushroom", "speedup_5m", "speedup_1m", "key_equipment", "key_artifact_epic" })
            {
                Assert.IsTrue(items.TryGet(id, out var def), id + " exists");
                Assert.IsNotNull(def.Icon, id + " has an icon");
            }

            int[] prices = { 11000, 16000, 27000, 55000, 55000, 55000, 55000 }; // reference 12K / 17K / 29K / 58K, slightly lower
            string[] third = { "key_equipment", "key_artifact_epic", "key_artifact_epic", "tower_wrench", "key_artifact_epic", "key_artifact_epic", "key_equipment" };
            for (int i = 0; i < 7; i++)
            {
                ShopItemData p = Pack("CampaignPack0" + (i + 1));
                Assert.AreEqual(prices[i], p.PriceVnd, p.name + " price from ShopPriceTable (menu 63)");
                Assert.AreEqual(third[i], p.GetReward(2).ItemId, p.name + " rewards as pictured");
                for (int r = 0; r < p.RewardCount; r++) Assert.IsNotNull(p.GetReward(r).Icon, p.name + " tile icon from CampaignPackage");
            }

            ShopItemData cq = Pack("ConstructionQueue");
            Assert.AreEqual(16000, cq.PriceVnd, "reference 17,000, slightly lower");
            var ids = new HashSet<string>();
            for (int r = 0; r < cq.RewardCount; r++) ids.Add(cq.GetReward(r).ItemId);
            foreach (string id in new[] { "speedup_5m", "speedup_1m", "wood", "blue_mushroom", "microcircuit", "rare_atom", "key_equipment" })
                Assert.IsTrue(ids.Contains(id), "construction pack gives " + id);
        }

        [Test]
        public void PrivilegeDailyReward_OncePerDay_OnlyWhileActive()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ShopCatalog>(CatalogPath);
            PlayerProfileService p = Profile();
            var shop = new ShopService(catalog, p, new MockShopPurchaseService(), null);
            ShopItemData card = Pack("PatrolMonthly");
            DateTime now = DateTime.UtcNow;
            var granted = new List<ShopGrantedReward>();
            Assert.IsFalse(shop.TryClaimPrivilegeDaily(card, now, granted), "not active: nothing to claim");

            Assert.IsTrue(shop.Grant(card, "test-txn-patrol", now, null), "purchase activates the card");
            Assert.IsTrue(shop.IsPrivilegeActive(card.ProductId, now));
            int coins = p.MetaCurrency;
            int volt = p.GetItemAmount("volt_drip");
            Assert.IsTrue(shop.HasBadge(ShopCategory.WeeklyMonthlyCards, now), "badge: a daily reward waits");
            Assert.IsTrue(shop.TryClaimPrivilegeDaily(card, now, granted));
            Assert.AreEqual(coins + 10000, p.MetaCurrency);
            Assert.AreEqual(volt + 500, p.GetItemAmount("volt_drip"));
            Assert.IsFalse(shop.TryClaimPrivilegeDaily(card, now, granted), "once per day");
            Assert.IsFalse(shop.HasBadge(ShopCategory.WeeklyMonthlyCards, now));
            Assert.IsTrue(shop.TryClaimPrivilegeDaily(card, now.AddDays(1), granted), "next day again");
            Assert.IsFalse(shop.TryClaimPrivilegeDaily(card, now.AddDays(31), granted), "expired after 30 days");
        }

        [Test]
        public void ConstructionQueueCard_ShowsUserArtFullBleed_WithoutValueClaim()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/UI/Shop/ShopLargePackCard.prefab");
            Assert.IsNotNull(prefab);
            Transform backdrop = prefab.transform.Find("Backdrop");
            Assert.IsNotNull(backdrop, "full-bleed art window");
            Assert.IsNotNull(backdrop.GetComponent<Mask>(), "art rounded to the card");
            Image art = backdrop.Find("BackdropArt").GetComponent<Image>();
            Assert.AreSame(art, Field<Image>(prefab.GetComponent<ShopPackCardView>(), "_art"), "the card binds the pack art into the backdrop");
            Assert.IsFalse(prefab.transform.Find("ArtFrame").gameObject.activeSelf, "old framed box retired");
            Assert.IsFalse(art.raycastTarget);
            Assert.Greater(prefab.transform.Find("ValueStrip").GetSiblingIndex(), backdrop.GetSiblingIndex(), "value strip drawn over the art");
            Assert.Greater(prefab.transform.Find("BuyButton").GetSiblingIndex(), backdrop.GetSiblingIndex(), "buy button above the art");

            var item = AssetDatabase.LoadAssetAtPath<ShopItemData>("Assets/_Game/Data/Shop/ConstructionQueue.asset");
            Assert.AreEqual("Assets/_Game/Art/Shop/ConstructionQueue/1.png", AssetDatabase.GetAssetPath(item.Art));
            var catalog = AssetDatabase.LoadAssetAtPath<ShopCatalog>(CatalogPath);
            Assert.IsFalse(catalog.ShowValueClaims, "no unapproved 3500% ribbon");
            var imp = (TextureImporter)AssetImporter.GetAtPath("Assets/_Game/Art/Shop/ConstructionQueue/1.png");
            Assert.LessOrEqual(imp.GetPlatformTextureSettings("Android").maxTextureSize, 1024, "mobile memory");
        }

        [Test]
        public void ShopCatalog_HidesUnapprovedClaims_AndUsesV2ResourceIcons()
        {
            var c = AssetDatabase.LoadAssetAtPath<ShopCatalog>(CatalogPath);
            Assert.IsFalse(c.ShowValueClaims, "no 940% / crossed-out prices until approved");
            Assert.IsFalse(c.ShowOfferCountdown, "no urgency countdown until approved");
            Assert.AreEqual("Assets/_Game/Art/Sprite/MainMenu/Avatar/diamondicon.png", AssetDatabase.GetAssetPath(c.GemIcon), "Gems keep the TopHUD currency icon");
            Assert.AreEqual("Assets/_Game/Art/Sprite/MainMenu/Avatar/coinicon.png", AssetDatabase.GetAssetPath(c.CoinIcon), "Coins keep the TopHUD currency icon");
            var icons = new SerializedObject(c).FindProperty("_itemIcons");
            for (int i = 0; i < icons.arraySize; i++)
            {
                SerializedProperty e = icons.GetArrayElementAtIndex(i);
                string id = e.FindPropertyRelative("ItemId").stringValue;
                string path = AssetDatabase.GetAssetPath(e.FindPropertyRelative("Icon").objectReferenceValue);
                if (id.StartsWith("card_")) Assert.IsFalse(path.StartsWith(ShopV2), id + " keeps its tower identity art");
                // user-supplied pack art (Art/Shop/...) wins over the generated V2 icon set
                else Assert.IsTrue(path.StartsWith(ShopV2 + "Icons/") || path.StartsWith("Assets/_Game/Art/Shop/"), id + " -> " + path);
            }
        }

        [Test]
        public void ResourceCard_ShowsNoValueRibbonCrossedPriceOrTimer()
        {
            WithMainMenu(main =>
            {
                ShopScreenView view = main.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<ShopScreenView>(true))
                    .OrderByDescending(v => v.CategoryButtons != null ? v.CategoryButtons.Length : 0).First();
                var catalog = AssetDatabase.LoadAssetAtPath<ShopCatalog>(CatalogPath);
                var item = AssetDatabase.LoadAssetAtPath<ShopItemData>("Assets/_Game/Data/Shop/CityLifelinePack.asset");
                Assert.Greater(item.DiscountPercent, 0, "fixture: the data still carries a value %, only display hides it");
                var shop = new ShopService(catalog, Profile(), new MockShopPurchaseService(), null);
                ShopPackCardView card = UnityEngine.Object.Instantiate(view.ResourceCardPrefab);
                _created.Add(card.gameObject);
                card.Bind(item, shop, _ => { });
                card.Tick(DateTime.UtcNow);
                var ribbon = Field<GameObject>(card, "_ribbon");
                if (ribbon != null) Assert.IsFalse(ribbon.activeSelf, "no value ribbon");
                var original = Field<TMPro.TMP_Text>(card, "_originalPrice");
                if (original != null) Assert.IsTrue(string.IsNullOrEmpty(original.text) || !original.gameObject.activeSelf, "no crossed-out price");
                var timer = Field<GameObject>(card, "_timerRoot");
                if (timer != null) Assert.IsFalse(timer.activeSelf, "no countdown");
                Assert.AreEqual(item.Art, Field<Image>(card, "_art").sprite, "V2 hero on the card");
            });
        }

        [Test]
        public void ShopCategoryBar_UsesUserIconsAndThreeStates()
        {
            // enum order: ConstructionQueue, CampaignPacks, Vip, WeeklyMonthly, ResourcePacks, Crystals, SpecialOffers
            string[] expectedIcons = { "2", "6", "1", "3", "5", "8", "4" };
            string[] expectedLabels = { "Construction\nQueue", "Campaign\nPacks", "Premium", "Weekly/Monthly\nCards", "Resources\nPacks", "Crystals", "Special\nOffers" };
            WithMainMenu(main =>
            {
                ShopScreenView view = main.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<ShopScreenView>(true))
                    .OrderByDescending(v => v.CategoryButtons != null ? v.CategoryButtons.Length : 0).First();
                Assert.AreEqual(System.Enum.GetValues(typeof(ShopCategory)).Length, view.CategoryButtons.Length, "one tab per category");
                Assert.AreEqual(view.CategoryButtons.Length, view.CategoryRoots.Length, "one content root per category");
                Assert.AreEqual(1, view.CategoryButtons[(int)ShopCategory.SpecialOffers].transform.GetSiblingIndex(), "Special Offers is the second tab");
                Transform offers = view.CategoryRoots[(int)ShopCategory.SpecialOffers];
                Transform header = offers.Find("SpecialOfferHeader");
                Assert.IsNotNull(header, "special offers banner header (menu 62)");
                Assert.IsNotNull(header.GetComponent<ShopSpecialOfferHeaderView>());
                foreach (string b in new[] { "InfoButton", "GiftButton", "ChangeButton" })
                    Assert.IsNotNull(header.Find(b)?.GetComponent<Button>(), b);
                Assert.IsNotNull(offers.Find("OfferPanelFooter"), "panel footer (kept below the tier cards at runtime)");
                for (int i = 0; i < view.CategoryButtons.Length; i++)
                {
                    ShopCategoryButtonView b = view.CategoryButtons[i];
                    Assert.AreEqual(ShopV2 + "Nav/NavTab_Normal.png", AssetDatabase.GetAssetPath(Field<Sprite>(b, "_normalSprite")));
                    Assert.AreEqual(ShopV2 + "Nav/NavTab_Selected.png", AssetDatabase.GetAssetPath(Field<Sprite>(b, "_selectedSprite")));
                    Assert.AreEqual(ShopV2 + "Nav/NavTab_Pressed.png", AssetDatabase.GetAssetPath(Field<Sprite>(b, "_pressedSprite")));
                    Sprite icon = b.transform.Find("IconRoot/Icon").GetComponent<Image>().sprite;
                    Assert.AreEqual("Assets/_Game/Art/Shop/NavigationBar/Icon/" + expectedIcons[i] + ".png", AssetDatabase.GetAssetPath(icon), b.name);
                    Assert.AreEqual(expectedLabels[i], b.transform.Find("Label").GetComponent<TMPro.TMP_Text>().text, b.name);
                }

                Image arrow = view.BackButton.transform.Find("Arrow").GetComponent<Image>();
                Assert.AreEqual("Assets/_Game/Art/Shop/NavigationBar/Icon/7.png", AssetDatabase.GetAssetPath(arrow.sprite), "Back = white arrow");
                Assert.AreEqual(ShopV2 + "Nav/NavTab_Normal.png", AssetDatabase.GetAssetPath(view.BackButton.GetComponent<Image>().sprite), "Back looks like a tab");

                var imp = (TextureImporter)AssetImporter.GetAtPath("Assets/_Game/Art/Shop/NavigationBar/Icon/1.png");
                Assert.IsFalse(imp.mipmapEnabled);
                Assert.LessOrEqual(imp.GetPlatformTextureSettings("Android").maxTextureSize, 256, "mobile memory: icons shown at ~150 px");
            });
        }
    }
}
