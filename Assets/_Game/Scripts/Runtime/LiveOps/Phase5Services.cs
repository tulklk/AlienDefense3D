using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AlienDefense.Online.Social;
using UnityEngine;

namespace AlienDefense.LiveOps
{
    /// <summary>Phase 5 feature gates (development only; production needs owner approval). Ranked PvP and premium purchases stay OFF in
    /// every environment (client-authoritative combat / no purchase verification) - the server has the same switches.</summary>
    public static class Phase5FeatureGates
    {
        public static bool ClansEnabledFor(string environment) => environment == AlienDefense.Online.UgsEnvironment.Development;
        public static bool ArenaEnabledFor(string environment) => environment == AlienDefense.Online.UgsEnvironment.Development;
        public static bool SeasonPassEnabledFor(string environment) => environment == AlienDefense.Online.UgsEnvironment.Development;
        public const bool RankedPvpEnabled = false;
        public const bool PremiumPassEnabled = false;
        public const bool ClanShopEnabled = false;
    }

    /// <summary>Any Cloud Code module behind the SocialGateway seam ({action, payloadJson} -> {status, reason, dataJson}).</summary>
    public sealed class CloudCodeModuleBackend : ISocialBackend
    {
        private readonly CloudCodeEventsBackend _inner;
        private readonly string _endpoint;

        public CloudCodeModuleBackend(string endpoint)
        {
            _endpoint = endpoint;
            _inner = new CloudCodeEventsBackend(endpoint);
        }

        public Task<SocialAnswer> CallAsync(string action, string payloadJson) => _inner.CallAsync(action, payloadJson);

        public override string ToString() => _endpoint;
    }

    /// <summary>Shared apply + acknowledge of server grants (coins / gems / XP) through the save's transaction ledger.</summary>
    internal static class GrantApplier
    {
        public static async Task<List<GrantDto>> ApplyAsync(SocialGateway gateway, IEventRewardSink sink, string owner, List<GrantDto> grants, Func<List<string>, object> ackPayload)
        {
            var applied = new List<GrantDto>();
            if (grants == null || grants.Count == 0 || sink == null) return applied;
            var ack = new List<string>();
            foreach (GrantDto g in grants)
            {
                EventGrantApply r = sink.ApplyOnce(owner, g);
                if (r == EventGrantApply.NotOwner) continue;
                if (r == EventGrantApply.Applied) applied.Add(g);
                ack.Add(g.tx);
            }

            if (ack.Count > 0) await gateway.MutateAsync<AckDataDto>("ack", ackPayload(ack));
            return applied;
        }
    }

    /// <summary>Client of galactic_clans: my clan (cached 20 s), discovery, membership operations, management (server-enforced
    /// permissions; destructive actions send the typed confirmation word), contributions from settled event sessions, cooperative mission
    /// and Clan Boss claims (server grants applied once + acknowledged), rankings. Never decides permissions or amounts itself.</summary>
    public sealed class ClanService : IDisposable
    {
        public const string Endpoint = "galactic_clans";
        private readonly SocialGateway _gateway;
        private readonly SocialSessionCoordinator _sessions;
        private readonly IEventRewardSink _sink;
        private readonly ServerClock _clock;
        private float _loadedAt = -1000f;

        public ClanService(SocialGateway gateway, SocialSessionCoordinator sessions, IEventRewardSink sink, ServerClock clock)
        {
            _gateway = gateway;
            _sessions = sessions;
            _sink = sink;
            _clock = clock;
            if (_sessions != null) _sessions.SessionChanged += HandleSession;
        }

        public ClanStateDto State { get; private set; }
        public bool IsLoaded => State != null;
        public string LastReason { get; private set; }
        public bool IsEnabled => _gateway != null && _gateway.IsEnabled;
        public event Action Changed;
        public event Action<IReadOnlyList<GrantDto>> GrantsApplied;

        private string Owner => _sessions != null ? _sessions.Current.PlayerId : null;

        public async Task<bool> RefreshAsync(bool force = false)
        {
            if (!IsEnabled) return false;
            if (!force && IsLoaded && Time.realtimeSinceStartup - _loadedAt < 20f) return true;
            SocialResult<ClanStateDto> r = await _gateway.ReadAsync<ClanStateDto>("mine", new EmptyRequest());
            LastReason = r.Reason;
            if (!r.Succeeded) return false;
            Accept(r.Value);
            await ApplyGrantsAsync(r.Value.pending);
            return true;
        }

        private void Accept(ClanStateDto state)
        {
            State = state;
            _loadedAt = Time.realtimeSinceStartup;
            _clock?.Observe(state.serverNow);
            Changed?.Invoke();
        }

