using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AlienDefense.Online.Social;
using AlienDefense.Save;
using Unity.Services.CloudCode;
using Unity.Services.Core;
using UnityEngine;

namespace AlienDefense.LiveOps
{
    /// <summary>Feature gates of Phase 4. Development only (same rollout as Social); production needs owner approval.</summary>
    public static class LiveOpsFeatureGates
    {
        public static bool EventsEnabledFor(string environment) => environment == AlienDefense.Online.UgsEnvironment.Development;

        /// <summary>High-value competitive rewards (event leaderboards): OFF everywhere - client-reported combat numbers are not
        /// cheat-proof (mirrors CONFIG.rankRewardsEnabled of galactic_events.js).</summary>
        public const bool EventRankRewardsEnabled = false;
    }

    /// <summary>Cloud Code endpoint galactic_events behind the same seam as galactic_social (so SocialGateway's session guard,
    /// de-duplication, retry and rate-limit cooldowns are reused).</summary>
    public sealed class CloudCodeEventsBackend : ISocialBackend
    {
        public const string Endpoint = "galactic_events";
        private readonly string _endpoint;

        public CloudCodeEventsBackend(string endpoint = Endpoint)
        {
            _endpoint = string.IsNullOrEmpty(endpoint) ? Endpoint : endpoint;
        }

        public async Task<SocialAnswer> CallAsync(string action, string payloadJson)
        {
            try
            {
                return await CloudCodeService.Instance.CallEndpointAsync<SocialAnswer>(_endpoint,
                    new Dictionary<string, object> { { "action", action }, { "payloadJson", payloadJson ?? "{}" } });
            }
            catch (CloudCodeRateLimitedException e)
            {
                throw new SocialBackendException(SocialErrorCode.RateLimited, e.RetryAfter, e);
            }
            catch (CloudCodeException e)
            {
                throw new SocialBackendException(e.Reason == CloudCodeExceptionReason.NoInternetConnection ? SocialErrorCode.NetworkUnavailable
                    : e.Reason == CloudCodeExceptionReason.Unauthorized ? SocialErrorCode.SessionExpired : SocialErrorCode.ServiceUnavailable, 0f, e);
            }
            catch (RequestFailedException e)
            {
                throw new SocialBackendException(SocialErrorCode.ServiceUnavailable, 0f, e);
            }
            catch (Exception e)
            {
                throw new SocialBackendException(SocialErrorCode.UnknownError, 0f, e);
            }
        }
    }

    public enum EventGrantApply
    {
        Applied = 0,
        AlreadyApplied = 1,
        NotOwner = 2
    }

    /// <summary>Where a server event grant lands: coins / gems / player XP of the device save, at most once per transaction id
    /// (the save's reward ledger, written in the same save batch) and only into the save owned by the claiming Player ID.</summary>
    public interface IEventRewardSink
    {
        EventGrantApply ApplyOnce(string playerId, GrantDto grant);
    }

    public sealed class ProfileEventRewardSink : IEventRewardSink
    {
        private const int MaxCoins = 1_000_000, MaxGems = 10_000, MaxXp = 1_000_000;
        private readonly PlayerProfileService _profile;
        private readonly Func<bool> _accountChanging;

        /// <summary>Server wallet hook (balance, revision): set per services bundle by ApplicationServices (LiveOpsHub forwards it).</summary>
        public Action<int, int> WalletBalanceReported { get; set; }

        public ProfileEventRewardSink(PlayerProfileService profile, Func<bool> accountChanging = null)
        {
            _profile = profile ?? throw new ArgumentNullException(nameof(profile));
            _accountChanging = accountChanging ?? (() => false);
        }

