using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AlienDefense.Save;
using UnityEngine;

namespace AlienDefense.Economy
{
    public enum WalletSyncStatus
    {
        NotAuthoritative = 0, // never migrated: Gems stay in the device save (unchanged economy)
        Loading = 1,
        Ready = 2,
        Offline = 3, // authoritative, showing the last cached balance; spends wait for the connection
    }

    public enum WalletSpendResult
    {
        Applied = 0,
        AlreadyApplied = 1, // a retry of the same transaction: charged once
        NotEnoughGems = 2,
        DailyLimit = 3,
        Offline = 4, // outcome unknown - the same transaction id is retried later, never a second charge
        NotAuthoritative = 5,
        Refused = 6,
        Busy = 7, // the same operation is already in flight: never a second request (it could be delivered twice)
        NotEnoughEnergy = 8, // server Play Energy below the entry cost
    }

    /// <summary>Client side of the server-authoritative Gems wallet (Galactic Mail 4.0). One per services bundle, built by the
    /// composition root (no singleton). Holds the last server snapshot, caches it per environment + account (so a restart
    /// offline still shows - and still protects - the server balance), and is the ONLY way to spend Gems on a migrated
    /// account (server-priced operations). It never adds Gems: server systems do (mail claim) and the client only adopts
    /// the newer server balance. Answers that arrive after an account switch are dropped.</summary>
    public sealed partial class ServerWalletService : IGemAuthority, IDisposable
    {
        /// <summary>Environments with a deployed galactic_wallet. Production needs owner approval + a release.</summary>
        public static readonly string[] EnabledEnvironments = { "development" };

        private const string CachePrefix = "AlienDefense.Wallet.";
        private AlienDefense.Online.Authentication.IPlayerAuthenticationService _auth;
        private readonly IServerWalletBackend _backend;
        private readonly PlayerProfileService _profile;
        private readonly Func<string> _environment;
        private readonly Dictionary<string, string> _pendingTx = new Dictionary<string, string>(); // op -> txId awaiting a definitive answer
        private readonly HashSet<string> _inFlight = new HashSet<string>();
        private readonly HashSet<string> _warned = new HashSet<string>();
        private int _generation;
        private bool _authoritative;
        private int _gems;
        private int _rev;

        public ServerWalletService(IServerWalletBackend backend, PlayerProfileService profile, Func<string> environment)
        {
            _backend = backend ?? throw new ArgumentNullException(nameof(backend));
            _profile = profile ?? throw new ArgumentNullException(nameof(profile));
            _environment = environment ?? (() => null);
            _profile.ProfileReplaced += HandleProfileReplaced;
            LoadCache();
        }

        public event Action Changed;

        public bool IsAuthoritative => _authoritative;
        public int Gems => _gems;
        public int Revision => _rev;
        public WalletSyncStatus Status { get; private set; } = WalletSyncStatus.NotAuthoritative;
        public DateTime SyncedAtUtc { get; private set; }
        public int RefusedLocalGrants { get; private set; }
        public int RefusedLocalSpends { get; private set; }
        public IReadOnlyList<WalletTxDto> Recent { get; private set; } = Array.Empty<WalletTxDto>();

        public void ReportRefusedLocalChange(string kind, int amount)
        {
            if (kind == "spend") RefusedLocalSpends++;
            else RefusedLocalGrants++; // "grant", "daily_login", ... = a refused local grant
            if (_warned.Add(kind))
            {
                Debug.LogWarning("[ServerWallet] A local Gems " + kind + " (" + amount + ") was refused: this account's Gems are server-owned. " +
                                 "Only server-approved operations change them.");
            }
        }

        /// <summary>Reads the server wallet. Not migrated -> local economy; failure -> Offline with the cached balance.</summary>
        public async Task RefreshAsync()
        {
            int generation = _generation;
            string owner = _profile.OwnerPlayerId;
            if (_authoritative) SetStatus(WalletSyncStatus.Loading);
            WalletDataDto data;
            try
            {
                data = await _backend.GetAsync();
            }
            catch (WalletBackendException)
            {
                if (generation == _generation && _authoritative) SetStatus(WalletSyncStatus.Offline);
                return;
            }

            if (generation != _generation || owner != _profile.OwnerPlayerId || data == null) return; // another account answered late
            Recent = data.recent ?? new List<WalletTxDto>();
            if (!data.authoritative)
            {
                _authoritative = false;
                SaveCache();
                SetStatus(WalletSyncStatus.NotAuthoritative);
                return;
            }

            _authoritative = true;
            Adopt(data.gems, data.rev, true);
            AdoptEnergy(data.energy);
            SyncedAtUtc = DateTime.UtcNow;
            SetStatus(WalletSyncStatus.Ready);
        }

