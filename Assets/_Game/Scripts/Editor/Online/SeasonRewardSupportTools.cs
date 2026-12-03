using System;
using System.IO;
using System.Threading.Tasks;
using AlienDefense.Online;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.EditorTools.Online
{
    /// <summary>SUPPORT tool for the lost-device case of season rewards (season_rewards.js, at-most-once delivery).
    /// Re-binds ONE entitlement of ONE player to the device that filed a recovery request - only when:
    ///  * the entitlement is "claimed" (never when delivered or eligible),
    ///  * the target device appears in its recovery requests (the player asked from that device),
    ///  * a support ticket reference is given (stored in the audit trail).
    /// The previous device stays recorded in `rebinds` (audit) and can no longer claim or ack. Support must first check
    /// that the old device did not apply the grant (e.g. player statement + no ack) - the server cannot prove it.
    /// Development only: production support needs the owner's approval of this procedure (refused in code).
    /// Writes with the item's writeLock (a concurrent player claim makes the rebind fail instead of overwriting).</summary>
    public static class SeasonRewardSupportTools
    {
        private const string LogFile = "Logs/SeasonRewardSupport.txt";

        public static async Task<string> RebindAsync(string environment, string playerId, string entitlementId, string newDevice, string ticket, bool qa = false)
        {
            if (environment != UgsEnvironment.Development) return Fail("refused: production support re-binding needs owner approval");
            if (string.IsNullOrEmpty(playerId) || string.IsNullOrEmpty(entitlementId) || string.IsNullOrEmpty(newDevice) || string.IsNullOrEmpty(ticket))
                return Fail("player, entitlement, device and ticket are required");
            if (UgsOnlineTools.EnvironmentId(environment) == null) await UgsOnlineTools.RefreshEnvironmentsAsync();
            string envId = UgsOnlineTools.EnvironmentId(environment);
            if (envId == null) return Fail("environment not found");
            string key = qa ? "galactic_qa_season_rewards" : "galactic_season_rewards";
            string url = "https://services.api.unity.com/cloud-save/v1/data/projects/" + CloudProjectSettings.projectId + "/environments/" + envId +
                         "/players/" + playerId + "/protected/items";
            var (status, body) = await UgsOnlineTools.SendAsync("GET", url + "?keys=" + key, null);
            if (status != 200) return Fail("read ledger HTTP " + status);
            JObject item = (JObject)((JArray)JObject.Parse(body)["results"])?.First;
            if (item == null) return Fail("no reward ledger for this player");
            string writeLock = (string)item["writeLock"];
            var ledger = (JObject)item["value"];
            string seasonId = entitlementId.Split(':')[0];
            var e = ledger?["seasons"]?[seasonId]?["entitlements"]?[entitlementId] as JObject;
            if (e == null) return Fail("entitlement not found");
            if ((string)e["status"] != "claimed") return Fail("refused: status is '" + (string)e["status"] + "' (only an undelivered claim can be re-bound)");
            bool requested = false;
            foreach (JToken r in (e["recovery"] as JArray) ?? new JArray()) requested |= (string)r["device"] == newDevice;
            if (!requested) return Fail("refused: the device did not file a recovery request");
            string oldDevice = (string)e["device"];
            var rebinds = (e["rebinds"] as JArray) ?? new JArray();
            rebinds.Add(new JObject { ["from"] = oldDevice, ["to"] = newDevice, ["at"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), ["ticket"] = ticket, ["by"] = "support" });
            e["rebinds"] = rebinds;
            e["device"] = newDevice;
            e["recovery"] = new JArray();
            var put = new JObject { ["key"] = key, ["value"] = ledger, ["writeLock"] = writeLock };
            (status, body) = await UgsOnlineTools.SendAsync("POST", url, put.ToString(Newtonsoft.Json.Formatting.None));
            if (status < 200 || status >= 300) return Fail("write ledger HTTP " + status + " (a concurrent change? retry after checking)");
            return Log("REBOUND " + entitlementId + " of player .." + playerId.Substring(Math.Max(0, playerId.Length - 6)) + " -> device " + newDevice + " (ticket " + ticket + ")");
        }

        private static string Fail(string message) => Log("FAILED " + message);

        private static string Log(string line)
        {
            Directory.CreateDirectory("Logs");
            string stamped = DateTime.UtcNow.ToString("u") + "  " + line;
            File.AppendAllText(LogFile, stamped + "\n");
            Debug.Log("[SeasonRewardSupport] " + stamped);
            return line;
        }
    }
}
