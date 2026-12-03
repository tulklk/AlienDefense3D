using System;
using System.Collections.Generic;
using AlienDefense.Enemies;
using AlienDefense.Environment;
using AlienDefense.Player;
using AlienDefense.Progression;
using UnityEngine;

namespace AlienDefense.Meta.Loot
{
    /// <summary>Collects this run's battle loot (DNA, Boss Cores, Scrap...) from abductions, kills and absorbed props,
    /// rolled from a BattleLootTable. Nothing is saved here: the total is paid by LevelRewardService on victory,
    /// inside the run's reward transaction (so quitting mid-level or replaying the victory pays nothing extra).
    ///
    /// Event-driven (EnemyController.AnyResolved, UFOTractorBeamController.PropAbsorbed) - no Update. Created and
    /// disposed by LevelCompositionRoot, one per level run, like CareerStatisticsTracker.</summary>
    public sealed class BattleLootTracker : IDisposable
    {
        /// <summary>(resource, amount, world position, worth a popup). Raised once per resource line that dropped.</summary>
        public event Action<VictoryRewardType, int, Vector3, bool> LootDropped;

        private readonly BattleLootTable _table;
        private readonly UFOTractorBeamController _beam;
        private readonly Func<VictoryRewardType, float> _yieldBonus;
        private readonly int[] _totals;
        private bool _disposed;

        /// <param name="yieldBonus">Optional extra multiplier per resource (research / crew bonuses later); 0 = none.</param>
        public BattleLootTracker(BattleLootTable table, UFOTractorBeamController beam, Func<VictoryRewardType, float> yieldBonus = null)
        {
            _table = table;
            _beam = beam;
            _yieldBonus = yieldBonus;

            int max = 0;
            foreach (VictoryRewardType value in Enum.GetValues(typeof(VictoryRewardType)))
            {
                max = Mathf.Max(max, (int)value);
            }

            _totals = new int[max + 1];
            if (_table == null)
            {
                return;
            }

            EnemyController.AnyResolved += HandleEnemyResolved;
            if (_beam != null)
            {
                _beam.PropAbsorbed += HandlePropAbsorbed;
            }
        }

        public bool IsActive => _table != null && !_disposed;

        public int GetTotal(VictoryRewardType type)
        {
            int index = (int)type;
            return index >= 0 && index < _totals.Length ? _totals[index] : 0;
        }

        /// <summary>Appends every non-zero total (in enum order) to <paramref name="into"/>.</summary>
        public void CopyTotals(List<VictoryReward> into)
        {
            if (into == null)
            {
                return;
            }

            for (int i = 0; i < _totals.Length; i++)
            {
                if (_totals[i] > 0)
                {
                    into.Add(new VictoryReward((VictoryRewardType)i, _totals[i]));
                }
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            EnemyController.AnyResolved -= HandleEnemyResolved;
            if (_beam != null)
            {
                _beam.PropAbsorbed -= HandlePropAbsorbed;
            }
        }

        private void HandleEnemyResolved(EnemyController enemy, EnemyResolveReason reason)
        {
            if (_disposed || enemy == null)
            {
                return;
            }

            LootTrigger trigger;
            if (reason == EnemyResolveReason.Captured)
            {
                trigger = LootTrigger.Captured;
            }
            else if (reason == EnemyResolveReason.Defeated)
            {
                trigger = LootTrigger.Defeated;
            }
            else
            {
                return; // reached the base, removed, level ended: no loot
            }

            EnemyRank rank = enemy.Rank;
            bool popup = trigger == LootTrigger.Captured || rank != EnemyRank.Normal || _table.PopupOnNormalKills;
            Vector3 position = enemy.transform.position;
            string enemyId = enemy.Definition != null ? enemy.Definition.Id : null;

            Roll(_table.GetEnemyDrops(enemyId), trigger, position, popup);
            Roll(_table.GetRankDrops(rank), trigger, position, true);
        }

        private void HandlePropAbsorbed(TractorAbsorbableProp prop)
        {
            if (_disposed || prop == null)
            {
                return;
            }

            PropLootRule rule = _table.FindPropRule(prop.name.ToLowerInvariant());
            if (rule == null && prop.transform.parent != null)
            {
                rule = _table.FindPropRule(prop.transform.parent.name.ToLowerInvariant());
            }

            if (rule != null)
            {
                RollOne(rule.Drop, LootTrigger.Captured, prop.transform.position, true);
            }
        }

        private void Roll(LootDrop[] drops, LootTrigger trigger, Vector3 position, bool popup)
        {
            for (int i = 0; i < drops.Length; i++)
            {
                RollOne(drops[i], trigger, position, popup);
            }
        }

        private void RollOne(in LootDrop drop, LootTrigger trigger, Vector3 position, bool popup)
        {
            if (!drop.IsValid || (drop.Trigger & trigger) == 0 || UnityEngine.Random.value > drop.Chance)
            {
                return;
            }

            int rolled = UnityEngine.Random.Range(drop.MinAmount, drop.MaxAmount + 1);
            if (rolled <= 0)
            {
                return;
            }

            float multiplier = Mathf.Max(0f, _table.BattleRewardMultiplier) * (1f + Mathf.Max(0f, _yieldBonus?.Invoke(drop.Resource) ?? 0f));
            int amount = Mathf.Max(1, Mathf.RoundToInt(rolled * multiplier));
            int index = (int)drop.Resource;
            if (index < 0 || index >= _totals.Length)
            {
                return;
            }

            _totals[index] += amount;
            LootDropped?.Invoke(drop.Resource, amount, position, popup);
        }
    }
}
