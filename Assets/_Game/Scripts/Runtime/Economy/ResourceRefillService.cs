using System;
using AlienDefense.Save;

namespace AlienDefense.Economy
{
    /// <summary>Rules behind the Resource Refill / Energy Refill popups. Reads the real PlayEnergyService and
    /// PlayerProfileService (no second wallet, no copy of the energy state) and only spends when a
    /// ResourceRefillConfig gate is approved. Approved today: energy for Gems (+30 for 50 Gems, 3 per local day);
    /// Gems -> Coins is still gated off.</summary>
    public sealed class ResourceRefillService
    {
        public readonly struct EnergyStatus
        {
            public readonly int Current;
            public readonly int Max;
            public readonly int SecondsToNext;
            public readonly int SecondsToFull;
            public readonly int RegenSeconds;

            public EnergyStatus(int current, int max, int secondsToNext, int secondsToFull, int regenSeconds)
            {
                Current = current;
                Max = max;
                SecondsToNext = secondsToNext;
                SecondsToFull = secondsToFull;
                RegenSeconds = regenSeconds;
            }

            public bool IsFull => Current >= Max;
        }

        private readonly PlayerProfileService _profile;
        private readonly PlayEnergyService _energy;
        private readonly ResourceRefillConfig _config;

        public ResourceRefillService(PlayerProfileService profile, PlayEnergyService energy, ResourceRefillConfig config)
        {
            _profile = profile;
            _energy = energy;
            _config = config;
        }

        public bool HasEnergy => _energy != null;
        public int Coins => _profile?.MetaCurrency ?? 0;
        public int Gems => _profile?.Gems ?? 0;

        public EnergyStatus GetEnergy(DateTime nowUtc)
        {
            if (_energy == null)
            {
                return new EnergyStatus(0, 0, 0, 0, 0);
            }

            int current = _energy.GetCurrent(nowUtc);
            int max = _energy.Max;
            int regen = (int)Math.Round(_energy.RegenInterval.TotalSeconds);
            if (current >= max)
            {
                return new EnergyStatus(current, max, 0, 0, regen);
            }

            int next = (int)Math.Ceiling(_energy.GetTimeToNext(nowUtc).TotalSeconds);
            int full = next + (max - current - 1) * regen;
            return new EnergyStatus(current, max, next, full, regen);
        }

        // ------------------------------------------------------------------ gems -> energy (gated)

        public bool GemEnergyRefillApproved => _config != null && _config.GemEnergyRefillApproved;

        /// <summary>Why the Gem energy refill can or cannot be bought right now (the popup explains it).</summary>
        public enum GemRefillState
        {
            Available,
            NotApproved,
            Full,
            NotEnoughRoom,
            NotEnoughGems,
            DailyLimitReached,
        }

        public int GemRefillCost => _config != null ? _config.GemEnergyRefillCost : 0;

        /// <summary>Energy one refill adds: the approved amount, or "fill to max" (the room left) when it is 0.</summary>
        public int GemRefillAmount(DateTime nowUtc)
        {
            if (_config == null || _energy == null) return 0;
            int room = _energy.Max - _energy.GetCurrent(nowUtc);
            return _config.GemEnergyRefillAmount > 0 ? _config.GemEnergyRefillAmount : Math.Max(0, room);
        }

        public int GemRefillDailyLimit => _config != null ? _config.GemEnergyRefillDailyLimit : 0;

        /// <summary>The local calendar day the daily limit counts on (resets at the device's midnight).</summary>
        public static int DayKey(DateTime nowUtc)
        {
            DateTime local = nowUtc.Kind == DateTimeKind.Local ? nowUtc : nowUtc.ToLocalTime();
            return local.Year * 10000 + local.Month * 100 + local.Day;
        }

        /// <summary>Refills left today (int.MaxValue when there is no daily limit).</summary>
        public int GemRefillsLeftToday(DateTime nowUtc)
        {
            int limit = GemRefillDailyLimit;
            if (limit <= 0) return int.MaxValue;
            int used = _profile != null ? _profile.GetGemEnergyRefillsUsed(DayKey(nowUtc)) : 0;
            return Math.Max(0, limit - used);
        }

        public GemRefillState GetGemRefillState(DateTime nowUtc)
        {
            if (!GemEnergyRefillApproved || _energy == null || _profile == null) return GemRefillState.NotApproved;
            int current = _energy.GetCurrent(nowUtc);
            if (current >= _energy.Max) return GemRefillState.Full;
            // A fixed-size refill is only sold when all of it fits: never charge the full price for a partial refill.
            if (_config.GemEnergyRefillAmount > 0 && _energy.Max - current < _config.GemEnergyRefillAmount) return GemRefillState.NotEnoughRoom;
            if (GemRefillsLeftToday(nowUtc) <= 0) return GemRefillState.DailyLimitReached;
            if (_profile.Gems < _config.GemEnergyRefillCost) return GemRefillState.NotEnoughGems;
            return GemRefillState.Available;
        }

