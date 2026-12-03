using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using AlienDefense.EditorTools.Online;
using AlienDefense.Online;
using UnityEditor;
using Debug = UnityEngine.Debug;

namespace AlienDefense.EditorTools.LiveOps
{
    /// <summary>Phase 4 LiveOps backend tools (DEVELOPMENT ONLY - production deploys are intentionally not offered here):
    /// 2. validate Backend/UGS/LiveOps/liveops.development.json with the server's own validator (node) and print the schedule,
    /// 3. deploy galactic_events with that validated override injected at the LIVEOPS_OVERRIDE marker,
    /// 4. create the optional weekly survival board (keepBest, weekly reset, archive; never modifies an existing board).
    /// Rollback = restore the previous JSON from Git and run 3 again (the client keeps its last-known-good config meanwhile).
    /// Results go to Logs/CloudCodeDeploy.txt.</summary>
    public static class LiveOpsBackendTools
    {
        private const string OverridePath = "Backend/UGS/LiveOps/liveops.development.json";
        private const string ValidatorPath = "Backend/UGS/LiveOps/validate.js";
        private const string Marker = "const LIVEOPS_OVERRIDE = null; /*LIVEOPS_OVERRIDE*/";
        private const string LogFile = "Logs/CloudCodeDeploy.txt";

        [MenuItem("AlienDefense/LiveOps/2. Validate LiveOps Config (node)")]
        private static void ValidateMenu() => Debug.Log("[LiveOps] " + Validate(out _));

        [MenuItem("AlienDefense/LiveOps/3. Deploy galactic_events + LiveOps Config (Development)")]
        private static void DeployMenu() => _ = DeployAsync();

        [MenuItem("AlienDefense/LiveOps/4. Create Survival Weekly Board (Development)")]
        private static void BoardMenu() => _ = EnsureSurvivalBoardAsync();

        /// <summary>Runs the node validator. Returns its output; ok = exit code 0.</summary>
        public static string Validate(out bool ok)
        {
            ok = false;
            if (!File.Exists(OverridePath)) return "no override file (" + OverridePath + ") - the script defaults apply";
            try
            {
                var info = new ProcessStartInfo("node", "\"" + ValidatorPath + "\" \"" + OverridePath + "\"")
                {
                    UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true,
                    WorkingDirectory = Directory.GetCurrentDirectory(),
                };
                using (Process p = Process.Start(info))
                {
                    string output = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
                    p.WaitForExit(20000);
                    ok = p.HasExited && p.ExitCode == 0;
                    return output.Trim();
                }
            }
            catch (Exception e)
            {
                return "node not available (" + e.GetType().Name + "): cannot validate - deploy refused";
            }
        }

        public static async Task<bool> DeployAsync()
        {
            string report = Validate(out bool valid);
            bool hasOverride = File.Exists(OverridePath);
            if (hasOverride && !valid)
            {
                Log("DEPLOY REFUSED - LiveOps config invalid:\n" + report);
                return false;
            }

            string json = hasOverride ? File.ReadAllText(OverridePath).Trim() : "null";
            Log(hasOverride ? "LiveOps override validated: " + report.Split('\n')[0] : "no override: script defaults");
            bool ok = await CloudCodeDeployTools.DeployDevelopmentScriptAsync("galactic_events", code =>
            {
                if (!code.Contains(Marker)) return null; // never deploy a script without the marker (it would ignore the config)
                return code.Replace(Marker, "const LIVEOPS_OVERRIDE = " + json + "; /*LIVEOPS_OVERRIDE*/");
            });
            Log("galactic_events deploy (development): " + (ok ? "OK" : "FAILED"));
            return ok;
        }

        public static async Task<bool> EnsureSurvivalBoardAsync()
        {
            if (UgsOnlineTools.EnvironmentId(UgsEnvironment.Development) == null) await UgsOnlineTools.RefreshEnvironmentsAsync();
            string envId = UgsOnlineTools.EnvironmentId(UgsEnvironment.Development);
            if (envId == null)
            {
                Log("ABORT: development environment not found");
                return false;
            }

            const string id = "galactic_survival_weekly";
            string baseUrl = "https://services.api.unity.com/leaderboards/v1/projects/" + CloudProjectSettings.projectId + "/environments/" + envId + "/leaderboards";
            var (status, body) = await UgsOnlineTools.SendAsync("GET", baseUrl + "/" + id, null);
            if (status == 200)
            {
                Log("development " + id + ": exists (untouched)");
                return true;
            }

            if (status != 404)
            {
                Log("development " + id + ": GET HTTP " + status);
                return false;
            }

            string create = "{\"id\":\"" + id + "\",\"name\":\"Galactic Endless Survival Weekly\",\"sortOrder\":\"desc\",\"updateType\":\"keepBest\"" +
                SocialRankBoardTools.ResetJson("weekly", DateTime.UtcNow) + "}";
            (status, body) = await UgsOnlineTools.SendAsync("POST", baseUrl, create);
            bool created = status >= 200 && status < 300;
            Log("development " + id + ": " + (created ? "CREATED" : "create HTTP " + status + " " + (body ?? string.Empty)));
            return created;
        }

        private static void Log(string line)
        {
            Debug.Log("[LiveOps] " + line);
            Directory.CreateDirectory("Logs");
            File.AppendAllText(LogFile, DateTime.UtcNow.ToString("u") + " [LiveOps] " + line + System.Environment.NewLine);
        }
    }
}
