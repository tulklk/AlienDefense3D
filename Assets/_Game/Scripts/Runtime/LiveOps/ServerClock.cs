using System;
using AlienDefense.Missions;

namespace AlienDefense.LiveOps
{
    /// <summary>Trusted-ish clock: the offset between the device clock and the last server time seen in a galactic_events
    /// answer. Used for countdowns and for the mission period clock, so moving the device clock does not change which day it
    /// is once the server has been reached. Eligibility and rewards are still decided by the server only - this clock is
    /// presentation and local bookkeeping. App-lifetime, owned by the LiveOps hub (no static state).</summary>
    public sealed class ServerClock : IMissionClock
    {
        private readonly Func<DateTime> _device;
        private long _offsetTicks;

        public ServerClock(Func<DateTime> deviceUtcNow = null)
        {
            _device = deviceUtcNow ?? (() => DateTime.UtcNow);
        }

        public bool IsSynced { get; private set; }

        /// <summary>Last offset (server - device); large values mean the device clock is wrong.</summary>
        public TimeSpan Offset => TimeSpan.FromTicks(_offsetTicks);

        public DateTime UtcNow => _device().AddTicks(_offsetTicks);

        public long UtcNowMs => (UtcNow.Ticks - DateTime.UnixEpoch.Ticks) / TimeSpan.TicksPerMillisecond;

        /// <summary>Records a server time (ms since epoch). Ignored when it is not plausible (before 2026 or far future).</summary>
        public void Observe(long serverNowMs)
        {
            if (serverNowMs < 1767225600000L || serverNowMs > 4102444800000L) return; // 2026-01-01 .. 2100-01-01
            DateTime server = DateTime.UnixEpoch.AddTicks(serverNowMs * TimeSpan.TicksPerMillisecond);
            _offsetTicks = (server - _device()).Ticks;
            IsSynced = true;
        }

        public static DateTime FromMs(long ms) => ms <= 0 ? DateTime.MinValue : DateTime.UnixEpoch.AddTicks(ms * TimeSpan.TicksPerMillisecond);

        public TimeSpan Until(long ms) => ms <= 0 ? TimeSpan.Zero : FromMs(ms) - UtcNow;
    }
}
