using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AlienDefense.Meta;
using AlienDefense.Save;
using UnityEngine;

namespace AlienDefense.Mail
{
    public enum MailSyncStatus
    {
        /// <summary>Local mail only (online mail is not enabled for this environment).</summary>
        LocalOnly = 0,
        Loading = 1,
        Ready = 2,
        Offline = 3,
    }

    /// <summary>Galactic Mail Center rules: joins mail content (catalog, LiveOps announcements, galactic_mail server, dev samples)
    /// with this account's state, and owns read / claim / delete / expiry. Built once per scene by ApplicationServices
    /// (no singleton); the UI only calls in and listens to Changed.
    ///
    /// Reward safety:
    /// - every claim pays through IMailRewardSink inside ONE profile batch with the reward-ledger entry and the claim record,
    ///   so a crash can never leave "paid but not claimed" or the reverse on this device;
    /// - the ledger id is deterministic per mail ("mail:" + id, or the server's grant id), so a repeated tap, a retry or a
    ///   re-delivered grant pays nothing the second time - and any other system paying under the same id is deduplicated too;
    /// - server mail is claimed by the server (galactic_mail.js); the device only applies the server's grant once and
    ///   acknowledges it. A claim whose answer was lost stays Pending and is resolved by the next inbox refresh;
    /// - bundled catalog mail pays real rewards only when MailCatalog.LocalRewardsApproved; development samples pay into a
    ///   mock sink that never touches the save.</summary>
    public sealed class MailService
    {
        private readonly PlayerProfileService _profile;
        private readonly MailCatalog _catalog;
        private readonly Func<DateTime> _utcNow;
        private readonly List<IMailSource> _sources = new List<IMailSource>();
        private readonly IMailRewardSink _realSink;
        private readonly IMailRewardSink _mockSink;
        private readonly IOnlineMailBackend _online;
        private readonly MailAttachmentValidator _validator;

        private readonly List<MailEntry> _entries = new List<MailEntry>();
        private readonly List<MailMessage> _scratch = new List<MailMessage>();
        private readonly Dictionary<string, MailMessage> _serverMail = new Dictionary<string, MailMessage>();
        private readonly Dictionary<string, MailRecipientSaveData> _sampleState = new Dictionary<string, MailRecipientSaveData>();
        private readonly HashSet<string> _inFlight = new HashSet<string>();
        private long _serverOffsetTicks;
        private int _generation;

        public event Action Changed;

        public MailSyncStatus SyncStatus { get; private set; }
        public IReadOnlyList<MailEntry> Entries => _entries;
        public MailCatalog Catalog => _catalog;
        public int UnreadCount { get; private set; }
        public int ClaimableCount { get; private set; }

        /// <summary>The red dot: something unread or a reward waiting. Opening the mailbox alone never clears it.</summary>
        public bool NeedsAttention => UnreadCount > 0 || ClaimableCount > 0;

        public bool IsOnline => _online != null;
        public DateTime UtcNow => new DateTime(_utcNow().Ticks + _serverOffsetTicks, DateTimeKind.Utc);

        public MailService(PlayerProfileService profile, MailCatalog catalog, MetaItemCatalog items, Func<DateTime> utcNow,
            IEnumerable<IMailSource> sources, IMailRewardSink realSink, IMailRewardSink mockSink, IOnlineMailBackend online = null)
        {
            _profile = profile ?? throw new ArgumentNullException(nameof(profile));
            _catalog = catalog;
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
            if (sources != null) _sources.AddRange(sources);
            _realSink = realSink;
            _mockSink = mockSink ?? new MockMailRewardSink();
            _online = online;
            _validator = new MailAttachmentValidator(items, catalog != null ? catalog.MaxCurrencyPerAttachment : 1_000_000);
            SyncStatus = online != null ? MailSyncStatus.Loading : MailSyncStatus.LocalOnly;
            _profile.ProfileReplaced += HandleProfileReplaced;
            Rebuild();
        }

        public void Dispose()
        {
            _profile.ProfileReplaced -= HandleProfileReplaced;
        }

        // ------------------------------------------------------------------ queries

