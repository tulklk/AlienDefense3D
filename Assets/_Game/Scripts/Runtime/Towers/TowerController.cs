using System;
using AlienDefense.Combat;
using AlienDefense.Core;
using AlienDefense.Enemies;
using AlienDefense.Vfx;
using UnityEngine;

namespace AlienDefense.Towers
{
    /// <summary>Wires targeting, attack, and visual for one tower instance and applies its per-level stats.</summary>
    public sealed class TowerController : MonoBehaviour
    {
        [SerializeField]
        private TowerTargeting _targeting;

        [SerializeField]
        private TowerAttackController _attack;

        [SerializeField]
        private TowerVisual _visual;

        [SerializeField]
        [Tooltip("Optional.")]
        private RangeIndicator _rangeIndicator;

        [SerializeField]
        [Tooltip("Optional. Swaps the model per in-level phase (level 1/2/3 -> Phase 1/2/3). Visual only.")]
        private TowerPhaseVisualController _phaseVisuals;

        private bool _animateNextPhase;

        private TowerDefinition _definition;
        private GameFlowController _gameFlow;
        private bool _isInitialized;

        public TowerDefinition Definition => _definition;
        public int CurrentLevelIndex { get; private set; }
        public int CurrentLevelNumber => CurrentLevelIndex + 1;
        public bool IsMaxLevel => _definition != null && CurrentLevelIndex >= _definition.LevelCount - 1;
        public TowerStats CurrentStats { get; private set; }
        public int TotalInvestedResource { get; private set; }
        public bool IsSold { get; private set; }
        public object BuildNodeOwner { get; private set; }

        public event Action<int> LevelChanged;

        private void Awake()
        {
            if (_targeting == null || _attack == null || _visual == null)
            {
                Debug.LogError("[TowerController] TowerTargeting, TowerAttackController, and TowerVisual must all be assigned.", this);
                enabled = false;
            }

            if (_phaseVisuals == null)
            {
                TryGetComponent(out _phaseVisuals);
            }
        }

        /// <summary>Optional: the phase model swapper (null for towers without one).</summary>
        public TowerPhaseVisualController PhaseVisuals => _phaseVisuals;

        /// <param name="startingLevelIndex">0 = build at Level 1 as always. A caller may pass a tower's saved
        /// permanent meta-upgrade level (TowerMetaUpgradeService/PlayerProfileService.GetTowerUpgradeLevel) so a
        /// permanently-upgraded tower type starts higher on its own TowerDefinition._levels curve — no separate
        /// stat-multiplier system needed. Clamped to a valid index regardless of what's passed in.</param>
        public void Initialize(TowerDefinition definition, EnemyRegistry enemyRegistry, ProjectileFactory projectileFactory, AreaDamageResolver areaDamageResolver, GameFlowController gameFlow, int startingLevelIndex = 0)
        {
            if (_gameFlow != null)
            {
                _gameFlow.GameStateChanged -= HandleGameStateChanged;
            }

            _definition = definition;
            _gameFlow = gameFlow;
            TotalInvestedResource = 0;
            IsSold = false;

            int clampedStartIndex = Mathf.Clamp(startingLevelIndex, 0, definition.LevelCount - 1);

            // Before anything reads muzzles or the turret pivot: they belong to the active phase model.
            _animateNextPhase = false;
            _phaseVisuals?.Initialize(definition);

            ITargetingStrategy targetingStrategy = TargetingStrategyFactory.Create(definition.DefaultTargetingMode);
            (_attackStrategy as IDisposable)?.Dispose();
            _mechanicContext = null;
            if (definition.HasMechanics)
            {
                _mechanicContext = new TowerMechanicContext
                {
                    Definition = definition,
                    Mechanics = definition.Mechanics,
                    Tower = gameObject,
                    Enemies = enemyRegistry,
                    Projectiles = projectileFactory,
                    Area = areaDamageResolver,
                    Visuals = GetComponent<TowerMechanicVfx>(),
                    PermanentLevelIndex = _permanentLevelIndex,
                };
            }

            IAttackStrategy attackStrategy = AttackStrategyFactory.Create(definition, projectileFactory, areaDamageResolver, _mechanicContext);
            _attackStrategy = attackStrategy;
            _attack.SetDamageType(definition.HasMechanics ? definition.Mechanics.DamageType : DamageType.Physical);

            _targeting.Initialize(enemyRegistry, targetingStrategy, definition.GetLevel(clampedStartIndex).Range);
            _attack.Initialize(attackStrategy, gameObject);

            _isInitialized = true;
            ApplyLevel(clampedStartIndex);

            if (_gameFlow != null)
            {
                _gameFlow.GameStateChanged += HandleGameStateChanged;
                _attack.SetAttackEnabled(_gameFlow.CurrentState == GameState.PlayingWave);
            }
        }

