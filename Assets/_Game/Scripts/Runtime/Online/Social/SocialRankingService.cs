using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace AlienDefense.Online.Social
{
    public enum RankCategory
    {
        CampaignProgress,
        CombatPower,
        ZombieSlayer
    }

    public enum RankPeriod
    {
        AllTime,
        Weekly,
        Monthly
    }

    public enum RankScope
    {
        Global,
        Friends
    }

    /// <summary>One ranking row as the server returned it. A hidden row keeps its place but shows no identity.</summary>
    public sealed class RankEntry
    {
        public int Rank;
        public long Score;
        public bool IsSelf;
        public bool IsHidden;
        public string DisplayName;
        public string Handle;

        /// <summary>Friend Code: the address used to open the public profile (never a Player ID).</summary>
        public string FriendCode;
        public string MemberId;
        public int AvatarId;
        public int? Level;
        public string Title;
        public string Frame;
        public RelationshipState Relationship;
    }

    public sealed class RankPage
    {
        public RankCategory Category;
        public RankPeriod Period;
        public RankScope Scope;
        public IReadOnlyList<RankEntry> Entries = Array.Empty<RankEntry>();
        public int NextOffset = -1;

        /// <summary>Null for all-time boards.</summary>
        public DateTime? ResetsUtc;
        public TimeSpan ServerOffset;
        public bool Ranked;
        public bool RankKnown;
        public int MyRank = -1;
        public long MyScore = -1;
        public bool RewardsEnabled;
        public DateTime FetchedUtc;
    }

    /// <summary>Combat Power / Zombie Slayer / Campaign Progress rankings read through galactic_social "ranking" (server
    /// reads the boards with its own token; scores are submitted by the server from the profile update, never by the
    /// client). Pages are cached for a minute per (category, period, scope, offset) and per session.</summary>
    public sealed class SocialRankingService : IDisposable
    {
        public static readonly TimeSpan CacheTime = TimeSpan.FromSeconds(60);

        private readonly SocialGateway _gateway;
        private readonly SocialSessionCoordinator _sessions;
        private readonly Dictionary<string, RankPage> _cache = new Dictionary<string, RankPage>();

        public SocialRankingService(SocialGateway gateway, SocialSessionCoordinator sessions)
        {
            _gateway = gateway;
            _sessions = sessions;
            _sessions.SessionChanged += HandleSession;
        }

        /// <summary>Campaign Progress is all-time only here (its weekly view is the existing season board).</summary>
        public static bool Supports(RankCategory category, RankPeriod period) => category != RankCategory.CampaignProgress || period == RankPeriod.AllTime;

        public static string Wire(RankCategory c) => c == RankCategory.CombatPower ? "power" : c == RankCategory.ZombieSlayer ? "zombies" : "campaign";
        public static string Wire(RankPeriod p) => p == RankPeriod.Weekly ? "weekly" : p == RankPeriod.Monthly ? "monthly" : "alltime";
        public static string Wire(RankScope s) => s == RankScope.Friends ? "friends" : "global";

        public RankPage Cached(RankCategory category, RankPeriod period, RankScope scope, int offset = 0) =>
            _cache.TryGetValue(Key(category, period, scope, offset), out RankPage page) ? page : null;

        public async Task<SocialResult<RankPage>> GetAsync(RankCategory category, RankPeriod period, RankScope scope, int offset = 0, bool refresh = false,
            CancellationToken ct = default)
        {
            if (!Supports(category, period)) return new SocialResult<RankPage>(SocialErrorCode.InvalidSearchQuery, "unsupported_board");
            string key = Key(category, period, scope, offset);
            if (!refresh && _cache.TryGetValue(key, out RankPage hit) && _gateway.UtcNow - hit.FetchedUtc < CacheTime) return new SocialResult<RankPage>(hit);
            SocialSession session = _sessions.Current;
            var payload = new RankingPayload { category = Wire(category), period = Wire(period), scope = Wire(scope), offset = Math.Max(0, offset) };
            SocialResult<RankingDto> r = await _gateway.ReadAsync<RankingDto>("ranking", payload, ct);
            if (!session.IsCurrent) return new SocialResult<RankPage>(SocialErrorCode.OperationCancelled, "account_changed");
            if (!r.Succeeded)
            {
                // the last good page stays usable, flagged by its age
                return _cache.TryGetValue(key, out RankPage old) ? new SocialResult<RankPage>(old, r.Reason, true) : new SocialResult<RankPage>(r.Error, r.Reason);
            }

            RankPage page = Map(r.Value, category, period, scope);
            _cache[key] = page;
            return new SocialResult<RankPage>(page);
        }

        public void Dispose() => _sessions.SessionChanged -= HandleSession;

        private RankPage Map(RankingDto d, RankCategory category, RankPeriod period, RankScope scope)
        {
            DateTime now = _gateway.UtcNow;
            DateTime? server = SocialWire.Time(d.serverTime);
            var rows = new List<RankEntry>(d.entries != null ? d.entries.Count : 0);
            if (d.entries != null)
            {
                foreach (RankEntryDto e in d.entries)
                {
                    if (e == null) continue;
                    rows.Add(new RankEntry
                    {
                        Rank = e.rank,
                        Score = e.score,
                        IsSelf = e.self,
                        IsHidden = e.hidden,
                        DisplayName = e.hidden || string.IsNullOrEmpty(e.displayName) ? "Commander" : e.displayName,
                        Handle = e.hidden ? string.Empty : e.handle ?? string.Empty,
                        FriendCode = e.hidden ? string.Empty : e.code ?? string.Empty,
                        MemberId = string.IsNullOrEmpty(e.memberId) ? null : e.memberId,
                        AvatarId = e.avatarId,
                        Level = SocialWire.Stat(e.level),
                        Title = e.title ?? string.Empty,
                        Frame = string.IsNullOrEmpty(e.frame) ? CosmeticCatalog.DefaultFrame : e.frame,
                        Relationship = SocialWire.State(e.state)
                    });
                }
            }

            RankMeDto me = d.me ?? new RankMeDto();
            return new RankPage
            {
                Category = category,
                Period = period,
                Scope = scope,
                Entries = rows,
                NextOffset = d.nextOffset,
                ResetsUtc = string.IsNullOrEmpty(d.resetsAt) ? (DateTime?)null : SocialWire.Time(d.resetsAt),
                ServerOffset = server.HasValue ? server.Value - now : TimeSpan.Zero,
                Ranked = me.ranked,
                RankKnown = me.known,
                MyRank = me.rank,
                MyScore = me.score,
                RewardsEnabled = d.rewardsEnabled,
                FetchedUtc = now
            };
        }

        private static string Key(RankCategory c, RankPeriod p, RankScope s, int offset) => (int)c + "|" + (int)p + "|" + (int)s + "|" + offset;

        private void HandleSession(SocialSession session) => _cache.Clear();
    }
}
