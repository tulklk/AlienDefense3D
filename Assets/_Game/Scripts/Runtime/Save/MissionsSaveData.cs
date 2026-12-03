using System;
using System.Collections.Generic;

namespace AlienDefense.Save
{
    /// <summary>Which counter table a mission objective is read from. Daily and Weekly tables are emptied when their
    /// period changes; Lifetime is never reset (achievements, campaign missions).</summary>
    public enum MissionCounterScope
    {
        Daily = 0,
        Weekly = 1,
        Lifetime = 2,

        /// <summary>Phase 4: counters of the current event period (server week key). Emptied when the period changes.</summary>
        Event = 3
    }

    /// <summary>Galactic Missions state (save version 10). Missions themselves are configuration (MissionCatalog);
    /// the save only keeps counters per scope, which reward keys were claimed, when missions were first completed and
    /// which battle runs were already counted. Progress is therefore never duplicated by reloading the catalog.</summary>
    [Serializable]
    public sealed class MissionsSaveData
    {
        /// <summary>Daily period id (UTC days since 1970 shifted by the reset hour). 0 = never started.</summary>
        public int DailyPeriod;

        /// <summary>Weekly period id. 0 = never started.</summary>
        public int WeeklyPeriod;

        /// <summary>Latest UTC time the mission clock has seen. Periods never move backwards past it, so turning the
        /// device clock back cannot re-open (and re-pay) a finished day.</summary>
        public long LastSeenUtcTicks;

        public List<MissionCounterSaveData> DailyCounters = new List<MissionCounterSaveData>();
        public List<MissionCounterSaveData> WeeklyCounters = new List<MissionCounterSaveData>();
        public List<MissionCounterSaveData> LifetimeCounters = new List<MissionCounterSaveData>();

        /// <summary>Claimed reward keys ("d:zombie_hunter@20410", "ach:first_victory", "ms:d1@20410"...). A key in here
        /// is never paid again.</summary>
        public List<string> Claimed = new List<string>();

        /// <summary>When a mission key was first seen complete (achievement unlock date, popup "new" detection).</summary>
        public List<MissionCompletionSaveData> Completions = new List<MissionCompletionSaveData>();

        /// <summary>Battle run ids already counted (capped, oldest dropped).</summary>
        public List<string> ProcessedRuns = new List<string>();

        /// <summary>True once lifetime counters were back-filled from the career statistics that existed before
        /// missions shipped (zombies / bosses killed).</summary>
        public bool LifetimeSeeded;

        /// <summary>Save version 11: when the unified missions took over the old single daily quest. A legacy quest
        /// completed on or before that UTC day and not claimed yet stays claimable (once) from the Daily tab; later days
        /// are covered by the Alien Defender mission. 0 = no legacy quest to honour (a new profile).</summary>
        public long LegacyQuestCutoffUtcTicks;

        /// <summary>Phase 4 (no save version bump: absent in older saves = no event period yet). The event period these
        /// counters belong to (galactic_events weekKey, e.g. "2026-W48"); empty = event missions hidden.</summary>
        public string EventPeriod = string.Empty;

        public List<MissionCounterSaveData> EventCounters = new List<MissionCounterSaveData>();
    }

    [Serializable]
    public sealed class MissionCounterSaveData
    {
        public string Key;
        public long Value;
    }

    [Serializable]
    public sealed class MissionCompletionSaveData
    {
        public string Key;
        public long UtcTicks;

        /// <summary>The player has been told about this completion (Mission Complete toast / victory strip).</summary>
        public bool Announced;
    }
}
