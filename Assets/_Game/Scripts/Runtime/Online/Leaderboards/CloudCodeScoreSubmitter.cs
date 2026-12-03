using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AlienDefense.Leaderboards;
using Unity.Services.CloudCode;

namespace AlienDefense.Online.Leaderboards
{
    /// <summary>Answer of the Cloud Code script submit_campaign_run (Assets/_Game/UGS/CloudCode/submit_campaign_run.js).</summary>
    [Serializable]
    public sealed class CampaignRunAnswer
    {
        /// <summary>accepted | duplicate | not_improved | rejected | needs_replay | outdated_client | throttled | busy | disabled</summary>
        public string status;
        public string reason;

        /// <summary>True when the leaderboard holds the server's campaign total after this call.</summary>
        public bool synced;
        public int campaignScore;
        public int formulaVersion;
        public string requiredLevelId;
        public int retryAfterSeconds;
    }

    /// <summary>Answer of the Cloud Code script start_campaign_run (Assets/_Game/UGS/CloudCode/start_campaign_run.js).</summary>
    [Serializable]
    public sealed class RunTicketAnswer
    {
        /// <summary>issued | rejected | throttled | busy | disabled</summary>
        public string status;
        public string reason;

        // Every field the script returns must exist here: the Cloud Code SDK deserializes strictly (an unknown member
        // throws - caught by the dev E2E on 2026-11-23).
        public string runId;
        public string levelId;
        public long issuedAt;
        public long expiresAt;
        public int retryAfterSeconds;
    }

    [Serializable]
    public sealed class SeasonLevelBest
    {
        public string id;
        public int best;
    }

    /// <summary>Answer of get_galactic_season (Assets/_Game/UGS/CloudCode/get_galactic_season.js). Every field the script
    /// returns must exist here (strict deserialization) - a unit test on both sides pins the list.</summary>
    [Serializable]
    public sealed class GalacticSeasonAnswer
    {
        /// <summary>ok | disabled | rejected</summary>
        public string status;
        public string reason;
        public string seasonId;
        public int seasonNumber;
        /// <summary>upcoming | active</summary>
        public string state;
        public long startUtcMs;
        public long endUtcMs;
        /// <summary>Runs whose SERVER ticket started before endUtcMs still count until this time.</summary>
        public long graceEndUtcMs;
        public long serverNowMs;
        /// <summary>Per-season board (galactic_season_s001, ...); closed boards stay as the archive.</summary>
        public string boardId;
        public int score;
        public List<SeasonLevelBest> levels;
        public string previousSeasonId;
        public int previousScore;
        public int previousRank;
        public List<SeasonHistoryEntry> history;
        public bool rewardsEnabled;
    }

    /// <summary>One finished (or closing) season the player took part in, newest first.</summary>
    [Serializable]
    public sealed class SeasonHistoryEntry
    {
        public string seasonId;
        public int seasonNumber;
        public int score;
        /// <summary>1-based final rank on that season's board; 0 = unknown.</summary>
        public int rank;
        public bool finalized;
    }

    [Serializable]
    public sealed class FriendScoreDto
    {
        public string playerId;
        public string playerName;
        public double score;
        public long updatedUtcMs;
    }

    /// <summary>Answer of get_friends_scores (strict deserialization: every returned field is declared here).</summary>
    [Serializable]
    public sealed class FriendsScoresAnswer
    {
        /// <summary>ok | disabled | rejected | error</summary>
        public string status;
        public string reason;
        public string boardId;
        public List<FriendScoreDto> entries;
    }

    /// <summary>Sends one victory to the Cloud Code script "submit_campaign_run" (Cloud Code SDK 2.10:
    /// CloudCodeService.Instance.CallEndpointAsync). Only RAW run values are sent - never a player id (the server reads
    /// it from its auth context) and never a score (the server computes it). Every transport / server failure is
    /// RetryLater; the run id makes a resend idempotent on the server.</summary>
    public sealed class CloudCodeScoreSubmitter : ITrustedScoreSubmitter
    {
        public const string EndpointName = "submit_campaign_run";