        public EventGrantApply ApplyOnce(string playerId, GrantDto grant)
        {
            if (grant == null || string.IsNullOrEmpty(grant.tx) || string.IsNullOrEmpty(playerId) || _profile.OwnerPlayerId != playerId ||
                _profile.SavesSuspended || _accountChanging())
            {
                return EventGrantApply.NotOwner;
            }

            // Mail 4.0: Gems the server already paid into the wallet are never added here; the device applies only the rest.
            int walletGems = grant.wallet != null ? Mathf.Clamp(grant.wallet.gems, 0, Mathf.Max(0, grant.gems)) : 0;
            int deviceGems = Mathf.Max(0, grant.gems) - walletGems;
            if (deviceGems > 0 && _profile.GemsAreServerAuthoritative)
            {
                // server-owned Gems the server did NOT pay (galactic_clans / galactic_arena, or a grant from before the
                // migration): treated like "not this save" - nothing applied, nothing acknowledged, the server keeps it.
                return EventGrantApply.NotOwner;
            }

            if (walletGems > 0) WalletBalanceReported?.Invoke(grant.wallet.after, grant.wallet.rev);

            _profile.BeginBatch();
            try
            {
                if (!_profile.TryRegisterRewardTransaction(grant.tx)) return EventGrantApply.AlreadyApplied;
                // amounts are server-decided; the clamps only protect the save from a corrupted answer
                if (grant.coins > 0) _profile.AddMetaCurrency(Mathf.Min(grant.coins, MaxCoins));
                if (deviceGems > 0) _profile.AddGems(Mathf.Min(deviceGems, MaxGems));
                if (grant.xp > 0) _profile.AddPlayerExperience(Mathf.Min(grant.xp, MaxXp));
                return EventGrantApply.Applied;
            }
            finally
            {
                _profile.EndBatch(); // one save: ledger entry + currencies together
            }
        }
    }

    /// <summary>A finish that could not reach the server (offline, app killed on the result screen) is kept per player and
    /// environment and re-sent on the next refresh, until the server accepts or refuses it. The server is idempotent per session.</summary>
    public interface IPendingFinishStore
    {
        string Read(string key);
        void Write(string key, string json);
    }

    public sealed class PlayerPrefsPendingFinishStore : IPendingFinishStore
    {
        public string Read(string key) => PlayerPrefs.GetString(key, string.Empty);

        public void Write(string key, string json)
        {
            if (string.IsNullOrEmpty(json)) PlayerPrefs.DeleteKey(key);
            else PlayerPrefs.SetString(key, json);
            PlayerPrefs.Save();
        }
    }

    public readonly struct EventStartOutcome
    {
        public EventStartOutcome(BattleTicket ticket, string reason)
        {
            Ticket = ticket;
            Reason = reason ?? string.Empty;
        }

        public BattleTicket Ticket { get; }
        public string Reason { get; }
        public bool Succeeded => Ticket != null;
    }

    /// <summary>Client of galactic_events: event list (cached 30 s, de-duplicated), start (server ticket), finish (server score
    /// and rewards), milestone claims, grant apply + acknowledge, recovery of unacknowledged grants and of unsent finishes.
    /// Never computes eligibility, scores or reward amounts itself. App-lifetime; answers of a previous account are dropped
    /// by the gateway's session guard and grants only land in the save owned by the session's Player ID.</summary>
    public sealed class EventService : IDisposable
    {
        private const float CacheSeconds = 30f;
        private readonly SocialGateway _gateway;
        private readonly SocialSessionCoordinator _sessions;
        private readonly IEventRewardSink _sink;
        private readonly ServerClock _clock;
        private readonly IPendingFinishStore _pendingStore;
        private readonly string _environment;
        private readonly Action<string> _log;
        private float _loadedAt = -1000f;
        private bool _applying;

        public EventService(SocialGateway gateway, SocialSessionCoordinator sessions, IEventRewardSink sink, ServerClock clock, string environment,
            IPendingFinishStore pendingStore = null, Action<string> log = null)
        {
            _gateway = gateway;
            _sessions = sessions;
            _sink = sink;
            _clock = clock;
            _environment = environment ?? "unknown";
            _pendingStore = pendingStore ?? new PlayerPrefsPendingFinishStore();
            _log = log;
            if (_sessions != null) _sessions.SessionChanged += HandleSession;
        }

        public EventsStateDto State { get; private set; }
        public bool IsLoaded => State != null;
        public SocialErrorCode LastError { get; private set; }
        public string LastReason { get; private set; }
        public bool IsEnabled => _gateway != null && _gateway.IsEnabled;
        public event Action Changed;

        /// <summary>Raised after server grants were added to the save (the HUD refreshes its currencies).</summary>
        public event Action<IReadOnlyList<GrantDto>> GrantsApplied;

        private string PlayerId => _sessions != null ? _sessions.Current.PlayerId : null;

