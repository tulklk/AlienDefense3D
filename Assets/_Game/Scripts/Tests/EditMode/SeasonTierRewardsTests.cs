using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AlienDefense.Leaderboards;
using AlienDefense.Online.Authentication;
using AlienDefense.Online.Leaderboards;
using NUnit.Framework;

namespace AlienDefense.Tests.EditMode
{
    /// <summary>Phase D/E client side: tier resolution (provisional vs final, titles need a minimum score), promotion
    /// shown once per player/season/tier, and the reward claim protocol (apply once per transaction, then ack).</summary>
    public class SeasonTierRewardsTests
    {
        private static readonly int[] Thresholds = { 1000, 3000, 6000, 9500, 14000 };

        // ---------------------------------------------------------------- tiers
        [Test]
        public void Resolve_TitlesNeedRankAndMinimumScore_ProvisionalUntilFinal()
        {
            SeasonStanding low = SeasonRules.Resolve(500, 1, Thresholds, 6000, 9500, false);
            Assert.AreEqual(SeasonRankTier.Unranked, low.Display, "rank 1 on a tiny board with 500 pts is NOT a Legend");
            SeasonStanding gold = SeasonRules.Resolve(6500, 150, Thresholds, 6000, 9500, false);
            Assert.AreEqual(SeasonRankTier.Gold, gold.Display);
            Assert.IsTrue(gold.Provisional);
            SeasonStanding elite = SeasonRules.Resolve(6500, 80, Thresholds, 6000, 9500, true);
            Assert.AreEqual(SeasonRankTier.GalacticElite, elite.Display);
            Assert.AreEqual(SeasonRankTier.Gold, elite.PointTier);
            Assert.IsFalse(elite.Provisional);
            Assert.AreEqual(SeasonRankTier.CosmicLegend, SeasonRules.Resolve(9500, 10, Thresholds, 6000, 9500, true).Display);
            Assert.AreEqual(SeasonRankTier.GalacticElite, SeasonRules.Resolve(9499, 10, Thresholds, 6000, 9500, true).Display);
            Assert.AreEqual(SeasonRankTier.Unranked, SeasonRules.Resolve(0, 0, Thresholds, 6000, 9500, true).Display);
        }

        [Test]
        public void Phases_FollowServerTimes()
        {
            var start = new DateTime(2026, 11, 9, 0, 0, 0, DateTimeKind.Utc);
            var info = new SeasonInfo("S001", start, start.AddDays(28), 0, 0, null, 0, false, 1, start.AddDays(28).AddHours(6));
            Assert.AreEqual(SeasonPhase.Upcoming, info.PhaseAt(start.AddSeconds(-1)));
            Assert.AreEqual(SeasonPhase.Active, info.PhaseAt(start));
            Assert.AreEqual(SeasonPhase.Closing, info.PhaseAt(start.AddDays(27.5)));
            Assert.AreEqual(SeasonPhase.Finalizing, info.PhaseAt(start.AddDays(28)));
            Assert.AreEqual(SeasonPhase.Archived, info.PhaseAt(start.AddDays(28).AddHours(6)));
        }

        // ---------------------------------------------------------------- promotion
        private sealed class MemoryStore : IPromotionSeenStore
        {
            public readonly Dictionary<string, int> Values = new Dictionary<string, int>();
            public int Get(string key) => Values.TryGetValue(key, out int v) ? v : -1;
            public void Set(string key, int value) => Values[key] = value;
        }

        private static SeasonStanding Std(SeasonRankTier t, int score = 6500) => new SeasonStanding(t, SeasonRankTier.Unranked, t, score, 40, true);

        [Test]
        public void Promotion_ShownOnce_NotAfterRestart_NotOnDowngrade()
        {
            var store = new MemoryStore();
            var svc = new SeasonPromotionService(store);
            Assert.IsTrue(svc.TryDetect("development", "A", "S001", Std(SeasonRankTier.Gold), true, out PromotionEvent p));
            Assert.AreEqual(SeasonRankTier.Gold, p.To);
            svc.Acknowledge("development", "A", p);
            Assert.IsFalse(svc.TryDetect("development", "A", "S001", Std(SeasonRankTier.Gold), true, out _), "same promotion never again");
            var restarted = new SeasonPromotionService(store);
            Assert.IsFalse(restarted.TryDetect("development", "A", "S001", Std(SeasonRankTier.Gold), true, out _), "survives a restart");
            Assert.IsFalse(restarted.TryDetect("development", "A", "S001", Std(SeasonRankTier.Silver), true, out _), "downgrade: no popup");
            Assert.IsTrue(restarted.TryDetect("development", "A", "S001", Std(SeasonRankTier.Platinum), true, out p));
            Assert.AreEqual(SeasonRankTier.Gold, p.From, "from = highest tier already shown");
        }

