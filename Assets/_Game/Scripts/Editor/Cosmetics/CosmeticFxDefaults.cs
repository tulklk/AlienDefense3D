using System.Collections.Generic;
using AlienDefense.UI.Social;
using UnityEngine;
using K = AlienDefense.UI.Social.CosmeticFxKind;
using R = AlienDefense.UI.Social.CosmeticFxRegion;
using S = AlienDefense.UI.Social.CosmeticFxSprite;
using T = AlienDefense.UI.Social.CosmeticFxTarget;

namespace AlienDefense.EditorTools.Cosmetics
{
    /// <summary>Default animation profiles: one unique profile per premium avatar (a_011..a_020) and frame (slots 11-20), plus the four
    /// rarity reveals. Coordinates are in the display rect (-0.5..0.5); the portrait covers the centre 66.5%. Effects stay off the face:
    /// particles spawn on the edges / bottom, masked sweeps are translucent, glints sit on accessories measured on the supplied art.</summary>
    public static class CosmeticFxDefaults
    {
        private static Color C(string hex, float a = 1f)
        {
            ColorUtility.TryParseHtmlString(hex, out Color c);
            c.a = a;
            return c;
        }

        private static CosmeticFxLayer L(K kind, T target, S sprite, R region, Color a, Color b, int count, float size, float period, float amount,
            bool front = false, bool light = false, params Vector2[] points) =>
            new CosmeticFxLayer { Kind = kind, Target = target, Sprite = sprite, Region = region, ColorA = a, ColorB = b, Count = count, Size = size, Period = period,
                Amount = amount, Front = front, Light = light, Points = points ?? new Vector2[0] };

        private static CosmeticFxProfile P(string id, string description, params CosmeticFxLayer[] layers) =>
            new CosmeticFxProfile { Id = id, Description = description, Layers = new List<CosmeticFxLayer>(layers) };

        private static readonly Vector2 None = Vector2.zero;

