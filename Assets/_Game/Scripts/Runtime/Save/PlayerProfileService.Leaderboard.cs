using System;
using System.Collections.Generic;
using UnityEngine;

namespace AlienDefense.Save
{
    /// <summary>Read-only copy of one level's personal record.</summary>
    public readonly struct LevelRecordSnapshot
    {
        public string LevelId { get; }
        public int BestScore { get; }
        public int BestHpPercent { get; }
        public int BestCombatSeconds { get; }
        public long BestAchievedUtcTicks { get; }
        public int Wins { get; }
        public int PerfectClears { get; }
        public int BossKills { get; }

        /// <summary>Best score before the latest improvement (0 = none).</summary>
        public int PreviousBestScore { get; }

        /// <summary>UTC ticks of the most recent win (0 = unknown).</summary>
        public long LastWinUtcTicks { get; }
        public bool Exists => Wins > 0;

        public LevelRecordSnapshot(string levelId, int bestScore, int bestHpPercent, int bestCombatSeconds,
            long bestAchievedUtcTicks, int wins, int perfectClears, int bossKills, int previousBestScore = 0, long lastWinUtcTicks = 0)
        {
            LevelId = levelId;
            BestScore = bestScore;
            BestHpPercent = bestHpPercent;
            BestCombatSeconds = bestCombatSeconds;
            BestAchievedUtcTicks = bestAchievedUtcTicks;
            Wins = wins;
            PerfectClears = perfectClears;
            BossKills = bossKills;
            PreviousBestScore = previousBestScore;
            LastWinUtcTicks = lastWinUtcTicks;
        }
    }

    /// <summary>Read-only copy of one recorded run.</summary>
    public readonly struct RunRecordSnapshot
    {
        public string LevelId { get; }
        public string RunId { get; }
        public int Score { get; }
        public int HpPercent { get; }
        public int CombatSeconds { get; }
        public long UtcTicks { get; }
        public bool BossDefeated { get; }

        public RunRecordSnapshot(string levelId, string runId, int score, int hpPercent, int combatSeconds, long utcTicks, bool bossDefeated)
        {
            LevelId = levelId;
            RunId = runId;
            Score = score;
            HpPercent = hpPercent;
            CombatSeconds = combatSeconds;
            UtcTicks = utcTicks;
            BossDefeated = bossDefeated;
        }
    }

    /// <summary>Personal leaderboard records (save version 10). LeaderboardService owns score rules and validation;
    /// this partial only stores already-validated runs, idempotently per run id.</summary>
    public sealed partial class PlayerProfileService
    {
        private const int MaxRecordedLeaderboardRuns = 64;
        private const int MaxPendingLeaderboardSubmissions = 20;

        private LeaderboardSaveData Leaderboard
        {
            get
            {
                if (_data.Leaderboard == null)
                {
                    _data.Leaderboard = new LeaderboardSaveData();
                }

                LeaderboardSaveData l = _data.Leaderboard;
                l.Levels ??= new List<LevelRecordSaveData>();
                l.TopRuns ??= new List<RunRecordSaveData>();
                l.RecordedRunIds ??= new List<string>();
                l.PendingSubmissions ??= new List<RunRecordSaveData>();
                l.ClaimedSeasonRewards ??= new List<string>();
                return l;
            }
        }

        public bool LeaderboardHideFromPublic => Leaderboard.HideFromPublic;

        /// <summary>Saved locally at once; <see cref="LeaderboardVisibilitySyncPending"/> stays true until an online
        /// leaderboard confirms it (never claimed as synced while offline).</summary>
        public void SetLeaderboardHideFromPublic(bool hide)
        {
            if (Leaderboard.HideFromPublic != hide)
            {
                Leaderboard.HideFromPublic = hide;
                Leaderboard.VisibilitySyncPending = true;
                RequestImmediateSave();
            }
        }

        public bool LeaderboardVisibilitySyncPending => Leaderboard.VisibilitySyncPending;

        /// <summary>Only call when a server acknowledged the current visibility.</summary>
        public void MarkLeaderboardVisibilitySynced()
        {
            if (Leaderboard.VisibilitySyncPending)
            {
                Leaderboard.VisibilitySyncPending = false;
                RequestImmediateSave();
            }
        }

        /// <summary>Whether the last successful <see cref="TryRecordLeaderboardRun"/> raised that level's best score
        /// (first win included) and by how much. In-memory only (victory panel / menu notification).</summary>
        public bool LastRecordWasNewBest { get; private set; }
        public int LastRecordImprovement { get; private set; }