        public bool CanRefillEnergyWithGems(DateTime nowUtc) => GetGemRefillState(nowUtc) == GemRefillState.Available;

        /// <summary>Spends the approved Gem price and adds the approved energy (or fills to max). Refused - nothing
        /// spent - while the gate is off, the bar is full or the Gems are short.</summary>
        public bool TryRefillEnergyWithGems(DateTime nowUtc)
        {
            if (!CanRefillEnergyWithGems(nowUtc)) return false;
            int room = _energy.Max - _energy.GetCurrent(nowUtc);
            int amount = _config.GemEnergyRefillAmount > 0 ? Math.Min(room, _config.GemEnergyRefillAmount) : room;
            if (amount <= 0 || !_profile.TrySpendGems(_config.GemEnergyRefillCost)) return false;
            _energy.AddGiftEnergy(amount, nowUtc);
            _profile.RecordGemEnergyRefill(DayKey(nowUtc));
            return true;
        }

        // ------------------------------------------------------------------ server wallet (Mail 4.0)

        private ServerWalletService _wallet;

        /// <summary>Accounts whose Gems are server-owned pay the refill on the server (price + daily limit decided there).</summary>
        public void UseServerWallet(ServerWalletService wallet) => _wallet = wallet;

        /// <summary>Restart recovery: an energy refill whose answer was lost before the app closed is checked against the server
        /// ledger (never re-sent). Charged -> the energy is delivered now, once; not charged -> nothing happens.</summary>
        public async System.Threading.Tasks.Task<WalletSpendResult> RecoverPendingRefillAsync()
        {
            if (!UsesServerWallet || !_wallet.HasPendingSpend("energy_refill")) return WalletSpendResult.Refused;
            WalletSpendResult r = await _wallet.ResolvePendingSpendAsync("energy_refill");
            if (r == WalletSpendResult.AlreadyApplied) DeliverRefill();
            return r;
        }

        private void DeliverRefill()
        {
            DateTime now = DateTime.UtcNow;
            if (_energy.IsServerAuthoritative)
            {
                _profile.RecordGemEnergyRefill(DayKey(now)); // the server added the energy in the same write as the charge
                return;
            }

            int room = _energy.Max - _energy.GetCurrent(now);
            int amount = _config.GemEnergyRefillAmount > 0 ? Math.Min(room, _config.GemEnergyRefillAmount) : room;
            if (amount > 0) _energy.AddGiftEnergy(amount, now);
            _profile.RecordGemEnergyRefill(DayKey(now));
        }

        public bool UsesServerWallet => _wallet != null && _wallet.IsAuthoritative;

        /// <summary>Server-charged refill: the energy is added only after the server confirmed the charge (or reported that
        /// this same transaction was already charged after a lost answer). Offline = nothing added, retried with the same id.</summary>
        public async System.Threading.Tasks.Task<WalletSpendResult> TryRefillEnergyWithGemsServerAsync(DateTime nowUtc)
        {
            if (!UsesServerWallet) return WalletSpendResult.NotAuthoritative;
            if (!CanRefillEnergyWithGems(nowUtc)) return WalletSpendResult.Refused;
            WalletSpendResult r = await _wallet.SpendAsync("energy_refill");
            if (r == WalletSpendResult.Applied || r == WalletSpendResult.AlreadyApplied) DeliverRefill(); // Busy: the in-flight call delivers

            return r;
        }

        // ------------------------------------------------------------------ gems -> coins (gated)

        public bool GemToCoinApproved => _config != null && _config.GemToCoinApproved;

        public bool CanExchangeGemsForCoins() => GemToCoinApproved && _profile != null && _profile.Gems >= _config.GemToCoinGems;

        public bool TryExchangeGemsForCoins()
        {
            if (!CanExchangeGemsForCoins() || !_profile.TrySpendGems(_config.GemToCoinGems)) return false;
            _profile.AddMetaCurrency(_config.GemToCoinCoins);
            return true;
        }

        /// <summary>The disabled "free refill via ads" concept row: Editor / development builds only, never release.</summary>
        public bool ShowDevAdConcept(bool isDevelopmentBuild) => isDevelopmentBuild && _config != null && _config.ShowDevAdConcept;
    }
}
