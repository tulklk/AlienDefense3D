using System;
using System.Collections.Generic;
using UnityEngine;

namespace AlienDefense.UI.Social
{
    /// <summary>What a cosmetic effect layer does (CosmeticFxPlayer implements each one).</summary>
    public enum CosmeticFxKind
    {
        Glow,        // soft halo behind the target, pulsing scale / alpha, optionally cycling between two colours
        Breathe,     // the portrait floats / breathes (portrait target only; tiny so the frame stays aligned)
        Sweep,       // a light band crossing the target, masked to the artwork (metal / visor / holo shine)
        Rise,        // particles rising (embers, steam, bubbles, spectral wisps)
        Fall,        // particles falling (snow, petals, confetti, star dust)
        Drift,       // particles drifting sideways (sand, nebula wisps, caustic light)
        Orbit,       // sprites orbiting on an ellipse around the target
        Rays,        // slowly rotating light rays behind
        BorderRun,   // energy runners travelling along the frame ring, with trails
        Scan,        // a holographic scan line moving down the target (masked)
        Twinkle,     // glints appearing at fixed or seeded points
        Equalizer,   // animated bars (masked, bottom of the portrait)
        Bolt,        // short lightning arcs flickering at the edges
        CornerNodes, // the four corners light up one after another
        Halo         // a ring expanding outward and fading (pulse wave)
    }

    public enum CosmeticFxTarget
    {
        Portrait,
        Frame
    }

    /// <summary>Where particle / glint layers spawn, in the display rect (-0.5..0.5).</summary>
    public enum CosmeticFxRegion
    {
        Full,     // anywhere
        Edges,    // left / right / top bands - keeps the face (centre) clear
        Bottom,   // lower band
        Top,      // upper band
        Ring,     // on the frame ring
        Outside   // just outside the frame
    }

    /// <summary>Particle and overlay sprites (painted once by AlienDefense/Cosmetics/6; index = enum value).</summary>
    public enum CosmeticFxSprite
    {
        SoftDot, Star4, Snowflake, Ember, Petal, Bubble, Confetti, Steam, Sand, Rune, Bar, Band, Ring, Glow, Glint, Wisp, Bolt, ScanLine, Rays
    }

    [Serializable]
    public sealed class CosmeticFxLayer
    {
        public CosmeticFxKind Kind;
        public CosmeticFxTarget Target;
        public CosmeticFxSprite Sprite;
        public CosmeticFxRegion Region;
        public Color ColorA = Color.white;
        public Color ColorB = Color.white;
        [Min(0)] public int Count = 1;
        [Tooltip("Relative size: fraction of the display rect.")] public float Size = 0.08f;
        [Tooltip("Seconds per cycle.")] public float Period = 3f;
        [Tooltip("Kind-specific strength (radius, float distance, scale pulse...).")] public float Amount = 0.1f;
        [Tooltip("Drawn in front of the frame (else behind the portrait / inside the mask).")] public bool Front;
        [Tooltip("Also played in the light tier (main menu, prominent cards).")] public bool Light;
        [Tooltip("Optional fixed positions (display rect -0.5..0.5) for Twinkle / Glow.")] public Vector2[] Points = Array.Empty<Vector2>();
    }

    [Serializable]
    public sealed class CosmeticFxProfile
    {
        public string Id;
        [TextArea(1, 3)] public string Description;
        public List<CosmeticFxLayer> Layers = new List<CosmeticFxLayer>();
    }

    /// <summary>Unique animation profiles of the premium collection (avatar / frame slots 11-20) plus the purchase reveals. Data, not code:
    /// AlienDefense/Cosmetics/6 writes the defaults; designers can tune layers in the inspector.</summary>
    [CreateAssetMenu(menuName = "AlienDefense/Social/Cosmetic Fx Library")]
    public sealed class CosmeticFxLibrary : ScriptableObject
    {
        [SerializeField] private Sprite[] _sprites = Array.Empty<Sprite>();
        [SerializeField] private List<CosmeticFxProfile> _profiles = new List<CosmeticFxProfile>();
        [Tooltip("Character animation of the premium avatars (per-part motion inside the portrait). Written by AlienDefense/Cosmetics/7.")]
        [SerializeField] private AvatarAnimationLibrary _characters;

        public AvatarAnimationLibrary Characters => _characters;

        public Sprite Sprite(CosmeticFxSprite s) => (int)s < _sprites.Length ? _sprites[(int)s] : null;

        /// <summary>Profile of a cosmetic id ("a_011", "f_celestial") or a reveal ("reveal_epic"); null = static.</summary>
        public CosmeticFxProfile Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < _profiles.Count; i++)
            {
                if (_profiles[i] != null && _profiles[i].Id == id) return _profiles[i];
            }

            return null;
        }

        public IReadOnlyList<CosmeticFxProfile> Profiles => _profiles;

#if UNITY_EDITOR
        public void EditorSet(Sprite[] sprites, List<CosmeticFxProfile> profiles)
        {
            _sprites = sprites;
            _profiles = profiles;
        }

        public void EditorSetCharacters(AvatarAnimationLibrary characters) => _characters = characters;
#endif
    }
}