        public MailEntry Find(string mailId)
        {
            for (int i = 0; i < _entries.Count; i++)
            {
                if (_entries[i].Id == mailId) return _entries[i];
            }

            return null;
        }

        /// <summary>Entries in display order (pinned, priority, newest) that match the filter.</summary>
        public void GetEntries(MailFilter filter, List<MailEntry> into)
        {
            into.Clear();
            foreach (MailEntry e in _entries)
            {
                if (filter == MailFilter.Unread && e.IsRead) continue;
                if (filter == MailFilter.Rewards && !e.HasRewards) continue;
                into.Add(e);
            }
        }

        /// <summary>Null when every attachment of the mail can be paid by the current economy.</summary>
        public string ValidateAttachments(MailMessage message) => _validator.Validate(message?.Attachments);

        // ------------------------------------------------------------------ build

        /// <summary>Re-collects local sources and re-applies state (cheap; call on open, resume, after LiveOps config).</summary>
        public void Rebuild()
        {
            DateTime now = UtcNow;
            _scratch.Clear();
            foreach (IMailSource s in _sources)
            {
                try
                {
                    s.Collect(now, _scratch);
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[MailService] a mail source failed: " + e.GetType().Name);
                }
            }

            _scratch.AddRange(_serverMail.Values);
            _entries.Clear();
            var seen = new HashSet<string>();
            foreach (MailMessage m in _scratch)
            {
                if (m == null || string.IsNullOrWhiteSpace(m.MailId) || !seen.Add(m.MailId))
                {
                    continue; // first source wins on a duplicate id
                }

                MailRecipientSaveData r = Record(m);
                if (r != null && r.DeletedUtcTicks > 0)
                {
                    continue;
                }

                Sanitize(m);
                _entries.Add(new MailEntry
                {
                    Message = m,
                    IsRead = r != null && r.ReadUtcTicks > 0,
                    ClaimState = r != null ? (MailClaimState)Mathf.Clamp(r.ClaimState, 0, 2) : MailClaimState.None,
                    ClaimedAtUtcTicks = r != null ? r.ClaimedUtcTicks : 0,
                    IsExpired = m.IsExpiredAt(now),
                });
            }

            _entries.Sort(Compare);
            Recount();
            Changed?.Invoke();
        }

        private static int Compare(MailEntry a, MailEntry b)
        {
            int c = b.Message.Pinned.CompareTo(a.Message.Pinned);
            if (c != 0) return c;
            c = b.Message.Priority.CompareTo(a.Message.Priority);
            if (c != 0) return c;
            c = b.Message.SentAtUtc.CompareTo(a.Message.SentAtUtc);
            return c != 0 ? c : string.CompareOrdinal(a.Id, b.Id);
        }

        private void Recount()
        {
            int unread = 0, claimable = 0;
            foreach (MailEntry e in _entries)
            {
                if (!e.IsRead) unread++;
                if (e.HasClaimableRewards) claimable++;
            }

            UnreadCount = unread;
            ClaimableCount = claimable;
        }

        private static void Sanitize(MailMessage m)
        {
            m.Subject = MailContentSanitizer.Plain(m.Subject, MailContentSanitizer.MaxSubjectLength);
            m.PreviewText = MailContentSanitizer.Plain(string.IsNullOrEmpty(m.PreviewText) ? m.Body : m.PreviewText, MailContentSanitizer.MaxPreviewLength);
            m.SenderDisplayName = MailContentSanitizer.Plain(m.SenderDisplayName, 40);
            m.Body = MailContentSanitizer.Body(m.Body);
        }

        // ------------------------------------------------------------------ state store

        private MailRecipientSaveData Record(MailMessage m)
        {
            if (m.Origin == MailOrigin.DevSample)
            {
                return _sampleState.TryGetValue(m.MailId, out MailRecipientSaveData s) ? s : null;
            }

            return _profile.FindMailRecord(m.MailId);
        }

