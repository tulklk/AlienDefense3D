using System;
using System.Collections.Generic;
using AlienDefense.Base;
using AlienDefense.Enemies;
using AlienDefense.Waves;
using UnityEngine;

namespace AlienDefense.LiveOps
{
    /// <summary>Drives a Boss Hunt boss once its encounter is released: phase changes by boss health, telegraphed attacks
    /// (announced TelegraphSeconds before they land), summoned packs through WaveController.SpawnTrackedEnemy (so they count,
    /// pool and despawn like every wave enemy), shield windows through the boss's incoming-damage multiplier (restored to the
    /// account Boss Damage bonus afterwards) and base strikes weakened by every defeated pack member. Plain C#, ticked by
    /// GameModeRuntime in scaled time (pause freezes it).</summary>
    public sealed class BossHuntDirector : IDisposable
    {
        private readonly BossHuntEncounterDefinition _encounter;
        private readonly WaveController _waves;
        private readonly BaseHealthService _base;
        private readonly float _intervalMultiplier;
        private readonly float _bossHealthMultiplier;
        private readonly List<EnemyController> _lastPack = new List<EnemyController>(12);
        private float[] _nextAt = Array.Empty<float>();
        private float[] _telegraphAt = Array.Empty<float>();
        private bool[] _announced = Array.Empty<bool>();
        private EnemyController _boss;
        private int _phase = -1;
        private float _clock;
        private float _enrage = 1f;
        private float _shieldUntil = -1f;
        private int _lastPackSize;
        private bool _active;

        public BossHuntDirector(BossHuntEncounterDefinition encounter, WaveController waves, BaseHealthService baseHealth, float intervalMultiplier, float bossHealthMultiplier)
        {
            _encounter = encounter;
            _waves = waves;
            _base = baseHealth;
            _intervalMultiplier = Mathf.Clamp(intervalMultiplier, 0.25f, 4f);
            _bossHealthMultiplier = Mathf.Clamp(bossHealthMultiplier, 0.1f, 10f);
            if (_waves != null)
            {
                _waves.BossEncounterSpawned += HandleBossSpawned;
                _waves.BossEncounterActivated += HandleActivated;
            }
        }

        /// <summary>(title, seconds) of the attack being charged - the HUD shows it as a warning banner.</summary>
        public event Action<string, float> Telegraphed;

        /// <summary>New phase title ("PHASE 2 - ENRAGED").</summary>
        public event Action<string> PhaseChanged;

        public bool IsActive => _active;
        public bool BossDefeated { get; private set; }
        public bool BossSpawned => _boss != null;
        public int PhaseIndex => Mathf.Max(0, _phase);
        public string PhaseTitle => _phase >= 0 && _phase < _encounter.Phases.Length ? _encounter.Phases[_phase].Title : string.Empty;
        public bool ShieldActive => _shieldUntil > _clock;

        /// <summary>Boss health left, 0..100 (100 before it appears).</summary>
        public int BossHealthPercent
        {
            get
            {
                if (BossDefeated) return 0;
                if (_boss == null || _boss.Health == null || _boss.Health.MaximumHealth <= 0f) return 100;
                return Mathf.Clamp(Mathf.CeilToInt(100f * _boss.Health.CurrentHealth / _boss.Health.MaximumHealth), 0, 100);
            }
        }

        private void HandleBossSpawned(EnemyController boss, IReadOnlyList<EnemyController> group)
        {
            _boss = boss;
            if (_boss != null && _boss.Health != null && !Mathf.Approximately(_bossHealthMultiplier, 1f))
            {
                _boss.Health.Initialize(_boss.Health.MaximumHealth * _bossHealthMultiplier);
            }

            if (_boss != null && _boss.Health != null) _boss.Health.Died += HandleBossDied;
        }

        private void HandleActivated()
        {
            if (_boss == null || _active) return;
            _active = true;
            _clock = 0f;
            EnterPhase(0);
        }

        private void HandleBossDied()
        {
            BossDefeated = true;
            _active = false;
            RestoreShield();
        }

