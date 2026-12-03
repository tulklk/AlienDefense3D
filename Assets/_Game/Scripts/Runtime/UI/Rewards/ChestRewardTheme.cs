using UnityEngine;

namespace AlienDefense.UI.Rewards
{
    /// <summary>Look of one chest kind in the reward reveal (glow / rays / ring colours, flash strength, sparkle
    /// count, header sprite and subtitle). Visual only - never changes what the chest grants.</summary>
    [System.Serializable]
    public sealed class ChestRewardTheme
    {
        public string Subtitle = "Chest Opened!";

        [Tooltip("Header text. Empty = the default \"YOUR REWARDS\".")]
        public string Title;

        [Tooltip("Optional container art (e.g. the mission Energy Capsule). Empty = the popup's chest.")]
        public Sprite ChestClosed;
        public Sprite ChestOpen;
        public Sprite Header;
        public Color Glow = new Color(0.3f, 0.9f, 1f, 1f);
        public Color Rays = new Color(0.55f, 0.95f, 1f, 1f);
        public Color Ring = new Color(0.3f, 0.9f, 1f, 1f);
        public Color Sparkle = new Color(0.7f, 1f, 1f, 1f);
        [Range(0f, 1f)]
        public float Flash = 0.6f;
        [Range(4, 24)]
        public int Sparkles = 10;
        [Tooltip("Degrees per second of the light rays.")]
        public float RaySpin = 10f;
        [Tooltip("Extra star burst on opening (Perfect).")]
        public bool StarBurst;
    }
}
