using System;

namespace AlienDefense.Leaderboards
{
    /// <summary>One verified-by-client victory sent to an online board. The server must recompute the score from
    /// the raw values (never trust <see cref="ClaimedScore"/>), check the run id for replays and rate-limit.</summary>
    public readonly struct ScoreSubmission
    {
        public readonly string RunId;
        public readonly string LevelId;
        public readonly int HpPercent;
        public readonly int CombatSeconds;
        public readonly int ClaimedScore;
        public readonly long ClientUtcTicks;

        public ScoreSubmission(string runId, string levelId, int hpPercent, int combatSeconds, int claimedScore, long clientUtcTicks)
        {
            RunId = runId;
            LevelId = levelId;
            HpPercent = hpPercent;
            CombatSeconds = combatSeconds;
            ClaimedScore = claimedScore;
            ClientUtcTicks = clientUtcTicks;
        }
    }

    public enum SubmissionStatus
    {
        /// <summary>Server stored the result AND the leaderboard holds the new campaign total.</summary>
        Accepted = 0,

        /// <summary>Already processed (or not an improvement) AND the leaderboard is in sync: drop locally.</summary>
        Duplicate = 1,

        /// <summary>Invalid for good (bad values): drop locally, tell the player it could not be verified.</summary>
        Rejected = 2,

        /// <summary>Retryable (network, 429, 5xx, timeout, state saved but leaderboard not yet synced): keep, back off.</summary>
        RetryLater = 3,

        /// <summary>Campaign order not met on the server (earlier level has no verified win yet): keep it BLOCKED, not
        /// retried automatically; unblocked after another victory of this account is accepted.</summary>
        NeedsReplay = 4,

        /// <summary>Server uses another score formula version: keep it BLOCKED until the game is updated.</summary>
        OutdatedClient = 5
    }

    /// <summary>Full answer to one submission. Implicitly built from a bare status (tests, simple adapters).</summary>
    public readonly struct SubmissionOutcome
    {
        public readonly SubmissionStatus Status;
        public readonly string Reason;
        public readonly string RequiredLevelId;
        public readonly int CampaignScore;
        public readonly int RetryAfterSeconds;

        public SubmissionOutcome(SubmissionStatus status, string reason = null, string requiredLevelId = null, int campaignScore = 0, int retryAfterSeconds = 0)
        {
            Status = status;
            Reason = reason;
            RequiredLevelId = requiredLevelId;
            CampaignScore = campaignScore;
            RetryAfterSeconds = retryAfterSeconds;
        }

        public static implicit operator SubmissionOutcome(SubmissionStatus status) => new SubmissionOutcome(status);
    }

    /// <summary>A season's final, server-verified rank of this player (the only thing a rank reward may be paid on).</summary>
    public readonly struct VerifiedSeasonResult
    {
        public readonly string SeasonId;
        public readonly int FinalRank;
        public readonly bool SeasonClosed;
        public readonly bool ServerVerified;

        public VerifiedSeasonResult(string seasonId, int finalRank, bool seasonClosed, bool serverVerified)
        {
            SeasonId = seasonId;
            FinalRank = finalRank;
            SeasonClosed = seasonClosed;
            ServerVerified = serverVerified;
        }
    }

    /// <summary>Boundary to a real online leaderboard backend (authenticated identity, server-side validation,
    /// seasons). The app uses AlienDefense.Online.Leaderboards.UgsLeaderboardAdapter (Unity Leaderboards, read-only
    /// until a trusted submitter exists); <see cref="NotConfiguredLeaderboardAdapter"/> when no board id is configured. Callbacks may arrive on a
    /// later frame; the service ignores answers to requests it already timed out or replaced.</summary>
    public interface ILeaderboardRemoteAdapter
    {
        /// <summary>False = no backend in this build: online tabs show the honest "not connected" state.</summary>
        bool IsConfigured { get; }

        /// <summary>True only when a TRUSTED submission path exists (server recomputes and validates the score). A
        /// read-only adapter returns false and no victory is ever queued for upload.</summary>
        bool CanSubmitScores { get; }

        void FetchPage(LeaderboardQuery query, Action<LeaderboardPage> onDone);

        void Submit(ScoreSubmission submission, Action<SubmissionOutcome> onDone);

        /// <summary>Last submission answer of this app session (survives scene loads); null when none yet.</summary>
        SubmissionOutcome? LastSubmissionOutcome { get; }

        void FetchSeasonResult(Action<VerifiedSeasonResult?> onDone);

        /// <summary>The current season as the server defines it; null = no season running / not connected.</summary>
        void FetchCurrentSeason(Action<SeasonInfo?> onDone);

        /// <summary>Public / private visibility of this player on public boards. onDone(true) = server acknowledged.</summary>
        void SetVisibility(bool isPublic, Action<bool> onDone);

        /// <summary>A campaign level just started with this run id: request a server-timed run ticket (fire and forget,
        /// never blocks or fails the level). Adapters without a trusted backend do nothing.</summary>
        void BeginRun(string runId, string levelId) { }

        /// <summary>True when this build reads a server-run season board (Seasonal queries go to the remote).</summary>
        bool HasSeasonBoard => false;
    }

    /// <summary>Optional: an adapter that keeps the last real answer per board (session only), so a reopened panel can
    /// show it immediately - clearly marked as syncing - while a fresh request runs.</summary>
    public interface ILeaderboardCacheSource
    {
        bool TryGetCachedPage(LeaderboardQuery query, out LeaderboardPage page);
    }

    /// <summary>The adapter used while no backend exists. Never fabricates entries.</summary>
    public sealed class NotConfiguredLeaderboardAdapter : ILeaderboardRemoteAdapter
    {
        public bool IsConfigured => false;

        public bool CanSubmitScores => false;

        public void FetchPage(LeaderboardQuery query, Action<LeaderboardPage> onDone)
        {
            var page = new LeaderboardPage
            {
                Status = LeaderboardPageStatus.NotConnected,
                Source = LeaderboardDataSource.Online,
                Query = query,
                Message = "Global leaderboard is not connected yet.",
                FetchedUtc = DateTime.UtcNow,
            };
            onDone?.Invoke(page);
        }

        public void Submit(ScoreSubmission submission, Action<SubmissionOutcome> onDone)
        {
            onDone?.Invoke(SubmissionStatus.RetryLater);
        }

        public SubmissionOutcome? LastSubmissionOutcome => null;

        public void FetchSeasonResult(Action<VerifiedSeasonResult?> onDone)
        {
            onDone?.Invoke(null);
        }

        public void FetchCurrentSeason(Action<SeasonInfo?> onDone)
        {
            onDone?.Invoke(null);
        }

        public void SetVisibility(bool isPublic, Action<bool> onDone)
        {
            onDone?.Invoke(false); // nothing to sync with
        }
    }
}