        public static List<CosmeticFxProfile> All()
        {
            var list = new List<CosmeticFxProfile>
            {
                // ======================================================= AVATARS (portrait target)
                P("a_011", "Frost King: drifting snow, cyan crystal glints, frost-edge shine, gentle float, cold pulse.",
                    L(K.Glow, T.Portrait, S.Glow, R.Full, C("#7fe8ff", 0.55f), C("#c8f6ff", 0.7f), 1, 1.05f, 3.2f, 0.06f, false, true),
                    L(K.Fall, T.Portrait, S.Snowflake, R.Edges, C("#ffffff", 0.95f), C("#bfefff", 0.9f), 10, 0.05f, 6f, 1f, true),
                    L(K.Twinkle, T.Portrait, S.Glint, R.Edges, C("#c8fbff", 1f), C("#7fe8ff", 1f), 6, 0.07f, 2.6f, 0f),
                    L(K.Sweep, T.Portrait, S.Band, R.Full, C("#dffbff", 0.35f), C("#9fe9ff", 0.35f), 1, 0.22f, 4.5f, 0f, false, true),
                    L(K.Breathe, T.Portrait, S.SoftDot, R.Full, Color.white, Color.white, 1, 0f, 4f, 0.006f)),
                P("a_012", "Pumpkin Lord: warm inner pumpkin glow, rising embers, supernatural float, purple aura.",
                    L(K.Glow, T.Portrait, S.Glow, R.Full, C("#9b4dff", 0.55f), C("#c070ff", 0.6f), 1, 1.08f, 3.6f, 0.07f, false, true),
                    L(K.Glow, T.Portrait, S.Glow, R.Full, C("#ff9a2a", 0.32f), C("#ffcf5a", 0.42f), 1, 0.42f, 1.6f, 0.12f, true, false, new Vector2(0f, 0.05f)),
                    L(K.Rise, T.Portrait, S.Ember, R.Edges, C("#ffb347", 1f), C("#ff6a1a", 1f), 9, 0.035f, 3.2f, 1f, true),
                    L(K.Breathe, T.Portrait, S.SoftDot, R.Full, Color.white, Color.white, 1, 0f, 3f, 0.008f)),
                P("a_013", "Cyber Gamer: RGB headset light, equalizer beats, cyan / magenta holo sweep, rhythmic idle.",
                    L(K.Glow, T.Portrait, S.Glow, R.Full, C("#2ff6ff", 0.5f), C("#ff3fd8", 0.5f), 1, 1.06f, 1.6f, 0.05f, false, true),
                    L(K.Equalizer, T.Portrait, S.Bar, R.Bottom, C("#2ff6ff", 0.75f), C("#ff3fd8", 0.75f), 9, 0.06f, 0.9f, 0.22f),
                    L(K.Sweep, T.Portrait, S.Band, R.Full, C("#2ff6ff", 0.3f), C("#ff3fd8", 0.3f), 1, 0.25f, 2.6f, 0f, false, true),
                    L(K.Twinkle, T.Portrait, S.SoftDot, R.Full, C("#ff3fd8", 0.9f), C("#2ff6ff", 0.9f), 2, 0.07f, 0.8f, 0f, true, false, new Vector2(-0.27f, 0.02f), new Vector2(0.27f, 0.02f)),
                    L(K.Breathe, T.Portrait, S.SoftDot, R.Full, Color.white, Color.white, 1, 0f, 0.85f, 0.004f)),
                P("a_014", "Cosmic Alien: orbiting stars, violet / cyan cosmic glow, zero-gravity float, antenna energy.",
                    L(K.Glow, T.Portrait, S.Glow, R.Full, C("#9a5cff", 0.55f), C("#39d8ff", 0.55f), 1, 1.08f, 4f, 0.06f, false, true),
                    L(K.Orbit, T.Portrait, S.Star4, R.Full, C("#ffffff", 1f), C("#ffffff", 1f), 5, 0.06f, 7f, 0.44f, true, true),
                    L(K.Twinkle, T.Portrait, S.Star4, R.Full, C("#d8c2ff", 0.9f), C("#9fefff", 0.9f), 8, 0.045f, 2.4f, 0f),
                    L(K.Glow, T.Portrait, S.Glow, R.Full, C("#c8b0ff", 0.55f), C("#7af2ff", 0.6f), 2, 0.12f, 1.4f, 0.3f, true, false, new Vector2(-0.12f, 0.3f), new Vector2(0.12f, 0.3f)),
                    L(K.Breathe, T.Portrait, S.SoftDot, R.Full, Color.white, Color.white, 1, 0f, 5f, 0.012f)),
                P("a_015", "Viking Warlord: controlled lightning, helmet reflection, gold and electric-blue energy, ancient runes.",
                    L(K.Glow, T.Portrait, S.Glow, R.Full, C("#ffc84a", 0.45f), C("#4fb6ff", 0.5f), 1, 1.06f, 3f, 0.05f, false, true),
                    L(K.Bolt, T.Portrait, S.Bolt, R.Edges, C("#bfe4ff", 1f), C("#4fb6ff", 1f), 2, 0.2f, 2.4f, 0f, true),
                    L(K.Sweep, T.Portrait, S.Band, R.Full, C("#ffffff", 0.4f), C("#fff2c0", 0.4f), 1, 0.16f, 3.6f, 0f, false, true),
                    L(K.Twinkle, T.Portrait, S.Rune, R.Edges, C("#ffd56a", 0.95f), C("#7fd0ff", 0.95f), 5, 0.07f, 3.4f, 0f, true)),

                P("a_016", "Master Chef (Legendary): rising steam, warm golden shimmer, ingredient sparkles, elegant light sweep, gentle breathing.",
                    L(K.Glow, T.Portrait, S.Glow, R.Full, C("#ffb347", 0.5f), C("#ffe08a", 0.6f), 1, 1.1f, 3.4f, 0.06f, false, true),
                    L(K.Rise, T.Portrait, S.Steam, R.Top, C("#ffffff", 0.5f), C("#fff1d8", 0.45f), 5, 0.16f, 4.2f, 0.5f, true),
                    L(K.Sweep, T.Portrait, S.Band, R.Full, C("#fff3c8", 0.45f), C("#ffd36a", 0.45f), 1, 0.2f, 3.2f, 0f, false, true),
                    L(K.Twinkle, T.Portrait, S.Glint, R.Edges, C("#ffe08a", 1f), C("#ffffff", 1f), 8, 0.06f, 2.2f, 0f, true),
                    L(K.Halo, T.Portrait, S.Ring, R.Full, C("#ffd36a", 0.45f), C("#ffd36a", 0.45f), 1, 0.7f, 4.5f, 0.45f),
                    L(K.Breathe, T.Portrait, S.SoftDot, R.Full, Color.white, Color.white, 1, 0f, 3.8f, 0.006f)),
                P("a_017", "Ancient Mummy (Legendary): drifting golden sand, glowing ancient glyphs, emerald / amber relic aura, shimmer.",
                    L(K.Glow, T.Portrait, S.Glow, R.Full, C("#3fe8a0", 0.45f), C("#ffb347", 0.5f), 1, 1.1f, 3.8f, 0.07f, false, true),
                    L(K.Drift, T.Portrait, S.Sand, R.Bottom, C("#ffd98a", 0.95f), C("#e8b25a", 0.9f), 16, 0.025f, 4f, 0f, true),
                    L(K.Twinkle, T.Portrait, S.Rune, R.Edges, C("#5cffb8", 1f), C("#ffc35a", 1f), 6, 0.08f, 3f, 0f, true),
                    L(K.Sweep, T.Portrait, S.Band, R.Full, C("#ffe3a0", 0.4f), C("#9dffcf", 0.35f), 1, 0.2f, 4f, 0f, false, true),
                    L(K.Halo, T.Portrait, S.Ring, R.Full, C("#5cffb8", 0.4f), C("#5cffb8", 0.4f), 2, 0.75f, 5f, 0.35f)),
                P("a_018", "Galaxy Astronaut (Legendary): moving stars, zero-gravity float, cyan helmet light, visor sweep, orbital particles.",
                    L(K.Glow, T.Portrait, S.Glow, R.Full, C("#39d8ff", 0.5f), C("#7a8cff", 0.55f), 1, 1.1f, 4.2f, 0.06f, false, true),
                    L(K.Twinkle, T.Portrait, S.Star4, R.Full, C("#ffffff", 1f), C("#bfe8ff", 1f), 10, 0.04f, 2.2f, 0f),
                    L(K.Sweep, T.Portrait, S.Band, R.Full, C("#bff6ff", 0.55f), C("#ffffff", 0.5f), 1, 0.12f, 2.4f, 0f, false, true),
                    L(K.Orbit, T.Portrait, S.SoftDot, R.Full, C("#7ff2ff", 1f), C("#7ff2ff", 1f), 6, 0.035f, 6f, 0.46f, true),
                    L(K.Fall, T.Portrait, S.Star4, R.Edges, C("#e8f4ff", 0.8f), C("#9fc8ff", 0.8f), 5, 0.035f, 9f, 1f, true),
                    L(K.Breathe, T.Portrait, S.SoftDot, R.Full, Color.white, Color.white, 1, 0f, 5.5f, 0.012f)),

                P("a_019", "Elite Commander (Mythic): holographic scan, sunglasses glint, orbiting tech particles, emerald / cyan prestige aura.",
                    L(K.Rays, T.Portrait, S.Rays, R.Full, C("#3fffb0", 0.22f), C("#39d8ff", 0.22f), 1, 1.35f, 24f, 0f),
                    L(K.Glow, T.Portrait, S.Glow, R.Full, C("#3fffb0", 0.55f), C("#39d8ff", 0.55f), 1, 1.12f, 2.6f, 0.07f, false, true),
                    L(K.Scan, T.Portrait, S.ScanLine, R.Full, C("#7fffd0", 0.6f), C("#7fffd0", 0.6f), 1, 0.08f, 2.8f, 0f, false, true),
                    L(K.Sweep, T.Portrait, S.Band, R.Full, C("#ffffff", 0.7f), C("#c8fff0", 0.7f), 1, 0.08f, 2.2f, 0f),
                    L(K.Orbit, T.Portrait, S.Glint, R.Full, C("#7fffd0", 1f), C("#7fffd0", 1f), 6, 0.05f, 5f, 0.47f, true),
                    L(K.Orbit, T.Portrait, S.SoftDot, R.Full, C("#39d8ff", 1f), C("#39d8ff", 0f), 4, 0.03f, 3.6f, 0.36f, true),
                    L(K.Halo, T.Portrait, S.Ring, R.Full, C("#3fffb0", 0.5f), C("#3fffb0", 0.5f), 2, 0.72f, 3.2f, 0.5f),
                    L(K.Breathe, T.Portrait, S.SoftDot, R.Full, Color.white, Color.white, 1, 0f, 3.4f, 0.006f)),
                P("a_020", "Golden Emperor (Mythic): royal gold-violet aura and rays, orbiting light fragments, crown / gem glints, iridescent sweep, nebula motion.",
                    L(K.Rays, T.Portrait, S.Rays, R.Full, C("#ffd36a", 0.3f), C("#b46cff", 0.3f), 1, 1.4f, 30f, 0f, false, true),
                    L(K.Glow, T.Portrait, S.Glow, R.Full, C("#ffcf4a", 0.6f), C("#b46cff", 0.6f), 1, 1.14f, 3.2f, 0.07f, false, true),
                    L(K.Drift, T.Portrait, S.Wisp, R.Full, C("#b46cff", 0.35f), C("#ff9ae8", 0.3f), 4, 0.3f, 12f, 0f),
                    L(K.Sweep, T.Portrait, S.Band, R.Full, C("#fff1b0", 0.5f), C("#e0b8ff", 0.5f), 1, 0.2f, 3.4f, 0f, false, true),
                    L(K.Twinkle, T.Portrait, S.Glint, R.Full, C("#fff6c8", 1f), C("#ffd36a", 1f), 3, 0.09f, 2.6f, 0f, true, true,
                        new Vector2(0f, 0.23f), new Vector2(0f, -0.23f), new Vector2(-0.12f, 0.29f)),
                    L(K.Orbit, T.Portrait, S.Glint, R.Full, C("#ffd36a", 1f), C("#ffd36a", 1f), 7, 0.055f, 7f, 0.47f, true),
                    L(K.Orbit, T.Portrait, S.Star4, R.Full, C("#d8a8ff", 1f), C("#d8a8ff", 0f), 5, 0.04f, 5f, 0.38f, true),
                    L(K.Halo, T.Portrait, S.Ring, R.Full, C("#ffd36a", 0.5f), C("#ffd36a", 0.5f), 2, 0.74f, 4f, 0.5f),
                    L(K.Breathe, T.Portrait, S.SoftDot, R.Full, Color.white, Color.white, 1, 0f, 4.2f, 0.005f)),

                // ======================================================= FRAMES (frame target)
                P("f_phantom", "Halloween: purple magical energy, spectral motes, corner highlights, dark violet shimmer.",
                    L(K.Glow, T.Frame, S.Glow, R.Full, C("#9b4dff", 0.45f), C("#6a2fd0", 0.5f), 1, 1.12f, 3.2f, 0.05f, false, true),
                    L(K.Rise, T.Frame, S.Wisp, R.Ring, C("#c79bff", 0.75f), C("#8a5cff", 0.7f), 6, 0.07f, 4f, 0.5f, true),
                    L(K.CornerNodes, T.Frame, S.Glow, R.Full, C("#d6a8ff", 0.9f), C("#d6a8ff", 0.9f), 4, 0.16f, 3.2f, 0.4f, true),
                    L(K.Sweep, T.Frame, S.Band, R.Full, C("#e6ccff", 0.55f), C("#b47bff", 0.55f), 1, 0.2f, 3.8f, 0f, false, true)),
                P("f_dragon", "Pumpkin Flame: warm illumination, rising embers, flame energy travelling along the border.",
                    L(K.Glow, T.Frame, S.Glow, R.Full, C("#ff8a2a", 0.45f), C("#ffc24a", 0.5f), 1, 1.12f, 2.4f, 0.05f, false, true),
                    L(K.BorderRun, T.Frame, S.Ember, R.Ring, C("#ffd36a", 1f), C("#ff6a1a", 1f), 3, 0.07f, 5f, 0.41f, true),
                    L(K.Rise, T.Frame, S.Ember, R.Bottom, C("#ffb347", 1f), C("#ff6a1a", 1f), 9, 0.03f, 3.4f, 0.9f, true)),
                P("f_nebula", "Galaxy: moving stars, blue / violet energy flow, nebula motion, cosmic sweep.",
                    L(K.Glow, T.Frame, S.Glow, R.Full, C("#5c6aff", 0.45f), C("#b46cff", 0.5f), 1, 1.12f, 4.4f, 0.05f, false, true),
                    L(K.Sweep, T.Frame, S.Band, R.Full, C("#c8d0ff", 0.55f), C("#e0b8ff", 0.55f), 1, 0.22f, 4f, 0f, false, true),
                    L(K.Twinkle, T.Frame, S.Star4, R.Full, C("#ffffff", 1f), C("#cfe0ff", 1f), 12, 0.04f, 2f, 0f),
                    L(K.BorderRun, T.Frame, S.SoftDot, R.Ring, C("#9fb0ff", 0.9f), C("#d8a8ff", 0.9f), 2, 0.06f, 7f, 0.41f, true)),
                P("f_champion", "Royal Crown: crown sparkle, golden metallic sweep, gemstone glints, regal illumination.",
                    L(K.Glow, T.Frame, S.Glow, R.Full, C("#ffd36a", 0.4f), C("#ffe9a8", 0.45f), 1, 1.1f, 3.6f, 0.04f, false, true),
                    L(K.Sweep, T.Frame, S.Band, R.Full, C("#fff6d0", 0.75f), C("#ffe08a", 0.75f), 1, 0.18f, 2.8f, 0f, false, true),
                    L(K.Twinkle, T.Frame, S.Glint, R.Full, C("#ffffff", 1f), C("#ffe9a8", 1f), 5, 0.09f, 2.4f, 0f, true, false,
                        new Vector2(0f, 0.43f), new Vector2(-0.07f, 0.44f), new Vector2(0.07f, 0.44f), new Vector2(-0.39f, -0.39f), new Vector2(0.39f, -0.39f))),
                P("f_shadow", "Bone: subtle spectral energy, silver-grey highlights, bone ornament glints, mysterious motes.",
                    L(K.Glow, T.Frame, S.Glow, R.Full, C("#bfe8c8", 0.3f), C("#9aa8b8", 0.35f), 1, 1.1f, 4.2f, 0.04f, false, true),
                    L(K.Rise, T.Frame, S.Wisp, R.Ring, C("#dfe8f0", 0.6f), C("#a8ffd0", 0.5f), 6, 0.06f, 5f, 0.45f, true),
                    L(K.Sweep, T.Frame, S.Band, R.Full, C("#ffffff", 0.55f), C("#d8e0ea", 0.55f), 1, 0.16f, 3.6f, 0f, false, true),
                    L(K.Twinkle, T.Frame, S.Glint, R.Ring, C("#ffffff", 0.95f), C("#d8e0ea", 0.95f), 5, 0.06f, 2.8f, 0f, true)),

                P("f_silver", "Circuit Technology (Legendary): energy running through the circuit border, sequential corner nodes, holographic scan.",
                    L(K.Glow, T.Frame, S.Glow, R.Full, C("#2ff6ff", 0.4f), C("#5c9cff", 0.45f), 1, 1.12f, 2.6f, 0.05f, false, true),
                    L(K.BorderRun, T.Frame, S.SoftDot, R.Ring, C("#9ffcff", 1f), C("#2ff6ff", 1f), 5, 0.05f, 3.6f, 0.41f, true, true),
                    L(K.CornerNodes, T.Frame, S.Glow, R.Full, C("#7ffcff", 1f), C("#7ffcff", 1f), 4, 0.14f, 1.6f, 0.4f, true),
                    L(K.Scan, T.Frame, S.ScanLine, R.Full, C("#7ffcff", 0.55f), C("#7ffcff", 0.55f), 1, 0.06f, 3.2f, 0f),
                    L(K.Sweep, T.Frame, S.Band, R.Full, C("#d0fcff", 0.4f), C("#7fb0ff", 0.4f), 1, 0.14f, 5f, 0f)),
                P("f_giver", "Sakura Blossom (Legendary): drifting petals, rose-gold shimmer, floral highlights, soft breathing aura.",
                    L(K.Glow, T.Frame, S.Glow, R.Full, C("#ff9ad0", 0.45f), C("#ffc8e0", 0.5f), 1, 1.12f, 4.6f, 0.07f, false, true),
                    L(K.Fall, T.Frame, S.Petal, R.Edges, C("#ffb8d8", 1f), C("#ff8ac0", 1f), 10, 0.055f, 7f, 1f, true),
                    L(K.Sweep, T.Frame, S.Band, R.Full, C("#ffe0d0", 0.6f), C("#ffc8b0", 0.6f), 1, 0.2f, 3.8f, 0f, false, true),
                    L(K.Twinkle, T.Frame, S.Glint, R.Ring, C("#ffffff", 0.95f), C("#ffd0e6", 0.95f), 6, 0.055f, 2.6f, 0f, true)),
                P("f_alliance", "Ocean Guardian (Legendary): underwater caustic light, rising bubbles, aquamarine flow, pearl reflections.",
                    L(K.Glow, T.Frame, S.Glow, R.Full, C("#2fd8d0", 0.45f), C("#3fa8ff", 0.5f), 1, 1.12f, 4f, 0.06f, false, true),
                    L(K.Drift, T.Frame, S.Wisp, R.Ring, C("#c8fff6", 0.55f), C("#8ff0ff", 0.5f), 6, 0.16f, 5f, 0f),
                    L(K.Rise, T.Frame, S.Bubble, R.Edges, C("#e8ffff", 0.9f), C("#9ff0ff", 0.9f), 10, 0.04f, 4.4f, 1f, true),
                    L(K.Twinkle, T.Frame, S.Glint, R.Ring, C("#ffffff", 1f), C("#d8fff6", 1f), 5, 0.06f, 2.6f, 0f, true),
                    L(K.Sweep, T.Frame, S.Band, R.Full, C("#c8fff6", 0.45f), C("#8fd8ff", 0.45f), 1, 0.2f, 4.6f, 0f, false, true)),

                P("f_genesis", "Party Celebration (Mythic): floating confetti, celebration stars, iridescent shimmer, rainbow border runners, celebration rings.",
                    L(K.Glow, T.Frame, S.Glow, R.Full, C("#ff7ad8", 0.45f), C("#7ad8ff", 0.45f), 1, 1.12f, 2.2f, 0.05f, false, true),
                    L(K.Fall, T.Frame, S.Confetti, R.Edges, Color.white, Color.white, 14, 0.045f, 6.5f, 1f, true),
                    L(K.Twinkle, T.Frame, S.Star4, R.Outside, C("#fff27a", 1f), C("#7af2ff", 1f), 8, 0.06f, 1.8f, 0f, true),
                    L(K.Sweep, T.Frame, S.Band, R.Full, C("#ffd0f0", 0.6f), C("#c8f0ff", 0.6f), 1, 0.22f, 2.6f, 0f, false, true),
                    L(K.BorderRun, T.Frame, S.SoftDot, R.Ring, C("#ff7ad8", 1f), C("#7af27a", 1f), 4, 0.05f, 4.4f, 0.41f, true),
                    L(K.Halo, T.Frame, S.Ring, R.Full, C("#ffffff", 0.35f), C("#ffffff", 0.35f), 1, 0.95f, 5f, 0.18f)),
                P("f_celestial", "Diamond Celestial (Mythic): diamond glints, white-blue energy trails, iridescent refraction shimmer, celestial orbit, outer halo.",
                    L(K.Rays, T.Frame, S.Rays, R.Full, C("#bfe8ff", 0.22f), C("#e0d0ff", 0.22f), 1, 1.35f, 36f, 0f),
                    L(K.Glow, T.Frame, S.Glow, R.Full, C("#bfe8ff", 0.55f), C("#e8f6ff", 0.6f), 1, 1.14f, 3.4f, 0.06f, false, true),
                    L(K.Sweep, T.Frame, S.Band, R.Full, C("#ffffff", 0.75f), C("#d8c8ff", 0.7f), 1, 0.2f, 2.8f, 0f, false, true),
                    L(K.Twinkle, T.Frame, S.Glint, R.Full, C("#ffffff", 1f), C("#cfefff", 1f), 6, 0.11f, 2.2f, 0f, true, true,
                        new Vector2(-0.38f, 0.38f), new Vector2(0.38f, 0.38f), new Vector2(-0.38f, -0.38f), new Vector2(0.38f, -0.38f), new Vector2(0f, 0.4f), new Vector2(0f, -0.38f)),
                    L(K.BorderRun, T.Frame, S.SoftDot, R.Ring, C("#ffffff", 1f), C("#9fd8ff", 1f), 3, 0.05f, 4.8f, 0.41f, true),
                    L(K.Orbit, T.Frame, S.Star4, R.Full, C("#e8f6ff", 1f), C("#e8f6ff", 1f), 8, 0.045f, 9f, 0.5f, true),
                    L(K.Halo, T.Frame, S.Ring, R.Full, C("#cfefff", 0.45f), C("#cfefff", 0.45f), 2, 0.96f, 4.2f, 0.16f)),

                // ======================================================= PURCHASE REVEALS (played on the reveal panel)
                P("reveal_rare", "Rare reveal: blue highlight and a small sparkle.",
                    L(K.Glow, T.Portrait, S.Glow, R.Full, C("#4fa8ff", 0.6f), C("#9fd0ff", 0.6f), 1, 1.2f, 1.2f, 0.1f),
                    L(K.Twinkle, T.Portrait, S.Star4, R.Outside, C("#ffffff", 1f), C("#9fd0ff", 1f), 6, 0.08f, 1.2f, 0f, true)),
                P("reveal_epic", "Epic reveal: purple energy ring and a themed burst.",
                    L(K.Glow, T.Portrait, S.Glow, R.Full, C("#b46cff", 0.65f), C("#e0b8ff", 0.65f), 1, 1.25f, 1.2f, 0.12f),
                    L(K.Halo, T.Portrait, S.Ring, R.Full, C("#c88cff", 0.8f), C("#c88cff", 0.8f), 2, 0.8f, 1.4f, 0.8f),
                    L(K.Twinkle, T.Portrait, S.Star4, R.Outside, C("#ffffff", 1f), C("#e0b8ff", 1f), 10, 0.08f, 1.1f, 0f, true)),
                P("reveal_legendary", "Legendary reveal: golden illumination, layered rings, refined starburst.",
                    L(K.Rays, T.Portrait, S.Rays, R.Full, C("#ffd36a", 0.5f), C("#fff1b0", 0.5f), 1, 1.7f, 10f, 0f),
                    L(K.Glow, T.Portrait, S.Glow, R.Full, C("#ffcf4a", 0.7f), C("#fff1b0", 0.7f), 1, 1.3f, 1.2f, 0.12f),
                    L(K.Halo, T.Portrait, S.Ring, R.Full, C("#ffd36a", 0.85f), C("#ffd36a", 0.85f), 3, 0.8f, 1.5f, 0.9f),
                    L(K.Twinkle, T.Portrait, S.Glint, R.Outside, C("#ffffff", 1f), C("#ffe08a", 1f), 12, 0.09f, 1f, 0f, true)),
                P("reveal_mythic", "Mythic reveal: iridescent celestial energy, rays, multiple rings, orbiting fragments.",
                    L(K.Rays, T.Portrait, S.Rays, R.Full, C("#ff9ae8", 0.45f), C("#7ad8ff", 0.45f), 1, 1.8f, 8f, 0f),
                    L(K.Glow, T.Portrait, S.Glow, R.Full, C("#ff7ad8", 0.7f), C("#7ad8ff", 0.7f), 1, 1.35f, 1.1f, 0.14f),
                    L(K.Halo, T.Portrait, S.Ring, R.Full, C("#ffffff", 0.85f), C("#ffffff", 0.85f), 3, 0.8f, 1.3f, 1f),
                    L(K.Orbit, T.Portrait, S.Glint, R.Full, C("#fff6c8", 1f), C("#fff6c8", 1f), 8, 0.07f, 2.6f, 0.62f, true),
                    L(K.Twinkle, T.Portrait, S.Star4, R.Outside, C("#ffffff", 1f), C("#ffd0f0", 1f), 14, 0.08f, 0.9f, 0f, true)),
            };
            return list;
        }
    }
}
