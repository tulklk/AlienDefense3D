using System;

namespace AlienDefense.LiveOps
{
    /// <summary>Every playable mode. All of them run on the campaign combat engine (LevelCompositionRoot + WaveController);
    /// the kind only selects which rules GameModeRuntime applies. Values are persisted in server records - never renumber.</summary>
    public enum GameModeKind
    {
        Campaign = 0,
        EndlessSurvival = 1,
        ZombieInvasion = 2,
        BossHunt = 3,
        DailyChallenge = 4,
        GoldRush = 5,
        TowerChallenge = 6,
        CosmicTreasure = 7,

        /// <summary>Phase 5: asynchronous cooperative Clan Boss (galactic_clans issues + settles the ticket).</summary>
        ClanBoss = 8,

        /// <summary>Phase 5: asynchronous PvP score-attack against a defense snapshot (galactic_arena).</summary>
        Arena = 9
    }

    /// <summary>Which backend issued a ticket and settles its result.</summary>
    public enum BattleSource
    {
        Events = 0,
        ClanBoss = 1,
        Arena = 2
    }

    /// <summary>Lifecycle of one mode battle. Preparing (server ticket requested) -> Loading (scene) -> Ready (level built) ->
    /// InProgress -> Completed / Failed / Cancelled -> RewardPending (finish sent, grant not applied yet) -> Settled.</summary>
    public enum BattleSessionState
    {
        Preparing = 0,
        Loading = 1,
        Ready = 2,
        InProgress = 3,
        Completed = 4,
        Failed = 5,
        Cancelled = 6,
        RewardPending = 7,
        Settled = 8
    }

    public enum ModeVictoryCondition
    {
        /// <summary>Every wave (and the boss, when there is one) cleared.</summary>
        ClearAllWaves = 0,

        /// <summary>Endless: reaching TargetWaves wins; losing earlier still settles the score (it is the normal end).</summary>
        SurviveWaves = 1,

        /// <summary>The boss encounter is defeated (Boss Hunt).</summary>
        DefeatBoss = 2,

        /// <summary>The base still stands when the time limit runs out.</summary>
        SurviveTime = 3
    }

    /// <summary>Where the waves of a mode come from.</summary>
    public enum ModeWaveSource
    {
        /// <summary>The map level's own waves / invasion / boss (only the multipliers and tower rules change).</summary>
        MapCampaign = 0,

        /// <summary>Generated in memory from the mode's EndlessWaveTemplate (bounded count and scaling).</summary>
        Generated = 1
    }

    public enum ModeDifficulty
    {
        Normal = 0,
        Hard = 1,
        Nightmare = 2
    }

    public enum CosmicObjectiveKind
    {
        DefeatEnemies = 0,
        ReachWave = 1,
        BaseHpAtLeast = 2,
        DefeatBoss = 3,
        UpgradeTowers = 4
    }

    /// <summary>A Cosmic Treasure objective: fixed, transparent, shown before the battle. Completion is reported by the client
    /// and range-checked by the server against the battle numbers (not cheat-proof - see the trust notes).</summary>
    [Serializable]
    public sealed class CosmicObjective
    {
        public string Id = "obj_1";
        public CosmicObjectiveKind Kind;
        public int Target = 1;
        public string LabelKey;
        public string Label = "Objective";
    }

    /// <summary>Per-difficulty strength scale applied on top of the mode's own multipliers.</summary>
    [Serializable]
    public sealed class ModeDifficultyTier
    {
        public ModeDifficulty Difficulty;
        public float HealthMultiplier = 1f;
        public float SpeedMultiplier = 1f;
        public float DamageMultiplier = 1f;
        public int RecommendedPower;
    }
}
