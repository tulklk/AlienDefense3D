using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using AlienDefense.Online;
using AlienDefense.Online.Social;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.EditorTools.Online
{
    /// <summary>DEVELOPMENT QA tool: gives ONE named test player every avatar and frame of the cosmetics catalog, so the
    /// collection can be reviewed without the (not yet trusted) online purchase. Online ownership lives in the player's
    /// protected Cloud Save item `soc_cosmetics` (galactic_social keeps it; a client can never write it), so this writes it
    /// through the Cloud Save ADMIN API with the Editor's Unity account (services gateway token, never stored or logged).
    ///  * development only - refused in code for any other environment;
    ///  * merges with what the player already owns (titles and earned items stay), never removes anything;
    ///  * writes with the item's writeLock (a concurrent server change makes it fail instead of overwriting);
    ///  * every run is logged to Logs/DevCosmeticGrant.txt.
    /// Equipping stays the player's choice (nothing is equipped here).</summary>
    public static class DevCosmeticGrantTools
    {
        private const string Key = "soc_cosmetics";
        private const string LogFile = "Logs/DevCosmeticGrant.txt";

        public static async Task<string> GrantAllAvatarsAndFramesAsync(string environment, string playerId)
        {
            if (environment != UgsEnvironment.Development) return Fail("refused: development only");
            if (string.IsNullOrEmpty(playerId)) return Fail("player id required");
            if (UgsOnlineTools.EnvironmentId(environment) == null) await UgsOnlineTools.RefreshEnvironmentsAsync();
            string envId = UgsOnlineTools.EnvironmentId(environment);
            if (envId == null) return Fail("environment not found");
            string url = "https://services.api.unity.com/cloud-save/v1/data/projects/" + CloudProjectSettings.projectId + "/environments/" + envId +
                         "/players/" + playerId + "/protected/items";
            var (status, body) = await UgsOnlineTools.SendAsync("GET", url + "?keys=" + Key, null);
            if (status != 200) return Fail("read " + Key + " HTTP " + status);
            var item = (JObject)((JArray)JObject.Parse(body)["results"])?.First;
            string writeLock = item != null ? (string)item["writeLock"] : null;
            var value = item?["value"] as JObject ?? new JObject { ["v"] = 1 };
            var owned = value["owned"] as JArray ?? new JArray();
            var unlockedAt = value["unlockedAt"] as JObject ?? new JObject();
            var have = new HashSet<string>();
            foreach (JToken t in owned) have.Add((string)t);

            var all = new List<CosmeticDefinition>();
            var frames = new List<CosmeticDefinition>();
            CosmeticCatalog.Of(CosmeticKind.Avatar, all);
            CosmeticCatalog.Of(CosmeticKind.Frame, frames);
            all.AddRange(frames);
            string now = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ");
            int added = 0;
            foreach (CosmeticDefinition d in all)
            {
                if (!have.Add(d.Id)) continue;
                owned.Add(d.Id);
                unlockedAt[d.Id] = now;
                added++;
            }

            if (added == 0) return Log("NOTHING TO DO player .." + Short(playerId) + " already owns all " + all.Count + " avatars + frames");
            value["v"] = 1;
            value["owned"] = owned;
            value["unlockedAt"] = unlockedAt;
            var put = new JObject { ["key"] = Key, ["value"] = value };
            if (writeLock != null) put["writeLock"] = writeLock;
            (status, body) = await UgsOnlineTools.SendAsync("POST", url, put.ToString(Newtonsoft.Json.Formatting.None));
            if (status < 200 || status >= 300) return Fail("write " + Key + " HTTP " + status + " (a concurrent change? run again)");
            return Log("GRANTED " + added + " avatars/frames to player .." + Short(playerId) + " on " + environment + " (now owns " + owned.Count + " cosmetics)");
        }

        private static string Short(string id) => id.Substring(Math.Max(0, id.Length - 6));

        private static string Fail(string message) => Log("FAILED " + message);

        private static string Log(string line)
        {
            Directory.CreateDirectory("Logs");
            string stamped = DateTime.UtcNow.ToString("u") + "  " + line;
            File.AppendAllText(LogFile, stamped + "\n");
            Debug.Log("[DevCosmeticGrant] " + stamped);
            return line;
        }
    }
}