        private MailRecipientSaveData SampleRecord(string id)
        {
            if (!_sampleState.TryGetValue(id, out MailRecipientSaveData s))
            {
                s = new MailRecipientSaveData { MailId = id, DeliveredUtcTicks = UtcNow.Ticks };
                _sampleState[id] = s;
            }

            return s;
        }

        private void StoreRead(MailEntry e, DateTime now)
        {
            if (e.Message.Origin == MailOrigin.DevSample) SampleRecord(e.Id).ReadUtcTicks = now.Ticks;
            else _profile.MarkMailRead(e.Id, now);
        }

        private void StoreClaim(MailEntry e, MailClaimState state, string tx, DateTime now)
        {
            if (e.Message.Origin == MailOrigin.DevSample)
            {
                MailRecipientSaveData s = SampleRecord(e.Id);
                s.ClaimState = (int)state;
                s.ClaimTransactionId = tx;
                if (state == MailClaimState.Claimed) s.ClaimedUtcTicks = s.ReadUtcTicks = now.Ticks;
            }
            else
            {
                _profile.SetMailClaimState(e.Id, (int)state, tx, now);
            }
        }

        private void StoreDelete(MailEntry e, DateTime now)
        {
            if (e.Message.Origin == MailOrigin.DevSample) SampleRecord(e.Id).DeletedUtcTicks = now.Ticks;
            else _profile.MarkMailDeleted(e.Id, now);
        }

        // ------------------------------------------------------------------ read

        public bool MarkRead(string mailId)
        {
            MailEntry e = Find(mailId);
            if (e == null || e.IsRead)
            {
                return false;
            }

            StoreRead(e, UtcNow);
            e.IsRead = true;
            if (e.Message.Origin == MailOrigin.Server && _online != null)
            {
                _ = SendQuietly(() => _online.MarkReadAsync(new[] { mailId })); // the server copy follows; local state is already right
            }

            Recount();
            Changed?.Invoke();
            return true;
        }

        // ------------------------------------------------------------------ claim

        public static string LocalTransactionId(string mailId) => "mail:" + mailId;

        /// <summary>Grant ids the server may hand out: its own "mail:" ids or a source entitlement of another system
        /// ("ev_" events, "gsr:" season rewards, "src:" other sources) - the shared ledger then dedups across systems.</summary>
        public static bool IsServerTransactionId(string tx) =>
            !string.IsNullOrEmpty(tx) && tx.Length <= 96 &&
            (tx.StartsWith("mail:", StringComparison.Ordinal) || tx.StartsWith("ev_", StringComparison.Ordinal) ||
             tx.StartsWith("gsr:", StringComparison.Ordinal) || tx.StartsWith("src:", StringComparison.Ordinal));

        /// <summary>Claims one mail. Local mail completes synchronously; server mail awaits the authoritative answer.</summary>
        public async Task<MailClaimOutcome> ClaimAsync(string mailId)
        {
            var outcome = new MailClaimOutcome { MailId = mailId };
            MailEntry e = Find(mailId);
            outcome.Result = Precheck(e);
            if (outcome.Result != MailClaimResult.Claimed)
            {
                return outcome;
            }

            if (!_inFlight.Add(mailId))
            {
                outcome.Result = MailClaimResult.Pending; // a second tap while the first claim runs
                return outcome;
            }

            try
            {
                if (e.Message.Origin == MailOrigin.Server)
                {
                    await ClaimOnlineAsync(e, outcome);
                }
                else
                {
                    ClaimLocal(e, outcome);
                }
            }
            finally
            {
                _inFlight.Remove(mailId);
            }

            Recount();
            Changed?.Invoke();
            return outcome;
        }

