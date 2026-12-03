using System;
using System.Collections.Generic;
using AlienDefense.Enemies;
using AlienDefense.Waves;
using UnityEngine;

namespace AlienDefense.LiveOps
{
    /// <summary>How a generated mode (Endless Survival, Gold Rush, Daily Challenge...) builds its waves. Everything is bounded:
    /// at most <see cref="MaxWavesCap"/> waves, at most MaxCountPerWave enemies per wave, health growth capped by
    /// MaxHealthMultiplier - no overflow, no unbounded enemy counts.</summary>
    [Serializable]
    public sealed class EndlessWaveTemplate
    {
        public const int MaxWavesCap = 100;

        [Serializable]
        public sealed class WeightedEnemy
        {
            public EnemyDefinition Enemy;
            [Min(0f)] public float Weight = 1f;
            [Min(1)] public int UnlockWave = 1;
        }

        public WeightedEnemy[] Pool = Array.Empty<WeightedEnemy>();

        [Header("Size")]
        [Min(1)] public int BaseCount = 8;
        [Min(0f)] public float CountGrowthPerWave = 1.5f;
        [Min(1)] public int MaxCountPerWave = 40;

        [Header("Pacing")]
        [Min(0.1f)] public float SpawnInterval = 1.1f;
        [Min(0.1f)] public float MinSpawnInterval = 0.45f;
        [Min(0f)] public float IntervalDecayPerWave = 0.03f;
        [Min(0f)] public float PreparationSeconds = 4f;

        [Header("Elites")]
        public EnemyDefinition[] Elites = Array.Empty<EnemyDefinition>();
        [Min(1)] public int EliteStartWave = 4;
        [Min(1)] public int EliteEvery = 3;
        [Min(0)] public int MaxElitesPerWave = 4;

        [Header("Milestone bosses")]
        public EnemyDefinition[] MilestoneBosses = Array.Empty<EnemyDefinition>();
        [Tooltip("Every Nth wave ends with a milestone boss (0 = never).")]
        [Min(0)] public int MilestoneEvery = 5;

        [Header("Bounds")]
        [Range(1, MaxWavesCap)] public int MaxWaves = 40;
        [Min(0f)] public float HealthStepPerWave = 0.12f;
        [Min(1f)] public float MaxHealthMultiplier = 6f;

        public bool IsValid
        {
            get
            {
                if (Pool == null) return false;
                for (int i = 0; i < Pool.Length; i++)
                {
                    if (Pool[i] != null && Pool[i].Enemy != null && Pool[i].Weight > 0f && Pool[i].UnlockWave <= 1) return true;
                }

                return false;
            }
        }

        /// <summary>Per-wave health step so the last wave never exceeds MaxHealthMultiplier.</summary>
        public float BoundedHealthStep(int waveCount)
        {
            int waves = Mathf.Clamp(waveCount, 1, MaxWavesCap);
            if (waves <= 1) return 0f;
            return Mathf.Min(HealthStepPerWave, (MaxHealthMultiplier - 1f) / (waves - 1));
        }

        public int CountForWave(int waveNumber)
        {
            double count = BaseCount + (double)CountGrowthPerWave * (Mathf.Max(1, waveNumber) - 1);
            return (int)Math.Max(1, Math.Min(MaxCountPerWave, Math.Round(count)));
        }

        public void CollectEnemies(HashSet<EnemyDefinition> into)
        {
            if (Pool != null) foreach (WeightedEnemy e in Pool) if (e != null && e.Enemy != null) into.Add(e.Enemy);
            if (Elites != null) foreach (EnemyDefinition e in Elites) if (e != null) into.Add(e);
            if (MilestoneBosses != null) foreach (EnemyDefinition e in MilestoneBosses) if (e != null) into.Add(e);
        }
    }

