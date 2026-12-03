using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using AlienDefense.Online;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.EditorTools.Online
{
    /// <summary>Production releases of the Galactic online system, ONE release at a time (Backend/UGS/ONLINE_2_0.md 9):
    /// 1 Galactic Alliance, 2 Galactic Season, 3 Season Rewards. Every release:
    ///  * PLAN (dry run, read-only): project id, environment name + id, each script's remote version / SHA-256 vs local,
    ///    source guards (the script must be enabled for that environment in its OWN source; production tickets must stay
    ///    "observe"; production reward claims must stay off), required boards, Access Control snapshot (no change planned).
    ///  * DEPLOY: plan must be clean -> two confirmations naming the environment -> backup of every remote script ->
    ///    update + publish -> read back and compare hashes.
    ///  * ROLLBACK: restores exactly the scripts of that release from the latest backup (a script that did not exist
    ///    before is deleted). Code only - data written meanwhile (scores, claims, blocks) is NOT reverted.
    /// Nothing here resets a leaderboard, deletes player data or changes Access Control. Output: Logs/Releases/.</summary>
    public static class ReleaseDeployTools
    {
        public sealed class Release
        {
            public string Key;
            public string Title;
            public string[] Scripts;
            public string[] RequiredBoards; // must already exist in the target environment (never created here)
        }

        public static readonly Release[] Releases =
        {
            new Release { Key = "R1_Alliance", Title = "Release 1 - Galactic Alliance", Scripts = new[] { "get_friends_scores" },
                RequiredBoards = new[] { "galactic_campaign_alltime" } },
            new Release { Key = "R2_Season", Title = "Release 2 - Galactic Season",
                Scripts = new[] { "start_campaign_run", "submit_campaign_run", "get_galactic_season", "get_friends_scores" },
                RequiredBoards = new[] { "galactic_campaign_alltime" } }, // + the season boards registered for the environment
            new Release { Key = "R3_Rewards", Title = "Release 3 - Season Rewards", Scripts = new[] { "season_rewards" },
                RequiredBoards = new string[0] },
        };

        private const string ScriptDir = "Assets/_Game/UGS/CloudCode/";
        private const string OutDir = "Logs/Releases";

        // ---------------------------------------------------------------- menus
        [MenuItem("AlienDefense/Online/Releases/Release 1 - Plan (dry run) PRODUCTION")] private static void P1() => _ = PlanAsync(Releases[0], UgsEnvironment.Production);
        [MenuItem("AlienDefense/Online/Releases/Release 1 - DEPLOY PRODUCTION")] private static void D1() => _ = DeployAsync(Releases[0], UgsEnvironment.Production);
        [MenuItem("AlienDefense/Online/Releases/Release 1 - ROLLBACK PRODUCTION")] private static void B1() => _ = RollbackAsync(Releases[0], UgsEnvironment.Production);
        [MenuItem("AlienDefense/Online/Releases/Release 2 - Plan (dry run) PRODUCTION")] private static void P2() => _ = PlanAsync(Releases[1], UgsEnvironment.Production);
        [MenuItem("AlienDefense/Online/Releases/Release 2 - DEPLOY PRODUCTION")] private static void D2() => _ = DeployAsync(Releases[1], UgsEnvironment.Production);
        [MenuItem("AlienDefense/Online/Releases/Release 2 - ROLLBACK PRODUCTION")] private static void B2() => _ = RollbackAsync(Releases[1], UgsEnvironment.Production);
        [MenuItem("AlienDefense/Online/Releases/Release 3 - Plan (dry run) PRODUCTION")] private static void P3() => _ = PlanAsync(Releases[2], UgsEnvironment.Production);
        [MenuItem("AlienDefense/Online/Releases/Release 3 - DEPLOY PRODUCTION")] private static void D3() => _ = DeployAsync(Releases[2], UgsEnvironment.Production);
        [MenuItem("AlienDefense/Online/Releases/Release 3 - ROLLBACK PRODUCTION")] private static void B3() => _ = RollbackAsync(Releases[2], UgsEnvironment.Production);
        [MenuItem("AlienDefense/Online/Releases/Drill - Release 1 deploy + rollback (Development)")]
        private static async void DrillDev()
        {
            if (await DeployAsync(Releases[0], UgsEnvironment.Development)) await RollbackAsync(Releases[0], UgsEnvironment.Development);
        }

        // ---------------------------------------------------------------- plan
        public sealed class ScriptPlan
        {
            public string Name;
            public bool RemoteExists;
            public int RemoteVersion;
            public string RemoteHash = "-";
            public string LocalHash = "-";
            public string RemoteJson;
            public List<string> Problems = new List<string>();
            public bool Identical => RemoteHash == LocalHash;
        }

        public sealed class Plan
        {
            public Release Release;
            public string Environment;
            public string EnvironmentId;
            public string ProjectId;
            public string Dir;
            public readonly List<ScriptPlan> Scripts = new List<ScriptPlan>();
            public readonly List<string> Problems = new List<string>();
            public readonly List<string> Lines = new List<string>();
            public bool Clean => Problems.Count == 0 && Scripts.All(s => s.Problems.Count == 0);
        }

        public static async Task<Plan> PlanAsync(Release release, string environment, bool write = true)
        {
            var plan = new Plan { Release = release, Environment = environment, ProjectId = CloudProjectSettings.projectId };
            if (UgsOnlineTools.EnvironmentId(environment) == null) await UgsOnlineTools.RefreshEnvironmentsAsync();
            plan.EnvironmentId = UgsOnlineTools.EnvironmentId(environment);
            plan.Dir = Path.Combine(OutDir, release.Key + "_" + environment + "_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss"));
            plan.Lines.Add(release.Title + " - PLAN (dry run, nothing changed)");
            plan.Lines.Add("project     " + plan.ProjectId);
            plan.Lines.Add("environment " + environment + " (" + (plan.EnvironmentId ?? "NOT FOUND") + ")");
            if (string.IsNullOrEmpty(plan.ProjectId) || plan.EnvironmentId == null)
            {
                plan.Problems.Add("project or environment not resolved");
                return Finish(plan, write);
            }

            string baseUrl = ScriptsUrl(plan.EnvironmentId);
            foreach (string name in release.Scripts)
            {
                var s = new ScriptPlan { Name = name };
                string path = ScriptDir + name + ".js";
                if (!File.Exists(path))
                {
                    s.Problems.Add("local script missing: " + path);
                    plan.Scripts.Add(s);
                    continue;
                }

                string code = File.ReadAllText(path).Replace("\r", string.Empty);
                s.LocalHash = Sha(code);
                s.Problems.AddRange(SourceGuards(name, code, environment));
                var (status, body) = await UgsOnlineTools.SendAsync("GET", baseUrl + name, null);
                if (status == 200)
                {
                    s.RemoteExists = true;
                    s.RemoteJson = body;
                    var dto = JsonUtility.FromJson<RemoteScript>(body);
                    s.RemoteVersion = dto?.activeScript != null ? dto.activeScript.version : 0;
                    s.RemoteHash = dto?.activeScript != null && dto.activeScript.code != null ? Sha(dto.activeScript.code.Replace("\r", string.Empty)) : "-";
                }
                else if (status != 404)
                {
                    s.Problems.Add("remote GET HTTP " + status);
                }

                plan.Scripts.Add(s);
                plan.Lines.Add(string.Format("script {0,-22} remote {1} v{2} {3} | local {4} -> {5}{6}", name,
                    s.RemoteExists ? "exists" : "ABSENT", s.RemoteVersion, Short(s.RemoteHash), Short(s.LocalHash),
                    !s.RemoteExists ? "CREATE" : s.Identical ? "identical (no change)" : "UPDATE",
                    s.Problems.Count > 0 ? "  BLOCKED: " + string.Join("; ", s.Problems) : string.Empty));
            }

            var boards = new List<string>(release.RequiredBoards);
            if (release.Key == "R2_Season") boards.AddRange(RegisteredSeasonBoards(environment));
            if (release.Key == "R2_Season" && RegisteredSeasonBoards(environment).Count == 0)
                plan.Problems.Add("no season boards registered for " + environment + " in submit_campaign_run.js SEASON.schedules");
            string lbUrl = "https://services.api.unity.com/leaderboards/v1/projects/" + plan.ProjectId + "/environments/" + plan.EnvironmentId + "/leaderboards/";
            foreach (string board in boards)
            {
                var (status, _) = await UgsOnlineTools.SendAsync("GET", lbUrl + board, null);
                plan.Lines.Add("board  " + board + ": " + (status == 200 ? "exists" : "MISSING (HTTP " + status + ")"));
                if (status != 200) plan.Problems.Add("required board missing: " + board);
            }

            string policy = await UgsOnlineTools.ReadPolicyAsync(environment); // backup copy is written by the call
            plan.Lines.Add("access control: " + (policy != null ? "read + backed up; planned change: NONE" : "could not be read"));
            if (policy == null) plan.Problems.Add("access control policy could not be read");
            return Finish(plan, write);
        }

        private static Plan Finish(Plan plan, bool write)
        {
            foreach (string p in plan.Problems) plan.Lines.Add("BLOCKED: " + p);
            plan.Lines.Add(plan.Clean ? "PLAN CLEAN" : "PLAN BLOCKED - nothing may be deployed");
            if (write)
            {
                Directory.CreateDirectory(plan.Dir);
                File.WriteAllText(Path.Combine(plan.Dir, "plan.txt"), string.Join("\n", plan.Lines) + "\n");
            }

            Debug.Log("[Release] " + string.Join("\n", plan.Lines));
            return plan;
        }

        /// <summary>Source-level guards: a release can only ship code that already enables the target environment, and
        /// production never gets ticket enforce or reward claims without a deliberate source + tool change.</summary>
        public static List<string> SourceGuards(string name, string code, string environment)
        {
            var problems = new List<string>();
            foreach (Match m in Regex.Matches(code, @"enabledEnvironments\s*:\s*\[([^\]]*)\]"))
            {
                if (!m.Groups[1].Value.Contains("\"" + environment + "\""))
                    problems.Add("source does not enable '" + environment + "' (" + m.Value.Trim() + ")");
            }

            if (environment == UgsEnvironment.Production)
            {
                if (name == "submit_campaign_run" && !Regex.IsMatch(code, @"production\s*:\s*""observe"""))
                    problems.Add("production ticket mode is not 'observe'");
                if (Regex.IsMatch(code, @"claimEnvironments\s*:\s*\[[^\]]*""production""")) problems.Add("production reward claims are enabled in source");
                if (Regex.IsMatch(code, @"rewardsEnabled\s*:\s*true")) problems.Add("rewardsEnabled: true in source");
            }

            return problems;
        }

        /// <summary>Season boards registered for an environment in submit_campaign_run.js (SEASON.schedules.&lt;env&gt;.boards).</summary>
        public static List<string> RegisteredSeasonBoards(string environment)
        {
            var boards = new List<string>();
            string path = ScriptDir + "submit_campaign_run.js";
            if (!File.Exists(path)) return boards;
            string code = File.ReadAllText(path);
            Match env = Regex.Match(code, environment + @"\s*:\s*\{[^{}]*boards\s*:\s*\[([^\]]*)\]");
            if (!env.Success) return boards;
            foreach (Match b in Regex.Matches(env.Groups[1].Value, @"""(galactic_season_s\d{3,4})""")) boards.Add(b.Groups[1].Value);
            return boards;
        }

        // ---------------------------------------------------------------- deploy
        public static async Task<bool> DeployAsync(Release release, string environment)
        {
            Plan plan = await PlanAsync(release, environment);
            if (!plan.Clean)
            {
                EditorUtility.DisplayDialog(release.Title, "Plan BLOCKED - nothing deployed.\n\n" + string.Join("\n", plan.Lines.Skip(1)), "OK");
                return false;
            }

            var changes = plan.Scripts.Where(s => !s.Identical).ToList();
            if (changes.Count == 0)
            {
                Log(plan, "nothing to deploy: every script is identical");
                return true;
            }

            string summary = "PROJECT " + plan.ProjectId + "\nENVIRONMENT " + environment.ToUpperInvariant() + " (" + plan.EnvironmentId + ")\n\n" +
                             string.Join("\n", changes.Select(s => (s.RemoteExists ? "UPDATE " : "CREATE ") + s.Name + "  v" + s.RemoteVersion + " -> new")) +
                             "\n\nBackups are written to " + plan.Dir;
            if (!EditorUtility.DisplayDialog(release.Title + " - " + environment.ToUpperInvariant(), summary, "Continue", "Cancel")) return false;
            if (environment == UgsEnvironment.Production &&
                !EditorUtility.DisplayDialog("Second confirmation", "Deploy " + release.Title + " to PRODUCTION now?\nReal players are affected immediately.",
                    "DEPLOY TO PRODUCTION", "Cancel")) return false;

            foreach (ScriptPlan s in plan.Scripts)
            {
                File.WriteAllText(Path.Combine(plan.Dir, s.Name + ".before.json"),
                    s.RemoteExists ? s.RemoteJson : "{\"name\":\"" + s.Name + "\",\"absent\":true}");
            }

            bool ok = true;
            foreach (ScriptPlan s in changes)
            {
                bool done = await CloudCodeDeployTools.DeployOneAsync(plan.EnvironmentId, s.Name);
                Log(plan, s.Name + " deploy " + (done ? "OK" : "FAILED"));
                ok &= done;
                if (!done) break; // stop at the first failure; rollback restores the whole release
            }

            Plan after = await PlanAsync(release, environment, false);
            foreach (ScriptPlan s in after.Scripts)
            {
                Log(plan, "verify " + s.Name + ": remote " + Short(s.RemoteHash) + " local " + Short(s.LocalHash) + (s.Identical ? " MATCH" : " MISMATCH"));
                ok &= s.Identical;
            }

            Log(plan, ok ? "DEPLOY FINISHED - run the smoke checklist" : "DEPLOY FINISHED WITH ERRORS - consider ROLLBACK");
            return ok;
        }

        // ---------------------------------------------------------------- rollback
        public static async Task<bool> RollbackAsync(Release release, string environment)
        {
            string dir = Directory.Exists(OutDir)
                ? Directory.GetDirectories(OutDir, release.Key + "_" + environment + "_*").Where(d => File.Exists(Path.Combine(d, release.Scripts[0] + ".before.json")))
                    .OrderByDescending(d => d, StringComparer.Ordinal).FirstOrDefault()
                : null;
            if (dir == null)
            {
                Debug.LogWarning("[Release] no backup for " + release.Key + " on " + environment + " - nothing rolled back");
                return false;
            }

            // Scope guard: a LATER deploy of another release that touched one of these scripts owns its current state
            // (Release 2 also ships get_friends_scores). Rolling this release back would undo / delete that - refuse;
            // roll the later release back first.
            string stamp = Path.GetFileName(dir).Substring(release.Key.Length + environment.Length + 2);
            foreach (Release other in Releases)
            {
                if (other.Key == release.Key || !Directory.Exists(OutDir)) continue;
                foreach (string later in Directory.GetDirectories(OutDir, other.Key + "_" + environment + "_*"))
                {
                    string laterStamp = Path.GetFileName(later).Substring(other.Key.Length + environment.Length + 2);
                    if (string.CompareOrdinal(laterStamp, stamp) <= 0) continue;
                    foreach (string script in release.Scripts)
                    {
                        if (File.Exists(Path.Combine(later, script + ".before.json")))
                        {
                            AppendLog(dir, "ROLLBACK REFUSED: " + other.Title + " deployed " + script + " later (" + later + "). Roll that release back first.");
                            return false;
                        }
                    }
                }
            }

            if (UgsOnlineTools.EnvironmentId(environment) == null) await UgsOnlineTools.RefreshEnvironmentsAsync();
            string envId = UgsOnlineTools.EnvironmentId(environment);
            if (envId == null) return false;
            if (environment == UgsEnvironment.Production && !EditorUtility.DisplayDialog("ROLLBACK " + release.Title,
                    "Restore " + string.Join(", ", release.Scripts) + " on PRODUCTION from\n" + dir + "?\n\nCode only: scores, claims or blocks made meanwhile stay.",
                    "Roll back", "Cancel")) return false;

            string baseUrl = ScriptsUrl(envId);
            bool ok = true;
            foreach (string name in release.Scripts)
            {
                string file = Path.Combine(dir, name + ".before.json");
                if (!File.Exists(file)) continue;
                string json = File.ReadAllText(file);
                long status;
                string body;
                if (json.Contains("\"absent\":true"))
                {
                    (status, body) = await UgsOnlineTools.SendAsync("DELETE", baseUrl + name, null);
                    ok &= (status >= 200 && status < 300) || status == 404;
                    AppendLog(dir, "rollback " + name + ": did not exist before -> DELETE HTTP " + status);
                    continue;
                }

                var dto = JsonUtility.FromJson<RemoteScript>(json);
                if (dto?.activeScript?.code == null)
                {
                    AppendLog(dir, "rollback " + name + ": backup unreadable");
                    ok = false;
                    continue;
                }

                var parameters = (dto.activeScript.@params ?? new RemoteParam[0]).Select(p =>
                    "{\"name\":\"" + p.name + "\",\"type\":\"" + p.type + "\",\"required\":" + (p.required ? "true" : "false") + "}");
                (status, body) = await UgsOnlineTools.SendAsync("PATCH", baseUrl + name,
                    "{\"params\":[" + string.Join(",", parameters) + "],\"code\":\"" + CloudCodeDeployTools.Escape(dto.activeScript.code) + "\"}");
                bool patched = status >= 200 && status < 300;
                (status, body) = await UgsOnlineTools.SendAsync("POST", baseUrl + name + "/publish", "{}");
                bool published = (status >= 200 && status < 300) || (status == 400 && body != null && body.Contains("9018"));
                ok &= patched && published;
                AppendLog(dir, "rollback " + name + " -> v" + dto.activeScript.version + " code: patch " + patched + " publish " + published);
            }

            AppendLog(dir, ok ? "ROLLBACK FINISHED (code only)" : "ROLLBACK FINISHED WITH ERRORS");
            return ok;
        }

        // ---------------------------------------------------------------- helpers
        [Serializable] private class RemoteParam { public string name; public string type; public bool required; }
        [Serializable] private class RemoteActive { public string code; public RemoteParam[] @params; public int version; }
        [Serializable] private class RemoteScript { public string name; public RemoteActive activeScript; }

        private static string ScriptsUrl(string envId) =>
            "https://services.api.unity.com/cloud-code/v1/projects/" + CloudProjectSettings.projectId + "/environments/" + envId + "/scripts/";

        public static string Sha(string text)
        {
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
                return BitConverter.ToString(hash).Replace("-", string.Empty).ToLowerInvariant();
            }
        }

        private static string Short(string hash) => hash != null && hash.Length > 12 ? hash.Substring(0, 12) : hash;

        private static void Log(Plan plan, string line) => AppendLog(plan.Dir, line);

        private static void AppendLog(string dir, string line)
        {
            Directory.CreateDirectory(dir);
            string stamped = DateTime.UtcNow.ToString("u") + "  " + line;
            File.AppendAllText(Path.Combine(dir, "deploy.log"), stamped + "\n");
            Debug.Log("[Release] " + stamped);
        }
    }
}
