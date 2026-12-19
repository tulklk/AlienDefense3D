using AlienDefense.Audio;
using AlienDefense.Base;
using AlienDefense.Building;
using AlienDefense.Enemies;
using AlienDefense.Player;
using AlienDefense.Towers;
using AlienDefense.Waves;
using UnityEngine;

namespace AlienDefense.Core
{
    /// <summary>Battle side of Galactic Audio, created by LevelCompositionRoot (plain class, no singleton). Listens to the
    /// real gameplay events and never changes them:
    ///  * adaptive music: Preparation before the first wave, Combat (or the event mode's track) once a wave runs,
    ///    High Intensity on the final wave or when the base drops under 30 % HP, Boss when a boss spawns, then
    ///    Victory / Defeat. Music changes on these state changes only - never per enemy;
    ///  * flow: 3-2-1 countdown, wave start / complete, final wave, boss warning (with ducking), base hits (rate-limited),
    ///    base critical alarm (once), victory / defeat;
    ///  * towers: build / upgrade / sell, and a TowerAudioEmitter per built tower (attack + impact from its profile);
    ///  * UFO: engine hover loop whose pitch / volume follow the real flight speed, tractor beam start / loop / stop while
    ///    the beam is really capturing, absorb / energy / prop pickups, missile volleys, cargo full;
    ///  * enemies: death at the enemy position (cooldown + concurrency from the catalog), boss roar and boss death, and an
    ///    occasional zombie groan while a wave runs (one voice, never one per zombie).
    /// Battle pause pauses world sounds (music goes on); everything unsubscribes in Dispose.</summary>
    public sealed class BattleAudioDirector
    {
        private const float CriticalHealth = 0.3f;

        private readonly GalacticAudio _audio;
        private readonly MusicCue _combatCue;
        private WaveController _waves;
        private GameFlowController _flow;
        private BaseHealthService _baseHealth;
        private BuildService _build;
        private TowerUpgradeService _upgrade;
        private TowerSellService _sell;
        private UFOTractorBeamController _beam;
        private PlayerMovement _movement;
        private PlayerMissileController _missiles;
        private GalacticAudio.Loop _hover, _beamLoop;
        private float _lastBaseHit = float.NegativeInfinity;
        private bool _critical, _boss, _ended;
        private int _lastCountdown = -1;
        private float _groanTimer = 8f;
        private int _lastHealth = int.MaxValue;

        public BattleAudioDirector(GalacticAudio audio, MusicCue combatCue = MusicCue.Combat)
        {
            _audio = audio;
            _combatCue = combatCue == MusicCue.None ? MusicCue.Combat : combatCue;
        }

        public void Initialize(WaveController waves, GameFlowController flow, BaseHealthService baseHealth, BuildService build,
            TowerUpgradeService upgrade, TowerSellService sell, UFOTractorBeamController beam, PlayerMovement movement, PlayerMissileController missiles)
        {
            Dispose();
            if (_audio == null) return;
            _waves = waves;
            _flow = flow;
            _baseHealth = baseHealth;
            _build = build;
            _upgrade = upgrade;
            _sell = sell;
            _beam = beam;
            _movement = movement;
            _missiles = missiles;

            if (_waves != null)
            {
                _waves.WaveStarted += HandleWaveStarted;
                _waves.WaveCompleted += HandleWaveCompleted;
                _waves.PreparationTimeChanged += HandlePreparation;
                _waves.BossSpawned += HandleBossSpawned;
            }

            if (_flow != null) _flow.GameStateChanged += HandleGameState;
            if (_baseHealth != null) _baseHealth.HealthChanged += HandleBaseHealth;
            if (_build != null) _build.BuildCompleted += HandleBuilt;
            if (_upgrade != null) _upgrade.TowerUpgraded += HandleUpgraded;
            if (_sell != null) _sell.TowerSold += HandleSold;
            if (_beam != null)
            {
                _beam.ActiveCaptureCountChanged += HandleCaptureCount;
                _beam.EnemyCaptureCompleted += HandleAbsorbed;
                _beam.EnergyPickupCollected += HandleEnergy;
                _beam.PropAbsorbed += HandleProp;
                _beam.EnergyCargoFullRefused += HandleCargoFull;
            }

            if (_missiles != null) _missiles.VolleyFired += HandleVolley;
            AlienDefense.UI.VictoryAlienDisplay.FirstCheerPeak += HandleVictoryCheer;
            EnemyController.AnyResolved += HandleEnemyResolved;
            _audio.AddTicker(Tick);

            _audio.PlayMusic(MusicCue.Preparation);
            _audio.Play(AudioIds.UfoPowerOn);
            if (_movement != null)
            {
                _hover = _audio.StartLoop(AudioIds.UfoHover, 1.2f);
                PlayerMovement movement2 = _movement;
                _hover?.Drive(() => 0.45f + 0.55f * movement2.Speed01, () => 0.92f + 0.22f * movement2.Speed01);
            }
        }