        public void SetBuildNodeOwner(object owner)
        {
            BuildNodeOwner = owner;
        }

        /// <summary>Optional. Wires the muzzle flash VFX played on every successful attack.</summary>
        public void SetMuzzleVfx(VfxService vfxService, VfxDefinition muzzleVfx)
        {
            _attack.SetMuzzleVfx(vfxService, muzzleVfx);
            _attack.SetMuzzleVfxByTier(_definition != null ? _definition.MuzzleVfxByPhase : null);
            _attack.SetVisualTier(_definition != null ? _definition.GetPhaseForLevel(CurrentLevelIndex) : 1);
            _phaseVisuals?.SetVfxService(vfxService);
            if (_mechanicContext != null)
            {
                _mechanicContext.Vfx = vfxService;
            }
        }

        private IAttackStrategy _attackStrategy;
        private TowerMechanicContext _mechanicContext;
        private int _permanentLevelIndex;

        /// <summary>0-based permanent (Defense tab) level of this tower type. Mechanic towers turn it into mastery:
        /// range at Lv4/7/10, attack speed at Lv3/6/9 and the Lv5 / Lv10 perks. Classic towers ignore it (their
        /// permanent level only multiplies damage, see SetPermanentDamageMultiplier).</summary>
        public void SetPermanentLevel(int levelIndex)
        {
            _permanentLevelIndex = Mathf.Max(0, levelIndex);
            if (_mechanicContext == null)
            {
                return;
            }

            _mechanicContext.PermanentLevelIndex = _permanentLevelIndex;
            (_attackStrategy as IMechanicRefresh)?.Refresh();
            if (_isInitialized)
            {
                ApplyLevel(CurrentLevelIndex);
            }
        }

        public int PermanentLevelIndex => _permanentLevelIndex;

        private float _permanentDamageMultiplier = 1f;

        /// <summary>Optional. Shot damage multiplier from the tower type's permanent (Defense tab) level; applied on
        /// top of whatever in-level level the tower has. CurrentStats keeps the in-level numbers.</summary>
        public void SetPermanentDamageMultiplier(float multiplier)
        {
            _permanentDamageMultiplier = Mathf.Max(0.01f, multiplier);
            if (_isInitialized)
            {
                _attack.ApplyStats(CurrentStats.Damage * _permanentDamageMultiplier, CurrentStats.AttacksPerSecond);
            }
        }

        /// <summary>Optional. Critical-hit chance and damage multiplier for this tower (see DefenseMetaConfig).</summary>
        public void SetCritical(float chance, float damageMultiplier)
        {
            // A mechanic tower may have its own chance (Quantum 15%, Singularity 4%...); crit damage stays global.
            float own = _definition != null && _definition.HasMechanics ? _definition.Mechanics.CritChance : -1f;
            _attack.SetCritical(own >= 0f ? own : chance, damageMultiplier);
        }