        /// <summary>Stores a server-verified season result once per season id.</summary>
        public bool TryAddSeasonResult(string seasonId, int finalRank, int tier, int score, long endUtcTicks)
        {
            if (string.IsNullOrWhiteSpace(seasonId)) return false;
            List<SeasonResultSaveData> history = Leaderboard.SeasonHistory ??= new List<SeasonResultSaveData>();
            for (int i = 0; i < history.Count; i++)
            {
                if (history[i].SeasonId == seasonId) return false;
            }

            history.Add(new SeasonResultSaveData { SeasonId = seasonId, FinalRank = finalRank, Tier = tier, Score = score, EndUtcTicks = endUtcTicks });
            RequestImmediateSave();
            return true;
        }

        public int SeasonHistoryCount => Leaderboard.SeasonHistory != null ? Leaderboard.SeasonHistory.Count : 0;

        public bool HasRecordedLeaderboardRun(string runId)
        {
            return !string.IsNullOrEmpty(runId) && Leaderboard.RecordedRunIds.Contains(runId);
        }

        /// <summary>Stores a validated winning run: updates the level summary (best score is monotonic, counts add up),
        /// keeps the best <paramref name="maxRunsPerLevel"/> runs of that level, and optionally queues it for an online
        /// leaderboard. Returns false - changes nothing - when this run id was already recorded.</summary>
        public bool TryRecordLeaderboardRun(RunRecordSnapshot run, int maxRunsPerLevel, bool queueForSubmission, string ownerPlayerId = null)
        {
            if (string.IsNullOrWhiteSpace(run.LevelId) || string.IsNullOrWhiteSpace(run.RunId))
            {
                return false;
            }

            LeaderboardSaveData l = Leaderboard;
            if (l.RecordedRunIds.Contains(run.RunId))
            {
                return false;
            }

            l.RecordedRunIds.Add(run.RunId);
            if (l.RecordedRunIds.Count > MaxRecordedLeaderboardRuns)
            {
                l.RecordedRunIds.RemoveRange(0, l.RecordedRunIds.Count - MaxRecordedLeaderboardRuns);
            }

            LevelRecordSaveData level = FindLevelRecord(run.LevelId);
            if (level == null)
            {
                level = new LevelRecordSaveData { LevelId = run.LevelId };
                l.Levels.Add(level);
            }

            level.Wins++;
            if (run.HpPercent >= 100)
            {
                level.PerfectClears++;
            }

            if (run.BossDefeated)
            {
                level.BossKills++;
            }

            // Best record: higher score, then higher HP, then faster. A tie keeps the older (first) record.
            bool better = level.Wins == 1
                || run.Score > level.BestScore
                || (run.Score == level.BestScore && run.HpPercent > level.BestHpPercent)
                || (run.Score == level.BestScore && run.HpPercent == level.BestHpPercent && run.CombatSeconds < level.BestCombatSeconds);
            LastRecordWasNewBest = level.Wins == 1 || run.Score > level.BestScore;
            LastRecordImprovement = level.Wins == 1 ? run.Score : Mathf.Max(0, run.Score - level.BestScore);
            level.LastWinUtcTicks = run.UtcTicks;
            if (better)
            {
                if (run.Score > level.BestScore && level.Wins > 1)
                {
                    level.PreviousBestScore = level.BestScore;
                }

                level.BestScore = run.Score;
                level.BestHpPercent = Mathf.Clamp(run.HpPercent, 0, 100);
                level.BestCombatSeconds = Mathf.Max(0, run.CombatSeconds);
                level.BestAchievedUtcTicks = run.UtcTicks;
            }

            var record = new RunRecordSaveData
            {
                LevelId = run.LevelId,
                RunId = run.RunId,
                Score = run.Score,
                HpPercent = Mathf.Clamp(run.HpPercent, 0, 100),
                CombatSeconds = Mathf.Max(0, run.CombatSeconds),
                UtcTicks = run.UtcTicks,
                BossDefeated = run.BossDefeated,
            };
            l.TopRuns.Add(record);
            TrimTopRuns(l.TopRuns, run.LevelId, Mathf.Max(1, maxRunsPerLevel));

            if (queueForSubmission)
            {
                l.PendingSubmissions.Add(new RunRecordSaveData
                {
                    LevelId = record.LevelId,
                    RunId = record.RunId,
                    Score = record.Score,
                    HpPercent = record.HpPercent,
                    CombatSeconds = record.CombatSeconds,
                    UtcTicks = record.UtcTicks,
                    BossDefeated = record.BossDefeated,
                    OwnerPlayerId = ownerPlayerId ?? string.Empty,
                });
                if (l.PendingSubmissions.Count > MaxPendingLeaderboardSubmissions)
                {
                    l.PendingSubmissions.RemoveRange(0, l.PendingSubmissions.Count - MaxPendingLeaderboardSubmissions);
                }
            }

            RequestImmediateSave();
            return true;
        }

