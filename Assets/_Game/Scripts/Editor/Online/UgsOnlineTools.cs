using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using AlienDefense.Online;
using Unity.Services.Core.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;

namespace AlienDefense.EditorTools.Online
{
    /// <summary>Editor-only UGS tools for the Galactic leaderboard:
    /// - Editor environment override (UgsEnvironment; never reaches a player build),
    /// - Access Control: read + back up the current project policy, upsert the "deny player leaderboard writes"
    ///   statement (development directly; production only after an explicit confirmation dialog), remove it (rollback).
    /// Uses the Unity account signed in to the Editor (services gateway token) - no secrets in the project.</summary>
    public static class UgsOnlineTools
    {
        public const string StatementSid = "DenyPlayerLeaderboardWrites";
        const string PolicyFile = "Backend/UGS/AccessControl/project-policy.json";
        const string BackupDir = "Backend/UGS/AccessControl/backups";

        // ------------------------------------------------------------------ environment override (Editor only)

        [MenuItem("AlienDefense/Online/Editor Environment/Development")]
        static void UseDevelopment() => SetOverride(UgsEnvironment.Development);

        [MenuItem("AlienDefense/Online/Editor Environment/Production")]
        static void UseProduction() => SetOverride(UgsEnvironment.Production);

        [MenuItem("AlienDefense/Online/Editor Environment/Build Default (clear override)")]
        static void ClearOverride() => SetOverride(string.Empty);

        public static void SetOverride(string environment)
        {
            if (string.IsNullOrEmpty(environment)) EditorPrefs.DeleteKey(UgsEnvironment.EditorOverrideKey);
            else EditorPrefs.SetString(UgsEnvironment.EditorOverrideKey, environment);
            Debug.Log("[UGS] Editor Play mode environment: " + UgsEnvironment.Selected + " (builds: " + UgsEnvironment.BuildDefault + ")");
        }

        // ------------------------------------------------------------------ Access Control

        [MenuItem("AlienDefense/Online/Access Control/Read + Back Up Policy (Development)")]
        static void ReadDev() => _ = ReadPolicyAsync(UgsEnvironment.Development);

        [MenuItem("AlienDefense/Online/Access Control/Read + Back Up Policy (Production)")]
        static void ReadProd() => _ = ReadPolicyAsync(UgsEnvironment.Production);

        [MenuItem("AlienDefense/Online/Access Control/Apply Leaderboard Write Deny (Development)")]
        static void ApplyDev() => _ = ApplyStatementAsync(UgsEnvironment.Development);

        [MenuItem("AlienDefense/Online/Access Control/Apply Leaderboard Write Deny (PRODUCTION)")]
        static void ApplyProd()
        {
            if (!EditorUtility.DisplayDialog("Production Access Control",
                    "Upsert statement '" + StatementSid + "' into the PRODUCTION project policy?\n\nPlayers will no longer be able to write leaderboard scores directly; " +
                    "only Cloud Code can. The current policy is backed up first.", "Apply to production", "Cancel")) return;
            _ = ApplyStatementAsync(UgsEnvironment.Production);
        }

        [MenuItem("AlienDefense/Online/Access Control/Remove Leaderboard Write Deny (Development)")]
        static void RemoveDev() => _ = RemoveStatementAsync(UgsEnvironment.Development);

