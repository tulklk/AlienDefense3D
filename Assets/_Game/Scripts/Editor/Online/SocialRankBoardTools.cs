using System;
using System.IO;
using System.Threading.Tasks;
using AlienDefense.Online;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.EditorTools.Online
{
    /// <summary>Social Phase 3 ranking boards (Combat Power / Zombie Slayer x all-time / weekly / monthly) through the
    /// Leaderboards ADMIN API. keepBest, descending. Weekly boards reset Monday 00:00 UTC, monthly boards the 1st 00:00 UTC,
    /// both with archive on (the archived versions are the foundation for period rewards, which stay OFF). Only missing
    /// boards are created; an existing board is never modified or deleted. DEVELOPMENT ONLY. Ids = CONFIG.boards in
    /// galactic_social.js. Results go to Logs/CloudCodeDeploy.txt.</summary>
    public static class SocialRankBoardTools
    {
        private const string LogFile = "Logs/CloudCodeDeploy.txt";

        private static readonly (string id, string name, string period)[] Boards =
        {
            ("galactic_power_alltime", "Galactic Combat Power All Time", "alltime"),
            ("galactic_power_weekly", "Galactic Combat Power Weekly", "weekly"),
            ("galactic_power_monthly", "Galactic Combat Power Monthly", "monthly"),
            ("galactic_zombies_alltime", "Galactic Zombie Slayer All Time", "alltime"),
            ("galactic_zombies_weekly", "Galactic Zombie Slayer Weekly", "weekly"),
            ("galactic_zombies_monthly", "Galactic Zombie Slayer Monthly", "monthly"),
        };

        [MenuItem("AlienDefense/Online/Social/6. Create Phase 3 Ranking Boards (Development)")]
        private static void CreateDevelopment() => _ = EnsureBoardsAsync();

        [MenuItem("AlienDefense/Online/Social/7. Deploy galactic_social (Development)")]
        private static void DeploySocial() => _ = CloudCodeDeployTools.DeployDevelopmentScriptAsync("galactic_social");

        public static async Task<bool> EnsureBoardsAsync()
        {
            if (UgsOnlineTools.EnvironmentId(UgsEnvironment.Development) == null) await UgsOnlineTools.RefreshEnvironmentsAsync();
            string envId = UgsOnlineTools.EnvironmentId(UgsEnvironment.Development);
            if (envId == null)
            {
                Log("ABORT: development environment not found");
                return false;
            }

            string baseUrl = "https://services.api.unity.com/leaderboards/v1/projects/" + CloudProjectSettings.projectId + "/environments/" + envId + "/leaderboards";
            bool ok = true;
            foreach (var b in Boards)
            {
                var (status, body) = await UgsOnlineTools.SendAsync("GET", baseUrl + "/" + b.id, null);
                if (status == 200)
                {
                    Log("development " + b.id + ": exists (untouched) " + Short(body));
                    continue;
                }

                if (status != 404)
                {
                    Log("development " + b.id + ": GET HTTP " + status + " " + Short(body));
                    ok = false;
                    continue;
                }

                string create = "{\"id\":\"" + b.id + "\",\"name\":\"" + b.name + "\",\"sortOrder\":\"desc\",\"updateType\":\"keepBest\"" + ResetJson(b.period, DateTime.UtcNow) + "}";
                (status, body) = await UgsOnlineTools.SendAsync("POST", baseUrl, create);
                bool created = status >= 200 && status < 300;
                ok &= created;
                Log("development " + b.id + ": " + (created ? "CREATED" : "create HTTP " + status + " " + Short(body)));
            }

            Log("Phase 3 boards: " + (ok ? "OK" : "SEE ERRORS ABOVE"));
            return ok;
        }

        /// <summary>First reset = the next period boundary (UTC); cron in UTC.</summary>
        public static string ResetJson(string period, DateTime nowUtc)
        {
            if (period == "weekly")
            {
                int toMonday = ((int)DayOfWeek.Monday - (int)nowUtc.DayOfWeek + 7) % 7;
                DateTime start = nowUtc.Date.AddDays(toMonday == 0 ? 7 : toMonday);
                return ",\"resetConfig\":{\"start\":\"" + start.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'") + "\",\"schedule\":\"0 0 * * 1\",\"archive\":true}";
            }

            if (period == "monthly")
            {
                DateTime start = new DateTime(nowUtc.Year, nowUtc.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(1);
                return ",\"resetConfig\":{\"start\":\"" + start.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'") + "\",\"schedule\":\"0 0 1 * *\",\"archive\":true}";
            }

            return string.Empty;
        }

        private static string Short(string s) => string.IsNullOrEmpty(s) ? string.Empty : s.Length > 400 ? s.Substring(0, 400) : s;

        private static void Log(string line)
        {
            Debug.Log("[SocialRankBoards] " + line);
            Directory.CreateDirectory("Logs");
            File.AppendAllText(LogFile, DateTime.UtcNow.ToString("u") + " " + line + System.Environment.NewLine);
        }
    }
}
