using System;
using System.Collections.Generic;
using AlienDefense.Meta;
using UnityEngine;

namespace AlienDefense.Leaderboards
{
    /// <summary>Score rules for one campaign level. Base points grow with the level's difficulty and length, so a
    /// level is weighted once (best run) instead of rewarding raw kill counts of a long level.</summary>
    [Serializable]
    public sealed class LevelScoreRule
    {
        public string LevelId;

        [Min(0)]
        public int BasePoints = 1000;

        [Tooltip("Shortest plausible victory in game seconds. Faster claimed victories are rejected as implausible.")]
        [Min(0)]
        public int MinCombatSeconds = 60;
    }

    /// <summary>A proposed season rank reward band (inclusive ranks). Only paid for a server-verified final rank.</summary>
    [Serializable]
    public sealed class RankRewardTier
    {
        public string Id;
        [Min(1)] public int MinRank = 1;
        [Min(1)] public int MaxRank = 1;
        public List<ObjectiveRewardEntry> Rewards = new List<ObjectiveRewardEntry>();
    }

    /// <summary>Leaderboard rules (MetaContentCatalog.Leaderboard). Integer-only so every client computes the same
    /// score. The formula and the reward bands are a PROPOSAL until <see cref="FormulaApproved"/> is set.</summary>
    [CreateAssetMenu(fileName = "LeaderboardConfig", menuName = "AlienDefense/Meta/Leaderboard Config")]
    public sealed class LeaderboardConfig : ScriptableObject
    {
        [SerializeField]
        private List<LevelScoreRule> _levels = new List<LevelScoreRule>();

        [SerializeField, Min(0)]
        [Tooltip("Points per whole percent of base HP left at victory (100 % = x100).")]
        private int _pointsPerHpPercent = 10;

        [SerializeField, Min(0)]
        private int _perfectClearBonus = 500;

        [SerializeField, Range(1, 50)]
        private int _maxRunsPerLevel = 10;

        [SerializeField, Range(10, 100)]
        private int _pageSize = 50;

        [SerializeField, Min(1f)]
        [Tooltip("Seconds before an online request is reported as timed out.")]
        private float _requestTimeoutSeconds = 10f;

        [SerializeField, Min(0f)]
        [Tooltip("Minimum seconds between two online refreshes of the same board (cached page shown meanwhile).")]
        private float _refreshCooldownSeconds = 15f;

        [SerializeField, Range(1, 2)]
        [Tooltip("Score formula version (LeaderboardScoring). 1 = legacy flat formula, 2 = official proportional formula " +
                 "(approved 2026-11-21). Must match CONFIG.formulaVersion in the Cloud Code script.")]
        private int _formulaVersion = 2;

        [Header("Online (Unity Leaderboards)")]
        [SerializeField]
        [Tooltip("UGS environments whose Cloud Code backend is READY: victories are submitted only when the game runs on " +
                 "one of them. Add \"production\" only after the production script + Access Control are deployed and verified.")]
        private string[] _submissionEnvironments = { "development" };

        [SerializeField]
        [Tooltip("Leaderboard id created on the Unity Cloud Dashboard (read-only use). Empty = online board disabled.")]
        private string _onlineCampaignBoardId = "galactic_campaign_alltime";

        [SerializeField, Range(10, 1000)]
        [Tooltip("The global board shows at most this many top entries (paged).")]
        private int _onlineTopLimit = 100;

        [SerializeField]
        private List<RankRewardTier> _seasonRewards = new List<RankRewardTier>();

        [SerializeField]
        [Tooltip("PROPOSED season points for Bronze, Silver, Gold, Platinum and Diamond Commander (max season score with " +
                 "formula v2 = 16,625). Galactic Elite / Cosmic Legend are Top 100 / Top 10 POSITIONS, not points.")]
        private int[] _seasonTierThresholds = { 1000, 3000, 6000, 9500, 14000 };

        [SerializeField]
        [Tooltip("PROPOSED minimum season points for the Galactic Elite title (Top 100). A board with few players never " +
                 "makes a low score Elite. Keep identical to season_rewards.js TIERS (a unit test compares them).")]
        private int _eliteMinScore = 6000;

        [SerializeField]
        [Tooltip("PROPOSED minimum season points for the Cosmic Legend title (Top 10). Same rule as Elite.")]
        private int _legendMinScore = 9500;

        [SerializeField]
        [Tooltip("PREFIX of the per-season boards (galactic_season_s001, s002 ... one keepBest board per 28-day season, never reset: closed boards are the archive). The current id comes from get_galactic_season and must match <prefix>s###. Written only by submit_campaign_run.")]
        private string _onlineSeasonBoardId = "galactic_season_";

