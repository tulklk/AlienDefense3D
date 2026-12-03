using System;
using System.Collections.Generic;
using AlienDefense.Base;
using AlienDefense.Core;
using AlienDefense.Data;
using AlienDefense.Missions;
using AlienDefense.Towers;
using AlienDefense.Waves;
using UnityEngine;

namespace AlienDefense.LiveOps
{
    /// <summary>Numbers of one finished mode battle, sent to galactic_events "finish". The server re-checks every value against
    /// its own clock and bounds and computes the score itself; <see cref="EstimatedScore"/> is presentation only.</summary>
    public sealed class ModeBattleReport
    {
        public string Outcome;
        public int WavesCleared;
        public int Kills;
        public int Bosses;
        public int BossHpPercent;
        public int Seconds;
        public int BaseHpPercent;
        public int TowersBuilt;
        public int Upgrades;
        public readonly List<string> Objectives = new List<string>(4);
        public int EstimatedScore;

        public FinishRequest ToRequest(string sessionId)
        {
            var r = new FinishRequest
            {
                sessionId = sessionId, outcome = Outcome, waves = WavesCleared, kills = Kills, bosses = Bosses, bossHpPct = BossHpPercent,
                seconds = Seconds, baseHpPct = BaseHpPercent, towersBuilt = TowersBuilt, upgrades = Upgrades,
            };
            r.objectives.AddRange(Objectives);
            return r;
        }
    }

    /// <summary>Runs one mode battle inside the normal level: builds the in-memory LevelDefinition variant (waves, boss,
    /// multipliers), filters the tower list, guards builds / upgrades, keeps the clock (time limits), drives the Boss Hunt
    /// director, tracks objectives and turns the end of the battle into a ModeBattleReport. Owned by LevelCompositionRoot for
    /// exactly one level; never touches the campaign save (no campaign rewards, no level unlocks).</summary>
    public sealed class GameModeRuntime : IDisposable
    {
        private readonly List<UnityEngine.Object> _runtimeAssets = new List<UnityEngine.Object>(64);
        private WaveController _waves;
        private BaseHealthService _base;
        private GameFlowController _flow;
        private BattleMissionTracker _tracker;
        private BossHuntDirector _boss;
        private Func<int> _activeTowers;
        private int _wavesCleared;
        private bool _timedOut;
        private bool _ended;
        private bool _started;

        private GameModeRuntime(BattleTicket ticket, GameModeDefinition mode, ModeRules rules)
        {
            Ticket = ticket;
            Mode = mode;
            Rules = rules;
        }

        public BattleTicket Ticket { get; }
        public GameModeDefinition Mode { get; }
        public ModeRules Rules { get; }
        public float Elapsed { get; private set; }
        public BossHuntDirector Boss => _boss;
        public int WavesCleared => _wavesCleared;
        public int CurrentWave => _waves != null ? Mathf.Max(1, _waves.CurrentWaveNumber) : 1;
        public int TotalWaves => _waves != null ? _waves.TotalWaveCount : 0;
        public int Kills => _tracker != null ? _tracker.ZombiesDefeated : 0;
        public bool HasTimeLimit => Rules.TimeLimitSeconds > 0f;
        public float TimeLeft => HasTimeLimit ? Mathf.Max(0f, Rules.TimeLimitSeconds - Elapsed) : 0f;
        public bool IsEnded => _ended;
        public ModeBattleReport Report { get; private set; }

        /// <summary>Raised once when the battle has ended and the report is ready.</summary>
        public event Action<ModeBattleReport> Ended;

        /// <summary>Null (with a reason) when the ticket's mode is unknown, invalid in this build or its map is missing - the
        /// level then refuses to start instead of playing something else.</summary>
        public static GameModeRuntime TryCreate(BattleTicket ticket, GameModeCatalog catalog, LevelCatalog levels, out string error)
        {
            error = string.Empty;
            if (ticket == null) { error = "no ticket"; return null; }
            if (catalog == null || !catalog.TryGet(ticket.ModeId, out GameModeDefinition mode)) { error = "mode '" + ticket.ModeId + "' not in this build"; return null; }
            error = mode.Validate(id => levels != null && levels.TryResolve(id, out _));
            if (error.Length > 0) return null;
            if (!mode.SupportsDifficulty(ticket.Difficulty)) { error = "difficulty not supported"; return null; }
            return new GameModeRuntime(ticket, mode, ModeRules.Resolve(mode, ticket));
        }

