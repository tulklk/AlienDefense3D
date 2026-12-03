using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace AlienDefense.Online.Leaderboards
{
    /// <summary>Why a leaderboard backend call failed (SDK-independent, so the adapter and the tests never see SDK types).</summary>
    public enum LeaderboardBackendError
    {
        None = 0,
        Network = 1,
        Timeout = 2,
        Unauthorized = 3,
        BoardNotFound = 4,
        EntryNotFound = 5,
        RateLimited = 6,
        ServiceUnavailable = 7,
        InvalidRequest = 8,
        Unknown = 9
    }

    /// <summary>One row as the backend reports it. <see cref="RawRank"/> is the backend's own rank value; the adapter
    /// works out whether it is 0- or 1-based from the page offset.</summary>
    public readonly struct RemoteScoreEntry
    {
        public readonly string PlayerId;
        public readonly int RawRank;
        public readonly double Score;
        public readonly DateTime UpdatedUtc;

        /// <summary>Raw entry metadata (only requested for the player's own entry). Written by the Cloud Code script as
        /// a DISPLAY mirror of the per-level bests - public, never trusted for validation.</summary>
        public readonly string Metadata;

        /// <summary>The player's public Unity Player Name ("Name#1234"), untrusted: shown only through
        /// CommanderNamePolicy.SafeDisplayName.</summary>
        public readonly string PlayerName;

        public RemoteScoreEntry(string playerId, int rawRank, double score, DateTime updatedUtc, string metadata = null, string playerName = null)
        {
            PlayerId = playerId;
            RawRank = rawRank;
            Score = score;
            UpdatedUtc = updatedUtc;
            Metadata = metadata;
            PlayerName = playerName;
        }
    }

    public sealed class RemoteScoresPage
    {
        public int Offset;
        public int Total;
        public readonly List<RemoteScoreEntry> Entries = new List<RemoteScoreEntry>();
    }

    public sealed class LeaderboardBackendException : Exception
    {
        public LeaderboardBackendException(LeaderboardBackendError error, float retryAfterSeconds = 0f, string message = null)
            : base(message ?? error.ToString())
        {
            Error = error;
            RetryAfterSeconds = retryAfterSeconds;
        }

        public LeaderboardBackendError Error { get; }
        public float RetryAfterSeconds { get; }
    }

    /// <summary>Read-only seam over the Unity Leaderboards SDK. Implementations throw
    /// <see cref="LeaderboardBackendException"/> only. They never sign in, never initialize Unity Services and never
    /// write scores (submission goes through <see cref="ITrustedScoreSubmitter"/>).</summary>
    public interface ILeaderboardsBackend
    {
        Task<RemoteScoresPage> GetScoresAsync(string boardId, int offset, int limit);

        /// <summary>The signed-in player's own entry; null when the player has no score on that board.</summary>
        Task<RemoteScoreEntry?> GetPlayerScoreAsync(string boardId);

        /// <summary>The player's entry plus up to <paramref name="rangeLimit"/> neighbours each side; empty when the
        /// player has no score.</summary>
        Task<IReadOnlyList<RemoteScoreEntry>> GetPlayerRangeAsync(string boardId, int rangeLimit);

        /// <summary>Entries of exactly these players (friends ranking). Players without an entry are simply absent.</summary>
        Task<IReadOnlyList<RemoteScoreEntry>> GetScoresForPlayersAsync(string boardId, IReadOnlyList<string> playerIds) =>
            Task.FromResult<IReadOnlyList<RemoteScoreEntry>>(System.Array.Empty<RemoteScoreEntry>());
    }
}