        public void Tick(float dt)
        {
            if (!_active || _boss == null || dt <= 0f) return;
            _clock += dt;
            if (_shieldUntil > 0f && _clock >= _shieldUntil) RestoreShield();

            int health = BossHealthPercent;
            BossHuntPhase[] phases = _encounter.Phases;
            int target = _phase;
            for (int i = _phase + 1; i < phases.Length; i++)
            {
                if (health <= phases[i].HealthPercent) target = i;
            }

            if (target != _phase) EnterPhase(target);
            BossAttack[] attacks = phases[_phase].Attacks ?? Array.Empty<BossAttack>();
            for (int i = 0; i < attacks.Length; i++)
            {
                BossAttack a = attacks[i];
                if (a == null) continue;
                if (!_announced[i] && _clock >= _telegraphAt[i])
                {
                    _announced[i] = true;
                    if (a.TelegraphSeconds > 0f) Telegraphed?.Invoke(a.Telegraph, a.TelegraphSeconds);
                }

                if (_clock < _nextAt[i]) continue;
                Execute(a);
                Schedule(i, a, false);
            }
        }

        private void EnterPhase(int index)
        {
            _phase = Mathf.Clamp(index, 0, _encounter.Phases.Length - 1);
            BossAttack[] attacks = _encounter.Phases[_phase].Attacks ?? Array.Empty<BossAttack>();
            _nextAt = new float[attacks.Length];
            _telegraphAt = new float[attacks.Length];
            _announced = new bool[attacks.Length];
            for (int i = 0; i < attacks.Length; i++) if (attacks[i] != null) Schedule(i, attacks[i], true);
            PhaseChanged?.Invoke(_encounter.Phases[_phase].Title);
        }

        private void Schedule(int i, BossAttack a, bool first)
        {
            float wait = (first ? a.FirstDelay : a.Interval * _enrage) * _intervalMultiplier;
            _nextAt[i] = _clock + Mathf.Max(first ? 0.5f : 2f, wait);
            _telegraphAt[i] = _nextAt[i] - Mathf.Max(0f, a.TelegraphSeconds);
            _announced[i] = false;
        }

        private void Execute(BossAttack a)
        {
            switch (a.Kind)
            {
                case BossAttackKind.SummonPack:
                    _lastPack.Clear();
                    int count = Mathf.Clamp(a.Count, 1, 12);
                    for (int i = 0; i < count && a.Enemy != null && _waves != null; i++)
                    {
                        EnemyController e = _waves.SpawnTrackedEnemy(a.Enemy);
                        if (e != null) _lastPack.Add(e);
                    }

                    _lastPackSize = _lastPack.Count;
                    break;
                case BossAttackKind.ShieldPulse:
                    if (_boss != null && _boss.Health != null)
                    {
                        float baseMul = _waves != null ? _waves.BossDamageMultiplier : 1f;
                        _boss.Health.SetIncomingDamageMultiplier(baseMul * Mathf.Clamp(a.Amount, 5, 100) / 100f);
                        _shieldUntil = _clock + Mathf.Clamp(a.Duration, 1f, 15f);
                    }

                    break;
                case BossAttackKind.BaseStrike:
                    if (_base == null || _base.IsDestroyed) break;
                    int alive = 0;
                    for (int i = 0; i < _lastPack.Count; i++)
                    {
                        EnemyController e = _lastPack[i];
                        if (e != null && e.isActiveAndEnabled && e.Health != null && !e.Health.IsDead) alive++;
                    }

                    // Defensive objective: every pack member already defeated weakens the strike; no pack = full strike.
                    float share = _lastPackSize > 0 ? (float)alive / _lastPackSize : 1f;
                    int damage = Mathf.RoundToInt(Mathf.Clamp(a.Amount, 0, 50) * share);
                    if (damage > 0) _base.TakeDamage(damage);
                    break;
                case BossAttackKind.Enrage:
                    _enrage = Mathf.Clamp(a.Amount / 100f, 0.4f, 1f);
                    break;
            }
        }

        private void RestoreShield()
        {
            if (_shieldUntil < 0f) return;
            _shieldUntil = -1f;
            if (_boss != null && _boss.Health != null) _boss.Health.SetIncomingDamageMultiplier(_waves != null ? _waves.BossDamageMultiplier : 1f);
        }

        public void Dispose()
        {
            if (_waves != null)
            {
                _waves.BossEncounterSpawned -= HandleBossSpawned;
                _waves.BossEncounterActivated -= HandleActivated;
            }

            if (_boss != null && _boss.Health != null) _boss.Health.Died -= HandleBossDied;
            _active = false;
        }
    }
}
