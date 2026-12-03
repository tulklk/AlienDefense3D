using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AlienDefense.Online.Social;
using UnityEngine;

namespace AlienDefense.Economy
{
    // Wire classes of galactic_wallet.js (JsonUtility: names match the script).

    [Serializable]
    public sealed class WalletTxDto
    {
        public string id;
        public string op;
        public string res;
        public int delta;
        public int before;
        public int after;
        public int rev;
        public long at;
        public string src;
    }

    /// <summary>Server Play Energy (null / authoritative=false = the energy still lives in the device save).</summary>
    [Serializable]
    public sealed class WalletEnergyDto
    {
        public bool authoritative;
        public int amount;
        public long sinceMs;
        public int max;
        public long regenMs;
        public long serverNow;
    }

    [Serializable]
    public sealed class EnergySpendDataDto
    {
        /// <summary>applied | already_applied</summary>
        public string result;
        public WalletEnergyDto energy;
    }

    [Serializable] internal sealed class EnergySpendRequest { public string op; public string txId; }

    [Serializable]
    public sealed class WalletDataDto
    {
        public WalletEnergyDto energy;
        public bool authoritative;
        public int gems;
        public int rev;
        public long updatedAt;
        public string migrationId;
        public long serverNow;
        public List<WalletTxDto> recent = new List<WalletTxDto>();
    }

    [Serializable]
    public sealed class WalletSpendDataDto
    {
        public WalletEnergyDto energy;
        public string result;
        public int gems;
        public int rev;
        public WalletTxDto tx;
    }

    [Serializable] internal sealed class WalletSpendRequest { public string op; public string txId; }

    /// <summary>Today's server login reward. Gems (day 7) are already in the wallet; coins are a device grant applied once by tx.</summary>
    [Serializable]
    public sealed class DailyLoginGrantDto
    {
        public string tx;
        public string day;
        public int streak;
        public int coins;
        public int gems;
        public long at;
    }

    [Serializable]
    public sealed class DailyLoginDataDto
    {
        /// <summary>applied | already_claimed (same grant again: lost answer, second tap, other device)</summary>
        public string result;
        public DailyLoginGrantDto grant;
        public int gems;
        public int rev;
        public long serverNow;
    }

    public sealed class WalletBackendException : Exception
    {
        public readonly string Reason;
        public readonly bool Transient;

        public WalletBackendException(string reason, bool transient) : base(reason)
        {
            Reason = reason;
            Transient = transient;
        }
    }

    public interface IServerWalletBackend
    {
        Task<WalletDataDto> GetAsync();

        /// <summary>Server-priced spend; the client names the operation and a unique transaction id, never an amount.</summary>
        Task<WalletSpendDataDto> SpendAsync(string op, string txId);

        /// <summary>Claims today's login reward on SERVER time; idempotent per UTC day.</summary>
        Task<DailyLoginDataDto> DailyLoginAsync();

        /// <summary>Server-priced Play Energy entry debit ("campaign_entry" / "event_entry:&lt;mode&gt;"), idempotent per txId.</summary>
        Task<EnergySpendDataDto> EnergySpendAsync(string op, string txId);
    }

    /// <summary>galactic_wallet.js through the shared Cloud Code seam ({action, payloadJson} -> {status, reason, dataJson}).</summary>
    public sealed class GalacticWalletBackend : IServerWalletBackend
    {
        public const string Endpoint = "galactic_wallet";
        private readonly ISocialBackend _backend;
        private readonly Func<bool> _ready;

        /// <param name="ready">True only while the signed-in session runs in the environment the wallet is enabled for.</param>
        public GalacticWalletBackend(ISocialBackend backend, Func<bool> ready = null)
        {
            _backend = backend ?? throw new ArgumentNullException(nameof(backend));
            _ready = ready;
        }

        public Task<WalletDataDto> GetAsync() => Call<WalletDataDto>("get", "{}");

        public Task<WalletSpendDataDto> SpendAsync(string op, string txId) =>
            Call<WalletSpendDataDto>("spend", JsonUtility.ToJson(new WalletSpendRequest { op = op, txId = txId }));

        public Task<DailyLoginDataDto> DailyLoginAsync() => Call<DailyLoginDataDto>("daily_login", "{}");

        public Task<EnergySpendDataDto> EnergySpendAsync(string op, string txId) =>
            Call<EnergySpendDataDto>("energy_spend", JsonUtility.ToJson(new EnergySpendRequest { op = op, txId = txId }));

        private async Task<T> Call<T>(string action, string payload) where T : class
        {
            if (_ready != null && !_ready()) throw new WalletBackendException("not_signed_in_to_wallet_environment", true);
            SocialAnswer answer;
            try
            {
                answer = await _backend.CallAsync(action, payload);
            }
            catch (Exception e)
            {
                throw new WalletBackendException("service_unavailable: " + e.GetType().Name, true);
            }

            if (answer == null) throw new WalletBackendException("no_answer", true);
            if (answer.status == "ok") return string.IsNullOrEmpty(answer.dataJson) ? null : JsonUtility.FromJson<T>(answer.dataJson);
            bool transient = answer.status == "error" || answer.reason == "rate_limited" || answer.reason == "conflict";
            throw new WalletBackendException(string.IsNullOrEmpty(answer.reason) ? answer.status : answer.reason, transient);
        }
    }
}
