using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using AlienDefense.Online;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.EditorTools.Online
{
    /// <summary>Deploys the Galactic Cloud Code scripts through the Cloud Code ADMIN API to ONE named environment
    /// (update + publish), instead of the Deployment window, which deploys to whatever environment the Editor has
    /// active and failed with 404 on updates (2026-11-23). Parameters come from each script's importer (.meta) - the
    /// list Cloud Code forwards. Production asks for confirmation; every result is appended to
    /// Logs/CloudCodeDeploy.txt. Uses the Editor's Unity account (services gateway token) - no secrets stored.</summary>
    public static class CloudCodeDeployTools
    {
        // get_galactic_season answers "disabled" outside its enabledEnvironments, so deploying it everywhere is inert.
        public static readonly string[] Scripts = { "submit_campaign_run", "start_campaign_run", "get_galactic_season", "get_friends_scores", "season_rewards", "cloud_progress", "galactic_social" };
        private const string ScriptDir = "Assets/_Game/UGS/CloudCode/";
        private const string LogFile = "Logs/CloudCodeDeploy.txt";

        [MenuItem("AlienDefense/Online/Cloud Code/Deploy Galactic Scripts (Development)")]
        private static void DeployDevelopment() => _ = DeployAsync(UgsEnvironment.Development);

        /// <summary>DEVELOPMENT only. Production goes through ReleaseDeployTools (one release at a time, dry run, backup,
        /// diff, double confirmation, rollback): deploying every script at once to production is refused.</summary>
        [MenuItem("AlienDefense/Online/Cloud Code/Deploy Galactic Scripts (PRODUCTION) - disabled, use Releases")]
        private static void DeployProduction()
        {
            EditorUtility.DisplayDialog("Use the release tools", "Production is deployed one release at a time:\nAlienDefense/Online/Releases/...", "OK");
        }

        public static async Task<bool> DeployAsync(string environment)
        {
            if (environment != UgsEnvironment.Development)
            {
                Log("REFUSED: DeployAsync deploys every script and is development-only. Use the Release tools for " + environment + ".");
                return false;
            }

            if (UgsOnlineTools.EnvironmentId(environment) == null) await UgsOnlineTools.RefreshEnvironmentsAsync();
            string envId = UgsOnlineTools.EnvironmentId(environment);
            if (envId == null)
            {
                Log("ABORT: environment '" + environment + "' not found");
                return false;
            }

            Log("--- deploy to " + environment + " (" + envId + ")");
            bool ok = true;
            foreach (string name in Scripts)
            {
                ok &= await DeployOneAsync(envId, name);
            }

            Log(ok ? "deploy finished" : "deploy finished WITH ERRORS");
            return ok;
        }

        [MenuItem("AlienDefense/Online/Cloud Code/Deploy cloud_progress only (Development)")]
        private static void DeployCloudProgressDevelopment() => _ = DeployDevelopmentScriptAsync("cloud_progress");

        /// <summary>DEVELOPMENT only: deploys ONE script (GALACTIC IDENTITY 10 cloud-progress prototype).</summary>
        public static async Task<bool> DeployDevelopmentScriptAsync(string name, Func<string, string> transform = null)
        {
            if (UgsOnlineTools.EnvironmentId(UgsEnvironment.Development) == null) await UgsOnlineTools.RefreshEnvironmentsAsync();
            string envId = UgsOnlineTools.EnvironmentId(UgsEnvironment.Development);
            if (envId == null)
            {
                Log("ABORT: development environment not found");
                return false;
            }

            Log("--- deploy " + name + " to development (" + envId + ")");
            return await DeployOneAsync(envId, name, transform);
        }

        internal static async Task<bool> DeployOneAsync(string envId, string name, Func<string, string> transform = null)
        {
            string path = ScriptDir + name + ".js";
            if (!File.Exists(path))
            {
                Log(name + ": missing " + path);
                return false;
            }

            string url = "https://services.api.unity.com/cloud-code/v1/projects/" + CloudProjectSettings.projectId + "/environments/" + envId + "/scripts/" + name;
            string parameters = ParamsJson(path + ".meta");
            string code = File.ReadAllText(path);
            if (transform != null) code = transform(code); // LiveOps: validated override injected at its marker
            if (code == null) { Log(name + ": transform refused the code"); return false; }

            var (exists, _) = await UgsOnlineTools.SendAsync("GET", url, null);
            long status;
            string body;
            if (exists == 404)
            {
                string create = "{\"name\":\"" + name + "\",\"type\":\"API\",\"language\":\"JS\",\"params\":" + parameters + ",\"code\":\"" + Escape(code) + "\"}";
                (status, body) = await UgsOnlineTools.SendAsync("POST", url.Substring(0, url.LastIndexOf('/')), create);
                Log(name + " create -> HTTP " + status + " " + Short(body));
            }
            else
            {
                (status, body) = await UgsOnlineTools.SendAsync("PATCH", url, "{\"params\":" + parameters + ",\"code\":\"" + Escape(code) + "\"}");
                Log(name + " update -> HTTP " + status + " " + Short(body));
            }

            if (status < 200 || status >= 300) return false;
            (status, body) = await UgsOnlineTools.SendAsync("POST", url + "/publish", "{}");
            bool unchanged = status == 400 && body != null && body.Contains("9018"); // "script is already active"
            Log(name + " publish -> HTTP " + status + " " + (unchanged ? "(already active, same code)" : Short(body)));
            return (status >= 200 && status < 300) || unchanged;
        }

        // ------------------------------------------------------------------ rollback

        [Serializable] private class ParamDto { public string name; public string type; public bool required; }
        [Serializable] private class ActiveDto { public string code; public ParamDto[] @params; public int version; }
        [Serializable] private class ScriptDto { public string name; public ActiveDto activeScript; }

        /// <summary>Backup of production taken right before the run-ticket deploy (admin GET of submit_campaign_run).</summary>
        public const string ProductionBackup = "Backups/TicketsObserveDeploy_20261123/prod_submit_campaign_run.before.json";

        [MenuItem("AlienDefense/Online/Cloud Code/Rollback Run Tickets (Development)")]
        private static void RollbackDevelopment() => _ = RollbackAsync(UgsEnvironment.Development, ProductionBackup);

        [MenuItem("AlienDefense/Online/Cloud Code/Rollback Run Tickets (PRODUCTION)")]
        private static void RollbackProduction()
        {
            if (!EditorUtility.DisplayDialog("Rollback run tickets on PRODUCTION",
                    "Restore submit_campaign_run from\n" + ProductionBackup + "\nand delete start_campaign_run on PRODUCTION?", "Roll back", "Cancel")) return;
            _ = RollbackAsync(UgsEnvironment.Production, ProductionBackup);
        }

        /// <summary>Restores submit_campaign_run to the code + params of an admin GET backup and deletes
        /// start_campaign_run (clients then just get "not ticketed"; scores and records are untouched).</summary>
        public static async Task<bool> RollbackAsync(string environment, string backupJsonPath)
        {
            if (UgsOnlineTools.EnvironmentId(environment) == null) await UgsOnlineTools.RefreshEnvironmentsAsync();
            string envId = UgsOnlineTools.EnvironmentId(environment);
            ScriptDto backup = File.Exists(backupJsonPath) ? JsonUtility.FromJson<ScriptDto>(File.ReadAllText(backupJsonPath)) : null;
            if (envId == null || backup?.activeScript == null || string.IsNullOrEmpty(backup.activeScript.code))
            {
                Log("ROLLBACK ABORT: environment or backup missing (" + backupJsonPath + ")");
                return false;
            }

            Log("--- ROLLBACK on " + environment + " to backup v" + backup.activeScript.version + " (" + backupJsonPath + ")");
            string baseUrl = "https://services.api.unity.com/cloud-code/v1/projects/" + CloudProjectSettings.projectId + "/environments/" + envId + "/scripts/";
            var parameters = new List<string>();
            foreach (ParamDto p in backup.activeScript.@params ?? Array.Empty<ParamDto>())
            {
                parameters.Add("{\"name\":\"" + p.name + "\",\"type\":\"" + p.type + "\",\"required\":" + (p.required ? "true" : "false") + "}");
            }

            var (status, body) = await UgsOnlineTools.SendAsync("PATCH", baseUrl + "submit_campaign_run",
                "{\"params\":[" + string.Join(",", parameters) + "],\"code\":\"" + Escape(backup.activeScript.code) + "\"}");
            Log("submit_campaign_run restore -> HTTP " + status + " " + Short(body));
            if (status < 200 || status >= 300) return false;
            (status, body) = await UgsOnlineTools.SendAsync("POST", baseUrl + "submit_campaign_run/publish", "{}");
            bool unchanged = status == 400 && body != null && body.Contains("9018");
            Log("submit_campaign_run publish -> HTTP " + status + " " + (unchanged ? "(already active)" : Short(body)));
            if (!((status >= 200 && status < 300) || unchanged)) return false;

            (status, body) = await UgsOnlineTools.SendAsync("DELETE", baseUrl + "start_campaign_run", null);
            Log("start_campaign_run delete -> HTTP " + status + " " + Short(body));
            bool ok = (status >= 200 && status < 300) || status == 404;
            Log(ok ? "rollback finished" : "rollback finished WITH ERRORS");
            return ok;
        }

        /// <summary>Reads the ScriptedImporter "Parameters" list of a .js.meta into the admin API format.</summary>
        public static string ParamsJson(string metaPath)
        {
            var items = new List<string>();
            string name = null;
            int type = 0;
            foreach (string raw in File.ReadAllLines(metaPath))
            {
                string line = raw.Trim();
                if (line.StartsWith("- Name:", StringComparison.Ordinal)) name = line.Substring(7).Trim();
                else if (line.StartsWith("ParameterType:", StringComparison.Ordinal)) int.TryParse(line.Substring(14).Trim(), out type);
                else if (line.StartsWith("Required:", StringComparison.Ordinal) && name != null)
                {
                    string kind = type == 1 ? "NUMERIC" : type == 2 ? "BOOLEAN" : type == 3 ? "JSON" : type == 4 ? "ANY" : "STRING";
                    items.Add("{\"name\":\"" + name + "\",\"type\":\"" + kind + "\",\"required\":" + (line.EndsWith("1") ? "true" : "false") + "}");
                    name = null;
                }
            }

            return "[" + string.Join(",", items) + "]";
        }

        internal static string Escape(string s)
        {
            var sb = new StringBuilder(s.Length + 64);
            foreach (char c in s)
            {
                switch (c)
                {
                    case '\\': sb.Append("\\\\"); break;
                    case '"': sb.Append("\\\""); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': break;
                    case '\t': sb.Append("\\t"); break;
                    default: sb.Append(c); break;
                }
            }

            return sb.ToString();
        }

        internal static string Short(string body) => string.IsNullOrEmpty(body) ? string.Empty : body.Length > 200 ? body.Substring(0, 200) : body;

        private static void Log(string line)
        {
            Directory.CreateDirectory("Logs");
            File.AppendAllText(LogFile, DateTime.UtcNow.ToString("u") + "  " + line + "\n");
            Debug.Log("[CloudCodeDeploy] " + line);
        }
    }
}
