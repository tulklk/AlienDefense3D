using System;
using System.Collections.Generic;
using AlienDefense.Combat;
using AlienDefense.Towers;
using UnityEngine;

namespace AlienDefense.Progression
{
    /// <summary>Turns this match's live damage totals (CombatStatsService) into the rows the battle UI prints: one
    /// entry per damage source, biggest first, with the tower's stats icon, damage-type badge and permanent upgrade
    /// tier as stars. Shared by the pause panel (read while the match runs) and the victory / defeat panels (read
    /// once when the match ends), so all three always agree.
    ///
    /// Read-only: it never changes the totals.</summary>
    public sealed class BattleDamageReport
    {
        private readonly CombatStatsService _stats;
        private readonly Func<TowerDefinition, int> _tierOf;

        /// <param name="stats">The match's damage bookkeeping. Null gives an always-empty report.</param>
        /// <param name="tierOf">Optional. The tower's current permanent tier, 1-based (0 = unknown). Without it the
        /// rows carry no stars.</param>
        public BattleDamageReport(CombatStatsService stats, Func<TowerDefinition, int> tierOf = null)
        {
            _stats = stats;
            _tierOf = tierOf;
        }

        public float TotalDamage => _stats != null ? _stats.TotalDamage : 0f;

        /// <summary>A new list (safe to keep): every source that has dealt damage, sorted by damage, biggest first.</summary>
        public List<DamageResultEntry> Snapshot()
        {
            IReadOnlyList<CombatStatsService.Contributor> sources = _stats != null
                ? _stats.GetLeaders(0)
                : Array.Empty<CombatStatsService.Contributor>();

            var entries = new List<DamageResultEntry>(sources.Count);
            for (int i = 0; i < sources.Count; i++)
            {
                CombatStatsService.Contributor source = sources[i];
                if (source.Damage <= 0f)
                {
                    continue;
                }

                TowerDefinition tower = source.Tower;
                int maxStars = tower != null && _tierOf != null ? tower.LevelCount : 0;
                int stars = maxStars > 0 ? Mathf.Min(maxStars, _tierOf(tower)) : 0;
                Sprite icon = tower != null && tower.StatsIcon != null ? tower.StatsIcon : source.Icon;
                entries.Add(new DamageResultEntry(source.Name, icon, source.Damage, stars, maxStars,
                    tower != null ? tower.StatsTypeIcon : null));
            }

            return entries;
        }
    }
}