        /// <summary>Adopts a balance the server reported elsewhere (mail claim answer). Older revisions are ignored.</summary>
        public void ApplyServerBalance(int gems, int rev)
        {
            if (!_authoritative) _authoritative = true;
            Adopt(gems, rev, false);
            SyncedAtUtc = DateTime.UtcNow;
            SetStatus(WalletSyncStatus.Ready);
        }

        /// <summary>Server-priced spend. The transaction id of an op is kept until a definitive answer, so a lost answer is
        /// retried with the SAME id (charged once).</summary>
        public async Task<WalletSpendResult> SpendAsync(string op)
        {
            if (!_authoritative) return WalletSpendResult.NotAuthoritative;
            if (!_inFlight.Add(op)) return WalletSpendResult.Busy;
            try
            {
                return await SpendOnceAsync(op);
            }
            finally
            {
                _inFlight.Remove(op);
            }
        }

        private async Task<WalletSpendResult> SpendOnceAsync(string op)
        {
            int generation = _generation;
            if (!_pendingTx.TryGetValue(op, out string txId))
            {
                txId = "spd:" + Guid.NewGuid().ToString("N");
                _pendingTx[op] = txId;
            }

            SavePending(); // durable BEFORE the request: a restart after a lost answer can still find out whether it was charged

            WalletSpendDataDto data;
            try
            {
                data = await _backend.SpendAsync(op, txId);
            }
            catch (WalletBackendException e)
            {
                if (e.Transient) return WalletSpendResult.Offline; // keep the id: the retry cannot double-charge
                _pendingTx.Remove(op);
                SavePending();
                return e.Reason == "not_enough_gems" ? WalletSpendResult.NotEnoughGems
                    : e.Reason == "daily_limit" ? WalletSpendResult.DailyLimit
                    : e.Reason == "wallet_not_authoritative" ? WalletSpendResult.NotAuthoritative : WalletSpendResult.Refused;
            }

            _pendingTx.Remove(op);
            SavePending();
            if (generation != _generation || data == null) return WalletSpendResult.Refused; // the account changed meanwhile
            Adopt(data.gems, data.rev, true);
            AdoptEnergy(data.energy); // refill: the server added the energy in the same write
            SyncedAtUtc = DateTime.UtcNow;
            SetStatus(WalletSyncStatus.Ready);
            return data.result == "already_applied" ? WalletSpendResult.AlreadyApplied : WalletSpendResult.Applied;
        }

        /// <summary>Server Daily Login (Mail 5.0): the server decides the day, the streak and the reward; the day-7 Gems are
        /// already in the wallet when this returns. Returns null when offline / refused / the account changed; the caller then
        /// keeps the claim button (a retry the same day returns the same grant, never a second one).</summary>
        public async Task<DailyLoginGrantDto> ClaimDailyLoginAsync()
        {
            if (!_authoritative) return null;
            int generation = _generation;
            string owner = _profile.OwnerPlayerId;
            DailyLoginDataDto data;
            try
            {
                data = await _backend.DailyLoginAsync();
            }
            catch (WalletBackendException e)
            {
                Debug.LogWarning("[ServerWallet] daily login not claimed: " + e.Reason);
                return null;
            }

            if (generation != _generation || owner != _profile.OwnerPlayerId || data == null || data.grant == null || string.IsNullOrEmpty(data.grant.tx)) return null;
            Adopt(data.gems, data.rev, false);
            SyncedAtUtc = DateTime.UtcNow;
            SetStatus(WalletSyncStatus.Ready);
            return data.grant;
        }

        /// <summary>True when an earlier spend of <paramref name="op"/> never got a definitive answer (lost answer, app closed).</summary>
        public bool HasPendingSpend(string op) => _pendingTx.ContainsKey(op);

