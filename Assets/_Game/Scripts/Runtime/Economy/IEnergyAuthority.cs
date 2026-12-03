using System;

namespace AlienDefense.Economy
{
    /// <summary>Mail 7.0: when an account's Play Energy is server-authoritative (galactic_wallet "energy"), PlayEnergyService reads the
    /// server snapshot through this and refuses every local change (a restored save, an edited file or a changed phone clock can then
    /// no longer create energy). Implemented by ServerWalletService; installed by ApplicationServices.</summary>
    public interface IEnergyAuthority
    {
        bool IsEnergyAuthoritative { get; }

        /// <summary>Settled amount right now (server rules; the device clock only moves the countdown display).</summary>
        int GetEnergy(DateTime nowUtc);

        TimeSpan GetEnergyTimeToNext(DateTime nowUtc);

        void ReportRefusedLocalEnergyChange(string kind, int amount);
    }
}