        private async Task ApplyGrantsAsync(List<GrantDto> grants)
        {
            List<GrantDto> applied = await GrantApplier.ApplyAsync(_gateway, _sink, Owner, grants, ids => { var a = new AckRequest(); a.txIds.AddRange(ids); return a; });
            if (applied.Count > 0) GrantsApplied?.Invoke(applied);
        }

        /// <summary>State-changing call that answers with the clan view (join / accept / settings ...). Null + LastReason on refusal.</summary>
        private async Task<bool> MutateViewAsync(string action, object payload)
        {
            SocialResult<ClanStateDto> r = await _gateway.MutateAsync<ClanStateDto>(action, payload);
            LastReason = r.Succeeded ? r.Reason : r.Reason ?? r.Error.ToString();
            if (!r.Succeeded) return false;
            if (r.Value.clan != null && !string.IsNullOrEmpty(r.Value.clan.clanId)) Accept(r.Value);
            else
            {
                _loadedAt = -1000f;
                await RefreshAsync(true);
            }

            return true;
        }

        private async Task<bool> MutateAsync(string action, object payload)
        {
            SocialResult<AckDataDto> r = await _gateway.MutateAsync<AckDataDto>(action, payload);
            LastReason = r.Succeeded ? r.Reason : r.Reason ?? r.Error.ToString();
            _loadedAt = -1000f;
            if (r.Succeeded) await RefreshAsync(true);
            return r.Succeeded;
        }

        public async Task<SocialResult<ClanSearchDto>> SearchAsync(string query, int offset, bool openOnly, bool hasSpace) =>
            await _gateway.ReadAsync<ClanSearchDto>("search", new ClanSearchRequest { query = query ?? string.Empty, offset = Mathf.Clamp(offset, 0, 200), policy = openOnly ? "open" : string.Empty, hasSpace = hasSpace });

        public Task<SocialResult<ClanRankingsDto>> RankingsAsync(bool weekly, int offset) =>
            _gateway.ReadAsync<ClanRankingsDto>("rankings", new ClanRankingsRequest { kind = weekly ? "weekly" : "level", offset = Mathf.Clamp(offset, 0, 200) });

        public Task<bool> CreateAsync(string name, string tag, string emblem, string desc, string policy, int minLevel) =>
            MutateViewAsync("create", new ClanCreateRequest { name = name, tag = tag, emblem = emblem, desc = desc, policy = policy, minLevel = Mathf.Clamp(minLevel, 1, 200) });

        public Task<bool> JoinAsync(string clanId) => MutateViewAsync("join", new ClanIdRequest { clanId = clanId });
        public Task<bool> ApplyAsync(string clanId) => MutateAsync("apply", new ClanIdRequest { clanId = clanId });
        public Task<bool> CancelApplicationAsync(string clanId) => MutateAsync("cancel_apply", new ClanIdRequest { clanId = clanId });
        public Task<bool> AcceptApplicationAsync(string memberRef) => MutateViewAsync("accept", new ClanRefRequest { @ref = memberRef });
        public Task<bool> DeclineApplicationAsync(string memberRef) => MutateViewAsync("decline", new ClanRefRequest { @ref = memberRef });
        public Task<bool> InviteFriendAsync(string friendMemberId) => MutateAsync("invite", new ClanInviteRequest { friendId = friendMemberId });
        public Task<bool> AcceptInvitationAsync(string clanId) => MutateViewAsync("accept_invite", new ClanIdRequest { clanId = clanId });
        public Task<bool> DeclineInvitationAsync(string clanId) => MutateAsync("decline_invite", new ClanIdRequest { clanId = clanId });
        public Task<bool> LeaveAsync() => MutateAsync("leave", new EmptyRequest());
        public Task<bool> RemoveAsync(string memberRef) => MutateViewAsync("remove", new ClanRefRequest { @ref = memberRef });
        public Task<bool> PromoteAsync(string memberRef) => MutateViewAsync("promote", new ClanRefRequest { @ref = memberRef });
        public Task<bool> DemoteAsync(string memberRef) => MutateViewAsync("demote", new ClanRefRequest { @ref = memberRef });
        public Task<bool> TransferAsync(string memberRef) => MutateViewAsync("transfer", new ClanRefRequest { @ref = memberRef, confirm = "TRANSFER" });
        public Task<bool> DisbandAsync() => MutateAsync("disband", new ConfirmRequest { confirm = "DISBAND" });

        public Task<bool> SettingsAsync(string emblem, string desc, string announcement, string policy, int minLevel) =>
            MutateViewAsync("settings", new ClanSettingsRequest { emblem = emblem, desc = desc, announcement = announcement, policy = policy, minLevel = minLevel });

