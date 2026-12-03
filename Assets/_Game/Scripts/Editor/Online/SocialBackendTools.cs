using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using AlienDefense.Online;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.EditorTools.Online
{
    /// <summary>Social Phase 1 backend set-up, DEVELOPMENT ONLY (every entry point refuses another environment):
    ///   1. galactic_social Cloud Code script,
    ///   2. Cloud Save indexes soc_name / soc_handle (protected player data) - created BEFORE the first profile is saved,
    ///      because Cloud Save only indexes data written after the index exists,
    ///   3. the random Friend Code salt (private custom data; created once, never replaced, never logged),
    ///   4. Access Control: players cannot write Friends relationships / messages directly (backup first; removable).
    /// Idempotent. Uses the Editor's Unity account (services gateway token); nothing secret is stored in the project.</summary>
    public static class SocialBackendTools
    {
        private const string Script = "galactic_social";
        private const string PolicyFile = "Backend/UGS/AccessControl/social-policy.json";
        private const string LogFile = "Logs/SocialBackend.txt";
        private static readonly string[] IndexKeys = { "soc_name", "soc_handle" };
        private static readonly string[] Statements = { "DenyPlayerFriendRelationshipWrites", "DenyPlayerFriendMessages" };

        [MenuItem("AlienDefense/Online/Social/1. Set Up Social Backend (Development)")]
        private static void SetUpMenu() => _ = SetUpAsync();

        [MenuItem("AlienDefense/Online/Social/2. Apply Friends Write Deny (Development)")]
        private static void ApplyMenu() => _ = ApplyPolicyAsync();

        [MenuItem("AlienDefense/Online/Social/3. Remove Friends Write Deny (Development, rollback)")]
        private static void RemoveMenu() => _ = RemovePolicyAsync();

        [MenuItem("AlienDefense/Online/Social/4. Verify Social Backend (Development)")]
        private static void VerifyMenu() => _ = VerifyAsync();

        public static async Task<bool> SetUpAsync()
        {
            string env = await DevelopmentIdAsync();
            if (env == null) return false;
            bool ok = await EnsureIndexesAsync(env);
            ok &= await EnsureSaltAsync(env);
            ok &= await CloudCodeDeployTools.DeployDevelopmentScriptAsync(Script);
            Log(ok ? "set-up finished" : "set-up finished WITH ERRORS");
            return ok;
        }

        public static async Task<bool> EnsureIndexesAsync(string env)
        {
            string url = SaveUrl(env) + "/indexes";
            var (code, body) = await UgsOnlineTools.SendAsync("GET", url, null);
            if (code != 200) return Fail("GET indexes HTTP " + code);
            bool ok = true;
            foreach (string key in IndexKeys)
            {
                if (body.Contains("\"" + key + "\""))
                {
                    Log("index " + key + ": present");
                    continue;
                }

                var (c, b) = await UgsOnlineTools.SendAsync("POST", url + "/players/protected", "{\"indexConfig\":{\"fields\":[{\"key\":\"" + key + "\",\"asc\":true}]}}");
                Log("index " + key + ": create -> HTTP " + c + " " + CloudCodeDeployTools.Short(b));
                ok &= c >= 200 && c < 300;
            }

            return ok;
        }

        /// <summary>48 random bytes, created once. Replacing it would not change existing codes (they are stored), but it
        /// must never be readable by a client: private custom data, server only.</summary>
        private static async Task<bool> EnsureSaltAsync(string env)
        {
            string url = SaveUrl(env) + "/custom/soc-config/private/items";
            var (code, body) = await UgsOnlineTools.SendAsync("GET", url, null);
            if (code != 200) return Fail("GET salt HTTP " + code);
            if (body.Contains("\"salt\""))
            {
                Log("salt: present");
                return true;
            }

            var bytes = new byte[48];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
            var hex = new StringBuilder(96);
            foreach (byte b in bytes) hex.Append(b.ToString("x2"));
            var (c, _) = await UgsOnlineTools.SendAsync("POST", url, "{\"key\":\"salt\",\"value\":\"" + hex + "\"}");
            Log("salt: create -> HTTP " + c); // the value is never logged
            return c >= 200 && c < 300;
        }

        public static async Task<bool> ApplyPolicyAsync()
        {
            string env = await DevelopmentIdAsync();
            if (env == null) return false;
            string before = await UgsOnlineTools.ReadPolicyAsync(UgsEnvironment.Development); // backup first
            if (before == null) return false;
            var (code, body) = await UgsOnlineTools.SendAsync("PATCH", PolicyUrl(env), File.ReadAllText(PolicyFile));
            Log("policy PATCH -> HTTP " + code + " " + CloudCodeDeployTools.Short(body));
            string after = await UgsOnlineTools.ReadPolicyAsync(UgsEnvironment.Development);
            bool ok = after != null && after.Contains("DenyPlayerLeaderboardWrites") == before.Contains("DenyPlayerLeaderboardWrites");
            foreach (string s in Statements) ok &= after != null && after.Contains(s);
            Log(ok ? "policy ACTIVE, other statements kept" : "policy NOT as expected - check the dashboard");
            return ok;
        }

        public static async Task<bool> RemovePolicyAsync()
        {
            string env = await DevelopmentIdAsync();
            if (env == null) return false;
            if (await UgsOnlineTools.ReadPolicyAsync(UgsEnvironment.Development) == null) return false;
            var (code, body) = await UgsOnlineTools.SendAsync("DELETE", PolicyUrl(env) + "/statements", "{\"statementIDs\":[\"" + string.Join("\",\"", Statements) + "\"]}");
            Log("policy DELETE statements -> HTTP " + code + " " + CloudCodeDeployTools.Short(body));
            return code >= 200 && code < 300;
        }

        public static async Task<bool> VerifyAsync()
        {
            string env = await DevelopmentIdAsync();
            if (env == null) return false;
            var (c1, indexes) = await UgsOnlineTools.SendAsync("GET", SaveUrl(env) + "/indexes", null);
            var (c2, config) = await UgsOnlineTools.SendAsync("GET", SaveUrl(env) + "/custom/soc-config/private/items", null);
            var (c3, policy) = await UgsOnlineTools.SendAsync("GET", PolicyUrl(env), null);
            var (c4, script) = await UgsOnlineTools.SendAsync("GET", "https://services.api.unity.com/cloud-code/v1/projects/" + CloudProjectSettings.projectId + "/environments/" + env + "/scripts/" + Script, null);
            bool same = c4 == 200 && script.Contains(CloudCodeDeployTools.Escape("galactic_social - GLOBAL FRIENDS"));
            Log("verify: indexes HTTP " + c1 + " " + (indexes.Contains("soc_name") && indexes.Contains("soc_handle")) + " | salt HTTP " + c2 + " " + config.Contains("\"salt\"")
                + " | policy HTTP " + c3 + " " + (policy.Contains(Statements[0]) && policy.Contains(Statements[1])) + " | script HTTP " + c4 + " " + same);
            return same && c1 == 200 && c2 == 200 && c3 == 200;
        }

        private static async Task<string> DevelopmentIdAsync()
        {
            if (UgsOnlineTools.EnvironmentId(UgsEnvironment.Development) == null) await UgsOnlineTools.RefreshEnvironmentsAsync();
            string env = UgsOnlineTools.EnvironmentId(UgsEnvironment.Development);
            if (env == null) Fail("development environment not found");
            return env;
        }

        private static string SaveUrl(string env) =>
            "https://services.api.unity.com/cloud-save/v1/data/projects/" + CloudProjectSettings.projectId + "/environments/" + env;

        private static string PolicyUrl(string env) =>
            "https://services.api.unity.com/access/v1/projects/" + CloudProjectSettings.projectId + "/environments/" + env + "/resource-policy";

        private static bool Fail(string message)
        {
            Log("FAILED: " + message);
            return false;
        }

        private static void Log(string line)
        {
            Directory.CreateDirectory("Logs");
            File.AppendAllText(LogFile, DateTime.UtcNow.ToString("u") + "  " + line + "\n");
            Debug.Log("[SocialBackend] " + line);
        }
    }
}
