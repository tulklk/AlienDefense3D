using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using AlienDefense.Economy;
using AlienDefense.Online.Authentication;
using AlienDefense.Online.Social;
using AlienDefense.Save;
using AlienDefense.UI.Social;
using NUnit.Framework;
using UnityEngine;

namespace AlienDefense.Tests.EditMode
{
    /// <summary>Social Phase 3 client: Friend Energy Gifts (claim -> energy once by transaction id -> acknowledge, recovery, account
    /// isolation), gift energy on the play-energy bar, the cosmetics catalog / service, rankings mapping, wire errors and row
    /// models. (Server rules: Backend/UGS/CloudCode/tests/galactic_social.test.js, which also compares the catalogs.)</summary>
    public class SocialRewardsTests
    {
        private static readonly DateTime T0 = new DateTime(2027, 1, 13, 12, 0, 0, DateTimeKind.Utc);

        private sealed class Auth : IPlayerAuthenticationService
        {
            public PlayerAuthState State => PlayerAuthState.AuthenticatedAnonymous;
            public string PlayerId { get; set; } = "player-aaaa";
            public bool IsAuthorized { get; set; } = true;
            public string EnvironmentName => "development";
            public bool HasCachedSession => true;
            public bool IsAnonymous => true;
            public bool IsBusy => false;
            public AuthError LastError => default;
            public float SecondsUntilAutoRetry => -1f;
            public event Action<PlayerAuthState> StateChanged { add { } remove { } }
            public event Action<string> PlayerIdChanged;
            public void Switch(string id) { PlayerId = id; PlayerIdChanged?.Invoke(id); }
            public Task InitializeAsync() => Task.CompletedTask;
            public Task<bool> SignInAnonymouslyAsync() => Task.FromResult(true);
            public Task<bool> RetryAsync() => Task.FromResult(true);
            public bool IsProviderAvailable(string providerKey) => false;
            public bool IsLinkedTo(string providerKey) => false;
            public Task<AccountLinkResult> LinkProviderAsync(string providerKey) => Task.FromResult(AccountLinkResult.ProviderUnavailable);
        }

        private sealed class Backend : ISocialBackend
        {
            public readonly List<(string action, string json)> Calls = new List<(string, string)>();
            public Func<string, string, SocialAnswer> Handler;
            public TaskCompletionSource<SocialAnswer> HeldClaim; // keeps gift_claim "in flight" (concurrency tests)
            public int Count(string action) => Calls.FindAll(c => c.action == action).Count;

            public Task<SocialAnswer> CallAsync(string action, string payloadJson)
            {
                Calls.Add((action, payloadJson));
                if (action == "gift_claim" && HeldClaim != null) return HeldClaim.Task;
                return Task.FromResult(Handler(action, payloadJson));
            }
        }

        private sealed class Sink : IGiftEnergySink
        {
            public readonly HashSet<string> Ledger = new HashSet<string>();
            public string Owner = "player-aaaa";
            public int Energy;
            public int Room = 40;
            public int FreeCapacity(string playerId) => playerId == Owner ? Room : -1;

            public GiftEnergyApply ApplyOnce(string playerId, string tx, int amount)
            {
                if (playerId != Owner) return GiftEnergyApply.NotOwner;
                if (!Ledger.Add(tx)) return GiftEnergyApply.AlreadyApplied;
                Energy += amount;
                return GiftEnergyApply.Applied;
            }
        }

        private Auth _auth;
        private Backend _backend;
        private SocialSessionCoordinator _sessions;
        private SocialGateway _gateway;
        private string _directory;

