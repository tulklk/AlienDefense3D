using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using AlienDefense.Core;
using AlienDefense.Leaderboards;
using AlienDefense.Online;
using AlienDefense.Online.Authentication;
using AlienDefense.Online.Leaderboards;
using Unity.Services.Authentication;
using Unity.Services.CloudCode;
using Unity.Services.Leaderboards;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.EditorTools.Online
{
    /// <summary>End-to-end check of the trusted submission pipeline against the REAL development backend.
    /// Play mode (MainMenu loaded), Editor environment override = development (menu AlienDefense/Online/Editor
    /// Environment). Refuses to run on production. Writes a PASS/FAIL report to Logs/LeaderboardE2E_*.txt.
    ///
    /// It uses the game's own services (LeaderboardService.RecordVictory -> queue -> Cloud Code -> Cloud Save ->
    /// Leaderboards -> read back) for account A, raw Cloud Code calls for server-side rejections, and a second
    /// anonymous Authentication profile ("e2e_b") for account B; account A is signed back in at the end
    /// (SignOut without clearing credentials keeps A's session token).
    /// The local profile is modified by RecordVictory: back it up / restore it around the run.</summary>
    public static class LeaderboardE2ERunner
    {
        const string Board = "galactic_campaign_alltime";
        static readonly StringBuilder Report = new StringBuilder();
        static int _pass, _fail;
        static bool _running;

        [MenuItem("AlienDefense/Online/Run Development E2E (Play mode)")]
        public static void Run()
        {
            if (_running) return;
            _ = RunAsync();
        }

        public static string LastReportPath { get; private set; }
        public static bool IsRunning => _running;

        static void Check(string name, bool ok, string detail = "")
        {
            if (ok) _pass++;
            else _fail++;
            string line = (ok ? "PASS  " : "FAIL  ") + name + (string.IsNullOrEmpty(detail) ? string.Empty : "  -> " + detail);
            Report.AppendLine(line);
            Debug.Log("[E2E] " + line);
        }

        static void Note(string text)
        {
            Report.AppendLine("      " + text);
            Debug.Log("[E2E] " + text);
        }

        static async Task RunAsync()
        {
            _running = true;
            _pass = _fail = 0;
            Report.Clear();
            Report.AppendLine("Galactic leaderboard E2E - " + DateTime.UtcNow.ToString("u"));
            try
            {
                await Body();
            }
            catch (Exception e)
            {
                Check("runner exception", false, e.GetType().Name + ": " + e.Message);
            }
            finally
            {
                Report.AppendLine("TOTAL pass=" + _pass + " fail=" + _fail);
                Directory.CreateDirectory("Logs");
                LastReportPath = Path.Combine("Logs", "LeaderboardE2E_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss") + ".txt");
                File.WriteAllText(LastReportPath, Report.ToString());
                Debug.Log("[E2E] report: " + LastReportPath + " (pass " + _pass + ", fail " + _fail + ")");
                _running = false;
            }
        }

        static async Task Body()
        {
            if (!EditorApplication.isPlaying) throw new InvalidOperationException("enter Play mode first");
            var root = UnityEngine.Object.FindFirstObjectByType<ApplicationCompositionRoot>();
            ApplicationServices services = root != null ? root.Services : null;
            if (services == null || services.Leaderboard == null) throw new InvalidOperationException("services not ready");
            IPlayerAuthenticationService auth = services.PlayerAuthentication;
            LeaderboardService lb = services.Leaderboard;
            var adapter = (UgsLeaderboardAdapter)typeof(ApplicationCompositionRoot)
                .GetField("_onlineLeaderboard", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(root);

            // ---- safety: development only
            Check("environment selected = development", UgsEnvironment.Selected == UgsEnvironment.Development, UgsEnvironment.Selected);
            Check("services initialized on development", auth.EnvironmentName == UgsEnvironment.Development, auth.EnvironmentName);
            if (UgsEnvironment.Selected != UgsEnvironment.Development || auth.EnvironmentName != UgsEnvironment.Development)
            {
                Note("ABORTED: not on development - nothing was sent");
                return;
            }

            await WaitUntil(() => auth.IsAuthorized, 30);
            string originalPlayer = auth.PlayerId;

            // Fresh anonymous accounts every run (development only), so "accepted" checks are repeatable. SignOut keeps
            // the cached session of the original account; it is signed back in at the end.
            string suffix = Guid.NewGuid().ToString("N").Substring(0, 8);
            AuthenticationService.Instance.SignOut();
            AuthenticationService.Instance.SwitchProfile("e2e_a_" + suffix);
            await AuthenticationService.Instance.SignInAnonymouslyAsync();
            await WaitUntil(() => auth.IsAuthorized && auth.PlayerId != originalPlayer, 30);
            Check("signed in (fresh account A)", auth.IsAuthorized && auth.PlayerId != originalPlayer, Short(auth.PlayerId));
            string playerA = auth.PlayerId;
            Check("submission pipeline enabled", lb.IsOnline);

            // ---- run tickets (development = "enforce"): the server must have seen a run start, at server time
            string noTicket = NewRun("e2e-nt");
            CampaignRunAnswer r0 = await Raw(Args(noTicket, "level_01", 80, 60));
            Check("improvement without a run ticket -> rejected ticket_required", r0 != null && r0.status == "rejected" && r0.reason == "ticket_required", Show(r0));
            string fast = NewRun("e2e-fast");
            RunTicketAnswer t0 = await StartTicket(fast, "level_01");
            Check("run ticket issued with server time", t0 != null && t0.status == "issued" && t0.issuedAt > 0, t0 == null ? "no answer" : t0.status + " " + t0.reason);
            r0 = await Raw(Args(fast, "level_01", 100, 600));
            Check("claiming more game time than passed -> rejected duration_exceeds_ticket", r0 != null && r0.status == "rejected" && r0.reason == "duration_exceeds_ticket", Show(r0));
            RunTicketAnswer again = await StartTicket(fast, "level_01");
            Check("ticket resend keeps the original start time", again != null && t0 != null && again.issuedAt == t0.issuedAt, again?.issuedAt + " vs " + t0?.issuedAt);
            RunTicketAnswer reused = await StartTicket(fast, "level_02");
            Check("same run id for another level -> rejected run_id_reused", reused != null && reused.status == "rejected" && reused.reason == "run_id_reused", reused?.status + " " + reused?.reason);

            // Pre-issue the tickets of every run that will be ACCEPTED below, then let 16 s of real time pass once:
            // 16 s x2 speed + 30 s slack >= the 60 s of combat time each run reports.
            string runA1 = NewRun("e2e-a1"), run1 = NewRun("e2e-dup"), runL3 = NewRun("e2e-l3"), runL2 = NewRun("e2e-l2");
            await StartTicket(runA1, "level_01");
            await StartTicket(run1, "level_01");
            await StartTicket(runL3, "level_03");
            await StartTicket(runL2, "level_02");
            Note("waiting 16 s of real time for the tickets to age...");
            await Task.Delay(16000);

            // ---- A1: first victory through the game's queue
            SubmissionOutcome? o = await Victory(lb, adapter, "level_01", 80, 60, runId: runA1);
            Check("A L1 80% accepted + synced", o.HasValue && o.Value.Status == SubmissionStatus.Accepted, Describe(o));
            int expected = LeaderboardScoring.RunScoreV2(new LevelScoreRule { BasePoints = 1000 }, 80);
            Check("server score = client v2 prediction", o.HasValue && o.Value.CampaignScore == expected, (o?.CampaignScore ?? 0) + " vs " + expected);
            LeaderboardPage page = await ReadBoard(lb);
            Check("board shows A with the server score", page.PlayerEntry != null && page.PlayerEntry.Score == expected,
                page.PlayerEntry != null ? "#" + page.PlayerEntry.Rank + " " + page.PlayerEntry.Score : page.Status.ToString());

            // ---- A2: lower replay
            o = await Victory(lb, adapter, "level_01", 40, 60);
            Check("A L1 40% -> not improved (dropped as duplicate)", o.HasValue && o.Value.Status == SubmissionStatus.Duplicate, Describe(o));
            page = await ReadBoard(lb);
            Check("campaign score unchanged after a worse replay", page.PlayerEntry != null && page.PlayerEntry.Score == expected, page.PlayerEntry?.Score.ToString());

            // ---- A3: same runId sent again (raw) -> duplicate, no double points
            CampaignRunAnswer r = await Raw(Args(run1, "level_01", 90, 60));
            Check("raw L1 90% accepted (ticketed)", r != null && r.status == "accepted" && r.synced, Show(r));
            int afterImprove = r != null ? r.campaignScore : 0;
            r = await Raw(Args(run1, "level_01", 90, 60));
            Check("same runId again -> duplicate, synced, same total", r != null && r.status == "duplicate" && r.synced && r.campaignScore == afterImprove, Show(r));

            // ---- A4: campaign order + unblock through the game's queue
            o = await Victory(lb, adapter, "level_03", 50, 60, runId: runL3);
            Check("A L3 before L2 -> needs replay (level_02)", o.HasValue && o.Value.Status == SubmissionStatus.NeedsReplay && o.Value.RequiredLevelId == "level_02", Describe(o));
            Check("blocked locally, not dropped", lb.FirstBlockedReason == "replay:level_02", lb.FirstBlockedReason);
            o = await Victory(lb, adapter, "level_02", 100, 60, settleSeconds: 6, runId: runL2);
            Check("A L2 100% accepted; blocked L3 resent and accepted", lb.PendingSubmissionCount == 0 && lb.FirstBlockedReason == null, Describe(o) + " pending=" + lb.PendingSubmissionCount);
            int total = afterImprove - LeaderboardScoring.RunScoreV2(new LevelScoreRule { BasePoints = 1000 }, 90)
                        + LeaderboardScoring.RunScoreV2(new LevelScoreRule { BasePoints = 1000 }, 90)
                        + LeaderboardScoring.RunScoreV2(new LevelScoreRule { BasePoints = 1400 }, 100)
                        + LeaderboardScoring.RunScoreV2(new LevelScoreRule { BasePoints = 1800 }, 50);
            page = await ReadBoard(lb);
            Check("board total = sum of per-level bests", page.PlayerEntry != null && page.PlayerEntry.Score == total, (page.PlayerEntry?.Score ?? 0) + " vs " + total);
            Check("own entry carries server per-level bests", page.PlayerEntry?.ServerLevelBests != null && page.PlayerEntry.ServerLevelBests.Count == 3,
                page.PlayerEntry?.ServerLevelBests != null ? string.Join(",", page.PlayerEntry.ServerLevelBests) : "none");

            // ---- server-side rejections (raw: the client would never send these)
            r = await Raw(Args("e2e-fast-" + Guid.NewGuid().ToString("N").Substring(0, 8), "level_01", 100, 10));
            Check("implausible duration -> rejected", r != null && r.status == "rejected" && r.reason == "implausible_duration", Show(r));
            var badHp = Args("e2e-hp-" + Guid.NewGuid().ToString("N").Substring(0, 8), "level_01", 100, 300);
            badHp["hpPercent"] = 150;
            r = await Raw(badHp);
            Check("HP out of range -> rejected", r != null && r.status == "rejected" && r.reason == "bad_hp", Show(r));
            var unknown = Args("e2e-lvl-" + Guid.NewGuid().ToString("N").Substring(0, 8), "level_99", 100, 300);
            r = await Raw(unknown);
            Check("unknown level -> rejected", r != null && r.status == "rejected", Show(r));
            var loss = Args("e2e-loss-" + Guid.NewGuid().ToString("N").Substring(0, 8), "level_01", 100, 300);
            loss["victory"] = false;
            r = await Raw(loss);
            Check("defeat -> rejected", r != null && r.status == "rejected" && r.reason == "not_a_victory", Show(r));
            var old = Args("e2e-old-" + Guid.NewGuid().ToString("N").Substring(0, 8), "level_01", 100, 300);
            old["formulaVersion"] = 1;
            r = await Raw(old);
            Check("formula v1 client -> outdated_client", r != null && r.status == "outdated_client", Show(r));

            // ---- forged identity / score are ignored
            var forged = Args("e2e-forge-" + Guid.NewGuid().ToString("N").Substring(0, 8), "level_01", 0, 300);
            forged["playerId"] = "someone-else";
            forged["score"] = 999999;
            r = await Raw(forged);
            Check("forged playerId/score ignored (own record, not improved)", r != null && r.status == "not_improved" && r.campaignScore == total, Show(r));

            // ---- direct client write (bypassing Cloud Code). Score 1 is below A's best, so a "Best score" board
            //      stays unchanged even when it is NOT blocked: the test cannot pollute the board.
            string direct;
            try
            {
                await LeaderboardsService.Instance.AddPlayerScoreAsync(Board, 1);
                direct = "ALLOWED (Access Control statement not active)";
            }
            catch (Exception e)
            {
                direct = "BLOCKED: " + e.GetType().Name + " " + e.Message;
            }

            Note("direct client write: " + direct);
            Check("direct client write blocked by Access Control", direct.StartsWith("BLOCKED", StringComparison.Ordinal)
                && (direct.Contains("403") || direct.IndexOf("restricted", StringComparison.OrdinalIgnoreCase) >= 0 || direct.Contains("Unauthorized")), direct);
            page = await ReadBoard(lb);
            Check("board unchanged after the direct write attempt", page.PlayerEntry != null && page.PlayerEntry.Score == total, page.PlayerEntry?.Score.ToString());

            // ---- account B (second anonymous profile)
            AuthenticationService.Instance.SignOut(); // credentials kept: A's session token stays cached
            AuthenticationService.Instance.SwitchProfile("e2e_b_" + suffix);
            await AuthenticationService.Instance.SignInAnonymouslyAsync();
            string playerB = AuthenticationService.Instance.PlayerId;
            Check("account B signed in (different id)", playerB != playerA, Short(playerB));
            string runB = NewRun("e2e-b1");
            await StartTicket(runB, "level_01"); // B's own ticket: A's tickets do not exist for B
            await Task.Delay(16000);
            r = await Raw(Args(runB, "level_01", 100, 60));
            Check("B L1 100% accepted", r != null && r.status == "accepted" && r.synced && r.campaignScore == 1750, Show(r));
            var scores = await LeaderboardsService.Instance.GetScoresAsync(Board);
            bool bSeesA = false, bSeesB = false;
            int rankA = -1, rankB = -1;
            foreach (var e in scores.Results)
            {
                if (e.PlayerId == playerA) { bSeesA = true; rankA = e.Rank; }
                if (e.PlayerId == playerB) { bSeesB = true; rankB = e.Rank; }
            }

            Check("B reads the board and sees A and B", bSeesA && bSeesB, "rankA=" + rankA + " rankB=" + rankB);
            Check("ranks ordered by score (A " + total + " > B 1750)", total > 1750 ? rankA < rankB : rankA > rankB, "rankA=" + rankA + " rankB=" + rankB);

            // ---- back to A
            AuthenticationService.Instance.SignOut();
            AuthenticationService.Instance.SwitchProfile("e2e_a_" + suffix);
            await AuthenticationService.Instance.SignInAnonymouslyAsync();
            Check("account A restored (same id)", AuthenticationService.Instance.PlayerId == playerA, Short(AuthenticationService.Instance.PlayerId));
            await Task.Delay(1500);
            var aScores = await LeaderboardsService.Instance.GetScoresAsync(Board);
            bool aSeesB = false;
            foreach (var e in aScores.Results) aSeesB |= e.PlayerId == playerB;
            Check("A reads the board and sees B", aSeesB);

            // ---- back to the original (pre-test) account of this Editor
            AuthenticationService.Instance.SignOut();
            AuthenticationService.Instance.SwitchProfile("default");
            await AuthenticationService.Instance.SignInAnonymouslyAsync();
            Check("original account restored (same id)", AuthenticationService.Instance.PlayerId == originalPlayer, Short(AuthenticationService.Instance.PlayerId));
        }

        // ------------------------------------------------------------------ helpers

        static string NewRun(string prefix) => prefix + "-" + Guid.NewGuid().ToString("N").Substring(0, 10);

        static async Task<RunTicketAnswer> StartTicket(string runId, string level)
        {
            try
            {
                var args = new Dictionary<string, object> { { "runId", runId }, { "levelId", level }, { "clientVersion", Application.version + "-e2e" } };
                Task<RunTicketAnswer> call = CloudCodeService.Instance.CallEndpointAsync<RunTicketAnswer>(CloudCodeScoreSubmitter.StartEndpointName, args);
                Task done = await Task.WhenAny(call, Task.Delay(30000));
                return done == call ? call.Result : null;
            }
            catch (CloudCodeException e)
            {
                Note("start_campaign_run error: " + e.Reason);
                return null;
            }
        }

        static async Task<SubmissionOutcome?> Victory(LeaderboardService lb, UgsLeaderboardAdapter adapter, string level, int hp, int seconds,
            int settleSeconds = 3, string runId = null)
        {
            DateTime before = adapter.LastSubmissionUtc;
            runId = runId ?? "e2e-" + level + "-" + Guid.NewGuid().ToString("N").Substring(0, 10);
            var report = new AlienDefense.Missions.BattleMissionReport(level, runId, true, hp, 10, 0, 1, 50, 3, 1, seconds);
            RunValidation v = lb.RecordVictory(report);
            if (v != RunValidation.Valid)
            {
                Note("RecordVictory " + level + " -> " + v);
                return null;
            }

            await WaitUntil(() => adapter.LastSubmissionUtc != before, 30);
            await Task.Delay(settleSeconds * 1000); // chained sends (unblocked runs) settle
            return adapter.LastSubmissionOutcome;
        }

        static async Task<LeaderboardPage> ReadBoard(LeaderboardService lb)
        {
            await Task.Delay(5500); // past the adapter's 5 s refresh throttle: a real server read
            var tcs = new TaskCompletionSource<LeaderboardPage>();
            lb.Request(new LeaderboardQuery(LeaderboardCategory.Global, null, 0, 50), true, p => tcs.TrySetResult(p));
            Task done = await Task.WhenAny(tcs.Task, Task.Delay(20000));
            return done == tcs.Task ? tcs.Task.Result : new LeaderboardPage { Status = LeaderboardPageStatus.Timeout };
        }

        static Dictionary<string, object> Args(string runId, string level, int hp, int seconds) => new Dictionary<string, object>
        {
            { "runId", runId }, { "levelId", level }, { "victory", true }, { "hpPercent", hp }, { "combatSeconds", seconds },
            { "formulaVersion", 2 }, { "clientVersion", Application.version + "-e2e" },
        };

        static async Task<CampaignRunAnswer> Raw(Dictionary<string, object> args)
        {
            try
            {
                Task<CampaignRunAnswer> call = CloudCodeService.Instance.CallEndpointAsync<CampaignRunAnswer>(CloudCodeScoreSubmitter.EndpointName, args);
                Task done = await Task.WhenAny(call, Task.Delay(30000));
                return done == call ? call.Result : null;
            }
            catch (CloudCodeException e)
            {
                Note("Cloud Code error: " + e.Reason + " " + e.Message);
                return null;
            }
        }

        static async Task WaitUntil(Func<bool> condition, int seconds)
        {
            DateTime end = DateTime.UtcNow.AddSeconds(seconds);
            while (!condition() && DateTime.UtcNow < end) await Task.Delay(250);
        }

        static string Describe(SubmissionOutcome? o) => o.HasValue
            ? o.Value.Status + " reason=" + o.Value.Reason + " level=" + o.Value.RequiredLevelId + " campaign=" + o.Value.CampaignScore
            : "no answer";

        static string Show(CampaignRunAnswer r) => r == null ? "no answer"
            : r.status + " reason=" + r.reason + " synced=" + r.synced + " campaign=" + r.campaignScore + " f=" + r.formulaVersion + " req=" + r.requiredLevelId;

        static string Short(string id) => string.IsNullOrEmpty(id) ? "-" : ".." + id.Substring(Math.Max(0, id.Length - 6));
    }
}