        /// <summary>Run id prefix of a record back-filled from campaign progress that existed before personal records
        /// shipped (no duration / date known). Never submitted online.</summary>
        public const string LegacyRunPrefix = "legacy:";

        /// <summary>Creates a level's record from earlier campaign progress (best HP %, completion count) when the
        /// level has no record yet. False - changes nothing - when a record already exists or there were no wins.</summary>
        public bool TryBackfillLevelRecord(string levelId, int score, int bestHpPercent, int wins, int perfectClears)
        {
            if (string.IsNullOrWhiteSpace(levelId) || wins <= 0 || FindLevelRecord(levelId) != null)
            {
                return false;
            }

            int hp = Mathf.Clamp(bestHpPercent, 0, 100);
            LeaderboardSaveData l = Leaderboard;
            l.Levels.Add(new LevelRecordSaveData
            {
                LevelId = levelId,
                BestScore = Mathf.Max(0, score),
                BestHpPercent = hp,
                BestCombatSeconds = int.MaxValue,
                Wins = wins,
                PerfectClears = Mathf.Clamp(perfectClears, 0, wins),
            });
            // duration unknown: int.MaxValue makes any real run with the same score and HP rank above it
            l.TopRuns.Add(new RunRecordSaveData { LevelId = levelId, RunId = LegacyRunPrefix + levelId, Score = Mathf.Max(0, score), HpPercent = hp, CombatSeconds = int.MaxValue });
            RequestImmediateSave();
            return true;
        }

        public LevelRecordSnapshot GetLevelRecord(string levelId)
        {
            LevelRecordSaveData r = FindLevelRecord(levelId);
            return r != null ? ToSnapshot(r) : new LevelRecordSnapshot(levelId, 0, 0, 0, 0L, 0, 0, 0);
        }

        /// <summary>Fills <paramref name="results"/> (cleared first) with a level's recorded runs, unsorted.</summary>
        public void GetLeaderboardRuns(string levelId, List<RunRecordSnapshot> results)
        {
            if (results == null)
            {
                return;
            }

            results.Clear();
            List<RunRecordSaveData> runs = Leaderboard.TopRuns;
            for (int i = 0; i < runs.Count; i++)
            {
                RunRecordSaveData r = runs[i];
                if (r.LevelId == levelId)
                {
                    results.Add(new RunRecordSnapshot(r.LevelId, r.RunId, r.Score, r.HpPercent, r.CombatSeconds, r.UtcTicks, r.BossDefeated));
                }
            }
        }

        public int PendingLeaderboardSubmissionCount => Leaderboard.PendingSubmissions.Count;

        public bool TryPeekLeaderboardSubmission(out RunRecordSnapshot run)
        {
            List<RunRecordSaveData> pending = Leaderboard.PendingSubmissions;
            if (pending.Count == 0)
            {
                run = default;
                return false;
            }

            RunRecordSaveData r = pending[0];
            run = new RunRecordSnapshot(r.LevelId, r.RunId, r.Score, r.HpPercent, r.CombatSeconds, r.UtcTicks, r.BossDefeated);
            return true;
        }

        /// <summary>First pending victory that may be sent for <paramref name="playerId"/>: its own, or one recorded
        /// before any sign-in (empty owner). Results of another account stay queued for that account.</summary>
        public bool TryPeekLeaderboardSubmission(string playerId, out RunRecordSnapshot run, long nowUtcTicks = 0)
        {
            List<RunRecordSaveData> pending = Leaderboard.PendingSubmissions;
            for (int i = 0; i < pending.Count; i++)
            {
                RunRecordSaveData r = pending[i];
                if (!string.IsNullOrEmpty(r.BlockedReason)) continue; // blocked: waits for an unblock, never auto-retried
                if (nowUtcTicks > 0 && r.NextAttemptUtcTicks > nowUtcTicks) continue; // backing off
                if (string.IsNullOrEmpty(r.OwnerPlayerId) || r.OwnerPlayerId == playerId)
                {
                    run = new RunRecordSnapshot(r.LevelId, r.RunId, r.Score, r.HpPercent, r.CombatSeconds, r.UtcTicks, r.BossDefeated);
                    return true;
                }
            }

            run = default;
            return false;
        }

