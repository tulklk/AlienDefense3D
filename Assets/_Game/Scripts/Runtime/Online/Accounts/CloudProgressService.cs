using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AlienDefense.Online.Authentication;
using AlienDefense.Save;
using UnityEngine;

namespace AlienDefense.Online.Accounts
{
    /// <summary>cloud_progress.js answer. Every field the script returns must exist here (strict deserialization).</summary>
    [Serializable]
    public sealed class CloudProgressAnswer
    {
        public string status;
        public string reason;
        public bool exists;
        public int revision;
        public string serverUpdatedAt;
        public int schemaVersion;
        public string payloadJson;
    }

    public interface ICloudProgressBackend
    {
        Task<CloudProgressAnswer> GetAsync();
        Task<CloudProgressAnswer> PutAsync(int expectedRevision, int schemaVersion, string payloadJson);
    }

    public sealed class CloudCodeProgressBackend : ICloudProgressBackend
    {
        public const string Endpoint = "cloud_progress";

        public Task<CloudProgressAnswer> GetAsync() =>
            Unity.Services.CloudCode.CloudCodeService.Instance.CallEndpointAsync<CloudProgressAnswer>(Endpoint, new Dictionary<string, object> { { "action", "get" } });

        public Task<CloudProgressAnswer> PutAsync(int expectedRevision, int schemaVersion, string payloadJson) =>
            Unity.Services.CloudCode.CloudCodeService.Instance.CallEndpointAsync<CloudProgressAnswer>(Endpoint, new Dictionary<string, object>
            {
                { "action", "put" }, { "expectedRevision", expectedRevision }, { "schemaVersion", schemaVersion }, { "payloadJson", payloadJson },
            });
    }

    public enum CloudSyncOutcome
    {
        Disabled,
        Skipped,

        /// <summary>The cloud had nothing: this account's progression was uploaded (revision 1).</summary>
        Uploaded,

        /// <summary>Local and cloud progression are the same.</summary>
        InSync,

        /// <summary>Cloud progression was restored into a device that had none (new phone).</summary>
        Restored,

        /// <summary>Both sides had progress: merged monotonically (only gains), then uploaded.</summary>
        Merged,

        /// <summary>Another device wrote in between and the retry also lost: nothing overwritten, try later.</summary>
        Conflict,

        /// <summary>The account changed while the request ran: the answer was dropped.</summary>
        AccountChanged,

        /// <summary>The cloud data is from a newer game version: not applied.</summary>
        FutureSchema,
        Offline,
        Failed
    }

    /// <summary>DEVELOPMENT PROTOTYPE of cross-device progression (GALACTIC IDENTITY 10). Syncs ONLY the progression
    /// subset (CloudProgressPayload) of the ACTIVE account-bound save, through cloud_progress.js (server owner =
    /// authenticated caller, revision + write lock). Never economy. Every await re-checks the account epoch and Player ID
    /// so an answer for account A can never land in account B's save.</summary>
    public sealed class CloudProgressService
    {
        public const int SchemaVersion = 1;

        private readonly IPlayerAuthenticationService _auth;
        private readonly PlayerProfileService _profile;
        private readonly Func<int> _epoch;
        private readonly ICloudProgressBackend _backend;
        private readonly bool _enabled;
        private readonly Action<string> _log;
        private bool _running;

        public CloudProgressService(IPlayerAuthenticationService auth, PlayerProfileService profile, Func<int> accountEpoch,
            ICloudProgressBackend backend, bool enabled, Action<string> log = null)
        {
            _auth = auth;
            _profile = profile;
            _epoch = accountEpoch ?? (() => 0);
            _backend = backend;
            _enabled = enabled;
            _log = log;
        }

        public CloudSyncOutcome LastOutcome { get; private set; } = CloudSyncOutcome.Skipped;

