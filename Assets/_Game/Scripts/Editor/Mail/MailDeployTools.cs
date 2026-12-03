using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using AlienDefense.EditorTools.Online;
using AlienDefense.Online;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.EditorTools.Mail
{
    /// <summary>Galactic Mail 3.0 deployment tools - DEVELOPMENT ONLY (production has no menu here; it needs a release).
    /// 1. Plan  : read-only GETs (environment ids, current galactic_mail on development) -> Logs/MailDeploy/plan_*.txt.
    /// 2. Deploy: owner-approved only. Saves the current development script (rollback point) to Backups/MailDeploy, then
    ///            deploys ONLY galactic_mail.js through the existing CloudCodeDeployTools path and verifies the active code.
    /// 3. Rollback: restores the saved script, or deletes galactic_mail if it did not exist before the deploy.
    /// Uses the Unity account signed in to the Editor (services gateway token); no secret is stored in the project.
    /// No Access Control change is needed: protected player items are server-write by design, custom private items are
    /// server-only, and no project-wide policy is touched.</summary>
    public static class MailDeployTools
    {
        private const string Script = "galactic_mail";
        private const string LogDir = "Logs/MailDeploy";
        private const string BackupDir = "Backups/MailDeploy";

        [MenuItem("AlienDefense/LiveOps/Mail/1. Deployment Plan (read-only, Development)")]
        private static void PlanMenu() => _ = PlanAsync();

        /// <summary>The Mail / Economy scripts this tool may deploy to development - nothing else.</summary>
        public static readonly string[] Scripts = { "galactic_mail", "galactic_wallet", "season_rewards", "galactic_events", "galactic_clans", "galactic_arena" };

        /// <summary>Code that must be ACTIVE after a deploy (read-back check): the wallet integration of each script.</summary>
        private static string WalletMarker(string script) =>
            script == "galactic_mail" ? "keeps every stored field" : // walletOf preserves the login state (Mail 5.0)
            script == "galactic_wallet" ? "async function energySpend(" : "async function payWallet(";

        [MenuItem("AlienDefense/LiveOps/Mail/2. DEPLOY galactic_mail to Development (owner approval)")]
        private static void DeployMenu() => ConfirmDeploy("galactic_mail");

        [MenuItem("AlienDefense/LiveOps/Mail/2b. DEPLOY galactic_wallet to Development (owner approval)")]
        private static void DeployWalletMenu() => ConfirmDeploy("galactic_wallet");

        [MenuItem("AlienDefense/LiveOps/Mail/2c. DEPLOY season_rewards (wallet Gems) to Development (owner approval)")]
        private static void DeploySeasonMenu() => ConfirmDeploy("season_rewards");

        [MenuItem("AlienDefense/LiveOps/Mail/2d. DEPLOY galactic_events (wallet Gems) to Development (owner approval)")]
        private static void DeployEventsMenu() => ConfirmDeploy("galactic_events");

        [MenuItem("AlienDefense/LiveOps/Mail/2e. DEPLOY galactic_clans (wallet Gems) to Development (owner approval)")]
        private static void DeployClansMenu() => ConfirmDeploy("galactic_clans");

        [MenuItem("AlienDefense/LiveOps/Mail/2f. DEPLOY galactic_arena (wallet Gems) to Development (owner approval)")]
        private static void DeployArenaMenu() => ConfirmDeploy("galactic_arena");

        private static void ConfirmDeploy(string script)
        {
            if (!EditorUtility.DisplayDialog("Deploy " + script + " to DEVELOPMENT",
                    "This writes ONE Cloud Code script (" + script + ") to the DEVELOPMENT environment of project " + CloudProjectSettings.projectId +
                    ".\n\nProduction is not touched. A rollback point is saved first.\n\nOnly continue with the owner's explicit approval for this deployment.",
                    "I have approval - deploy", "Cancel"))
            {
                return;
            }

            _ = DeployAsync(script);
        }

        [MenuItem("AlienDefense/LiveOps/Mail/3. Rollback galactic_mail (Development)")]
        private static void RollbackMenu() => ConfirmRollback("galactic_mail");

        [MenuItem("AlienDefense/LiveOps/Mail/3b. Rollback galactic_wallet (Development)")]
        private static void RollbackWalletMenu() => ConfirmRollback("galactic_wallet");

        [MenuItem("AlienDefense/LiveOps/Mail/3c. Rollback season_rewards (Development)")]
        private static void RollbackSeasonMenu() => ConfirmRollback("season_rewards");

        [MenuItem("AlienDefense/LiveOps/Mail/3d. Rollback galactic_events (Development)")]
        private static void RollbackEventsMenu() => ConfirmRollback("galactic_events");

        [MenuItem("AlienDefense/LiveOps/Mail/3e. Rollback galactic_clans (Development)")]
        private static void RollbackClansMenu() => ConfirmRollback("galactic_clans");

        [MenuItem("AlienDefense/LiveOps/Mail/3f. Rollback galactic_arena (Development)")]
        private static void RollbackArenaMenu() => ConfirmRollback("galactic_arena");

        private static void ConfirmRollback(string script)
        {
            if (EditorUtility.DisplayDialog("Rollback " + script + " (DEVELOPMENT)", "Restore the " + script +
                    " code saved before its last deploy (or delete it if it did not exist)? Player data (wallets, mail state, transactions) is never touched.",
                    "Rollback", "Cancel"))
            {
                _ = RollbackAsync(script);
            }
        }

        private static string ScriptUrl(string envId, string script = Script) =>
            "https://services.api.unity.com/cloud-code/v1/projects/" + CloudProjectSettings.projectId + "/environments/" + envId + "/scripts/" + script;

        private static async Task<string> DevelopmentIdAsync()
        {
            if (UgsOnlineTools.EnvironmentId(UgsEnvironment.Development) == null) await UgsOnlineTools.RefreshEnvironmentsAsync();
            return UgsOnlineTools.EnvironmentId(UgsEnvironment.Development);
        }

        /// <summary>Read-only. Writes the plan file and returns its path (null on failure).</summary>
        public static async Task<string> PlanAsync()
        {
            var sb = new StringBuilder();
            sb.AppendLine("GALACTIC MAIL - DEVELOPMENT DEPLOYMENT PLAN (read-only, " + DateTime.UtcNow.ToString("u") + ")");
            string devId = await DevelopmentIdAsync();
            string prodId = UgsOnlineTools.EnvironmentId(UgsEnvironment.Production);
            sb.AppendLine("project id          : " + CloudProjectSettings.projectId);
            sb.AppendLine("organization        : " + CloudProjectSettings.organizationId);
            sb.AppendLine("target environment  : development (" + (devId ?? "NOT FOUND") + ")");
            sb.AppendLine("production env id   : " + (prodId ?? "unknown") + "  (NOT a target; listed so nobody confuses the two)");
            if (devId == null)
            {
                sb.AppendLine("ABORT: development environment not found (Project Settings > Services > Environments)");
                return Write(sb);
            }

            var (code, body) = await UgsOnlineTools.SendAsync("GET", ScriptUrl(devId), null);
            if (code == 404) sb.AppendLine("galactic_mail on dev: NOT DEPLOYED (a deploy creates it)");
            else if (code == 200) sb.AppendLine("galactic_mail on dev: EXISTS, active version " + Extract(body, "\"version\":") + " - a deploy updates it");
            else sb.AppendLine("galactic_mail on dev: read failed HTTP " + code);

            string local = File.ReadAllText(Path.Combine(Application.dataPath, "_Game", "UGS", "CloudCode", Script + ".js"));
            sb.AppendLine("local script        : Assets/_Game/UGS/CloudCode/galactic_mail.js (" + local.Length + " chars, sha256 " + Sha(local).Substring(0, 16) + ")");
            sb.AppendLine("local params        : " + CloudCodeDeployTools.ParamsJson(Path.Combine(Application.dataPath, "_Game", "UGS", "CloudCode", Script + ".js.meta")));
            sb.AppendLine("enabledEnvironments : " + (local.Contains("enabledEnvironments: [\"development\"]") ? "[\"development\"] (production answers 'disabled')" : "CHECK MANUALLY"));
            sb.AppendLine();
            sb.AppendLine("FILES / MODULES     : galactic_mail.js only (no other script, no module, no Remote Config, no Economy).");
            sb.AppendLine("CLOUD SAVE (created lazily on first use, development only):");
            sb.AppendLine("  protected player  : mail_state, mail_personal, mail_limits");
            sb.AppendLine("  private custom    : galactic-mail (global mail), galactic-mail-admin (delivery records, drafts, templates), galactic-mail-audit");
            sb.AppendLine("ACCESS CONTROL      : no change (protected = server-write by design; custom private = server-only).");
            sb.AppendLine("CREDENTIALS         : deploy = Editor sign-in (Cloud Code editor rights). Admin server = separate service account (env vars).");
            sb.AppendLine("AFFECTED SERVICES   : Cloud Code (development), Cloud Save (development). Clients only call it where MailCatalog lists 'development'.");
            sb.AppendLine("RISKS               : none to production. Development players see admin mail only after the admin layer writes some.");
            sb.AppendLine("ROLLBACK            : menu 3 restores the saved script or deletes galactic_mail if it was absent.");
            sb.AppendLine("SMOKE TEST          : node Backend/UGS/MailAdmin/tests/dev_smoke.mjs <projectId> <developmentEnvironmentId>  (fresh anonymous QA players A/B; needs the service account env vars)");
            return Write(sb);
        }

        public static Task<bool> DeployAsync() => DeployAsync(Script);

        /// <summary>Saves the current development version of the script (rollback point), deploys ONLY that script through the
        /// existing CloudCodeDeployTools path, then reads it back and compares the active code with the repository file.</summary>
        public static async Task<bool> DeployAsync(string script)
        {
            if (Array.IndexOf(Scripts, script) < 0)
            {
                Log("ABORT: " + script + " is not a Mail / Economy script");
                return false;
            }

            string devId = await DevelopmentIdAsync();
            if (devId == null)
            {
                Log("ABORT: development environment not found");
                return false;
            }

            Directory.CreateDirectory(BackupDir);
            var (code, body) = await UgsOnlineTools.SendAsync("GET", ScriptUrl(devId, script), null);
            if (code != 404 && code != 200)
            {
                Log("ABORT: could not read the current " + script + " (HTTP " + code + ")");
                return false;
            }

            string backup = Path.Combine(BackupDir, script + "_dev_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss") + ".json");
            File.WriteAllText(backup, code == 404 ? "{\"absent\":true}" : body ?? string.Empty);
            File.WriteAllText(Path.Combine(BackupDir, "latest_" + script + ".txt"), backup);
            Log("rollback point saved for " + script + ": " + backup);
            // galactic_events goes through its own tool: it validates and injects the LiveOps config override at the marker
            bool ok = script == "galactic_events"
                ? await AlienDefense.EditorTools.LiveOps.LiveOpsBackendTools.DeployAsync()
                : await CloudCodeDeployTools.DeployDevelopmentScriptAsync(script);
            var (vCode, vBody) = await UgsOnlineTools.SendAsync("GET", ScriptUrl(devId, script), null);
            string local = File.ReadAllText(Path.Combine(Application.dataPath, "_Game", "UGS", "CloudCode", script + ".js"));
            bool same = vCode == 200 && vBody != null && vBody.Contains(Escape(FirstCommentLine(local)));
            bool wallet = vCode == 200 && vBody != null && vBody.Contains(Escape(WalletMarker(script)));
            Log(script + " deploy " + (ok ? "reported OK" : "FAILED") + "; read-back HTTP " + vCode + (same ? " (active code carries the repository header)" : " (VERIFY MANUALLY)") +
                (wallet ? "; wallet code ACTIVE" : "; wallet code NOT FOUND in the active version"));
            return ok && vCode == 200 && wallet;
        }

        public static Task<bool> RollbackAsync() => RollbackAsync(Script);

        /// <summary>Code-only rollback of ONE script on development: restores the saved code + params of THAT script (never the
        /// run-ticket rollback, which is hard-wired to submit_campaign_run), or deletes it if it did not exist before.
        /// Player data (wallet_v1, mail_state, transaction records) is never touched: a rollback never makes a paid reward
        /// claimable again. Note: rolling galactic_mail back to v3 while wallets exist stops paying Gems into wallets
        /// (the device-grant path returns) - prefer a forward fix.</summary>
        public static async Task<bool> RollbackAsync(string script)
        {
            string devId = await DevelopmentIdAsync();
            string latest = Path.Combine(BackupDir, "latest_" + script + ".txt");
            if (script == Script && !File.Exists(latest)) latest = Path.Combine(BackupDir, "latest.txt"); // first deploy (v1) pointer
            if (devId == null || !File.Exists(latest) || Array.IndexOf(Scripts, script) < 0)
            {
                Log("ABORT: no development environment, no rollback point or not a Mail / Economy script");
                return false;
            }

            string json = File.ReadAllText(File.ReadAllText(latest).Trim());
            if (json.Contains("\"absent\":true"))
            {
                var (d, _) = await UgsOnlineTools.SendAsync("DELETE", ScriptUrl(devId, script), null);
                Log("rollback: " + script + " was absent before -> DELETE HTTP " + d);
                return d >= 200 && d < 300;
            }

            var backup = JsonUtility.FromJson<ScriptBackup>(json);
            if (backup?.activeScript == null || string.IsNullOrEmpty(backup.activeScript.code))
            {
                Log("ABORT: unreadable rollback point " + latest);
                return false;
            }

            var parameters = new StringBuilder();
            foreach (ParamBackup p in backup.activeScript.@params ?? Array.Empty<ParamBackup>())
            {
                if (parameters.Length > 0) parameters.Append(',');
                parameters.Append("{\"name\":\"").Append(p.name).Append("\",\"type\":\"").Append(p.type).Append("\",\"required\":").Append(p.required ? "true" : "false").Append('}');
            }

            var (status, body) = await UgsOnlineTools.SendAsync("PATCH", ScriptUrl(devId, script),
                "{\"params\":[" + parameters + "],\"code\":\"" + Escape(backup.activeScript.code) + "\"}");
            Log("rollback " + script + " restore v" + backup.activeScript.version + " -> HTTP " + status);
            if (status < 200 || status >= 300) return false;
            (status, body) = await UgsOnlineTools.SendAsync("POST", ScriptUrl(devId, script) + "/publish", "{}");
            bool unchanged = status == 400 && body != null && body.Contains("9018");
            Log("rollback " + script + " publish -> HTTP " + status + (unchanged ? " (already active)" : string.Empty));
            return (status >= 200 && status < 300) || unchanged;
        }

        [Serializable] private class ParamBackup { public string name; public string type; public bool required; }
        [Serializable] private class ActiveBackup { public string code; public ParamBackup[] @params; public int version; }
        [Serializable] private class ScriptBackup { public string name; public ActiveBackup activeScript; }

        private static string FirstCommentLine(string code)
        {
            foreach (string line in code.Split('\n'))
            {
                string t = line.Trim();
                if (t.StartsWith("* galactic_", StringComparison.Ordinal)) return t.Substring(2, Math.Min(40, t.Length - 2));
            }

            return "galactic_";
        }

        private static string Escape(string s) =>
            s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t");

        private static string Extract(string json, string key)
        {
            if (string.IsNullOrEmpty(json)) return "?";
            int i = json.IndexOf(key, StringComparison.Ordinal);
            if (i < 0) return "?";
            int j = json.IndexOfAny(new[] { ',', '}' }, i + key.Length);
            return j > i ? json.Substring(i + key.Length, j - i - key.Length).Trim() : "?";
        }

        private static string Sha(string s)
        {
            using (var h = System.Security.Cryptography.SHA256.Create())
            {
                return BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(s))).Replace("-", string.Empty).ToLowerInvariant();
            }
        }

        private static string Write(StringBuilder sb)
        {
            Directory.CreateDirectory(LogDir);
            string path = Path.Combine(LogDir, "plan_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss") + ".txt");
            File.WriteAllText(path, sb.ToString());
            Debug.Log("[MailDeploy] plan written to " + path + "\n" + sb);
            return path;
        }

        private static void Log(string line)
        {
            Directory.CreateDirectory(LogDir);
            File.AppendAllText(Path.Combine(LogDir, "deploy.log"), DateTime.UtcNow.ToString("u") + "  " + line + "\n");
            Debug.Log("[MailDeploy] " + line);
        }
    }
}
