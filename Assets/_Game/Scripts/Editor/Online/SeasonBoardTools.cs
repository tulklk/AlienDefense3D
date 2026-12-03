using System;
using System.IO;
using System.Threading.Tasks;
using AlienDefense.Online;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.EditorTools.Online
{
    /// <summary>Creates the per-season Galactic boards (galactic_season_s001, s002, ...) through the Leaderboards ADMIN
    /// API: keepBest, descending, NEVER reset - a closed season's board is its archive. Only boards that do not exist are
    /// created; an existing board is never modified or deleted. Development only: production seasons wait for the
    /// owner's approval of a start date (Backend/UGS/ONLINE_2_0.md). Results go to Logs/CloudCodeDeploy.txt.</summary>
    public static class SeasonBoardTools
    {
        // Keep identical to SEASON in submit_campaign_run.js / SCHEDULE in get_galactic_season.js.
        public static readonly DateTime EpochUtc = new DateTime(2026, 11, 9, 0, 0, 0, DateTimeKind.Utc);
        public const int LengthDays = 28;
        public const string BoardPrefix = "galactic_season_";
        private const string LogFile = "Logs/CloudCodeDeploy.txt";

        public static int SeasonNumberAt(DateTime utc) =>
            utc < EpochUtc ? 1 : (int)Math.Floor((utc - EpochUtc).TotalDays / LengthDays) + 1;

        public static string BoardIdFor(int number) => BoardPrefix + "s" + number.ToString("000");

        [MenuItem("AlienDefense/Online/Season/Create Season Boards - current + 2 (Development)")]
        private static void CreateDevelopment() => _ = EnsureBoardsAsync(UgsEnvironment.Development, 3);

        /// <summary>Ensures boards for the current season and the next (count - 1). Returns false on any error.</summary>
        public static async Task<bool> EnsureBoardsAsync(string environment, int count)
        {
            if (environment != UgsEnvironment.Development)
            {
                Log("ABORT: season boards on '" + environment + "' need the owner's approval");
                return false;
            }

            if (UgsOnlineTools.EnvironmentId(environment) == null) await UgsOnlineTools.RefreshEnvironmentsAsync();
            string envId = UgsOnlineTools.EnvironmentId(environment);
            if (envId == null)
            {
                Log("ABORT: environment '" + environment + "' not found");
                return false;
            }

            string baseUrl = "https://services.api.unity.com/leaderboards/v1/projects/" + CloudProjectSettings.projectId +
                             "/environments/" + envId + "/leaderboards";
            int first = SeasonNumberAt(DateTime.UtcNow);
            bool ok = true;
            for (int n = first; n < first + Math.Max(1, count); n++)
            {
                string id = BoardIdFor(n);
                var (status, body) = await UgsOnlineTools.SendAsync("GET", baseUrl + "/" + id, null);
                if (status == 200)
                {
                    Log(environment + " " + id + ": exists (untouched)");
                    continue;
                }

                if (status != 404)
                {
                    Log(environment + " " + id + ": GET HTTP " + status + " " + Trim(body));
                    ok = false;
                    continue;
                }

                DateTime start = EpochUtc.AddDays((n - 1) * LengthDays);
                // name: letters, digits, spaces only (the API rejects brackets/commas)
                string create = "{\"id\":\"" + id + "\",\"name\":\"Galactic Season " + n + " from " + start.ToString("yyyy MM dd") + " UTC\"," +
                                "\"sortOrder\":\"desc\",\"updateType\":\"keepBest\"}";
                (status, body) = await UgsOnlineTools.SendAsync("POST", baseUrl, create);
                bool created = status >= 200 && status < 300;
                ok &= created;
                Log(environment + " " + id + ": " + (created ? "CREATED" : "create HTTP " + status + " " + Trim(body)));
            }

            return ok;
        }

        // ------------------------------------------------------------------ QA season series (development only)
        // Keep identical to SEASON.qaSchedules.development in the Cloud Code scripts (a node test compares them).
        public static readonly DateTime QaEpochUtc = new DateTime(2026, 11, 23, 0, 0, 0, DateTimeKind.Utc);
        public const int QaLengthMinutes = 4;
        public const string QaBoardPrefix = "galactic_qa_q";

        public static int QaSeasonNumberAt(DateTime utc) => (int)Math.Floor((utc - QaEpochUtc).TotalMinutes / QaLengthMinutes) + 1;
        public static string QaBoardIdFor(int number) => QaBoardPrefix + number.ToString("000000");

        [MenuItem("AlienDefense/Online/Season/QA - Create boards for the next 5 QA seasons (Development)")]
        private static void QaCreate() => _ = EnsureQaBoardsAsync(5);

        [MenuItem("AlienDefense/Online/Season/QA - Delete finished QA boards (Development)")]
        private static void QaCleanup() => _ = DeleteFinishedQaBoardsAsync();

        /// <summary>Creates the boards of the current QA season and the next (count - 1): keepBest, desc, no reset.
        /// Development only. Used before the live lifecycle test (live_check.mjs lifecycle).</summary>
        public static async Task<bool> EnsureQaBoardsAsync(int count)
        {
            string baseUrl = await BoardsUrlAsync();
            if (baseUrl == null) return false;
            int first = QaSeasonNumberAt(DateTime.UtcNow);
            bool ok = true;
            for (int n = first; n < first + Math.Max(1, count); n++)
            {
                string id = QaBoardIdFor(n);
                var (status, _) = await UgsOnlineTools.SendAsync("GET", baseUrl + "/" + id, null);
                if (status == 200) continue;
                (status, _) = await UgsOnlineTools.SendAsync("POST", baseUrl,
                    "{\"id\":\"" + id + "\",\"name\":\"QA Season " + n + "\",\"sortOrder\":\"desc\",\"updateType\":\"keepBest\"}");
                bool created = status >= 200 && status < 300;
                ok &= created;
                Log("development " + id + ": " + (created ? "CREATED (QA)" : "create HTTP " + status));
            }

            return ok;
        }

        /// <summary>Deletes QA boards (id matches galactic_qa_q + 6 digits, nothing else) whose season ended more than an
        /// hour ago. Real season boards can never match the pattern.</summary>
        public static async Task<int> DeleteFinishedQaBoardsAsync()
        {
            string baseUrl = await BoardsUrlAsync();
            if (baseUrl == null) return 0;
            var (status, body) = await UgsOnlineTools.SendAsync("GET", baseUrl + "?limit=100", null);
            if (status != 200) return 0;
            int current = QaSeasonNumberAt(DateTime.UtcNow.AddHours(-1));
            int deleted = 0;
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(body ?? string.Empty, "\"id\":\"(" + QaBoardPrefix + "(\\d{6}))\""))
            {
                if (int.Parse(m.Groups[2].Value) >= current) continue;
                var (del, _) = await UgsOnlineTools.SendAsync("DELETE", baseUrl + "/" + m.Groups[1].Value, null);
                if (del >= 200 && del < 300) deleted++;
                Log("development " + m.Groups[1].Value + ": QA cleanup DELETE HTTP " + del);
            }

            return deleted;
        }

        private static async Task<string> BoardsUrlAsync()
        {
            if (UgsOnlineTools.EnvironmentId(UgsEnvironment.Development) == null) await UgsOnlineTools.RefreshEnvironmentsAsync();
            string envId = UgsOnlineTools.EnvironmentId(UgsEnvironment.Development); // QA series exists on development only
            return envId == null ? null : "https://services.api.unity.com/leaderboards/v1/projects/" + CloudProjectSettings.projectId + "/environments/" + envId + "/leaderboards";
        }

        private static string Trim(string s) => string.IsNullOrEmpty(s) ? string.Empty : s.Length > 300 ? s.Substring(0, 300) : s;

        private static void Log(string line)
        {
            string stamped = DateTime.UtcNow.ToString("u") + " [SeasonBoards] " + line;
            Debug.Log(stamped);
            Directory.CreateDirectory(Path.GetDirectoryName(LogFile));
            File.AppendAllText(LogFile, stamped + System.Environment.NewLine);
        }
    }
}
