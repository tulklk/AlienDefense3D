using System;
using System.Collections.Generic;
using AlienDefense.Towers;

namespace AlienDefense.UI
{
    /// <summary>Deals the Choose Tower hand: up to <c>slots</c> different towers drawn uniformly (partial Fisher-Yates)
    /// from a copy of the available pool - the source list is never reordered. Rules kept from the original popup:
    /// a pool no bigger than the hand is shown whole, in its own order; and when no dealt tower is affordable but
    /// one in the pool is, a random slot is swapped for a random affordable one (every hand has at least one tower
    /// the player can build now, the rest may be stronger towers to save up for). A reroll avoids repeating the exact previous set when the pool allows it, retrying a fixed
    /// number of times. Plain C# so it can be tested; weights, pity or "not the tower just built" would slot in here.</summary>
    public sealed class TowerChoiceDealer
    {
        /// <summary>Extra deals a reroll may try to land on a different set. Bounded - never loops forever.</summary>
        public const int RerollAttempts = 4;

        private readonly Func<int, int> _randomBelow;
        private readonly List<TowerDefinition> _pool = new List<TowerDefinition>();
        private readonly List<TowerDefinition> _previous = new List<TowerDefinition>();

        /// <param name="randomBelow">Returns an int in [0, max). Default UnityEngine.Random.Range(0, max) - the
        /// exclusive int overload, so every index can come up.</param>
        public TowerChoiceDealer(Func<int, int> randomBelow = null)
        {
            _randomBelow = randomBelow ?? (max => UnityEngine.Random.Range(0, max));
        }

        /// <summary>How many distinct towers the last Deal had to choose from.</summary>
        public int PoolCount => _pool.Count;

        /// <summary>Fills <paramref name="hand"/> (cleared first) and returns how many towers it holds.</summary>
        /// <param name="avoidPrevious">True for a reroll: try not to deal the same set as last time.</param>
        public int Deal(IReadOnlyList<TowerDefinition> source, int slots, Predicate<TowerDefinition> isAffordable,
            List<TowerDefinition> hand, bool avoidPrevious = false)
        {
            hand.Clear();
            BuildPool(source);
            if (slots <= 0 || _pool.Count == 0)
            {
                Remember(hand);
                return 0;
            }

            if (_pool.Count <= slots)
            {
                hand.AddRange(_pool);
                Remember(hand);
                return hand.Count;
            }

            int attempts = avoidPrevious && _previous.Count > 0 ? 1 + RerollAttempts : 1;
            for (int attempt = 0; attempt < attempts; attempt++)
            {
                DealOnce(slots, isAffordable, hand);
                if (!SameAsPrevious(hand))
                {
                    break;
                }
            }

            Remember(hand);
            return hand.Count;
        }

        /// <summary>Forgets the last hand (a new build node starts fresh).</summary>
        public void ResetHistory()
        {
            _previous.Clear();
        }

        private void DealOnce(int slots, Predicate<TowerDefinition> isAffordable, List<TowerDefinition> hand)
        {
            hand.Clear();
            int n = _pool.Count;
            for (int i = 0; i < slots; i++)
            {
                int j = i + _randomBelow(n - i);
                (_pool[i], _pool[j]) = (_pool[j], _pool[i]);
                hand.Add(_pool[i]);
            }

            if (isAffordable == null || AnyAffordable(hand, 0, hand.Count, isAffordable))
            {
                return;
            }

            // Pick uniformly among the affordable towers left in the pool.
            int affordable = 0;
            for (int i = slots; i < n; i++)
            {
                if (isAffordable(_pool[i]))
                {
                    affordable++;
                }
            }

            if (affordable == 0)
            {
                return;
            }

            // ...into a random slot, so the affordable card is not always in the same place (the other two stay
            // free random picks - often a stronger tower to save up for).
            int pick = _randomBelow(affordable);
            int slot = _randomBelow(slots);
            for (int i = slots; i < n; i++)
            {
                if (isAffordable(_pool[i]) && pick-- == 0)
                {
                    hand[slot] = _pool[i];
                    return;
                }
            }
        }

        private void BuildPool(IReadOnlyList<TowerDefinition> source)
        {
            _pool.Clear();
            if (source == null)
            {
                return;
            }

            for (int i = 0; i < source.Count; i++)
            {
                TowerDefinition tower = source[i];
                if (tower != null && tower.Prefab != null && !ContainsId(_pool, tower))
                {
                    _pool.Add(tower);
                }
            }
        }

        /// <summary>One entry per tower: the same asset twice, or two assets sharing an id, would be a duplicate card.</summary>
        private static bool ContainsId(List<TowerDefinition> list, TowerDefinition tower)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == tower || (!string.IsNullOrEmpty(tower.Id) && list[i].Id == tower.Id))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool AnyAffordable(List<TowerDefinition> list, int from, int to, Predicate<TowerDefinition> isAffordable)
        {
            for (int i = from; i < to; i++)
            {
                if (isAffordable(list[i]))
                {
                    return true;
                }
            }

            return false;
        }

        private bool SameAsPrevious(List<TowerDefinition> hand)
        {
            if (hand.Count != _previous.Count)
            {
                return false;
            }

            for (int i = 0; i < hand.Count; i++)
            {
                if (!_previous.Contains(hand[i]))
                {
                    return false;
                }
            }

            return true;
        }

        private void Remember(List<TowerDefinition> hand)
        {
            _previous.Clear();
            _previous.AddRange(hand);
        }
    }
}