        public async Task<bool> RefreshAsync(bool force = false)
        {
            if (!IsEnabled) return false;
            if (!force && IsLoaded && Time.realtimeSinceStartup - _loadedAt < CacheSeconds) return true;
            await FlushPendingFinishAsync();
            SocialResult<EventsStateDto> r = await _gateway.ReadAsync<EventsStateDto>("events", new EmptyRequest());
            LastError = r.Error;
            LastReason = r.Reason;
            if (!r.Succeeded) return false;
            State = r.Value;
            _loadedAt = Time.realtimeSinceStartup;
            _clock?.Observe(State.serverNow);
            await ApplyAndAcknowledgeAsync(State.pending);
            Changed?.Invoke();
            return true;
        }

        public async Task<LiveOpsConfigDto> FetchConfigAsync()
        {
            if (!IsEnabled) return null;
            SocialResult<LiveOpsConfigDto> r = await _gateway.ReadAsync<LiveOpsConfigDto>("config", new EmptyRequest());
            if (!r.Succeeded) return null;
            _clock?.Observe(r.Value.serverNow);
            return r.Value;
        }

        public EventDto Find(string instanceId)
        {
            if (State == null || State.events == null) return null;
            foreach (EventDto e in State.events) if (e != null && e.instanceId == instanceId) return e;
            return null;
        }

        /// <summary>Asks the server for a battle ticket (it checks schedule, entry deadline, level requirements and attempts and
        /// consumes one attempt). The energy cost is spent by the caller only after this succeeds.</summary>
        public async Task<EventStartOutcome> StartAsync(EventDto ev, ModeDifficulty difficulty, int playerLevel, int levelsCompleted)
        {
            if (ev == null) return new EventStartOutcome(null, "invalid_event");
            var request = new StartRequest
            {
                instanceId = ev.instanceId, difficulty = BattleTicket.DifficultyId(difficulty), appVersion = Application.version,
                playerLevel = Mathf.Clamp(playerLevel, 1, 500), levelsCompleted = Mathf.Clamp(levelsCompleted, 0, 500),
            };
            SocialResult<StartDataDto> r = await _gateway.MutateAsync<StartDataDto>("start", request);
            if (!r.Succeeded) return new EventStartOutcome(null, r.Reason ?? r.Error.ToString());
            _clock?.Observe(r.Value.serverNow);
            BattleTicket ticket = BattleTicket.FromDto(r.Value.ticket, PlayerId, ev.title);
            _loadedAt = -1000f; // attempts changed: next refresh reads again
            return new EventStartOutcome(ticket, ticket == null ? "bad_ticket" : string.Empty);
        }

        /// <summary>The player backed out before the battle started (or energy could not be spent): the session is closed on the
        /// server (the attempt is NOT refunded - documented rule).</summary>
        public async Task AbandonAsync(BattleTicket ticket)
        {
            if (ticket == null || ticket.IsPractice) return;
            ticket.State = BattleSessionState.Cancelled;
            await _gateway.MutateAsync<AckDataDto>("abandon", new SessionRequest { sessionId = ticket.SessionId });
            _loadedAt = -1000f;
        }

        /// <summary>Sends the battle numbers; the server computes the score and any completion reward, which is applied once and
        /// acknowledged here. Offline / failed: the finish is stored and re-sent by the next refresh. Null result = not settled yet.</summary>
        public async Task<BattleResultDto> FinishAsync(BattleTicket ticket, ModeBattleReport report)
        {
            if (ticket == null || ticket.IsPractice || report == null) return null;
            ticket.State = BattleSessionState.RewardPending;
            FinishRequest request = report.ToRequest(ticket.SessionId);
            if (!string.IsNullOrEmpty(ticket.OwnerPlayerId)) StorePendingFinish(ticket.OwnerPlayerId, request);
            if (ticket.OwnerPlayerId != PlayerId) return null; // the account changed: the stored finish waits for its owner
            SocialResult<FinishDataDto> r = await _gateway.MutateAsync<FinishDataDto>("finish", request);
            if (!r.Succeeded)
            {
                LastError = r.Error;
                LastReason = r.Reason;
                bool transient = r.Error == SocialErrorCode.NetworkUnavailable || r.Error == SocialErrorCode.ServiceUnavailable || r.Error == SocialErrorCode.RateLimited;
                if (!transient) ClearPendingFinish(ticket.OwnerPlayerId); // refused for good (expired / invalid): never retried
                return null;
            }

            ClearPendingFinish(ticket.OwnerPlayerId);
            _clock?.Observe(r.Value.serverNow);
            await ApplyAndAcknowledgeAsync(r.Value.pending);
            ticket.State = BattleSessionState.Settled;
            _loadedAt = -1000f;
            return r.Value.result;
        }

