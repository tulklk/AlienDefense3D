using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AlienDefense.Leaderboards;
using AlienDefense.Online.Authentication;
using AlienDefense.Online.Leaderboards;
using NUnit.Framework;

namespace AlienDefense.Tests.EditMode
{
    /// <summary>Client side of the run tickets (start_campaign_run): what is sent, how answers map, and that a ticket is
    /// only requested when the game is really online on the environment submissions are enabled for.</summary>
    public class RunTicketClientTests
    {
        private sealed class Auth : IPlayerAuthenticationService
        {
            public PlayerAuthState State => PlayerAuthState.AuthenticatedAnonymous;
            public string PlayerId => "player-A-0001";
            public bool IsAuthorized { get; set; } = true;
            public string EnvironmentName { get; set; } = "development";
            public bool HasCachedSession => true;
            public bool IsAnonymous => true;
            public bool IsBusy => false;
            public AuthError LastError => default;
            public float SecondsUntilAutoRetry => -1f;
            public event Action<PlayerAuthState> StateChanged { add { } remove { } }
            public event Action<string> PlayerIdChanged { add { } remove { } }
            public Task InitializeAsync() => Task.CompletedTask;
            public Task<bool> SignInAnonymouslyAsync() => Task.FromResult(true);
            public Task<bool> RetryAsync() => Task.FromResult(true);
            public bool IsProviderAvailable(string providerKey) => false;
            public bool IsLinkedTo(string providerKey) => false;
            public Task<AccountLinkResult> LinkProviderAsync(string providerKey) => Task.FromResult(AccountLinkResult.ProviderUnavailable);
        }

        private sealed class EmptyBackend : ILeaderboardsBackend
        {
            public Task<RemoteScoresPage> GetScoresAsync(string boardId, int offset, int limit) => Task.FromResult<RemoteScoresPage>(null);
            public Task<RemoteScoreEntry?> GetPlayerScoreAsync(string boardId) => Task.FromResult<RemoteScoreEntry?>(null);
            public Task<IReadOnlyList<RemoteScoreEntry>> GetPlayerRangeAsync(string boardId, int rangeLimit) =>
                Task.FromResult<IReadOnlyList<RemoteScoreEntry>>(new List<RemoteScoreEntry>());
        }

        private sealed class Submitter : ITrustedScoreSubmitter
        {
            public readonly List<string> Started = new List<string>();
            public bool IsAvailable => true;
            public Task<SubmissionOutcome> SubmitAsync(ScoreSubmission submission) => Task.FromResult<SubmissionOutcome>(SubmissionStatus.Accepted);

            public Task<RunTicketResult> StartRunAsync(string runId, string levelId)
            {
                Started.Add(runId + "@" + levelId);
                return Task.FromResult(new RunTicketResult(RunTicketStatus.Issued, null, 123));
            }
        }

        private sealed class FailingSubmitter : ITrustedScoreSubmitter
        {
            public bool Hang;
            public int Calls;
            public bool IsAvailable => true;
            public Task<SubmissionOutcome> SubmitAsync(ScoreSubmission submission) => Task.FromResult<SubmissionOutcome>(SubmissionStatus.RetryLater);

            public Task<RunTicketResult> StartRunAsync(string runId, string levelId)
            {
                Calls++;
                if (Hang) return new TaskCompletionSource<RunTicketResult>().Task; // network timeout: never answers
                throw new System.Net.WebException("network down");
            }
        }

        [Test]
        public void NetworkFailure_IsSwallowed_AndReportedAsFailed()
        {
            var submitter = new FailingSubmitter();
            var adapter = new UgsLeaderboardAdapter(new Auth(), new EmptyBackend(), submitter, "board", submissionEnvironment: "development");
            Assert.DoesNotThrow(() => adapter.BeginRun("run-netfail1", "level_01"));
            Assert.AreEqual(1, submitter.Calls);
            Assert.AreEqual(RunTicketStatus.Failed, adapter.LastRunTicket?.Status);
            adapter.Dispose();
        }

        [Test]
        public void HangingRequest_NeverBlocksTheLevelStart()
        {
            var submitter = new FailingSubmitter { Hang = true };
            var adapter = new UgsLeaderboardAdapter(new Auth(), new EmptyBackend(), submitter, "board", submissionEnvironment: "development");
            var watch = System.Diagnostics.Stopwatch.StartNew();
            adapter.BeginRun("run-hang0001", "level_01"); // fire and forget
            Assert.Less(watch.ElapsedMilliseconds, 50, "BeginRun returned at once");
            Assert.IsNull(adapter.LastRunTicket, "still pending - no result invented");
            adapter.Dispose();
        }