        [Test]
        public void Promotion_NeverFromCache_AndIsolatedPerAccountSeasonEnvironment()
        {
            var store = new MemoryStore();
            var svc = new SeasonPromotionService(store);
            Assert.IsFalse(svc.TryDetect("development", "A", "S001", Std(SeasonRankTier.Gold), false, out _), "offline / cached data: no popup");
            Assert.IsTrue(svc.TryDetect("development", "A", "S001", Std(SeasonRankTier.Gold), true, out PromotionEvent p));
            svc.Acknowledge("development", "A", p);
            Assert.IsTrue(svc.TryDetect("development", "B", "S001", Std(SeasonRankTier.Gold), true, out _), "account B has its own record");
            Assert.IsTrue(svc.TryDetect("development", "A", "S002", Std(SeasonRankTier.Gold), true, out _), "a new season starts fresh");
            Assert.IsTrue(svc.TryDetect("production", "A", "S001", Std(SeasonRankTier.Gold), true, out _), "environments never mix");
        }

        // ---------------------------------------------------------------- rewards
        private sealed class Auth : IPlayerAuthenticationService
        {
            public string Id = "player-A-0001";
            public PlayerAuthState State => PlayerAuthState.AuthenticatedAnonymous;
            public string PlayerId => Id;
            public bool IsAuthorized { get; set; } = true;
            public string EnvironmentName => "development";
            public bool HasCachedSession => true;
            public bool IsAnonymous => true;
            public bool IsBusy => false;
            public AuthError LastError => default;
            public float SecondsUntilAutoRetry => -1f;
            public event Action<PlayerAuthState> StateChanged { add { } remove { } }
            public event Action<string> PlayerIdChanged { add { } remove { } }
            public Task InitializeAsync() => Task.CompletedTask;
            public Task<bool> SignInAnonymouslyAsync() => Task.FromResult(true);
            public Task<bool> RetryAsync() => Task.FromResult(true);
            public bool IsProviderAvailable(string providerKey) => false;
            public bool IsLinkedTo(string providerKey) => false;
            public Task<AccountLinkResult> LinkProviderAsync(string providerKey) => Task.FromResult(AccountLinkResult.ProviderUnavailable);
        }

        private sealed class Sink : ISeasonRewardGrantSink
        {
            public readonly HashSet<string> Ledger = new HashSet<string>();
            public int Coins;
            public int Gems;

            public bool ApplyOnce(string transactionId, int coins, int gems)
            {
                if (!Ledger.Add(transactionId)) return false;
                Coins += coins;
                Gems += gems;
                return true;
            }
        }

        /// <summary>Minimal in-memory server with the same protocol as season_rewards.js.</summary>
        private sealed class Server
        {
            public string Status = "eligible";
            public string LeaseDevice;
            public int Acks;
            public Func<string> SwitchAccountDuringClaim;
            public bool LoseClaimAnswer;
            public int WalletGems; // > 0: the server paid this many Gems into the wallet (migrated account)
            public readonly List<string> Calls = new List<string>();

            public Task<SeasonRewardsAnswer> Call(Dictionary<string, object> args)
            {
                string action = (string)args["action"];
                Calls.Add(action);
                if (action == "list")
                {
                    return Task.FromResult(new SeasonRewardsAnswer
                    {
                        status = "ok", claimEnabled = true, rewardsEnabled = true,
                        seasons = new List<RewardSeasonDto> { new RewardSeasonDto { seasonId = "S001", entitlements = new List<RewardEntitlementDto>
                            { new RewardEntitlementDto { entitlementId = "S001:tier", claimStatus = Status, coins = 700, gems = 10 } } } },
                    });
                }

                string device = (string)args["deviceId"];
                if (action == "ack")
                {
                    Acks++;
                    Status = "delivered";
                    return Task.FromResult(new SeasonRewardsAnswer { status = "delivered" });
                }

                SwitchAccountDuringClaim?.Invoke();
                if (Status == "delivered") return Task.FromResult(new SeasonRewardsAnswer { status = "already_delivered" });
                if (Status == "claimed" && LeaseDevice != device) return Task.FromResult(new SeasonRewardsAnswer { status = "pending_other_device" });
                Status = "claimed";
                LeaseDevice = device;
                if (LoseClaimAnswer)
                {
                    LoseClaimAnswer = false;
                    throw new TimeoutException("answer lost after the server wrote the claim");
                }

                return Task.FromResult(new SeasonRewardsAnswer { status = "claimed", entitlementId = "S001:tier", transactionId = "gsr-abc", coins = 700, gems = 10,
                    walletGems = WalletGems, walletAfter = WalletGems > 0 ? 3010 : 0, walletRev = WalletGems > 0 ? 2 : 0 });
            }
        }

