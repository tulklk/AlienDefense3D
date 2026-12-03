using System;
using System.Threading.Tasks;
using UnityEngine;

namespace AlienDefense.Economy
{
    /// <summary>Mail 7.0 server Play Energy (same wallet record as the Gems, same transaction rules): snapshot + server-time offset,
    /// entry debits with a durable pending id (a lost answer is retried with the SAME id - charged once), and the IEnergyAuthority
    /// PlayEnergyService reads. Device-energy accounts are untouched (no energy in the snapshot).</summary>
    public sealed partial class ServerWalletService : IEnergyAuthority
    {
        private bool _energyAuthoritative;
        private int _energyAmount, _energyMax = 60;
        private long _energySinceMs, _energyRegenMs = 8 * 60000, _serverOffsetMs;
        private int _refusedEnergy;

        public bool IsEnergyAuthoritative => _authoritative && _energyAuthoritative;

        /// <summary>Local energy changes refused on this account (QA evidence).</summary>
        public int RefusedLocalEnergyChanges => _refusedEnergy;

        private void AdoptEnergy(WalletEnergyDto e)
        {
            if (e == null || !e.authoritative || e.max <= 0 || e.regenMs <= 0)
            {
                if (e != null && !e.authoritative) _energyAuthoritative = false;
                return;
            }

            _energyAuthoritative = true;
            _energyAmount = e.amount;
            _energySinceMs = e.sinceMs;
            _energyMax = e.max;
            _energyRegenMs = e.regenMs;
            if (e.serverNow > 0) _serverOffsetMs = e.serverNow - NowMs(DateTime.UtcNow); // display only: the server decides every spend
            SaveCache();
            Changed?.Invoke();
        }

        private static long NowMs(DateTime utc) => (long)(utc - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds;

        /// <summary>= galactic_wallet settleEnergy, on the estimated server time.</summary>
        private void SettleEnergy(DateTime nowUtc, out int amount, out long since)
        {
            long now = NowMs(nowUtc) + _serverOffsetMs;
            amount = Math.Min(_energyMax, Math.Max(0, _energyAmount));
            since = _energySinceMs;
            long elapsed = now - since;
            if (elapsed < 0 || amount >= _energyMax) { since = now; return; }
            long gained = elapsed / _energyRegenMs;
            if (gained <= 0) return;
            if (amount + gained >= _energyMax) { amount = _energyMax; since = now; return; }
            amount += (int)gained;
            since += gained * _energyRegenMs;
        }

        public int GetEnergy(DateTime nowUtc)
        {
            SettleEnergy(nowUtc, out int amount, out _);
            return amount;
        }

        public TimeSpan GetEnergyTimeToNext(DateTime nowUtc)
        {
            SettleEnergy(nowUtc, out int amount, out long since);
            if (amount >= _energyMax) return TimeSpan.Zero;
            long remaining = _energyRegenMs - (NowMs(nowUtc) + _serverOffsetMs - since);
            return TimeSpan.FromMilliseconds(Math.Max(0L, Math.Min(_energyRegenMs, remaining)));
        }

        /// <summary>"|E|amount|sinceMs|max|regenMs|offsetMs" appended to the wallet cache while energy is server-owned.</summary>
        private string EnergyCacheSuffix() => _energyAuthoritative
            ? "|E|" + _energyAmount + "|" + _energySinceMs + "|" + _energyMax + "|" + _energyRegenMs + "|" + _serverOffsetMs
            : string.Empty;

        private void LoadEnergyCache(string[] parts)
        {
            _energyAuthoritative = false;
            if (parts.Length < 9 || parts[3] != "E") return;
            if (int.TryParse(parts[4], out int amount) && long.TryParse(parts[5], out long since) && int.TryParse(parts[6], out int max) &&
                long.TryParse(parts[7], out long regen) && long.TryParse(parts[8], out long offset) && max > 0 && regen > 0)
            {
                _energyAuthoritative = true;
                _energyAmount = amount;
                _energySinceMs = since;
                _energyMax = max;
                _energyRegenMs = regen;
                _serverOffsetMs = offset;
            }
        }

        public void ReportRefusedLocalEnergyChange(string kind, int amount)
        {
            _refusedEnergy++;
            if (_warned.Add("energy-" + kind))
            {
                Debug.LogWarning("[ServerWallet] A local Play Energy " + kind + " (" + amount + ") was refused: this account's energy is server-owned.");
            }
        }

        /// <summary>Server entry debit. <paramref name="txId"/> null = a durable pending id per operation (retried after a lost answer
        /// or a restart); an event passes its own stable id ("ent:" + session id). Applied / AlreadyApplied = the entry is paid.</summary>
        public async Task<WalletSpendResult> SpendEnergyAsync(string op, string txId = null)
        {
            if (!IsEnergyAuthoritative) return WalletSpendResult.NotAuthoritative;
            string key = "energy:" + op;
            if (!_inFlight.Add(key)) return WalletSpendResult.Busy;
            try
            {
                int generation = _generation;
                if (txId == null && !_pendingTx.TryGetValue(key, out txId))
                {
                    txId = "ent:" + Guid.NewGuid().ToString("N");
                }

                _pendingTx[key] = txId;
                SavePending();
                EnergySpendDataDto data;
                try
                {
                    data = await _backend.EnergySpendAsync(op, txId);
                }
                catch (WalletBackendException e)
                {
                    if (e.Transient) return WalletSpendResult.Offline; // same id next time: never a second charge
                    _pendingTx.Remove(key);
                    SavePending();
                    return e.Reason == "not_enough_energy" ? WalletSpendResult.NotEnoughEnergy
                        : e.Reason == "energy_not_authoritative" ? WalletSpendResult.NotAuthoritative : WalletSpendResult.Refused;
                }

                _pendingTx.Remove(key);
                SavePending();
                if (generation != _generation || data == null) return WalletSpendResult.Refused;
                AdoptEnergy(data.energy);
                return data.result == "already_applied" ? WalletSpendResult.AlreadyApplied : WalletSpendResult.Applied;
            }
            finally
            {
                _inFlight.Remove(key);
            }
        }
    }
}
