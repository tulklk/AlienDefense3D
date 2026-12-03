using System;
using System.Collections.Generic;
using AlienDefense.Building;
using AlienDefense.Economy;
using AlienDefense.Enemies;
using AlienDefense.Towers;
using UnityEngine;

namespace AlienDefense.Missions
{
    /// <summary>Counts what the player does during ONE run (kills, bosses, Energy absorbed, towers built and upgraded)
    /// from the gameplay's own success events. Nothing is saved here: LevelCompositionRoot turns the counts into a
    /// BattleMissionReport only when the victory is confirmed, so a defeat or an abandoned run never commits mission
    /// progress. Created and disposed by LevelCompositionRoot (one per run, no global state of its own).
    ///
    /// Counting rules: an enemy counts when it resolves as Defeated or Captured (the UFO abducted it) - never when it
    /// reaches the base or is cleaned up at level end; a duplicate resolve callback for the same enemy in the same
    /// frame is ignored. Energy counts what the UFO actually absorbed (EnergyCollectionService), not what spawned.
    /// Towers count when a build / upgrade transaction succeeded, not when a tower card is selected.</summary>
    public sealed class BattleMissionTracker : IDisposable
    {
        private readonly EnergyCollectionService _energy;
        private readonly EnergyTowerTransactionService _energyTransactions;
        private readonly BuildService _buildService;
        private readonly TowerUpgradeService _upgradeService;
        private readonly Dictionary<int, int> _lastResolveFrame = new Dictionary<int, int>(64);
        private readonly double _startGameTime;
        private bool _subscribedEnemies;
        private bool _disposed;

        public int ZombiesDefeated { get; private set; }
        public int MiniBossesDefeated { get; private set; }
        public int FinalBossesDefeated { get; private set; }
        public int EnergyCollected { get; private set; }
        public int TowersBuilt { get; private set; }
        public int TowersUpgraded { get; private set; }

        /// <summary>All arguments optional (a level without a build system still tracks kills).</summary>
        public BattleMissionTracker(EnergyCollectionService energy, EnergyTowerTransactionService energyTransactions,
            BuildService buildService = null, TowerUpgradeService upgradeService = null, bool listenToEnemies = true)
        {
            _energy = energy;
            _energyTransactions = energyTransactions;
            _buildService = buildService;
            _upgradeService = upgradeService;
            _startGameTime = Time.timeAsDouble;

            if (_energy != null) _energy.Collected += HandleEnergyCollected;
            if (_energyTransactions != null)
            {
                _energyTransactions.BuildCompleted += HandleBuildCompleted;
                _energyTransactions.TowerUpgraded += HandleTowerUpgraded;
            }

            if (_buildService != null) _buildService.BuildCompleted += HandleBuildCompleted;
            if (_upgradeService != null) _upgradeService.TowerUpgraded += HandleTowerUpgraded;
            if (listenToEnemies)
            {
                EnemyController.AnyResolved += HandleEnemyResolved;
                _subscribedEnemies = true;
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            if (_energy != null) _energy.Collected -= HandleEnergyCollected;
            if (_energyTransactions != null)
            {
                _energyTransactions.BuildCompleted -= HandleBuildCompleted;
                _energyTransactions.TowerUpgraded -= HandleTowerUpgraded;
            }

            if (_buildService != null) _buildService.BuildCompleted -= HandleBuildCompleted;
            if (_upgradeService != null) _upgradeService.TowerUpgraded -= HandleTowerUpgraded;
            if (_subscribedEnemies)
            {
                EnemyController.AnyResolved -= HandleEnemyResolved;
                _subscribedEnemies = false;
            }
        }

        /// <summary>Freezes the run into a report. <paramref name="victory"/> false produces a report MissionService
        /// ignores (kept for completeness / tests).</summary>
        public BattleMissionReport BuildReport(string levelId, string runId, bool victory, int remainingHpPercent)
        {
            int seconds = Mathf.Max(0, Mathf.FloorToInt((float)(Time.timeAsDouble - _startGameTime)));
            return new BattleMissionReport(levelId, runId, victory, remainingHpPercent, ZombiesDefeated, MiniBossesDefeated,
                FinalBossesDefeated, EnergyCollected, TowersBuilt, TowersUpgraded, seconds);
        }

        /// <summary>Counting entry point (public for tests). Returns true when it counted.</summary>
        public bool RecordEnemyResolved(int enemyInstanceId, int frame, EnemyRank rank, bool hasBossController, EnemyResolveReason reason)
        {
            if (_disposed || (reason != EnemyResolveReason.Defeated && reason != EnemyResolveReason.Captured))
            {
                return false;
            }

            if (_lastResolveFrame.TryGetValue(enemyInstanceId, out int last) && last == frame)
            {
                return false; // the same death reported twice
            }

            _lastResolveFrame[enemyInstanceId] = frame;
            if (rank == EnemyRank.FinalBoss || (rank == EnemyRank.Normal && hasBossController))
            {
                FinalBossesDefeated++;
            }
            else if (rank == EnemyRank.MiniBoss)
            {
                MiniBossesDefeated++;
            }

            ZombiesDefeated++;
            return true;
        }

        public void RecordEnergyCollected(int amount)
        {
            if (!_disposed && amount > 0)
            {
                EnergyCollected += amount;
            }
        }

        public void RecordTowerBuilt()
        {
            if (!_disposed) TowersBuilt++;
        }

        public void RecordTowerUpgraded()
        {
            if (!_disposed) TowersUpgraded++;
        }

        private void HandleEnemyResolved(EnemyController enemy, EnemyResolveReason reason)
        {
            if (enemy == null)
            {
                return;
            }

            RecordEnemyResolved(enemy.GetInstanceID(), Time.frameCount, enemy.Rank, enemy.BossController != null, reason);
        }

        private void HandleEnergyCollected(int amount) => RecordEnergyCollected(amount);

        private void HandleBuildCompleted(BuildNode node, TowerController tower) => RecordTowerBuilt();

        private void HandleTowerUpgraded(TowerController tower) => RecordTowerUpgraded();
    }
}
