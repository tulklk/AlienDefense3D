using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using AlienDefense.Mail;
using AlienDefense.Meta;
using AlienDefense.Save;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.Tests.EditMode
{
    /// <summary>Galactic Mail Center: states, filters, sorting, claim safety (ledger, approval gate, mock economy, expiry,
    /// invalid attachments), Read &amp; Claim All, delete rules, sanitizer, save validator, online answers (lost answer,
    /// stale account) and the shipped catalog / scene wiring.</summary>
    public class GalacticMailTests
    {
        private const string ItemCatalogPath = "Assets/_Game/Data/Meta/MetaItemCatalog.asset";
        private static readonly DateTime Now = new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);
        private string _dir;
        private readonly List<UnityEngine.Object> _created = new List<UnityEngine.Object>();

        [SetUp]
        public void SetUp() => _dir = Path.Combine(Application.temporaryCachePath, "MailTests_" + Guid.NewGuid().ToString("N"));

        [TearDown]
        public void TearDown()
        {
            foreach (UnityEngine.Object o in _created) if (o != null) UnityEngine.Object.DestroyImmediate(o);
            _created.Clear();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
            if (Directory.Exists(_dir + "_other")) Directory.Delete(_dir + "_other", true);
        }

        private PlayerProfileService Profile()
        {
            var save = new SaveService(new SaveFileRepository(_dir));
            return new PlayerProfileService(save, save.LoadOrCreateDefault(null, "L1"));
        }

        private MailCatalog Catalog(bool approved)
        {
            var c = ScriptableObject.CreateInstance<MailCatalog>();
            var so = new SerializedObject(c);
            so.FindProperty("_localRewardsApproved").boolValue = approved;
            so.ApplyModifiedPropertiesWithoutUndo();
            _created.Add(c);
            return c;
        }

        private sealed class ListSource : IMailSource
        {
            public readonly List<MailMessage> Mails = new List<MailMessage>();
            public void Collect(DateTime utcNow, List<MailMessage> into) => into.AddRange(Mails);
        }

        private static MailMessage M(string id, MailOrigin origin, int hoursAgo, params MailAttachment[] att) => new MailMessage
        {
            MailId = id, Origin = origin, Category = MailCategory.EventRewards, Subject = "S " + id, Body = "Body " + id,
            CreatedAtUtcTicks = Now.AddHours(-hoursAgo).Ticks, DeliverAtUtcTicks = Now.AddHours(-hoursAgo).Ticks,
            Attachments = new List<MailAttachment>(att),
        };

        private static MetaItemCatalog Items() => AssetDatabase.LoadAssetAtPath<MetaItemCatalog>(ItemCatalogPath);

        private MailService Service(PlayerProfileService p, MailCatalog c, ListSource src, IMailRewardSink mock = null, IOnlineMailBackend online = null,
            Func<DateTime> clock = null) =>
            new MailService(p, c, Items(), clock ?? (() => Now), new IMailSource[] { src }, new ProfileMailRewardSink(p), mock ?? new MockMailRewardSink(), online);

        // ------------------------------------------------------------------ states, sorting, filters

        [Test]
        public void Inbox_SortsPinnedPriorityNewest_FiltersAndCounts()
        {
            var src = new ListSource();
            src.Mails.Add(M("old", MailOrigin.Catalog, 48));
            src.Mails.Add(M("new", MailOrigin.Catalog, 1));
            MailMessage pinned = M("pinned", MailOrigin.Catalog, 100);
            pinned.Pinned = true;
            src.Mails.Add(pinned);
            src.Mails.Add(M("gift", MailOrigin.Catalog, 5, new MailAttachment(MailAttachmentType.Gems, 10)));
            src.Mails.Add(M("new", MailOrigin.Catalog, 0)); // duplicate id: first source wins
            MailService mail = Service(Profile(), Catalog(true), src);

            CollectionAssert.AreEqual(new[] { "pinned", "new", "gift", "old" }, Ids(mail, MailFilter.All));
            CollectionAssert.AreEqual(new[] { "gift" }, Ids(mail, MailFilter.Rewards));
            Assert.AreEqual(4, mail.UnreadCount);
            Assert.AreEqual(1, mail.ClaimableCount);
            Assert.IsTrue(mail.NeedsAttention);
            Assert.IsTrue(mail.MarkRead("old"));
            Assert.IsFalse(mail.MarkRead("old"), "read once");
            CollectionAssert.DoesNotContain(Ids(mail, MailFilter.Unread), "old");
            Assert.AreEqual(3, mail.UnreadCount);
        }

        private static List<string> Ids(MailService mail, MailFilter f)
        {
            var list = new List<MailEntry>();
            mail.GetEntries(f, list);
            return list.ConvertAll(e => e.Id);
        }

        [Test]
        public void ReadState_PersistsPerAccount_AndOpeningTheMailboxDoesNotClearTheBadge()
        {
            PlayerProfileService p = Profile();
            var src = new ListSource();
            src.Mails.Add(M("a", MailOrigin.Catalog, 1));
            MailService mail = Service(p, Catalog(true), src);
            mail.Rebuild(); // "open"
            Assert.IsTrue(mail.NeedsAttention, "opening alone keeps the dot");
            mail.MarkRead("a");
            Assert.IsFalse(mail.NeedsAttention);
            Assert.Greater(p.FindMailRecord("a").ReadUtcTicks, 0, "saved in the profile");
            MailService again = Service(p, Catalog(true), src);
            Assert.IsTrue(again.Find("a").IsRead, "a new service (scene reload) sees the saved state");
        }

        // ------------------------------------------------------------------ claims

        [Test]
        public async Task CatalogClaim_PaysOnce_ThroughTheSharedLedger_AndOnlyWhenApproved()
        {
            PlayerProfileService p = Profile();
            var src = new ListSource();
            src.Mails.Add(M("gift", MailOrigin.Catalog, 1, new MailAttachment(MailAttachmentType.Gems, 25), new MailAttachment(MailAttachmentType.Item, 3, "wood")));
            MailService gated = Service(p, Catalog(false), src);
            int gems = p.Gems;
            Assert.AreEqual(MailClaimResult.NotApproved, (await gated.ClaimAsync("gift")).Result, "no real rewards without owner approval");
            Assert.AreEqual(gems, p.Gems);

            MailService mail = Service(p, Catalog(true), src);
            int wood = p.GetItemAmount("wood");
            MailClaimOutcome o = await mail.ClaimAsync("gift");
            Assert.AreEqual(MailClaimResult.Claimed, o.Result);
            Assert.AreEqual(gems + 25, p.Gems);
            Assert.AreEqual(wood + 3, p.GetItemAmount("wood"));
            Assert.AreEqual(2, o.Granted.Count);
            Assert.AreEqual(2, o.GrantedToSave.Count, "real rewards may fly into the TopHUD");
            Assert.AreEqual(MailClaimResult.AlreadyClaimed, (await mail.ClaimAsync("gift")).Result, "second tap pays nothing");
            Assert.AreEqual(gems + 25, p.Gems);
            Assert.IsTrue(mail.Find("gift").IsRead, "claiming implies reading");
            Assert.IsFalse(p.TryRegisterRewardTransaction(MailService.LocalTransactionId("gift")), "the ledger holds the claim id (cross-system dedup)");
        }

        [Test]
        public async Task LedgerAlreadyHoldingTheId_PaysNothing_ButMarksClaimed()
        {
            PlayerProfileService p = Profile();
            Assert.IsTrue(p.TryRegisterRewardTransaction(MailService.LocalTransactionId("dup")), "another system paid under this id");
            var src = new ListSource();
            src.Mails.Add(M("dup", MailOrigin.Catalog, 1, new MailAttachment(MailAttachmentType.Coins, 100)));
            MailService mail = Service(p, Catalog(true), src);
            int coins = p.MetaCurrency;
            Assert.AreEqual(MailClaimResult.AlreadyClaimed, (await mail.ClaimAsync("dup")).Result);
            Assert.AreEqual(coins, p.MetaCurrency);
            Assert.IsTrue(mail.Find("dup").IsClaimed);
        }

        [Test]
        public async Task DevSamples_PayIntoTheMockSink_NeverTheSave()
        {
            PlayerProfileService p = Profile();
            var src = new ListSource();
            src.Mails.Add(M("sample", MailOrigin.DevSample, 1, new MailAttachment(MailAttachmentType.Gems, 999)));
            var mock = new MockMailRewardSink();
            MailService mail = Service(p, Catalog(false), src, mock);
            int gems = p.Gems;
            MailClaimOutcome sample = await mail.ClaimAsync("sample");
            Assert.AreEqual(MailClaimResult.Claimed, sample.Result);
            Assert.AreEqual(0, sample.GrantedToSave.Count, "a dev sample never flies into the real TopHUD bars");
            Assert.AreEqual(gems, p.Gems, "real economy untouched");
            Assert.AreEqual(999, mock.Paid[0].Amount);
            Assert.IsNull(p.FindMailRecord("sample"), "sample state is not written to the save");
        }

        [Test]
        public async Task Expired_Invalid_Undelivered_AndAnnouncement_CannotBeClaimed()
        {
            PlayerProfileService p = Profile();
            var src = new ListSource();
            MailMessage expired = M("expired", MailOrigin.Catalog, 100, new MailAttachment(MailAttachmentType.Gems, 5));
            expired.ExpiresAtUtcTicks = Now.AddHours(-1).Ticks;
            src.Mails.Add(expired);
            src.Mails.Add(M("invalid", MailOrigin.Catalog, 1, new MailAttachment(MailAttachmentType.Item, 1, "no_such_item")));
            src.Mails.Add(M("zero", MailOrigin.Catalog, 1, new MailAttachment(MailAttachmentType.Gems, 0)));
            MailMessage future = M("future", MailOrigin.Catalog, -5, new MailAttachment(MailAttachmentType.Gems, 5));
            src.Mails.Add(future);
            src.Mails.Add(M("ann", MailOrigin.LiveOpsAnnouncement, 1));
            MailService mail = Service(p, Catalog(true), src);
            int gems = p.Gems;
            Assert.AreEqual(MailClaimResult.Expired, (await mail.ClaimAsync("expired")).Result);
            Assert.IsTrue(mail.Find("expired").IsExpired);
            Assert.AreEqual(MailClaimResult.InvalidAttachment, (await mail.ClaimAsync("invalid")).Result);
            Assert.AreEqual(MailClaimResult.InvalidAttachment, (await mail.ClaimAsync("zero")).Result);
            Assert.AreEqual(MailClaimResult.NotDelivered, (await mail.ClaimAsync("future")).Result);
            Assert.AreEqual(MailClaimResult.NothingToClaim, (await mail.ClaimAsync("ann")).Result);
            Assert.AreEqual(MailClaimResult.NotFound, (await mail.ClaimAsync("missing")).Result);
            Assert.AreEqual(gems, p.Gems);
        }

        [Test]
        public async Task ExpiryFollowsTheClock_WhileTheMailIsOpen()
        {
            DateTime clock = Now;
            var src = new ListSource();
            MailMessage m = M("soon", MailOrigin.Catalog, 1, new MailAttachment(MailAttachmentType.Gems, 5));
            m.ExpiresAtUtcTicks = Now.AddMinutes(10).Ticks;
            src.Mails.Add(m);
            MailService mail = Service(Profile(), Catalog(true), src, clock: () => clock);
            Assert.IsTrue(mail.Find("soon").HasClaimableRewards);
            clock = Now.AddMinutes(11);
            Assert.AreEqual(MailClaimResult.Expired, (await mail.ClaimAsync("soon")).Result, "expired while reading");
        }

        [Test]
        public async Task ReadAndClaimAll_ClaimsWholeInbox_MergesRewards_ReportsPartialResults()
        {
            PlayerProfileService p = Profile();
            var src = new ListSource();
            src.Mails.Add(M("a", MailOrigin.Catalog, 1, new MailAttachment(MailAttachmentType.Gems, 10)));
            src.Mails.Add(M("b", MailOrigin.Catalog, 2, new MailAttachment(MailAttachmentType.Gems, 15), new MailAttachment(MailAttachmentType.Coins, 50)));
            src.Mails.Add(M("bad", MailOrigin.Catalog, 3, new MailAttachment(MailAttachmentType.Item, 1, "no_such_item")));
            src.Mails.Add(M("note", MailOrigin.Catalog, 4));
            MailService mail = Service(p, Catalog(true), src);
            int gems = p.Gems;
            MailClaimAllOutcome all = await mail.ReadAndClaimAllAsync();
            Assert.AreEqual(2, all.Claimed);
            Assert.AreEqual(1, all.Failed, "the invalid mail is reported, not hidden");
            Assert.IsFalse(all.AllSucceeded);
            Assert.AreEqual(4, all.MarkedRead);
            Assert.AreEqual(gems + 25, p.Gems);
            MailAttachment mergedGems = all.Granted.Find(x => x.Type == MailAttachmentType.Gems);
            Assert.AreEqual(25, mergedGems.Amount, "summary merges by attachment");
            Assert.AreEqual(0, mail.UnreadCount);
            MailClaimAllOutcome again = await mail.ReadAndClaimAllAsync();
            Assert.AreEqual(0, again.Claimed);
            Assert.AreEqual(gems + 25, p.Gems, "no double grant");
        }

        // ------------------------------------------------------------------ delete

        [Test]
        public async Task Delete_KeepsUnreadAndUnclaimed_TombstonesSurviveResync()
        {
            PlayerProfileService p = Profile();
            var src = new ListSource();
            src.Mails.Add(M("gift", MailOrigin.Catalog, 1, new MailAttachment(MailAttachmentType.Gems, 5)));
            src.Mails.Add(M("readNote", MailOrigin.Catalog, 2));
            src.Mails.Add(M("unreadNote", MailOrigin.Catalog, 3));
            MailService mail = Service(p, Catalog(true), src);
            mail.MarkRead("gift");
            mail.MarkRead("readNote");
            Assert.IsFalse(mail.Delete("gift"), "unclaimed reward cannot be deleted");
            Assert.AreEqual(1, mail.CountDeletableRead());
            Assert.AreEqual(1, mail.DeleteAllRead(), "only the read note");
            Assert.IsNotNull(mail.Find("unreadNote"));
            Assert.IsNotNull(mail.Find("gift"));
            await mail.ClaimAsync("gift");
            Assert.IsTrue(mail.Delete("gift"), "claimed mail can go");
            mail.Rebuild();
            Assert.IsNull(mail.Find("gift"), "tombstone: does not come back on the next sync");
            Assert.IsNull(mail.Find("readNote"));
        }

        // ------------------------------------------------------------------ online

        private sealed class FakeOnline : IOnlineMailBackend
        {
            public MailInboxDataDto Inbox = new MailInboxDataDto();
            public bool ClaimThrowsTransient;
            public int Claims, Acks;
            public Func<Task> BeforeInboxAnswer;

            public async Task<MailInboxDataDto> FetchAsync()
            {
                if (BeforeInboxAnswer != null) await BeforeInboxAnswer();
                return Inbox;
            }

            public Task<MailClaimDataDto> ClaimAsync(string mailId)
            {
                Claims++;
                if (ClaimThrowsTransient) throw new MailBackendException("service_unavailable", true);
                MailGrantDto g = Grant(mailId);
                Inbox.pending.Add(g);
                return Task.FromResult(new MailClaimDataDto { hasGrant = true, grant = g });
            }

            public static MailGrantDto Grant(string mailId) => new MailGrantDto
            {
                tx = "mail:" + mailId.GetHashCode().ToString("x8").PadLeft(16, '0'), mailId = mailId,
                att = new List<MailAttachmentDto> { new MailAttachmentDto { t = 1, n = 40 } },
            };

            public Task MarkReadAsync(IReadOnlyList<string> ids) => Task.CompletedTask;
            public Task<int> DeleteAsync(IReadOnlyList<string> ids) => Task.FromResult(ids.Count);

            public Task AckAsync(IReadOnlyList<string> txs)
            {
                Acks++;
                Inbox.pending.RemoveAll(g => System.Linq.Enumerable.Contains(txs, g.tx));
                return Task.CompletedTask;
            }
        }

        private static MailDto ServerMail(string id) => new MailDto
        {
            id = id, cat = 9, subject = "Ranking reward", body = "You placed in the top 100.", deliverAt = 1,
            att = new List<MailAttachmentDto> { new MailAttachmentDto { t = 1, n = 40 } },
        };

        [Test]
        public async Task OnlineClaim_LostAnswer_StaysPending_ThenTheRefreshPaysOnce()
        {
            PlayerProfileService p = Profile();
            var online = new FakeOnline { ClaimThrowsTransient = true };
            online.Inbox.mails.Add(ServerMail("rank1"));
            MailService mail = Service(p, Catalog(false), new ListSource(), online: online);
            await mail.RefreshOnlineAsync();
            Assert.AreEqual(MailSyncStatus.Ready, mail.SyncStatus);
            int gems = p.Gems;
            Assert.AreEqual(MailClaimResult.Pending, (await mail.ClaimAsync("rank1")).Result, "unknown outcome: no second transaction");
            Assert.IsTrue(mail.Find("rank1").IsPending);
            Assert.IsFalse(mail.Delete("rank1"), "pending mail cannot be deleted");
            Assert.AreEqual(gems, p.Gems);

            // the server actually recorded the claim: the next inbox carries the grant twice (worst case)
            online.Inbox.pending.Add(FakeOnline.Grant("rank1"));
            online.Inbox.pending.Add(FakeOnline.Grant("rank1"));
            online.Inbox.states.Add(new MailStateDto { id = "rank1", claim = 2, tx = FakeOnline.Grant("rank1").tx });
            await mail.RefreshOnlineAsync();
            Assert.AreEqual(gems + 40, p.Gems, "paid exactly once");
            Assert.IsTrue(mail.Find("rank1").IsClaimed);
            Assert.AreEqual(0, online.Inbox.pending.Count, "acknowledged");
        }

        [Test]
        public async Task OnlineAnswerOfAPreviousAccount_IsDropped()
        {
            PlayerProfileService p = Profile();
            var online = new FakeOnline();
            online.Inbox.mails.Add(ServerMail("rank1"));
            online.Inbox.pending.Add(FakeOnline.Grant("rank1"));
            MailService mail = Service(p, Catalog(false), new ListSource(), online: online);
            int gems = p.Gems;
            online.BeforeInboxAnswer = () =>
            {
                var other = new SaveService(new SaveFileRepository(_dir + "_other"));
                p.ReplaceAccountProfile(other, other.LoadOrCreateDefault(null, "L1")); // account switch while the request flies
                return Task.CompletedTask;
            };
            await mail.RefreshOnlineAsync();
            Assert.AreEqual(gems, p.Gems, "a stale answer never pays into the new account");
        }

        // ------------------------------------------------------------------ Mail 2.0: energy, source entitlements

        [Test]
        public async Task PlayEnergy_IsClaimedOnlyWhenItFits_NeverLost()
        {
            PlayerProfileService p = Profile();
            var energy = new AlienDefense.Economy.PlayEnergyService(p, 60, 5, 6f); // a fresh profile starts full
            var src = new ListSource();
            src.Mails.Add(M("energy", MailOrigin.Catalog, 1, new MailAttachment(MailAttachmentType.PlayEnergy, 30)));
            var mail = new MailService(p, Catalog(true), Items(), () => DateTime.UtcNow, new IMailSource[] { src },
                new ProfileMailRewardSink(p, energy), new MockMailRewardSink());
            Assert.AreEqual(MailClaimResult.EnergyFull, (await mail.ClaimAsync("energy")).Result, "full bar: refused, the reward stays");
            Assert.IsTrue(mail.Find("energy").HasClaimableRewards);
            Assert.IsTrue(energy.TrySpend(30, DateTime.UtcNow)); // TrySpend charges at most 30 per call
            Assert.AreEqual(MailClaimResult.Claimed, (await mail.ClaimAsync("energy")).Result);
            Assert.AreEqual(60, energy.GetCurrent(DateTime.UtcNow), "30 room, 30 claimed");
        }

        [Test]
        public async Task ServerGrant_WithASourceEntitlement_IsDedupedByTheSharedLedger()
        {
            PlayerProfileService p = Profile();
            const string eventTx = "ev_00000000000000aa";
            Assert.IsTrue(p.TryRegisterRewardTransaction(eventTx), "the event already paid this entitlement directly");
            var online = new FakeOnline();
            online.Inbox.mails.Add(ServerMail("ev_mail"));
            online.Inbox.pending.Add(new MailGrantDto { tx = eventTx, mailId = "ev_mail", att = new List<MailAttachmentDto> { new MailAttachmentDto { t = 1, n = 40 } } });
            MailService mail = Service(p, Catalog(false), new ListSource(), online: online);
            int gems = p.Gems;
            await mail.RefreshOnlineAsync();
            Assert.AreEqual(gems, p.Gems, "never paid twice across systems");
            Assert.AreEqual(0, online.Inbox.pending.Count, "already paid: acknowledged");
            Assert.IsTrue(MailService.IsServerTransactionId("gsr:season:1:abc"));
            Assert.IsFalse(MailService.IsServerTransactionId("free:gems"), "unknown prefixes are refused");
        }

        // ------------------------------------------------------------------ Mail 3.0: save-restore recovery (device-bound settled grants)

        [Test]
        public async Task SettledGrant_IsReappliedOnce_OnlyWhenThisDevicesSaveLostIt()
        {
            // device save after claim + ack: the ledger holds the tx -> the settled list changes nothing
            PlayerProfileService p = Profile();
            var online = new FakeOnline();
            online.Inbox.mails.Add(ServerMail("gift3000"));
            MailService mail = Service(p, Catalog(false), new ListSource(), online: online);
            await mail.RefreshOnlineAsync();
            int before = p.Gems;
            Assert.AreEqual(MailClaimResult.Claimed, (await mail.ClaimAsync("gift3000")).Result);
            Assert.AreEqual(before + 40, p.Gems);
            MailGrantDto settled = FakeOnline.Grant("gift3000");
            online.Inbox.settled.Add(settled);
            online.Inbox.states.Add(new MailStateDto { id = "gift3000", claim = 2, tx = settled.tx });
            await mail.RefreshOnlineAsync();
            Assert.AreEqual(before + 40, p.Gems, "the save still has it: nothing re-applied");

            // the same device restored an OLDER save (no ledger entry, no gems): re-applied exactly once
            var restoredSave = new SaveService(new SaveFileRepository(_dir + "_other"));
            var restored = new PlayerProfileService(restoredSave, restoredSave.LoadOrCreateDefault(null, "L1"));
            MailService again = Service(restored, Catalog(false), new ListSource(), online: online);
            int restoredGems = restored.Gems;
            await again.RefreshOnlineAsync();
            Assert.AreEqual(restoredGems + 40, restored.Gems, "lost reward recovered");
            Assert.IsTrue(restored.HasRewardTransaction(settled.tx));
            await again.RefreshOnlineAsync();
            Assert.AreEqual(restoredGems + 40, restored.Gems, "never twice");
            Assert.AreEqual(0, again.RecoverSettledGrants(online.Inbox.settled));
        }

        [Test]
        public void SettledGrant_WithATrimmableLedgerId_IsNeverReapplied()
        {
            PlayerProfileService p = Profile();
            MailService mail = Service(p, Catalog(false), new ListSource(), online: new FakeOnline());
            int gems = p.Gems;
            var list = new List<MailGrantDto>
            {
                new MailGrantDto { tx = "ev_00000000000000bb", mailId = "ev_mail", att = new List<MailAttachmentDto> { new MailAttachmentDto { t = 1, n = 40 } } },
                new MailGrantDto { tx = "src:cmp:SUP-1:1", mailId = "src_mail", att = new List<MailAttachmentDto> { new MailAttachmentDto { t = 1, n = 40 } } },
                new MailGrantDto { tx = "free:gems", mailId = "x", att = new List<MailAttachmentDto> { new MailAttachmentDto { t = 1, n = 40 } } },
            };
            Assert.AreEqual(0, mail.RecoverSettledGrants(list), "ev_ / src: ids are trimmed from the ledger: 'missing' could mean 'trimmed'");
            Assert.AreEqual(gems, p.Gems);
        }

        private sealed class CountingSocialBackend : AlienDefense.Online.Social.ISocialBackend
        {
            public int Calls;
            public Task<AlienDefense.Online.Social.SocialAnswer> CallAsync(string action, string payloadJson)
            {
                Calls++;
                return Task.FromResult(new AlienDefense.Online.Social.SocialAnswer { status = "ok", dataJson = "{}" });
            }
        }

        [Test]
        public void OnlineBackend_SendsNothing_UntilTheSessionRunsInTheMailEnvironment()
        {
            var social = new CountingSocialBackend();
            bool ready = false;
            var backend = new GalacticMailBackend(social, () => "device-test-0001", () => ready);
            var ex = Assert.ThrowsAsync<MailBackendException>(async () => await backend.FetchAsync());
            Assert.IsTrue(ex.Transient, "treated as offline, retried on the next sync");
            Assert.AreEqual(0, social.Calls, "a session of another environment never calls the mail backend");
            ready = true;
            Assert.DoesNotThrowAsync(async () => await backend.FetchAsync());
            Assert.AreEqual(1, social.Calls);
        }

        // ------------------------------------------------------------------ content + save

        [Test]
        public void Sanitizer_KeepsSafeFormatting_EscapesEverythingElse()
        {
            string s = MailContentSanitizer.Body("<b>Hi</b> <color=#FFD24A>gold</color> <link=\"x\">l</link> <sprite=0> <font=\"Evil\">f</font> <size=150%>big</size> <size=900%>huge</size> a<b");
            StringAssert.Contains("<b>Hi</b>", s);
            StringAssert.Contains("<color=#FFD24A>gold</color>", s);
            StringAssert.Contains("<size=150%>big</size>", s);
            StringAssert.DoesNotContain("<link", s);
            StringAssert.DoesNotContain("<sprite", s);
            StringAssert.DoesNotContain("<font", s);
            StringAssert.DoesNotContain("<size=900%>", s);
            Assert.AreEqual("A ‹b› x", MailContentSanitizer.Plain("A <b> x", 80), "single-line fields carry no tags");
            Assert.LessOrEqual(MailContentSanitizer.Body(new string('x', 20000)).Length, MailContentSanitizer.MaxBodyLength);
        }

        [Test]
        public void SaveValidator_AddsMailToLegacySaves_AndDropsBrokenRecords()
        {
            var data = new PlayerProfileSaveData { SaveVersion = 12, Mail = null };
            SaveValidator.ValidateAndRepair(data);
            Assert.IsNotNull(data.Mail);
            Assert.IsNotNull(data.Mail.Records);
            data.Mail.Records.Add(null);
            data.Mail.Records.Add(new MailRecipientSaveData { MailId = " " });
            data.Mail.Records.Add(new MailRecipientSaveData { MailId = "ok" });
            SaveValidator.ValidateAndRepair(data);
            Assert.AreEqual(1, data.Mail.Records.Count);
            Assert.IsTrue(PlayerProfileService.IsPermanentRewardTransaction("mail:abc"), "mail claim ids are never trimmed from the ledger");
        }

        // ------------------------------------------------------------------ shipped data

        [Test]
        public void ShippedCatalog_RealMailHasNoUnapprovedRewards_SamplesAreIsolated_EveryAttachmentResolves()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<MailCatalog>("Assets/_Game/Data/Mail/MailCatalog.asset");
            Assert.IsNotNull(catalog, "menu: AlienDefense/LiveOps/Build Galactic Mail Center");
            Assert.IsFalse(catalog.LocalRewardsApproved, "bundled reward mail needs owner approval");
            Assert.IsFalse(catalog.IsOnlineEnabledFor("production"), "galactic_mail is not deployed / approved");
            var meta = AssetDatabase.LoadAssetAtPath<MetaContentCatalog>("Assets/_Game/Data/Meta/MetaContentCatalog.asset");
            Assert.AreSame(catalog, meta.Mail);
            var validator = new MailAttachmentValidator(Items(), catalog.MaxCurrencyPerAttachment);
            var ids = new HashSet<string>();
            foreach (MailDefinition d in catalog.Mails)
            {
                Assert.IsTrue(ids.Add(d.MailId), "unique id " + d.MailId);
                Assert.IsTrue(MailDefinition.TryParseUtc(d.DeliverAtUtcText, out _) && MailDefinition.TryParseUtc(d.ExpiresAtUtcText, out _), d.MailId + " dates");
                if (!d.IsDevSample) Assert.AreEqual(0, d.Attachments.Count, d.MailId + ": real mail carries no unapproved reward");
                else if (d.MailId != "dev_sample_invalid") Assert.IsNull(validator.Validate(d.Attachments), d.MailId);
            }

            Assert.IsNotNull(validator.Validate(new[] { new MailAttachment(MailAttachmentType.Item, 1, "qa_unknown_item") }), "the QA sample stays invalid");
            Assert.IsNotNull(catalog.GetIcon(MailCategory.RankingRewards));
            Assert.IsNotNull(catalog.GetBanner(new MailMessage { Category = MailCategory.Maintenance }));
        }
    }
}