        private readonly int _formulaVersion;
        private readonly Func<string, Dictionary<string, object>, Task<CampaignRunAnswer>> _call;
        private readonly Action<string> _log;

        private readonly Func<string, Dictionary<string, object>, Task<RunTicketAnswer>> _startCall;
        private readonly Func<string, Dictionary<string, object>, Task<GalacticSeasonAnswer>> _seasonCall;
        private readonly Func<string, Dictionary<string, object>, Task<FriendsScoresAnswer>> _friendsCall;

        /// <param name="call">Test seam; null = the real Cloud Code SDK.</param>
        /// <param name="startCall">Test seam for start_campaign_run; null = the real Cloud Code SDK.</param>
        public CloudCodeScoreSubmitter(int formulaVersion, Func<string, Dictionary<string, object>, Task<CampaignRunAnswer>> call = null,
            Action<string> log = null, Func<string, Dictionary<string, object>, Task<RunTicketAnswer>> startCall = null,
            Func<string, Dictionary<string, object>, Task<GalacticSeasonAnswer>> seasonCall = null,
            Func<string, Dictionary<string, object>, Task<FriendsScoresAnswer>> friendsCall = null)
        {
            _formulaVersion = formulaVersion;
            _startCall = startCall;
            _seasonCall = seasonCall;
            _friendsCall = friendsCall;
            _call = call ?? ((endpoint, args) => CloudCodeService.Instance.CallEndpointAsync<CampaignRunAnswer>(endpoint, args));
            _log = log;
        }

        public bool IsAvailable => true;

        public CampaignRunAnswer LastAnswer { get; private set; }

        public static Dictionary<string, object> BuildArgs(ScoreSubmission s, int formulaVersion)
        {
            return new Dictionary<string, object>
            {
                { "runId", s.RunId },
                { "levelId", s.LevelId },
                { "victory", true }, // only confirmed victories are ever queued
                { "hpPercent", s.HpPercent },
                { "combatSeconds", s.CombatSeconds },
                { "formulaVersion", formulaVersion },
                { "clientVersion", UnityEngine.Application.version },
            };
        }

        public async Task<SubmissionOutcome> SubmitAsync(ScoreSubmission submission)
        {
            CampaignRunAnswer answer;
            try
            {
                answer = await _call(EndpointName, BuildArgs(submission, _formulaVersion));
            }
            catch (CloudCodeRateLimitedException e)
            {
                _log?.Invoke("[Leaderboard] Cloud Code rate limited (retry after " + e.RetryAfter + " s)");
                return new SubmissionOutcome(SubmissionStatus.RetryLater, "rate_limited", retryAfterSeconds: e.RetryAfter);
            }
            catch (CloudCodeException e)
            {
                // NotFound = script not published; ScriptError = script threw (422); Unauthorized / network / 5xx: all keep
                // the run queued. Exception messages may hold request details - only the reason is logged.
                _log?.Invoke("[Leaderboard] Cloud Code submission failed: " + e.Reason);
                return new SubmissionOutcome(SubmissionStatus.RetryLater, "cloud_code_" + e.Reason);
            }

            LastAnswer = answer;
            return Map(answer);
        }

        public const string FriendsScoresEndpointName = "get_friends_scores";

        /// <summary>Public scores of the caller's VERIFIED friends (the server reads the relationships itself) on "alltime"
        /// or "season"; <paramref name="playerIds"/> can only narrow that set (null/empty = all friends). Null on failure.</summary>
        public async Task<FriendsScoresAnswer> GetFriendsScoresAsync(string boardKey, IReadOnlyList<string> playerIds)
        {
            var args = new Dictionary<string, object> { { "boardId", boardKey } };
            if (playerIds != null && playerIds.Count > 0) args["playerIds"] = new List<string>(playerIds);
            try
            {
                return _friendsCall != null
                    ? await _friendsCall(FriendsScoresEndpointName, args)
                    : await CloudCodeService.Instance.CallEndpointAsync<FriendsScoresAnswer>(FriendsScoresEndpointName, args);
            }
            catch (CloudCodeException e)
            {
                _log?.Invoke("[Leaderboard] Friends scores not available: " + e.Reason);
                return null;
            }
        }