        // ------------------------------------------------------------------ flow / music

        /// <summary>The alien's fists hit the top for the first time: one accent over the victory music (never repeated).</summary>
        private void HandleVictoryCheer() => _audio.Play(AudioIds.RewardQuest);

        private void HandleGameState(GameState previous, GameState next)
        {
            _audio.SetBattlePaused(next == GameState.Paused);
            if (next == GameState.Victory || next == GameState.Defeat)
            {
                if (_ended) return;
                _ended = true;
                StopUfoLoops();
                _audio.Duck(0.3f, 2.5f);
                _audio.Play(next == GameState.Victory ? AudioIds.Victory : AudioIds.Defeat);
                _audio.PlayMusic(next == GameState.Victory ? MusicCue.Victory : MusicCue.Defeat);
            }
        }

        private void HandleWaveStarted(int wave, int total)
        {
            _lastCountdown = -1;
            bool final = total > 1 && wave >= total;
            _audio.Play(final ? AudioIds.FinalWave : AudioIds.WaveStart);
            if (!_boss) _audio.PlayMusic(final || _critical ? MusicCue.HighIntensity : _combatCue);
        }

        private void HandleWaveCompleted(int wave) => _audio.Play(AudioIds.WaveComplete);

        /// <summary>3-2-1 ticks on the real preparation timer (one per whole second, once each).</summary>
        private void HandlePreparation(float remaining)
        {
            int second = Mathf.CeilToInt(remaining);
            if (second >= 1 && second <= 3 && second != _lastCountdown)
            {
                _lastCountdown = second;
                _audio.Play(AudioIds.Countdown);
            }
        }

        private void HandleBossSpawned(EnemyController enemy, BossController boss)
        {
            _boss = true;
            _audio.Duck(0.35f, 2f);
            _audio.Play(AudioIds.BossWarning);
            if (enemy != null) _audio.PlayAt(AudioIds.BossRoar, enemy.transform.position);
            _audio.PlayMusic(MusicCue.Boss);
        }

        private void HandleBaseHealth(int current, int max)
        {
            if (current < _lastHealth && Time.unscaledTime - _lastBaseHit > 0.5f)
            {
                _lastBaseHit = Time.unscaledTime;
                _audio.Play(AudioIds.BaseHit);
            }

            _lastHealth = current;
            if (!_critical && max > 0 && current > 0 && current <= max * CriticalHealth)
            {
                _critical = true;
                _audio.Play(AudioIds.BaseCritical);
                if (!_boss && !_ended) _audio.PlayMusic(MusicCue.HighIntensity);
            }
        }

        // ------------------------------------------------------------------ towers

        private void HandleBuilt(BuildNode node, TowerController tower)
        {
            _audio.Play(AudioIds.Build);
            if (tower == null || _audio.Catalog == null) return;
            TowerAudioEmitter emitter = tower.GetComponent<TowerAudioEmitter>() ?? tower.gameObject.AddComponent<TowerAudioEmitter>();
            string id = tower.Definition != null ? tower.Definition.Id : null;
            emitter.Initialize(_audio, _audio.Catalog.Tower(id));
        }

        private void HandleUpgraded(TowerController tower) => _audio.Play(AudioIds.Upgrade);

