using System;
using System.Collections.Generic;

namespace AlienDefense.Save
{
    /// <summary>Galactic Missions record (save version 10). MissionService owns the rules (periods, objectives,
    /// rewards) and calls in here; this partial only stores counters, claim keys, completion dates and processed run
    /// ids, and saves (inside the caller's batch when one is open).</summary>
    public sealed partial class PlayerProfileService
    {
        private const int MaxProcessedMissionRuns = 64;

        private MissionsSaveData Missions
        {
            get
            {
                if (_data.Missions == null)
                {
                    _data.Missions = new MissionsSaveData();
                }

                // Loaded saves were repaired by SaveValidator; this only guards a record built in code.
                MissionsSaveData m = _data.Missions;
                m.DailyCounters ??= new List<MissionCounterSaveData>();
                m.WeeklyCounters ??= new List<MissionCounterSaveData>();
                m.LifetimeCounters ??= new List<MissionCounterSaveData>();
                m.Claimed ??= new List<string>();
                m.Completions ??= new List<MissionCompletionSaveData>();
                m.ProcessedRuns ??= new List<string>();
                return m;
            }
        }

        public int MissionDailyPeriod => Missions.DailyPeriod;
        public int MissionWeeklyPeriod => Missions.WeeklyPeriod;
        public long MissionLastSeenUtcTicks => Missions.LastSeenUtcTicks;
        public bool MissionLifetimeSeeded => Missions.LifetimeSeeded;

        /// <summary>See MissionsSaveData.LegacyQuestCutoffUtcTicks (0 = no legacy quest to honour).</summary>
        public long LegacyQuestCutoffUtcTicks => Missions.LegacyQuestCutoffUtcTicks;

        /// <summary>UTC ticks the legacy daily quest's current day started (0 = never used).</summary>
        public long LegacyQuestDayUtcTicks => _data.DailyQuest != null ? _data.DailyQuest.DayResetUtcTicks : 0L;

        /// <summary>Moves the daily period forward: empties the daily counters and forgets the old day's claim keys
        /// and completion dates (their rewards were paid or have expired). Never moves backwards.</summary>
        public bool TryAdvanceMissionDailyPeriod(int period, string claimKeyPrefix)
        {
            MissionsSaveData m = Missions;
            if (period <= m.DailyPeriod)
            {
                return false;
            }

            m.DailyPeriod = period;
            m.DailyCounters.Clear();
            PruneScopedKeys(m, claimKeyPrefix);
            RequestImmediateSave();
            return true;
        }

        /// <summary>Weekly twin of <see cref="TryAdvanceMissionDailyPeriod"/>.</summary>
        public bool TryAdvanceMissionWeeklyPeriod(int period, string claimKeyPrefix)
        {
            MissionsSaveData m = Missions;
            if (period <= m.WeeklyPeriod)
            {
                return false;
            }

            m.WeeklyPeriod = period;
            m.WeeklyCounters.Clear();
            PruneScopedKeys(m, claimKeyPrefix);
            RequestImmediateSave();
            return true;
        }

        public string MissionEventPeriod => Missions.EventPeriod ?? string.Empty;

        /// <summary>Phase 4: the server's event period changed (new week): event counters start over and the claim keys of the
        /// previous period are forgotten. Unlike days, an event period is a server key, so any change (not only forward) applies.</summary>
        public bool TryAdvanceMissionEventPeriod(string period, string claimKeyPrefix)
        {
            MissionsSaveData m = Missions;
            if (string.IsNullOrEmpty(period) || period == m.EventPeriod)
            {
                return false;
            }

            m.EventPeriod = period;
            (m.EventCounters ??= new List<MissionCounterSaveData>()).Clear();
            PruneScopedKeys(m, claimKeyPrefix);
            RequestImmediateSave();
            return true;
        }

        /// <summary>Remembers the latest clock reading (only ever increases). Debounced: called on every query.</summary>
        public void TouchMissionClock(long utcTicks)
        {
            MissionsSaveData m = Missions;
            if (utcTicks > m.LastSeenUtcTicks)
            {
                m.LastSeenUtcTicks = utcTicks;
                RequestDebouncedSave();
            }
        }

        public long GetMissionCounter(MissionCounterScope scope, string key)
        {
            MissionCounterSaveData entry = FindCounter(CountersOf(scope), key);
            return entry != null ? entry.Value : 0L;
        }

        /// <summary>Adds to a counter (creates it). Amount must be positive.</summary>
        public void AddMissionCounter(MissionCounterScope scope, string key, long amount)
        {
            if (string.IsNullOrWhiteSpace(key) || amount <= 0)
            {
                return;
            }

            List<MissionCounterSaveData> counters = CountersOf(scope);
            MissionCounterSaveData entry = FindCounter(counters, key);
            if (entry == null)
            {
                entry = new MissionCounterSaveData { Key = key };
                counters.Add(entry);
            }

            entry.Value = entry.Value > long.MaxValue - amount ? long.MaxValue : entry.Value + amount;
            RequestImmediateSave();
        }