        [SetUp]
        public void SetUp()
        {
            _auth = new Auth();
            _backend = new Backend();
            _sessions = new SocialSessionCoordinator(_auth);
            _gateway = new SocialGateway(_backend, _sessions, true, () => true, () => T0, (ms, ct) => Task.CompletedTask, new System.Random(1));
            _directory = Path.Combine(Application.temporaryCachePath, "SocialRewardsTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
        }

        private static SocialAnswer Ok(string data, string reason = "") => new SocialAnswer { status = "ok", reason = reason, dataJson = data };
        private static SocialAnswer No(string reason, string data = "{}") => new SocialAnswer { status = "rejected", reason = reason, dataJson = data };
        private static T Run<T>(Task<T> t) { Assert.IsTrue(t.IsCompleted, "must not wait"); return t.GetAwaiter().GetResult(); }

        private const string State = "{\"day\":\"2027-01-13\",\"serverTime\":\"2027-01-13T12:00:05.000Z\",\"resetsAt\":\"2027-01-14T00:00:00.000Z\"," +
            "\"config\":{\"amount\":2,\"maxSend\":10,\"maxClaim\":10,\"maxEnergy\":20,\"expiresHours\":72,\"version\":1},\"sent\":1,\"claimed\":0,\"energyToday\":0," +
            "\"sentTo\":[\"friend-0001\"],\"eligible\":[\"friend-0002\"],\"claimable\":2,\"inbox\":[" +
            "{\"id\":\"g20270113aaaaaaaaaaaaaaaa\",\"from\":\"friend-0001\",\"name\":\"Nova\",\"avatarId\":3,\"frame\":\"f_gold\",\"amount\":2,\"status\":\"pending\",\"createdAt\":\"2027-01-13T10:00:00.000Z\",\"expiresAt\":\"2027-01-16T10:00:00.000Z\",\"claimedAt\":\"\"}," +
            "{\"id\":\"g20270113bbbbbbbbbbbbbbbb\",\"from\":\"\",\"name\":\"Vega\",\"avatarId\":1,\"frame\":\"\",\"amount\":2,\"status\":\"pending\",\"createdAt\":\"2027-01-13T11:00:00.000Z\",\"expiresAt\":\"2027-01-16T11:00:00.000Z\",\"claimedAt\":\"\"}]," +
            "\"pending\":PENDING,\"totalSent\":7,\"totalClaimed\":3}";

        private static string StateWith(string pending) => State.Replace("PENDING", pending);

        // ------------------------------------------------------------------ gifts

        [Test]
        public void Gifts_Overview_IsMappedFromTheServer()
        {
            _backend.Handler = (a, j) => Ok(StateWith("[]"));
            var gifts = new GiftService(_gateway, _sessions, new Sink());
            Assert.IsNull(gifts.Claimable, "unknown before the first answer: no badge");
            Assert.IsTrue(Run(gifts.RefreshAsync(true)).Succeeded);
            GiftOverview o = gifts.Overview;
            Assert.AreEqual(2, o.Claimable);
            Assert.AreEqual(2, o.Inbox.Count);
            Assert.AreEqual("Nova", o.Inbox[0].SenderName);
            Assert.AreEqual("friend-0001", o.Inbox[0].SenderMemberId);
            Assert.IsNull(o.Inbox[1].SenderMemberId, "no relationship: no member id");
            Assert.AreEqual(9, o.SendsLeft);
            Assert.AreEqual(new DateTime(2027, 1, 14, 0, 0, 0, DateTimeKind.Utc), o.ResetsUtc);
            Assert.AreEqual(TimeSpan.FromSeconds(5), o.ServerOffset);
            Assert.IsTrue(gifts.HasSentTo("friend-0001"));
            Assert.IsTrue(gifts.IsEligible("friend-0002"));
            Assert.AreEqual(7, gifts.TotalSent);
        }

        [Test]
        public void Gifts_Claim_AddsEnergyOnce_AndAcknowledges()
        {
            var sink = new Sink { Room = 9 };
            _backend.Handler = (a, j) => a == "gift_claim"
                ? Ok("{\"tx\":\"gift_0123456789abcdef01234567\",\"amount\":4,\"claimed\":[\"x\",\"y\"],\"state\":" + StateWith("[]") + "}", "claimed")
                : Ok(a == "gift_ack" ? "{\"acknowledged\":1}" : StateWith("[]"));
            var gifts = new GiftService(_gateway, _sessions, sink);
            GiftClaimResult r = Run(gifts.ClaimAsync(null));
            Assert.IsTrue(r.Succeeded);
            Assert.AreEqual(4, r.Energy);
            Assert.AreEqual(4, sink.Energy);
            StringAssert.Contains("\"capacity\":9", _backend.Calls.Find(c => c.action == "gift_claim").json, "the device only tells its room");
            StringAssert.DoesNotContain("amount", _backend.Calls.Find(c => c.action == "gift_claim").json, "no client amounts");
            Assert.AreEqual(1, _backend.Count("gift_ack"));
            // the same transaction replayed (recovery list) never pays twice
            _backend.Handler = (a, j) => a == "gift_ack" ? Ok("{\"acknowledged\":1}") : Ok(StateWith("[{\"tx\":\"gift_0123456789abcdef01234567\",\"amount\":4,\"gifts\":[]}]"));
            Run(gifts.RefreshAsync(true));
            Assert.AreEqual(4, sink.Energy);
            Assert.AreEqual(2, _backend.Count("gift_ack"), "an already applied claim is still acknowledged");
        }

        [Test]
        public void Gifts_Recovery_AppliesUnconfirmedClaims_ButNeverIntoAnotherAccountsSave()
        {
            var sink = new Sink { Owner = "someone-else" };
            _backend.Handler = (a, j) => a == "gift_ack" ? Ok("{\"acknowledged\":1}") : Ok(StateWith("[{\"tx\":\"gift_aaaaaaaaaaaaaaaaaaaaaaaa\",\"amount\":2,\"gifts\":[]}]"));
            var gifts = new GiftService(_gateway, _sessions, sink);
            Run(gifts.RefreshAsync(true));
            Assert.AreEqual(0, sink.Energy, "the loaded save is not this player's");
            Assert.AreEqual(0, _backend.Count("gift_ack"), "stays pending on the server");
            sink.Owner = "player-aaaa";
            Run(gifts.RefreshAsync(true));
            Assert.AreEqual(2, sink.Energy);
            Assert.AreEqual(1, _backend.Count("gift_ack"));
        }

        [Test]
        public void Gifts_FullBar_IsRefusedWithoutAServerCall_AndErrorsMap()
        {
            var sink = new Sink { Room = 0 };
            _backend.Handler = (a, j) => Ok(StateWith("[]"));
            var gifts = new GiftService(_gateway, _sessions, sink);
            GiftClaimResult r = Run(gifts.ClaimAsync(null));
            Assert.AreEqual(SocialErrorCode.EnergyFull, r.Error);
            Assert.AreEqual(0, _backend.Count("gift_claim"));
            sink.Room = 10;
            _backend.Handler = (a, j) => a == "gift_claim" ? No("daily_claim_limit") : Ok(StateWith("[]"));
            Assert.AreEqual(SocialErrorCode.GiftLimitReached, Run(gifts.ClaimAsync(new[] { "g20270113aaaaaaaaaaaaaaaa" })).Error);
            _backend.Handler = (a, j) => a == "gift_send" ? No("already_sent") : Ok(StateWith("[]"));
            Assert.AreEqual(SocialErrorCode.GiftAlreadySent, Run(gifts.SendAsync(new[] { "friend-0001" })).Error);
            Assert.AreEqual(SocialErrorCode.RequestNotFound, Run(gifts.SendAsync(new string[0])).Error, "nobody to send to: no call");
        }

        [Test]
        public void Gifts_AccountChange_ForgetsEverything_AndNewArrivalsRaiseOnce()
        {
            int arrived = 0;
            _backend.Handler = (a, j) => Ok(StateWith("[]"));
            var gifts = new GiftService(_gateway, _sessions, new Sink());
            gifts.GiftsArrived += n => arrived += n;
            Run(gifts.RefreshAsync(true));
            Assert.AreEqual(0, arrived, "the first load is a baseline");
            _backend.Handler = (a, j) => Ok(StateWith("[]").Replace("\"claimable\":2", "\"claimable\":3"));
            Run(gifts.RefreshAsync(true));
            Assert.AreEqual(1, arrived);
            _auth.Switch("player-bbbb");
            Assert.IsNull(gifts.Overview);
            Assert.IsNull(gifts.Claimable);
        }

        // ------------------------------------------------------------------ energy bar

        [Test]
        public void PlayEnergy_GiftEnergy_RespectsMax_AndKeepsRegenProgress()
        {
            PlayerProfileService profile = Profile("player-aaaa");
            var energy = new PlayEnergyService(profile, 60, 5, 8f);
            Assert.AreEqual(0, energy.GetGiftCapacity(T0), "a new save starts full");
            for (int i = 0; i < 6; i++) energy.TrySpendForLevel(T0); // 30
            Assert.AreEqual(30, energy.GetGiftCapacity(T0.AddMinutes(1)));
            Assert.AreEqual(29, energy.GetGiftCapacity(T0.AddMinutes(7.5)), "a point due within a minute counts as taken");
            Assert.AreEqual(4, energy.AddGiftEnergy(4, T0.AddMinutes(1)));
            Assert.AreEqual(34, energy.GetCurrent(T0.AddMinutes(1)));
            Assert.AreEqual(35, energy.GetCurrent(T0.AddMinutes(8)), "the regen countdown was not reset");
            Assert.AreEqual(25, energy.AddGiftEnergy(100, T0.AddMinutes(8)), "never above Max");
            Assert.AreEqual(60, energy.GetCurrent(T0.AddMinutes(8)));
        }

        [Test]
        public void ProfileGiftSink_AppliesOncePerTransaction_AndOnlyToItsOwner()
        {
            PlayerProfileService profile = Profile("player-aaaa");
            var energy = new PlayEnergyService(profile, 60, 5, 8f);
            for (int i = 0; i < 4; i++) energy.TrySpendForLevel(T0);
            var sink = new ProfileGiftEnergySink(profile, energy, utcNow: () => T0);
            Assert.AreEqual(-1, sink.FreeCapacity("player-zzzz"));
            Assert.AreEqual(GiftEnergyApply.NotOwner, sink.ApplyOnce("player-zzzz", "gift_tx1", 2));
            Assert.AreEqual(GiftEnergyApply.Applied, sink.ApplyOnce("player-aaaa", "gift_tx1", 2));
            Assert.AreEqual(GiftEnergyApply.AlreadyApplied, sink.ApplyOnce("player-aaaa", "gift_tx1", 2));
            Assert.AreEqual(42, energy.GetCurrent(T0));
            var switching = new ProfileGiftEnergySink(profile, energy, () => true, () => T0);
            Assert.AreEqual(GiftEnergyApply.NotOwner, switching.ApplyOnce("player-aaaa", "gift_tx2", 2), "nothing while the account changes");
        }

        private sealed class ServerEnergy : IEnergyAuthority
        {
            public bool IsEnergyAuthoritative => true;
            public int Refused;
            public int GetEnergy(DateTime nowUtc) => 12;
            public TimeSpan GetEnergyTimeToNext(DateTime nowUtc) => TimeSpan.FromMinutes(3);
            public void ReportRefusedLocalEnergyChange(string kind, int amount) => Refused++;
        }

        private const string ClaimAnswer = "{\"tx\":\"gift_0123456789abcdef01234567\",\"amount\":4,\"claimed\":[\"x\",\"y\"],\"state\":STATE}";

        [Test]
        public void Gifts_ConcurrentClaims_SendOneRequest_AndAddEnergyOnce()
        {
            var sink = new Sink { Room = 9 };
            _backend.Handler = (a, j) => Ok(a == "gift_ack" ? "{\"acknowledged\":1}" : StateWith("[]"));
            _backend.HeldClaim = new TaskCompletionSource<SocialAnswer>();
            var gifts = new GiftService(_gateway, _sessions, sink);
            Task<GiftClaimResult> first = gifts.ClaimAsync(null);
            Assert.IsFalse(first.IsCompleted, "the first claim is waiting for the server");
            Assert.IsTrue(gifts.IsBusy);
            GiftClaimResult second = Run(gifts.ClaimAsync(null));       // CLAIM tapped again / CLAIM ALL at the same time
            Assert.AreEqual(SocialErrorCode.Busy, second.Error);
            Assert.AreEqual(1, _backend.Count("gift_claim"), "one request only");
            _backend.HeldClaim.SetResult(Ok(ClaimAnswer.Replace("STATE", StateWith("[]")), "claimed"));
            Assert.IsTrue(first.Wait(2000));
            Assert.AreEqual(4, first.Result.Energy);
            Assert.AreEqual(4, sink.Energy, "added exactly once");
            Assert.AreEqual(1, _backend.Count("gift_ack"));
            Assert.IsFalse(gifts.IsBusy);
        }

        [Test]
        public void Gifts_FullBar60_RealSink_KeepsTheGifts_WithoutAServerCall()
        {
            PlayerProfileService profile = Profile("player-aaaa");
            var energy = new PlayEnergyService(profile, 60, 5, 8f);              // a new save starts full: 60/60
            var sink = new ProfileGiftEnergySink(profile, energy, utcNow: () => T0);
            _backend.Handler = (a, j) => Ok(StateWith("[]"));
            var gifts = new GiftService(_gateway, _sessions, sink);
            Run(gifts.RefreshAsync(true));
            Assert.AreEqual(SocialErrorCode.EnergyFull, Run(gifts.ClaimAsync(null)).Error);
            Assert.AreEqual(0, _backend.Count("gift_claim"), "nothing is claimed on the server, so nothing can be lost");
            Assert.AreEqual(2, gifts.Claimable, "the gifts stay in the inbox");
            Assert.AreEqual(60, energy.GetCurrent(T0));
        }

        [Test]
        public void Gifts_ServerManagedEnergy_KeepsTheGifts_WithItsOwnReason_AndRecoveryWaits()
        {
            PlayerProfileService profile = Profile("player-aaaa");
            var energy = new PlayEnergyService(profile, 60, 5, 8f);
            var server = new ServerEnergy();
            energy.SetAuthority(server);
            var sink = new ProfileGiftEnergySink(profile, energy, utcNow: () => T0);
            Assert.AreEqual(GiftService.ServerManagedEnergy, sink.FreeCapacity("player-aaaa"));
            _backend.Handler = (a, j) => Ok(StateWith("[]"));
            var gifts = new GiftService(_gateway, _sessions, sink);
            GiftClaimResult r = Run(gifts.ClaimAsync(null));
            Assert.AreEqual(SocialErrorCode.GiftEnergyServerManaged, r.Error, "not reported as a full bar");
            Assert.AreEqual(0, _backend.Count("gift_claim"));
            StringAssert.Contains("kept", new SocialText(null).ErrorFor(r.Error));
            // an earlier claim (from a device-energy session) is not settled into the server bar and stays pending for later
            _backend.Handler = (a, j) => a == "gift_ack" ? Ok("{\"acknowledged\":1}") : Ok(StateWith("[{\"tx\":\"gift_bbbbbbbbbbbbbbbbbbbbbbbb\",\"amount\":2,\"gifts\":[]}]"));
            Run(gifts.RefreshAsync(true));
            Assert.AreEqual(0, _backend.Count("gift_ack"), "not acknowledged: the server keeps it pending");
            Assert.AreEqual(12, energy.GetCurrent(T0), "the server bar is untouched");
        }

        private PlayerProfileService Profile(string owner)
        {
            var save = new SaveService(new SaveFileRepository(_directory));
            PlayerProfileSaveData data = save.LoadOrCreateDefault(null, "level_01");
            data.Account.OwnerPlayerId = owner;
            return new PlayerProfileService(save, data);
        }

        // ------------------------------------------------------------------ cosmetics

        [Test]
        public void Catalog_IdsAreUnique_DefaultsExist_AndAchievementRewardsLineUp()
        {
            var ids = new HashSet<string>();
            foreach (CosmeticDefinition d in CosmeticCatalog.All) Assert.IsTrue(ids.Add(d.Id), d.Id);
            Assert.IsTrue(CosmeticCatalog.Find(CosmeticCatalog.DefaultTitle).IsDefault);
            Assert.IsTrue(CosmeticCatalog.Find(CosmeticCatalog.DefaultFrame).IsDefault);
            Assert.AreEqual("t_exterminator", CosmeticCatalog.RewardOfAchievement("a_zombie_exterminator_3").Id);
            Assert.IsNull(CosmeticCatalog.RewardOfAchievement("a_elite_commander_2"), "frames are bought in the collection, never earned");
            Assert.AreEqual("t_generous", CosmeticCatalog.RewardOfAchievement("a_generous_commander_2").Id);
            Assert.IsNull(CosmeticCatalog.RewardOfAchievement("a_master_builder_1"), "not server-verifiable: no cosmetic");
            Assert.IsTrue(CosmeticCatalog.IsShowcaseBadge("a_first_victory"));
            Assert.IsTrue(CosmeticCatalog.IsShowcaseBadge("a_social_commander_4"));
            Assert.IsFalse(CosmeticCatalog.IsShowcaseBadge("a_social_commander_5"));
            Assert.IsFalse(CosmeticCatalog.IsShowcaseBadge("a_master_builder_1"));
            Assert.AreEqual(string.Empty, CosmeticCatalog.TitleName("f_gold"), "a frame id is not a title");
        }

        [Test]
        public void Catalog_Progress_UsesTheWeakestRequirement_AndRankIsAllOrNothing()
        {
            var stats = new CosmeticStats { Power = 4000, Zombies = 10000, Rank = 12 };
            Assert.AreEqual(0.8f, CosmeticCatalog.Progress(CosmeticCatalog.Find("t_warlord"), stats), 0.001f);
            Assert.AreEqual(1f, CosmeticCatalog.Progress(CosmeticCatalog.Find("t_exterminator"), stats));
            Assert.AreEqual(0f, CosmeticCatalog.Progress(CosmeticCatalog.Find("f_nebula"), stats), "purchase-only: no stat progress");
            Assert.AreEqual(0f, CosmeticCatalog.Progress(CosmeticCatalog.Find("t_legend"), stats));
            stats.Rank = 9;
            Assert.AreEqual(1f, CosmeticCatalog.Progress(CosmeticCatalog.Find("t_legend"), stats));
            Assert.AreEqual(1f, CosmeticCatalog.Progress(CosmeticCatalog.Find("t_recruit"), null));
        }

        [Test]
        public void Cosmetics_OwnershipComesFromTheServer_EquipSendsOneField()
        {
            const string answer = "{\"owned\":[\"t_recruit\",\"f_basic\",\"t_exterminator\",\"x_fake\"],\"newly\":[\"t_exterminator\"],\"badges\":[\"a_zombie_exterminator_3\",\"a_bogus\"]," +
                                  "\"stats\":{\"zombies\":12000,\"friends\":2,\"giftsSent\":5,\"rank\":-1},\"equipped\":{\"title\":\"t_exterminator\",\"frame\":\"f_celestial\"},\"showcase\":[\"a_zombie_exterminator_3\"]}";
            _backend.Handler = (a, j) => Ok(answer, a == "equip" ? "equipped" : "");
            var c = new CosmeticsService(_gateway, _sessions);
            var unlocked = new List<CosmeticDefinition>();
            c.Unlocked += l => unlocked.AddRange(l);
            Assert.IsTrue(Run(c.RefreshAsync(true)).Succeeded);
            Assert.IsTrue(c.Owns("t_exterminator"));
            Assert.IsFalse(c.Owns("x_fake"));
            Assert.AreEqual("t_exterminator", c.EquippedTitle);
            Assert.AreEqual(CosmeticCatalog.DefaultFrame, c.EquippedFrame, "a frame the server does not list as owned is never shown");
            Assert.IsTrue(c.IsBadgeVerified("a_zombie_exterminator_3"));
            Assert.IsFalse(c.IsBadgeVerified("a_bogus"));
            Assert.AreEqual(1, unlocked.Count);
            Assert.AreEqual(SocialErrorCode.NotOwned, Run(c.EquipFrameAsync("f_nebula")).Error, "refused before asking the server");
            Assert.IsTrue(Run(c.EquipTitleAsync("t_exterminator")).Succeeded);
            Assert.AreEqual("{\"title\":\"t_exterminator\"}", _backend.Calls.Find(x => x.action == "equip").json);
            Assert.AreEqual(SocialErrorCode.NotOwned, Run(c.SetShowcaseAsync(new[] { "a_first_victory" })).Error);
            _auth.Switch("player-bbbb");
            Assert.IsFalse(c.IsLoaded);
            Assert.IsFalse(c.Owns("t_exterminator"));
        }

        [Test]
        public void Card_CarriesTitleFrameAndShowcase_OnlyKnownIds()
        {
            const string json = "{\"memberId\":\"m\",\"code\":\"ALN-2222-3333\",\"displayName\":\"Nova\",\"handle\":\"Nova#1\",\"state\":\"friends\",\"profileAvailable\":true," +
                                "\"title\":\"t_warlord\",\"frame\":\"f_weird\",\"showcase\":[\"a_first_victory\",\"a_first_victory\",\"<b>x</b>\",\"a_earth_defender_2\"]}";
            _backend.Handler = (a, j) => Ok("{\"card\":" + json + ",\"campaignScore\":-1,\"leaderboardRank\":-1,\"friendCount\":-1}");
            var profiles = new PublicProfileService(_gateway, _sessions, id => null, new SocialProfileCache(), null, null);
            SocialResult<PublicProfile> r = Run(profiles.GetAsync("ALN-2222-3333"));
            Assert.IsTrue(r.Succeeded, r.Error.ToString());
            PublicProfile p = r.Value;
            Assert.AreEqual("t_warlord", p.Title);
            Assert.AreEqual(CosmeticCatalog.DefaultFrame, p.Frame);
            CollectionAssert.AreEqual(new[] { "a_first_victory", "a_earth_defender_2" }, p.Showcase);
            Assert.AreEqual("zombie_exterminator", PublicProfilePresenter.GroupOf("a_zombie_exterminator_3"));
            Assert.AreEqual("a_first_victory", PublicProfilePresenter.GroupOf("a_first_victory"));
        }

        // ------------------------------------------------------------------ rankings

        [Test]
        public void Rankings_PageIsMapped_HiddenRowsShowNoIdentity_AndCampaignIsAllTimeOnly()
        {
            _backend.Handler = (a, j) => Ok("{\"category\":\"zombies\",\"period\":\"weekly\",\"scope\":\"global\",\"nextOffset\":20,\"serverTime\":\"2027-01-13T12:00:00.000Z\"," +
                                            "\"resetsAt\":\"2027-01-18T00:00:00.000Z\",\"rewardsEnabled\":false,\"me\":{\"ranked\":true,\"known\":true,\"rank\":7,\"score\":950,\"globalRank\":7}," +
                                            "\"entries\":[{\"rank\":1,\"score\":5000,\"self\":false,\"hidden\":true,\"displayName\":\"Leak\",\"code\":\"ALN-X\",\"frame\":\"f_gold\"}," +
                                            "{\"rank\":2,\"score\":900,\"self\":false,\"hidden\":false,\"displayName\":\"Vega\",\"handle\":\"Vega#2\",\"code\":\"ALN-2222-4444\",\"level\":12,\"title\":\"t_legend\",\"frame\":\"f_gold\",\"state\":\"friends\"}]}");
            var ranks = new SocialRankingService(_gateway, _sessions);
            SocialResult<RankPage> r = Run(ranks.GetAsync(RankCategory.ZombieSlayer, RankPeriod.Weekly, RankScope.Global));
            Assert.IsTrue(r.Succeeded);
            RankPage p = r.Value;
            Assert.AreEqual("Commander", p.Entries[0].DisplayName);
            Assert.AreEqual(string.Empty, p.Entries[0].FriendCode, "a hidden row cannot be opened");
            Assert.AreEqual("Vega", p.Entries[1].DisplayName);
            Assert.AreEqual(12, p.Entries[1].Level);
            Assert.AreEqual(RelationshipState.Friends, p.Entries[1].Relationship);
            Assert.AreEqual(7, p.MyRank);
            Assert.AreEqual(new DateTime(2027, 1, 18, 0, 0, 0, DateTimeKind.Utc), p.ResetsUtc);
            Assert.IsFalse(p.RewardsEnabled);
            StringAssert.Contains("\"category\":\"zombies\"", _backend.Calls[0].json);
            Run(ranks.GetAsync(RankCategory.ZombieSlayer, RankPeriod.Weekly, RankScope.Global));
            Assert.AreEqual(1, _backend.Count("ranking"), "cached for a minute");
            Assert.AreEqual(SocialErrorCode.InvalidSearchQuery, Run(ranks.GetAsync(RankCategory.CampaignProgress, RankPeriod.Weekly, RankScope.Global)).Error);
            Assert.AreEqual(1, _backend.Count("ranking"));
        }

        [Test]
        public void WireErrors_Phase3ReasonsMap()
        {
            _backend.Handler = (a, j) => No(j.Contains("x") ? "not_unlocked" : "recovery_required");
            var c = new CosmeticsService(_gateway, _sessions);
            Assert.AreEqual(SocialErrorCode.RecoveryRequired, Run(c.RefreshAsync(true)).Error);
            Assert.IsFalse(SocialFeatureGates.RankRewardsEnabled, "period rewards stay off until approved");
            Assert.IsTrue(SocialFeatureGates.GiftsEnabledFor("development"));
            Assert.IsFalse(SocialFeatureGates.GiftsEnabledFor("production"));
        }

        // ------------------------------------------------------------------ achievements

        [Test]
        public void Missions_SocialObjectives_AreHiddenWithoutASource_DerivedProgressIsRead()
        {
            var catalog = ScriptableObject.CreateInstance<AlienDefense.Missions.MissionCatalog>();
            catalog.EditorSet(new List<AlienDefense.Missions.MissionDefinition>
            {
                new AlienDefense.Missions.MissionDefinition { Id = "a_social_commander_1", Category = AlienDefense.Missions.MissionCategory.Achievement, Title = "S", Description = "{0}",
                    Objective = AlienDefense.Missions.MissionObjective.FriendsMade, Target = 1, Group = "social_commander", Tier = AlienDefense.Missions.MissionTier.Bronze },
                new AlienDefense.Missions.MissionDefinition { Id = "a_elite_commander_1", Category = AlienDefense.Missions.MissionCategory.Achievement, Title = "E", Description = "{0}",
                    Objective = AlienDefense.Missions.MissionObjective.PlayerLevelReached, Target = 3, Group = "elite_commander", Tier = AlienDefense.Missions.MissionTier.Bronze },
            }, new List<AlienDefense.Missions.MissionMilestone>(), new AlienDefense.Missions.MissionSchedule(), "test");
            var missions = new AlienDefense.Missions.MissionService(Profile("player-aaaa"), catalog);
            var list = new List<AlienDefense.Missions.MissionStatus>();
            missions.GetMissions(AlienDefense.Missions.MissionCategory.Achievement, list);
            Assert.AreEqual(1, list.Count, "no social source in this build: the social achievement does not exist");
            Assert.AreEqual(0, list[0].RawProgress);
            long level = 4, friends = -1;
            missions.SetDerivedSource(AlienDefense.Missions.MissionObjective.PlayerLevelReached, () => level);
            missions.SetDerivedSource(AlienDefense.Missions.MissionObjective.FriendsMade, () => friends);
            missions.GetMissions(AlienDefense.Missions.MissionCategory.Achievement, list);
            Assert.AreEqual(2, list.Count);
            Assert.AreEqual(0, list[0].RawProgress, "unknown (-1) counts as 0");
            Assert.AreEqual(AlienDefense.Missions.MissionState.ReadyToClaim, list[1].State);
            friends = 2;
            missions.GetMissions(AlienDefense.Missions.MissionCategory.Achievement, list);
            Assert.AreEqual(AlienDefense.Missions.MissionState.ReadyToClaim, list[0].State);
            UnityEngine.Object.DestroyImmediate(catalog);
        }

        // ------------------------------------------------------------------ rows

        [Test]
        public void GiftRows_ShowServerState()
        {
            var text = new SocialText(null);
            var g = new EnergyGift { Id = "g1", SenderName = "Nova", Amount = 2, Status = GiftStatus.Pending, ExpiresUtc = T0.AddHours(30), SenderFrame = "f_gold" };
            SocialRowModel m = SocialRows.GiftReceived(g, T0, text, false);
            Assert.AreEqual(SocialRowButton.Claim, m.Primary);
            Assert.AreEqual("Expires in 1d 6h", m.Status);
            Assert.AreEqual("f_gold", m.Frame);
            g.Status = GiftStatus.Claimed;
            Assert.AreEqual(SocialRowButton.None, SocialRows.GiftReceived(g, T0, text, false).Primary);
            var p = new SocialPerson { MemberId = "friend-0001", Name = "Vega", State = RelationshipState.Friends };
            Assert.AreEqual(SocialRowButton.GiftSent, SocialRows.GiftFriend(p, true, 2, text, false).Primary);
            Assert.AreEqual(SocialRowButton.SendGift, SocialRows.GiftFriend(p, false, 2, text, false).Primary);
            Assert.AreEqual("00:59", SocialText.Span(TimeSpan.FromSeconds(59)));
        }
    }
}
