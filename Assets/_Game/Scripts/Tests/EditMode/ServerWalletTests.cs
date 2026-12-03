using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using AlienDefense.Economy;
using AlienDefense.Mail;
using AlienDefense.Meta;
using AlienDefense.Save;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.Tests.EditMode
{
    /// <summary>Mail 4.0 server-authoritative Gems on the client: the profile's Gems follow the server wallet for migrated
    /// accounts, local grants / spends are refused, spends are server-priced and retried with the same transaction id,
    /// late answers of another account are dropped, mail wallet grants adopt the server balance and fly only when confirmed.</summary>
    public sealed class ServerWalletTests
    {
        private string _dir;
        private readonly List<UnityEngine.Object> _created = new List<UnityEngine.Object>();

        [SetUp]
        public void SetUp() => _dir = Path.Combine(Application.temporaryCachePath, "WalletTests_" + Guid.NewGuid().ToString("N"));

        [TearDown]
        public void TearDown()
        {
            foreach (UnityEngine.Object o in _created) if (o != null) UnityEngine.Object.DestroyImmediate(o);
            _created.Clear();
            foreach (string d in new[] { _dir, _dir + "_b" }) if (Directory.Exists(d)) Directory.Delete(d, true);
        }

        private PlayerProfileService Profile(string dir = null)
        {
            var save = new SaveService(new SaveFileRepository(dir ?? _dir));
            return new PlayerProfileService(save, save.LoadOrCreateDefault(null, "L1"));
        }

        private sealed class FakeWallet : IServerWalletBackend
        {
            public WalletDataDto Data = new WalletDataDto { authoritative = true, gems = 100, rev = 3 };
            public readonly List<string> SpendTxIds = new List<string>();
            public int TransientFailures;
            public string RefuseReason;
            public Func<Task> BeforeAnswer;
            private readonly HashSet<string> _applied = new HashSet<string>();

            public async Task<WalletDataDto> GetAsync()
            {
                if (BeforeAnswer != null) await BeforeAnswer();
                return Data;
            }

            public bool DropNextRequest; // the request never reaches the server (nothing charged), the client sees a timeout
            public TaskCompletionSource<bool> Gate; // holds the answer so two calls overlap

            public async Task<WalletSpendDataDto> SpendAsync(string op, string txId)
            {
                SpendTxIds.Add(txId);
                if (Gate != null) await Gate.Task;
                if (RefuseReason != null) throw new WalletBackendException(RefuseReason, false);
                if (DropNextRequest) { DropNextRequest = false; throw new WalletBackendException("service_unavailable", true); }
                bool already = !_applied.Add(txId);
                if (!already)
                {
                    Data.gems -= 50; Data.rev++; // the server charges once per transaction id
                    Data.recent.Insert(0, new WalletTxDto { id = txId, op = op, res = "gems", delta = -50, after = Data.gems, rev = Data.rev });
                }

                if (TransientFailures-- > 0) throw new WalletBackendException("service_unavailable", true); // charged, answer lost
                return new WalletSpendDataDto { result = already ? "already_applied" : "applied", gems = Data.gems, rev = Data.rev };
            }
            // server Play Energy (Mail 7.0): null = device energy
            public WalletEnergyDto Energy;
            public int EnergyCharges;
            private readonly HashSet<string> _energyTx = new HashSet<string>();

            public Task<EnergySpendDataDto> EnergySpendAsync(string op, string txId)
            {
                if (Energy == null) throw new WalletBackendException("energy_not_authoritative", false);
                if (_energyTx.Add(txId))
                {
                    if (Energy.amount < 5) { _energyTx.Remove(txId); throw new WalletBackendException("not_enough_energy", false); }
                    Energy.amount -= 5;
                    EnergyCharges++;
                    return Task.FromResult(new EnergySpendDataDto { result = "applied", energy = Energy });
                }

                return Task.FromResult(new EnergySpendDataDto { result = "already_applied", energy = Energy });
            }

            // server Daily Login (same day = same grant); Day7 = the next claim is streak 7
            public bool Day7;
            public DailyLoginGrantDto Today;

            public Task<DailyLoginDataDto> DailyLoginAsync()
            {
                if (Today != null) return Task.FromResult(new DailyLoginDataDto { result = "already_claimed", grant = Today, gems = Data.gems, rev = Data.rev });
                Today = Day7 ? new DailyLoginGrantDto { tx = "dly:2026-12-01", day = "2026-12-01", streak = 7, coins = 150, gems = 10 }
                             : new DailyLoginGrantDto { tx = "dly:2026-12-01", day = "2026-12-01", streak = 1, coins = 20, gems = 0 };
                Data.gems += Today.gems;
                if (Today.gems > 0) Data.rev++;
                return Task.FromResult(new DailyLoginDataDto { result = "applied", grant = Today, gems = Data.gems, rev = Data.rev });
            }
        }

        [Test]
        public async Task UnmigratedAccount_KeepsTheLocalEconomy()
        {
            PlayerProfileService p = Profile();
            var backend = new FakeWallet { Data = new WalletDataDto { authoritative = false } };
            var wallet = new ServerWalletService(backend, p, () => "development");
            p.SetGemAuthority(wallet);
            await wallet.RefreshAsync();
            int before = p.Gems;
            p.AddGems(10);
            Assert.AreEqual(before + 10, p.Gems);
            Assert.IsTrue(p.TrySpendGems(10));
            Assert.AreEqual(WalletSyncStatus.NotAuthoritative, wallet.Status);
        }

        [Test]
        public async Task MigratedAccount_ShowsTheServerBalance_AndRefusesLocalGrantsAndSpends()
        {
            PlayerProfileService p = Profile();
            int localBefore = p.LocalSaveGems;
            var wallet = new ServerWalletService(new FakeWallet(), p, () => "development");
            p.SetGemAuthority(wallet);
            await wallet.RefreshAsync();
            Assert.IsTrue(p.GemsAreServerAuthoritative);
            Assert.AreEqual(100, p.Gems, "the server balance, never the device save");
            p.AddGems(999); // e.g. a campaign reward or an edited client: refused
            Assert.AreEqual(100, p.Gems);
            Assert.AreEqual(localBefore, p.LocalSaveGems, "the device save is not changed either");
            Assert.IsFalse(p.TrySpendGems(10), "local spend refused (a restored save could undo it)");
            Assert.AreEqual(100, p.Gems);
            Assert.AreEqual(1, wallet.RefusedLocalGrants);
            Assert.AreEqual(1, wallet.RefusedLocalSpends);
        }

        [Test]
        public async Task Spend_LostAnswer_IsRetriedWithTheSameTransactionId_ChargedOnce()
        {
            PlayerProfileService p = Profile();
            var backend = new FakeWallet { TransientFailures = 1 };
            var wallet = new ServerWalletService(backend, p, () => "development");
            p.SetGemAuthority(wallet);
            await wallet.RefreshAsync();
            Assert.AreEqual(WalletSpendResult.Offline, await wallet.SpendAsync("energy_refill"));
            Assert.AreEqual(WalletSpendResult.AlreadyApplied, await wallet.SpendAsync("energy_refill"));
            Assert.AreEqual(2, backend.SpendTxIds.Count);
            Assert.AreEqual(backend.SpendTxIds[0], backend.SpendTxIds[1], "same transaction id on the retry");
            Assert.AreEqual(50, p.Gems, "charged exactly once");
            Assert.AreEqual(WalletSpendResult.Applied, await wallet.SpendAsync("energy_refill"));
            Assert.AreNotEqual(backend.SpendTxIds[1], backend.SpendTxIds[2], "a new purchase gets a new id");
            Assert.AreEqual(0, p.Gems);
            backend.RefuseReason = "not_enough_gems";
            Assert.AreEqual(WalletSpendResult.NotEnoughGems, await wallet.SpendAsync("energy_refill"));
        }

        [Test]
        public async Task LateAnswerOfAPreviousAccount_IsDropped()
        {
            PlayerProfileService p = Profile();
            var backend = new FakeWallet();
            var wallet = new ServerWalletService(backend, p, () => "development");
            p.SetGemAuthority(wallet);
            backend.BeforeAnswer = () =>
            {
                var other = new SaveService(new SaveFileRepository(_dir + "_b"));
                p.ReplaceAccountProfile(other, other.LoadOrCreateDefault(null, "L1"));
                return Task.CompletedTask;
            };
            await wallet.RefreshAsync();
            Assert.IsFalse(wallet.IsAuthoritative, "the answer belonged to the previous account");
        }

        [Test]
        public async Task MailWalletGrant_AdoptsTheServerBalance_NeverAddsLocally_AndFliesOnlyWhenConfirmed()
        {
            PlayerProfileService p = Profile();
            var wallet = new ServerWalletService(new FakeWallet(), p, () => "development");
            p.SetGemAuthority(wallet);
            await wallet.RefreshAsync();
            var online = new WalletMailOnline();
            var catalog = ScriptableObject.CreateInstance<MailCatalog>();
            _created.Add(catalog);
            var mail = new MailService(p, catalog, AssetDatabase.LoadAssetAtPath<MetaItemCatalog>("Assets/_Game/Data/Meta/MetaItemCatalog.asset"),
                () => DateTime.UtcNow, new IMailSource[0], new ProfileMailRewardSink(p), new MockMailRewardSink(), online);
            mail.WalletBalanceReported = wallet.ApplyServerBalance;
            await mail.RefreshOnlineAsync();
            MailClaimOutcome o = await mail.ClaimAsync("gift3000");
            Assert.AreEqual(MailClaimResult.Claimed, o.Result);
            Assert.AreEqual(3100, p.Gems, "server balance after the grant (100 + 3000)");
            Assert.AreEqual(1, o.GrantedToSave.Count);
            Assert.AreEqual(MailAttachmentType.Gems, o.GrantedToSave[0].Type);
            Assert.AreEqual(3000, o.GrantedToSave[0].Amount);
            await mail.RefreshOnlineAsync();
            Assert.AreEqual(3100, p.Gems, "a re-delivered grant never adds again");
        }

        private sealed class WalletMailOnline : IOnlineMailBackend
        {
            private readonly MailInboxDataDto _inbox = new MailInboxDataDto();
            private bool _claimed;

            public WalletMailOnline()
            {
                _inbox.mails.Add(new MailDto { id = "gift3000", cat = 7, subject = "Reward test", body = "b", deliverAt = 1,
                    att = new List<MailAttachmentDto> { new MailAttachmentDto { t = 1, n = 3000 } } });
            }

            private static MailGrantDto Grant() => new MailGrantDto { tx = "mail:00000000000000ab", mailId = "gift3000",
                att = new List<MailAttachmentDto>(), wallet = new MailWalletDto { gems = 3000, after = 3100, rev = 4 } };

            public Task<MailInboxDataDto> FetchAsync()
            {
                if (_claimed) _inbox.pending = new List<MailGrantDto> { Grant() }; // worst case: re-delivered once more
                return Task.FromResult(_inbox);
            }

            public Task<MailClaimDataDto> ClaimAsync(string mailId)
            {
                _claimed = true;
                return Task.FromResult(new MailClaimDataDto { hasGrant = true, grant = Grant() });
            }

            public Task MarkReadAsync(IReadOnlyList<string> ids) => Task.CompletedTask;
            public Task<int> DeleteAsync(IReadOnlyList<string> ids) => Task.FromResult(ids.Count);
            public Task AckAsync(IReadOnlyList<string> txs) => Task.CompletedTask;
        }

        [Test]
        public async Task SeasonGemsGrant_ForAServerWallet_IsRefusedBeforeTheLedger_SoTheServerKeepsIt()
        {
            PlayerProfileService p = Profile();
            var wallet = new ServerWalletService(new FakeWallet(), p, () => "development");
            p.SetGemAuthority(wallet);
            await wallet.RefreshAsync();
            var sink = new AlienDefense.Online.Leaderboards.ProfileRewardGrantSink(p);
            Assert.Throws<GemsNeedServerWalletException>(() => sink.ApplyOnce("gsr:v1:test:1:abc", 10, 50));
            Assert.IsFalse(p.HasRewardTransaction("gsr:v1:test:1:abc"), "nothing recorded: the grant can still be paid later");
            Assert.IsTrue(sink.ApplyOnce("gsr:v1:test:2:abc", 10, 0), "a coins-only grant is unaffected");
        }

        [Test]
        public async Task EnergyRefill_OnTheServerWallet_AddsEnergyOnlyAfterTheServerCharged()
        {
            PlayerProfileService p = Profile();
            var energy = new PlayEnergyService(p, 60, 5, 6f);
            Assert.IsTrue(energy.TrySpend(30, DateTime.UtcNow));
            var backend = new FakeWallet { TransientFailures = 1 };
            var wallet = new ServerWalletService(backend, p, () => "development");
            p.SetGemAuthority(wallet);
            await wallet.RefreshAsync();
            var config = ScriptableObject.CreateInstance<ResourceRefillConfig>();
            _created.Add(config);
            config.EditorSet(true, 50, 30, false, 0, 0, 3);
            var refill = new ResourceRefillService(p, energy, config);
            refill.UseServerWallet(wallet);
            Assert.IsTrue(refill.UsesServerWallet);
            int before = energy.GetCurrent(DateTime.UtcNow);
            Assert.AreEqual(WalletSpendResult.Offline, await refill.TryRefillEnergyWithGemsServerAsync(DateTime.UtcNow));
            Assert.AreEqual(before, energy.GetCurrent(DateTime.UtcNow), "unknown outcome: no energy yet");
            Assert.AreEqual(WalletSpendResult.AlreadyApplied, await refill.TryRefillEnergyWithGemsServerAsync(DateTime.UtcNow));
            Assert.AreEqual(before + 30, energy.GetCurrent(DateTime.UtcNow), "energy once, after the server confirmed");
            Assert.AreEqual(50, p.Gems);
            Assert.IsFalse(refill.TryRefillEnergyWithGems(DateTime.UtcNow), "the local path cannot spend server Gems");
        }

        private PlayerProfileService OwnedProfile(string owner)
        {
            var save = new SaveService(new SaveFileRepository(_dir));
            PlayerProfileSaveData data = save.LoadOrCreateDefault(null, "L1");
            data.Account.OwnerPlayerId = owner;
            return new PlayerProfileService(save, data);
        }

        [Test]
        public async Task EventGrant_PaidIntoTheWallet_AppliesOnlyCoinsOnDevice_AndAdoptsTheServerBalance()
        {
            PlayerProfileService p = OwnedProfile("owner-1");
            var wallet = new ServerWalletService(new FakeWallet { Data = new WalletDataDto { authoritative = true, gems = 3000, rev = 1 } }, p, () => "development");
            p.SetGemAuthority(wallet);
            await wallet.RefreshAsync();
            var sink = new AlienDefense.LiveOps.ProfileEventRewardSink(p) { WalletBalanceReported = wallet.ApplyServerBalance };
            int coins = p.MetaCurrency, local = p.LocalSaveGems;
            var grant = new AlienDefense.LiveOps.GrantDto { tx = "ev_0123456789abcdef", coins = 500, gems = 65, xp = 0,
                wallet = new AlienDefense.LiveOps.GrantWalletDto { gems = 65, after = 3065, rev = 2 } };
            Assert.AreEqual(AlienDefense.LiveOps.EventGrantApply.Applied, sink.ApplyOnce("owner-1", grant));
            Assert.AreEqual(coins + 500, p.MetaCurrency, "coins stay device-applied");
            Assert.AreEqual(3065, p.Gems, "the HUD shows the server balance after the payment");
            Assert.AreEqual(local, p.LocalSaveGems, "server-paid Gems never touch the device save");
            Assert.AreEqual(AlienDefense.LiveOps.EventGrantApply.AlreadyApplied, sink.ApplyOnce("owner-1", grant));
            Assert.AreEqual(coins + 500, p.MetaCurrency);
        }

        [Test]
        public async Task EventGrant_WithGemsTheServerDidNotPay_StaysOnTheServer()
        {
            PlayerProfileService p = OwnedProfile("owner-1");
            var wallet = new ServerWalletService(new FakeWallet(), p, () => "development");
            p.SetGemAuthority(wallet);
            await wallet.RefreshAsync();
            var sink = new AlienDefense.LiveOps.ProfileEventRewardSink(p);
            int coins = p.MetaCurrency;
            // e.g. a galactic_clans / galactic_arena grant: no wallet payment -> not applied, not acknowledged
            var grant = new AlienDefense.LiveOps.GrantDto { tx = "ev_fedcba9876543210", coins = 200, gems = 5, wallet = new AlienDefense.LiveOps.GrantWalletDto() };
            Assert.AreEqual(AlienDefense.LiveOps.EventGrantApply.NotOwner, sink.ApplyOnce("owner-1", grant));
            Assert.AreEqual(coins, p.MetaCurrency);
            Assert.AreEqual(100, p.Gems);
        }

        [Test]
        public async Task DailyLoginDay7_OnAServerWalletAccount_StaysClaimable_NothingLost()
        {
            var save = new SaveService(new SaveFileRepository(_dir));
            PlayerProfileSaveData data = save.LoadOrCreateDefault(null, "L1");
            DateTime now = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
            data.DailyReward.StreakDay = 6;
            data.DailyReward.LastClaimUtcTicks = now.AddDays(-1).Ticks;
            var p = new PlayerProfileService(save, data);
            var wallet = new ServerWalletService(new FakeWallet(), p, () => "development");
            p.SetGemAuthority(wallet);
            await wallet.RefreshAsync();
            int coins = p.MetaCurrency, local = p.LocalSaveGems;
            Assert.IsFalse(p.TryClaimDailyReward(now, out int c, out int g), "day 7 pays Gems: refused on a server-wallet account");
            Assert.AreEqual(0, c + g);
            Assert.AreEqual(coins, p.MetaCurrency, "nothing paid");
            Assert.AreEqual(local, p.LocalSaveGems, "the old direct device-balance write is gone");
            Assert.AreEqual(6, data.DailyReward.StreakDay, "streak untouched: still claimable");
            Assert.IsTrue(DailyRewardCalculator.CanClaim(p.LastDailyRewardClaimUtc, now));
            Assert.AreEqual(1, wallet.RefusedLocalGrants);
        }

        [Test]
        public async Task GemBundles_NeedTheServerWallet_OnlyForAServerWalletAccount()
        {
            PlayerProfileService p = Profile();
            var gems = new List<ObjectiveRewardEntry> { new ObjectiveRewardEntry { Kind = ObjectiveRewardKind.Coins, Amount = 100 }, new ObjectiveRewardEntry { Kind = ObjectiveRewardKind.Gems, Amount = 5 } };
            var coinsOnly = new List<ObjectiveRewardEntry> { new ObjectiveRewardEntry { Kind = ObjectiveRewardKind.Coins, Amount = 100 } };
            Assert.IsFalse(RewardBundleGranter.NeedsServerWallet(p, gems), "device economy: unchanged");
            var wallet = new ServerWalletService(new FakeWallet(), p, () => "development");
            p.SetGemAuthority(wallet);
            await wallet.RefreshAsync();
            Assert.IsTrue(RewardBundleGranter.NeedsServerWallet(p, gems));
            Assert.IsFalse(RewardBundleGranter.NeedsServerWallet(p, coinsOnly), "Coins-only bundles keep working");
        }

        [Test]
        public async Task ServerDailyLogin_Day7Gems_InTheWallet_CoinsOnce_StreakMirrored_RepeatChangesNothing()
        {
            PlayerProfileService p = OwnedProfile("owner-1");
            var backend = new FakeWallet { Day7 = true };
            var wallet = new ServerWalletService(backend, p, () => "development");
            p.SetGemAuthority(wallet);
            await wallet.RefreshAsync();
            int coins = p.MetaCurrency, local = p.LocalSaveGems;
            DailyLoginGrantDto g = await wallet.ClaimDailyLoginAsync();
            Assert.IsNotNull(g);
            Assert.IsTrue(p.ApplyServerDailyLogin(g.tx, g.coins, g.streak, new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc)));
            Assert.AreEqual(110, p.Gems, "day-7 Gems came from the server wallet");
            Assert.AreEqual(local, p.LocalSaveGems, "never into the device balance");
            Assert.AreEqual(coins + 150, p.MetaCurrency);
            Assert.AreEqual(7, p.DailyRewardStreakDay);
            DailyLoginGrantDto again = await wallet.ClaimDailyLoginAsync(); // lost answer / second tap / other device
            Assert.AreEqual(g.tx, again.tx);
            Assert.IsFalse(p.ApplyServerDailyLogin(again.tx, again.coins, again.streak, new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc)));
            Assert.AreEqual(coins + 150, p.MetaCurrency, "coins applied once");
            Assert.AreEqual(110, p.Gems);
        }

        private static void ForgetWalletPrefs(string owner)
        {
            PlayerPrefs.DeleteKey("AlienDefense.Wallet.development." + owner);
            PlayerPrefs.DeleteKey("AlienDefense.Wallet.development." + owner + ".pending");
        }

        [Test]
        public async Task LostAnswer_ThenRestart_ChargedSpendIsFoundInTheLedger_DeliveredOnce_NeverResent()
        {
            string owner = "owner-rec-" + Guid.NewGuid().ToString("N").Substring(0, 8);
            try
            {
                PlayerProfileService p = OwnedProfile(owner);
                var backend = new FakeWallet { TransientFailures = 1 };
                var before = new ServerWalletService(backend, p, () => "development");
                p.SetGemAuthority(before);
                await before.RefreshAsync();
                Assert.AreEqual(WalletSpendResult.Offline, await before.SpendAsync("energy_refill"), "charged on the server, answer lost");
                Assert.AreEqual(50, backend.Data.gems);
                before.Dispose(); // app closed

                var after = new ServerWalletService(backend, p, () => "development"); // restart: the pending id comes from storage
                p.SetGemAuthority(after);
                Assert.IsTrue(after.HasPendingSpend("energy_refill"));
                int requests = backend.SpendTxIds.Count;
                Assert.AreEqual(WalletSpendResult.AlreadyApplied, await after.ResolvePendingSpendAsync("energy_refill"), "found in the server ledger -> deliver now");
                Assert.AreEqual(requests, backend.SpendTxIds.Count, "recovery reads the ledger, it never sends the spend again");
                Assert.IsFalse(after.HasPendingSpend("energy_refill"));
                Assert.AreEqual(WalletSpendResult.Refused, await after.ResolvePendingSpendAsync("energy_refill"), "nothing left to deliver twice");
                Assert.AreEqual(50, p.Gems, "charged exactly once");
            }
            finally { ForgetWalletPrefs(owner); }
        }

        [Test]
        public async Task LostRequest_ThenRestart_NotInTheLedger_NothingDelivered_NothingCharged()
        {
            string owner = "owner-rec-" + Guid.NewGuid().ToString("N").Substring(0, 8);
            try
            {
                PlayerProfileService p = OwnedProfile(owner);
                var backend = new FakeWallet { DropNextRequest = true };
                var before = new ServerWalletService(backend, p, () => "development");
                p.SetGemAuthority(before);
                await before.RefreshAsync();
                Assert.AreEqual(WalletSpendResult.Offline, await before.SpendAsync("energy_refill"));
                before.Dispose();
                var after = new ServerWalletService(backend, p, () => "development");
                p.SetGemAuthority(after);
                Assert.AreEqual(WalletSpendResult.Refused, await after.ResolvePendingSpendAsync("energy_refill"), "never charged -> nothing to deliver");
                Assert.AreEqual(100, backend.Data.gems);
                Assert.IsFalse(after.HasPendingSpend("energy_refill"));
            }
            finally { ForgetWalletPrefs(owner); }
        }

        [Test]
        public async Task ConcurrentSpendOfTheSameOperation_SecondIsBusy_ChargedAndDeliverableOnce()
        {
            string owner = "owner-rec-" + Guid.NewGuid().ToString("N").Substring(0, 8);
            try
            {
                PlayerProfileService p = OwnedProfile(owner);
                var backend = new FakeWallet();
                var wallet = new ServerWalletService(backend, p, () => "development");
                p.SetGemAuthority(wallet);
                await wallet.RefreshAsync();
                backend.Gate = new TaskCompletionSource<bool>();
                Task<WalletSpendResult> first = wallet.SpendAsync("energy_refill");
                Assert.AreEqual(WalletSpendResult.Busy, await wallet.SpendAsync("energy_refill"), "a second tap never sends a second request");
                backend.Gate.SetResult(true);
                Assert.AreEqual(WalletSpendResult.Applied, await first);
                Assert.AreEqual(1, backend.SpendTxIds.Count);
                Assert.AreEqual(50, p.Gems);
            }
            finally { ForgetWalletPrefs(owner); }
        }

        private static long Ms(DateTime utc) => (long)(utc - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds;

        [Test]
        public async Task ServerEnergy_LocalChangesRefused_RestoredSaveAndPhoneClockCannotCreateEnergy_EntryChargedOnce()
        {
            string owner = "owner-en-" + Guid.NewGuid().ToString("N").Substring(0, 8);
            try
            {
                PlayerProfileService p = OwnedProfile(owner);
                var energy = new PlayEnergyService(p, 60, 5, 8f);
                DateTime now = DateTime.UtcNow;
                var backend = new FakeWallet();
                backend.Energy = new WalletEnergyDto { authoritative = true, amount = 12, sinceMs = Ms(now), max = 60, regenMs = 8 * 60000, serverNow = Ms(now) };
                backend.Data.energy = backend.Energy;
                var wallet = new ServerWalletService(backend, p, () => "development");
                p.SetGemAuthority(wallet);
                energy.SetAuthority(wallet);
                await wallet.RefreshAsync();
                Assert.IsTrue(energy.IsServerAuthoritative);
                Assert.AreEqual(12, energy.GetCurrent(now));
                Assert.IsFalse(energy.TrySpendForLevel(now), "local entry debit refused");
                Assert.AreEqual(0, energy.AddGiftEnergy(30, now), "local grant refused");
                Assert.AreEqual(0, energy.GetGiftCapacity(now), "device-side energy rewards stay pending at their source");
                p.SetPlayEnergyState(60, now.Ticks); // an old save restored / an edited file with a full bar
                Assert.AreEqual(12, energy.GetCurrent(now), "the device value is ignored");
                Assert.AreEqual(WalletSpendResult.Applied, await wallet.SpendEnergyAsync("campaign_entry"));
                Assert.AreEqual(7, energy.GetCurrent(now));
                Assert.AreEqual(WalletSpendResult.Applied, await wallet.SpendEnergyAsync("campaign_entry"));
                Assert.AreEqual(2, energy.GetCurrent(now));
                // the phone clock moved a day forward: the countdown display may fill, the SERVER still refuses the entry
                Assert.AreEqual(WalletSpendResult.NotEnoughEnergy, await wallet.SpendEnergyAsync("campaign_entry"));
                Assert.AreEqual(2, backend.EnergyCharges, "charged twice for two entries, never for the refused one");
                Assert.IsTrue(wallet.RefusedLocalEnergyChanges >= 2);
            }
            finally { ForgetWalletPrefs(owner); }
        }

        [Test]
        public async Task ServerEnergy_EntryWithLostAnswer_RetriedWithTheSameId_ChargedOnce()
        {
            string owner = "owner-en-" + Guid.NewGuid().ToString("N").Substring(0, 8);
            try
            {
                PlayerProfileService p = OwnedProfile(owner);
                DateTime now = DateTime.UtcNow;
                var backend = new FakeWallet();
                backend.Energy = new WalletEnergyDto { authoritative = true, amount = 20, sinceMs = Ms(now), max = 60, regenMs = 8 * 60000, serverNow = Ms(now) };
                backend.Data.energy = backend.Energy;
                var lossy = new LossyEnergy(backend);
                var wallet = new ServerWalletService(lossy, p, () => "development");
                p.SetGemAuthority(wallet);
                await wallet.RefreshAsync();
                Assert.AreEqual(WalletSpendResult.Offline, await wallet.SpendEnergyAsync("campaign_entry"), "charged, answer lost");
                Assert.AreEqual(WalletSpendResult.AlreadyApplied, await wallet.SpendEnergyAsync("campaign_entry"), "same id: the entry is already paid");
                Assert.AreEqual(1, backend.EnergyCharges);
                Assert.AreEqual(15, backend.Energy.amount);
                Assert.AreEqual(lossy.Ids[0], lossy.Ids[1]);
            }
            finally { ForgetWalletPrefs(owner); }
        }

        private sealed class LossyEnergy : IServerWalletBackend
        {
            private readonly FakeWallet _inner;
            private bool _lost;
            public readonly List<string> Ids = new List<string>();
            public LossyEnergy(FakeWallet inner) { _inner = inner; }
            public Task<WalletDataDto> GetAsync() => _inner.GetAsync();
            public Task<WalletSpendDataDto> SpendAsync(string op, string txId) => _inner.SpendAsync(op, txId);
            public Task<DailyLoginDataDto> DailyLoginAsync() => _inner.DailyLoginAsync();

            public async Task<EnergySpendDataDto> EnergySpendAsync(string op, string txId)
            {
                Ids.Add(txId);
                EnergySpendDataDto d = await _inner.EnergySpendAsync(op, txId);
                if (!_lost) { _lost = true; throw new WalletBackendException("qa_answer_lost", true); }
                return d;
            }
        }
    }
}
