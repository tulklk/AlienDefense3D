namespace AlienDefense.Missions
{
    public enum MissionCategory
    {
        Daily = 0,
        Weekly = 1,
        Campaign = 2,
        Achievement = 3,

        /// <summary>Phase 4: missions of the current event period (server week key); hidden until the Event Center has loaded.</summary>
        Event = 4
    }

    /// <summary>What a mission counts. Battle objectives are committed only when a victory is confirmed (a lost or
    /// abandoned run counts nothing, like battle rewards); meta objectives count when the action succeeds.</summary>
    public enum MissionObjective
    {
        // battle (committed on victory)
        ZombiesDefeated = 0,
        BossesDefeated = 1,
        EnergyCollected = 2,
        TowersBuilt = 3,
        TowersUpgraded = 4,
        LevelsWon = 5,

        /// <summary>Wins with at least Param % base HP left.</summary>
        HighHpWins = 6,

        /// <summary>Wins with the base untouched (100 % HP).</summary>
        PerfectClears = 7,

        /// <summary>Win LevelId with the final boss defeated in that run.</summary>
        LevelBossDefeated = 8,

        /// <summary>Win LevelId having upgraded towers at least Param times in that run.</summary>
        LevelTowerStrategy = 9,

        // Phase 4 game modes (committed when a mode battle is settled - idempotent per server session id)
        /// <summary>Event / mode battles finished (any outcome that reached the result screen).</summary>
        EventBattlesCompleted = 10,

        /// <summary>Alien Boss Hunt bosses defeated.</summary>
        BossHuntsWon = 11,

        /// <summary>Daily Challenges won.</summary>
        DailyChallengesWon = 12,

        /// <summary>Highest wave cleared in one Endless Survival / Zombie Invasion battle (a best, not a sum).</summary>
        SurvivalWavesReached = 13,

        // derived from the existing campaign save (never double counted)
        /// <summary>LevelId completed with at least Param % best HP (0 = any clear).</summary>
        LevelCleared = 20,

        /// <summary>Number of campaign levels completed.</summary>
        CampaignLevelsCleared = 21,

        /// <summary>Derived: commander (player) level reached.</summary>
        PlayerLevelReached = 22,

        /// <summary>Derived: Combat Power reached (PlayerPowerCalculator).</summary>
        CombatPowerReached = 23,

        // meta actions
        ResearchLevels = 30,
        BaseBuildingsCompleted = 31,
        EquipmentUpgrades = 32,

        /// <summary>Other daily missions completed today (Mission Specialist).</summary>
        DailyMissionsCompleted = 40,

        /// <summary>Derived, server-checked: current number of friends (removing and re-adding a friend never counts twice).
        /// Hidden where Social is not enabled.</summary>
        FriendsMade = 50,

        /// <summary>Derived, server-checked: Friend Energy Gifts sent (lifetime server count). Hidden where gifts are off.</summary>
        GiftsSent = 51,

        /// <summary>Friend Energy Gift claims added to the save (counted from the idempotent ledger apply - never twice).</summary>
        GiftsClaimed = 52
    }

    public enum MissionTier
    {
        None = 0,
        Bronze = 1,
        Silver = 2,
        Gold = 3,
        Legendary = 4
    }

    public enum MissionState
    {
        Locked = 0,
        InProgress = 1,
        ReadyToClaim = 2,
        Claimed = 3
    }

    /// <summary>Icon shown on a mission card; resolved to a sprite by the UI (MissionIconSet).</summary>
    public enum MissionIcon
    {
        Zombie = 0,
        Energy = 1,
        TowerBuild = 2,
        TowerUpgrade = 3,
        Victory = 4,
        Boss = 5,
        Shield = 6,
        Checklist = 7,
        Research = 8,
        Base = 9,
        Equipment = 10,
        Campaign = 11,
        Trophy = 12,
        Star = 13
    }
}