        public async Task<CloudSyncOutcome> SyncAsync()
        {
            if (!_enabled || _backend == null) return LastOutcome = CloudSyncOutcome.Disabled;
            if (_running) return CloudSyncOutcome.Skipped;
            if (_auth == null || !_auth.IsAuthorized) return LastOutcome = CloudSyncOutcome.Offline;
            string player = _auth.PlayerId;
            // only an account-bound save that belongs to the signed-in Player ID is ever synced
            if (_profile == null || string.IsNullOrEmpty(player) || _profile.OwnerPlayerId != player) return LastOutcome = CloudSyncOutcome.Skipped;

            _running = true;
            int epoch = _epoch();
            try
            {
                CloudProgressAnswer server = await _backend.GetAsync();
                if (Changed(epoch, player)) return LastOutcome = CloudSyncOutcome.AccountChanged;
                if (server == null || server.status != "ok") return LastOutcome = Fail(server);
                if (server.exists && server.schemaVersion > SchemaVersion) return LastOutcome = CloudSyncOutcome.FutureSchema;

                CloudProgressPayload local = _profile.ExportCloudProgress();
                if (!server.exists)
                {
                    return LastOutcome = await UploadAsync(epoch, player, 0, local, CloudSyncOutcome.Uploaded, retry: true);
                }

                CloudProgressPayload cloud = Parse(server.payloadJson);
                bool localHad = local.HasProgress;
                bool changed = _profile.MergeCloudProgress(cloud); // only gains - safe in any order
                CloudProgressPayload merged = _profile.ExportCloudProgress();
                if (Same(merged, cloud))
                {
                    _profile.SetCloudBookkeeping(server.revision, DateTime.UtcNow);
                    LastOutcome = changed ? CloudSyncOutcome.Restored : CloudSyncOutcome.InSync;
                    _log?.Invoke("[CloudProgress] " + LastOutcome + " (revision " + server.revision + ").");
                    return LastOutcome;
                }

                return LastOutcome = await UploadAsync(epoch, player, server.revision, merged,
                    localHad && changed ? CloudSyncOutcome.Merged : changed ? CloudSyncOutcome.Restored : CloudSyncOutcome.Uploaded, retry: true);
            }
            catch (Exception e)
            {
                _log?.Invoke("[CloudProgress] sync failed: " + e.GetType().Name);
                return LastOutcome = CloudSyncOutcome.Failed;
            }
            finally
            {
                _running = false;
            }
        }

        private async Task<CloudSyncOutcome> UploadAsync(int epoch, string player, int expectedRevision, CloudProgressPayload payload, CloudSyncOutcome success, bool retry)
        {
            CloudProgressAnswer put = await _backend.PutAsync(expectedRevision, SchemaVersion, JsonUtility.ToJson(payload));
            if (Changed(epoch, player)) return CloudSyncOutcome.AccountChanged;
            if (put != null && put.status == "ok")
            {
                _profile.SetCloudBookkeeping(put.revision, DateTime.UtcNow);
                _log?.Invoke("[CloudProgress] " + success + " (revision " + put.revision + ").");
                return success;
            }

            if (put != null && put.status == "conflict" && retry)
            {
                // another device wrote meanwhile: merge ITS progress (gains only) and try once more on its revision
                CloudProgressPayload theirs = Parse(put.payloadJson);
                _profile.MergeCloudProgress(theirs);
                return await UploadAsync(epoch, player, put.revision, _profile.ExportCloudProgress(), CloudSyncOutcome.Merged, retry: false);
            }

            return put != null && put.status == "conflict" ? CloudSyncOutcome.Conflict : Fail(put);
        }

        private bool Changed(int epoch, string player) => _epoch() != epoch || _auth == null || _auth.PlayerId != player || _profile.OwnerPlayerId != player;

        private CloudSyncOutcome Fail(CloudProgressAnswer a)
        {
            _log?.Invoke("[CloudProgress] server answered " + (a == null ? "nothing" : a.status + "/" + a.reason));
            return a != null && a.status == "disabled" ? CloudSyncOutcome.Disabled : CloudSyncOutcome.Failed;
        }

        private static CloudProgressPayload Parse(string json)
        {
            if (string.IsNullOrEmpty(json)) return new CloudProgressPayload();
            try { return JsonUtility.FromJson<CloudProgressPayload>(json) ?? new CloudProgressPayload(); }
            catch (Exception) { return new CloudProgressPayload(); }
        }

        private static bool Same(CloudProgressPayload a, CloudProgressPayload b) => JsonUtility.ToJson(Normalize(a)) == JsonUtility.ToJson(Normalize(b));

        private static CloudProgressPayload Normalize(CloudProgressPayload p)
        {
            var n = new CloudProgressPayload { HighestUnlockedLevelId = p.HighestUnlockedLevelId ?? string.Empty, PlayerExperience = p.PlayerExperience };
            n.Levels.AddRange(p.Levels ?? new List<CloudLevelProgress>());
            n.Levels.Sort((x, y) => string.CompareOrdinal(x.LevelId, y.LevelId));
            n.UnlockedTowerIds.AddRange(p.UnlockedTowerIds ?? new List<string>());
            n.UnlockedTowerIds.Sort(string.CompareOrdinal);
            return n;
        }
    }
}