        private MailClaimResult Precheck(MailEntry e)
        {
            if (e == null) return MailClaimResult.NotFound;
            if (!e.HasRewards) return MailClaimResult.NothingToClaim;
            if (e.IsClaimed) return MailClaimResult.AlreadyClaimed;
            if (e.IsPending && e.Message.Origin != MailOrigin.Server) return MailClaimResult.Pending;
            if (e.Message.IsExpiredAt(UtcNow)) return MailClaimResult.Expired;
            if (!e.Message.IsDeliveredAt(UtcNow)) return MailClaimResult.NotDelivered;
            if (_validator.Validate(e.Message.Attachments) != null) return MailClaimResult.InvalidAttachment;
            if (e.Message.Origin == MailOrigin.LiveOpsAnnouncement) return MailClaimResult.NothingToClaim;
            if (e.Message.Origin == MailOrigin.Catalog && (_catalog == null || !_catalog.LocalRewardsApproved)) return MailClaimResult.NotApproved;
            if (e.Message.Origin == MailOrigin.Catalog && _realSink == null) return MailClaimResult.Failed;
            if (e.Message.Origin == MailOrigin.Server && _online == null) return MailClaimResult.Offline;
            IMailRewardSink sink = e.Message.Origin == MailOrigin.DevSample ? _mockSink : _realSink;
            if (sink != null && !sink.Fits(e.Message.Attachments)) return MailClaimResult.EnergyFull;
            if (_profile.SavesSuspended) return MailClaimResult.WrongAccount; // account switch in progress
            return MailClaimResult.Claimed;
        }

        private void ClaimLocal(MailEntry e, MailClaimOutcome outcome)
        {
            DateTime now = UtcNow;
            string tx = LocalTransactionId(e.Id);
            IMailRewardSink sink = e.Message.Origin == MailOrigin.DevSample ? _mockSink : _realSink;
            bool paid;
            _profile.BeginBatch();
            try
            {
                paid = sink.TryApply(tx, e.Message.Attachments);
                StoreClaim(e, MailClaimState.Claimed, tx, now); // same batch: ledger + rewards + claim save together
            }
            finally
            {
                _profile.EndBatch();
            }

            e.ClaimState = MailClaimState.Claimed;
            e.IsRead = true;
            e.ClaimedAtUtcTicks = now.Ticks;
            if (paid)
            {
                outcome.Granted.AddRange(e.Message.Attachments);
                if (sink == _realSink) outcome.GrantedToSave.AddRange(e.Message.Attachments); // dev samples never fly
                outcome.Result = MailClaimResult.Claimed;
            }
            else
            {
                outcome.Result = MailClaimResult.AlreadyClaimed; // the ledger already held this id: nothing paid twice
            }
        }

        private async Task ClaimOnlineAsync(MailEntry e, MailClaimOutcome outcome)
        {
            string owner = _profile.OwnerPlayerId;
            int generation = _generation;
            StoreClaim(e, MailClaimState.Pending, null, UtcNow); // survives an app kill: resolved by the next inbox refresh
            e.ClaimState = MailClaimState.Pending;
            Changed?.Invoke();
            MailClaimDataDto answer;
            try
            {
                answer = await _online.ClaimAsync(e.Id);
            }
            catch (MailBackendException ex)
            {
                if (ex.Transient)
                {
                    outcome.Result = MailClaimResult.Pending; // outcome unknown: keep Pending, never start a second transaction
                    return;
                }

                // refused for good (expired on server time, not yours, already claimed elsewhere without a grant...)
                if (ex.Reason == "other_device")
                {
                    outcome.Result = MailClaimResult.Pending; // claimed on another device: that device finishes the grant
                    return;
                }

                StoreClaim(e, ex.Reason == "already_claimed" ? MailClaimState.Claimed : MailClaimState.None, null, UtcNow);
                e.ClaimState = ex.Reason == "already_claimed" ? MailClaimState.Claimed : MailClaimState.None;
                outcome.Result = ex.Reason == "expired" ? MailClaimResult.Expired
                    : ex.Reason == "already_claimed" ? MailClaimResult.AlreadyClaimed : MailClaimResult.Failed;
                return;
            }

            if (generation != _generation || owner != _profile.OwnerPlayerId)
            {
                outcome.Result = MailClaimResult.WrongAccount; // the account changed meanwhile: the grant waits on the server
                return;
            }

            if (answer == null || !answer.hasGrant || answer.grant == null)
            {
                outcome.Result = MailClaimResult.Failed;
                return;
            }

            int grantedBefore = outcome.Granted.Count;
            bool applied = ApplyServerGrant(answer.grant, outcome.Granted);
            if (applied) outcome.GrantedToSave.AddRange(outcome.Granted.GetRange(grantedBefore, outcome.Granted.Count - grantedBefore));
            if (!applied && !_profile.HasRewardTransaction(answer.grant.tx))
            {
                outcome.Result = MailClaimResult.Pending; // recorded on the server but not applied here yet: the refresh retries
                return;
            }

            outcome.Result = MailClaimResult.Claimed;
            e.ClaimState = MailClaimState.Claimed;
            e.IsRead = true;
            await SendQuietly(() => _online.AckAsync(new[] { answer.grant.tx }));
        }

