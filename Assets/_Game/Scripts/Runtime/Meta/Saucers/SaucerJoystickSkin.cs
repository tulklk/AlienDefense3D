using System;
using UnityEngine;

namespace AlienDefense.Meta.Saucers
{
    /// <summary>The movement joystick look of one saucer (visual only: the stick's range, dead zone and the
    /// movement it produces stay the OnScreenStick's own). Applied once per battle by
    /// SaucerJoystickSkinView (LevelCompositionRoot). Disabled = the authored joystick (Galactic Scout keeps it).
    ///
    /// Layers by rarity (built by Editor menu 56), each tier keeps the ones below:
    /// Common = own base + handle (saucer colours, the saucer's icon on the knob); Rare = + rotating dashed ring;
    /// Epic = + breathing halo; Legendary = + counter-rotating rune ring + 2 orbiting sparks;
    /// Mythic = + 3 orbiting sparks + a light sweep over the knob.</summary>
    [Serializable]
    public sealed class SaucerJoystickSkin
    {
        public bool Enabled;

        [Header("Base + knob")]
        public Sprite Base;
        public Sprite Handle;
        [Tooltip("Saucer icon drawn on the knob.")]
        public Sprite Emblem;
        public Color Accent = Color.white;
        public Color Secondary = Color.white;

        [Header("Rarity layers (optional)")]
        public Sprite Ring;
        public float RingSpin = -40f;
        public Sprite Halo;
        [Range(0f, 1f)] public float HaloPulse = 0.4f;
        public Sprite Runes;
        public float RuneSpin = 25f;
        public Sprite Spark;
        [Range(0, 3)] public int Orbiters;
        public float OrbitSpeed = 90f;
        public Sprite Sweep;
    }
}
