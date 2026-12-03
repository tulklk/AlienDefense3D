using System;
using UnityEngine;

namespace AlienDefense.Meta.Saucers
{
    /// <summary>Tractor beam look of one saucer (visual only: the capture radius, rate, targets and every other
    /// gameplay value stay the UFOTractorBeamController's own). Applied once at level start by
    /// UFOTractorBeamVisual.ApplyProfile and in the Hangar by SaucerBeamPreview. Disabled / missing = the authored
    /// default beam (identity green - Galactic Scout keeps it).
    ///
    /// Layers by rarity (built by Editor menu 54). Every non-default saucer recolours the cone AND the ground capture
    /// ring + ripple. Common = colours + flow; Rare = + second colour stream, faster scan, rotating dashed rim;
    /// Epic = + elemental rising particles (ThemeFx) + breathing ring aura; Legendary = + rotating ground seal +
    /// particles orbiting the ring edge (RingFx); Mythic = + two-layer seal, denser ring particles, fastest ripple.</summary>
    [Serializable]
    public sealed class SaucerBeamProfile
    {
        public bool Enabled;

        [Header("Cone (AlienDefense/UFOTractorBeam)")]
        [ColorUsage(true, true)] public Color Beam = new Color(0.22f, 0.95f, 0.32f, 1f);
        [ColorUsage(true, true)] public Color Core = new Color(0.75f, 1f, 0.75f, 1f);
        [ColorUsage(true, true)] public Color Flow = new Color(0.85f, 1f, 0.85f, 1f);
        [Min(0f)] public float FlowSpeed = 1.5f;
        [Min(1f)] public float FlowDensity = 18f;
        [Min(0f)] public float PulseSpeed = 1f;
        [Range(0f, 1f)] public float PulseAmount = 0.08f;

        [Header("Glows and particles")]
        public Color GroundGlow = new Color(0.47f, 0.97f, 1f, 0.18f);
        public Color TopGlow = new Color(0.75f, 1f, 0.78f, 0.9f);
        public Color Sparks = new Color(0.47f, 0.97f, 1f, 1f);
        public Color Streaks = Color.white;

        [Header("Ground capture ring (BeamGroundRing / RingDisc + RingRipple)")]
        public Color Ring = new Color(0.45f, 1f, 0.55f, 0.9f);
        public Color Ripple = new Color(0.6f, 1f, 0.65f, 0.85f);
        [Tooltip("Ripple speed multiplier (1 = the authored ripple).")]
        [Min(0.25f)] public float RippleSpeed = 1f;
        [Tooltip("Rotating dashed rim drawn on the ring (Rare+).")]
        public Material Rim;
        public float RimSpin = -18f;
        [Tooltip("Soft breathing glow filling the ring (Epic+).")]
        public Material Aura;
        [Range(0f, 1f)] public float AuraPulse = 0.4f;
        [Tooltip("Particles orbiting the ring's edge (Legendary+). Shape radius is a FRACTION of the ring radius.")]
        public GameObject RingFx;

        [Header("Level-start takeoff (UFOTakeoffVFX)")]
        [Tooltip("Extra takeoff particles on the landing pad (Rare+). Child systems named 'Startup...' play while the " +
            "UFO powers up on the pad, the others at lift-off. The authored takeoff (ring, shockwave, sparks, glow, " +
            "thruster, short beam) is recoloured from Ring / Ripple / Sparks / Beam.")]
        public GameObject TakeoffFx;

        [Header("Rarity layers (optional)")]
        [Tooltip("Particle systems placed at the beam base, rising to the UFO (elemental embers, arcs, crystals...).")]
        public GameObject ThemeFx;
        [Tooltip("Rotating ground seal drawn inside the capture ring (Legendary / Mythic).")]
        public Material Seal;
        public float SealSpin = 20f;
        [Tooltip("Second, counter-rotating seal (Mythic).")]
        public Material SealInner;

        /// <summary>Colour used for the card art / icons of this beam.</summary>
        public Color DisplayColor => Enabled ? new Color(Mathf.Clamp01(Beam.r), Mathf.Clamp01(Beam.g), Mathf.Clamp01(Beam.b), 1f) : new Color(0.36f, 1f, 0.52f, 1f);
    }
}