        /// <summary>Server wallet hook (Mail 4.0): receives the authoritative Gems balance + revision the server reported for a
        /// wallet grant. Set by the composition root; null = no server wallet in this build / environment.</summary>
        public Action<int, int> WalletBalanceReported { get; set; }

        /// <summary>Applies one server grant at most once (ledger) and records the claim in the same batch. Gems the server
        /// already paid into the authoritative wallet are NOT added locally: the client only adopts the server balance.</summary>
        private bool ApplyServerGrant(MailGrantDto grant, List<MailAttachment> granted)
        {
            if (grant == null || !IsServerTransactionId(grant.tx))
            {
                return false;
            }

            bool walletPaid = grant.wallet != null && grant.wallet.gems > 0;
            if (walletPaid) WalletBalanceReported?.Invoke(grant.wallet.after, grant.wallet.rev);

            var attachments = new List<MailAttachment>();
            if (grant.att != null)
            {
                foreach (MailAttachmentDto a in grant.att) attachments.Add(GalacticMailBackend.ToAttachment(a));
            }

            if (_validator.Validate(attachments) != null)
            {
                Debug.LogWarning("[MailService] server grant refused by the client validator: " + grant.tx);
                return false;
            }

            if (_profile.GemsAreServerAuthoritative && attachments.Exists(a => a.Type == MailAttachmentType.Gems))
            {
                // the device believes its Gems are server-owned but the server handed Gems to the device: never apply (the
                // local add would be refused and the ledger would then swallow the reward). Stays pending; the wallet resyncs.
                Debug.LogWarning("[MailService] Gems grant for a server wallet arrived as a device grant - kept pending: " + grant.tx);
                return false;
            }

            if (_realSink == null || !_realSink.Fits(attachments))
            {
                return false; // no room (e.g. energy full): NOT acknowledged, the server re-delivers it on the next refresh
            }

            bool paid;
            DateTime now = UtcNow;
            _profile.BeginBatch();
            try
            {
                paid = _realSink.TryApply(grant.tx, attachments);
                _profile.SetMailClaimState(grant.mailId, (int)MailClaimState.Claimed, grant.tx, now);
            }
            finally
            {
                _profile.EndBatch();
            }

            if (paid) granted?.AddRange(attachments);
            if (walletPaid && (paid || _profile.HasRewardTransaction(grant.tx)))
            {
                granted?.Add(new MailAttachment(MailAttachmentType.Gems, grant.wallet.gems)); // server-confirmed: summary + fly
            }

            return paid;
        }