        private static SeasonRewardsService Service(Auth auth, Sink sink, Server server, string device = "device-A-0001") =>
            new SeasonRewardsService(auth, sink, server.Call, () => device);

        [Test]
        public void Claim_GrantsOnce_ThenAcks_AndNeverTwice()
        {
            var auth = new Auth();
            var sink = new Sink();
            var server = new Server();
            SeasonRewardsService svc = Service(auth, sink, server);
            Assert.AreEqual(RewardClaimOutcome.Granted, svc.ClaimAsync("S001:tier").Result);
            Assert.AreEqual(700, sink.Coins);
            Assert.AreEqual(10, sink.Gems);
            Assert.AreEqual(1, server.Acks);
            Assert.AreEqual(RewardClaimOutcome.AlreadyReceived, svc.ClaimAsync("S001:tier").Result);
            Assert.AreEqual(700, sink.Coins, "second tap adds nothing");
        }

        [Test]
        public void WalletPaidGems_AreNeverAddedOnDevice_AndTheServerBalanceIsReported()
        {
            var auth = new Auth();
            var sink = new Sink();
            var server = new Server { WalletGems = 10 };
            SeasonRewardsService svc = Service(auth, sink, server);
            int reportedGems = -1, reportedRev = -1;
            svc.WalletBalanceReported = (g, r) => { reportedGems = g; reportedRev = r; };
            Assert.AreEqual(RewardClaimOutcome.Granted, svc.ClaimAsync("S001:tier").Result);
            Assert.AreEqual(700, sink.Coins, "coins stay device-applied");
            Assert.AreEqual(0, sink.Gems, "Gems were paid by the server - never added locally");
            Assert.AreEqual(3010, reportedGems);
            Assert.AreEqual(2, reportedRev);
            Assert.AreEqual(1, server.Acks);
        }

        [Test]
        public void LostAnswer_ThenRecoveryOnList_GrantsExactlyOnce()
        {
            var auth = new Auth();
            var sink = new Sink();
            var server = new Server { LoseClaimAnswer = true };
            SeasonRewardsService svc = Service(auth, sink, server);
            Assert.AreEqual(RewardClaimOutcome.Failed, svc.ClaimAsync("S001:tier").Result, "timeout: nothing applied");
            Assert.AreEqual(0, sink.Coins);
            svc.ListAsync().Wait(); // next open: claimed-not-acked -> same transaction re-claimed, applied once, acked
            Assert.AreEqual(700, sink.Coins);
            svc.ListAsync().Wait();
            Assert.AreEqual(700, sink.Coins, "recovery never applies twice");
            Assert.AreEqual("delivered", server.Status);
        }

        [Test]
        public void CrashAfterLocalSave_BeforeAck_DoesNotDoubleGrant()
        {
            var auth = new Auth();
            var sink = new Sink();
            sink.Ledger.Add("gsr-abc"); // applied + saved, then the app died before ack
            var server = new Server { Status = "claimed", LeaseDevice = "device-A-0001" };
            Service(auth, sink, server).ListAsync().Wait();
            Assert.AreEqual(0, sink.Coins);
            Assert.AreEqual("delivered", server.Status, "the ack is completed on the next open");
        }

        [Test]
        public void OtherDevice_InsideLease_Waits()
        {
            var server = new Server { Status = "claimed", LeaseDevice = "device-A-0001" };
            var sink = new Sink();
            Assert.AreEqual(RewardClaimOutcome.PendingOtherDevice, Service(new Auth(), sink, server, "device-B-0002").ClaimAsync("S001:tier").Result);
            Assert.AreEqual(0, sink.Coins);
        }

        [Test]
        public void AccountSwitchDuringClaim_AppliesNothing()
        {
            var auth = new Auth();
            var sink = new Sink();
            var server = new Server { SwitchAccountDuringClaim = () => auth.Id = "player-B-0002" };
            Assert.AreEqual(RewardClaimOutcome.AccountChanged, Service(auth, sink, server).ClaimAsync("S001:tier").Result);
            Assert.AreEqual(0, sink.Coins);
            Assert.AreEqual(0, server.Acks);
        }

