namespace AlienDefense.Missions
{
    /// <summary>What one finished run did, frozen when the victory is confirmed. Built by BattleMissionTracker and
    /// consumed by MissionService (progress) and LeaderboardService (personal records). Values are counted once per
    /// event at the source (an enemy resolves once per spawn, a build or upgrade fires once when it succeeds).</summary>
    public readonly struct BattleMissionReport
    {
        public readonly string LevelId;

        /// <summary>Unique per play-through (the same id LevelRewardService uses); counted once.</summary>
        public readonly string RunId;

        public readonly bool Victory;
        public readonly int RemainingHpPercent;
        public readonly int ZombiesDefeated;
        public readonly int MiniBossesDefeated;
        public readonly int FinalBossesDefeated;
        public readonly int EnergyCollected;
        public readonly int TowersBuilt;
        public readonly int TowersUpgraded;

        /// <summary>Game-time seconds from the start of the run to the victory (pauses excluded).</summary>
        public readonly int CombatSeconds;

        public BattleMissionReport(string levelId, string runId, bool victory, int remainingHpPercent, int zombiesDefeated,
            int miniBossesDefeated, int finalBossesDefeated, int energyCollected, int towersBuilt, int towersUpgraded, int combatSeconds)
        {
            LevelId = levelId;
            RunId = runId;
            Victory = victory;
            RemainingHpPercent = remainingHpPercent < 0 ? 0 : remainingHpPercent > 100 ? 100 : remainingHpPercent;
            ZombiesDefeated = zombiesDefeated < 0 ? 0 : zombiesDefeated;
            MiniBossesDefeated = miniBossesDefeated < 0 ? 0 : miniBossesDefeated;
            FinalBossesDefeated = finalBossesDefeated < 0 ? 0 : finalBossesDefeated;
            EnergyCollected = energyCollected < 0 ? 0 : energyCollected;
            TowersBuilt = towersBuilt < 0 ? 0 : towersBuilt;
            TowersUpgraded = towersUpgraded < 0 ? 0 : towersUpgraded;
            CombatSeconds = combatSeconds < 0 ? 0 : combatSeconds;
        }

        public bool IsPerfect => Victory && RemainingHpPercent >= 100;
        public int BossesDefeated => MiniBossesDefeated + FinalBossesDefeated;
        public bool FinalBossDefeated => FinalBossesDefeated > 0;
    }
}