        /// <summary>Marks everything read, then claims every claimable mail of the WHOLE inbox (not only the visible filter),
        /// one at a time in batches, and merges what was paid. A failed mail never hides the others' success.</summary>
        public async Task<MailClaimAllOutcome> ReadAndClaimAllAsync()
        {
            var all = new MailClaimAllOutcome();
            DateTime now = UtcNow;
            var snapshot = new List<MailEntry>(_entries); // mail arriving during the run is not added to it
            var readOnServer = new List<string>();
            foreach (MailEntry e in snapshot)
            {
                if (e.IsRead) continue;
                StoreRead(e, now);
                e.IsRead = true;
                all.MarkedRead++;
                if (e.Message.Origin == MailOrigin.Server) readOnServer.Add(e.Id);
            }

            if (readOnServer.Count > 0 && _online != null)
            {
                await SendQuietly(() => _online.MarkReadAsync(readOnServer));
            }

            int batch = _catalog != null ? _catalog.ClaimAllBatchSize : 10;
            int inBatch = 0;
            foreach (MailEntry e in snapshot)
            {
                if (!e.HasClaimableRewards)
                {
                    if (e.HasRewards && !e.IsClaimed) all.Skipped++;
                    continue;
                }

                MailClaimOutcome o = await ClaimAsync(e.Id);
                all.PerMail.Add(o);
                switch (o.Result)
                {
                    case MailClaimResult.Claimed:
                        all.Claimed++;
                        Merge(all.Granted, o.Granted);
                        Merge(all.GrantedToSave, o.GrantedToSave);
                        break;
                    case MailClaimResult.Pending:
                        all.Pending++;
                        break;
                    case MailClaimResult.NotApproved:
                    case MailClaimResult.Expired:
                    case MailClaimResult.AlreadyClaimed:
                        all.Skipped++;
                        break;
                    default:
                        all.Failed++;
                        break;
                }

                if (++inBatch >= batch)
                {
                    inBatch = 0;
                    await Task.Yield(); // one batch per frame: never hundreds of requests at once
                }
            }

            Recount();
            Changed?.Invoke();
            return all;
        }

        private static void Merge(List<MailAttachment> into, List<MailAttachment> add)
        {
            foreach (MailAttachment a in add)
            {
                int i = into.FindIndex(x => x.Key == a.Key);
                if (i < 0) into.Add(a);
                else into[i] = new MailAttachment(a.Type, into[i].Amount + a.Amount, a.ItemId);
            }
        }

        // ------------------------------------------------------------------ delete

        public bool Delete(string mailId)
        {
            MailEntry e = Find(mailId);
            if (e == null || !e.CanDelete)
            {
                return false;
            }

            StoreDelete(e, UtcNow);
            _entries.Remove(e);
            if (e.Message.Origin == MailOrigin.Server && _online != null)
            {
                _ = SendQuietly(() => _online.DeleteAsync(new[] { mailId }));
            }

            Recount();
            Changed?.Invoke();
            return true;
        }

        /// <summary>Deletes READ mail with nothing left to claim. Unread, unclaimed and pending mail is kept.</summary>
        public int DeleteAllRead()
        {
            DateTime now = UtcNow;
            var server = new List<string>();
            int removed = 0;
            for (int i = _entries.Count - 1; i >= 0; i--)
            {
                MailEntry e = _entries[i];
                if (!e.IsRead || !e.CanDelete) continue;
                StoreDelete(e, now);
                if (e.Message.Origin == MailOrigin.Server) server.Add(e.Id);
                _entries.RemoveAt(i);
                removed++;
            }

            if (server.Count > 0 && _online != null)
            {
                _ = SendQuietly(() => _online.DeleteAsync(server));
            }

            if (removed > 0)
            {
                Recount();
                Changed?.Invoke();
            }

            return removed;
        }

        /// <summary>Read-only: mails a claim would actually pay right now (the same Precheck the claim runs, minus server mail while
        /// offline). Excludes expired, pending, claimed, invalid-attachment and not-approved mail. Inbox-wide (every filter).</summary>
        public int CountClaimableNow()
        {
            int n = 0;
            foreach (MailEntry e in _entries)
            {
                if (!e.HasClaimableRewards) continue;
                if (e.Message.Origin == MailOrigin.Server && SyncStatus == MailSyncStatus.Offline) continue;
                if (Precheck(e) == MailClaimResult.Claimed) n++;
            }

            return n;
        }

        public int CountDeletableRead()
        {
            int n = 0;
            foreach (MailEntry e in _entries)
            {
                if (e.IsRead && e.CanDelete) n++;
            }

            return n;
        }

        // ------------------------------------------------------------------ online sync

