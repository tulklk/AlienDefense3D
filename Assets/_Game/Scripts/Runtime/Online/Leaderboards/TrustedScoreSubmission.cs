using System.Threading.Tasks;
using AlienDefense.Leaderboards;

namespace AlienDefense.Online.Leaderboards
{
    /// <summary>The ONLY way a score may reach a public board: a trusted server endpoint (Cloud Code) that reads the
    /// player id from its own auth context, recomputes the score from the raw run values, checks progression, rejects
    /// replays and rate-limits. The client never writes a leaderboard score directly.
    ///
    /// Queue states on the client (PlayerProfileService pending submissions, saved in the JSON profile):
    ///   Pending  - confirmed victory waiting to be sent (also after a crash mid-send: the resend is idempotent).
    ///   Backoff  - retryable failure; next attempt after an exponential delay, given up after a bounded count.
    ///   Blocked  - NeedsReplay (campaign order not verified on the server yet) or OutdatedClient; not retried
    ///              automatically, kept until unblocked or expired.
    ///   Removed  - Accepted / Duplicate (the server holds it and the leaderboard is in sync) or Rejected (invalid).</summary>
    public interface ITrustedScoreSubmitter
    {
        /// <summary>False when no verified endpoint exists for the running UGS environment.</summary>
        bool IsAvailable { get; }

        Task<SubmissionOutcome> SubmitAsync(ScoreSubmission submission);

        /// <summary>Asks the server for a run ticket when a campaign level starts (start_campaign_run): the server
        /// records the REAL start time for this run id, so a later victory cannot claim more combat time than passed.
        /// Best effort - a failure never blocks the level; that run is then simply not ticketed.</summary>
        Task<RunTicketResult> StartRunAsync(string runId, string levelId) => Task.FromResult(RunTicketResult.Unavailable);

        /// <summary>The server's current Galactic Season (get_galactic_season); null = not available.</summary>
        Task<GalacticSeasonAnswer> GetSeasonAsync() => Task.FromResult<GalacticSeasonAnswer>(null);

        /// <summary>Public scores of a list of players, read server-side (get_friends_scores); null = not available.</summary>
        Task<FriendsScoresAnswer> GetFriendsScoresAsync(string boardKey, System.Collections.Generic.IReadOnlyList<string> playerIds) =>
            Task.FromResult<FriendsScoresAnswer>(null);
    }

    public enum RunTicketStatus
    {
        Issued,
        Unavailable,
        Rejected,
        Throttled,
        Failed
    }

    public readonly struct RunTicketResult
    {
        public RunTicketResult(RunTicketStatus status, string reason = null, long issuedAtUnixMs = 0)
        {
            Status = status;
            Reason = reason;
            IssuedAtUnixMs = issuedAtUnixMs;
        }

        public RunTicketStatus Status { get; }
        public string Reason { get; }
        public long IssuedAtUnixMs { get; }

        public static RunTicketResult Unavailable => new RunTicketResult(RunTicketStatus.Unavailable, "unavailable");
    }

    /// <summary>No trusted endpoint for this environment: nothing is ever submitted (read-only online board).</summary>
    public sealed class UnavailableTrustedScoreSubmitter : ITrustedScoreSubmitter
    {
        public bool IsAvailable => false;

        public Task<SubmissionOutcome> SubmitAsync(ScoreSubmission submission) => Task.FromResult<SubmissionOutcome>(SubmissionStatus.RetryLater);
    }
}
