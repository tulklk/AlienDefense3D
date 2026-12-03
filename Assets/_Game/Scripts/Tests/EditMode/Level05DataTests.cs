using System.Collections.Generic;
using System.Linq;
using AlienDefense.Core;
using AlienDefense.Data;
using AlienDefense.Enemies;
using AlienDefense.Waves;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.Tests.EditMode
{
    /// <summary>Level 05 "Abyssal Nexus" data checks (2026-11-19): 25-minute invasion over five lanes, caps within the
    /// level's max alive, three distinct mini bosses, a working final boss, every character playable, and the level
    /// registered right after Level 04 (catalog + build settings). Reads the assets built by
    /// AlienDefense/Campaign/Build Level 05 - Abyssal Nexus.</summary>
    public class Level05DataTests
    {
        private const string DefinitionPath = "Assets/_Game/Data/Levels/Level_05_Definition.asset";
        private const string CatalogPath = "Assets/_Game/Data/Levels/LevelCatalog.asset";
        private const string ScenePath = "Assets/_Game/Scenes/Levels/Level_05.unity";

        private static LevelDefinition Level()
        {
            var level = AssetDatabase.LoadAssetAtPath<LevelDefinition>(DefinitionPath);
            Assert.IsNotNull(level, DefinitionPath);
            return level;
        }

        [Test]
        public void Invasion_Lasts23Minutes_OnFiveLanes_WithinMaxAlive()
        {
            LevelDefinition level = Level();
            ContinuousInvasionDefinition invasion = level.ContinuousInvasion;
            Assert.IsNotNull(invasion);
            Assert.AreEqual(1380f, invasion.BossCountdown, 0.01f, "23:00 of invasion, then the final boss");
            var paths = new HashSet<int>();
            for (int i = 0; i < invasion.LaneCount; i++)
            {
                ContinuousInvasionDefinition.LaneWindow lane = invasion.GetLane(i);
                Assert.Less(lane.PathIndex, 5, lane.Label);
                Assert.Greater(lane.MaxAlive, 0, lane.Label + " has its own cap");
                Assert.Greater(lane.EndTime, lane.StartTime, lane.Label);
                paths.Add(lane.PathIndex);
            }

            Assert.AreEqual(5, paths.Count, "all five lanes are used");
            int worst = 0;
            for (float t = 0f; t < invasion.BossCountdown; t += 5f)
            {
                int sum = 0;
                for (int i = 0; i < invasion.LaneCount; i++)
                {
                    ContinuousInvasionDefinition.LaneWindow lane = invasion.GetLane(i);
                    if (t >= lane.StartTime && t < lane.EndTime)
                    {
                        sum += lane.MaxAlive;
                    }
                }

                worst = Mathf.Max(worst, sum);
            }

            Assert.LessOrEqual(worst, 50, "regular caps of the open windows never exceed the level's 50 alive");
        }

        [Test]
        public void MiniBosses_AreThreeDistinctLevel05Bosses_InOrder()
        {
            ContinuousInvasionDefinition invasion = Level().ContinuousInvasion;
            Assert.AreEqual(3, invasion.MiniBossCount);
            var seen = new HashSet<EnemyDefinition>();
            float last = 0f;
            for (int i = 0; i < 3; i++)
            {
                ContinuousInvasionDefinition.MiniBossEntry entry = invasion.GetMiniBoss(i);
                Assert.IsNotNull(entry.Enemy);
                StringAssert.StartsWith("enemy_l5_", entry.Enemy.Id);
                Assert.IsTrue(seen.Add(entry.Enemy), "distinct");
                Assert.Greater(entry.Time, last + 200f, "spaced out");
                Assert.Less(entry.PathIndex, 5);
                Assert.IsFalse(entry.Enemy.CanBeTractorCaptured);
                last = entry.Time;
            }
        }

        [Test]
        public void FinalBoss_HasItsOwnPrefabAndBehaviour()
        {
            BossEncounterDefinition encounter = Level().BossEncounter;
            Assert.IsNotNull(encounter);
            var boss = AssetDatabase.LoadAssetAtPath<EnemyDefinition>("Assets/_Game/Data/Enemies/EnemyDefinition_Enemy_Boss_Level05.asset");
            Assert.IsNotNull(boss);
            Assert.AreEqual("Abyssal Leviathan", boss.DisplayName);
            Assert.IsNotNull(boss.Prefab);
            Assert.IsNotNull(boss.Prefab.GetComponent<BossController>());
        }

        [Test]
        public void EveryCharacter_HasPrefabAnimatorAndLoopingWalk()
        {
            ContinuousInvasionDefinition invasion = Level().ContinuousInvasion;
            var defs = new List<EnemyDefinition>();
            for (int i = 0; i < invasion.EnemyCount; i++)
            {
                defs.Add(invasion.GetEnemy(i).Enemy);
            }

            for (int i = 0; i < invasion.MiniBossCount; i++)
            {
                defs.Add(invasion.GetMiniBoss(i).Enemy);
            }

            Assert.AreEqual(9, defs.Count);
            foreach (EnemyDefinition def in defs)
            {
                Assert.IsNotNull(def.Prefab, def.Id);
                var animator = def.Prefab.GetComponentInChildren<Animator>(true);
                Assert.IsNotNull(animator?.runtimeAnimatorController, def.Id + " controller");
                Assert.IsFalse(animator.applyRootMotion, def.Id);
                Assert.IsTrue(animator.runtimeAnimatorController.animationClips.All(c => c != null && c.isLooping), def.Id + " looping walk");
                Assert.IsNotNull(def.Prefab.GetComponentInChildren<SkinnedMeshRenderer>(true)?.sharedMaterial, def.Id + " material");
            }
        }

        [Test]
        public void Level05_IsRegisteredAfterLevel04()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<LevelCatalog>(CatalogPath);
            Assert.IsNotNull(catalog);
            int four = catalog.IndexOf("level_04"), five = catalog.IndexOf("level_05");
            Assert.GreaterOrEqual(four, 0);
            Assert.AreEqual(four + 1, five, "Level 05 follows Level 04 (unlocks after it)");
            Assert.AreEqual("Level_05", catalog.GetEntry(five).SceneName);
            Assert.IsTrue(EditorBuildSettings.scenes.Any(s => s.path == ScenePath && s.enabled), "in Build Settings");
        }
    }
}