        /// <summary>Refreshes the Editor's environment list (it is empty after a domain reload).</summary>
        public static async Task RefreshEnvironmentsAsync()
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type t = asm.GetType("Unity.Services.Core.Editor.Environments.EnvironmentsApi");
                object api = t?.GetProperty("Instance")?.GetValue(null);
                if (api?.GetType().GetMethod("RefreshAsync")?.Invoke(api, null) is Task refresh) await refresh;
            }
        }

        static async Task<string> PolicyUrlAsync(string environment)
        {
            if (EnvironmentId(environment) == null) await RefreshEnvironmentsAsync();
            return PolicyUrl(environment);
        }

        static string PolicyUrl(string environment)
        {
            string envId = EnvironmentId(environment);
            return envId == null ? null
                : "https://services.api.unity.com/access/v1/projects/" + CloudProjectSettings.projectId + "/environments/" + envId + "/resource-policy";
        }

        /// <summary>Environment id from the Editor's environment service. Two assemblies ship a type named
        /// EnvironmentsApi; only one is initialized, so it is resolved by reflection.</summary>
        public static string EnvironmentId(string environment)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type t = asm.GetType("Unity.Services.Core.Editor.Environments.EnvironmentsApi");
                object api = t?.GetProperty("Instance")?.GetValue(null);
                if (api == null) continue;
                if (!(api.GetType().GetProperty("Environments")?.GetValue(api) is System.Collections.IEnumerable list)) continue;
                foreach (object e in list)
                {
                    if ((string)e.GetType().GetField("Name").GetValue(e) == environment) return e.GetType().GetField("Id").GetValue(e).ToString();
                }
            }

            return null;
        }

        public static async Task<string> ReadPolicyAsync(string environment)
        {
            string url = await PolicyUrlAsync(environment);
            if (url == null) return Fail("environment '" + environment + "' not found (open Project Settings > Services > Environments to refresh)");
            (long code, string body) = await SendAsync("GET", url, null);
            if (code != 200) return Fail("GET policy (" + environment + ") HTTP " + code + ": " + Trim(body));
            Directory.CreateDirectory(BackupDir);
            string path = Path.Combine(BackupDir, environment + "_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss") + ".json");
            File.WriteAllText(path, body);
            Debug.Log("[UGS] Access Control (" + environment + ") backed up to " + path + ":\n" + body);
            return body;
        }

        public static async Task<bool> ApplyStatementAsync(string environment)
        {
            string before = await ReadPolicyAsync(environment); // backup first
            if (before == null) return false;
            string statement = ExtractStatement(File.ReadAllText(PolicyFile));
            if (statement == null) return Fail("statement not found in " + PolicyFile) != null;
            (long code, string body) = await SendAsync("PATCH", PolicyUrl(environment), "{\"statements\":[" + statement + "]}");
            if (code < 200 || code >= 300) return Fail("PATCH policy (" + environment + ") HTTP " + code + ": " + Trim(body)) != null;
            string after = await ReadPolicyAsync(environment);
            bool present = after != null && after.Contains(StatementSid);
            Debug.Log("[UGS] Access Control (" + environment + ") statement " + StatementSid + (present ? " ACTIVE" : " NOT FOUND after PATCH"));
            return present;
        }

        public static async Task<bool> RemoveStatementAsync(string environment)
        {
            string before = await ReadPolicyAsync(environment);
            if (before == null) return false;
            (long code, string body) = await SendAsync("DELETE", PolicyUrl(environment) + "/statements",
                "{\"statementIDs\":[\"" + StatementSid + "\"]}");
            Debug.Log("[UGS] Remove statement (" + environment + ") HTTP " + code + ": " + Trim(body));
            return code >= 200 && code < 300;
        }

        static string ExtractStatement(string policyJson)
        {
            int open = policyJson.IndexOf('[');
            int close = policyJson.LastIndexOf(']');
            if (open < 0 || close <= open) return null;
            string inner = policyJson.Substring(open + 1, close - open - 1).Trim();
            return inner.Length == 0 ? null : inner;
        }

        public static async Task<(long, string)> SendAsync(string method, string url, string json)
        {
            string token = await new AccessTokens().GetServicesGatewayTokenAsync();
            using (var req = new UnityWebRequest(url, method))
            {
                req.downloadHandler = new DownloadHandlerBuffer();
                if (json != null)
                {
                    req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
                    req.SetRequestHeader("Content-Type", "application/json");
                }

                req.SetRequestHeader("Authorization", "Bearer " + token); // never logged
                UnityWebRequestAsyncOperation op = req.SendWebRequest();
                while (!op.isDone) await Task.Yield();
                return (req.responseCode, req.downloadHandler != null ? req.downloadHandler.text : string.Empty);
            }
        }

        static string Trim(string s) => string.IsNullOrEmpty(s) ? string.Empty : s.Length > 600 ? s.Substring(0, 600) : s;

        static string Fail(string message)
        {
            Debug.LogError("[UGS] " + message);
            return null;
        }
    }
}
