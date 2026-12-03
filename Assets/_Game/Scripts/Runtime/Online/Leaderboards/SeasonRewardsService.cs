using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AlienDefense.Online.Authentication;
using AlienDefense.Save;
using Unity.Services.CloudCode;
using UnityEngine;

namespace AlienDefense.Online.Leaderboards
{
    // ---- answer of Cloud Code season_rewards (Assets/_Game/UGS/CloudCode/season_rewards.js) - strict deserialization:
    // every field the script returns exists here (a test pins the lists on both sides).
    [Serializable]
    public sealed class RewardDefinitionDto
    {
        public string kind;
        public string tier;
        public int coins;
        public int gems;
    }

    [Serializable]
    public sealed class RewardEntitlementDto
    {
        public string entitlementId;
        public string kind;
        public string tier;
        public int coins;
        public int gems;
        /// <summary>eligible | claimed (bound to THIS device, not acknowledged) | other_device (bound to another device) |
        /// recovery_pending (this device asked for recovery) | delivered</summary>
        public string claimStatus;
        public string transactionId;
    }

    [Serializable]
    public sealed class RewardSeasonDto
    {
        public string seasonId;
        public int seasonNumber;
        public bool finalized;
        public int rank;
        public int score;
        public int configVersion;
        public List<RewardEntitlementDto> entitlements;
    }

    [Serializable]
    public sealed class SeasonRewardsAnswer
    {
        /// <summary>ok | claimed | delivered | already_delivered | pending_other_device | rejected | disabled | error</summary>
        public string status;
        public string reason;
        public bool rewardsEnabled;
        public bool claimEnabled;
        public int configVersion;
        public List<RewardDefinitionDto> definitions;
        public List<RewardSeasonDto> seasons;
        public string entitlementId;
        public string transactionId;
        public int coins;
        public int gems;
        /// <summary>Server wallet (migrated accounts): Gems of this grant the server already paid into wallet_v1 (0 = none),
        /// and the wallet balance / revision after that payment. The device applies only gems - walletGems.</summary>
        public int walletGems;
        public int walletAfter;
        public int walletRev;
    }

    /// <summary>Where a server-issued grant lands. Must apply a transaction at most ONCE and persist before returning.</summary>
    public interface ISeasonRewardGrantSink
    {
        /// <returns>True when applied now; false when this transaction was already applied (nothing added).</returns>
        bool ApplyOnce(string transactionId, int coins, int gems);
    }

    /// <summary>The local save: reuses the victory-reward transaction ledger (RewardTransactions) - no schema change.</summary>
    public sealed class ProfileRewardGrantSink : ISeasonRewardGrantSink
    {
        private readonly PlayerProfileService _profile;

        public ProfileRewardGrantSink(PlayerProfileService profile)
        {
            _profile = profile ?? throw new ArgumentNullException(nameof(profile));
        }

        public bool ApplyOnce(string transactionId, int coins, int gems)
        {
            // server-owned Gems (Mail 4.0): Gems the server did NOT pay into the wallet can never be added locally - refuse
            // BEFORE the ledger so nothing is lost (the server keeps the claimed grant)
            if (gems > 0 && _profile.GemsAreServerAuthoritative) throw new GemsNeedServerWalletException(transactionId);
            _profile.BeginBatch();
            try
            {
                if (!_profile.TryRegisterRewardTransaction(transactionId)) return false;
                if (coins > 0) _profile.AddMetaCurrency(coins);
                if (gems > 0) _profile.AddGems(gems);
                return true;
            }
            finally
            {
                _profile.EndBatch(); // one save: ledger entry + currency together
            }
        }
    }

    public enum RewardClaimOutcome
    {
        Granted = 0,
        AlreadyReceived = 1,
        PendingOtherDevice = 2,
        NotAvailable = 3,
        Failed = 4,
        AccountChanged = 5
    }

    /// <summary>Season rewards on the client: lists server entitlements, claims one, applies the grant ONCE (local
    /// transaction ledger) and acknowledges it. Recovery: a claimed-but-unacknowledged entitlement of THIS device is
    /// re-applied (no-op when already in the ledger) and acknowledged on the next list. Never computes eligibility or
    /// amounts itself. Per-scene object (no singleton); null where seasons are not enabled.</summary>
    public sealed class SeasonRewardsService
    {
        public const string EndpointName = "season_rewards";
        private const string InstallIdKey = "AlienDefense.InstallId";

        private readonly IPlayerAuthenticationService _auth;
        private readonly ISeasonRewardGrantSink _sink;
        private readonly Func<Dictionary<string, object>, Task<SeasonRewardsAnswer>> _call;
        private readonly Func<string> _deviceId;
        private bool _busy;

        public SeasonRewardsService(IPlayerAuthenticationService auth, ISeasonRewardGrantSink sink,
            Func<Dictionary<string, object>, Task<SeasonRewardsAnswer>> call = null, Func<string> deviceId = null)
        {
            _auth = auth ?? throw new ArgumentNullException(nameof(auth));
            _sink = sink ?? throw new ArgumentNullException(nameof(sink));
            _call = call ?? (args => CloudCodeService.Instance.CallEndpointAsync<SeasonRewardsAnswer>(EndpointName, args));
            _deviceId = deviceId ?? DeviceKey;
        }

        public bool IsBusy => _busy;
        public SeasonRewardsAnswer Last { get; private set; }

