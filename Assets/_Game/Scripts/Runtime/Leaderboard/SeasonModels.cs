using System;
using System.Collections.Generic;

namespace AlienDefense.Leaderboards
{
    /// <summary>Galactic Season tiers, lowest first. Bronze..Diamond are reached with SEASON POINTS (thresholds in
    /// LeaderboardConfig); GalacticElite (Top 100) and CosmicLegend (Top 10) are POSITION titles on the season board -
    /// see SeasonRules.PositionTitle. The two are never mixed: a high score alone does not make a Legend.</summary>
    public enum SeasonRankTier
    {
        Unranked = 0,
        Bronze = 1,
        Silver = 2,
        Gold = 3,
        Platinum = 4,
        Diamond = 5,
        GalacticElite = 6,
        CosmicLegend = 7
    }

    /// <summary>A season as the SERVER defines it (id, start/end, eligibility). The client never invents one: without
    /// a backend there is no current season and the UI says so (no fake countdown).</summary>
    public readonly struct SeasonInfo
    {
        public readonly string SeasonId;
        public readonly DateTime StartUtc;
        public readonly DateTime EndUtc;

        /// <summary>Minimum campaign levels cleared to take part (eligibility rule).</summary>
        public readonly int MinLevelsCleared;

        /// <summary>The caller's season points (sum of this season's per-level bests, server-computed).</summary>
        public readonly int Score;
        public readonly string PreviousSeasonId;
        public readonly int PreviousScore;

        /// <summary>False while season rewards are a proposal: no claim UI, rewards shown as a preview only.</summary>
        public readonly bool RewardsEnabled;

        /// <summary>1, 2, 3... (28-day seasons from the server epoch); 0 = unknown.</summary>
        public readonly int SeasonNumber;

        /// <summary>A run whose SERVER ticket started before EndUtc still counts until this time (offline / late finish).</summary>
        public readonly DateTime GraceEndUtc;

        /// <summary>Final 1-based rank of the previous season; 0 = did not take part / unknown.</summary>
        public readonly int PreviousRank;

        /// <summary>Seasons the player took part in, newest first (never invented: empty without participation).</summary>
        public readonly IReadOnlyList<SeasonHistoryRecord> History;

        public SeasonInfo(string seasonId, DateTime startUtc, DateTime endUtc, int minLevelsCleared)
            : this(seasonId, startUtc, endUtc, minLevelsCleared, 0, null, 0, false)
        {
        }

        public SeasonInfo(string seasonId, DateTime startUtc, DateTime endUtc, int minLevelsCleared, int score, string previousSeasonId,
            int previousScore, bool rewardsEnabled, int seasonNumber = 0, DateTime graceEndUtc = default, int previousRank = 0,
            IReadOnlyList<SeasonHistoryRecord> history = null)
        {
            SeasonId = seasonId;
            StartUtc = startUtc;
            EndUtc = endUtc;
            MinLevelsCleared = minLevelsCleared;
            Score = score;
            PreviousSeasonId = previousSeasonId;
            PreviousScore = previousScore;
            RewardsEnabled = rewardsEnabled;
            SeasonNumber = seasonNumber;
            GraceEndUtc = graceEndUtc > endUtc ? graceEndUtc : endUtc;
            PreviousRank = previousRank;
            History = history ?? Array.Empty<SeasonHistoryRecord>();
        }

        public bool IsActiveAt(DateTime utcNow) => !string.IsNullOrEmpty(SeasonId) && utcNow >= StartUtc && utcNow < EndUtc;
        public bool HasEndedAt(DateTime utcNow) => !string.IsNullOrEmpty(SeasonId) && utcNow >= EndUtc;

        /// <summary>Lifecycle shown to the player. Finalizing = the end has passed but late runs may still land.</summary>
        public SeasonPhase PhaseAt(DateTime utcNow)
        {
            if (string.IsNullOrEmpty(SeasonId)) return SeasonPhase.None;
            if (utcNow < StartUtc) return SeasonPhase.Upcoming;
            if (utcNow < EndUtc) return EndUtc - utcNow <= TimeSpan.FromDays(1) ? SeasonPhase.Closing : SeasonPhase.Active;
            return utcNow < GraceEndUtc ? SeasonPhase.Finalizing : SeasonPhase.Archived;
        }
    }

    /// <summary>Season lifecycle: Upcoming -> Active -> Closing (last 24 h) -> Finalizing (grace) -> Archived.</summary>
    public enum SeasonPhase
    {
        None = 0,
        Upcoming = 1,
        Active = 2,
        Closing = 3,
        Finalizing = 4,
        Archived = 5
    }

    /// <summary>One past season of the player, as the server reported it.</summary>
    public readonly struct SeasonHistoryRecord
    {
        public readonly string SeasonId;
        public readonly int SeasonNumber;
        public readonly int Score;
        public readonly int Rank;
        public readonly bool Finalized;

        public SeasonHistoryRecord(string seasonId, int seasonNumber, int score, int rank, bool finalized)
        {
            SeasonId = seasonId;
            SeasonNumber = seasonNumber;
            Score = score;
            Rank = rank;
            Finalized = finalized;
        }
    }

