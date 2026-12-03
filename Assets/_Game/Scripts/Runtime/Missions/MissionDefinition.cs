using System;
using System.Collections.Generic;
using AlienDefense.Meta;
using AlienDefense.Save;
using UnityEngine;

namespace AlienDefense.Missions
{
    /// <summary>One mission or achievement tier, as configured in MissionCatalog. Pure data: thresholds and rewards
    /// live here (never in UI code).</summary>
    [Serializable]
    public sealed class MissionDefinition
    {
        [Tooltip("Stable id. Changing it resets that mission's claim state.")]
        public string Id;

        public MissionCategory Category;

        [Tooltip("Shown title (also the localization key until a localization table exists).")]
        public string Title;

        [Tooltip("Shown description. {0} = target value.")]
        public string Description;

        public MissionIcon Icon;
        public MissionObjective Objective;

        [Min(1)]
        public long Target = 1;

        [Tooltip("Objective parameter: minimum HP % (HighHpWins, LevelCleared) or upgrades per run (LevelTowerStrategy).")]
        public int Param;

        [Tooltip("Campaign-level restriction (LevelBossDefeated, LevelTowerStrategy, LevelCleared). Empty = any level.")]
        public string LevelId;

        [Tooltip("Daily/weekly milestone points granted when the mission's reward is claimed.")]
        [Min(0)]
        public int MissionPoints;

        [Tooltip("Achievements: tiers of one Group are shown one at a time (lowest unclaimed first).")]
        public string Group;

        public MissionTier Tier;

        [Tooltip("Achievement title and description stay hidden until it is completed.")]
        public bool Secret;

        [Tooltip("Mission stays Locked until this level is unlocked (campaign missions). Empty = always available.")]
        public string UnlockLevelId;

        public List<ObjectiveRewardEntry> Rewards = new List<ObjectiveRewardEntry>();

        /// <summary>Counter table this mission reads.</summary>
        public MissionCounterScope Scope
        {
            get
            {
                switch (Category)
                {
                    case MissionCategory.Daily:
                        return MissionCounterScope.Daily;
                    case MissionCategory.Weekly:
                        return MissionCounterScope.Weekly;
                    case MissionCategory.Event:
                        return MissionCounterScope.Event;
                    default:
                        return MissionCounterScope.Lifetime;
                }
            }
        }

        /// <summary>True for objectives read from the campaign save instead of a counter.</summary>
        public bool IsDerived => Objective == MissionObjective.LevelCleared || Objective == MissionObjective.CampaignLevelsCleared
            || Objective == MissionObjective.PlayerLevelReached || Objective == MissionObjective.CombatPowerReached
            || Objective == MissionObjective.FriendsMade || Objective == MissionObjective.GiftsSent;

        /// <summary>Counter key: the objective, plus its parameter and level when they change what is counted.</summary>
        public string CounterKey => BuildCounterKey(Objective, Param, LevelId);

        public static string BuildCounterKey(MissionObjective objective, int param, string levelId)
        {
            string key = objective.ToString();
            if (UsesParam(objective))
            {
                key += ":" + param;
            }

            if (UsesLevel(objective) && !string.IsNullOrEmpty(levelId))
            {
                key += "@" + levelId;
            }

            return key;
        }

        public static bool UsesParam(MissionObjective objective)
        {
            return objective == MissionObjective.HighHpWins || objective == MissionObjective.LevelTowerStrategy
                || objective == MissionObjective.LevelCleared;
        }

        public static bool UsesLevel(MissionObjective objective)
        {
            return objective == MissionObjective.LevelBossDefeated || objective == MissionObjective.LevelTowerStrategy
                || objective == MissionObjective.LevelCleared;
        }

        public string FormatDescription()
        {
            if (string.IsNullOrEmpty(Description))
            {
                return string.Empty;
            }

            try
            {
                return string.Format(Description, Target, Param);
            }
            catch (FormatException)
            {
                return Description;
            }
        }
    }

    /// <summary>A daily or weekly milestone chest: claimable once per period when enough mission points were earned.</summary>
    [Serializable]
    public sealed class MissionMilestone
    {
        public string Id;

        [Tooltip("Daily or Weekly only.")]
        public MissionCategory Category;

        [Min(1)]
        public int PointsRequired = 40;

        public List<ObjectiveRewardEntry> Rewards = new List<ObjectiveRewardEntry>();
    }
}