        /// <summary>The map's LevelDefinition turned into this mode's battle (in memory; the asset is untouched).</summary>
        public LevelDefinition BuildLevel(LevelDefinition map)
        {
            WaveDefinition[] waves;
            BossEncounterDefinition boss = null;
            ContinuousInvasionDefinition invasion = null;
            float healthStep = -1f;
            if ((Mode.Kind == GameModeKind.BossHunt || Mode.Kind == GameModeKind.ClanBoss) && Mode.BossHunt != null)
            {
                BossHuntEncounterDefinition hunt = Mode.BossHunt;
                waves = hunt.WarmupWaves > 0 ? EndlessWaveGenerator.Generate(hunt.Warmup, Rules.Seed, hunt.WarmupWaves, Rules.WaveCountFactor) : Array.Empty<WaveDefinition>();
                if (waves.Length == 0)
                {
                    // WaveController needs at least one wave: a single small pack of the first escort type opens the hunt.
                    EnemySpawnEntry first = hunt.Escorts != null && hunt.Escorts.Length > 0 ? hunt.Escorts[0] : null;
                    if (first != null && first.IsValid)
                    {
                        waves = new[] { WaveDefinition.CreateRuntime("hunt_open", "Wave 1", new[] { EnemySpawnGroup.CreateRuntime(new[] { EnemySpawnEntry.CreateRuntime(first.EnemyDefinition, 3) }, 0f, 1f, false) }, 3f) };
                    }
                }

                boss = BossEncounterDefinition.CreateRuntime(hunt.FormationTemplate != null ? hunt.FormationTemplate : map.BossEncounter, hunt.Boss, hunt.Escorts, 0f, false);
                _runtimeAssets.Add(boss);
                healthStep = 0.05f;
            }
            else if (Mode.WaveSource == ModeWaveSource.Generated)
            {
                int count = Mathf.Clamp(Rules.TargetWaves > 0 ? Rules.TargetWaves : Mode.Waves.MaxWaves, 1, Mode.Waves.MaxWaves);
                waves = EndlessWaveGenerator.Generate(Mode.Waves, Rules.Seed, count, Rules.WaveCountFactor);
                if (Rules.ExtraElites > 0) waves = AddEliteSurge(waves);
                healthStep = Mode.Waves.BoundedHealthStep(count);
                if (Mode.BossHunt != null && Mode.BossHunt.IsValid)
                {
                    boss = BossEncounterDefinition.CreateRuntime(Mode.BossHunt.FormationTemplate != null ? Mode.BossHunt.FormationTemplate : map.BossEncounter,
                        Mode.BossHunt.Boss, Mode.BossHunt.Escorts, 0f, false);
                    _runtimeAssets.Add(boss);
                }
            }
            else
            {
                // MapCampaign: the map's own content with the mode's strength / tower rules.
                waves = new WaveDefinition[map.HasContinuousInvasion ? 0 : map.WaveCount];
                for (int i = 0; i < waves.Length; i++) waves[i] = map.GetWave(i);
                boss = map.BossEncounter;
                invasion = map.ContinuousInvasion;
            }

            foreach (WaveDefinition w in waves) if (w != null && (w.hideFlags & HideFlags.DontSave) != 0) _runtimeAssets.Add(w);
            int start = Mode.StartingResource >= 0 ? Mode.StartingResource : map.StartingResource;
            start = Mathf.Max(0, Mathf.RoundToInt(start * Mathf.Clamp(Rules.StartEnergyFactor, 0.4f, 1f)));
            LevelDefinition variant = map.CreateModeVariant(waves, boss, invasion, start, Rules.HealthMultiplier, Rules.SpeedMultiplier,
                Rules.DamageMultiplier, healthStep, Mode.Kind == GameModeKind.EndlessSurvival ? Mathf.Max(map.MaxAliveEnemies, 18) : 0);
            _runtimeAssets.Add(variant);
            return variant;
        }

        private WaveDefinition[] AddEliteSurge(WaveDefinition[] waves)
        {
            EndlessWaveTemplate t = Mode.Waves;
            if (t.Elites == null || t.Elites.Length == 0) return waves;
            for (int i = 0; i < waves.Length; i++)
            {
                var groups = new List<EnemySpawnGroup>(waves[i].SpawnGroupCount + 1);
                for (int g = 0; g < waves[i].SpawnGroupCount; g++) groups.Add(waves[i].GetSpawnGroup(g));
                int pick = ((Rules.Seed + i) % t.Elites.Length + t.Elites.Length) % t.Elites.Length;
                var entry = EnemySpawnEntry.CreateRuntime(t.Elites[pick], Rules.ExtraElites);
                groups.Add(EnemySpawnGroup.CreateRuntime(new[] { entry }, 4f, 1.5f, false));
                string id = waves[i].Id, title = waves[i].DisplayName;
                DestroyAsset(waves[i]);
                waves[i] = WaveDefinition.CreateRuntime(id, title, groups.ToArray(), t.PreparationSeconds);
            }

            return waves;
        }

