using System;
using UnityEngine;

namespace AlienDefense.Meta.Saucers
{
    /// <summary>One of a saucer's three abilities (1 / 3 / 5 stars). Today every ability is a DESIGN CONCEPT: the data,
    /// icon and UI exist, nothing in battle reads it (see SaucerProgressionConfig.AbilitiesApproved and
    /// Docs/Saucers/SAUCER_ABILITIES.md). The proposed numbers are for the owner's balance review only.</summary>
    [Serializable]
    public struct SaucerAbility
    {
        [Tooltip("Stable id, e.g. ab_001_energy_collector. Never renamed once shipped.")]
        public string Id;
        public string DisplayName;
        [TextArea(1, 3)] public string Description;
        [Tooltip("1 = Signature, 3 = Advanced, 5 = Ultimate.")]
        public int StarRequired;
        public Sprite Icon;

        [Header("Design proposal (not active)")]
        public string GameplaySystem;
        public string Trigger;
        public string Effect;
        public string ProposedValue;
        public string Cooldown;
        public string Stacking;
        public string Modes;
        [Tooltip("Systems this would need that do not exist yet (empty = only existing systems).")]
        public string Dependency;

        public string TierLabel => StarRequired >= 5 ? "ULTIMATE" : StarRequired >= 3 ? "ADVANCED" : "SIGNATURE";
    }
}