        /// <summary>Fetches the server inbox (if online mail is enabled), applies unacknowledged grants once, acknowledges
        /// them and merges server state. Results that arrive after an account switch are dropped.</summary>
        public async Task RefreshOnlineAsync()
        {
            if (_online == null)
            {
                Rebuild();
                return;
            }

            string owner = _profile.OwnerPlayerId;
            int generation = _generation;
            SyncStatus = MailSyncStatus.Loading;
            Changed?.Invoke();
            MailInboxDataDto inbox;
            try
            {
                inbox = await _online.FetchAsync();
            }
            catch (MailBackendException)
            {
                if (generation == _generation)
                {
                    SyncStatus = MailSyncStatus.Offline;
                    Rebuild();
                }

                return;
            }

            if (generation != _generation || owner != _profile.OwnerPlayerId || inbox == null)
            {
                return; // stale answer of another account
            }

            if (inbox.serverNow > 0)
            {
                _serverOffsetTicks = DateTimeOffset.FromUnixTimeMilliseconds(inbox.serverNow).UtcTicks - _utcNow().Ticks;
            }

            _serverMail.Clear();
            if (inbox.mails != null)
            {
                foreach (MailDto d in inbox.mails)
                {
                    if (d != null && !string.IsNullOrWhiteSpace(d.id)) _serverMail[d.id] = GalacticMailBackend.ToMessage(d);
                }
            }

            DateTime now = UtcNow;
            if (inbox.states != null)
            {
                foreach (MailStateDto s in inbox.states)
                {
                    if (s == null || string.IsNullOrEmpty(s.id)) continue;
                    if (s.read > 0) _profile.MarkMailRead(s.id, now);
                    if (s.deleted > 0) _profile.MarkMailDeleted(s.id, now);
                    if (s.claim == 2)
                    {
                        MailRecipientSaveData r = _profile.FindMailRecord(s.id);
                        if (r == null || r.ClaimState != 2) _profile.SetMailClaimState(s.id, 2, s.tx, now); // server truth
                    }
                }
            }

            var acked = new List<string>();
            if (inbox.pending != null)
            {
                foreach (MailGrantDto g in inbox.pending)
                {
                    if (g == null || !IsServerTransactionId(g.tx)) continue;
                    bool alreadyPaid = _profile.HasRewardTransaction(g.tx);
                    if (alreadyPaid || ApplyServerGrant(g, null)) acked.Add(g.tx); // paid now or earlier: acknowledge; else keep it pending
                }
            }

            if (acked.Count > 0)
            {
                await SendQuietly(() => _online.AckAsync(acked));
            }

            RecoverSettledGrants(inbox.settled);
            SyncStatus = MailSyncStatus.Ready;
            Rebuild();
        }

        /// <summary>Save-restore recovery: a grant this device already acknowledged but whose PERMANENT ledger id is missing
        /// from the current save (the save was restored to an older copy) is applied once more. Only permanent ids
        /// ("mail:", "gsr:") qualify - trimmed ids ("ev_", "src:") could not tell "lost" from "trimmed". The server returns
        /// only grants bound to this device, so a second device never re-applies them. Returns how many were applied.</summary>
        public int RecoverSettledGrants(IReadOnlyList<MailGrantDto> settled)
        {
            if (settled == null || _realSink == null) return 0;
            int n = 0;
            foreach (MailGrantDto g in settled)
            {
                if (g == null || !IsServerTransactionId(g.tx) || !PlayerProfileService.IsPermanentRewardTransaction(g.tx)) continue;
                if (_profile.HasRewardTransaction(g.tx)) continue; // normal case: the save still has it
                if (ApplyServerGrant(g, null))
                {
                    n++;
                    Debug.Log("[MailService] recovered settled grant " + g.tx + " (the local save did not contain it)");
                }
            }

            return n;
        }

        private static async Task SendQuietly(Func<Task> send)
        {
            try
            {
                await send();
            }
            catch (Exception)
            {
                // best effort: read / delete / ack are retried by the next refresh (the server state is idempotent)
            }
        }

        private void HandleProfileReplaced()
        {
            _generation++; // invalidates every in-flight online answer of the previous account
            _serverMail.Clear();
            _sampleState.Clear();
            _inFlight.Clear();
            _serverOffsetTicks = 0;
            SyncStatus = _online != null ? MailSyncStatus.Loading : MailSyncStatus.LocalOnly;
            Rebuild();
        }
    }
}
