using System;
using System.Collections.Generic;
using UnityEngine;

namespace AlienDefense.UI.Social
{
    /// <summary>One-shot "signature" moves played every SignatureInterval seconds (several can combine).</summary>
    [Flags]
    public enum AvatarSignature
    {
        None = 0,
        HeadShake = 1,   // quick playful shake / laugh of the head
        BeatNod = 2,     // nods to a beat (headset gamer)
        Wink = 4,        // only the WinkEye closes
        PartBoing = 8,   // antennae / stem / hat spring
        Lift = 16,       // the Lift regions move by their offset (eyebrow raise, jaw drop, beard puff)
        GlowFlare = 32,  // glows flagged Flare brighten and grow
        ShineFlash = 64, // every shine sweeps once, fast
        ProudRise = 128  // chin up, proud lift of the head
    }

    /// <summary>An eye that blinks: a local vertical squash INSIDE this ellipse only (the skin around it closes over it).
    /// All coordinates of a profile are normalised image space of the source portrait: (0,0) bottom-left, (1,1) top-right.</summary>
    [Serializable]
    public sealed class AvatarEye
    {
        public Vector2 Center;
        public Vector2 Radius = new Vector2(0.06f, 0.05f);
    }

    /// <summary>A part that sways around its anchor (antenna, stem, hat, horn, beard): weight grows from the anchor to the tip.</summary>
    [Serializable]
    public sealed class AvatarSwayPart
    {
        public string Name;
        public Vector2 Anchor;
        public Vector2 Tip;
        [Tooltip("Half width of the swaying band around the anchor-tip line.")] public float Width = 0.07f;
        [Tooltip("Idle sway, degrees.")] public float Degrees = 3f;
        public float Period = 2.6f;
        [Tooltip("Phase offset in cycles (0..1) so two antennae do not move in lockstep.")] public float Phase;
    }

    /// <summary>A region that moves by Offset during the Lift signature (eyebrow raise, jaw, beard puff).</summary>
    [Serializable]
    public sealed class AvatarLift
    {
        public string Name;
        public Vector2 Center;
        public Vector2 Radius = new Vector2(0.08f, 0.04f);
        public Vector2 Offset = new Vector2(0f, 0.015f);
    }

    /// <summary>A light that belongs to the character (eye glow, LED, gem, carved face): pulses / flickers and follows the head.</summary>
    [Serializable]
    public sealed class AvatarGlow
    {
        public string Name;
        public Vector2 Center;
        [Tooltip("Diameter, fraction of the portrait.")] public float Size = 0.12f;
        public Color ColorA = Color.white;
        public Color ColorB = Color.white;
        public float Period = 2f;
        [Tooltip("Pulse strength 0..1 (alpha + size).")] public float Pulse = 0.3f;
        [Tooltip("Random candle-like flicker instead of a smooth pulse.")] public bool Flicker;
        [Tooltip("Cycle the hue (RGB headset lights).")] public bool Rainbow;
        [Tooltip("Brightens during the GlowFlare signature.")] public bool Flare;
        [Tooltip("Also shown in the light quality (grid tiles).")] public bool Lite;
        [Tooltip("Index of the blinking eye this light sits on (-1 none): it goes out while that eye is closed.")] public int Eye = -1;
        public CosmeticFxSprite Sprite = CosmeticFxSprite.Glow;
    }

    /// <summary>A reflective surface (helmet, visor, glasses, crown): a soft light band crosses this rect only.</summary>
    [Serializable]
    public sealed class AvatarShine
    {
        public string Name;
        public Vector2 Min;
        public Vector2 Max;
        public Color Color = new Color(1f, 1f, 1f, 0.45f);
        public float Period = 4.5f;
        [Tooltip("Band width, fraction of the portrait.")] public float Width = 0.07f;
        public float Angle = -25f;
    }

    /// <summary>Character animation of one premium avatar (slots 11-20). Data, not code: AlienDefense/Cosmetics/7 writes the defaults
    /// measured on the supplied art; designers tune values in the inspector. Avatars without a profile (01-10) are fully static.</summary>
    [Serializable]
    public sealed class AvatarAnimationProfile
    {
        public string Id;
        [TextArea(1, 3)] public string Description;
        [Tooltip("1 Epic, 2 Legendary, 3 Mythic - scales how much plays at once.")] [Range(1, 3)] public int Intensity = 1;

        [Header("Head")]
        public Vector2 HeadCenter = new Vector2(0.5f, 0.55f);
        public Vector2 HeadRadius = new Vector2(0.26f, 0.28f);
        [Tooltip("Rotation pivot of the head (base of the neck).")] public Vector2 NeckPivot = new Vector2(0.5f, 0.23f);
        public float TiltDegrees = 2f;
        public float TiltPeriod = 6f;
        [Tooltip("Head bob, fraction of the portrait height.")] public float NodAmount = 0.006f;
        public float NodPeriod = 3.6f;

        [Header("Body")]
        [Tooltip("Breathing rise of the shoulders, fraction of the height.")] public float BreathAmount = 0.006f;
        public float BreathPeriod = 3.8f;

        [Header("Blink")]
        public List<AvatarEye> Eyes = new List<AvatarEye>();
        public Vector2 BlinkInterval = new Vector2(2.6f, 5.5f);
        [Range(0f, 1f)] public float DoubleBlinkChance = 0.2f;
        [Tooltip("Eye index used by the Wink signature.")] public int WinkEye = 1;

        [Header("Parts")]
        public List<AvatarSwayPart> Parts = new List<AvatarSwayPart>();
        public List<AvatarLift> Lifts = new List<AvatarLift>();
        public List<AvatarGlow> Glows = new List<AvatarGlow>();
        public List<AvatarShine> Shines = new List<AvatarShine>();

        [Header("Signature")]
        public AvatarSignature Signature;
        public Vector2 SignatureInterval = new Vector2(8f, 12f);
        public float SignatureDuration = 1.6f;
    }

    [CreateAssetMenu(menuName = "AlienDefense/Social/Avatar Animation Library")]
    public sealed class AvatarAnimationLibrary : ScriptableObject
    {
        [SerializeField] private List<AvatarAnimationProfile> _profiles = new List<AvatarAnimationProfile>();

        public IReadOnlyList<AvatarAnimationProfile> Profiles => _profiles;

        /// <summary>Profile of an avatar id ("a_014"); null = static portrait.</summary>
        public AvatarAnimationProfile Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < _profiles.Count; i++)
            {
                if (_profiles[i] != null && _profiles[i].Id == id) return _profiles[i];
            }

            return null;
        }

#if UNITY_EDITOR
        public void EditorSet(List<AvatarAnimationProfile> profiles) => _profiles = profiles;
#endif
    }
}