        /// <summary>Lists entitlements and finishes any interrupted delivery of this device. Null on failure.</summary>
        public async Task<SeasonRewardsAnswer> ListAsync()
        {
            if (!_auth.IsAuthorized) return null;
            string owner = _auth.PlayerId;
            // deviceId lets the server tell this device apart: an entitlement bound to another device comes back as
            // "other_device" (never with its transaction id), so it can never be applied here.
            SeasonRewardsAnswer answer = await Call(new Dictionary<string, object> { { "action", "list" }, { "deviceId", _deviceId() } });
            if (answer == null || owner != _auth.PlayerId) return null;
            Last = answer;
            if (answer.status == "ok" && answer.claimEnabled && answer.seasons != null)
            {
                foreach (RewardSeasonDto s in answer.seasons)
                {
                    if (s?.entitlements == null) continue;
                    foreach (RewardEntitlementDto e in s.entitlements)
                    {
                        // claimed but not acknowledged: re-claim on this device returns the same transaction (or
                        // "pending_other_device" when another device holds it) - never a second grant.
                        if (e != null && e.claimStatus == "claimed") await ClaimAsync(e.entitlementId);
                    }
                }
            }

            return answer;
        }

        /// <summary>Server wallet hook (balance, revision) - set by ApplicationServices when the wallet exists. Called when a
        /// claim answer says the server paid the Gems into the wallet.</summary>
        public Action<int, int> WalletBalanceReported { get; set; }

        public async Task<RewardClaimOutcome> ClaimAsync(string entitlementId)
        {
            if (_busy || string.IsNullOrEmpty(entitlementId) || !_auth.IsAuthorized) return RewardClaimOutcome.NotAvailable;
            _busy = true;
            try
            {
                string owner = _auth.PlayerId;
                string device = _deviceId();
                SeasonRewardsAnswer claim = await Call(new Dictionary<string, object>
                    { { "action", "claim" }, { "entitlementId", entitlementId }, { "deviceId", device } });
                if (owner != _auth.PlayerId) return RewardClaimOutcome.AccountChanged; // never apply another account's grant
                if (claim == null) return RewardClaimOutcome.Failed;
                switch (claim.status)
                {
                    case "already_delivered": return RewardClaimOutcome.AlreadyReceived;
                    case "pending_other_device": return RewardClaimOutcome.PendingOtherDevice;
                    case "claimed": break;
                    case "error": return RewardClaimOutcome.Failed;
                    default: return RewardClaimOutcome.NotAvailable;
                }

                if (string.IsNullOrEmpty(claim.transactionId) || claim.entitlementId != entitlementId) return RewardClaimOutcome.Failed;
                int gems = Math.Max(0, claim.gems);
                int walletGems = Math.Min(gems, Math.Max(0, claim.walletGems)); // paid by the server into wallet_v1
                if (walletGems > 0) WalletBalanceReported?.Invoke(claim.walletAfter, claim.walletRev);
                bool applied;
                try
                {
                    applied = _sink.ApplyOnce(claim.transactionId, Math.Max(0, claim.coins), gems - walletGems);
                }
                catch (GemsNeedServerWalletException)
                {
                    return RewardClaimOutcome.Failed; // NOT acknowledged: the server keeps the claimed grant for this device
                }

                // Ack AFTER the local save. A lost ack is harmless: the next list re-claims the same transaction, the
                // local ledger already has it (nothing added) and the ack is sent again.
                await Call(new Dictionary<string, object>
                    { { "action", "ack" }, { "entitlementId", entitlementId }, { "transactionId", claim.transactionId }, { "deviceId", device } });
                return applied ? RewardClaimOutcome.Granted : RewardClaimOutcome.AlreadyReceived;
            }
            finally
            {
                _busy = false;
            }
        }

        private async Task<SeasonRewardsAnswer> Call(Dictionary<string, object> args)
        {
            try
            {
                return await _call(args);
            }
            catch (CloudCodeException)
            {
                return null;
            }
            catch (Exception e) when (!(e is OutOfMemoryException))
            {
                Debug.LogWarning("[SeasonRewards] call failed: " + e.GetType().Name);
                return null;
            }
        }

        /// <summary>Device key for reward binding: SHA-256 of the platform device id (Android: ANDROID_ID, scoped to this
        /// app signing key + device + user - differs per phone, survives a reinstall, is NOT copied to a new phone by
        /// Android auto-backup the way PlayerPrefs are). Only a hash leaves the device. Fallback when the platform has no
        /// id: a random id in PlayerPrefs (per install). Not a security credential: a modified client can send any value.</summary>
        public static string DeviceKey()
        {
            string raw = SystemInfo.deviceUniqueIdentifier;
            if (!string.IsNullOrEmpty(raw) && raw != SystemInfo.unsupportedIdentifier) return "d-" + Sha256Hex(raw + "|aliendefense-season-rewards").Substring(0, 40);
            string id = PlayerPrefs.GetString(InstallIdKey, string.Empty);
            if (id.Length >= 8) return id;
            id = Guid.NewGuid().ToString("N");
            PlayerPrefs.SetString(InstallIdKey, id);
            PlayerPrefs.Save();
            return id;
        }

        private static string Sha256Hex(string text)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(text));
                var sb = new System.Text.StringBuilder(hash.Length * 2);
                foreach (byte b in hash) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        /// <summary>Lost device: asks the server to record a recovery request for an entitlement bound to another device.
        /// Nothing is granted here - support re-binds after checking (the old phone may already have applied it).</summary>
        public async Task<bool> RequestRecoveryAsync(string entitlementId)
        {
            if (string.IsNullOrEmpty(entitlementId) || !_auth.IsAuthorized) return false;
            SeasonRewardsAnswer a = await Call(new Dictionary<string, object>
                { { "action", "recover" }, { "entitlementId", entitlementId }, { "deviceId", _deviceId() } });
            return a != null && a.status == "recovery_requested";
        }
    }
}