    /// <summary>Deterministic wave generation: the same template + seed + count always yields the same waves on every device
    /// (the seed is pinned by the server ticket, so a Daily Challenge is identical for every player).</summary>
    public static class EndlessWaveGenerator
    {
        public static WaveDefinition[] Generate(EndlessWaveTemplate template, int seed, int waveCount, float countMultiplier = 1f)
        {
            if (template == null || !template.IsValid) return Array.Empty<WaveDefinition>();
            int count = Mathf.Clamp(waveCount, 1, Mathf.Min(template.MaxWaves, EndlessWaveTemplate.MaxWavesCap));
            var waves = new WaveDefinition[count];
            var picks = new Dictionary<EnemyDefinition, int>();
            for (int n = 1; n <= count; n++)
            {
                var random = new System.Random(unchecked(seed * 397 ^ n * 7919));
                picks.Clear();
                int total = Mathf.Clamp(Mathf.RoundToInt(template.CountForWave(n) * Mathf.Clamp(countMultiplier, 0.25f, 2f)), 1, template.MaxCountPerWave);
                for (int i = 0; i < total; i++)
                {
                    EnemyDefinition pick = PickWeighted(template.Pool, n, random);
                    if (pick != null) picks[pick] = (picks.TryGetValue(pick, out int c) ? c : 0) + 1;
                }

                var groups = new List<EnemySpawnGroup>(3);
                float interval = Mathf.Max(template.MinSpawnInterval, template.SpawnInterval - template.IntervalDecayPerWave * (n - 1));
                groups.Add(EnemySpawnGroup.CreateRuntime(ToEntries(picks), 0f, interval, true));

                int elites = EliteCount(template, n);
                if (elites > 0 && template.Elites != null && template.Elites.Length > 0)
                {
                    picks.Clear();
                    for (int i = 0; i < elites; i++)
                    {
                        EnemyDefinition elite = template.Elites[random.Next(template.Elites.Length)];
                        if (elite != null) picks[elite] = (picks.TryGetValue(elite, out int c) ? c : 0) + 1;
                    }

                    if (picks.Count > 0) groups.Add(EnemySpawnGroup.CreateRuntime(ToEntries(picks), 2f, interval * 1.6f, true));
                }

                if (IsMilestone(template, n))
                {
                    EnemyDefinition boss = template.MilestoneBosses[(n / template.MilestoneEvery - 1) % template.MilestoneBosses.Length];
                    if (boss != null) groups.Add(EnemySpawnGroup.CreateRuntime(new[] { EnemySpawnEntry.CreateRuntime(boss, 1) }, 3f, 1f, false));
                }

                waves[n - 1] = WaveDefinition.CreateRuntime("mode_wave_" + n, "Wave " + n, groups.ToArray(), template.PreparationSeconds);
            }

            return waves;
        }

        public static bool IsMilestone(EndlessWaveTemplate template, int waveNumber) =>
            template != null && template.MilestoneEvery > 0 && template.MilestoneBosses != null && template.MilestoneBosses.Length > 0 &&
            waveNumber % template.MilestoneEvery == 0;

        public static int EliteCount(EndlessWaveTemplate template, int waveNumber)
        {
            if (template == null || waveNumber < template.EliteStartWave || template.MaxElitesPerWave <= 0) return 0;
            return Mathf.Min(template.MaxElitesPerWave, 1 + (waveNumber - template.EliteStartWave) / Mathf.Max(1, template.EliteEvery));
        }

        public static void DestroyRuntime(WaveDefinition[] waves)
        {
            if (waves == null) return;
            foreach (WaveDefinition w in waves)
            {
                if (w != null && (w.hideFlags & HideFlags.DontSave) != 0) GameModeRuntime.DestroyAsset(w);
            }
        }

        private static EnemyDefinition PickWeighted(EndlessWaveTemplate.WeightedEnemy[] pool, int wave, System.Random random)
        {
            float sum = 0f;
            foreach (var e in pool) if (e != null && e.Enemy != null && e.UnlockWave <= wave) sum += e.Weight;
            if (sum <= 0f) return null;
            double roll = random.NextDouble() * sum;
            foreach (var e in pool)
            {
                if (e == null || e.Enemy == null || e.UnlockWave > wave) continue;
                roll -= e.Weight;
                if (roll <= 0d) return e.Enemy;
            }

            for (int i = pool.Length - 1; i >= 0; i--) if (pool[i] != null && pool[i].Enemy != null && pool[i].UnlockWave <= wave) return pool[i].Enemy;
            return null;
        }

        private static EnemySpawnEntry[] ToEntries(Dictionary<EnemyDefinition, int> counts)
        {
            var entries = new EnemySpawnEntry[counts.Count];
            int i = 0;
            foreach (KeyValuePair<EnemyDefinition, int> kv in counts) entries[i++] = EnemySpawnEntry.CreateRuntime(kv.Key, kv.Value);
            return entries;
        }
    }
}