        /// <summary>Raises a counter to at least <paramref name="value"/> (one-shot flags, back-fill). Never lowers it.</summary>
        public void RaiseMissionCounter(MissionCounterScope scope, string key, long value)
        {
            if (string.IsNullOrWhiteSpace(key) || value <= 0)
            {
                return;
            }

            List<MissionCounterSaveData> counters = CountersOf(scope);
            MissionCounterSaveData entry = FindCounter(counters, key);
            if (entry == null)
            {
                counters.Add(new MissionCounterSaveData { Key = key, Value = value });
                RequestImmediateSave();
            }
            else if (entry.Value < value)
            {
                entry.Value = value;
                RequestImmediateSave();
            }
        }

        public bool IsMissionKeyClaimed(string key)
        {
            return !string.IsNullOrEmpty(key) && Missions.Claimed.Contains(key);
        }

        /// <summary>Records a claimed reward key. False - pay nothing - when it was already claimed.</summary>
        public bool TryMarkMissionKeyClaimed(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                return false;
            }

            MissionsSaveData m = Missions;
            if (m.Claimed.Contains(key))
            {
                return false;
            }

            m.Claimed.Add(key);
            RequestImmediateSave();
            return true;
        }

        /// <summary>0 when the key was never seen complete.</summary>
        public long GetMissionCompletionTicks(string key)
        {
            MissionCompletionSaveData entry = FindCompletion(key);
            return entry != null ? entry.UtcTicks : 0L;
        }

        public bool IsMissionCompletionAnnounced(string key)
        {
            MissionCompletionSaveData entry = FindCompletion(key);
            return entry != null && entry.Announced;
        }

        /// <summary>Stamps the first time a mission key was seen complete. False when it already had a date.</summary>
        public bool TryRecordMissionCompletion(string key, long utcTicks)
        {
            if (string.IsNullOrWhiteSpace(key) || FindCompletion(key) != null)
            {
                return false;
            }

            Missions.Completions.Add(new MissionCompletionSaveData { Key = key, UtcTicks = utcTicks });
            RequestImmediateSave();
            return true;
        }

        public void MarkMissionCompletionAnnounced(string key)
        {
            MissionCompletionSaveData entry = FindCompletion(key);
            if (entry != null && !entry.Announced)
            {
                entry.Announced = true;
                RequestDebouncedSave();
            }
        }

        public bool HasProcessedMissionRun(string runId)
        {
            return !string.IsNullOrEmpty(runId) && Missions.ProcessedRuns.Contains(runId);
        }

        /// <summary>Records a battle run as counted. False when it already was (a repeated victory callback).</summary>
        public bool TryRegisterMissionRun(string runId)
        {
            if (string.IsNullOrWhiteSpace(runId))
            {
                return false;
            }

            MissionsSaveData m = Missions;
            if (m.ProcessedRuns.Contains(runId))
            {
                return false;
            }

            m.ProcessedRuns.Add(runId);
            if (m.ProcessedRuns.Count > MaxProcessedMissionRuns)
            {
                m.ProcessedRuns.RemoveRange(0, m.ProcessedRuns.Count - MaxProcessedMissionRuns);
            }

            RequestImmediateSave();
            return true;
        }

        public void MarkMissionLifetimeSeeded()
        {
            if (!Missions.LifetimeSeeded)
            {
                Missions.LifetimeSeeded = true;
                RequestImmediateSave();
            }
        }

        private List<MissionCounterSaveData> CountersOf(MissionCounterScope scope)
        {
            MissionsSaveData m = Missions;
            switch (scope)
            {
                case MissionCounterScope.Daily:
                    return m.DailyCounters;
                case MissionCounterScope.Weekly:
                    return m.WeeklyCounters;
                case MissionCounterScope.Event:
                    return m.EventCounters ??= new List<MissionCounterSaveData>();
                default:
                    return m.LifetimeCounters;
            }
        }

        private static MissionCounterSaveData FindCounter(List<MissionCounterSaveData> counters, string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return null;
            }

            for (int i = 0; i < counters.Count; i++)
            {
                if (counters[i].Key == key)
                {
                    return counters[i];
                }
            }

            return null;
        }

        private MissionCompletionSaveData FindCompletion(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return null;
            }

            List<MissionCompletionSaveData> list = Missions.Completions;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Key == key)
                {
                    return list[i];
                }
            }

            return null;
        }

        private static void PruneScopedKeys(MissionsSaveData m, string prefix)
        {
            if (string.IsNullOrEmpty(prefix))
            {
                return;
            }

            m.Claimed.RemoveAll(k => k.StartsWith(prefix, StringComparison.Ordinal));
            m.Completions.RemoveAll(c => c.Key.StartsWith(prefix, StringComparison.Ordinal));
        }
    }
}
