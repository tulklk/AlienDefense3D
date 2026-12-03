using System;
using System.Collections.Generic;

namespace AlienDefense.Leaderboards
{
    public enum LeaderboardCategory
    {
        Global = 0,
        Campaign = 1,
        LevelRecords = 2,
        Seasonal = 3,
        Friends = 4
    }

    public enum LeaderboardPageStatus
    {
        Ok = 0,
        Loading = 1,
        Empty = 2,

        /// <summary>No online leaderboard is configured for this build (honest offline state).</summary>
        NotConnected = 3,
        NetworkError = 4,
        Timeout = 5,
        Unsupported = 6,

        /// <summary>The player is not signed in (offline, connecting, session expired): nothing was requested.</summary>
        NotSignedIn = 7,

        /// <summary>The server refused this player's token (401/403).</summary>
        Unauthorized = 8,

        /// <summary>Too many requests: the adapter backs off before asking again.</summary>
        RateLimited = 9,

        /// <summary>The configured leaderboard id does not exist in this Unity environment.</summary>
        BoardNotFound = 10,

        /// <summary>Server-side failure (5xx, unexpected answer).</summary>
        ServiceError = 11,

        /// <summary>The answer belonged to a previous player id or a cancelled request; ignore it.</summary>
        Cancelled = 12
    }

    public enum LeaderboardDataSource
    {
        /// <summary>This device's own verified victories ("Personal Records - Offline").</summary>
        Personal = 0,

        /// <summary>A server-authoritative online board.</summary>
        Online = 1
    }

    public enum LeaderboardEntryKind
    {
        /// <summary>A player (online boards).</summary>
        Player = 0,

        /// <summary>One of this player's own runs (Level Records, offline).</summary>
        PersonalRun = 1,

        /// <summary>This player's best record of one level (Campaign, offline).</summary>
        PersonalLevel = 2
    }

    /// <summary>One row. Mutable so the recycled list can reuse instances while paging.</summary>
    public sealed class LeaderboardEntry
    {
        public int Rank;
        public LeaderboardEntryKind Kind;

        /// <summary>Public id (never an email or device id).</summary>
        public string PublicId;
        public string DisplayName;

        /// <summary>Public unique name ("Name#12345") when it is a name the game shows, otherwise null. An address for the
        /// public profile - never a Player ID.</summary>
        public string Handle;
        public int AvatarId;
        public int Score;
        public int HighestLevelCleared;
        public int PerfectClears;
        public int Wins;
        public int BossKills;
        public int HpPercent;
        public int CombatSeconds;
        public long AchievedUtcTicks;
        public string LevelId;
        public int LevelNumber;
        public bool IsCurrentPlayer;

        /// <summary>Positions gained since the previous period; 0 = unknown / unchanged.</summary>
        public int RankChange;

        /// <summary>Online, own entry only: per-level bests as the server recorded them (level id -> score). Null when the
        /// server has no detail for this entry.</summary>
        public Dictionary<string, int> ServerLevelBests;

        /// <summary>Online: score formula version the server used (0 = unknown).</summary>
        public int ServerFormulaVersion;

        public void CopyFrom(LeaderboardEntry other)
        {
            Rank = other.Rank;
            Kind = other.Kind;
            PublicId = other.PublicId;
            DisplayName = other.DisplayName;
            Handle = other.Handle;
            AvatarId = other.AvatarId;
            Score = other.Score;
            HighestLevelCleared = other.HighestLevelCleared;
            PerfectClears = other.PerfectClears;
            Wins = other.Wins;
            BossKills = other.BossKills;
            HpPercent = other.HpPercent;
            CombatSeconds = other.CombatSeconds;
            AchievedUtcTicks = other.AchievedUtcTicks;
            LevelId = other.LevelId;
            LevelNumber = other.LevelNumber;
            IsCurrentPlayer = other.IsCurrentPlayer;
            RankChange = other.RankChange;
            ServerLevelBests = other.ServerLevelBests;
            ServerFormulaVersion = other.ServerFormulaVersion;
        }
    }

    public readonly struct LeaderboardQuery
    {
        public readonly LeaderboardCategory Category;

        /// <summary>LevelRecords only.</summary>
        public readonly string LevelId;

        public readonly int Offset;
        public readonly int Count;

        public LeaderboardQuery(LeaderboardCategory category, string levelId, int offset, int count)
        {
            Category = category;
            LevelId = levelId;
            Offset = offset < 0 ? 0 : offset;
            Count = count < 1 ? 1 : count;
        }

        public string CacheKey => (int)Category + "|" + (LevelId ?? string.Empty) + "|" + Offset + "|" + Count;
    }

    /// <summary>One page of a board plus the current player's own entry (shown sticky even outside the page).</summary>
    public sealed class LeaderboardPage
    {
        public LeaderboardPageStatus Status;
        public LeaderboardDataSource Source;
        public LeaderboardQuery Query;
        public readonly List<LeaderboardEntry> Entries = new List<LeaderboardEntry>();

        /// <summary>Total rows on the server/board (for lazy paging).</summary>
        public int TotalCount;

        /// <summary>The player's own entry; null when not ranked.</summary>
        public LeaderboardEntry PlayerEntry;

        public string Message;
        public DateTime FetchedUtc;

        /// <summary>Online boards: the player's neighbours (rank above / below) when the player is ranked outside the
        /// loaded top list. Empty otherwise.</summary>
        public readonly List<LeaderboardEntry> AroundPlayer = new List<LeaderboardEntry>();

        /// <summary>True when this page is a copy of an earlier successful answer (offline / throttled / error):
        /// <see cref="FetchedUtc"/> is then the time of that answer and the UI must not present it as live.</summary>
        public bool IsCached;

        /// <summary>When <see cref="IsCached"/>: why the live answer is missing (NotSignedIn, NetworkError, RateLimited...).</summary>
        public LeaderboardPageStatus CachedReason;

        /// <summary>Online boards: the most entries the board shows (Top N), even if the server holds more.</summary>
        public int DisplayLimit;

        public bool HasMore => Entries.Count > 0 && Query.Offset + Entries.Count < (DisplayLimit > 0 ? Math.Min(TotalCount, DisplayLimit) : TotalCount);
    }

    /// <summary>What may be shown publicly about a player (never inventory, currencies, purchases or ids).</summary>
    public sealed class PlayerPublicProfile
    {
        public string DisplayName;
        public int AvatarId;
        public int Rank;
        public int CampaignScore;
        public int HighestLevelCleared;
        public int TotalWins;
        public int PerfectClears;
        public int BossKills;
        public int AchievementsUnlocked;
        public int SeasonScore;
        public bool HasPublicData;
        public bool IsCurrentPlayer;
        public bool IsOffline;
        public readonly List<LeaderboardEntry> BestRecords = new List<LeaderboardEntry>();
    }
}
