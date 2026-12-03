using System;
using UnityEngine;

namespace AlienDefense.Meta.Saucers
{
    /// <summary>Saucer Card economy: cards to unlock a saucer and to raise it from 1 to 5 stars, per rarity. Every value
    /// shipped today is a PROPOSAL - while <see cref="EconomyApproved"/> is off, SaucerService refuses card unlocks and
    /// star upgrades (nothing is ever spent). <see cref="AbilitiesApproved"/> stays off until the gameplay effects of
    /// the 45 abilities are approved and implemented; until then they are concept previews only.</summary>
    [CreateAssetMenu(fileName = "SaucerProgressionConfig", menuName = "AlienDefense/Meta/Saucer Progression Config")]
    public sealed class SaucerProgressionConfig : ScriptableObject
    {
        public const int MaxStars = 5;

        [Serializable]
        public struct RarityCosts
        {
            public SaucerRarity Rarity;
            [Min(1)] public int UnlockCards;
            [Tooltip("Cards for 2, 3, 4 and 5 stars (4 entries).")]
            public int[] StarCards;
        }

        [SerializeField, Tooltip("Off = card unlocks and star upgrades are refused (proposed values only).")]
        private bool _economyApproved;
        [SerializeField, Tooltip("Off = abilities are concept previews; nothing in battle reads them.")]
        private bool _abilitiesApproved;
        [SerializeField] private RarityCosts[] _costs = Array.Empty<RarityCosts>();

        public bool EconomyApproved => _economyApproved;
        public bool AbilitiesApproved => _abilitiesApproved;

        public int UnlockCards(SaucerRarity rarity)
        {
            foreach (RarityCosts c in _costs) if (c.Rarity == rarity) return Mathf.Max(1, c.UnlockCards);
            return 50;
        }

        /// <summary>Cards to go from <paramref name="currentStars"/> to currentStars + 1 (0 when already at max).</summary>
        public int StarUpgradeCards(SaucerRarity rarity, int currentStars)
        {
            if (currentStars < 1 || currentStars >= MaxStars) return 0;
            foreach (RarityCosts c in _costs)
            {
                if (c.Rarity != rarity || c.StarCards == null) continue;
                int index = currentStars - 1;
                return index < c.StarCards.Length ? Mathf.Max(1, c.StarCards[index]) : 0;
            }

            return 0;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>Tests / QA profiles only (never a builder): turns the card economy on for an in-memory config.</summary>
        public void DebugSetApproved(bool economy, bool abilities)
        {
            _economyApproved = economy;
            _abilitiesApproved = abilities;
        }
#endif

#if UNITY_EDITOR
        /// <summary>Builder: writes the proposed costs. Approval flags are never switched on here.</summary>
        public void EditorSetup(RarityCosts[] costs) => _costs = costs ?? Array.Empty<RarityCosts>();
#endif
    }
}
