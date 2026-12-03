using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace AlienDefense.Online.Social
{
    public enum GiftStatus
    {
        Pending,
        Claimed,
        Expired
    }

    /// <summary>One Friend Energy Gift in the own inbox. Everything here comes from the server.</summary>
    public sealed class EnergyGift
    {
        public string Id;

        /// <summary>Sender's member id while a relationship exists; null otherwise (never shown).</summary>
        public string SenderMemberId;
        public string SenderName;
        public int SenderAvatarId;
        public string SenderFrame;
        public int Amount;
        public GiftStatus Status;
        public DateTime CreatedUtc;
        public DateTime ExpiresUtc;
        public DateTime? ClaimedUtc;
    }

    /// <summary>Today's gift state of the signed-in player (UTC day of the server).</summary>
    public sealed class GiftOverview
    {
        public string Day;
        public DateTime ResetsUtc;

        /// <summary>Server time minus device time when the answer arrived (countdowns use server time).</summary>
        public TimeSpan ServerOffset;
        public int Amount;
        public int MaxSend;
        public int MaxClaim;
        public int MaxEnergy;
        public int ExpiresHours;
        public int ConfigVersion;
        public int SentToday;
        public int ClaimedToday;
        public int EnergyToday;
        public IReadOnlyList<string> SentTo = Array.Empty<string>();
        public IReadOnlyList<string> Eligible = Array.Empty<string>();
        public int Claimable;
        public IReadOnlyList<EnergyGift> Inbox = Array.Empty<EnergyGift>();
        public int TotalSent;
        public int TotalClaimed;
        public DateTime FetchedUtc;

        public int SendsLeft => Math.Max(0, MaxSend - SentToday);
        public int ClaimsLeft => Math.Max(0, MaxClaim - ClaimedToday);
        public int EnergyLeft => Math.Max(0, MaxEnergy - EnergyToday);
    }

    public enum GiftEnergyApply
    {
        Applied,
        AlreadyApplied,

        /// <summary>The loaded save is not this player's (account change in progress): nothing was added.</summary>
        NotOwner
    }

    /// <summary>Where claimed gift energy goes: the device save's play energy, guarded by the save's reward ledger so one
    /// transaction id adds energy once, however often it is replayed (claim answer, recovery, a second device).</summary>
    public interface IGiftEnergySink
    {
        /// <summary>Room left in the energy bar of this player's save; -1 when the loaded save belongs to somebody else;
        /// GiftService.ServerManagedEnergy (-2) when the play energy is server-managed.</summary>
        int FreeCapacity(string playerId);

        GiftEnergyApply ApplyOnce(string playerId, string transactionId, int amount);
    }

    public readonly struct GiftSendResult
    {
        public GiftSendResult(SocialErrorCode error, string reason, int sent, IReadOnlyList<KeyValuePair<string, string>> refused)
        {
            Error = error;
            Reason = reason;
            Sent = sent;
            Refused = refused ?? Array.Empty<KeyValuePair<string, string>>();
        }

        public SocialErrorCode Error { get; }
        public string Reason { get; }
        public int Sent { get; }

        /// <summary>member id -> server reason key.</summary>
        public IReadOnlyList<KeyValuePair<string, string>> Refused { get; }
        public bool Succeeded => Error == SocialErrorCode.None;
    }

    public readonly struct GiftClaimResult
    {
        public GiftClaimResult(SocialErrorCode error, string reason, int energy, int gifts)
        {
            Error = error;
            Reason = reason;
            Energy = energy;
            Gifts = gifts;
        }

        public SocialErrorCode Error { get; }
        public string Reason { get; }
        public int Energy { get; }
        public int Gifts { get; }
        public bool Succeeded => Error == SocialErrorCode.None;
    }

    /// <summary>FRIEND ENERGY GIFTS on the client. The server decides amounts, limits, expiry and eligibility; this keeps
    /// the last answer for the screens and the badge, and turns a confirmed claim into energy exactly once:
    /// claim (server records it as pending) -> IGiftEnergySink.ApplyOnce(transaction id) -> gift_ack. A claim whose energy
    /// was never added (app closed, account changing) comes back in the next overview and is applied then (recovery).
    /// Session-bound like every social service: an account change drops everything.</summary>
    public sealed class GiftService : IDisposable
    {
        public const float MinRefreshSeconds = 15f;

        /// <summary>IGiftEnergySink.FreeCapacity answer when the play energy is server-managed (not "full", not "not owner").</summary>
        public const int ServerManagedEnergy = -2;

        private readonly SocialGateway _gateway;
        private readonly SocialSessionCoordinator _sessions;
        private readonly IGiftEnergySink _sink;
        private readonly Action<string> _log;
        private DateTime _lastRefresh;
        private bool _baseline;
        private bool _recovering;

        public GiftService(SocialGateway gateway, SocialSessionCoordinator sessions, IGiftEnergySink sink, Action<string> log = null)
        {
            _gateway = gateway;
            _sessions = sessions;
            _sink = sink;
            _log = log;
            _sessions.SessionChanged += HandleSession;
        }

        /// <summary>Null until the server answered in this session.</summary>
        public GiftOverview Overview { get; private set; }

        /// <summary>Claimable gifts; null = unknown (no badge).</summary>
        public int? Claimable => Overview != null ? Overview.Claimable : (int?)null;

        public SocialErrorCode LastError { get; private set; }
        public bool IsBusy { get; private set; }

        /// <summary>Lifetime gifts sent (server count); null = unknown.</summary>
        public int? TotalSent => Overview != null ? Overview.TotalSent : (int?)null;

        public event Action Changed;

        /// <summary>New claimable gifts arrived since the previous answer of this session (not raised by the first load).</summary>
        public event Action<int> GiftsArrived;

        /// <summary>Energy added to the save (a claim or a recovered claim).</summary>
        public event Action<int> EnergyReceived;

        public DateTime ServerNow => _gateway.UtcNow + (Overview != null ? Overview.ServerOffset : TimeSpan.Zero);

        public bool HasSentTo(string memberId) => Overview != null && Contains(Overview.SentTo, memberId);
        public bool IsEligible(string memberId) => Overview != null && Contains(Overview.Eligible, memberId);

        public async Task<SocialResult> RefreshAsync(bool force)
        {
            if (!force && Overview != null && _gateway.UtcNow < _lastRefresh.AddSeconds(MinRefreshSeconds)) return default;
            SocialSession session = _sessions.Current;
            _lastRefresh = _gateway.UtcNow;
            SocialResult<GiftStateDto> r = await _gateway.ReadAsync<GiftStateDto>("gifts", new EmptyPayload(), session.Token);
            if (!session.IsCurrent) return new SocialResult(SocialErrorCode.OperationCancelled, "account_changed");
            LastError = r.Error;
            if (!r.Succeeded)
            {
                Changed?.Invoke();
                return r.WithoutValue;
            }

            Apply(r.Value);
            await RecoverAsync(session, r.Value.pending);
            return default;
        }

        public Task<GiftSendResult> SendAsync(IReadOnlyList<string> memberIds)
        {
            var payload = new GiftSendPayload();
            if (memberIds != null)
            {
                for (int i = 0; i < memberIds.Count; i++)
                {
                    if (!string.IsNullOrEmpty(memberIds[i]) && !payload.targets.Contains(memberIds[i])) payload.targets.Add(memberIds[i]);
                }
            }

            if (payload.targets.Count == 0) return Task.FromResult(new GiftSendResult(SocialErrorCode.RequestNotFound, "invalid_target", 0, null));
            return SendInternalAsync(payload);
        }

        public Task<GiftSendResult> SendAllAsync() => SendInternalAsync(new GiftSendPayload { all = true });

        /// <summary><paramref name="giftIds"/> null = every claimable gift (within today's limits and the bar's room).</summary>
        public async Task<GiftClaimResult> ClaimAsync(IReadOnlyList<string> giftIds)
        {
            if (IsBusy) return new GiftClaimResult(SocialErrorCode.Busy, "busy", 0, 0);
            SocialSession session = _sessions.Current;
            int room = _sink != null ? _sink.FreeCapacity(session.PlayerId) : -1;
            if (room == ServerManagedEnergy) return new GiftClaimResult(SocialErrorCode.GiftEnergyServerManaged, "energy_server_managed", 0, 0);
            if (room < 0) return new GiftClaimResult(SocialErrorCode.OperationCancelled, "account_changed", 0, 0);
            if (room == 0) return new GiftClaimResult(SocialErrorCode.EnergyFull, "energy_full", 0, 0);
            var payload = new GiftClaimPayload { all = giftIds == null, capacity = room };
            if (giftIds != null) payload.giftIds.AddRange(giftIds);
            IsBusy = true;
            Changed?.Invoke();
            try
            {
                SocialResult<GiftClaimDto> r = await _gateway.MutateAsync<GiftClaimDto>("gift_claim", payload);
                if (!session.IsCurrent) return new GiftClaimResult(SocialErrorCode.OperationCancelled, "account_changed", 0, 0);
                LastError = r.Error;
                if (!r.Succeeded)
                {
                    _ = RefreshAsync(true); // show what is true now (expired, claimed elsewhere, limits)
                    return new GiftClaimResult(r.Error, r.Reason, 0, 0);
                }

                GiftClaimDto d = r.Value;
                if (d.state != null) Apply(d.state);
                bool added = await SettleAsync(session, d.tx, d.amount);
                return new GiftClaimResult(SocialErrorCode.None, r.Reason, added ? d.amount : 0, d.claimed != null ? d.claimed.Count : 0);
            }
            finally
            {
                IsBusy = false;
                Changed?.Invoke();
            }
        }

        public void Dispose() => _sessions.SessionChanged -= HandleSession;

        private async Task<GiftSendResult> SendInternalAsync(GiftSendPayload payload)
        {
            if (IsBusy) return new GiftSendResult(SocialErrorCode.Busy, "busy", 0, null);
            SocialSession session = _sessions.Current;
            IsBusy = true;
            Changed?.Invoke();
            try
            {
                SocialResult<GiftSendDto> r = await _gateway.MutateAsync<GiftSendDto>("gift_send", payload);
                if (!session.IsCurrent) return new GiftSendResult(SocialErrorCode.OperationCancelled, "account_changed", 0, null);
                LastError = r.Error;
                if (!r.Succeeded)
                {
                    _ = RefreshAsync(true);
                    return new GiftSendResult(r.Error, r.Reason, 0, null);
                }

                GiftSendDto d = r.Value;
                if (d.state != null) Apply(d.state);
                var refused = new List<KeyValuePair<string, string>>();
                if (d.refused != null)
                {
                    foreach (GiftRefusalDto x in d.refused) refused.Add(new KeyValuePair<string, string>(x.id, x.reason));
                }

                return new GiftSendResult(SocialErrorCode.None, r.Reason, d.sent != null ? d.sent.Count : 0, refused);
            }
            finally
            {
                IsBusy = false;
                Changed?.Invoke();
            }
        }

        /// <summary>Adds the energy of one recorded claim (once, by transaction id) and confirms it to the server.</summary>
        private async Task<bool> SettleAsync(SocialSession session, string tx, int amount)
        {
            if (string.IsNullOrEmpty(tx) || amount <= 0 || _sink == null || !session.IsCurrent) return false;
            GiftEnergyApply applied = _sink.ApplyOnce(session.PlayerId, tx, amount);
            if (applied == GiftEnergyApply.NotOwner) return false; // stays pending on the server: recovered later
            if (applied == GiftEnergyApply.Applied)
            {
                EnergyReceived?.Invoke(amount);
                _log?.Invoke("[Social] gift energy +" + amount + " applied.");
            }

            var ack = new GiftAckPayload();
            ack.txIds.Add(tx);
            SocialResult<GiftAckDto> r = await _gateway.MutateAsync<GiftAckDto>("gift_ack", ack);
            if (!r.Succeeded && r.Error != SocialErrorCode.OperationCancelled) _log?.Invoke("[Social] gift acknowledgement deferred (" + r.Error + ").");
            return applied == GiftEnergyApply.Applied;
        }

        private async Task RecoverAsync(SocialSession session, List<GiftTxDto> pending)
        {
            if (_recovering || pending == null || pending.Count == 0) return;
            _recovering = true;
            try
            {
                foreach (GiftTxDto t in pending)
                {
                    if (!session.IsCurrent) return;
                    await SettleAsync(session, t.tx, t.amount);
                }
            }
            finally
            {
                _recovering = false;
            }
        }

        private void Apply(GiftStateDto d)
        {
            DateTime now = _gateway.UtcNow;
            DateTime? server = SocialWire.Time(d.serverTime);
            GiftConfigDto c = d.config ?? new GiftConfigDto();
            var inbox = new List<EnergyGift>(d.inbox != null ? d.inbox.Count : 0);
            if (d.inbox != null)
            {
                foreach (GiftDto g in d.inbox)
                {
                    if (g == null || string.IsNullOrEmpty(g.id)) continue;
                    inbox.Add(new EnergyGift
                    {
                        Id = g.id,
                        SenderMemberId = string.IsNullOrEmpty(g.from) ? null : g.from,
                        SenderName = string.IsNullOrEmpty(g.name) ? "Commander" : g.name,
                        SenderAvatarId = g.avatarId,
                        SenderFrame = g.frame ?? string.Empty,
                        Amount = g.amount,
                        Status = g.status == "claimed" ? GiftStatus.Claimed : g.status == "expired" ? GiftStatus.Expired : GiftStatus.Pending,
                        CreatedUtc = SocialWire.Time(g.createdAt) ?? now,
                        ExpiresUtc = SocialWire.Time(g.expiresAt) ?? now,
                        ClaimedUtc = SocialWire.Time(g.claimedAt)
                    });
                }
            }

            int before = Overview != null ? Overview.Claimable : -1;
            Overview = new GiftOverview
            {
                Day = d.day ?? string.Empty,
                ResetsUtc = SocialWire.Time(d.resetsAt) ?? now.Date.AddDays(1),
                ServerOffset = server.HasValue ? server.Value - now : TimeSpan.Zero,
                Amount = c.amount,
                MaxSend = c.maxSend,
                MaxClaim = c.maxClaim,
                MaxEnergy = c.maxEnergy,
                ExpiresHours = c.expiresHours,
                ConfigVersion = c.version,
                SentToday = d.sent,
                ClaimedToday = d.claimed,
                EnergyToday = d.energyToday,
                SentTo = d.sentTo != null ? d.sentTo.ToArray() : Array.Empty<string>(),
                Eligible = d.eligible != null ? d.eligible.ToArray() : Array.Empty<string>(),
                Claimable = Mathf.Max(0, d.claimable),
                Inbox = inbox,
                TotalSent = d.totalSent,
                TotalClaimed = d.totalClaimed,
                FetchedUtc = now
            };
            LastError = SocialErrorCode.None;
            if (_baseline && before >= 0 && Overview.Claimable > before) GiftsArrived?.Invoke(Overview.Claimable - before);
            _baseline = true;
            Changed?.Invoke();
        }

        private static bool Contains(IReadOnlyList<string> list, string id)
        {
            if (list == null || string.IsNullOrEmpty(id)) return false;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == id) return true;
            }

            return false;
        }

        private void HandleSession(SocialSession session)
        {
            Overview = null;
            LastError = SocialErrorCode.None;
            IsBusy = false;
            _baseline = false;
            _recovering = false;
            _lastRefresh = default;
            Changed?.Invoke();
        }
    }
}