        public const string SeasonEndpointName = "get_galactic_season";

        /// <summary>The server's current season + this player's standing; null on any failure (the UI then shows
        /// "coming soon", never an invented season).</summary>
        public async Task<GalacticSeasonAnswer> GetSeasonAsync()
        {
            try
            {
                return _seasonCall != null
                    ? await _seasonCall(SeasonEndpointName, new Dictionary<string, object>())
                    : await CloudCodeService.Instance.CallEndpointAsync<GalacticSeasonAnswer>(SeasonEndpointName, new Dictionary<string, object>());
            }
            catch (CloudCodeException e)
            {
                _log?.Invoke("[Leaderboard] Season not available: " + e.Reason);
                return null;
            }
        }

        public const string StartEndpointName = "start_campaign_run";

        public async Task<RunTicketResult> StartRunAsync(string runId, string levelId)
        {
            var args = new Dictionary<string, object>
            {
                { "runId", runId },
                { "levelId", levelId },
                { "clientVersion", UnityEngine.Application.version },
            };

            try
            {
                RunTicketAnswer answer = _startCall != null
                    ? await _startCall(StartEndpointName, args)
                    : await CloudCodeService.Instance.CallEndpointAsync<RunTicketAnswer>(StartEndpointName, args);
                return MapTicket(answer);
            }
            catch (CloudCodeRateLimitedException)
            {
                return new RunTicketResult(RunTicketStatus.Throttled, "rate_limited");
            }
            catch (CloudCodeException e)
            {
                // NotFound = script not published in this environment yet: the run is just not ticketed.
                _log?.Invoke("[Leaderboard] Run ticket not issued: " + e.Reason);
                return new RunTicketResult(RunTicketStatus.Failed, "cloud_code_" + e.Reason);
            }
        }

        public static RunTicketResult MapTicket(RunTicketAnswer a)
        {
            if (a == null) return new RunTicketResult(RunTicketStatus.Failed, "empty_answer");
            switch (a.status)
            {
                case "issued": return new RunTicketResult(RunTicketStatus.Issued, null, a.issuedAt);
                case "rejected": return new RunTicketResult(RunTicketStatus.Rejected, a.reason);
                case "throttled": return new RunTicketResult(RunTicketStatus.Throttled, a.reason ?? "throttled");
                case "disabled": return new RunTicketResult(RunTicketStatus.Unavailable, a.reason ?? "disabled");
                default: return new RunTicketResult(RunTicketStatus.Failed, a.reason ?? a.status);
            }
        }

        public static SubmissionOutcome Map(CampaignRunAnswer a)
        {
            if (a == null) return new SubmissionOutcome(SubmissionStatus.RetryLater, "empty_answer");
            SubmissionStatus status;
            switch (a.status)
            {
                case "accepted":
                    status = a.synced ? SubmissionStatus.Accepted : SubmissionStatus.RetryLater; // state saved, board not yet
                    break;
                case "duplicate":
                case "not_improved":
                    status = a.synced ? SubmissionStatus.Duplicate : SubmissionStatus.RetryLater;
                    break;
                case "rejected":
                    status = SubmissionStatus.Rejected;
                    break;
                case "needs_replay":
                    status = SubmissionStatus.NeedsReplay;
                    break;
                case "outdated_client":
                    status = SubmissionStatus.OutdatedClient;
                    break;
                default: // throttled, busy, disabled, unknown
                    status = SubmissionStatus.RetryLater;
                    break;
            }

            return new SubmissionOutcome(status, a.reason ?? a.status, a.requiredLevelId, a.campaignScore, a.retryAfterSeconds);
        }
    }
}
