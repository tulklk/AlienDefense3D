using System;
using System.Collections.Generic;

namespace AlienDefense.Leaderboards
{
    public enum RunValidation
    {
        Valid = 0,
        NotAVictory = 1,
        UnknownLevel = 2,
        InvalidHp = 3,
        TooFast = 4,
        MissingRunId = 5,
        Duplicate = 6
    }

    /// <summary>Pure, integer-only score rules (same result on every client - no floats, no clock).
    ///
    /// PROPOSED (pending approval):
    ///   RunScore      = Level.BasePoints + HpPercent x PointsPerHpPercent + (Perfect ? PerfectClearBonus : 0)
    ///   CampaignScore = sum over levels of that level's BEST RunScore (replaying an easy level cannot raise it
    ///                   above its own best, so farming is impossible).
    /// Sorting (strict, deterministic):
    ///   Campaign:     score desc, highest level cleared desc, perfect clears desc, achieved time asc, public id asc
    ///   Level record: score desc, HP desc, combat seconds asc, achieved time asc, public id / run id asc</summary>
    public static class LeaderboardScoring
    {
        public static int RunScore(LevelScoreRule rule, int hpPercent, int pointsPerHpPercent, int perfectBonus)
        {
            if (rule == null)
            {
                return 0;
            }

            int hp = hpPercent < 0 ? 0 : hpPercent > 100 ? 100 : hpPercent;
            long score = (long)rule.BasePoints + (long)hp * Math.Max(0, pointsPerHpPercent) + (hp >= 100 ? Math.Max(0, perfectBonus) : 0);
            return score > int.MaxValue ? int.MaxValue : (int)score;
        }

        public static int RunScore(LeaderboardConfig config, string levelId, int hpPercent)
        {
            if (config == null) return 0;
            return config.FormulaVersion == 2
                ? RunScoreV2(config.FindRule(levelId), hpPercent)
                : RunScore(config.FindRule(levelId), hpPercent, config.PointsPerHpPercent, config.PerfectClearBonus);
        }

        public const int LatestFormulaVersion = 2;

        /// <summary>Formula v2 (PROPOSED, not active): the HP and Perfect bonuses scale with the level's base points, so a
        /// harder level is always worth more than a perfect easy one and farming Level 1 cannot compete with progress.
        ///   RunScore = Base + Base x HP% / 200 (max +50%) + (HP = 100 ? Base / 4 : 0)        (integer, floor)
        ///   L1 1000 -> 1000..1750, L2 1400..2450, L3 1800..3150, L4 2300..4025, L5 3000..5250 (campaign max 16,625).
        /// Mirrored by FORMULAS[2] in Backend/UGS/CloudCode/submit_campaign_run.js.</summary>
        public static int RunScoreV2(LevelScoreRule rule, int hpPercent)
        {
            if (rule == null) return 0;
            long b = Math.Max(0, rule.BasePoints);
            int hp = hpPercent < 0 ? 0 : hpPercent > 100 ? 100 : hpPercent;
            long score = b + b * hp / 200 + (hp >= 100 ? b / 4 : 0);
            return score > int.MaxValue ? int.MaxValue : (int)score;
        }

        /// <summary>Highest score one run of this level can reach under the config's formula (server-side bound).</summary>
        public static int MaxRunScore(LeaderboardConfig config, string levelId) => RunScore(config, levelId, 100);

        /// <summary>Client-side plausibility checks. They stop corrupted or obviously forged local data; they are NOT
        /// anti-cheat - an online board must re-validate on the server.</summary>
        public static RunValidation Validate(LeaderboardConfig config, string levelId, string runId, bool victory, int hpPercent, int combatSeconds)
        {
            if (!victory) return RunValidation.NotAVictory;
            if (string.IsNullOrWhiteSpace(runId)) return RunValidation.MissingRunId;
            LevelScoreRule rule = config != null ? config.FindRule(levelId) : null;
            if (rule == null) return RunValidation.UnknownLevel;
            if (hpPercent < 0 || hpPercent > 100) return RunValidation.InvalidHp;
            if (combatSeconds < rule.MinCombatSeconds) return RunValidation.TooFast;
            return RunValidation.Valid;
        }

        public static int CampaignScore(IReadOnlyList<int> bestScorePerLevel)
        {
            long total = 0;
            if (bestScorePerLevel != null)
            {
                for (int i = 0; i < bestScorePerLevel.Count; i++) total += Math.Max(0, bestScorePerLevel[i]);
            }

            return total > int.MaxValue ? int.MaxValue : (int)total;
        }

        /// <summary>Campaign / global ordering. Returns negative when <paramref name="a"/> ranks above b.</summary>
        public static int ComparePlayers(LeaderboardEntry a, LeaderboardEntry b)
        {
            int c = b.Score.CompareTo(a.Score);
            if (c != 0) return c;
            c = b.HighestLevelCleared.CompareTo(a.HighestLevelCleared);
            if (c != 0) return c;
            c = b.PerfectClears.CompareTo(a.PerfectClears);
            if (c != 0) return c;
            c = a.AchievedUtcTicks.CompareTo(b.AchievedUtcTicks);
            if (c != 0) return c;
            return string.CompareOrdinal(a.PublicId ?? string.Empty, b.PublicId ?? string.Empty);
        }

        /// <summary>Level-record ordering (runs or players on one level).</summary>
        public static int CompareRuns(LeaderboardEntry a, LeaderboardEntry b)
        {
            int c = b.Score.CompareTo(a.Score);
            if (c != 0) return c;
            c = b.HpPercent.CompareTo(a.HpPercent);
            if (c != 0) return c;
            c = a.CombatSeconds.CompareTo(b.CombatSeconds);
            if (c != 0) return c;
            c = a.AchievedUtcTicks.CompareTo(b.AchievedUtcTicks);
            if (c != 0) return c;
            return string.CompareOrdinal(a.PublicId ?? string.Empty, b.PublicId ?? string.Empty);
        }

        /// <summary>Sorts with a strict comparer and assigns ranks 1..n (no shared ranks: the tie-breakers decide).</summary>
        public static void SortAndRank(List<LeaderboardEntry> entries, Comparison<LeaderboardEntry> comparison)
        {
            if (entries == null) return;
            entries.Sort(comparison);
            for (int i = 0; i < entries.Count; i++) entries[i].Rank = i + 1;
        }

        /// <summary>Index of the current player's row, or -1.</summary>
        public static int FindPlayer(List<LeaderboardEntry> entries)
        {
            if (entries == null) return -1;
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].IsCurrentPlayer) return i;
            }

            return -1;
        }
    }
}