        private void HandleSold(TowerController tower) => _audio.Play(AudioIds.Sell);

        // ------------------------------------------------------------------ UFO

        private void HandleCaptureCount(int count)
        {
            if (count > 0 && (_beamLoop == null || !_beamLoop.IsPlaying))
            {
                _audio.Play(AudioIds.UfoBeamStart);
                _beamLoop = _audio.StartLoop(AudioIds.UfoBeamLoop, 0.25f);
            }
            else if (count == 0 && _beamLoop != null)
            {
                _audio.StopLoop(_beamLoop, 0.35f);
                _beamLoop = null;
                _audio.Play(AudioIds.UfoBeamStop);
            }
        }

        private void HandleAbsorbed(EnemyController enemy) => _audio.Play(AudioIds.UfoAbsorb);

        private void HandleEnergy(AlienDefense.Pickups.EnergyPickupController pickup) => _audio.Play(AudioIds.UfoEnergy);

        private void HandleProp(AlienDefense.Environment.TractorAbsorbableProp prop) => _audio.Play(AudioIds.UfoAbsorbProp);

        private void HandleCargoFull() => _audio.Play(AudioIds.UfoCargoFull);

        private void HandleVolley(int rockets) => _audio.Play(AudioIds.UfoMissile);

        private void StopUfoLoops()
        {
            _audio.StopLoop(_hover, 0.8f);
            _audio.StopLoop(_beamLoop, 0.3f);
            _hover = null;
            _beamLoop = null;
        }

        // ------------------------------------------------------------------ enemies

        private void HandleEnemyResolved(EnemyController enemy, EnemyResolveReason reason)
        {
            if (enemy == null || reason != EnemyResolveReason.Defeated) return;
            bool boss = enemy.BossController != null;
            _audio.PlayAt(boss ? AudioIds.BossDeath : AudioIds.ZombieDeath, enemy.transform.position);
        }

        /// <summary>One occasional groan while a wave runs (2D, Enemy bus) - the horde is heard, never one voice per zombie.</summary>
        private void Tick(float dt)
        {
            if (_ended || _flow == null || _flow.CurrentState != GameState.PlayingWave) return;
            _groanTimer -= dt;
            if (_groanTimer > 0f) return;
            _groanTimer = Random.Range(6f, 11f);
            _audio.Play(AudioIds.ZombieGroan);
        }

        public void Dispose()
        {
            if (_waves != null)
            {
                _waves.WaveStarted -= HandleWaveStarted;
                _waves.WaveCompleted -= HandleWaveCompleted;
                _waves.PreparationTimeChanged -= HandlePreparation;
                _waves.BossSpawned -= HandleBossSpawned;
            }

            AlienDefense.UI.VictoryAlienDisplay.FirstCheerPeak -= HandleVictoryCheer;
            if (_flow != null) _flow.GameStateChanged -= HandleGameState;
            if (_baseHealth != null) _baseHealth.HealthChanged -= HandleBaseHealth;
            if (_build != null) _build.BuildCompleted -= HandleBuilt;
            if (_upgrade != null) _upgrade.TowerUpgraded -= HandleUpgraded;
            if (_sell != null) _sell.TowerSold -= HandleSold;
            if (_beam != null)
            {
                _beam.ActiveCaptureCountChanged -= HandleCaptureCount;
                _beam.EnemyCaptureCompleted -= HandleAbsorbed;
                _beam.EnergyPickupCollected -= HandleEnergy;
                _beam.PropAbsorbed -= HandleProp;
                _beam.EnergyCargoFullRefused -= HandleCargoFull;
            }

            if (_missiles != null) _missiles.VolleyFired -= HandleVolley;
            EnemyController.AnyResolved -= HandleEnemyResolved;
            if (_audio != null)
            {
                _audio.RemoveTicker(Tick);
                StopUfoLoops();
                _audio.SetBattlePaused(false);
            }

            _waves = null;
            _flow = null;
            _baseHealth = null;
            _build = null;
            _upgrade = null;
            _sell = null;
            _beam = null;
            _missiles = null;
        }
    }
}