        /// <summary>Clan XP from server-settled event sessions (the server reads its own records; invalid / old / repeated ids add nothing).</summary>
        public async Task ContributeAsync(IEnumerable<string> sessionIds)
        {
            if (!IsEnabled || State == null || !State.hasClan) return;
            var req = new ContributeRequest();
            foreach (string s in sessionIds) if (!string.IsNullOrEmpty(s) && req.sessionIds.Count < 10) req.sessionIds.Add(s);
            if (req.sessionIds.Count == 0) return;
            await _gateway.MutateAsync<AckDataDto>("contribute", req);
            _loadedAt = -1000f;
        }

        public async Task<bool> ClaimMissionAsync(string missionId, int tier)
        {
            SocialResult<ClanGrantDto> r = await _gateway.MutateAsync<ClanGrantDto>("claim_mission", new ClanMissionClaimRequest { missionId = missionId, tier = tier });
            LastReason = r.Reason ?? r.Error.ToString();
            if (r.Succeeded) await ApplyGrantsAsync(r.Value.pending);
            _loadedAt = -1000f;
            await RefreshAsync(true);
            return r.Succeeded;
        }

        public async Task<bool> ClaimBossAsync(bool personal, int index)
        {
            SocialResult<ClanGrantDto> r = await _gateway.MutateAsync<ClanGrantDto>("boss_claim", new ClanBossClaimRequest { kind = personal ? "personal" : "shared", index = index });
            LastReason = r.Reason ?? r.Error.ToString();
            if (r.Succeeded) await ApplyGrantsAsync(r.Value.pending);
            _loadedAt = -1000f;
            await RefreshAsync(true);
            return r.Succeeded;
        }

        public async Task<BattleTicket> StartBossAsync(string title)
        {
            SocialResult<ModeTicketAnswerDto> r = await _gateway.MutateAsync<ModeTicketAnswerDto>("boss_start", new EmptyRequest());
            LastReason = r.Reason ?? r.Error.ToString();
            if (!r.Succeeded || r.Value.ticket == null) return null;
            _clock?.Observe(r.Value.serverNow);
            _loadedAt = -1000f;
            return BattleTicket.FromModeTicket(r.Value.ticket, BattleSource.ClanBoss, Owner, title);
        }

        public async Task<BattleResultDto> FinishBossAsync(BattleTicket ticket, ModeBattleReport report)
        {
            var req = new BossFinishRequest { sessionId = ticket.SessionId, outcome = report.Outcome, bossHpPct = report.BossHpPercent, seconds = report.Seconds };
            SocialResult<ClanBossFinishDto> r = await _gateway.MutateAsync<ClanBossFinishDto>("boss_finish", req);
            LastReason = r.Reason ?? r.Error.ToString();
            _loadedAt = -1000f;
            if (!r.Succeeded || r.Value.result == null) return null;
            return new BattleResultDto { sessionId = r.Value.result.sid, outcome = report.Outcome, score = r.Value.result.units, best = r.Value.result.progressPct, firstClear = r.Value.result.bossDefeated };
        }

        private void HandleSession(SocialSession session)
        {
            State = null;
            _loadedAt = -1000f;
            Changed?.Invoke();
        }

        public void Dispose()
        {
            if (_sessions != null) _sessions.SessionChanged -= HandleSession;
        }
    }

    /// <summary>Client of galactic_arena: defense snapshot, opponents (real players + explicitly labelled AI), unranked / friend battles,
    /// history, season + Battle Pass (claims applied once + acknowledged), client-reported Season XP sources (capped by the server).</summary>
    public sealed class ArenaService : IDisposable
    {
        public const string Endpoint = "galactic_arena";
        private readonly SocialGateway _gateway;
        private readonly SocialSessionCoordinator _sessions;
        private readonly IEventRewardSink _sink;
        private readonly ServerClock _clock;

        public ArenaService(SocialGateway gateway, SocialSessionCoordinator sessions, IEventRewardSink sink, ServerClock clock)
        {
            _gateway = gateway;
            _sessions = sessions;
            _sink = sink;
            _clock = clock;
            if (_sessions != null) _sessions.SessionChanged += HandleSession;
        }

        public ArenaStateDto Arena { get; private set; }
        public SeasonStateDto Season { get; private set; }
        public string LastReason { get; private set; }
        public bool IsEnabled => _gateway != null && _gateway.IsEnabled;
        public event Action Changed;
        public event Action<IReadOnlyList<GrantDto>> GrantsApplied;

        private string Owner => _sessions != null ? _sessions.Current.PlayerId : null;