        /// <summary>Applies the next level in sequence. Intended callers: TowerUpgradeService and
        /// EnergyTowerTransactionService (the in-level upgrade paths).</summary>
        public bool TryApplyNextLevel()
        {
            bool phased = _phaseVisuals != null && _phaseVisuals.HasPhases;
            _animateNextPhase = phased;
            bool applied = ApplyLevel(CurrentLevelIndex + 1);
            _animateNextPhase = false;
            if (!applied)
            {
                return false;
            }

            if (phased)
            {
                return true; // the phase transition plays its own sweep, burst and label
            }

            // Same bottom-up reveal as when the tower is bought. Visual only - the new level's stats are already
            // live and the tower keeps targeting and firing through it.
            if (TryGetComponent(out TowerConstructionVFX construction))
            {
                construction.PlayConstruction();
            }

            return true;
        }

        /// <summary>Adds to the running total spent on this tower (build cost + paid upgrades). Intended callers: BuildService, TowerUpgradeService.</summary>
        public void RegisterInvestment(int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            TotalInvestedResource += amount;
        }

        /// <summary>Marks this tower as sold, stopping targeting/attack immediately. Intended caller: TowerSellService only.</summary>
        public void MarkSold()
        {
            IsSold = true;
        }

        public void ShowRangeIndicator()
        {
            if (_rangeIndicator != null)
            {
                _rangeIndicator.Show(CurrentStats.Range);
            }
        }

        public void HideRangeIndicator()
        {
            if (_rangeIndicator != null)
            {
                _rangeIndicator.Hide();
            }
        }

        public bool ApplyLevel(int levelIndex)
        {
            if (!_isInitialized)
            {
                Debug.LogWarning("[TowerController] ApplyLevel called before Initialize.", this);
                return false;
            }

            if (levelIndex < 0 || levelIndex >= _definition.LevelCount)
            {
                Debug.LogWarning($"[TowerController] Invalid level index {levelIndex}.", this);
                return false;
            }

            TowerLevelData level = _definition.GetLevel(levelIndex);
            CurrentLevelIndex = levelIndex;
            CurrentStats = TowerStats.FromLevel(level);
            if (_mechanicContext != null)
            {
                TowerMechanics mechanics = _definition.Mechanics;
                CurrentStats = new TowerStats(CurrentStats.Damage,
                    CurrentStats.Range * mechanics.GetRangeMultiplier(_permanentLevelIndex),
                    CurrentStats.AttacksPerSecond * mechanics.GetAttackSpeedMultiplier(_permanentLevelIndex),
                    CurrentStats.TurretRotationSpeed);
                _mechanicContext.Range = CurrentStats.Range;
            }

            _targeting.SetRange(CurrentStats.Range);
            _attack.ApplyStats(CurrentStats.Damage * _permanentDamageMultiplier, CurrentStats.AttacksPerSecond);
            _attack.SetActiveMuzzleCount(level.ActiveMuzzles);
            _visual.SetRotationSpeed(CurrentStats.TurretRotationSpeed);

            // Visual phase follows the level; only an actual upgrade animates (build / re-apply snap).
            int phase = _definition.GetPhaseForLevel(levelIndex);
            _phaseVisuals?.SetPhase(phase, _animateNextPhase);
            // ...and so do the attack visuals (muzzle flash, hit size, accent layer). Visual only.
            _attack.SetVisualTier(phase);
            if (_mechanicContext != null)
            {
                _mechanicContext.VisualTier = Mathf.Clamp(phase, 1, 3);
            }

            if (_rangeIndicator != null)
            {
                _rangeIndicator.SetRange(CurrentStats.Range);
            }

            LevelChanged?.Invoke(levelIndex);
            return true;
        }

        private void Update()
        {
            if (!_isInitialized || IsSold)
            {
                return;
            }

            float deltaTime = Time.deltaTime;
            _targeting.Tick(deltaTime);
            _attack.Tick(deltaTime, _targeting.CurrentTarget);
            _visual.Tick(deltaTime, _targeting.CurrentTarget);
        }

        private void HandleGameStateChanged(GameState previous, GameState current)
        {
            _attack.SetAttackEnabled(current == GameState.PlayingWave);
        }

        private void OnDestroy()
        {
            (_attackStrategy as IDisposable)?.Dispose();
            if (_gameFlow != null)
            {
                _gameFlow.GameStateChanged -= HandleGameStateChanged;
            }
        }
    }
}
