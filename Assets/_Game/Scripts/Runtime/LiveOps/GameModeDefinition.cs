using System;
using UnityEngine;

namespace AlienDefense.LiveOps
{
    /// <summary>Local, data-driven description of one game mode: which campaign map it is played on, where its waves come from,
    /// its boss, tower rules, victory / failure rules and presentation. Only LOCAL asset references and safe defaults live here;
    /// everything that decides eligibility or rewards (schedule, attempts, energy cost, reward tables, approved modifiers) is
    /// pinned by the server in the BattleTicket and validated again when the battle finishes.</summary>
    [CreateAssetMenu(fileName = "GameMode", menuName = "AlienDefense/LiveOps/Game Mode Definition")]
    public sealed class GameModeDefinition : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField] private string _modeId = "endless_survival";
        [SerializeField] private GameModeKind _kind = GameModeKind.EndlessSurvival;
        [SerializeField, Min(1)] private int _configurationVersion = 1;
        [SerializeField] private string _titleKey;
        [SerializeField] private string _title = "ENDLESS SURVIVAL";
        [SerializeField] private string _descriptionKey;
        [SerializeField, TextArea] private string _description = "Hold the line against endless zombie waves.";
        [SerializeField] private string[] _ruleKeys = Array.Empty<string>();
        [SerializeField] private string[] _rules = Array.Empty<string>();

        [Header("Map + waves")]
        [SerializeField, Tooltip("Campaign level id whose scene and LevelDefinition this mode is played on.")]
        private string _mapLevelId = "level_01";
        [SerializeField] private ModeWaveSource _waveSource = ModeWaveSource.Generated;
        [SerializeField] private EndlessWaveTemplate _waves = new EndlessWaveTemplate();
        [SerializeField, Tooltip("Optional. Boss Hunt encounter (BossHunt modes, or a closing boss for others).")]
        private BossHuntEncounterDefinition _bossHunt;

        [Header("Victory / failure")]
        [SerializeField] private ModeVictoryCondition _victory = ModeVictoryCondition.SurviveWaves;
        [SerializeField, Min(0), Tooltip("SurviveWaves / generated: waves to win. 0 = the template's MaxWaves.")]
        private int _targetWaves;
        [SerializeField, Min(0f), Tooltip("0 = no time limit. SurviveTime: reaching it wins; otherwise reaching it fails.")]
        private float _timeLimitSeconds;

        [Header("Battle rules")]
        [SerializeField, Tooltip("-1 = the map's starting energy.")] private int _startingResource = -1;
        [SerializeField, Min(0.1f)] private float _healthMultiplier = 1f;
        [SerializeField, Min(0.5f)] private float _speedMultiplier = 1f;
        [SerializeField, Min(0.1f)] private float _damageMultiplier = 1f;
        [SerializeField, Tooltip("Empty = every unlocked tower. Otherwise only these tower ids can be built.")]
        private string[] _allowedTowerIds = Array.Empty<string>();
        [SerializeField, Min(0), Tooltip("0 = unlimited towers.")] private int _maxTowers;
        [SerializeField, Min(0), Tooltip("0 = unlimited. 1 = no upgrades, 2 = one upgrade...")] private int _maxTowerLevel;
        [SerializeField] private CosmicObjective[] _objectives = Array.Empty<CosmicObjective>();
        [SerializeField] private ModeDifficultyTier[] _difficulties = Array.Empty<ModeDifficultyTier>();

        [Header("Defaults shown before the server answers (never authoritative)")]
        [SerializeField, Min(0)] private int _defaultEnergyCost = 5;
        [SerializeField, Min(0)] private int _defaultAttemptsPerDay = 3;
        [SerializeField, Min(1)] private int _minPlayerLevel = 1;
        [SerializeField, Tooltip("Campaign level that must be completed first (empty = none).")]
        private string _requiredLevelId;
        [SerializeField] private string _leaderboardId;

        [Header("Presentation")]
        [SerializeField] private Sprite _cardArt;
        [SerializeField] private Sprite _icon;
        [SerializeField] private Color _accent = new Color(0.36f, 0.85f, 1f, 1f);

        public string ModeId => _modeId;
        public GameModeKind Kind => _kind;
        public int ConfigurationVersion => _configurationVersion;
        public string TitleKey => _titleKey;
        public string Title => _title;
        public string DescriptionKey => _descriptionKey;
        public string Description => _description;
        public string[] RuleKeys => _ruleKeys ?? Array.Empty<string>();
        public string[] Rules => _rules ?? Array.Empty<string>();
        public string MapLevelId => _mapLevelId;
        public ModeWaveSource WaveSource => _waveSource;
        public EndlessWaveTemplate Waves => _waves;
        public BossHuntEncounterDefinition BossHunt => _bossHunt;
        public ModeVictoryCondition Victory => _victory;
        public int TargetWaves => _targetWaves > 0 ? Mathf.Min(_targetWaves, EndlessWaveTemplate.MaxWavesCap) : (_waves != null ? _waves.MaxWaves : 0);
        public float TimeLimitSeconds => _timeLimitSeconds;
        public int StartingResource => _startingResource;
        public float HealthMultiplier => _healthMultiplier;
        public float SpeedMultiplier => _speedMultiplier;
        public float DamageMultiplier => _damageMultiplier;
        public string[] AllowedTowerIds => _allowedTowerIds ?? Array.Empty<string>();
        public int MaxTowers => _maxTowers;
        public int MaxTowerLevel => _maxTowerLevel;
        public CosmicObjective[] Objectives => _objectives ?? Array.Empty<CosmicObjective>();
        public int DefaultEnergyCost => _defaultEnergyCost;
        public int DefaultAttemptsPerDay => _defaultAttemptsPerDay;
        public int MinPlayerLevel => _minPlayerLevel;
        public string RequiredLevelId => _requiredLevelId;
        public string LeaderboardId => _leaderboardId;
        public Sprite CardArt => _cardArt;
        public Sprite Icon => _icon;
        public Color Accent => _accent;

        public ModeDifficultyTier DifficultyFor(ModeDifficulty difficulty)
        {
            if (_difficulties != null)
            {
                foreach (ModeDifficultyTier t in _difficulties) if (t != null && t.Difficulty == difficulty) return t;
            }

            return new ModeDifficultyTier { Difficulty = difficulty };
        }

        public bool SupportsDifficulty(ModeDifficulty difficulty)
        {
            if (difficulty == ModeDifficulty.Normal) return true;
            if (_bossHunt != null) return _bossHunt.HasTier(difficulty);
            if (_difficulties == null) return false;
            foreach (ModeDifficultyTier t in _difficulties) if (t != null && t.Difficulty == difficulty) return true;
            return false;
        }

        /// <summary>Configuration problems (empty string = valid). A mode with a problem is never offered as playable.</summary>
        public string Validate(Func<string, bool> levelExists)
        {
            if (string.IsNullOrWhiteSpace(_modeId)) return name + ": empty mode id";
            if (string.IsNullOrWhiteSpace(_mapLevelId) || (levelExists != null && !levelExists(_mapLevelId))) return _modeId + ": map level '" + _mapLevelId + "' not in the campaign catalog";
            if (_kind == GameModeKind.Campaign) return _modeId + ": Campaign is not a LiveOps mode";
            if (_waveSource == ModeWaveSource.Generated && (_waves == null || !_waves.IsValid) && _kind != GameModeKind.BossHunt && _kind != GameModeKind.ClanBoss)
                return _modeId + ": generated waves need a valid template (pool with a wave-1 enemy)";
            if (_kind == GameModeKind.BossHunt || _kind == GameModeKind.ClanBoss)
            {
                if (_bossHunt == null) return _modeId + ": Boss Hunt without an encounter";
                string boss = _bossHunt.Validate();
                if (boss.Length > 0) return _modeId + ": " + boss;
            }

            if (_victory == ModeVictoryCondition.SurviveTime && _timeLimitSeconds <= 0f) return _modeId + ": SurviveTime needs a time limit";
            if (_victory == ModeVictoryCondition.DefeatBoss && _bossHunt == null) return _modeId + ": DefeatBoss needs a boss encounter";
            if (_kind == GameModeKind.CosmicTreasure && (_objectives == null || _objectives.Length == 0)) return _modeId + ": Cosmic Treasure without objectives";
            if (_objectives != null)
            {
                for (int i = 0; i < _objectives.Length; i++)
                {
                    if (_objectives[i] == null || string.IsNullOrEmpty(_objectives[i].Id)) return _modeId + ": objective " + i + " without id";
                    if (_objectives[i].Target <= 0) return _modeId + ": objective " + _objectives[i].Id + " target must be > 0";
                }
            }

            return string.Empty;
        }
    }
}