        [Test]
        public void SdkErrors_FromCloudCode_MapToFailed_NotThrown()
        {
            var submitter = new CloudCodeScoreSubmitter(2, startCall: (e, a) => Task.FromException<RunTicketAnswer>(new InvalidOperationException("boom")));
            // Non-Cloud-Code exceptions surface from the submitter; the adapter is the layer that must contain them.
            var adapter = new UgsLeaderboardAdapter(new Auth(), new EmptyBackend(), submitter, "board", submissionEnvironment: "development");
            Assert.DoesNotThrow(() => adapter.BeginRun("run-sdkerr01", "level_01"));
            Assert.AreEqual(RunTicketStatus.Failed, adapter.LastRunTicket?.Status);
            adapter.Dispose();
        }

        [Test]
        public void TicketAnswers_MapToStatuses()
        {
            Assert.AreEqual(RunTicketStatus.Issued, CloudCodeScoreSubmitter.MapTicket(new RunTicketAnswer { status = "issued", issuedAt = 5 }).Status);
            Assert.AreEqual(5, CloudCodeScoreSubmitter.MapTicket(new RunTicketAnswer { status = "issued", issuedAt = 5 }).IssuedAtUnixMs);
            Assert.AreEqual(RunTicketStatus.Rejected, CloudCodeScoreSubmitter.MapTicket(new RunTicketAnswer { status = "rejected", reason = "run_id_reused" }).Status);
            Assert.AreEqual(RunTicketStatus.Throttled, CloudCodeScoreSubmitter.MapTicket(new RunTicketAnswer { status = "throttled" }).Status);
            Assert.AreEqual(RunTicketStatus.Unavailable, CloudCodeScoreSubmitter.MapTicket(new RunTicketAnswer { status = "disabled" }).Status);
            Assert.AreEqual(RunTicketStatus.Failed, CloudCodeScoreSubmitter.MapTicket(null).Status);
        }

        /// <summary>The Cloud Code SDK deserializes strictly: a member the script returns but the answer class lacks
        /// throws (found by the dev E2E). These are every key the two scripts return.</summary>
        [Test]
        public void AnswerClasses_DeclareEveryFieldTheScriptsReturn()
        {
            foreach (string f in new[] { "status", "reason", "runId", "levelId", "issuedAt", "expiresAt", "retryAfterSeconds" })
            {
                Assert.IsNotNull(typeof(RunTicketAnswer).GetField(f), "RunTicketAnswer." + f);
            }

            foreach (string f in new[] { "status", "reason", "synced", "campaignScore", "formulaVersion", "requiredLevelId", "retryAfterSeconds" })
            {
                Assert.IsNotNull(typeof(CampaignRunAnswer).GetField(f), "CampaignRunAnswer." + f);
            }
        }

        [Test]
        public void StartRun_SendsOnlyRunLevelAndVersion()
        {
            Dictionary<string, object> sent = null;
            string endpoint = null;
            var submitter = new CloudCodeScoreSubmitter(2, startCall: (e, args) =>
            {
                endpoint = e;
                sent = args;
                return Task.FromResult(new RunTicketAnswer { status = "issued", issuedAt = 42 });
            });

            RunTicketResult r = submitter.StartRunAsync("run-12345678", "level_02").GetAwaiter().GetResult();
            Assert.AreEqual(RunTicketStatus.Issued, r.Status);
            Assert.AreEqual("start_campaign_run", endpoint);
            CollectionAssert.AreEquivalent(new[] { "runId", "levelId", "clientVersion" }, sent.Keys, "no player id, no score, no time");
            Assert.AreEqual("run-12345678", sent["runId"]);
            Assert.AreEqual("level_02", sent["levelId"]);
        }

        [Test]
        public void Rejections_ForTicketReasons_DropTheRun_NotRetry()
        {
            foreach (string reason in new[] { "ticket_required", "ticket_level_mismatch", "ticket_expired", "duration_exceeds_ticket" })
            {
                SubmissionOutcome o = CloudCodeScoreSubmitter.Map(new CampaignRunAnswer { status = "rejected", reason = reason });
                Assert.AreEqual(SubmissionStatus.Rejected, o.Status, reason);
            }
        }

        [Test]
        public void Adapter_RequestsATicket_OnlyWhenOnlineOnTheSubmissionEnvironment()
        {
            var auth = new Auth();
            var submitter = new Submitter();
            var adapter = new UgsLeaderboardAdapter(auth, new EmptyBackend(), submitter, "board", submissionEnvironment: "development");

            adapter.BeginRun("run-online01", "level_01");
            CollectionAssert.AreEqual(new[] { "run-online01@level_01" }, submitter.Started);
            Assert.AreEqual(RunTicketStatus.Issued, adapter.LastRunTicket?.Status);

            auth.IsAuthorized = false;
            adapter.BeginRun("run-offline1", "level_01");
            auth.IsAuthorized = true;
            auth.EnvironmentName = "production"; // build enabled for development only
            adapter.BeginRun("run-wrongenv", "level_01");
            Assert.AreEqual(1, submitter.Started.Count, "offline / wrong environment: no request");
            Assert.AreEqual(RunTicketStatus.Unavailable, adapter.LastRunTicket?.Status);
            adapter.Dispose();
        }
    }
}
