using System;
using AlienDefense.Economy;
using AlienDefense.Save;

namespace AlienDefense.Online.Social
{
    /// <summary>Gift energy goes into the device save's play energy - only when the loaded save belongs to the player the
    /// claim was made for, and only once per transaction id (the save's reward ledger, written in the same save batch as the
    /// energy, like season rewards).</summary>
    public sealed class ProfileGiftEnergySink : IGiftEnergySink
    {
        private readonly PlayerProfileService _profile;
        private readonly PlayEnergyService _energy;
        private readonly Func<bool> _accountChanging;
        private readonly Func<DateTime> _utcNow;

        public ProfileGiftEnergySink(PlayerProfileService profile, PlayEnergyService energy, Func<bool> accountChanging = null, Func<DateTime> utcNow = null)
        {
            _profile = profile ?? throw new ArgumentNullException(nameof(profile));
            _energy = energy ?? throw new ArgumentNullException(nameof(energy));
            _accountChanging = accountChanging ?? (() => false);
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
        }

        public int FreeCapacity(string playerId) => !Owns(playerId) ? -1 : _energy.IsServerAuthoritative ? GiftService.ServerManagedEnergy : _energy.GetGiftCapacity(_utcNow());

        public GiftEnergyApply ApplyOnce(string playerId, string transactionId, int amount)
        {
            if (!Owns(playerId) || string.IsNullOrEmpty(transactionId) || amount <= 0) return GiftEnergyApply.NotOwner;
            if (_energy.IsServerAuthoritative) return GiftEnergyApply.NotOwner; // server energy: the gift stays pending on the server (never lost)
            _profile.BeginBatch();
            try
            {
                if (!_profile.TryRegisterRewardTransaction(transactionId)) return GiftEnergyApply.AlreadyApplied;
                _energy.AddGiftEnergy(amount, _utcNow());
                return GiftEnergyApply.Applied;
            }
            finally
            {
                _profile.EndBatch(); // one save: ledger entry + energy together
            }
        }

        private bool Owns(string playerId) =>
            !string.IsNullOrEmpty(playerId) && _profile.OwnerPlayerId == playerId && !_profile.SavesSuspended && !_accountChanging();
    }
}