        public async Task<bool> RefreshArenaAsync()
        {
            SocialResult<ArenaStateDto> r = await _gateway.ReadAsync<ArenaStateDto>("defense", new EmptyRequest());
            LastReason = r.Reason ?? r.Error.ToString();
            if (!r.Succeeded) return false;
            Arena = r.Value;
            _clock?.Observe(r.Value.serverNow);
            Changed?.Invoke();
            return true;
        }

        public async Task<bool> SaveDefenseAsync(string map, IReadOnlyList<ArenaTowerDto> towers)
        {
            var req = new ArenaDefenseRequest { map = map };
            req.towers.AddRange(towers);
            SocialResult<AckDataDto> r = await _gateway.MutateAsync<AckDataDto>("defense_save", req);
            LastReason = r.Reason ?? r.Error.ToString();
            if (r.Succeeded) await RefreshArenaAsync();
            return r.Succeeded;
        }

        public Task<SocialResult<ArenaOpponentsDto>> OpponentsAsync() => _gateway.ReadAsync<ArenaOpponentsDto>("opponents", new EmptyRequest());

        public async Task<BattleTicket> StartAsync(string token, string friendMemberId, string title)
        {
            SocialResult<ModeTicketAnswerDto> r = await _gateway.MutateAsync<ModeTicketAnswerDto>("start",
                new ArenaStartRequest { token = token ?? string.Empty, friendId = friendMemberId ?? string.Empty });
            LastReason = r.Reason ?? r.Error.ToString();
            if (!r.Succeeded || r.Value.ticket == null) return null;
            _clock?.Observe(r.Value.serverNow);
            return BattleTicket.FromModeTicket(r.Value.ticket, BattleSource.Arena, Owner, title);
        }

        public async Task<BattleResultDto> FinishAsync(BattleTicket ticket, ModeBattleReport report)
        {
            var req = new ArenaFinishRequest { sessionId = ticket.SessionId, outcome = report.Outcome, waves = report.WavesCleared, kills = report.Kills, seconds = report.Seconds, baseHpPct = report.BaseHpPercent };
            SocialResult<ArenaFinishDto> r = await _gateway.MutateAsync<ArenaFinishDto>("finish", req);
            LastReason = r.Reason ?? r.Error.ToString();
            if (!r.Succeeded || r.Value.result == null) return null;
            ArenaResultDto a = r.Value.result;
            return new BattleResultDto { sessionId = a.sid, outcome = report.Outcome, score = a.score, best = a.target, newBest = a.won };
        }

        public async Task<bool> RefreshSeasonAsync()
        {
            SocialResult<SeasonStateDto> r = await _gateway.ReadAsync<SeasonStateDto>("season", new EmptyRequest());
            LastReason = r.Reason ?? r.Error.ToString();
            if (!r.Succeeded) return false;
            Season = r.Value;
            _clock?.Observe(r.Value.serverNow);
            List<GrantDto> applied = await GrantApplier.ApplyAsync(_gateway, _sink, Owner, r.Value.pending, ids => { var a = new AckRequest(); a.txIds.AddRange(ids); return a; });
            if (applied.Count > 0) GrantsApplied?.Invoke(applied);
            Changed?.Invoke();
            return true;
        }

        public async Task<PassClaimDto> ClaimPassAsync(string seasonId, int tier, bool all)
        {
            SocialResult<PassClaimDto> r = await _gateway.MutateAsync<PassClaimDto>("pass_claim", new PassClaimRequest { seasonId = seasonId, tier = tier, all = all, track = "free" });
            LastReason = r.Reason ?? r.Error.ToString();
            if (!r.Succeeded) return null;
            List<GrantDto> applied = await GrantApplier.ApplyAsync(_gateway, _sink, Owner, r.Value.pending, ids => { var a = new AckRequest(); a.txIds.AddRange(ids); return a; });
            if (applied.Count > 0) GrantsApplied?.Invoke(applied);
            await RefreshSeasonAsync();
            return r.Value;
        }

        /// <summary>Fire-and-forget Season XP for a client-known activity (campaign win run id, mission claim key). The server caps it per day
        /// and counts each reference once.</summary>
        public void ReportSeasonXp(string source, string reference)
        {
            if (!IsEnabled || string.IsNullOrEmpty(reference)) return;
            string clean = reference.Length > 60 ? reference.Substring(0, 60) : reference;
            _ = _gateway.MutateAsync<AckDataDto>("season_xp", new SeasonXpRequest { source = source, @ref = clean });
        }

        private void HandleSession(SocialSession session)
        {
            Arena = null;
            Season = null;
            Changed?.Invoke();
        }

        public void Dispose()
        {
            if (_sessions != null) _sessions.SessionChanged -= HandleSession;
        }
    }
}