        /// <summary>Binds an unowned pending victory to the account about to send it (saved before the request, so a
        /// crash mid-send can never re-route it to another account later).</summary>
        public void ClaimLeaderboardSubmission(string runId, string playerId)
        {
            if (string.IsNullOrEmpty(runId) || string.IsNullOrEmpty(playerId)) return;
            List<RunRecordSaveData> pending = Leaderboard.PendingSubmissions;
            for (int i = 0; i < pending.Count; i++)
            {
                if (pending[i].RunId == runId && string.IsNullOrEmpty(pending[i].OwnerPlayerId))
                {
                    pending[i].OwnerPlayerId = playerId;
                    RequestImmediateSave();
                    return;
                }
            }
        }

        private RunRecordSaveData FindPendingSubmission(string runId)
        {
            List<RunRecordSaveData> pending = Leaderboard.PendingSubmissions;
            for (int i = 0; i < pending.Count; i++)
            {
                if (pending[i].RunId == runId) return pending[i];
            }

            return null;
        }

        /// <summary>Retryable failure: schedules the next attempt (exponential backoff from <paramref name="baseDelaySeconds"/>,
        /// capped, or the server's retry-after). Returns false - and drops the run - once <paramref name="maxAttempts"/> is reached.</summary>
        public bool DeferLeaderboardSubmission(string runId, long nowUtcTicks, int retryAfterSeconds, int baseDelaySeconds, int maxDelaySeconds, int maxAttempts)
        {
            RunRecordSaveData r = FindPendingSubmission(runId);
            if (r == null) return false;
            r.Attempts++;
            if (r.Attempts >= maxAttempts)
            {
                Leaderboard.PendingSubmissions.Remove(r);
                RequestImmediateSave();
                return false;
            }

            long delay = Math.Min((long)maxDelaySeconds, (long)baseDelaySeconds << Math.Min(20, r.Attempts - 1));
            delay = Math.Max(delay, retryAfterSeconds);
            r.NextAttemptUtcTicks = nowUtcTicks + delay * TimeSpan.TicksPerSecond;
            RequestImmediateSave();
            return true;
        }

        /// <summary>Not retried automatically until <see cref="UnblockLeaderboardSubmissions"/>.</summary>
        public void BlockLeaderboardSubmission(string runId, string reason)
        {
            RunRecordSaveData r = FindPendingSubmission(runId);
            if (r == null) return;
            r.BlockedReason = string.IsNullOrEmpty(reason) ? "blocked" : reason;
            RequestImmediateSave();
        }

        /// <summary>Unblocks this account's runs whose reason starts with <paramref name="reasonPrefix"/>. Returns how many.</summary>
        public int UnblockLeaderboardSubmissions(string playerId, string reasonPrefix)
        {
            int count = 0;
            List<RunRecordSaveData> pending = Leaderboard.PendingSubmissions;
            for (int i = 0; i < pending.Count; i++)
            {
                RunRecordSaveData r = pending[i];
                if (string.IsNullOrEmpty(r.BlockedReason) || !r.BlockedReason.StartsWith(reasonPrefix, StringComparison.Ordinal)) continue;
                if (!string.IsNullOrEmpty(r.OwnerPlayerId) && r.OwnerPlayerId != playerId) continue;
                r.BlockedReason = string.Empty;
                r.NextAttemptUtcTicks = 0;
                count++;
            }

            if (count > 0) RequestImmediateSave();
            return count;
        }

        /// <summary>First blocked reason of this account's queue (UI), or null.</summary>
        public string FirstBlockedLeaderboardReason(string playerId)
        {
            List<RunRecordSaveData> pending = Leaderboard.PendingSubmissions;
            for (int i = 0; i < pending.Count; i++)
            {
                RunRecordSaveData r = pending[i];
                if (string.IsNullOrEmpty(r.BlockedReason)) continue;
                if (string.IsNullOrEmpty(r.OwnerPlayerId) || r.OwnerPlayerId == playerId) return r.BlockedReason;
            }

            return null;
        }

        public int CountPendingLeaderboardSubmissions(string playerId)
        {
            int count = 0;
            List<RunRecordSaveData> pending = Leaderboard.PendingSubmissions;
            for (int i = 0; i < pending.Count; i++)
            {
                if (string.IsNullOrEmpty(pending[i].OwnerPlayerId) || pending[i].OwnerPlayerId == playerId) count++;
            }

            return count;
        }

        /// <summary>Drops pending victories older than the cut-off (bounded queue lifetime). Returns how many.</summary>
        public int RemoveExpiredLeaderboardSubmissions(long olderThanUtcTicks)
        {
            int removed = Leaderboard.PendingSubmissions.RemoveAll(r => r.UtcTicks > 0 && r.UtcTicks < olderThanUtcTicks);
            if (removed > 0) RequestImmediateSave();
            return removed;
        }

