using System;
using System.Collections.Generic;

namespace AlienDefense.Save
{
    /// <summary>Personal leaderboard records of this device (save version 10). Only verified-by-this-client victories
    /// land here; it is never presented as a global ranking.</summary>
    [Serializable]
    public sealed class LeaderboardSaveData
    {
        /// <summary>One summary per level: best score and lifetime counts.</summary>
        public List<LevelRecordSaveData> Levels = new List<LevelRecordSaveData>();

        /// <summary>Best runs per level (capped per level), for the Level Records tab.</summary>
        public List<RunRecordSaveData> TopRuns = new List<RunRecordSaveData>();

        /// <summary>Run ids already recorded (capped). A repeated victory callback records nothing.</summary>
        public List<string> RecordedRunIds = new List<string>();

        /// <summary>Results waiting for an online leaderboard (only filled when a remote adapter is configured).</summary>
        public List<RunRecordSaveData> PendingSubmissions = new List<RunRecordSaveData>();

        /// <summary>Season reward keys already claimed (online seasons only).</summary>
        public List<string> ClaimedSeasonRewards = new List<string>();

        /// <summary>Player opted out of public (online) leaderboards.</summary>
        public bool HideFromPublic;

        /// <summary>The visibility choice has not reached an online leaderboard yet (always true offline after a change).
        /// Save version 11.</summary>
        public bool VisibilitySyncPending;

        /// <summary>Final results of past Galactic Seasons (server-verified only). Save version 11.</summary>
        public List<SeasonResultSaveData> SeasonHistory = new List<SeasonResultSaveData>();

        /// <summary>Score formula the stored personal scores were computed with (0 = legacy v1). Display data only:
        /// LeaderboardService recomputes them once from the stored HP % when the formula version changes.</summary>
        public int ScoreFormulaVersion;
    }

    [Serializable]
    public sealed class LevelRecordSaveData
    {
        public string LevelId;
        public int BestScore;
        public int BestHpPercent;
        public int BestCombatSeconds;
        public long BestAchievedUtcTicks;
        public int Wins;
        public int PerfectClears;
        public int BossKills;

        /// <summary>Best score before the latest improvement (0 = none). Save version 11.</summary>
        public int PreviousBestScore;

        /// <summary>UTC ticks of the most recent recorded win (0 = unknown, e.g. back-filled). Save version 11.</summary>
        public long LastWinUtcTicks;
    }

    [Serializable]
    public sealed class RunRecordSaveData
    {
        public string LevelId;
        public string RunId;
        public int Score;
        public int HpPercent;
        public int CombatSeconds;
        public long UtcTicks;
        public bool BossDefeated;

        /// <summary>Pending submissions only: the Unity player id this victory belongs to (empty = recorded before a
        /// sign-in; claimed by the first account that sends it). A result is never sent for a different account.</summary>
        public string OwnerPlayerId;

        /// <summary>Pending only: failed attempts so far (bounded retries).</summary>
        public int Attempts;

        /// <summary>Pending only: not sent before this UTC tick (exponential backoff).</summary>
        public long NextAttemptUtcTicks;

        /// <summary>Pending only: non-empty = BLOCKED, not retried automatically ("replay:level_02", "outdated").</summary>
        public string BlockedReason;
    }

    /// <summary>One finished Galactic Season as the server reported it (final rank and tier).</summary>
    [Serializable]
    public sealed class SeasonResultSaveData
    {
        public string SeasonId;
        public int FinalRank;
        public int Tier;
        public int Score;
        public long EndUtcTicks;
    }
}
