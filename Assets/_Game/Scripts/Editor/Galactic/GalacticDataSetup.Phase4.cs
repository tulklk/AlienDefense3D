using System.Collections.Generic;
using AlienDefense.Missions;

namespace AlienDefense.EditorTools.Galactic
{
    /// <summary>Phase 4 missions (event battles, Boss Hunt, Daily Challenge, Survival waves, gift claims) appended to the mission
    /// list. Mode missions unlock with the Events entry (campaign level 3 unlocked = 2 levels completed) and are hidden where events
    /// do not exist; event missions show only once the server event period is known. Mission points 0 (the existing daily / weekly
    /// milestone tracks keep their balance). Reward amounts: PROPOSED, pending owner approval.</summary>
    public static partial class GalacticDataSetup
    {
        private static void AddPhase4Missions(List<MissionDefinition> list)
        {
            list.Add(Gate(M("d_event_runner", MissionCategory.Daily, "Event Runner", "Finish {0} event battle", MissionIcon.Victory, MissionObjective.EventBattlesCompleted, 1, 0, Coins(200)), "level_03"));
            list.Add(Gate(M("d_daily_challenger", MissionCategory.Daily, "Daily Challenger", "Win today's Daily Challenge", MissionIcon.Star, MissionObjective.DailyChallengesWon, 1, 0, Gems(3)), "level_03"));
            list.Add(M("d_gift_collector", MissionCategory.Daily, "Gift Collector", "Claim {0} energy gifts from friends", MissionIcon.Energy, MissionObjective.GiftsClaimed, 3, 0, Coins(150)));
            list.Add(Gate(M("w_event_veteran", MissionCategory.Weekly, "Event Veteran", "Finish {0} event battles this week", MissionIcon.Victory, MissionObjective.EventBattlesCompleted, 10, 0, Coins(1000)), "level_03"));
            list.Add(Gate(M("w_boss_hunt", MissionCategory.Weekly, "Boss Hunt Champion", "Defeat {0} Boss Hunt bosses this week", MissionIcon.Boss, MissionObjective.BossHuntsWon, 2, 0, Gems(10)), "level_04"));
            list.Add(Gate(M("w_survivor", MissionCategory.Weekly, "Survivor", "Clear wave {0} in Endless Survival", MissionIcon.Shield, MissionObjective.SurvivalWavesReached, 15, 0, Coins(800)), "level_03"));
            list.Add(Gate(M("e_battles", MissionCategory.Event, "Event Challenger", "Finish {0} event battles", MissionIcon.Victory, MissionObjective.EventBattlesCompleted, 5, 0, Coins(500)), "level_03"));
            list.Add(Gate(M("e_zombies", MissionCategory.Event, "Horde Breaker", "Defeat {0} zombies", MissionIcon.Zombie, MissionObjective.ZombiesDefeated, 1000, 0, Coins(600)), "level_03"));
            list.Add(Gate(M("e_survival_10", MissionCategory.Event, "Hold the Line", "Clear wave {0} in Endless Survival", MissionIcon.Shield, MissionObjective.SurvivalWavesReached, 10, 0, Coins(300)), "level_03"));
            list.Add(Gate(M("e_survival_25", MissionCategory.Event, "Last Stand", "Clear wave {0} in Endless Survival", MissionIcon.Trophy, MissionObjective.SurvivalWavesReached, 25, 0, Gems(15)), "level_03"));
            list.Add(Gate(M("e_boss", MissionCategory.Event, "Overlord Slayer", "Defeat {0} Boss Hunt boss", MissionIcon.Boss, MissionObjective.BossHuntsWon, 1, 0, Gems(10)), "level_04"));
            list.Add(Gate(M("e_daily", MissionCategory.Event, "Challenge Accepted", "Win {0} Daily Challenges", MissionIcon.Star, MissionObjective.DailyChallengesWon, 3, 0, Gems(10)), "level_03"));
        }

        private static MissionDefinition Gate(MissionDefinition d, string unlockLevelId)
        {
            d.UnlockLevelId = unlockLevelId;
            return d;
        }
    }
}
