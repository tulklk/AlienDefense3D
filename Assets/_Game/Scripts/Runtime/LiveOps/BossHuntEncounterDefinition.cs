using System;
using AlienDefense.Enemies;
using AlienDefense.Waves;
using UnityEngine;

namespace AlienDefense.LiveOps
{
    public enum BossAttackKind
    {
        /// <summary>The boss calls a pack of enemies onto the road (Count x Enemy).</summary>
        SummonPack = 0,

        /// <summary>The boss takes only Amount % damage for Duration seconds (a visible shield window).</summary>
        ShieldPulse = 1,

        /// <summary>Charged strike on the base: Amount damage, reduced by every minion of the last pack already defeated
        /// (the defensive objective: clear the pack before the strike lands).</summary>
        BaseStrike = 2,

        /// <summary>Every later attack of this phase comes faster (interval x Amount %).</summary>
        Enrage = 3
    }

    /// <summary>One telegraphed boss attack: announced TelegraphSeconds before it happens, then repeated every Interval.</summary>
    [Serializable]
    public sealed class BossAttack
    {
        public BossAttackKind Kind;
        [Min(1f)] public float Interval = 18f;
        [Min(0f)] public float FirstDelay = 8f;
        [Min(0f)] public float TelegraphSeconds = 3f;
        public EnemyDefinition Enemy;
        [Min(0)] public int Count = 4;
        [Tooltip("ShieldPulse: % damage taken (40 = takes 40 %). BaseStrike: base damage. Enrage: interval % (70 = 30 % faster).")]
        [Min(0)] public int Amount = 40;
        [Min(0f)] public float Duration = 5f;
        public string TelegraphKey;
        public string Telegraph = "THE BOSS IS CHARGING!";
    }

    /// <summary>A boss phase starts when the boss health falls to HealthPercent or below (100 = from the start).</summary>
    [Serializable]
    public sealed class BossHuntPhase
    {
        [Range(1, 100)] public int HealthPercent = 100;
        public string TitleKey;
        public string Title = "PHASE 1";
        public BossAttack[] Attacks = Array.Empty<BossAttack>();
    }

    [Serializable]
    public sealed class BossHuntTier
    {
        public ModeDifficulty Difficulty;
        [Min(0.1f)] public float BossHealthMultiplier = 1f;
        [Min(0.1f)] public float EnemyHealthMultiplier = 1f;
        [Min(0.25f)] public float AttackIntervalMultiplier = 1f;
        public int RecommendedPower;
    }

    /// <summary>Reusable boss encounter for Boss Hunt (and later Clan Boss): which boss, its escort formation (borrowed from a
    /// campaign encounter), a short warm-up, telegraphed attack phases and difficulty tiers. Played on the normal combat engine:
    /// WaveController spawns the boss through BossEncounterDefinition, BossHuntDirector drives the attacks.</summary>
    [CreateAssetMenu(fileName = "BossHunt", menuName = "AlienDefense/LiveOps/Boss Hunt Encounter")]
    public sealed class BossHuntEncounterDefinition : ScriptableObject
    {
        [SerializeField] private string _bossId = "boss_overlord";
        [SerializeField] private string _titleKey;
        [SerializeField] private string _title = "ALIEN OVERLORD";
        [SerializeField] private EnemyDefinition _boss;
        [SerializeField, Tooltip("Formation + escorts copied from this campaign encounter (never modified).")]
        private BossEncounterDefinition _formationTemplate;
        [SerializeField] private EnemySpawnEntry[] _escorts = Array.Empty<EnemySpawnEntry>();
        [SerializeField, Min(0)] private int _warmupWaves = 2;
        [SerializeField] private EndlessWaveTemplate _warmup = new EndlessWaveTemplate();
        [SerializeField, Min(30f)] private float _timeLimitSeconds = 300f;
        [SerializeField] private BossHuntPhase[] _phases = Array.Empty<BossHuntPhase>();
        [SerializeField] private BossHuntTier[] _tiers = Array.Empty<BossHuntTier>();
        [SerializeField] private Sprite _portrait;

        public string BossId => _bossId;
        public string TitleKey => _titleKey;
        public string Title => _title;
        public EnemyDefinition Boss => _boss;
        public BossEncounterDefinition FormationTemplate => _formationTemplate;
        public EnemySpawnEntry[] Escorts => _escorts;
        public int WarmupWaves => _warmupWaves;
        public EndlessWaveTemplate Warmup => _warmup;
        public float TimeLimitSeconds => _timeLimitSeconds;
        public BossHuntPhase[] Phases => _phases ?? Array.Empty<BossHuntPhase>();
        public Sprite Portrait => _portrait;
        public bool IsValid => _boss != null;

        public BossHuntTier TierFor(ModeDifficulty difficulty)
        {
            if (_tiers != null)
            {
                foreach (BossHuntTier t in _tiers) if (t != null && t.Difficulty == difficulty) return t;
                if (_tiers.Length > 0 && _tiers[0] != null) return _tiers[0];
            }

            return new BossHuntTier();
        }

        public bool HasTier(ModeDifficulty difficulty)
        {
            if (_tiers == null) return difficulty == ModeDifficulty.Normal;
            foreach (BossHuntTier t in _tiers) if (t != null && t.Difficulty == difficulty) return true;
            return false;
        }

        /// <summary>Configuration problems (empty = valid). Used by the LiveOps validator and at runtime before a battle.</summary>
        public string Validate()
        {
            if (_boss == null) return name + ": no boss";
            if (_phases == null || _phases.Length == 0) return name + ": no phases";
            int previous = 101;
            foreach (BossHuntPhase p in _phases)
            {
                if (p == null) return name + ": null phase";
                if (p.HealthPercent >= previous) return name + ": phases must go from high to low health";
                previous = p.HealthPercent;
                foreach (BossAttack a in p.Attacks ?? Array.Empty<BossAttack>())
                {
                    if (a == null) return name + ": null attack";
                    if (a.Kind == BossAttackKind.SummonPack && (a.Enemy == null || a.Count <= 0)) return name + ": summon without enemy";
                    if (a.Kind == BossAttackKind.SummonPack && a.Count > 12) return name + ": summon pack larger than 12";
                }
            }

            if (_warmupWaves > 0 && (_warmup == null || !_warmup.IsValid)) return name + ": warm-up waves without a valid template";
            return string.Empty;
        }
    }
}