        /// <summary>Tower Challenge / restricted modes: only the allowed ids stay buildable (never an empty list - with no
        /// allowed tower unlocked the restriction is dropped so the battle stays playable, and the log says so).</summary>
        public TowerDefinition[] FilterTowers(TowerDefinition[] towers)
        {
            string[] allowed = Ticket.AllowedTowerIds.Count > 0 ? new List<string>(Ticket.AllowedTowerIds).ToArray() : Mode.AllowedTowerIds;
            if (towers == null || allowed.Length == 0) return towers;
            var kept = new List<TowerDefinition>(towers.Length);
            foreach (TowerDefinition t in towers) if (t != null && Array.IndexOf(allowed, t.Id) >= 0) kept.Add(t);
            if (kept.Count == 0)
            {
                Debug.LogWarning("[GameMode] none of the allowed towers of " + Mode.ModeId + " is unlocked; restriction dropped for this battle.");
                return towers;
            }

            return kept.ToArray();
        }

        public void AttachTowerGuards(AlienDefense.Building.EnergyTowerTransactionService transactions, Func<int> activeTowers)
        {
            _activeTowers = activeTowers;
            if (transactions == null) return;
            if (Rules.MaxTowers > 0) transactions.BuildGuard = _ => _activeTowers == null || _activeTowers() < Rules.MaxTowers;
            if (Rules.MaxTowerLevel > 0) transactions.UpgradeGuard = tower => tower != null && tower.CurrentLevelIndex + 1 < Rules.MaxTowerLevel;
        }

        public int TowersLeft => Rules.MaxTowers > 0 && _activeTowers != null ? Mathf.Max(0, Rules.MaxTowers - _activeTowers()) : -1;

        /// <summary>Called once the wave system exists. Boss Hunt gets its director here (before the boss can spawn).</summary>
        public void Begin(WaveController waves, BaseHealthService baseHealth, GameFlowController flow, BattleMissionTracker tracker)
        {
            if (_started) return;
            _started = true;
            _waves = waves;
            _base = baseHealth;
            _flow = flow;
            _tracker = tracker;
            Ticket.State = BattleSessionState.Ready;
            if (_waves != null) _waves.WaveCompleted += HandleWaveCompleted;
            BossHuntEncounterDefinition hunt = Mode.BossHunt;
            if (hunt != null && hunt.IsValid && _waves != null)
            {
                _boss = new BossHuntDirector(hunt, _waves, _base, Rules.BossAttackIntervalMultiplier, Rules.BossHealthMultiplier);
            }
        }

        private void HandleWaveCompleted(int waveNumber) => _wavesCleared = Mathf.Max(_wavesCleared, waveNumber);

        /// <summary>Scaled time (pause / x2 speed behave like the campaign). Only counts while combat runs.</summary>
        public void Tick(float dt)
        {
            if (_ended || _flow == null) return;
            if (_flow.CurrentState != GameState.PlayingWave && _flow.CurrentState != GameState.PreparingWave) return;
            if (_waves == null || _waves.CurrentWaveIndex < 0) return; // countdown / intro still running
            if (Ticket.State == BattleSessionState.Ready) Ticket.State = BattleSessionState.InProgress;
            Elapsed += dt;
            _boss?.Tick(dt);
            if (HasTimeLimit && Elapsed >= Rules.TimeLimitSeconds && !_timedOut)
            {
                _timedOut = true;
                if (Mode.Victory == ModeVictoryCondition.SurviveTime) _flow.ReportVictory();
                else _flow.ReportDefeat();
            }
        }

        /// <summary>LevelCompositionRoot calls this instead of the campaign reward path when the battle reaches Victory / Defeat.</summary>
        public ModeBattleReport Finish(bool victory)
        {
            if (_ended) return Report;
            _ended = true;
            var report = new ModeBattleReport
            {
                Outcome = victory ? "victory" : _timedOut ? "timeout" : "defeat",
                WavesCleared = victory && Mode.Kind != GameModeKind.BossHunt ? Mathf.Max(_wavesCleared, TotalWaves) : _wavesCleared,
                Kills = _tracker != null ? _tracker.ZombiesDefeated : 0,
                Bosses = _tracker != null ? _tracker.MiniBossesDefeated + _tracker.FinalBossesDefeated : 0,
                BossHpPercent = _boss != null ? _boss.BossHealthPercent : 0,
                Seconds = Mathf.Clamp(Mathf.RoundToInt(Elapsed), 0, 24 * 3600),
                BaseHpPercent = _base != null && _base.MaxHealth > 0 ? Mathf.Clamp(Mathf.RoundToInt(100f * _base.CurrentHealth / _base.MaxHealth), 0, 100) : 0,
                TowersBuilt = _tracker != null ? _tracker.TowersBuilt : 0,
                Upgrades = _tracker != null ? _tracker.TowersUpgraded : 0,
            };
            if (_boss != null && _boss.BossDefeated) report.BossHpPercent = 0;
            foreach (CosmicObjective o in Mode.Objectives)
            {
                if (IsObjectiveDone(o, report, victory)) report.Objectives.Add(o.Id);
            }

            report.EstimatedScore = EstimateScore(Mode.Kind, report, victory, TimeLeft);
            Report = report;
            Ticket.State = victory ? BattleSessionState.Completed : BattleSessionState.Failed;
            Ended?.Invoke(report);
            return report;
        }

