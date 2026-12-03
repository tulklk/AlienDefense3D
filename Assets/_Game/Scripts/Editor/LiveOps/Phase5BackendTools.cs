using System;
using System.IO;
using System.Threading.Tasks;
using AlienDefense.EditorTools.Online;
using AlienDefense.Online;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.EditorTools.LiveOps
{
    /// <summary>Phase 5 backend set-up, DEVELOPMENT ONLY (production is intentionally not offered): Cloud Save protected-player indexes
    /// (created BEFORE data exists - Cloud Save only indexes data written after the index), then galactic_clans, galactic_arena and the
    /// updated galactic_events (with the validated LiveOps override). Existing indexes / scripts are reported, never deleted.
    /// Results: Logs/CloudCodeDeploy.txt.</summary>
    public static class Phase5BackendTools
    {
        private const string LogFile = "Logs/CloudCodeDeploy.txt";

        // key, ascending (rankings read Clan XP / weekly XP highest first)
        private static readonly (string key, bool asc)[] Indexes = { ("clan_dir_name", true), ("clan_dir_xp", false), ("clan_dir_wk", false), ("pvp_rating", true) };

        [MenuItem("AlienDefense/LiveOps/9. Phase 5 Backend: Indexes + Deploy (Development)")]
        private static void Menu() => _ = SetUpAsync();

        public static async Task<bool> SetUpAsync()
        {
            if (UgsOnlineTools.EnvironmentId(UgsEnvironment.Development) == null) await UgsOnlineTools.RefreshEnvironmentsAsync();
            string env = UgsOnlineTools.EnvironmentId(UgsEnvironment.Development);
            if (env == null)
            {
                Log("ABORT: development environment not found");
                return false;
            }

            bool ok = await EnsureIndexesAsync(env);
            ok &= await CloudCodeDeployTools.DeployDevelopmentScriptAsync("galactic_clans");
            ok &= await CloudCodeDeployTools.DeployDevelopmentScriptAsync("galactic_arena");
            ok &= await LiveOpsBackendTools.DeployAsync(); // galactic_events v2 (season XP credit, erase) + override
            Log("Phase 5 backend set-up (development): " + (ok ? "OK" : "SEE ERRORS ABOVE"));
            return ok;
        }

        private static async Task<bool> EnsureIndexesAsync(string env)
        {
            string url = "https://services.api.unity.com/cloud-save/v1/data/projects/" + CloudProjectSettings.projectId + "/environments/" + env + "/indexes";
            var (code, body) = await UgsOnlineTools.SendAsync("GET", url, null);
            if (code != 200)
            {
                Log("GET indexes HTTP " + code);
                return false;
            }

            bool ok = true;
            foreach (var (key, asc) in Indexes)
            {
                if (body != null && body.Contains("\"" + key + "\""))
                {
                    Log("index " + key + ": present");
                    continue;
                }

                var (c, b) = await UgsOnlineTools.SendAsync("POST", url + "/players/protected", "{\"indexConfig\":{\"fields\":[{\"key\":\"" + key + "\",\"asc\":" + (asc ? "true" : "false") + "}]}}");
                Log("index " + key + " (" + (asc ? "asc" : "desc") + "): create -> HTTP " + c + " " + CloudCodeDeployTools.Short(b));
                ok &= c >= 200 && c < 300;
            }

            return ok;
        }

        private static void Log(string line)
        {
            Debug.Log("[Phase5Backend] " + line);
            Directory.CreateDirectory("Logs");
            File.AppendAllText(LogFile, DateTime.UtcNow.ToString("u") + " [Phase5] " + line + System.Environment.NewLine);
        }
    }
}