        [Test]
        public void SignedOut_OrServerDown_NothingHappens()
        {
            var sink = new Sink();
            var auth = new Auth { IsAuthorized = false };
            Assert.AreEqual(RewardClaimOutcome.NotAvailable, Service(auth, sink, new Server()).ClaimAsync("S001:tier").Result);
            var down = new SeasonRewardsService(new Auth(), sink, _ => throw new InvalidOperationException("down"), () => "device-A-0001");
            Assert.AreEqual(RewardClaimOutcome.Failed, down.ClaimAsync("S001:tier").Result);
            Assert.IsNull(down.ListAsync().Result);
            Assert.AreEqual(0, sink.Coins);
        }

        [Test]
        public void RestoredOldBackup_AfterDelivery_NeverPaysAgain()
        {
            // Device A applied + acked, then the player restored an older local save (without the transaction).
            var server = new Server { Status = "delivered", LeaseDevice = "device-A-0001" };
            var restored = new Sink(); // empty ledger: the backup predates the grant
            Assert.AreEqual(RewardClaimOutcome.AlreadyReceived, Service(new Auth(), restored, server).ClaimAsync("S001:tier").Result);
            Assert.AreEqual(0, restored.Coins, "at most once: the server never re-delivers a delivered entitlement");
        }

        [Test]
        public void RestoredOldBackup_BeforeAck_PaysExactlyOnceNet()
        {
            // A applied it, then restored a save from BEFORE the grant (coins gone too), ack never reached the server.
            var server = new Server { Status = "claimed", LeaseDevice = "device-A-0001" };
            var restored = new Sink();
            Service(new Auth(), restored, server).ListAsync().Wait();
            Assert.AreEqual(700, restored.Coins, "the restored save had neither the coins nor the id: one grant again = one in total");
            Service(new Auth(), restored, server).ListAsync().Wait();
            Assert.AreEqual(700, restored.Coins);
            Assert.AreEqual("delivered", server.Status);
        }

        [Test]
        public void SecondDevice_NeverReceivesABoundGrant_EvenMuchLater()
        {
            var server = new Server { Status = "claimed", LeaseDevice = "device-A-0001" };
            var deviceB = new Sink();
            SeasonRewardsService b = Service(new Auth(), deviceB, server, "device-B-0002");
            for (int i = 0; i < 3; i++) Assert.AreEqual(RewardClaimOutcome.PendingOtherDevice, b.ClaimAsync("S001:tier").Result);
            Assert.AreEqual(0, deviceB.Coins);
        }

        [Test]
        public void ProfileLedger_KeepsSeasonIds_WhenVictoryIdsOverflow_AndAppliesOnce()
        {
            string dir = GalacticTestUtil.NewDirectory("season_ledger");
            try
            {
                AlienDefense.Save.PlayerProfileService profile = GalacticTestUtil.CreateProfile(dir);
                var sink = new ProfileRewardGrantSink(profile);
                int coins = profile.MetaCurrency;
                const string tx = "gsr:v1:S001:tier:1:player-A-0001";
                Assert.IsTrue(sink.ApplyOnce(tx, 700, 10));
                Assert.AreEqual(coins + 700, profile.MetaCurrency);
                for (int i = 0; i < 80; i++) profile.TryRegisterRewardTransaction("level_01:run-" + i); // 80 later victories
                Assert.IsTrue(profile.HasRewardTransaction(tx), "a season id is never trimmed out of the ledger");
                profile = GalacticTestUtil.Reload(profile, dir); // app restart: the id is on disk
                Assert.IsFalse(new ProfileRewardGrantSink(profile).ApplyOnce(tx, 700, 10), "re-delivery after restart adds nothing");
                Assert.AreEqual(coins + 700, profile.MetaCurrency);
            }
            finally
            {
                GalacticTestUtil.DeleteDirectory(dir);
            }
        }

        [Test]
        public void Answer_DeclaresEveryFieldTheScriptReturns()
        {
            // Same lists as season_rewards.test.js "answer shape fixed".
            foreach (string f in new[] { "claimEnabled", "coins", "configVersion", "definitions", "entitlementId", "gems", "reason", "rewardsEnabled",
                         "seasons", "status", "transactionId", "walletAfter", "walletGems", "walletRev" }) Assert.IsNotNull(typeof(SeasonRewardsAnswer).GetField(f), f);
            foreach (string f in new[] { "configVersion", "entitlements", "finalized", "rank", "score", "seasonId", "seasonNumber" })
                Assert.IsNotNull(typeof(RewardSeasonDto).GetField(f), f);
            foreach (string f in new[] { "claimStatus", "coins", "entitlementId", "gems", "kind", "tier", "transactionId" })
                Assert.IsNotNull(typeof(RewardEntitlementDto).GetField(f), f);
            foreach (string f in new[] { "kind", "tier", "coins", "gems" }) Assert.IsNotNull(typeof(RewardDefinitionDto).GetField(f), f);
        }
    }
}