        public bool IsObjectiveDone(CosmicObjective o, ModeBattleReport report, bool victory)
        {
            if (o == null) return false;
            switch (o.Kind)
            {
                case CosmicObjectiveKind.DefeatEnemies: return report.Kills >= o.Target;
                case CosmicObjectiveKind.ReachWave: return report.WavesCleared >= o.Target;
                case CosmicObjectiveKind.BaseHpAtLeast: return victory && report.BaseHpPercent >= o.Target;
                case CosmicObjectiveKind.DefeatBoss: return report.Bosses >= o.Target || (_boss != null && _boss.BossDefeated);
                case CosmicObjectiveKind.UpgradeTowers: return report.Upgrades >= o.Target;
                default: return false;
            }
        }

        /// <summary>Live objective progress for the HUD (current, target).</summary>
        public Vector2Int ObjectiveProgress(CosmicObjective o)
        {
            if (o == null) return Vector2Int.zero;
            switch (o.Kind)
            {
                case CosmicObjectiveKind.DefeatEnemies: return new Vector2Int(Mathf.Min(Kills, o.Target), o.Target);
                case CosmicObjectiveKind.ReachWave: return new Vector2Int(Mathf.Min(_wavesCleared, o.Target), o.Target);
                case CosmicObjectiveKind.UpgradeTowers: return new Vector2Int(Mathf.Min(_tracker != null ? _tracker.TowersUpgraded : 0, o.Target), o.Target);
                case CosmicObjectiveKind.DefeatBoss: return new Vector2Int(_boss != null && _boss.BossDefeated ? o.Target : Mathf.Min(_tracker != null ? _tracker.MiniBossesDefeated + _tracker.FinalBossesDefeated : 0, o.Target), o.Target);
                case CosmicObjectiveKind.BaseHpAtLeast:
                    int hp = _base != null && _base.MaxHealth > 0 ? Mathf.RoundToInt(100f * _base.CurrentHealth / _base.MaxHealth) : 0;
                    return new Vector2Int(hp, o.Target);
                default: return Vector2Int.zero;
            }
        }

        /// <summary>Same formula as galactic_events.js scoreOf (the server's value is the one that counts).</summary>
        public static int EstimateScore(GameModeKind kind, ModeBattleReport r, bool victory, float timeLeft)
        {
            long score;
            switch (kind)
            {
                case GameModeKind.EndlessSurvival:
                case GameModeKind.ZombieInvasion:
                    score = r.WavesCleared * 1000L + r.Kills * 10L + (victory ? 5000L : 0L);
                    break;
                case GameModeKind.BossHunt:
                case GameModeKind.ClanBoss:
                    score = victory ? 10000L + (long)Mathf.Max(0f, timeLeft) * 10L : (100 - Mathf.Clamp(r.BossHpPercent, 0, 100)) * 60L;
                    break;
                case GameModeKind.GoldRush:
                    score = r.Kills * 10L + r.WavesCleared * 300L;
                    break;
                case GameModeKind.CosmicTreasure:
                    score = r.Objectives.Count * 2000L + r.Kills * 5L;
                    break;
                default:
                    score = victory ? 5000L + r.BaseHpPercent * 20L + r.Kills * 5L : r.WavesCleared * 300L + r.Kills * 5L;
                    break;
            }

            return (int)Math.Max(0L, Math.Min(score, 10_000_000L));
        }

        /// <summary>Runtime-created assets: Destroy in play, DestroyImmediate in the Editor (tests / tools).</summary>
        public static void DestroyAsset(UnityEngine.Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(o);
            else UnityEngine.Object.DestroyImmediate(o);
        }

        public void Dispose()
        {
            if (_waves != null) _waves.WaveCompleted -= HandleWaveCompleted;
            _boss?.Dispose();
            _boss = null;
            foreach (UnityEngine.Object o in _runtimeAssets) if (o != null) DestroyAsset(o);
            _runtimeAssets.Clear();
        }
    }
}