    public static class SeasonRules
    {
        /// <summary>Tier of a season score from ascending thresholds (thresholds[0] = Bronze). Below the first = Unranked.</summary>
        public static SeasonRankTier TierForScore(int score, IReadOnlyList<int> thresholds)
        {
            if (thresholds == null) return SeasonRankTier.Unranked;
            var tier = SeasonRankTier.Unranked;
            for (int i = 0; i < thresholds.Count && i < (int)SeasonRankTier.Diamond; i++)
            {
                if (score >= thresholds[i]) tier = (SeasonRankTier)(i + 1);
            }

            return tier;
        }

        /// <summary>Position title on the season board (1-based rank): Top 10 = Cosmic Legend, Top 100 = Galactic Elite.
        /// Unranked when the player has no season entry.</summary>
        public static SeasonRankTier PositionTitle(int rank)
        {
            if (rank <= 0) return SeasonRankTier.Unranked;
            if (rank <= 10) return SeasonRankTier.CosmicLegend;
            return rank <= 100 ? SeasonRankTier.GalacticElite : SeasonRankTier.Unranked;
        }

        /// <summary>Position title with a minimum score: a board with few players never makes a low score Elite /
        /// Legend (same rule as season_rewards.js placementTitle).</summary>
        public static SeasonRankTier PositionTitle(int rank, int score, int eliteMinScore, int legendMinScore)
        {
            if (rank <= 0) return SeasonRankTier.Unranked;
            if (rank <= 10 && score >= legendMinScore) return SeasonRankTier.CosmicLegend;
            return rank <= 100 && score >= eliteMinScore ? SeasonRankTier.GalacticElite : SeasonRankTier.Unranked;
        }

        /// <summary>Full standing: point tier + position title; Display = the higher one. Provisional until the season
        /// is finalized (end + grace) - a live position can still change, a final one cannot.</summary>
        public static SeasonStanding Resolve(int score, int rank, IReadOnlyList<int> thresholds, int eliteMinScore, int legendMinScore, bool final)
        {
            SeasonRankTier points = score > 0 ? TierForScore(score, thresholds) : SeasonRankTier.Unranked;
            SeasonRankTier title = score > 0 ? PositionTitle(rank, score, eliteMinScore, legendMinScore) : SeasonRankTier.Unranked;
            return new SeasonStanding(points, title, title > points ? title : points, score, rank, !final);
        }

        /// <summary>Points still needed for the next POINT tier (Bronze..Diamond); 0 at Diamond or without thresholds.</summary>
        public static int PointsToNextTier(int score, IReadOnlyList<int> thresholds)
        {
            if (thresholds == null) return 0;
            for (int i = 0; i < thresholds.Count && i < (int)SeasonRankTier.Diamond; i++)
            {
                if (score < thresholds[i]) return thresholds[i] - score;
            }

            return 0;
        }

        public static string DisplayName(SeasonRankTier tier)
        {
            switch (tier)
            {
                case SeasonRankTier.Bronze: return "Bronze Commander";
                case SeasonRankTier.Silver: return "Silver Commander";
                case SeasonRankTier.Gold: return "Gold Commander";
                case SeasonRankTier.Platinum: return "Platinum Commander";
                case SeasonRankTier.Diamond: return "Diamond Commander";
                case SeasonRankTier.GalacticElite: return "Galactic Elite";
                case SeasonRankTier.CosmicLegend: return "Cosmic Legend";
                default: return "Unranked";
            }
        }
    }

    public readonly struct SeasonStanding
    {
        public readonly SeasonRankTier PointTier;
        public readonly SeasonRankTier Title;
        public readonly SeasonRankTier Display;
        public readonly int Score;
        public readonly int Rank;
        public readonly bool Provisional;

        public SeasonStanding(SeasonRankTier pointTier, SeasonRankTier title, SeasonRankTier display, int score, int rank, bool provisional)
        {
            PointTier = pointTier;
            Title = title;
            Display = display;
            Score = score;
            Rank = rank;
            Provisional = provisional;
        }
    }

    /// <summary>Friends ranking boundary. Only real friends from an authenticated friends backend - never contacts
    /// scraped from the phone, never invented entries.</summary>
    public interface IFriendsProvider
    {
        bool IsAvailable { get; }
        void FetchFriendsBoard(LeaderboardQuery query, Action<LeaderboardPage> onDone);
    }

    public sealed class UnavailableFriendsProvider : IFriendsProvider
    {
        public bool IsAvailable => false;

        public void FetchFriendsBoard(LeaderboardQuery query, Action<LeaderboardPage> onDone)
        {
            onDone?.Invoke(new LeaderboardPage
            {
                Status = LeaderboardPageStatus.Unsupported,
                Source = LeaderboardDataSource.Online,
                Query = query,
                Message = "Friends rankings need an account and a friends service, which are not connected yet.",
                FetchedUtc = DateTime.UtcNow,
            });
        }
    }

    public enum VisibilityChangeResult
    {
        Unchanged = 0,

        /// <summary>Saved on this device; an online leaderboard has not confirmed it (offline, or the call failed).</summary>
        SavedLocallyPendingSync = 1,

        /// <summary>The online leaderboard acknowledged the change.</summary>
        Synced = 2
    }
}