        /// <summary>Restart / reopen recovery of a spend whose answer was lost, WITHOUT sending it again: reads the server ledger.
        /// The transaction is in the ledger -> AlreadyApplied (charged once: the caller delivers now); it is not -> Refused
        /// (never charged: nothing to deliver, the pending id is dropped). Offline -> kept for later.</summary>
        public async Task<WalletSpendResult> ResolvePendingSpendAsync(string op)
        {
            if (!_authoritative || !_pendingTx.TryGetValue(op, out string txId)) return WalletSpendResult.Refused;
            if (!_inFlight.Add(op)) return WalletSpendResult.Busy;
            try
            {
                int generation = _generation;
                WalletDataDto data;
                try
                {
                    data = await _backend.GetAsync();
                }
                catch (WalletBackendException)
                {
                    return WalletSpendResult.Offline;
                }

                if (generation != _generation || data == null) return WalletSpendResult.Refused;
                AdoptEnergy(data.energy);
                bool charged = false;
                if (data.recent != null) foreach (WalletTxDto t in data.recent) if (t != null && t.id == txId) charged = true;
                _pendingTx.Remove(op);
                SavePending();
                Adopt(data.gems, data.rev, true);
                SyncedAtUtc = DateTime.UtcNow;
                SetStatus(WalletSyncStatus.Ready);
                return charged ? WalletSpendResult.AlreadyApplied : WalletSpendResult.Refused;
            }
            finally
            {
                _inFlight.Remove(op);
            }
        }

        private void SavePending()
        {
            string key = CacheKey();
            if (key == null) return;
            var sb = new System.Text.StringBuilder();
            foreach (KeyValuePair<string, string> p in _pendingTx) sb.Append(p.Key).Append('=').Append(p.Value).Append(';');
            if (sb.Length == 0) PlayerPrefs.DeleteKey(key + ".pending");
            else PlayerPrefs.SetString(key + ".pending", sb.ToString());
            PlayerPrefs.Save();
        }

        private void LoadPending()
        {
            _pendingTx.Clear();
            string key = CacheKey();
            if (key == null) return;
            foreach (string pair in PlayerPrefs.GetString(key + ".pending", string.Empty).Split(';'))
            {
                int i = pair.IndexOf('=');
                if (i > 0 && pair.Substring(i + 1).StartsWith("spd:", StringComparison.Ordinal)) _pendingTx[pair.Substring(0, i)] = pair.Substring(i + 1);
            }
        }

        private void Adopt(int gems, int rev, bool force)
        {
            if (!force && rev < _rev) return;
            _gems = Math.Max(0, gems);
            _rev = rev;
            SaveCache();
        }

        private void SetStatus(WalletSyncStatus status)
        {
            Status = status;
            Changed?.Invoke();
        }

        private string CacheKey()
        {
            string env = _environment();
            string owner = _profile.OwnerPlayerId;
            return string.IsNullOrEmpty(env) || string.IsNullOrEmpty(owner) ? null : CachePrefix + env + "." + owner;
        }

        /// <summary>The authoritative flag survives restarts: a migrated account stays protected while offline.</summary>
        private void LoadCache()
        {
            _authoritative = false;
            _gems = 0;
            _rev = 0;
            string key = CacheKey();
            if (key == null) return;
            string[] parts = PlayerPrefs.GetString(key, string.Empty).Split('|');
            LoadEnergyCache(parts); // Mail 7.0: server energy is known from the first frame (also offline)
            if (parts.Length >= 3 && parts[0] == "1" && int.TryParse(parts[1], out int gems) && int.TryParse(parts[2], out int rev))
            {
                _authoritative = true;
                _gems = gems;
                _rev = rev;
                Status = WalletSyncStatus.Offline; // cached until the first refresh answers
            }

            LoadPending();
        }

        private void SaveCache()
        {
            string key = CacheKey();
            if (key == null) return;
            if (_authoritative) PlayerPrefs.SetString(key, "1|" + _gems + "|" + _rev + EnergyCacheSuffix());
            else PlayerPrefs.DeleteKey(key);
        }

        private void HandleProfileReplaced()
        {
            _generation++;
            _pendingTx.Clear();
            Recent = Array.Empty<WalletTxDto>();
            LoadCache();
            Status = _authoritative ? WalletSyncStatus.Offline : WalletSyncStatus.NotAuthoritative;
            Changed?.Invoke();
        }

        /// <summary>Refreshes now (if signed in) and whenever the signed-in Player ID changes.</summary>
        public void BindSignIn(AlienDefense.Online.Authentication.IPlayerAuthenticationService auth)
        {
            if (auth == null) return;
            _auth = auth;
            _auth.PlayerIdChanged += HandlePlayerIdChanged;
            if (_auth.IsAuthorized) _ = RefreshAsync();
        }

        private void HandlePlayerIdChanged(string playerId)
        {
            LoadCache();
            Changed?.Invoke();
            if (!string.IsNullOrEmpty(playerId)) _ = RefreshAsync();
        }

        public void Dispose()
        {
            _profile.ProfileReplaced -= HandleProfileReplaced;
            if (_auth != null) _auth.PlayerIdChanged -= HandlePlayerIdChanged;
        }
    }
}
