using System.Collections.Generic;
using System.Reflection;
using AlienDefense.Towers;
using AlienDefense.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AlienDefense.Tests.EditMode
{
    /// <summary>The Choose Tower hand: never more than the slots, never a duplicate, every eligible tower reachable,
    /// ineligible ones never dealt, small pools shown whole, rerolls avoid repeating the set.</summary>
    public sealed class TowerChoiceDealerTests
    {
        private readonly List<Object> _created = new List<Object>();
        private System.Random _random;

        [SetUp]
        public void SetUp()
        {
            LogAssert.ignoreFailingMessages = true; // TowerDefinition.OnValidate warns about the bare test assets
            _random = new System.Random(1234);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in _created)
            {
                Object.DestroyImmediate(o);
            }

            _created.Clear();
            LogAssert.ignoreFailingMessages = false;
        }

        private TowerChoiceDealer NewDealer()
        {
            return new TowerChoiceDealer(max => _random.Next(max));
        }

        private TowerDefinition Tower(string id, bool withPrefab = true)
        {
            var definition = ScriptableObject.CreateInstance<TowerDefinition>();
            definition.name = id;
            _created.Add(definition);
            Set(definition, "_id", id);
            Set(definition, "_displayName", id);
            if (withPrefab)
            {
                var go = new GameObject(id);
                _created.Add(go);
                Set(definition, "_prefab", go.AddComponent<TowerController>());
            }

            return definition;
        }

        private List<TowerDefinition> Pool(int count)
        {
            var pool = new List<TowerDefinition>();
            for (int i = 0; i < count; i++)
            {
                pool.Add(Tower("tower_" + i));
            }

            return pool;
        }

        private static void Set(object target, string field, object value)
        {
            target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
        }

        [Test]
        public void Deal_ThousandTimes_ThreeDistinctFromPool_AndEveryTowerAppears()
        {
            List<TowerDefinition> pool = Pool(13);
            var dealer = NewDealer();
            var hand = new List<TowerDefinition>();
            var seen = new Dictionary<TowerDefinition, int>();

            for (int i = 0; i < 1000; i++)
            {
                int count = dealer.Deal(pool, 3, null, hand, i % 2 == 1);
                Assert.AreEqual(3, count);
                Assert.AreEqual(3, hand.Count);
                Assert.AreEqual(3, new HashSet<TowerDefinition>(hand).Count, "duplicate tower in one hand");
                foreach (TowerDefinition t in hand)
                {
                    Assert.IsTrue(pool.Contains(t));
                    seen[t] = seen.TryGetValue(t, out int n) ? n + 1 : 1;
                }
            }

            Assert.AreEqual(13, seen.Count, "some tower never came up");
            foreach (KeyValuePair<TowerDefinition, int> pair in seen)
            {
                // Uniform: 3000 cards / 13 towers = ~231 each.
                Assert.That(pair.Value, Is.InRange(150, 320), pair.Key.name);
            }
        }

        [Test]
        public void Deal_DoesNotReorderTheSourceList()
        {
            List<TowerDefinition> pool = Pool(8);
            var copy = new List<TowerDefinition>(pool);
            NewDealer().Deal(pool, 3, null, new List<TowerDefinition>());
            CollectionAssert.AreEqual(copy, pool);
        }

        [Test]
        public void Deal_SkipsNullsDuplicatesAndTowersWithoutPrefab()
        {
            TowerDefinition a = Tower("a");
            TowerDefinition b = Tower("b");
            TowerDefinition sameIdAsA = Tower("a");
            TowerDefinition noPrefab = Tower("broken", false);
            var source = new List<TowerDefinition> { a, null, a, b, sameIdAsA, noPrefab };
            var dealer = NewDealer();
            var hand = new List<TowerDefinition>();

            for (int i = 0; i < 50; i++)
            {
                Assert.AreEqual(2, dealer.Deal(source, 3, null, hand));
                CollectionAssert.AreEquivalent(new[] { a, b }, hand);
            }
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void Deal_SmallPool_ShowsItWholeInOrder(int size)
        {
            List<TowerDefinition> pool = Pool(size);
            var hand = new List<TowerDefinition>();
            Assert.AreEqual(size, NewDealer().Deal(pool, 3, null, hand));
            CollectionAssert.AreEqual(pool, hand);
        }

        [Test]
        public void Deal_NullSource_IsEmpty()
        {
            var hand = new List<TowerDefinition> { Tower("stale") };
            Assert.AreEqual(0, NewDealer().Deal(null, 3, null, hand));
            Assert.AreEqual(0, hand.Count);
        }

        [Test]
        public void Deal_NothingAffordableDealt_SwapsInAnAffordableTower()
        {
            List<TowerDefinition> pool = Pool(13);
            TowerDefinition cheap = pool[7];
            var dealer = NewDealer();
            var hand = new List<TowerDefinition>();

            for (int i = 0; i < 300; i++)
            {
                dealer.Deal(pool, 3, t => t == cheap, hand);
                CollectionAssert.Contains(hand, cheap);
                Assert.AreEqual(3, new HashSet<TowerDefinition>(hand).Count);
            }
        }

        [Test]
        public void Reroll_WithBigPool_NeverRepeatsTheExactSet()
        {
            List<TowerDefinition> pool = Pool(5); // 10 possible sets: repeats would be common without the guard
            var dealer = NewDealer();
            var hand = new List<TowerDefinition>();
            dealer.Deal(pool, 3, null, hand);
            var previous = new HashSet<TowerDefinition>(hand);
            int repeats = 0;

            for (int i = 0; i < 500; i++)
            {
                dealer.Deal(pool, 3, null, hand, true);
                if (previous.SetEquals(hand))
                {
                    repeats++;
                }

                previous = new HashSet<TowerDefinition>(hand);
            }

            // 5 tries at 1/10 each: about 0.001% per reroll - effectively never.
            Assert.LessOrEqual(repeats, 1);
        }

        [Test]
        public void Reroll_PoolOfThree_StillDealsTheSameThree()
        {
            List<TowerDefinition> pool = Pool(3);
            var dealer = NewDealer();
            var hand = new List<TowerDefinition>();
            dealer.Deal(pool, 3, null, hand);
            Assert.AreEqual(3, dealer.Deal(pool, 3, null, hand, true));
            CollectionAssert.AreEquivalent(pool, hand);
        }

        [Test]
        public void DefaultRandom_ReachesEveryIndex()
        {
            // Guards the classic Random.Range(0, count - 1) bug: the last tower must be dealable too.
            List<TowerDefinition> pool = Pool(4);
            var dealer = new TowerChoiceDealer();
            var hand = new List<TowerDefinition>();
            var seen = new HashSet<TowerDefinition>();
            for (int i = 0; i < 400 && seen.Count < 4; i++)
            {
                dealer.Deal(pool, 1, null, hand);
                seen.UnionWith(hand);
            }

            Assert.AreEqual(4, seen.Count);
        }
    }
}
