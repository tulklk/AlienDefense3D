using System.Collections.Generic;
using AlienDefense.Audio;
using AlienDefense.Base;
using AlienDefense.Base.Headquarters;
using AlienDefense.Building;
using AlienDefense.Combat;
using AlienDefense.Common;
using AlienDefense.Data;
using AlienDefense.DebugTools;
using AlienDefense.Economy;
using AlienDefense.Enemies;
using AlienDefense.Environment;
using AlienDefense.Level;
using AlienDefense.Pickups;
using AlienDefense.Player;
using AlienDefense.Progression;
using AlienDefense.Meta;
using AlienDefense.Save;
using AlienDefense.Settings;
using AlienDefense.Towers;
using AlienDefense.UI;
using AlienDefense.Vfx;
using AlienDefense.Waves;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AlienDefense.Core
{
    /// <summary>Wires up a level's pure C# services from its LevelDefinition and Scene objects. Which LevelDefinition
    /// to use is resolved from LevelLaunchContext (set by Level Selection) once ApplicationServices arrive; the
    /// serialized field below is an Editor-only fallback for pressing Play directly on this scene.</summary>
    public sealed class LevelCompositionRoot : MonoBehaviour, IApplicationServicesReceiver
    {
        [SerializeField]
        [Tooltip("Editor-only fallback used when this scene is played directly, with no LevelLaunchContext selection (e.g. no Bootstrap/MainMenu/LevelSelection run first). Ignored in release builds.")]
        private LevelDefinition _developmentLevelDefinition;

        [SerializeField]
        [Tooltip("Optional (not present until Phase 2's Player is in the scene).")]
        private PlayerController _player;

        [SerializeField]
        [Tooltip("Optional. The UFO's continuous multi-enemy tractor beam.")]
        private UFOTractorBeamController _tractorBeamController;

        [SerializeField]
        [Tooltip("Optional. Level-start takeoff cinematic from landing pad to sky start.")]
        private UFOFlightIntro _ufoFlightIntro;

        [SerializeField]
        [Tooltip("Optional. The big 3-2-1 played after the UFO intro (or right away when the intro is skipped). " +
            "Combat - the first spawn and the boss timer - starts only when it finishes, and it replaces the first " +
            "wave's preparation delay. Without it the level starts as before.")]
        private LevelStartCountdown _levelStartCountdown;

        private bool _startSequenceTriggered;

        [SerializeField]
        [Tooltip("Optional.")]
        private UFOTractorBeamVisual _tractorBeamVisual;

        [SerializeField]
        [Tooltip("Optional. Exactly the 5 fixed skills (Radius/Speed/Missile/Capacity/Magnet) offered on level-up.")]
        private SkillDefinition[] _skillCatalog;

        [SerializeField]
        [Tooltip("Optional. Reused for the Missile skill's auto-fired shot (only its speed/lifetime/hit-distance/VFX - damage comes from the current rank instead).")]
        private ProjectileDefinition _missileProjectileDefinition;

        [SerializeField]
        [Tooltip("Optional.")]
        private PlayerSkillEffectApplier _playerSkillEffectApplier;

        [SerializeField]
        [Tooltip("Optional.")]
        private PlayerMissileController _playerMissileController;

        [SerializeField]
        [Tooltip("Optional. The 'pick 1 of 3' level-up popup.")]
        private SkillChoicePresenter _skillChoicePresenter;

        [SerializeField]
        [Tooltip("Optional. Also receives PlayerLevelProgression once it exists (see Initialize's 2nd call) - its own WaveController wiring still happens in its own Awake.")]
        private WaveHUDPresenter _waveHUDPresenter;

        [SerializeField]
        [Tooltip("Optional. Dedicated looping AudioSource for the beam hum; never shared with music.")]
        private AudioSource _tractorBeamLoopSource;

        [SerializeField]
        private AudioClip _tractorBeamLoopClip;

        [SerializeField]
        private AudioClip _tractorBeamCaptureClip;

        [SerializeField]
        private Transform _enemyRuntimeParent;

        [SerializeField]
        [Tooltip("Optional. Enables the Energy Pickup loop (Tower kill → drop → UFO collects → Wallet/XP). " +
            "Both must be set for it to activate; either left empty means Defeated kills simply grant no Energy Pickup.")]
        private EnergyPickupController _energyPickupPrefab;

        [SerializeField]
        [Tooltip("Optional. Pooled EnergyPickup instances are parented here.")]
        private Transform _energyPickupRuntimeParent;

        [SerializeField, Min(1)]
        private int _energyPickupPoolDefaultCapacity = 16;

        [SerializeField, Min(1)]
        private int _energyPickupPoolMaxSize = 64;

        [SerializeField]
        [Tooltip("Optional. Keeps loose Energy cubes scattered around the map and along the zombie road for the " +
            "player to collect. Leave empty for a level with no ambient Energy - kills still drop their own.")]
        private EnergyScatterSpawner _energyScatterSpawner;

        [SerializeField]
        [Tooltip("Optional. The road the Energy scatter strings cubes along. Leave empty to scatter over open " +
            "ground only.")]
        private EnemyPath3D _energyScatterPath;

        [SerializeField]
        [Tooltip("Optional. Bounds the Energy scatter's open-ground placement. Leave empty to place along the " +
            "road only.")]
        private LevelBounds _energyScatterBounds;

        [SerializeField]
        [Tooltip("Every TractorAbsorbableProp already placed in the scene is collected once here at level start " +
            "— see TractorAbsorbablePropRegistry's doc comment for why. Uncheck to disable Environment Prop " +
            "absorption entirely for this level.")]
        private bool _environmentPropAbsorptionEnabled = true;

        [SerializeField]
        private Transform _projectileRuntimeParent;

        [SerializeField]
        private Transform _cameraTransform;

        [SerializeField]
        [Tooltip("Optional.")]
        private EnemyDebugSpawner _debugSpawner;

        [SerializeField]
        private WaveController _waveController;

        [SerializeField]
        [Tooltip("Optional.")]
        private WaveDebugControls _waveDebugControls;

        [SerializeField]
        [Tooltip("Optional. Shown only while a Boss is alive.")]
        private BossHealthBarPresenter _bossHealthBarPresenter;

        [SerializeField]
        [Tooltip("Optional. \"Base under attack!\" text + red screen-edge pulse while enemies are near the base.")]
        private BaseThreatWarningPresenter _baseThreatWarningPresenter;

        [SerializeField]
        [Tooltip("Optional. Level-specific mechanics (components implementing ILevelMechanic, e.g. Level 05's current " +
            "surges / pressure stations / multi-lane alert). Each gets the shared services once the waves are set up.")]
        private MonoBehaviour[] _levelMechanics = System.Array.Empty<MonoBehaviour>();

        [SerializeField]
        [Tooltip("Optional. The UFO Base headquarters model (visual only): its warning lights blink when the base takes " +
            "damage. Assigned by AlienDefense/Setup/47. Apply UFO Base HQ To Levels.")]
        private BaseHeadquartersView _baseHeadquarters;

        [SerializeField]
        [Tooltip("Optional. Plays the boss introduction cinematic for a LevelDefinition with a Boss Encounter. " +
            "Without it the boss group is released the moment it spawns.")]
        private BossIntroController _bossIntroController;

        [SerializeField]
        [Tooltip("Optional. Plays the finishing cinematic (camera orbit, UFO celebration, boss explosion) between " +
            "the last enemy dying and the Victory state. Without it the win is reported immediately, as before.")]
        private VictoryCinematicController _victoryCinematic;

        [SerializeField]
        [Tooltip("Optional (Phase 6, before the Building system exists).")]
        private Transform _towerRuntimeParent;

        [SerializeField]
        [Tooltip("Optional.")]
        private TowerDebugSpawner _towerDebugSpawner;

        [SerializeField]
        [Tooltip("Optional (Phase 7, before the Building system exists).")]
        private WorldSelectionController _worldSelectionController;

        [SerializeField]
        [Tooltip("Optional.")]
        private BuildBarPresenter _buildBarPresenter;

        [SerializeField]
        [Tooltip("Optional.")]
        private BuildNodeVisualCoordinator _buildNodeVisualCoordinator;

        [SerializeField]
        [Tooltip("Optional. Flying the Player onto a BuildNode and holding position for a few seconds builds/upgrades it via Energy Ball, see EnergyTowerTransactionService.")]
        private PlayerBuildNodeProximityController _playerBuildNodeProximity;

        [SerializeField]
        [Tooltip("Optional. The 'Choose Tower' popup opened by _playerBuildNodeProximity after a successful build channel.")]
        private TowerChoicePresenter _towerChoicePresenter;

        /// <summary>The permanent (Defense tab) tower levels - read by the tower factory and the Choose Tower cards.</summary>
        private TowerMetaUpgradeService _towerMetaUpgrades;

        [SerializeField]
        [Tooltip("Optional. Every buildable TowerDefinition - offered by _towerChoicePresenter.")]
        private TowerDefinition[] _towerCatalog;

        [SerializeField]
        [Tooltip("Optional (Phase 8, before Selection/Upgrade/Sell exist).")]
        private TowerDetailsPresenter _towerDetailsPresenter;

        [SerializeField]
        [Tooltip("Optional (Phase 9, before the Game HUD exists).")]
        private GameHUDPresenter _gameHUDPresenter;

        [SerializeField]
        [Tooltip("Optional (Phase 9, before Pause/Victory/Defeat panels exist).")]
        private GameStateUIController _gameStateUIController;

        [SerializeField]
        [Tooltip("Optional (Phase 10, before the Vfx system exists). Pooled VFX instances are parented here.")]
        private Transform _vfxRuntimeParent;

        [SerializeField]
        [Tooltip("Optional. Played at the tower's position when a build finishes.")]
        private VfxDefinition _buildVfxDefinition;

        [SerializeField]
        [Tooltip("Optional. Played at the tower's position when an upgrade finishes.")]
        private VfxDefinition _upgradeVfxDefinition;

        [SerializeField]
        [Tooltip("Optional. Played at the tower's position when it is sold.")]
        private VfxDefinition _sellVfxDefinition;

        [SerializeField]
        [Tooltip("Optional (Phase 10, before the Audio system exists).")]
        private AudioService _audioService;

        [SerializeField]
        [Tooltip("Optional SFX clips. Any left empty simply stay silent.")]
        private AudioClip _buildClip;

        [SerializeField]
        private AudioClip _upgradeClip;

        [SerializeField]
        private AudioClip _sellClip;

        [SerializeField]
        private AudioClip _waveStartClip;

        [SerializeField]
        private AudioClip _victoryClip;

        [SerializeField]
        private AudioClip _defeatClip;

        private EnemyPoolRegistry _enemyPoolRegistry;
        private ProjectilePoolRegistry _projectilePoolRegistry;
        private VfxPoolRegistry _vfxPoolRegistry;
        private BuildLifecycleVfxController _buildLifecycleVfx;
        private GameplayAudioController _gameplayAudio;
        private TractorBeamAudioController _tractorBeamAudio;
        private BattleAudioDirector _battleAudio;
        private ApplicationServices _applicationServices;
        private LevelDefinition _resolvedLevelDefinition;
        private string _resolvedLevelId;

        // Phase 4: set when the level runs a game mode (Event Center ticket). Null = the campaign, unchanged.
        private AlienDefense.LiveOps.GameModeRuntime _modeRuntime;
        private AlienDefense.UI.LiveOps.ModeResultPanelView _modeResult;
        private bool _modeLaunchFailed;

        /// <summary>The running game mode, or null for a campaign battle.</summary>
        public AlienDefense.LiveOps.GameModeRuntime ModeRuntime => _modeRuntime;

        /// <summary>New for every play-through (a restart reloads the scene and builds a new root), so the victory
        /// payout can be recorded as a one-off transaction.</summary>
        private string _runId;
        private bool _victoryRewardsGranted;
        private bool _defeatResultShown;

        private EnergyPickupPool _energyPickupPool;
        private EnergyPickupRegistry _energyPickupRegistry;
        private EnergyPickupFactory _energyPickupSpawner;
        private EnergyDropService _energyDropService;
        private TractorAbsorbablePropRegistry _environmentPropRegistry;

        public GameFlowController GameFlow { get; private set; }
        public GameSpeedController GameSpeed { get; private set; }
        public EconomyService Economy { get; private set; }
        public BaseHealthService BaseHealth { get; private set; }
        public EnemyRegistry Enemies { get; private set; }
        public EnemyFactory EnemySpawner { get; private set; }

        /// <summary>Separate from Economy (which still funds Tower build/upgrade). Increases ONLY through
        /// EnergyCollection — see AlienDefense.Enemies.EnemyResolutionPolicy for the full reward rule.</summary>
        public EnergyWalletService EnergyWallet { get; private set; }

        public PlayerLevelProgressionService PlayerLevelProgression { get; private set; }
        public EnergyCollectionService EnergyCollection { get; private set; }
        public PlayerSkillService PlayerSkills { get; private set; }

        /// <summary>Per-match damage totals behind the pause panel's damage leaders.</summary>
        public CombatStatsService CombatStats { get; private set; }

        /// <summary>The same totals as display rows (icons, stars), shared by the pause and result panels.</summary>
        public BattleDamageReport DamageReport { get; private set; }

        /// <summary>Read-only load counters for the development performance monitor (RuntimePerformanceMonitor).
        /// Nothing in gameplay reads them, and they allocate nothing.</summary>
        /// <summary>True while the finishing cinematic is on screen (development performance monitor phase split).</summary>
        public bool VictoryCinematicIsPlaying => _victoryCinematic != null && _victoryCinematic.IsPlaying;

        /// <summary>True once the boss group is on the field and fighting (same, for the Boss Battle phase).</summary>
        public bool BossEncounterIsFighting => _waveController != null
            && (_waveController.EncounterPhase == AlienDefense.Waves.BossEncounterPhase.Fight
                || _waveController.EncounterPhase == AlienDefense.Waves.BossEncounterPhase.Intro);

        public int ActiveProjectileCount => _projectilePoolRegistry != null ? _projectilePoolRegistry.TotalActive : 0;
        public int ActiveVfxCount => _vfxPoolRegistry != null ? _vfxPoolRegistry.TotalActive : 0;
        public int ActiveTowerCount
        {
            get
            {
                if (_towerRuntimeParent == null)
                {
                    return 0;
                }

                int count = 0;
                for (int i = 0; i < _towerRuntimeParent.childCount; i++)
                {
                    if (_towerRuntimeParent.GetChild(i).gameObject.activeSelf)
                    {
                        count++;
                    }
                }

                return count;
            }
        }
        private CareerStatisticsTracker _careerStatistics;

        /// <summary>Counts this run's mission-relevant actions; committed to MissionService / LeaderboardService
        /// only on a confirmed victory.</summary>
        private AlienDefense.Missions.BattleMissionTracker _battleMissions;

        /// <summary>This run's battle loot (DNA, Boss Cores, Scrap...). Paid on victory with the level rewards.</summary>
        public AlienDefense.Meta.Loot.BattleLootTracker BattleLoot { get; private set; }

        public ProjectileFactory ProjectileSpawner { get; private set; }
        public TowerFactory TowerSpawner { get; private set; }
        public AreaDamageResolver AreaDamage { get; private set; }
        public BuildSelectionService BuildSelection { get; private set; }
        public BuildService BuildService { get; private set; }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>Development only (device stress test): every buildable tower of this level.</summary>
        public System.Collections.Generic.IReadOnlyList<TowerDefinition> DebugBuildableTowers => _towerCatalog;
#endif
        public EnergyTowerTransactionService EnergyTransactions { get; private set; }
        public TowerSelectionService TowerSelection { get; private set; }
        public TowerUpgradeService TowerUpgrade { get; private set; }
        public TowerSellService TowerSell { get; private set; }
        public LevelRestartService RestartService { get; private set; }
        public VfxService Vfx { get; private set; }

        /// <summary>Pushed by ApplicationRuntime after this scene's Awake phase but before Start,
        /// so ResolveLevelDefinition() (called from Start) always sees it in time.</summary>
        public void ReceiveApplicationServices(ApplicationServices services)
        {
            _applicationServices = services;
        }

        private void Start()
        {
            // A tower-defense battle is often watched without touching: keep the screen on while a level is loaded (final QA BUG-019:
            // the phone dimmed and locked mid-battle). OnDestroy hands the timeout back to the system setting.
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            LevelDefinition levelDefinition = ResolveLevelDefinition();
            if (levelDefinition == null)
            {
                Debug.LogError("[LevelCompositionRoot] No LevelDefinition could be resolved. Level will not start.", this);
                enabled = false;
                if (_modeLaunchFailed)
                {
                    _applicationServices?.SceneTransition?.TryLoadSceneViaBootstrap(SceneNames.MainMenu); // never play something else
                }

                return;
            }

            BuildLevel(levelDefinition);

            if (ShouldDeferGameplayForIntro())
            {
                _ufoFlightIntro.IntroCompleted += HandleUfoIntroCompleted;
                if (_ufoFlightIntro.IsIntroCompleted)
                {
                    HandleUfoIntroCompleted();
                }
            }
            else
            {
                GameFlow.BeginPreparingWave();
                if (_levelStartCountdown != null)
                {
                    BeginStartSequence(); // intro skipped: straight to 3-2-1
                }
            }
        }

        private bool ShouldDeferGameplayForIntro()
        {
            return _ufoFlightIntro != null && !_ufoFlightIntro.SkipIntro;
        }

        /// <summary>With a countdown, nothing spawns (and no boss timer runs) until it has finished, so the waves
        /// never auto-start on their own.</summary>
        private bool ShouldAutoStartFirstWave()
        {
            return !ShouldDeferGameplayForIntro() && _levelStartCountdown == null;
        }

        private void HandleUfoIntroCompleted()
        {
            if (_ufoFlightIntro != null)
            {
                _ufoFlightIntro.IntroCompleted -= HandleUfoIntroCompleted;
            }

            if (GameFlow != null && GameFlow.CurrentState == GameState.Initializing)
            {
                GameFlow.BeginPreparingWave();
            }

            _ufoFlightIntro?.NotifyGameplaySystemsReady();
            BeginStartSequence();
        }

        /// <summary>UFO intro finished (or skipped) -> 3-2-1 -> combat. Guarded so the countdown can never run twice
        /// (an intro completion arriving after a skip, a duplicate event...).</summary>
        private void BeginStartSequence()
        {
            if (_startSequenceTriggered)
            {
                return;
            }

            _startSequenceTriggered = true;
            LogStart("UFO Intro Finished");
            if (_levelStartCountdown == null)
            {
                StartCombat(skipPreparation: false);
                return;
            }

            // Nothing can be steered or tapped while 3-2-1 plays; control comes back with combat.
            SetCountdownLock(true);
            _levelStartCountdown.Play(() =>
            {
                SetCountdownLock(false);
                StartCombat(skipPreparation: true);
            });
        }

        private bool _countdownLock;

        /// <summary>While the start countdown plays: no UFO movement, no tractor beam, no building. (The countdown
        /// itself blocks every screen tap - see LevelStartCountdown.)</summary>
        private void SetCountdownLock(bool locked)
        {
            _countdownLock = locked;
            if (_player != null)
            {
                _player.SetMovementEnabled(!locked);
            }

            if (_tractorBeamController != null)
            {
                _tractorBeamController.SetEnabled(!locked);
            }

            if (_worldSelectionController != null)
            {
                _worldSelectionController.SetInputEnabled(!locked);
            }

            if (_playerBuildNodeProximity != null)
            {
                _playerBuildNodeProximity.SetInputEnabled(!locked);
            }
        }

        private void StartCombat(bool skipPreparation)
        {
            if (GameFlow == null || GameFlow.CurrentState == GameState.Victory || GameFlow.CurrentState == GameState.Defeat)
            {
                return;
            }

            if (_waveController != null && _waveController.CurrentWaveIndex < 0)
            {
                LogStart("Combat Started");
                _waveController.StartFirstWave(skipPreparation);
            }
        }

        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        private void LogStart(string message)
        {
            Debug.Log("[LevelStart] " + message, this);
        }

        private LevelDefinition ResolveLevelDefinition()
        {
            if (_applicationServices != null && _applicationServices.LevelLaunchContext.HasSelection)
            {
                string levelId = _applicationServices.LevelLaunchContext.SelectedLevelId;
                if (_applicationServices.LevelCatalog != null && _applicationServices.LevelCatalog.TryResolve(levelId, out LevelCatalogEntry entry))
                {
                    _resolvedLevelId = entry.LevelId;
                    return ResolveModeVariant(entry.LevelDefinition);
                }

                Debug.LogError($"[LevelCompositionRoot] LevelLaunchContext selected '{levelId}' but the LevelCatalog could not resolve it. Not falling back silently.", this);
                return null;
            }

#if UNITY_EDITOR
            if (_developmentLevelDefinition != null)
            {
                Debug.LogWarning("[LevelCompositionRoot] No LevelLaunchContext selection found; using the Development Level Definition fallback (Editor-only, stripped from release builds).", this);
                _resolvedLevelId = _developmentLevelDefinition.LevelId;
                return _developmentLevelDefinition;
            }
#endif

            return null;
        }

        /// <summary>Phase 4: with a pending battle ticket the map's level becomes the mode's in-memory variant. A ticket of another
        /// account, an unknown mode or invalid content refuses to start (the server session is abandoned, back to the menu).</summary>
        private LevelDefinition ResolveModeVariant(LevelDefinition map)
        {
            AlienDefense.LiveOps.LiveOpsHub hub = _applicationServices?.LiveOps;
            if (hub == null || !hub.Launch.HasPending || map == null)
            {
                return map;
            }

            AlienDefense.LiveOps.BattleTicket ticket = hub.Launch.Consume();
            string owner = _applicationServices.PlayerAuthentication != null ? _applicationServices.PlayerAuthentication.PlayerId : null;
            string error = string.Empty;
            if (!ticket.IsPractice && ticket.OwnerPlayerId != owner)
            {
                error = "ticket belongs to another account";
            }
            else
            {
                _modeRuntime = AlienDefense.LiveOps.GameModeRuntime.TryCreate(ticket, hub.Modes, _applicationServices.LevelCatalog, out error);
            }

            if (_modeRuntime == null)
            {
                Debug.LogError("[LevelCompositionRoot] Mode battle refused: " + error, this);
                _ = hub.Events?.AbandonAsync(ticket);
                _modeLaunchFailed = true;
                return null;
            }

            return _modeRuntime.BuildLevel(map);
        }

        /// <summary>Phase 4 onboarding: first campaign level only, while battle steps are still due (never in mode battles).</summary>
        private void InitializeBattleOnboarding()
        {
            AlienDefense.LiveOps.OnboardingService onboarding = _applicationServices?.Onboarding;
            AlienDefense.LiveOps.GameModeCatalog catalog = _applicationServices?.LiveOps?.Modes;
            LevelCatalog levels = _applicationServices?.LevelCatalog;
            if (_modeRuntime != null || onboarding == null || catalog == null || catalog.BattleHintPrefab == null || levels == null || levels.IndexOf(_resolvedLevelId) != 0)
            {
                return;
            }

            var facts = new AlienDefense.LiveOps.OnboardingFacts { InFirstLevel = true };
            if (onboarding.Next(AlienDefense.LiveOps.OnboardingContext.Battle, facts) == null)
            {
                return;
            }

            GameObject hint = Instantiate(catalog.BattleHintPrefab);
            hint.name = catalog.BattleHintPrefab.name;
            var view = hint.GetComponent<AlienDefense.UI.LiveOps.OnboardingOverlayView>();
            var driver = hint.AddComponent<AlienDefense.UI.LiveOps.BattleOnboardingDriver>();
            AlienDefense.UI.Localization.TextLocalizer text = _applicationServices.Localization;
            driver.Bind(onboarding, view, GameFlow, () => _battleMissions != null ? _battleMissions.TowersBuilt : 0,
                () => _countdownLock || (_bossIntroController != null && _bossIntroController.IsPlaying) || VictoryCinematicIsPlaying,
                (key, fallback) => string.IsNullOrEmpty(key) || text == null ? fallback : text.Get(key, fallback));
        }

        private void InitializeGameMode()
        {
            if (_modeRuntime == null)
            {
                return;
            }

            _modeRuntime.Begin(_waveController, BaseHealth, GameFlow, _battleMissions);
            gameObject.AddComponent<AlienDefense.LiveOps.GameModeTicker>().Bind(_modeRuntime);
            AlienDefense.LiveOps.LiveOpsHub hub = _applicationServices?.LiveOps;
            AlienDefense.LiveOps.GameModeCatalog catalog = hub != null ? hub.Modes : null;
            if (catalog != null && catalog.BattleHudPrefab != null)
            {
                GameObject hud = Instantiate(catalog.BattleHudPrefab);
                hud.name = catalog.BattleHudPrefab.name;
                hud.GetComponent<AlienDefense.UI.LiveOps.ModeBattleHudView>()?.Bind(_modeRuntime);
            }

            if (_gameStateUIController != null)
            {
                _gameStateUIController.SuppressResultPanels = true;
                _gameStateUIController.SurrenderHandler = () => GameFlow.ReportDefeat();
                _gameStateUIController.BackOverride = () => _modeResult != null && _modeResult.TryHandleBack();
            }

            hub?.Analytics.Track(AlienDefense.LiveOps.AnalyticsSchema.EventEntered, ("event", _modeRuntime.Ticket.EventId),
                ("mode", _modeRuntime.Mode.ModeId), ("difficulty", AlienDefense.LiveOps.BattleTicket.DifficultyId(_modeRuntime.Ticket.Difficulty)));
        }

        /// <summary>Phase 4: a mode battle ended. Nothing of the campaign path runs (no campaign rewards, no level unlock, no
        /// campaign board). Missions count the battle once per session; the server computes score and rewards.</summary>
        private void HandleModeBattleEnded(bool victory)
        {
            AlienDefense.LiveOps.ModeBattleReport report = _modeRuntime.Finish(victory);
            AlienDefense.LiveOps.BattleTicket ticket = _modeRuntime.Ticket;
            AlienDefense.LiveOps.LiveOpsHub hub = _applicationServices?.LiveOps;
            if (!ticket.IsPractice && _applicationServices?.Missions != null)
            {
                _applicationServices.Missions.ApplyModeBattle(ticket.SessionId, _modeRuntime.Mode.Kind, report, victory);
            }

            hub?.Analytics.Track(victory ? AlienDefense.LiveOps.AnalyticsSchema.EventCompleted : AlienDefense.LiveOps.AnalyticsSchema.EventFailed,
                ("event", ticket.EventId), ("mode", _modeRuntime.Mode.ModeId), ("score", report.EstimatedScore), ("waves", report.WavesCleared), ("seconds", report.Seconds));
            if (_modeRuntime.Mode.Kind == AlienDefense.LiveOps.GameModeKind.BossHunt)
            {
                hub?.Analytics.Track(AlienDefense.LiveOps.AnalyticsSchema.BossHuntCompleted, ("boss", _modeRuntime.Mode.BossHunt.BossId),
                    ("difficulty", AlienDefense.LiveOps.BattleTicket.DifficultyId(ticket.Difficulty)), ("victory", victory), ("seconds", report.Seconds));
            }

            AlienDefense.LiveOps.GameModeCatalog catalog = hub != null ? hub.Modes : null;
            if (catalog != null && catalog.ResultPanelPrefab != null)
            {
                GameObject panel = Instantiate(catalog.ResultPanelPrefab);
                panel.name = catalog.ResultPanelPrefab.name;
                _modeResult = panel.GetComponent<AlienDefense.UI.LiveOps.ModeResultPanelView>();
            }

            string title = !string.IsNullOrEmpty(ticket.EventTitle) ? ticket.EventTitle : _modeRuntime.Mode.Title;
            if (_modeResult != null)
            {
                _modeResult.ContinueClicked += LeaveModeBattle;
                _modeResult.Show(title, report, victory, ticket.IsPractice);
            }

            _ = SettleModeBattleAsync(ticket, report);
        }

        private async System.Threading.Tasks.Task SettleModeBattleAsync(AlienDefense.LiveOps.BattleTicket ticket, AlienDefense.LiveOps.ModeBattleReport report)
        {
            AlienDefense.LiveOps.LiveOpsHub hub = _applicationServices?.LiveOps;
            if (ticket.IsPractice || hub == null)
            {
                return;
            }

            AlienDefense.LiveOps.BattleResultDto result = await hub.SettleAsync(ticket, report);
            if (this == null)
            {
                return; // the level was left while the answer was on its way: the Event Center shows it
            }

            if (result != null)
            {
                _applicationServices?.LiveOps?.Launch.SetLastResult(result);
                _modeResult?.ShowServerResult(result);
            }
            else
            {
                _modeResult?.ShowOffline(hub.LastSettleReason(ticket));
            }
        }

        private void LeaveModeBattle()
        {
            if (_applicationServices?.MenuIntent != null)
            {
                _applicationServices.MenuIntent.Set(PendingMenuIntent.Target.Events);
            }

            _applicationServices?.SceneTransition?.TryLoadScene(SceneNames.MainMenu);
        }

        private void BuildLevel(LevelDefinition levelDefinition)
        {
            _resolvedLevelDefinition = levelDefinition;

            GameFlow = new GameFlowController();
            GameSpeed = new GameSpeedController(new UnityTimeScaleTarget());
            Economy = new EconomyService(levelDefinition.StartingResource);
            // Permanent UFO Base level (Defense tab) raises the level's base health; without a profile or config it is
            // the LevelDefinition value unchanged.
            int baseMaxHealth = levelDefinition.BaseMaxHealth;
            DefenseMetaConfig defenseConfig = _applicationServices?.TowerCatalog != null ? _applicationServices.TowerCatalog.DefenseConfig : null;
            if (_applicationServices?.PlayerProfileService != null && defenseConfig != null)
            {
                baseMaxHealth = new BaseDefenseUpgradeService(_applicationServices.PlayerProfileService, defenseConfig).ApplyTo(baseMaxHealth);
            }

            BaseHealth = new BaseHealthService(baseMaxHealth);
            if (_baseHeadquarters != null)
            {
                _baseHeadquarters.Initialize(BaseHealth);
            }

            // Separate currency/progression from Economy — see EnergyWalletService's doc comment. Constructed
            // here (not inside InitializeEnergyEconomySystem) so they exist even if the EnergyPickup prefab/
            // runtime parent were left unassigned; only the pickup-spawning half of the loop is optional.
            EnergyWallet = new EnergyWalletService();
            PlayerLevelProgression = new PlayerLevelProgressionService();
            EnergyCollection = new EnergyCollectionService(EnergyWallet, PlayerLevelProgression);
            PlayerSkills = new PlayerSkillService(_skillCatalog);
            CombatStats = new CombatStatsService();
            CombatStats.BeginRun();
            DamageReport = CreateDamageReport();
            _runId = System.Guid.NewGuid().ToString("N");
            // Server-timed run ticket for the Galactic board (start_campaign_run). Fire and forget: offline or failing,
            // the level plays exactly the same; only the online submission of this run is affected.
            if (_modeRuntime == null)
            {
                _applicationServices?.Leaderboard?.BeginRun(_resolvedLevelId, _runId); // campaign board only
            }
            _victoryRewardsGranted = false;
            _defeatResultShown = false;
            _careerStatistics = new CareerStatisticsTracker(_applicationServices?.PlayerProfileService);
            CreateBattleLootTracker();

            int preferredFrameRate = _applicationServices?.SettingsService?.Current.TargetFrameRate ?? levelDefinition.TargetFrameRate;
            Application.targetFrameRate = DisplayFrameRate.Resolve(preferredFrameRate);

            BaseHealth.Destroyed += HandleBaseDestroyed;
            GameFlow.GameStateChanged += HandleGameStateChanged;

            InitializeVfxSystem();
            InitializeEnergyEconomySystem();
            InitializeEnergyScatterSystem();
            InitializeEnvironmentPropSystem();
            InitializeEnemySystem();
            InitializeCombatSystem();
            InitializeTractorBeamSystem();
            InitializeTowerSystem();
            InitializeBuildSystem();
            InitializeWaveSystem();
            InitializeAudioSystem();
            InitializeVictoryCinematic();
            InitializeGameFlowUI();
            _battleMissions = new AlienDefense.Missions.BattleMissionTracker(EnergyCollection, EnergyTransactions, BuildService, TowerUpgrade);
            InitializeGameMode();
            InitializeBattleOnboarding();
        }

        private void OnDestroy()
        {
            Screen.sleepTimeout = SleepTimeout.SystemSetting;
            if (_modeResult != null)
            {
                _modeResult.ContinueClicked -= LeaveModeBattle;
            }

            _modeRuntime?.Dispose();
            if (BaseHealth != null)
            {
                BaseHealth.Destroyed -= HandleBaseDestroyed;
            }

            if (EnergyWallet != null)
            {
                EnergyWallet.EnergyChanged -= HandleEnergyChangedForBuildBadges;
                EnergyWallet.MaxEnergyChanged -= HandleMaxEnergyChangedForBuildBadges;
            }

            if (EnergyTransactions != null)
            {
                EnergyTransactions.BuildCompleted -= HandleBuildCompletedForBuildBadges;
                EnergyTransactions.TowerUpgraded -= HandleTowerUpgradedForBuildBadges;
            }

            if (_tractorBeamController != null)
            {
                _tractorBeamController.PropAbsorbed -= HandlePropAbsorbedForExperience;
                _tractorBeamController.EnergyCargoFullRefused -= HandleEnergyCargoFullRefused;
            }

            if (GameFlow != null)
            {
                GameFlow.GameStateChanged -= HandleGameStateChanged;
            }

            if (_waveController != null)
            {
                _waveController.WaveStarted -= HandleWaveStarted;
                _waveController.WaveCompleted -= HandleWaveCompletedForFlow;
                _waveController.AllWavesCompleted -= HandleAllWavesCompleted;
                _waveController.BossSpawned -= HandleBossSpawned;
                _waveController.BossReachedBase -= HandleBossReachedBase;
            }

            if (_ufoFlightIntro != null)
            {
                _ufoFlightIntro.IntroCompleted -= HandleUfoIntroCompleted;
            }

            _buildLifecycleVfx?.Unsubscribe();
            _gameplayAudio?.Unsubscribe();
            _tractorBeamAudio?.Unsubscribe();
            _battleAudio?.Dispose();
            _battleAudio = null;
            _tractorBeamVisual?.Unsubscribe();
            _applicationServices?.SettingsService?.DetachAudioService(_audioService);
            CombatStats?.Dispose();
            _careerStatistics?.Dispose();
            _careerStatistics = null;
            _battleMissions?.Dispose();
            _battleMissions = null;
            if (BattleLoot != null)
            {
                BattleLoot.LootDropped -= HandleLootDropped;
                BattleLoot.Dispose();
                BattleLoot = null;
            }

            Enemies?.Clear();
            _enemyPoolRegistry?.Clear();
            _projectilePoolRegistry?.Clear();
            _vfxPoolRegistry?.Clear();
            _energyPickupRegistry?.Clear();
            _energyPickupPool?.Clear();
            _environmentPropRegistry?.Clear();
        }

        private void InitializeVfxSystem()
        {
            if (_vfxRuntimeParent == null)
            {
                return;
            }

            _vfxPoolRegistry = new VfxPoolRegistry(_vfxRuntimeParent);
            Vfx = new VfxService(_vfxPoolRegistry);
        }

        /// <summary>Wallet/Progression themselves are always constructed (see BuildLevel) — this only wires the
        /// EnergyPickup spawn/collect loop that feeds them. Runs before InitializeEnemySystem (EnemyFactory needs
        /// EnergyDropService) and InitializeTractorBeamSystem (the beam needs EnergyPickupRegistry).</summary>
        private void InitializeEnergyEconomySystem()
        {
            if (_energyPickupPrefab == null || _energyPickupRuntimeParent == null)
            {
                Debug.LogWarning("[LevelCompositionRoot] No Energy Pickup prefab/runtime parent assigned; " +
                    "Tower kills will not drop Energy Pickups (EnergyWallet/PlayerLevelProgression still exist, " +
                    "just nothing feeds them). Assign both to enable the loop.", this);
                return;
            }

            _energyPickupPool = new EnergyPickupPool(
                _energyPickupPrefab, _energyPickupRuntimeParent, _energyPickupPoolDefaultCapacity, _energyPickupPoolMaxSize,
                collectionChecks: Debug.isDebugBuild);
            _energyPickupRegistry = new EnergyPickupRegistry();
            _energyPickupSpawner = new EnergyPickupFactory(_energyPickupPool, _energyPickupRegistry, EnergyCollection);
            _energyDropService = new EnergyDropService(_energyPickupSpawner);
        }

        /// <summary>Ambient Energy scatter. Runs straight after InitializeEnergyEconomySystem because it needs
        /// that method's EnergyDropService/EnergyPickupRegistry, and does nothing without them — a level with no
        /// EnergyPickup prefab simply has no scatter either.
        ///
        /// This is where AlienDefense.Enemies meets AlienDefense.Pickups: the spawner takes the road as bare
        /// Transforms so Pickups keeps its "never depends on Enemies" rule, and Core, which already references
        /// both, is the one place allowed to bridge them.</summary>
        private void InitializeEnergyScatterSystem()
        {
            if (_energyScatterSpawner == null || _energyDropService == null)
            {
                return;
            }

            // Every enemy path's waypoints; the spawner only uses them all when the level's scatter definition opts
            // in (Level 4's three lanes) - otherwise it keeps to _energyScatterPath as before.
            var allRoads = new List<IReadOnlyList<Transform>>();
            if (_waveController != null)
            {
                for (int i = 0; i < _waveController.PathCount; i++)
                {
                    EnemyPath3D path = _waveController.GetPath(i);
                    if (path != null)
                    {
                        allRoads.Add(path.Waypoints);
                    }
                }
            }

            _energyScatterSpawner.Initialize(
                _energyDropService,
                _energyPickupRegistry,
                _energyScatterPath != null ? _energyScatterPath.Waypoints : null,
                _energyScatterBounds,
                allRoads);
        }

        /// <summary>One-time collection of every TractorAbsorbableProp already placed in the scene — see
        /// TractorAbsorbablePropRegistry's doc comment for why this is a single FindObjectsByType at level start
        /// rather than per-prop OnEnable/OnDisable self-registration. Must run before InitializeTractorBeamSystem.</summary>
        private void InitializeEnvironmentPropSystem()
        {
            if (!_environmentPropAbsorptionEnabled)
            {
                return;
            }

            _environmentPropRegistry = new TractorAbsorbablePropRegistry();

            TractorAbsorbableProp[] props = FindObjectsByType<TractorAbsorbableProp>(FindObjectsSortMode.None);
            for (int i = 0; i < props.Length; i++)
            {
                props[i].Register(_environmentPropRegistry);
            }
        }

        private void InitializeEnemySystem()
        {
            if (_enemyRuntimeParent == null)
            {
                Debug.LogError("[LevelCompositionRoot] No enemy runtime parent assigned; Enemy system will not be available.", this);
                return;
            }

            Enemies = new EnemyRegistry();
            _enemyPoolRegistry = new EnemyPoolRegistry(_enemyRuntimeParent);
            EnemySpawner = new EnemyFactory(_enemyPoolRegistry, Enemies, Economy, BaseHealth, _cameraTransform, Vfx, _energyDropService);

            // Crowd spacing for every level: enemies keep a little personal space instead of walking inside each
            // other. Added once here (every level scene has this composition root), not placed in each scene.
            EnemyCrowdSeparation separation = _enemyRuntimeParent.GetComponent<EnemyCrowdSeparation>();
            if (separation == null)
            {
                separation = _enemyRuntimeParent.gameObject.AddComponent<EnemyCrowdSeparation>();
            }

            separation.Initialize(Enemies);

            if (_debugSpawner != null)
            {
                _debugSpawner.Initialize(EnemySpawner);
            }
        }

        private void InitializeCombatSystem()
        {
            if (_projectileRuntimeParent == null)
            {
                Debug.LogError("[LevelCompositionRoot] No projectile runtime parent assigned; Combat system will not be available.", this);
                return;
            }

            _projectilePoolRegistry = new ProjectilePoolRegistry(_projectileRuntimeParent);
            ProjectileSpawner = new ProjectileFactory(_projectilePoolRegistry, Vfx);
        }

        /// <summary>UFO combat is a continuous multi-enemy tractor beam, not a shooting weapon; see
        /// UFOTractorBeamController for the admission/capture flow.</summary>
        private void InitializeTractorBeamSystem()
        {
            if (_tractorBeamController == null || Enemies == null)
            {
                return;
            }

            _tractorBeamController.Initialize(Enemies, _energyPickupRegistry, _environmentPropRegistry, EnergyWallet, _applicationServices?.SettingsService);
            _tractorBeamVisual?.Initialize(_tractorBeamController, _cameraTransform, Vfx);
            _tractorBeamController.PropAbsorbed += HandlePropAbsorbedForExperience;
            _tractorBeamController.EnergyCargoFullRefused += HandleEnergyCargoFullRefused;

            _tractorBeamAudio = new TractorBeamAudioController(_audioService, _tractorBeamLoopSource, _tractorBeamLoopClip, _tractorBeamCaptureClip);
            _tractorBeamAudio.Initialize(_tractorBeamController);

            if (_playerSkillEffectApplier != null && PlayerSkills != null)
            {
                PlayerMovement movement = _player != null ? _player.GetComponent<PlayerMovement>() : null;
                _playerSkillEffectApplier.Initialize(PlayerSkills, _tractorBeamController, movement, EnergyWallet);
            }

            if (_playerMissileController != null && PlayerSkills != null && Enemies != null && ProjectileSpawner != null)
            {
                // Its own resolver: the towers' AreaDamage may not exist yet at this point of startup.
                _playerMissileController.Initialize(PlayerSkills, Enemies, ProjectileSpawner, _missileProjectileDefinition,
                    new AreaDamageResolver(new EnemyRegistrySplashProvider(Enemies)));
            }
        }

        /// <summary>Environment Props (trees, rocks, mushrooms...) grant only Experience, never Energy - bypasses
        /// EnergyCollectionService entirely instead of routing through it like EnergyPickups do, since props
        /// never touch the Energy wallet. The amount comes from the prop's own ExperienceReward (per-instance,
        /// capped at 2 like EnemyDefinition.ExperienceReward) rather than one flat value for every prop.</summary>
        private void HandlePropAbsorbedForExperience(TractorAbsorbableProp prop)
        {
            PlayerLevelProgression?.AddExperience(prop.ExperienceReward);
        }

        private void HandleEnergyCargoFullRefused()
        {
            _gameHUDPresenter?.NotifyCargoFullRefuse();
        }

        private void InitializeTowerSystem()
        {
            if (_towerRuntimeParent == null)
            {
                return;
            }

            if (ProjectileSpawner == null || Enemies == null)
            {
                return;
            }

            AreaDamage = new AreaDamageResolver(new EnemyRegistrySplashProvider(Enemies));

            TowerMetaUpgradeService metaUpgradeService = _applicationServices?.PlayerProfileService != null
                ? new TowerMetaUpgradeService(_applicationServices.PlayerProfileService, _applicationServices.TowerCatalog != null ? _applicationServices.TowerCatalog.DefenseConfig : null)
                : null;
            _towerMetaUpgrades = metaUpgradeService;

            TowerSpawner = new TowerFactory(_towerRuntimeParent, Enemies, ProjectileSpawner, AreaDamage, GameFlow, Vfx, metaUpgradeService);

            // Tower critical hits (Defense tab): chance from the config, damage from the config plus the collection's
            // permanent upgrade levels. No config or no profile = no crits, exactly as before.
            DefenseMetaConfig critConfig = _applicationServices?.TowerCatalog != null ? _applicationServices.TowerCatalog.DefenseConfig : null;
            if (critConfig != null && metaUpgradeService != null)
            {
                TowerSpawner.SetCritical(critConfig.CritChance, critConfig.GetCritDamage(metaUpgradeService.GetTotalUpgradeLevels(_applicationServices.TowerCatalog)));
            }

            ApplyMetaModifiers();

            if (_towerDebugSpawner != null)
            {
                _towerDebugSpawner.Initialize(TowerSpawner);
            }
        }

        /// <summary>TEMPORARY (DefenseMetaConfig "Test Unlock Announced Towers"): the collection's announced towers join
        /// this level's own build list, after it, so the choice popup can deal them. Off = the scene's list as is.</summary>
        private void AddTestUnlockedTowers()
        {
            DefenseMetaConfig config = _applicationServices?.TowerCatalog != null ? _applicationServices.TowerCatalog.DefenseConfig : null;
            if (config == null || !config.TestUnlockAnnouncedTowers)
            {
                return;
            }

            var towers = new System.Collections.Generic.List<TowerDefinition>(_towerCatalog ?? System.Array.Empty<TowerDefinition>());
            int before = towers.Count;
            config.CollectTestUnlockedTowers(towers);
            if (towers.Count != before)
            {
                _towerCatalog = towers.ToArray();
                Debug.Log($"[LevelCompositionRoot] Test unlock: {towers.Count - before} collection towers added to the build choices ({towers.Count} total).", this);
            }
        }

        private void InitializeBuildSystem()
        {
            if (_modeRuntime != null)
            {
                _towerCatalog = _modeRuntime.FilterTowers(_towerCatalog); // Tower Challenge / restricted modes
            }

            BuildSelection = new BuildSelectionService();

            if (TowerSpawner == null)
            {
                Debug.LogError("[LevelCompositionRoot] Tower system unavailable; Build system will not be available.", this);
                return;
            }

            BuildService = new BuildService(BuildSelection, Economy, TowerSpawner, GameFlow);
            EnergyTransactions = new EnergyTowerTransactionService(EnergyWallet, TowerSpawner, GameFlow);
            _modeRuntime?.AttachTowerGuards(EnergyTransactions, () => ActiveTowerCount);
            EnergyWallet.EnergyChanged += HandleEnergyChangedForBuildBadges;
            EnergyWallet.MaxEnergyChanged += HandleMaxEnergyChangedForBuildBadges;
            EnergyTransactions.BuildCompleted += HandleBuildCompletedForBuildBadges;
            EnergyTransactions.TowerUpgraded += HandleTowerUpgradedForBuildBadges;

            TowerSelection = new TowerSelectionService();
            TowerUpgrade = new TowerUpgradeService(Economy, GameFlow);
            TowerSell = new TowerSellService(Economy, GameFlow, TowerSpawner, TowerSelection);

            _buildLifecycleVfx = new BuildLifecycleVfxController(Vfx, _buildVfxDefinition, _upgradeVfxDefinition, _sellVfxDefinition);
            _buildLifecycleVfx.Initialize(BuildService, TowerUpgrade, TowerSell);

            if (_worldSelectionController != null)
            {
                _worldSelectionController.Initialize(BuildService, TowerSelection);
            }

            if (_buildBarPresenter != null)
            {
                _buildBarPresenter.Initialize(Economy, BuildSelection);
            }

            if (_buildNodeVisualCoordinator != null)
            {
                _buildNodeVisualCoordinator.Initialize(BuildSelection);
            }

            AddTestUnlockedTowers();

            if (_towerChoicePresenter != null)
            {
                _towerChoicePresenter.Initialize(EnergyTransactions, _towerCatalog, GameSpeed,
                    _applicationServices?.PlayerProfileService, _towerMetaUpgrades);
            }

            if (_playerBuildNodeProximity != null && _player != null)
            {
                _playerBuildNodeProximity.Initialize(_player.transform, EnergyTransactions, _towerChoicePresenter, _cameraTransform);
            }

            if (_towerDetailsPresenter != null)
            {
                _towerDetailsPresenter.Initialize(TowerSelection, Economy, TowerUpgrade, TowerSell);
            }
        }

        /// <summary>Keeps every BuildNode's "{deposited}/{cost}" Energy badge and its "can finish" arrow current -
        /// deposits move Energy out of the wallet, and the arrow depends on the wallet balance. Cheap (just text),
        /// so it's fine to refresh every node on every wallet change rather than only the nearest one.</summary>
        private void HandleEnergyChangedForBuildBadges(int currentEnergy)
        {
            _playerBuildNodeProximity?.RefreshAllCostBadges();
            _towerChoicePresenter?.RefreshAffordability(); // an open Choose Tower panel re-checks its prices
        }

        private void HandleMaxEnergyChangedForBuildBadges(int maxEnergy)
        {
            _playerBuildNodeProximity?.RefreshAllCostBadges();
            _towerChoicePresenter?.RefreshAffordability();
        }

        /// <summary>A just-built node flips Available -> Occupied, switching its badge from the catalog's cheapest
        /// build cost to this specific tower's next-level upgrade cost - EnergyChanged alone doesn't cover this
        /// since TrySpend fires before the node's state/level actually changes.</summary>
        private void HandleBuildCompletedForBuildBadges(BuildNode node, TowerController tower)
        {
            _playerBuildNodeProximity?.RefreshAllCostBadges();
        }

        /// <summary>An upgraded tower's next-level cost changes - EnergyChanged alone is stale here because
        /// TrySpend (and its event) fires before TryApplyNextLevel actually advances the tower's level.</summary>
        private void HandleTowerUpgradedForBuildBadges(TowerController tower)
        {
            _playerBuildNodeProximity?.RefreshAllCostBadges();
        }

        private void InitializeWaveSystem()
        {
            if (_waveController == null)
            {
                Debug.LogError("[LevelCompositionRoot] No WaveController assigned; Wave system will not be available.", this);
                return;
            }

            if (EnemySpawner == null)
            {
                Debug.LogError("[LevelCompositionRoot] Enemy system unavailable; cannot initialize Wave system.", this);
                return;
            }

            bool continuousInvasion = _resolvedLevelDefinition.HasContinuousInvasion;
            if (_resolvedLevelDefinition.WaveCount == 0 && !continuousInvasion)
            {
                Debug.LogError("[LevelCompositionRoot] LevelDefinition has no waves; Wave system will not start.", this);
                return;
            }

            PrewarmPoolsForWaves();

            // A continuous-invasion level ignores its wave list (WaveController plays the invasion instead).
            var waves = new WaveDefinition[continuousInvasion ? 0 : _resolvedLevelDefinition.WaveCount];
            for (int i = 0; i < waves.Length; i++)
            {
                waves[i] = _resolvedLevelDefinition.GetWave(i);
            }

            _waveController.ConfigureContinuousInvasion(continuousInvasion ? _resolvedLevelDefinition.ContinuousInvasion : null);
            _waveController.ConfigureBossEncounter(_resolvedLevelDefinition.BossEncounter);
            if (_bossIntroController != null)
            {
                _bossIntroController.Initialize(_waveController, Enemies);
            }

            _waveController.Initialize(
                EnemySpawner,
                waves,
                _resolvedLevelDefinition.PreparationDuration,
                _resolvedLevelDefinition.CreateWaveSpawnSettings(),
                autoStartFirstWave: ShouldAutoStartFirstWave());

            _waveController.WaveStarted += HandleWaveStarted;
            _waveController.WaveCompleted += HandleWaveCompletedForFlow;
            _waveController.AllWavesCompleted += HandleAllWavesCompleted;
            _waveController.BossSpawned += HandleBossSpawned;
            _waveController.BossReachedBase += HandleBossReachedBase;

            if (_bossHealthBarPresenter != null)
            {
                _bossHealthBarPresenter.Initialize(_waveController);
            }

            if (_baseThreatWarningPresenter != null)
            {
                // The base target is where every route ends.
                EnemyPath3D route = _waveController.GetPath(0);
                Vector3 basePoint = route != null && route.Count > 0 ? route.GetPoint(route.Count - 1) : Vector3.zero;
                _baseThreatWarningPresenter.Initialize(Enemies, basePoint, BaseHealth);
            }

            if (_waveDebugControls != null)
            {
                _waveDebugControls.Initialize(_waveController, Enemies);
            }

            InitializeLevelMechanics(continuousInvasion ? _resolvedLevelDefinition.ContinuousInvasion.BossCountdown : 0f);
        }

        private void InitializeLevelMechanics(float invasionSeconds)
        {
            if (_levelMechanics == null || _levelMechanics.Length == 0)
            {
                return;
            }

            EnemyPath3D route = _waveController.GetPath(0);
            var context = new LevelMechanicContext
            {
                Enemies = Enemies,
                Waves = _waveController,
                Player = _player != null ? _player.transform : null,
                BaseHealth = BaseHealth,
                GameFlow = GameFlow,
                BasePoint = route != null && route.Count > 0 ? route.GetPoint(route.Count - 1) : Vector3.zero,
                InvasionSeconds = invasionSeconds,
            };

            foreach (MonoBehaviour behaviour in _levelMechanics)
            {
                if (behaviour is ILevelMechanic mechanic)
                {
                    mechanic.Initialize(context);
                }
                else if (behaviour != null)
                {
                    Debug.LogWarning("[LevelCompositionRoot] " + behaviour.name + " is not an ILevelMechanic.", behaviour);
                }
            }
        }

        /// <summary>Fills every enemy pool, while the level loads, with as many instances as the level can have of that
        /// type at once - the biggest wave's count, plus the boss group (which arrives while the last wave's leftovers
        /// are still walking), capped by Max Alive and the pool size. Before, pools only held their definition's small
        /// default (e.g. 10 Normals for a 24-Normal wave), so the rest were instantiated - Awake, canvases, skinned
        /// mesh setup - in the middle of combat.</summary>
        private void PrewarmPoolsForWaves()
        {
            var demand = new Dictionary<EnemyDefinition, int>();
            var lastWaveCounts = new Dictionary<EnemyDefinition, int>();
            for (int w = 0; w < _resolvedLevelDefinition.WaveCount; w++)
            {
                WaveDefinition wave = _resolvedLevelDefinition.GetWave(w);
                if (wave == null)
                {
                    continue;
                }

                lastWaveCounts.Clear();
                for (int g = 0; g < wave.SpawnGroupCount; g++)
                {
                    EnemySpawnGroup group = wave.GetSpawnGroup(g);
                    if (group == null)
                    {
                        continue;
                    }

                    for (int e = 0; e < group.EntryCount; e++)
                    {
                        EnemySpawnEntry entry = group.GetEntry(e);
                        if (entry != null && entry.IsValid)
                        {
                            lastWaveCounts[entry.EnemyDefinition] = Count(lastWaveCounts, entry.EnemyDefinition) + entry.Count;
                        }
                    }
                }

                foreach (KeyValuePair<EnemyDefinition, int> pair in lastWaveCounts)
                {
                    demand[pair.Key] = Mathf.Max(Count(demand, pair.Key), pair.Value);
                }
            }

            int maxAliveForInvasion = _resolvedLevelDefinition.CreateWaveSpawnSettings().MaxAliveEnemies;
            if (_resolvedLevelDefinition.HasContinuousInvasion)
            {
                AddContinuousInvasionDemand(_resolvedLevelDefinition.ContinuousInvasion, maxAliveForInvasion > 0 ? maxAliveForInvasion : 30, demand);
            }

            int escortTotal = 0;
            BossEncounterDefinition encounter = _resolvedLevelDefinition.BossEncounter;
            if (encounter != null && encounter.IsValid)
            {
                demand[encounter.BossDefinition] = Mathf.Max(Count(demand, encounter.BossDefinition), 1);
                for (int e = 0; e < encounter.EscortEntryCount; e++)
                {
                    EnemySpawnEntry entry = encounter.GetEscortEntry(e);
                    if (entry != null && entry.IsValid)
                    {
                        escortTotal += entry.Count;
                        int withLeftovers = Count(lastWaveCounts, entry.EnemyDefinition) + entry.Count;
                        demand[entry.EnemyDefinition] = Mathf.Max(Count(demand, entry.EnemyDefinition), withLeftovers);
                    }
                }
            }

            int maxAlive = _resolvedLevelDefinition.CreateWaveSpawnSettings().MaxAliveEnemies;
            foreach (KeyValuePair<EnemyDefinition, int> pair in demand)
            {
                EnemyPool pool = pair.Key != null ? _enemyPoolRegistry.GetOrCreatePool(pair.Key) : null;
                if (pool == null)
                {
                    continue;
                }

                int target = Mathf.Min(pair.Value, pair.Key.PoolMaximumSize);
                if (maxAlive > 0)
                {
                    target = Mathf.Min(target, maxAlive + escortTotal);
                }

                pool.Prewarm(target); // tops up to at least this many; instances already created are reused
            }
        }

        /// <summary>A continuous invasion never has more than Max Alive regular enemies at once, split by its weights:
        /// each type gets its peak share of that cap (whichever of its start/end weight share is larger) plus a small
        /// margin, plus one per mini boss of that type - instead of prewarming the whole cap for every type.</summary>
        private static void AddContinuousInvasionDemand(ContinuousInvasionDefinition invasion, int maxAlive, Dictionary<EnemyDefinition, int> demand)
        {
            float startTotal = 0f, endTotal = 0f;
            for (int i = 0; i < invasion.EnemyCount; i++)
            {
                ContinuousInvasionDefinition.EnemyEntry entry = invasion.GetEnemy(i);
                if (entry != null && entry.IsValid)
                {
                    startTotal += entry.StartWeight;
                    endTotal += entry.EndWeight;
                }
            }

            for (int i = 0; i < invasion.EnemyCount; i++)
            {
                ContinuousInvasionDefinition.EnemyEntry entry = invasion.GetEnemy(i);
                if (entry == null || !entry.IsValid)
                {
                    continue;
                }

                float share = Mathf.Max(startTotal > 0f ? entry.StartWeight / startTotal : 0f, endTotal > 0f ? entry.EndWeight / endTotal : 0f);
                int count = Mathf.CeilToInt(maxAlive * share) + 2;
                demand[entry.Enemy] = Mathf.Max(Count(demand, entry.Enemy), count);
            }

            for (int i = 0; i < invasion.MiniBossCount; i++)
            {
                ContinuousInvasionDefinition.MiniBossEntry entry = invasion.GetMiniBoss(i);
                if (entry != null && entry.IsValid)
                {
                    demand[entry.Enemy] = Count(demand, entry.Enemy) + 1;
                }
            }
        }

        private static int Count(Dictionary<EnemyDefinition, int> counts, EnemyDefinition definition)
        {
            return counts.TryGetValue(definition, out int value) ? value : 0;
        }

        private void InitializeAudioSystem()
        {
            // Galactic Audio (app-wide engine): adaptive music, tower / UFO / enemy / flow sounds for this battle
            AlienDefense.Audio.GalacticAudio galactic = _applicationServices?.Audio;
            if (galactic != null)
            {
                _battleAudio = new BattleAudioDirector(galactic, ModeMusic());
                PlayerMovement movement = _player != null ? _player.GetComponent<PlayerMovement>() : null;
                _battleAudio.Initialize(_waveController, GameFlow, BaseHealth, BuildService, TowerUpgrade, TowerSell, _tractorBeamController, movement, _playerMissileController);
            }

            if (_audioService == null)
            {
                return;
            }

            _gameplayAudio = new GameplayAudioController(
                _audioService, _buildClip, _upgradeClip, _sellClip, _waveStartClip, _victoryClip, _defeatClip);
            _gameplayAudio.Initialize(BuildService, TowerUpgrade, TowerSell, _waveController, GameFlow);

            _applicationServices?.SettingsService?.AttachAudioService(_audioService);
            if (_baseHeadquarters != null)
            {
                _baseHeadquarters.AttachAudio(_audioService); // base damage fire loop follows the SFX volume
                _baseHeadquarters.SetReducedMotion(_applicationServices?.SettingsService != null && _applicationServices.SettingsService.Current.ReducedMotion);
            }
        }

        /// <summary>Event modes keep their own combat track; the campaign uses the regular Combat state.</summary>
        private AlienDefense.Audio.MusicCue ModeMusic()
        {
            if (_modeRuntime == null || _modeRuntime.Mode == null) return AlienDefense.Audio.MusicCue.Combat;
            switch (_modeRuntime.Mode.Kind)
            {
                case AlienDefense.LiveOps.GameModeKind.CosmicTreasure: return AlienDefense.Audio.MusicCue.EventTreasure;
                case AlienDefense.LiveOps.GameModeKind.ZombieInvasion: return AlienDefense.Audio.MusicCue.EventInvasion;
                case AlienDefense.LiveOps.GameModeKind.EndlessSurvival: return AlienDefense.Audio.MusicCue.Endless;
                case AlienDefense.LiveOps.GameModeKind.Arena: return AlienDefense.Audio.MusicCue.Arena;
                case AlienDefense.LiveOps.GameModeKind.ClanBoss: return AlienDefense.Audio.MusicCue.ClanBoss;
                default: return AlienDefense.Audio.MusicCue.Combat;
            }
        }

        private void InitializeGameFlowUI()
        {
            RestartService = new LevelRestartService(SceneManager.GetActiveScene().name);

            if (_gameHUDPresenter != null)
            {
                _gameHUDPresenter.Initialize(Economy, EnergyWallet, BaseHealth, GameSpeed, GameFlow);
            }

            _waveHUDPresenter?.Initialize(PlayerLevelProgression);
            _skillChoicePresenter?.Initialize(PlayerLevelProgression, PlayerSkills, GameSpeed);

            if (_gameStateUIController != null)
            {
                _gameStateUIController.Initialize(GameFlow, GameSpeed, RestartService, _applicationServices, _resolvedLevelId);
                _gameStateUIController.BindPauseServices(_applicationServices?.SettingsService, PlayerSkills, DamageReport, BaseHealth);
            }
        }

        private void HandleBaseDestroyed()
        {
            GameFlow.ReportDefeat();
        }

        private void HandleGameStateChanged(GameState previous, GameState current)
        {
            if (current == GameState.Victory || current == GameState.Defeat)
            {
                if (GameSpeed.IsPaused)
                {
                    GameSpeed.Resume();
                }

                GameSpeed.SetSpeed(1); // the result screen and anything after it run at normal speed
                GameSpeed.Lock();

                if (_baseHeadquarters != null)
                {
                    _baseHeadquarters.HandleBattleEnded(); // base damage warning + fire loop stop (visual only)
                }

                if (_waveController != null)
                {
                    _waveController.StopWaves();
                }

                DespawnAllEnemies();

                if (_modeRuntime != null)
                {
                    HandleModeBattleEnded(current == GameState.Victory); // Phase 4: server-settled, never the campaign path
                }
                else if (current == GameState.Victory)
                {
                    GrantVictoryRewardsAndProgress();
                }
                else
                {
                    ShowDefeatResult();
                }
            }

            // The boss intro owns player input while it plays and hands it back itself when it ends - a pause /
            // resume in the middle must not re-enable movement or build input underneath the cinematic.
            bool bossIntroOwnsInput = (_countdownLock || (_bossIntroController != null && _bossIntroController.IsPlaying))
                && current != GameState.Victory && current != GameState.Defeat;

            if (_player != null && !bossIntroOwnsInput)
            {
                bool movementEnabled = current != GameState.Paused
                    && current != GameState.Victory
                    && current != GameState.Defeat;
                _player.SetMovementEnabled(movementEnabled);
            }

            if (_worldSelectionController != null && !bossIntroOwnsInput)
            {
                bool buildInputEnabled = current != GameState.Paused
                    && current != GameState.Victory
                    && current != GameState.Defeat;
                _worldSelectionController.SetInputEnabled(buildInputEnabled);
            }

            if (_playerBuildNodeProximity != null && !bossIntroOwnsInput)
            {
                bool buildInputEnabled = current != GameState.Paused
                    && current != GameState.Victory
                    && current != GameState.Defeat;
                _playerBuildNodeProximity.SetInputEnabled(buildInputEnabled);
            }
        }

        /// <summary>Banks the win exactly once per run, before anything is shown: saves the level result, pays the
        /// LevelDefinition's victory rewards through LevelRewardService (coins, player XP, cards, blueprints - all via
        /// PlayerProfileService's validated mutators), marks the daily quest, unlocks the next level, then freezes the
        /// match into a LevelVictoryResult for the panel. A second victory callback in the same run returns at the
        /// guard; LevelRewardService also refuses a run id it has already paid.</summary>
        private void GrantVictoryRewardsAndProgress()
        {
            if (_victoryRewardsGranted)
            {
                Debug.LogWarning("[LevelCompositionRoot] Victory was reported again this run; rewards are not granted twice.", this);
                return;
            }

            _victoryRewardsGranted = true;

            LevelCompletedResult completionResult = BuildLevelCompletedResult();
            PlayerProfileService profile = _applicationServices?.PlayerProfileService;
            var grantedRewards = new List<VictoryReward>(10);
            var completedMissionTitles = new List<string>(4);
            var unlockedHonorTitles = new List<string>(2);
            bool newPersonalBest = false;
            int personalBestImprovement = 0;

            if (profile != null)
            {
                LevelProgressSnapshot progressBefore = profile.GetLevelProgress(completionResult.LevelId);
                bool isFirstCompletion = !progressBefore.IsCompleted;
                var context = new LevelRewardContext(completionResult.LevelId, _runId, completionResult.Stars,
                    completionResult.RemainingHpPercent, isFirstCompletion);

                profile.BeginBatch();
                try
                {
                    List<VictoryReward> battleLoot = null;
                    if (BattleLoot != null)
                    {
                        battleLoot = new List<VictoryReward>(6);
                        BattleLoot.CopyTotals(battleLoot);
                    }

                    new LevelRewardService(profile).TryGrantVictoryRewards(context,
                        _resolvedLevelDefinition != null ? _resolvedLevelDefinition.VictoryRewards : null, grantedRewards,
                        battleLoot,
                        _applicationServices.MetaModifiers != null
                            ? _applicationServices.MetaModifiers.GetBonus(AlienDefense.Meta.Modifiers.MetaStat.CoinBonus)
                            : 0f);
                    profile.SetLevelCompleted(completionResult);
                    profile.MarkDailyQuestCompleted(System.DateTime.UtcNow);
                    UnlockNextLevel(profile);

                    // Galactic Missions + personal leaderboard record: committed here, on the confirmed victory only,
                    // once per run id (a defeat or an abandoned run never reaches this point).
                    AlienDefense.Missions.BattleMissionReport missionReport = _battleMissions != null
                        ? _battleMissions.BuildReport(completionResult.LevelId, _runId, true, completionResult.RemainingHpPercent)
                        : new AlienDefense.Missions.BattleMissionReport(completionResult.LevelId, _runId, true,
                            completionResult.RemainingHpPercent, 0, 0, 0, 0, 0, 0, 0);
                    if (_applicationServices.Leaderboard != null && _applicationServices.Leaderboard.RecordVictory(missionReport) == AlienDefense.Leaderboards.RunValidation.Valid)
                    {
                        newPersonalBest = _applicationServices.Leaderboard.LastVictoryWasNewBest(out personalBestImprovement);
                    }
                    if (_applicationServices.Missions != null)
                    {
                        IReadOnlyList<AlienDefense.Missions.MissionDefinition> done = _applicationServices.Missions.ApplyVictory(missionReport);
                        for (int i = 0; i < done.Count; i++)
                        {
                            completedMissionTitles.Add(done[i].Title);
                            if (done[i].Category == AlienDefense.Missions.MissionCategory.Achievement) unlockedHonorTitles.Add(done[i].Title);
                        }
                    }
                }
                finally
                {
                    profile.EndBatch(); // one write for the whole win
                }

                // Presentation only: tells MainMenu which objective chests this win newly achieved, so it reveals
                // just those. Both counts come from the saved progress through the existing objective rule.
                _applicationServices.PendingObjectiveReveal.Set(
                    completionResult.LevelId,
                    AlienDefense.Meta.ObjectiveRewardService.CountAchieved(progressBefore),
                    AlienDefense.Meta.ObjectiveRewardService.CountAchieved(profile.GetLevelProgress(completionResult.LevelId)));
            }
            else
            {
                Debug.LogWarning("[LevelCompositionRoot] No player profile (level started without Bootstrap); the win " +
                    "is shown but no rewards can be saved.", this);
            }

            // The panel only shows what was granted right here - it can never hand a reward out a second time.
            LevelVictoryResult victoryResult = BuildVictoryResult(completionResult, grantedRewards, profile);
            victoryResult.AttachGalacticResult(completedMissionTitles, unlockedHonorTitles, newPersonalBest, personalBestImprovement);

            // Hand the same already-granted list to MainMenu purely so it can fly the icons into the HUD. Consuming
            // it there empties it, so reloading MainMenu never replays the shower and never re-adds anything.
            _applicationServices?.PendingRewards?.Set(victoryResult.Rewards);
            _applicationServices?.LiveOps?.Arena?.ReportSeasonXp("campaign_win", completionResult.LevelId + "@" + _runId);

            _gameStateUIController?.ShowVictoryResult(victoryResult);
        }

        /// <summary>One loot tracker per run (DNA from abductions, Boss Cores from bosses...). Off when the app has no
        /// MetaContentCatalog / BattleLootTable (a level started without Bootstrap).</summary>
        private void CreateBattleLootTracker()
        {
            if (BattleLoot != null)
            {
                BattleLoot.LootDropped -= HandleLootDropped;
                BattleLoot.Dispose();
                BattleLoot = null;
            }

            AlienDefense.Meta.Loot.BattleLootTable table = _applicationServices?.MetaContent != null
                ? _applicationServices.MetaContent.BattleLoot
                : null;
            if (table == null)
            {
                return;
            }

            BattleLoot = new AlienDefense.Meta.Loot.BattleLootTracker(table, _tractorBeamController, GetLootYieldBonus);
            BattleLoot.LootDropped += HandleLootDropped;
        }

        /// <summary>Permanent account bonuses (Research...) for this run: tower damage on every tower built, beam
        /// radius and capture speed on the UFO. Resolved once at level start.</summary>
        private void ApplyMetaModifiers()
        {
            AlienDefense.Meta.Modifiers.MetaModifierService modifiers = _applicationServices?.MetaModifiers;
            if (modifiers == null)
            {
                return;
            }

            TowerSpawner?.SetGlobalDamageMultiplier(modifiers.GetMultiplier(AlienDefense.Meta.Modifiers.MetaStat.TowerDamage));
            _tractorBeamController?.SetMetaMultipliers(
                modifiers.GetMultiplier(AlienDefense.Meta.Modifiers.MetaStat.BeamRadius),
                modifiers.GetMultiplier(AlienDefense.Meta.Modifiers.MetaStat.CaptureSpeed));

            if (_waveController != null)
            {
                _waveController.SetBossDamageMultiplier(modifiers.GetMultiplier(AlienDefense.Meta.Modifiers.MetaStat.BossDamage));
            }

            if (_player != null)
            {
                // Once at level start - not per frame.
                PlayerMovement movement = _player.GetComponent<PlayerMovement>();
                if (movement != null)
                {
                    movement.SetMetaSpeedMultiplier(modifiers.GetMultiplier(AlienDefense.Meta.Modifiers.MetaStat.MoveSpeed));
                }

                ApplyUfoEvolutionVisual();
                ApplySaucerVisual();
                ApplyUfoEquipmentVisual();
            }
        }

        /// <summary>The UFO model shows the evolution stage reached in the menu (scale + accent parts).</summary>
        private void ApplyUfoEvolutionVisual()
        {
            AlienDefense.Meta.Evolution.UfoEvolutionService evolution = _applicationServices?.UfoEvolution;
            UfoEvolutionVisual visual = _player.GetComponent<UfoEvolutionVisual>();
            if (evolution == null || visual == null)
            {
                return;
            }

            visual.Apply(evolution.Current);
            AlienDefense.Occlusion.UFOOcclusionFade fade = _player.GetComponent<AlienDefense.Occlusion.UFOOcclusionFade>();
            if (fade != null)
            {
                fade.RefreshRenderers(); // the accent parts fade with the body
            }
        }

        /// <summary>The UFO shows the saucer equipped in the Galactic Saucer Hangar (visual only: the hull look, glass
        /// tint and themed effects; movement, collider, beam and stats are the UFO_Player's own). Once at level start -
        /// equipping is a menu-only action, so the look is the confirmed equipment snapshot of this battle.</summary>
        private void ApplySaucerVisual()
        {
            AlienDefense.Meta.Saucers.SaucerService saucers = _applicationServices?.Saucers;
            AlienDefense.Player.Saucers.SaucerVisual visual = _player.GetComponentInChildren<AlienDefense.Player.Saucers.SaucerVisual>(true);
            if (saucers == null || visual == null)
            {
                return;
            }

            AlienDefense.Meta.Saucers.SaucerDefinition equipped = saucers.Equipped;
            visual.Apply(equipped != null && equipped.HullPrefab != null ? equipped : null, false);
            // the saucer's own tractor beam look (visual only; Galactic Scout keeps the identity green)
            UFOTractorBeamVisual beam = _player.GetComponentInChildren<UFOTractorBeamVisual>(true);
            if (beam != null)
            {
                beam.ApplyProfile(equipped != null ? equipped.Beam : null);
            }

            // the level-start takeoff in the saucer's colours + its rarity's pad effects (runs before the intro starts:
            // UFOFlightIntro is DefaultExecutionOrder 50)
            UFOTakeoffVFX takeoff = _ufoFlightIntro != null ? _ufoFlightIntro.TakeoffVfx : null;
            if (takeoff == null)
            {
                takeoff = FindFirstObjectByType<UFOTakeoffVFX>(FindObjectsInactive.Include);
            }

            if (takeoff != null)
            {
                takeoff.ApplyProfile(equipped != null ? equipped.Beam : null);
            }

            // the saucer's own movement joystick (visual only; the stick's input and feel are untouched)
            AlienDefense.UI.FloatingJoystickZone joystickZone = FindFirstObjectByType<AlienDefense.UI.FloatingJoystickZone>(FindObjectsInactive.Include);
            if (joystickZone != null && joystickZone.Joystick != null)
            {
                AlienDefense.UI.SaucerJoystickSkinView skin = AlienDefense.UI.SaucerJoystickSkinView.Attach(joystickZone.Joystick);
                skin.Apply(equipped != null ? equipped.Joystick : null);
            }
            AlienDefense.Occlusion.UFOOcclusionFade fade = _player.GetComponent<AlienDefense.Occlusion.UFOOcclusionFade>();
            if (fade != null)
            {
                fade.RefreshRenderers(); // the saucer hull fades with the body
            }
        }

        /// <summary>The UFO wears the pieces equipped in the Inventory (same UfoEquipmentVisual as the menu preview),
        /// once at level start - equipping is a menu-only action.</summary>
        private void ApplyUfoEquipmentVisual()
        {
            AlienDefense.Meta.InventoryService inventory = _applicationServices?.Inventory;
            UfoEquipmentVisual equipment = _player.GetComponent<UfoEquipmentVisual>();
            if (inventory == null || equipment == null)
            {
                return;
            }

            if (equipment.ApplyFrom(inventory))
            {
                AlienDefense.Occlusion.UFOOcclusionFade fade = _player.GetComponent<AlienDefense.Occlusion.UFOOcclusionFade>();
                if (fade != null)
                {
                    fade.RefreshRenderers(); // the parts fade with the body when a building hides the UFO
                }
            }
        }

        /// <summary>Extra loot fraction per resource from account bonuses (DNA Yield, Rare Sample, Scrap Salvage).</summary>
        private float GetLootYieldBonus(VictoryRewardType type)
        {
            AlienDefense.Meta.Modifiers.MetaModifierService modifiers = _applicationServices?.MetaModifiers;
            if (modifiers == null)
            {
                return 0f;
            }

            switch (type)
            {
                case VictoryRewardType.ZombieDna:
                case VictoryRewardType.MutantDna:
                    return modifiers.GetBonus(AlienDefense.Meta.Modifiers.MetaStat.DnaYield);
                case VictoryRewardType.BioSample:
                    return modifiers.GetBonus(AlienDefense.Meta.Modifiers.MetaStat.BioSampleYield);
                case VictoryRewardType.Scrap:
                    return modifiers.GetBonus(AlienDefense.Meta.Modifiers.MetaStat.ScrapYield);
                default:
                    return 0f;
            }
        }

        private void HandleLootDropped(VictoryRewardType type, int amount, Vector3 position, bool popup)
        {
            if (popup && _tractorBeamVisual != null && BattleLoot != null)
            {
                _tractorBeamVisual.ShowLootPopup(_applicationServices.MetaContent.BattleLoot.GetIcon(type), amount, position);
            }
        }

        /// <summary>Beating a level opens the next one in the catalog (the campaign's only unlock rule today).</summary>
        private void UnlockNextLevel(PlayerProfileService profile)
        {
            LevelCatalog catalog = _applicationServices?.LevelCatalog;
            if (catalog != null && catalog.TryGetNext(_resolvedLevelId, out LevelCatalogEntry next) && next.LevelId != null)
            {
                // Forward only: replaying an earlier level must not move the furthest unlocked level back.
                int current = string.IsNullOrEmpty(profile.HighestUnlockedLevelId) ? -1 : catalog.IndexOf(profile.HighestUnlockedLevelId);
                if (catalog.IndexOf(next.LevelId) > current)
                {
                    profile.SetHighestUnlockedLevel(next.LevelId);
                }
            }
        }

        /// <summary>Freezes what the victory panel prints: the granted rewards, the base-HP result and this match's
        /// damage breakdown (CombatStatsService, reset at the start of every run). Tower rows carry the tower's
        /// permanent upgrade tier as stars; sources without a tier (the UFO) carry none and hide them.</summary>
        private LevelVictoryResult BuildVictoryResult(LevelCompletedResult completionResult, List<VictoryReward> rewards,
            PlayerProfileService profile)
        {
            List<DamageResultEntry> damage = DamageReport != null ? DamageReport.Snapshot() : new List<DamageResultEntry>();

            bool hasNext = _applicationServices?.LevelCatalog != null
                && _applicationServices.LevelCatalog.TryGetNext(_resolvedLevelId, out LevelCatalogEntry _);

            return new LevelVictoryResult(
                completionResult.LevelId,
                BuildLevelDisplayName(),
                completionResult.Stars,
                BaseHealth != null && BaseHealth.MaxHealth > 0 && BaseHealth.CurrentHealth >= BaseHealth.MaxHealth,
                BaseHealth != null ? BaseHealth.CurrentHealth : 0,
                BaseHealth != null ? BaseHealth.MaxHealth : 0,
                rewards,
                damage,
                CombatStats != null ? CombatStats.TotalDamage : 0f,
                hasNext);
        }

        /// <summary>The match's damage rows with each tower's permanent upgrade tier as stars (when a profile is
        /// loaded; a level started without Bootstrap shows no stars).</summary>
        private BattleDamageReport CreateDamageReport()
        {
            PlayerProfileService profile = _applicationServices?.PlayerProfileService;
            if (profile == null)
            {
                return new BattleDamageReport(CombatStats);
            }

            var metaUpgrades = new TowerMetaUpgradeService(profile,
                _applicationServices.TowerCatalog != null ? _applicationServices.TowerCatalog.DefenseConfig : null);
            return new BattleDamageReport(CombatStats, tower => metaUpgrades.GetCurrentLevelIndex(tower) + 1);
        }

        /// <summary>A loss grants nothing (unchanged game rule), so the defeat screen shows the base HP left, the
        /// damage breakdown and an empty reward section. Shown once per run.</summary>
        private void ShowDefeatResult()
        {
            if (_defeatResultShown)
            {
                return;
            }

            _defeatResultShown = true;
            bool hasNext = _applicationServices?.LevelCatalog != null
                && _applicationServices.LevelCatalog.TryGetNext(_resolvedLevelId, out LevelCatalogEntry _);
            var result = new LevelVictoryResult(
                _resolvedLevelId,
                BuildLevelDisplayName(),
                0,
                false,
                BaseHealth != null ? BaseHealth.CurrentHealth : 0,
                BaseHealth != null ? BaseHealth.MaxHealth : 0,
                System.Array.Empty<VictoryReward>(),
                DamageReport != null ? DamageReport.Snapshot() : new List<DamageResultEntry>(),
                DamageReport != null ? DamageReport.TotalDamage : 0f,
                hasNext,
                isDefeat: true);
            _gameStateUIController?.ShowDefeatResult(result);
        }

        /// <summary>"CAMPAIGN LEVEL 2" from the catalog position; falls back to the level id when a level is run
        /// outside the campaign (the Editor-only development fallback, for instance).</summary>
        private string BuildLevelDisplayName()
        {
            LevelCatalog catalog = _applicationServices?.LevelCatalog;
            if (catalog != null)
            {
                for (int i = 0; i < catalog.Count; i++)
                {
                    LevelCatalogEntry entry = catalog.GetEntry(i);
                    if (entry != null && entry.LevelId == _resolvedLevelId)
                    {
                        return "CAMPAIGN LEVEL " + (i + 1);
                    }
                }
            }

            return string.IsNullOrEmpty(_resolvedLevelId) ? "LEVEL" : _resolvedLevelId.Replace("_", " ").ToUpperInvariant();
        }

        /// <summary>Placeholder star formula for Phase 13's save foundation: 3 stars for undamaged base, 2 for
        /// at least half base health remaining, 1 for a plain win. Also records remaining HP percent for
        /// MainMenu objectives (Clear / 50%+ / Perfect).</summary>
        private LevelCompletedResult BuildLevelCompletedResult()
        {
            int max = BaseHealth.MaxHealth;
            int remaining = max > 0
                ? Mathf.Clamp(BaseHealth.CurrentHealth, 0, max)
                : Mathf.Max(0, BaseHealth.CurrentHealth);
            // 100 means untouched: a base at 99.6% must not round up into a Perfect.
            int percent = max > 0
                ? (remaining >= max ? 100 : Mathf.Clamp(Mathf.RoundToInt(100f * remaining / max), 0, 99))
                : 0;

            int stars = 1;
            if (remaining >= max && max > 0)
            {
                stars = 3;
            }
            else if (max > 0 && remaining >= max / 2)
            {
                stars = 2;
            }

#if UNITY_EDITOR
            LevelProgressSnapshot previous = _applicationServices?.PlayerProfileService != null
                ? _applicationServices.PlayerProfileService.GetLevelProgress(_resolvedLevelId)
                : LevelProgressSnapshot.NotStarted(_resolvedLevelId);
            Debug.Log(
                $"[LevelResult] Level: {_resolvedLevelId} | Base HP: {remaining} / {max} | Remaining HP: {percent}% | " +
                $"Previous Best: {previous.BestRemainingHpPercent}% | New Best: {Mathf.Max(previous.BestRemainingHpPercent, percent)}% | " +
                $"Clear: True | 50%+: {percent >= 50} | Perfect: {percent >= 100}");
#endif

            return new LevelCompletedResult(_resolvedLevelId, stars, remaining, percent);
        }

        private void DespawnAllEnemies()
        {
            if (Enemies == null)
            {
                return;
            }

            while (Enemies.Count > 0)
            {
                EnemyController enemy = Enemies.GetAt(0);
                enemy.ForceResolve(EnemyResolveReason.LevelEnded);
            }
        }

        private void HandleWaveStarted(int waveNumber, int totalWaves)
        {
            GameFlow.BeginPlayingWave();
        }

        private void HandleWaveCompletedForFlow(int waveNumber)
        {
            if (waveNumber < _waveController.TotalWaveCount)
            {
                GameFlow.BeginPreparingWave();
            }
        }

        /// <summary>Runs after the audio system, because the cinematic plays its explosions through AudioService.</summary>
        private void InitializeVictoryCinematic()
        {
            if (_victoryCinematic == null || _waveController == null)
            {
                return;
            }

            _victoryCinematic.Initialize(_waveController, Vfx, _audioService);
        }

        /// <summary>The last enemy is gone. The finishing cinematic gets first refusal: while it plays the level is
        /// still PlayingWave (so nothing despawns the boss body or opens the victory panel underneath it), and it
        /// calls back when the win may be reported. Without a cinematic - or if it declines - this is the original
        /// immediate ReportVictory.</summary>
        private void HandleAllWavesCompleted()
        {
            // Killing the boss wins even with escorts or minions still alive (WaveController closes the encounter on
            // the kill). Clear them now, so nothing can walk into the base - or keep the fight going - behind the
            // victory cinematic. The boss body is already out of the registry, held by the cinematic.
            DespawnAllEnemies();

            if (_victoryCinematic != null && _victoryCinematic.TryPlay(ReportVictoryAfterCinematic))
            {
                return;
            }

            GameFlow.ReportVictory();
        }

        private void ReportVictoryAfterCinematic()
        {
            GameFlow.ReportVictory();
        }

        private void HandleBossSpawned(EnemyController boss, BossController bossController)
        {
            bossController.Initialize(_waveController);
        }

        /// <summary>The final boss got through: that is a loss, never the "encounter cleared" victory.</summary>
        private void HandleBossReachedBase()
        {
            GameFlow.ReportDefeat();
        }
    }
}
