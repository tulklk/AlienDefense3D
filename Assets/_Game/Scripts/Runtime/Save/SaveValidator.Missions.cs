using System;
using System.Collections.Generic;
using UnityEngine;

namespace AlienDefense.Save
{
    /// <summary>Repairs for the save version 10 records (Galactic Missions, personal leaderboard records).</summary>
    public static partial class SaveValidator
    {
        private const int MaxProcessedRuns = 64;
        private const int MaxRecordedRuns = 64;
        private const int MaxPendingSubmissions = 20;

        /// <summary>Galactic Missions record: no null lists, no blank keys, no negative counters, one entry per key.</summary>
        public static void RepairMissions(PlayerProfileSaveData data)
        {
            if (data == null)
            {
                return;
            }

            data.Missions ??= new MissionsSaveData();
            MissionsSaveData m = data.Missions;
            m.DailyCounters = RepairCounters(m.DailyCounters);
            m.WeeklyCounters = RepairCounters(m.WeeklyCounters);
            m.LifetimeCounters = RepairCounters(m.LifetimeCounters);
            m.EventCounters = RepairCounters(m.EventCounters);
            m.EventPeriod ??= string.Empty;

            m.Claimed ??= new List<string>();
            m.Claimed.RemoveAll(string.IsNullOrWhiteSpace);
            RemoveDuplicateStrings(m.Claimed);

            m.ProcessedRuns ??= new List<string>();
            m.ProcessedRuns.RemoveAll(string.IsNullOrWhiteSpace);
            RemoveDuplicateStrings(m.ProcessedRuns);
            TrimFront(m.ProcessedRuns, MaxProcessedRuns);

            m.Completions ??= new List<MissionCompletionSaveData>();
            m.Completions.RemoveAll(c => c == null || string.IsNullOrWhiteSpace(c.Key));
            for (int i = m.Completions.Count - 1; i >= 0; i--)
            {
                for (int j = 0; j < i; j++)
                {
                    if (m.Completions[j].Key == m.Completions[i].Key)
                    {
                        m.Completions.RemoveAt(i);
                        break;
                    }
                }
            }

            m.DailyPeriod = Mathf.Max(0, m.DailyPeriod);
            m.WeeklyPeriod = Mathf.Max(0, m.WeeklyPeriod);
            m.LastSeenUtcTicks = Math.Max(0L, m.LastSeenUtcTicks);
        }

        /// <summary>Personal leaderboard record: no null lists, scores and percents clamped, one summary per level.</summary>
        public static void RepairLeaderboard(PlayerProfileSaveData data)
        {
            if (data == null)
            {
                return;
            }

            data.Leaderboard ??= new LeaderboardSaveData();
            LeaderboardSaveData l = data.Leaderboard;

            l.Levels ??= new List<LevelRecordSaveData>();
            l.Levels.RemoveAll(r => r == null || string.IsNullOrWhiteSpace(r.LevelId));
            for (int i = l.Levels.Count - 1; i >= 0; i--)
            {
                LevelRecordSaveData r = l.Levels[i];
                r.BestScore = Mathf.Max(0, r.BestScore);
                r.BestHpPercent = Mathf.Clamp(r.BestHpPercent, 0, 100);
                r.BestCombatSeconds = Mathf.Max(0, r.BestCombatSeconds);
                r.Wins = Mathf.Max(0, r.Wins);
                r.PerfectClears = Mathf.Clamp(r.PerfectClears, 0, r.Wins);
                r.BossKills = Mathf.Max(0, r.BossKills);
                for (int j = 0; j < i; j++)
                {
                    if (l.Levels[j].LevelId == r.LevelId)
                    {
                        l.Levels.RemoveAt(i);
                        break;
                    }
                }
            }

            l.TopRuns ??= new List<RunRecordSaveData>();
            l.TopRuns.RemoveAll(r => r == null || string.IsNullOrWhiteSpace(r.LevelId) || r.Score < 0 || r.HpPercent < 0 || r.HpPercent > 100);

            l.PendingSubmissions ??= new List<RunRecordSaveData>();
            l.PendingSubmissions.RemoveAll(r => r == null || string.IsNullOrWhiteSpace(r.LevelId) || string.IsNullOrWhiteSpace(r.RunId));
            TrimFront(l.PendingSubmissions, MaxPendingSubmissions);

            l.RecordedRunIds ??= new List<string>();
            l.RecordedRunIds.RemoveAll(string.IsNullOrWhiteSpace);
            RemoveDuplicateStrings(l.RecordedRunIds);
            TrimFront(l.RecordedRunIds, MaxRecordedRuns);

            l.ClaimedSeasonRewards ??= new List<string>();
            l.SeasonHistory ??= new List<SeasonResultSaveData>();
            l.SeasonHistory.RemoveAll(s => s == null || string.IsNullOrWhiteSpace(s.SeasonId));
            l.ClaimedSeasonRewards.RemoveAll(string.IsNullOrWhiteSpace);
            RemoveDuplicateStrings(l.ClaimedSeasonRewards);
        }

        private static List<MissionCounterSaveData> RepairCounters(List<MissionCounterSaveData> counters)
        {
            counters ??= new List<MissionCounterSaveData>();
            counters.RemoveAll(c => c == null || string.IsNullOrWhiteSpace(c.Key));
            for (int i = counters.Count - 1; i >= 0; i--)
            {
                if (counters[i].Value < 0)
                {
                    counters[i].Value = 0;
                }

                for (int j = 0; j < i; j++)
                {
                    if (counters[j].Key == counters[i].Key)
                    {
                        counters[j].Value = Math.Max(counters[j].Value, counters[i].Value);
                        counters.RemoveAt(i);
                        break;
                    }
                }
            }

            return counters;
        }

        private static void RemoveDuplicateStrings(List<string> list)
        {
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (list.IndexOf(list[i]) != i)
                {
                    list.RemoveAt(i);
                }
            }
        }

        private static void TrimFront<T>(List<T> list, int max)
        {
            if (list.Count > max)
            {
                list.RemoveRange(0, list.Count - max);
            }
        }
    }
}
