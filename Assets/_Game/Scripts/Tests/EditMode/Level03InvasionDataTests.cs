using System.Collections.Generic;
using AlienDefense.Data;
using AlienDefense.Enemies;
using AlienDefense.Waves;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.Tests.EditMode
{
    /// <summary>Level 03 data checks for the beach zombies (2026-11-19): the regular mix is mostly the four new types,
    /// the three new mini bosses are scheduled on both routes, every new enemy has a working prefab + walk animation,
    /// and the final boss is still wired. Reads the real assets (built by Tools/Tower Defense/Level 03/Setup Spawn
    /// Flow + Base Warning).</summary>
    public class Level03InvasionDataTests
    {
        private const string InvasionPath = "Assets/_Game/Data/Waves/Level03/Level03_Invasion.asset";
        private const string LevelPath = "Assets/_Game/Data/Levels/Level_03_Definition.asset";
        private const string NewPrefix = "enemy_l3_";

        private static ContinuousInvasionDefinition Invasion()
        {
            var invasion = AssetDatabase.LoadAssetAtPath<ContinuousInvasionDefinition>(InvasionPath);
            Assert.IsNotNull(invasion, InvasionPath);
            return invasion;
        }

        private static bool IsNew(EnemyDefinition enemy) => enemy != null && enemy.Id.StartsWith(NewPrefix);

        /// <summary>Expected share of every regular entry over the whole run: the stream's weights integrated over time,
        /// weighted by how many lane packs come per second (open lanes / interval). Ignores the streak rule.</summary>
        private static float[] Shares(ContinuousInvasionDefinition invasion)
        {
            var totals = new float[invasion.EnemyCount];
            float all = 0f;
            for (float t = 0f; t < invasion.BossCountdown; t += 0.25f)
            {
                int open = 0;
                for (int l = 0; l < invasion.LaneCount; l++)
                {
                    ContinuousInvasionDefinition.LaneWindow lane = invasion.GetLane(l);
                    if (t >= lane.StartTime && t < lane.EndTime)
                    {
                        open++;
                    }
                }

                float rate = open / invasion.GetSpawnInterval(t);
                float sum = 0f;
                for (int i = 0; i < invasion.EnemyCount; i++)
                {
                    sum += invasion.GetWeight(i, t);
                }

                if (sum <= 0f || rate <= 0f)
                {
                    continue;
                }

                for (int i = 0; i < invasion.EnemyCount; i++)
                {
                    float share = rate * invasion.GetWeight(i, t) / sum;
                    totals[i] += share;
                    all += share;
                }
            }

            for (int i = 0; i < totals.Length; i++)
            {
                totals[i] /= Mathf.Max(0.0001f, all);
            }

            return totals;
        }

        [Test]
        public void RegularMix_IsMostlyTheFourBeachZombies()
        {
            ContinuousInvasionDefinition invasion = Invasion();
            float[] shares = Shares(invasion);
            float newShare = 0f;
            int newTypes = 0;
            for (int i = 0; i < invasion.EnemyCount; i++)
            {
                EnemyDefinition enemy = invasion.GetEnemy(i).Enemy;
                Assert.IsNotNull(enemy, "entry " + i);
                StringAssert.DoesNotStartWith("enemy_l4_", enemy.Id, "Level 4 enemy in the Level 3 stream");
                if (IsNew(enemy))
                {
                    newTypes++;
                    newShare += shares[i];
                    Assert.That(shares[i], Is.InRange(0.15f, 0.32f), enemy.DisplayName + " share");
                }
                else
                {
                    Assert.That(shares[i], Is.GreaterThan(0.005f).And.LessThan(0.06f), enemy.DisplayName + " (old type) share");
                }
            }

            Assert.AreEqual(4, newTypes, "beach zombie entries");
            Assert.That(newShare, Is.InRange(0.80f, 0.90f), "beach zombie share of regular spawns");
        }

        [Test]
        public void MiniBosses_AreTheThreeNewOnesOnBothRoutes()
        {
            ContinuousInvasionDefinition invasion = Invasion();
            Assert.AreEqual(3, invasion.MiniBossCount);
            var seen = new HashSet<EnemyDefinition>();
            var routes = new HashSet<int>();
            float last = -1f;
            for (int i = 0; i < invasion.MiniBossCount; i++)
            {
                ContinuousInvasionDefinition.MiniBossEntry entry = invasion.GetMiniBoss(i);
                Assert.IsTrue(IsNew(entry.Enemy), "mini boss " + (i + 1) + " is a new Level 3 mini boss");
                Assert.IsTrue(seen.Add(entry.Enemy), "mini boss types are distinct");
                Assert.IsFalse(entry.Enemy.CanBeTractorCaptured, "mini bosses are never pulled by the beam");
                Assert.Greater(entry.Time, last + 30f, "mini bosses are spaced out");
                Assert.Less(entry.Time + entry.Count * entry.Spacing, invasion.BossCountdown - 60f, "done well before the final boss");
                Assert.GreaterOrEqual(entry.Enemy.PoolMaximumSize, entry.Count, "pool holds the whole convoy");
                routes.Add(entry.PathIndex);
                last = entry.Time;
            }

            CollectionAssert.AreEquivalent(new[] { 0, 1 }, routes, "mini bosses use the left and the right route");
        }

        [Test]
        public void NewEnemies_HaveWorkingPrefabsAndWalkClips()
        {
            ContinuousInvasionDefinition invasion = Invasion();
            var enemies = new List<EnemyDefinition>();
            for (int i = 0; i < invasion.EnemyCount; i++)
            {
                if (IsNew(invasion.GetEnemy(i).Enemy))
                {
                    enemies.Add(invasion.GetEnemy(i).Enemy);
                }
            }

            for (int i = 0; i < invasion.MiniBossCount; i++)
            {
                enemies.Add(invasion.GetMiniBoss(i).Enemy);
            }

            Assert.AreEqual(7, enemies.Count);
            foreach (EnemyDefinition enemy in enemies)
            {
                EnemyController prefab = enemy.Prefab;
                Assert.IsNotNull(prefab, enemy.Id + " prefab");
                Assert.IsNotNull(prefab.GetComponent<EnemyHealth>(), enemy.Id + " health");
                Assert.IsNotNull(prefab.GetComponent<EnemyMovement>(), enemy.Id + " movement");
                Assert.IsNotNull(prefab.GetComponent<CapsuleCollider>(), enemy.Id + " collider");

                var skin = prefab.GetComponentInChildren<SkinnedMeshRenderer>(true);
                Assert.IsNotNull(skin, enemy.Id + " skin");
                Assert.IsNotNull(skin.sharedMesh, enemy.Id + " skin mesh");
                Assert.IsNotNull(skin.sharedMaterial, enemy.Id + " material");

                var animator = prefab.GetComponentInChildren<Animator>(true);
                Assert.IsNotNull(animator, enemy.Id + " animator");
                Assert.IsFalse(animator.applyRootMotion, enemy.Id + " root motion (movement is driven by EnemyMovement)");
                RuntimeAnimatorController controller = animator.runtimeAnimatorController;
                Assert.IsNotNull(controller, enemy.Id + " controller");
                Assert.IsNotEmpty(controller.animationClips, enemy.Id + " clips");
                foreach (AnimationClip clip in controller.animationClips)
                {
                    Assert.IsNotNull(clip, enemy.Id + " missing clip");
                    Assert.IsTrue(clip.isLooping, enemy.Id + " walk clip loops");
                }
            }
        }

        [Test]
        public void FinalBoss_IsStillWired()
        {
            var level = AssetDatabase.LoadAssetAtPath<LevelDefinition>(LevelPath);
            Assert.IsNotNull(level, LevelPath);
            Assert.AreSame(Invasion(), level.ContinuousInvasion);
            Assert.IsNotNull(level.BossEncounter, "Level 3 final boss encounter");
        }
    }
}