        /// <summary>Claims every reached, unclaimed milestone of an event (server-decided amounts).</summary>
        public async Task<SocialResult<ClaimDataDto>> ClaimAsync(string instanceId)
        {
            SocialResult<ClaimDataDto> r = await _gateway.MutateAsync<ClaimDataDto>("claim", new ClaimRequest { instanceId = instanceId });
            if (r.Succeeded)
            {
                _clock?.Observe(r.Value.serverNow);
                await ApplyAndAcknowledgeAsync(r.Value.pending);
                _loadedAt = -1000f;
            }

            return r;
        }

        /// <summary>Applies every server grant once (ledger) and acknowledges the ones now in the save (applied now or earlier).
        /// A grant for another account is left on the server for its owner.</summary>
        private async Task ApplyAndAcknowledgeAsync(List<GrantDto> grants)
        {
            if (grants == null || grants.Count == 0 || _sink == null || _applying) return;
            _applying = true;
            try
            {
                string owner = PlayerId;
                var ack = new AckRequest();
                var applied = new List<GrantDto>();
                foreach (GrantDto g in grants)
                {
                    EventGrantApply result = _sink.ApplyOnce(owner, g);
                    if (result == EventGrantApply.NotOwner) continue;
                    if (result == EventGrantApply.Applied) applied.Add(g);
                    ack.txIds.Add(g.tx);
                }

                if (applied.Count > 0) GrantsApplied?.Invoke(applied);
                if (ack.txIds.Count > 0) await _gateway.MutateAsync<AckDataDto>("ack", ack);
            }
            finally
            {
                _applying = false;
            }
        }

        private string PendingKey(string playerId) => "AlienDefense.LiveOps.PendingFinish." + _environment + "." + Hash(playerId);

        private static string Hash(string value)
        {
            unchecked
            {
                int h = 17;
                foreach (char c in value ?? string.Empty) h = h * 31 + c;
                return h.ToString("x8"); // the Player ID itself is never written into PlayerPrefs keys
            }
        }

        private void StorePendingFinish(string playerId, FinishRequest request) => _pendingStore.Write(PendingKey(playerId), JsonUtility.ToJson(request));

        private void ClearPendingFinish(string playerId) => _pendingStore.Write(PendingKey(playerId), string.Empty);

        public bool HasPendingFinish => !string.IsNullOrEmpty(PlayerId) && !string.IsNullOrEmpty(_pendingStore.Read(PendingKey(PlayerId)));

        private async Task FlushPendingFinishAsync()
        {
            string owner = PlayerId;
            if (string.IsNullOrEmpty(owner)) return;
            string json = _pendingStore.Read(PendingKey(owner));
            if (string.IsNullOrEmpty(json)) return;
            FinishRequest request;
            try
            {
                request = JsonUtility.FromJson<FinishRequest>(json);
            }
            catch (ArgumentException)
            {
                ClearPendingFinish(owner);
                return;
            }

            SocialResult<FinishDataDto> r = await _gateway.MutateAsync<FinishDataDto>("finish", request);
            bool transient = r.Error == SocialErrorCode.NetworkUnavailable || r.Error == SocialErrorCode.ServiceUnavailable || r.Error == SocialErrorCode.RateLimited
                || r.Error == SocialErrorCode.OperationCancelled;
            if (r.Succeeded || !transient) ClearPendingFinish(owner);
            if (r.Succeeded) _log?.Invoke("[Events] recovered an unsent battle result");
        }

        private void HandleSession(SocialSession session)
        {
            State = null; // never show another account's events
            _loadedAt = -1000f;
            Changed?.Invoke();
        }

        public void Dispose()
        {
            if (_sessions != null) _sessions.SessionChanged -= HandleSession;
        }
    }
}