        public int LeaderboardScoreFormulaVersion => Leaderboard.ScoreFormulaVersion <= 0 ? 1 : Leaderboard.ScoreFormulaVersion;

        /// <summary>One-time, idempotent recompute of the stored PERSONAL scores (display only - no currency, rewards or
        /// progression read them) for a new formula version. <paramref name="score"/>(levelId, hp%) = new score;
        /// <paramref name="previousToNew"/>(levelId, oldScore) = the same run re-scored (0 when unknown).</summary>
        public bool MigrateLeaderboardScores(int targetVersion, Func<string, int, int> score, Func<string, int, int> previousToNew)
        {
            if (score == null || targetVersion <= LeaderboardScoreFormulaVersion) return false;
            LeaderboardSaveData l = Leaderboard;
            for (int i = 0; i < l.TopRuns.Count; i++) l.TopRuns[i].Score = Mathf.Max(0, score(l.TopRuns[i].LevelId, l.TopRuns[i].HpPercent));
            for (int i = 0; i < l.PendingSubmissions.Count; i++) l.PendingSubmissions[i].Score = Mathf.Max(0, score(l.PendingSubmissions[i].LevelId, l.PendingSubmissions[i].HpPercent));
            for (int i = 0; i < l.Levels.Count; i++)
            {
                LevelRecordSaveData r = l.Levels[i];
                if (r.PreviousBestScore > 0) r.PreviousBestScore = previousToNew != null ? Mathf.Max(0, previousToNew(r.LevelId, r.PreviousBestScore)) : 0;
                r.BestScore = Mathf.Max(0, score(r.LevelId, r.BestHpPercent));
                if (r.PreviousBestScore >= r.BestScore) r.PreviousBestScore = 0;
            }

            l.ScoreFormulaVersion = targetVersion;
            RequestImmediateSave();
            return true;
        }

        /// <summary>Drops a submission the server acknowledged (or rejected for good).</summary>
        public void RemoveLeaderboardSubmission(string runId)
        {
            if (Leaderboard.PendingSubmissions.RemoveAll(r => r.RunId == runId) > 0)
            {
                RequestImmediateSave();
            }
        }

        public bool IsSeasonRewardClaimed(string key)
        {
            return !string.IsNullOrEmpty(key) && Leaderboard.ClaimedSeasonRewards.Contains(key);
        }

        public bool TryMarkSeasonRewardClaimed(string key)
        {
            if (string.IsNullOrWhiteSpace(key) || Leaderboard.ClaimedSeasonRewards.Contains(key))
            {
                return false;
            }

            Leaderboard.ClaimedSeasonRewards.Add(key);
            RequestImmediateSave();
            return true;
        }

        private LevelRecordSaveData FindLevelRecord(string levelId)
        {
            if (string.IsNullOrEmpty(levelId))
            {
                return null;
            }

            List<LevelRecordSaveData> levels = Leaderboard.Levels;
            for (int i = 0; i < levels.Count; i++)
            {
                if (levels[i].LevelId == levelId)
                {
                    return levels[i];
                }
            }

            return null;
        }

        private static LevelRecordSnapshot ToSnapshot(LevelRecordSaveData r)
        {
            return new LevelRecordSnapshot(r.LevelId, r.BestScore, r.BestHpPercent, r.BestCombatSeconds, r.BestAchievedUtcTicks,
                r.Wins, r.PerfectClears, r.BossKills, r.PreviousBestScore, r.LastWinUtcTicks);
        }

        /// <summary>Keeps the best <paramref name="max"/> runs of one level (score, HP, faster, older first).</summary>
        private static void TrimTopRuns(List<RunRecordSaveData> runs, string levelId, int max)
        {
            int count = 0;
            for (int i = 0; i < runs.Count; i++)
            {
                if (runs[i].LevelId == levelId) count++;
            }

            while (count > max)
            {
                int worst = -1;
                for (int i = 0; i < runs.Count; i++)
                {
                    if (runs[i].LevelId != levelId) continue;
                    if (worst < 0 || IsWorse(runs[i], runs[worst])) worst = i;
                }

                runs.RemoveAt(worst);
                count--;
            }
        }

        private static bool IsWorse(RunRecordSaveData a, RunRecordSaveData b)
        {
            if (a.Score != b.Score) return a.Score < b.Score;
            if (a.HpPercent != b.HpPercent) return a.HpPercent < b.HpPercent;
            if (a.CombatSeconds != b.CombatSeconds) return a.CombatSeconds > b.CombatSeconds;
            return a.UtcTicks > b.UtcTicks;
        }
    }
}