        [SerializeField]
        [Tooltip("UGS environments where this build shows server seasons (get_galactic_season). Production only after " +
                 "the owner approves the season backend there - otherwise the tab says 'coming soon' and calls nothing.")]
        private string[] _seasonEnvironments = { "development" };

        [SerializeField]
        [Tooltip("UGS environments where the FRIENDS ranking reads scores through Cloud Code get_friends_scores. " +
                 "Production only after that script is deployed there (owner approval).")]
        private string[] _friendsRankingEnvironments = { "development" };

        [SerializeField]
        [Tooltip("False while the score formula is a proposal. Personal records still work; nothing is submitted online.")]
        private bool _formulaApproved;

        [SerializeField, TextArea(2, 6)]
        private string _note = "PROPOSED formula and season rewards - pending approval.";

        public IReadOnlyList<LevelScoreRule> Levels => _levels;
        public int PointsPerHpPercent => _pointsPerHpPercent;
        public int PerfectClearBonus => _perfectClearBonus;
        public int MaxRunsPerLevel => _maxRunsPerLevel;
        public int PageSize => _pageSize;
        public float RequestTimeoutSeconds => _requestTimeoutSeconds;
        public float RefreshCooldownSeconds => _refreshCooldownSeconds;
        public int FormulaVersion => _formulaVersion;
        /// <summary>Cloud submission enabled for this UGS environment (backend deployed and verified there).</summary>
        public bool IsSubmissionEnabledFor(string environment)
        {
            if (string.IsNullOrEmpty(environment) || _submissionEnvironments == null) return false;
            for (int i = 0; i < _submissionEnvironments.Length; i++)
            {
                if (_submissionEnvironments[i] == environment) return true;
            }

            return false;
        }
        public string OnlineCampaignBoardId => _onlineCampaignBoardId;
        public int OnlineTopLimit => _onlineTopLimit;
        public IReadOnlyList<RankRewardTier> SeasonRewards => _seasonRewards;
        public IReadOnlyList<int> SeasonTierThresholds => _seasonTierThresholds ?? System.Array.Empty<int>();
        public string OnlineSeasonBoardId => _onlineSeasonBoardId;
        public int EliteMinScore => _eliteMinScore;
        public int LegendMinScore => _legendMinScore;

        public bool IsFriendsRankingEnabledFor(string environment) =>
            !string.IsNullOrEmpty(environment) && _friendsRankingEnvironments != null && System.Array.IndexOf(_friendsRankingEnvironments, environment) >= 0;

        public bool IsSeasonEnabledFor(string environment)
        {
            if (string.IsNullOrEmpty(environment) || string.IsNullOrEmpty(_onlineSeasonBoardId) || _seasonEnvironments == null) return false;
            return System.Array.IndexOf(_seasonEnvironments, environment) >= 0;
        }
        public bool FormulaApproved => _formulaApproved;
        public string Note => _note;

        public LevelScoreRule FindRule(string levelId)
        {
            if (string.IsNullOrEmpty(levelId)) return null;
            for (int i = 0; i < _levels.Count; i++)
            {
                if (_levels[i] != null && _levels[i].LevelId == levelId) return _levels[i];
            }

            return null;
        }

        public RankRewardTier FindRewardTier(int rank)
        {
            for (int i = 0; i < _seasonRewards.Count; i++)
            {
                RankRewardTier t = _seasonRewards[i];
                if (t != null && rank >= t.MinRank && rank <= t.MaxRank) return t;
            }

            return null;
        }

#if UNITY_EDITOR
        public void EditorSet(List<LevelScoreRule> levels, int pointsPerHp, int perfectBonus, List<RankRewardTier> seasonRewards, string note)
        {
            _levels = levels ?? new List<LevelScoreRule>();
            _pointsPerHpPercent = pointsPerHp;
            _perfectClearBonus = perfectBonus;
            _seasonRewards = seasonRewards ?? new List<RankRewardTier>();
            _note = note;
        }

        /// <summary>Tests only (in-memory instances) - the shipped asset stays unapproved until the user approves.</summary>
        public void EditorSetFormulaApproved(bool approved) => _formulaApproved = approved;

        /// <summary>Tests only.</summary>
        public void EditorSetFormulaVersion(int version) => _formulaVersion = version;

        /// <summary>Tests only.</summary>
        public void EditorSetSubmissionEnvironments(params string[] environments) => _submissionEnvironments = environments;
#endif
    }
}
