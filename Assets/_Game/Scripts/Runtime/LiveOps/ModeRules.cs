using System;
using System.Collections.Generic;
using UnityEngine;

namespace AlienDefense.LiveOps
{
    /// <summary>The only modifiers a server ticket may carry, with the client-side bounds (the server has the same table).
    /// An unknown id is ignored; a value outside the range is clamped. Nothing here can reference an asset or run code.</summary>
    public static class ApprovedModifiers
    {
        public const string EnemyHealth = "enemy_hp";       // % (100..250)
        public const string EnemySpeed = "enemy_speed";     // % (100..140)
        public const string EnemyDamage = "enemy_damage";   // % (100..200)
        public const string StartEnergy = "start_energy";   // % of the starting energy (40..100)
        public const string MaxTowers = "max_towers";       // 2..12
        public const string MaxTowerLevel = "max_tower_level"; // 1..5 (1 = no upgrades)
        public const string EliteSurge = "elite_surge";     // extra elites per wave 0..3
        public const string WaveCount = "wave_count";       // % enemies per wave (50..150)
        public const string TimeLimit = "time_limit";       // seconds 60..1800

        private static readonly Dictionary<string, Vector2Int> Ranges = new Dictionary<string, Vector2Int>
        {
            { EnemyHealth, new Vector2Int(100, 250) },
            { EnemySpeed, new Vector2Int(100, 140) },
            { EnemyDamage, new Vector2Int(100, 200) },
            { StartEnergy, new Vector2Int(40, 100) },
            { MaxTowers, new Vector2Int(2, 12) },
            { MaxTowerLevel, new Vector2Int(1, 5) },
            { EliteSurge, new Vector2Int(0, 3) },
            { WaveCount, new Vector2Int(50, 150) },
            { TimeLimit, new Vector2Int(60, 1800) },
        };

        public static bool IsApproved(string id) => id != null && Ranges.ContainsKey(id);

        public static bool TryClamp(string id, int value, out int clamped)
        {
            if (id == null || !Ranges.TryGetValue(id, out Vector2Int r))
            {
                clamped = 0;
                return false;
            }

            clamped = Mathf.Clamp(value, r.x, r.y);
            return true;
        }

        public static IEnumerable<string> All => Ranges.Keys;
    }

    /// <summary>The effective rules of one mode battle: the local mode definition, the chosen difficulty and the server-pinned
    /// modifiers combined once, before the level is built. Immutable for the whole battle (config changes never reach a running
    /// battle).</summary>
    public sealed class ModeRules
    {
        public GameModeDefinition Mode { get; private set; }
        public ModeDifficulty Difficulty { get; private set; }
        public float HealthMultiplier { get; private set; } = 1f;
        public float SpeedMultiplier { get; private set; } = 1f;
        public float DamageMultiplier { get; private set; } = 1f;
        public float StartEnergyFactor { get; private set; } = 1f;
        public int MaxTowers { get; private set; }
        public int MaxTowerLevel { get; private set; }
        public int ExtraElites { get; private set; }
        public float WaveCountFactor { get; private set; } = 1f;
        public float TimeLimitSeconds { get; private set; }
        public int TargetWaves { get; private set; }
        public int Seed { get; private set; }
        public float BossHealthMultiplier { get; private set; } = 1f;
        public float BossAttackIntervalMultiplier { get; private set; } = 1f;
        public IReadOnlyList<ModifierDto> Modifiers { get; private set; } = Array.Empty<ModifierDto>();

        public static ModeRules Resolve(GameModeDefinition mode, BattleTicket ticket)
        {
            var rules = new ModeRules { Mode = mode, Difficulty = ticket != null ? ticket.Difficulty : ModeDifficulty.Normal };
            if (mode == null) return rules;
            ModeDifficultyTier tier = mode.DifficultyFor(rules.Difficulty);
            rules.HealthMultiplier = mode.HealthMultiplier * Mathf.Max(0.1f, tier.HealthMultiplier);
            rules.SpeedMultiplier = mode.SpeedMultiplier * Mathf.Max(0.5f, tier.SpeedMultiplier);
            rules.DamageMultiplier = mode.DamageMultiplier * Mathf.Max(0.1f, tier.DamageMultiplier);
            rules.MaxTowers = mode.MaxTowers;
            rules.MaxTowerLevel = mode.MaxTowerLevel;
            rules.TimeLimitSeconds = mode.TimeLimitSeconds;
            rules.TargetWaves = mode.TargetWaves;
            rules.Seed = ticket != null ? ticket.Seed : 1;
            if (mode.BossHunt != null)
            {
                BossHuntTier boss = mode.BossHunt.TierFor(rules.Difficulty);
                rules.BossHealthMultiplier = Mathf.Max(0.1f, boss.BossHealthMultiplier);
                rules.BossAttackIntervalMultiplier = Mathf.Max(0.25f, boss.AttackIntervalMultiplier);
                rules.HealthMultiplier *= Mathf.Max(0.1f, boss.EnemyHealthMultiplier);
                if (rules.TimeLimitSeconds <= 0f) rules.TimeLimitSeconds = mode.BossHunt.TimeLimitSeconds;
            }

            if (ticket == null) return rules;
            if (ticket.TimeLimitSeconds > 0) rules.TimeLimitSeconds = ticket.TimeLimitSeconds;
            if (ticket.TargetWaves > 0) rules.TargetWaves = Mathf.Min(ticket.TargetWaves, EndlessWaveTemplate.MaxWavesCap);
            var applied = new List<ModifierDto>();
            foreach (ModifierDto m in ticket.Modifiers)
            {
                if (m == null || !ApprovedModifiers.TryClamp(m.id, m.value, out int v)) continue; // unknown: ignored
                applied.Add(new ModifierDto { id = m.id, value = v });
                switch (m.id)
                {
                    case ApprovedModifiers.EnemyHealth: rules.HealthMultiplier *= v / 100f; break;
                    case ApprovedModifiers.EnemySpeed: rules.SpeedMultiplier *= v / 100f; break;
                    case ApprovedModifiers.EnemyDamage: rules.DamageMultiplier *= v / 100f; break;
                    case ApprovedModifiers.StartEnergy: rules.StartEnergyFactor = v / 100f; break;
                    case ApprovedModifiers.MaxTowers: rules.MaxTowers = rules.MaxTowers > 0 ? Mathf.Min(rules.MaxTowers, v) : v; break;
                    case ApprovedModifiers.MaxTowerLevel: rules.MaxTowerLevel = rules.MaxTowerLevel > 0 ? Mathf.Min(rules.MaxTowerLevel, v) : v; break;
                    case ApprovedModifiers.EliteSurge: rules.ExtraElites = v; break;
                    case ApprovedModifiers.WaveCount: rules.WaveCountFactor = v / 100f; break;
                    case ApprovedModifiers.TimeLimit: rules.TimeLimitSeconds = v; break;
                }
            }

            rules.Modifiers = applied;
            return rules;
        }
    }
}
