using System.Collections.Generic;
using AlienDefense.UI.Social;
using UnityEditor;
using UnityEngine;
using Sig = AlienDefense.UI.Social.AvatarSignature;

namespace AlienDefense.EditorTools.Cosmetics
{
    /// <summary>Premium Avatar Animation V2: per-character profiles for a_011..a_020 measured on the supplied art (Art/Avatar/NN.png,
    /// 1254 px). Coordinates are normalised image space: (0,0) bottom-left, (1,1) top-right. Avatars 01-10 get NO profile (static).
    /// Menu AlienDefense/Cosmetics/7 writes Data/Social/AvatarAnimation.asset and links it from CosmeticFx.asset (data only, no scene edits).</summary>
    public static class AvatarAnimationDefaults
    {
        public const string LibraryPath = "Assets/_Game/Data/Social/AvatarAnimation.asset";

        [MenuItem("AlienDefense/Cosmetics/7. Build Avatar Character Animation (V2)")]
        public static void Build()
        {
            var lib = AssetDatabase.LoadAssetAtPath<AvatarAnimationLibrary>(LibraryPath);
            if (lib == null)
            {
                lib = ScriptableObject.CreateInstance<AvatarAnimationLibrary>();
                AssetDatabase.CreateAsset(lib, LibraryPath);
            }

            lib.EditorSet(All());
            EditorUtility.SetDirty(lib);
            var fx = AssetDatabase.LoadAssetAtPath<CosmeticFxLibrary>(CosmeticsUiBuilder.FxLibraryPath);
            if (fx != null)
            {
                fx.EditorSetCharacters(lib);
                EditorUtility.SetDirty(fx);
            }
            else Debug.LogError("[AvatarAnim] CosmeticFx.asset not found - run AlienDefense/Cosmetics/4 first.");

            AssetDatabase.SaveAssets();
            Debug.Log($"[AvatarAnim] {lib.Profiles.Count} character profiles written to {LibraryPath}; linked from CosmeticFx: {fx != null}.");
        }

        private static Color C(string hex, float a = 1f)
        {
            ColorUtility.TryParseHtmlString(hex, out Color c);
            c.a = a;
            return c;
        }

        private static Vector2 V(float x, float y) => new Vector2(x, y);

        private static AvatarEye Eye(float x, float y, float rx, float ry) => new AvatarEye { Center = V(x, y), Radius = V(rx, ry) };

        private static AvatarGlow Glow(string name, float x, float y, float size, Color a, Color b, float period, float pulse,
            bool flare = false, bool lite = false, bool flicker = false, bool rainbow = false, CosmeticFxSprite sprite = CosmeticFxSprite.Glow, int eye = -1) =>
            new AvatarGlow { Name = name, Center = V(x, y), Size = size, ColorA = a, ColorB = b, Period = period, Pulse = pulse, Flare = flare, Lite = lite,
                Flicker = flicker, Rainbow = rainbow, Sprite = sprite, Eye = eye };

        private static AvatarSwayPart Part(string name, Vector2 anchor, Vector2 tip, float width, float degrees, float period, float phase = 0f) =>
            new AvatarSwayPart { Name = name, Anchor = anchor, Tip = tip, Width = width, Degrees = degrees, Period = period, Phase = phase };

        private static AvatarShine Shine(string name, Vector2 min, Vector2 max, Color color, float period, float width = 0.07f, float angle = -25f) =>
            new AvatarShine { Name = name, Min = min, Max = max, Color = color, Period = period, Width = width, Angle = angle };

        public static List<AvatarAnimationProfile> All() => new List<AvatarAnimationProfile>
        {
            // ============================================================ EPIC (1 signature, 1-3 part motions)
            new AvatarAnimationProfile
            {
                Id = "a_011", Intensity = 1,
                Description = "Frost King (cyborg): organic eye blinks, red robot eye scans / flares, cyan circuit strips pulse, frost shimmer on the silver crown-hair.",
                HeadCenter = V(0.48f, 0.53f), HeadRadius = V(0.26f, 0.29f), NeckPivot = V(0.49f, 0.23f),
                TiltDegrees = 1.6f, TiltPeriod = 6.5f, NodAmount = 0.005f, NodPeriod = 4f, BreathAmount = 0.006f, BreathPeriod = 4f,
                Eyes = { Eye(0.375f, 0.54f, 0.055f, 0.045f) }, BlinkInterval = V(3f, 5.5f),
                Glows =
                {
                    Glow("robot eye", 0.60f, 0.55f, 0.15f, C("#ff3a3a", 0.75f), C("#ff8a6a", 0.9f), 1.8f, 0.5f, flare: true, lite: true),
                    Glow("circuit strip top", 0.70f, 0.615f, 0.07f, C("#5ff4ff", 0.8f), C("#c8fbff", 0.9f), 1.3f, 0.6f),
                    Glow("circuit strip low", 0.70f, 0.487f, 0.07f, C("#5ff4ff", 0.8f), C("#c8fbff", 0.9f), 1.3f, 0.6f)
                },
                Shines = { Shine("frost crown", V(0.17f, 0.62f), V(0.83f, 0.97f), C("#e8fdff", 0.45f), 5f, 0.08f) },
                Signature = Sig.GlowFlare | Sig.ShineFlash, SignatureInterval = V(8f, 12f), SignatureDuration = 1.4f
            },
            new AvatarAnimationProfile
            {
                Id = "a_012", Intensity = 1,
                Description = "Pumpkin Lord: candle flicker inside the carved eyes / nose / grin, stem sways, gem pulses; signature = wicked laugh (head shake + face flare).",
                HeadCenter = V(0.5f, 0.57f), HeadRadius = V(0.31f, 0.28f), NeckPivot = V(0.5f, 0.26f),
                TiltDegrees = 2.2f, TiltPeriod = 5.5f, NodAmount = 0.006f, NodPeriod = 3.4f, BreathAmount = 0.006f, BreathPeriod = 3.6f,
                Parts = { Part("stem", V(0.55f, 0.84f), V(0.55f, 0.93f), 0.09f, 6f, 2.2f) },
                Glows =
                {
                    Glow("left eye", 0.367f, 0.653f, 0.15f, C("#ff9a2a", 0.7f), C("#ffd36a", 0.85f), 1f, 0.55f, flare: true, lite: true, flicker: true),
                    Glow("right eye", 0.574f, 0.653f, 0.15f, C("#ff9a2a", 0.7f), C("#ffd36a", 0.85f), 1f, 0.55f, flare: true, lite: true, flicker: true),
                    Glow("nose", 0.475f, 0.54f, 0.08f, C("#ff8a1a", 0.6f), C("#ffc24a", 0.75f), 1f, 0.5f, flare: true, flicker: true),
                    Glow("grin", 0.47f, 0.434f, 0.24f, C("#ff8a1a", 0.55f), C("#ffc24a", 0.7f), 1f, 0.5f, flare: true, flicker: true),
                    Glow("gem", 0.5f, 0.14f, 0.09f, C("#b46cff", 0.6f), C("#e0b8ff", 0.85f), 2.4f, 0.5f)
                },
                Signature = Sig.HeadShake | Sig.GlowFlare, SignatureInterval = V(8f, 12f), SignatureDuration = 1.5f
            },
            new AvatarAnimationProfile
            {
                Id = "a_013", Intensity = 1,
                Description = "Cyber Gamer: head bobs to a beat, RGB headset lights cycle, cyan eyes glow and blink; signature = beat drop (fast nods + eye flare).",
                HeadCenter = V(0.48f, 0.53f), HeadRadius = V(0.27f, 0.29f), NeckPivot = V(0.5f, 0.23f),
                TiltDegrees = 1.5f, TiltPeriod = 4f, NodAmount = 0.004f, NodPeriod = 0.9f, BreathAmount = 0.005f, BreathPeriod = 3.4f,
                Eyes = { Eye(0.363f, 0.537f, 0.05f, 0.04f), Eye(0.57f, 0.537f, 0.05f, 0.04f) }, BlinkInterval = V(2.6f, 5f),
                Glows =
                {
                    Glow("headset L", 0.13f, 0.49f, 0.12f, C("#2ff6ff", 0.85f), C("#ff3fd8", 0.85f), 3f, 0.3f, lite: true, rainbow: true),
                    Glow("headset R", 0.833f, 0.49f, 0.12f, C("#2ff6ff", 0.85f), C("#ff3fd8", 0.85f), 3f, 0.3f, lite: true, rainbow: true),
                    Glow("eye L", 0.363f, 0.537f, 0.1f, C("#2ff6ff", 0.45f), C("#9ffcff", 0.6f), 1.8f, 0.4f, flare: true, eye: 0),
                    Glow("eye R", 0.57f, 0.537f, 0.1f, C("#2ff6ff", 0.45f), C("#9ffcff", 0.6f), 1.8f, 0.4f, flare: true, eye: 1)
                },
                Signature = Sig.BeatNod | Sig.GlowFlare, SignatureInterval = V(7f, 10f), SignatureDuration = 1.8f
            },
            new AvatarAnimationProfile
            {
                Id = "a_014", Intensity = 1,
                Description = "Cosmic Alien: antennae sway and lag behind the head, antenna tips glow, big eyes blink; signature = antenna boing + tip flare.",
                HeadCenter = V(0.49f, 0.57f), HeadRadius = V(0.3f, 0.3f), NeckPivot = V(0.49f, 0.23f),
                TiltDegrees = 2f, TiltPeriod = 6f, NodAmount = 0.008f, NodPeriod = 4.6f, BreathAmount = 0.006f, BreathPeriod = 4.2f,
                Eyes = { Eye(0.340f, 0.554f, 0.12f, 0.115f), Eye(0.628f, 0.554f, 0.13f, 0.115f) }, BlinkInterval = V(3f, 6f),
                Parts =
                {
                    Part("antenna L", V(0.343f, 0.85f), V(0.215f, 0.948f), 0.08f, 5f, 2.4f),
                    Part("antenna R", V(0.654f, 0.85f), V(0.78f, 0.952f), 0.08f, 5f, 2.4f, 0.35f)
                },
                Glows =
                {
                    Glow("tip L", 0.215f, 0.948f, 0.1f, C("#c8b0ff", 0.7f), C("#7af2ff", 0.8f), 1.6f, 0.45f, flare: true, lite: true),
                    Glow("tip R", 0.78f, 0.952f, 0.1f, C("#c8b0ff", 0.7f), C("#7af2ff", 0.8f), 1.6f, 0.45f, flare: true, lite: true)
                },
                Signature = Sig.PartBoing | Sig.GlowFlare, SignatureInterval = V(8f, 11f), SignatureDuration = 1.6f
            },
            new AvatarAnimationProfile
            {
                Id = "a_015", Intensity = 1,
                Description = "Viking Warlord: heavy slow breathing, beard sways, eyes blink, steel helmet gleams; signature = battle-ready chin lift + helmet flash.",
                HeadCenter = V(0.5f, 0.55f), HeadRadius = V(0.28f, 0.31f), NeckPivot = V(0.5f, 0.2f),
                TiltDegrees = 1.4f, TiltPeriod = 7f, NodAmount = 0.004f, NodPeriod = 4.4f, BreathAmount = 0.009f, BreathPeriod = 4.6f,
                Eyes = { Eye(0.37f, 0.535f, 0.045f, 0.035f), Eye(0.56f, 0.535f, 0.045f, 0.035f) }, BlinkInterval = V(3.2f, 6f),
                Parts = { Part("beard", V(0.48f, 0.42f), V(0.48f, 0.22f), 0.22f, 1.6f, 3.2f) },
                Shines = { Shine("helmet", V(0.23f, 0.65f), V(0.77f, 0.92f), C("#ffffff", 0.5f), 4.5f, 0.07f) },
                Signature = Sig.ProudRise | Sig.ShineFlash, SignatureInterval = V(8f, 12f), SignatureDuration = 1.8f
            },

            // ============================================================ LEGENDARY (2-3 signature parts, more layers)
            new AvatarAnimationProfile
            {
                Id = "a_016", Intensity = 2,
                Description = "Master Chef: toque wobbles with the head, eyes blink, warm glints; signature = chef's wink + hat bounce + proud smile lift.",
                HeadCenter = V(0.5f, 0.53f), HeadRadius = V(0.26f, 0.28f), NeckPivot = V(0.5f, 0.22f),
                TiltDegrees = 2.2f, TiltPeriod = 5.2f, NodAmount = 0.006f, NodPeriod = 3.6f, BreathAmount = 0.007f, BreathPeriod = 3.8f,
                Eyes = { Eye(0.38f, 0.53f, 0.045f, 0.04f), Eye(0.56f, 0.535f, 0.045f, 0.04f) }, BlinkInterval = V(2.8f, 5f), WinkEye = 1,
                Parts = { Part("toque", V(0.5f, 0.74f), V(0.5f, 0.95f), 0.34f, 2.5f, 3f) },
                Glows = { Glow("glint", 0.62f, 0.86f, 0.06f, C("#fff6d0", 0.9f), C("#ffe08a", 1f), 2.4f, 0.8f, flare: true, sprite: CosmeticFxSprite.Glint) },
                Shines = { Shine("toque", V(0.27f, 0.72f), V(0.73f, 0.96f), C("#ffffff", 0.35f), 5.5f, 0.09f) },
                Signature = Sig.Wink | Sig.PartBoing | Sig.ProudRise, SignatureInterval = V(8f, 11f), SignatureDuration = 1.6f
            },
            new AvatarAnimationProfile
            {
                Id = "a_017", Intensity = 2,
                Description = "Ancient Mummy: slow eerie sway, glowing eyes blink and flicker; signature = awakening (eyes flare, head rises).",
                HeadCenter = V(0.5f, 0.55f), HeadRadius = V(0.27f, 0.3f), NeckPivot = V(0.5f, 0.23f),
                TiltDegrees = 2.6f, TiltPeriod = 7.5f, NodAmount = 0.005f, NodPeriod = 5f, BreathAmount = 0.005f, BreathPeriod = 5f,
                Eyes = { Eye(0.36f, 0.56f, 0.05f, 0.04f), Eye(0.57f, 0.56f, 0.05f, 0.04f) }, BlinkInterval = V(4f, 7f), DoubleBlinkChance = 0.35f,
                Glows =
                {
                    Glow("eye L", 0.36f, 0.56f, 0.15f, C("#ffd34a", 0.7f), C("#5cffb8", 0.6f), 2.2f, 0.5f, flare: true, lite: true, flicker: true, eye: 0),
                    Glow("eye R", 0.57f, 0.56f, 0.15f, C("#ffd34a", 0.7f), C("#5cffb8", 0.6f), 2.2f, 0.5f, flare: true, lite: true, flicker: true, eye: 1)
                },
                Signature = Sig.GlowFlare | Sig.ProudRise, SignatureInterval = V(8f, 12f), SignatureDuration = 2f
            },
            new AvatarAnimationProfile
            {
                Id = "a_018", Intensity = 2,
                Description = "Galaxy Astronaut: zero-g float, antennae bob inside/outside the bubble, chest lights blink, helmet glass sweep; signature = wink + antenna boing + glass flash.",
                HeadCenter = V(0.5f, 0.585f), HeadRadius = V(0.27f, 0.3f), NeckPivot = V(0.47f, 0.29f),
                TiltDegrees = 1.8f, TiltPeriod = 6.5f, NodAmount = 0.01f, NodPeriod = 4.8f, BreathAmount = 0.005f, BreathPeriod = 4.2f,
                Eyes = { Eye(0.358f, 0.577f, 0.105f, 0.1f), Eye(0.607f, 0.575f, 0.118f, 0.1f) }, BlinkInterval = V(3f, 5.5f), WinkEye = 1,
                Parts =
                {
                    Part("antenna L", V(0.39f, 0.85f), V(0.27f, 0.956f), 0.08f, 4.5f, 2.6f),
                    Part("antenna R", V(0.61f, 0.856f), V(0.73f, 0.956f), 0.08f, 4.5f, 2.6f, 0.4f)
                },
                Glows =
                {
                    Glow("ball L", 0.27f, 0.956f, 0.1f, C("#ff4fd8", 0.6f), C("#ffa8f0", 0.8f), 1.7f, 0.45f, flare: true, lite: true),
                    Glow("ball R", 0.73f, 0.956f, 0.1f, C("#ff4fd8", 0.6f), C("#ffa8f0", 0.8f), 1.7f, 0.45f, flare: true, lite: true),
                    Glow("chest pink", 0.46f, 0.12f, 0.07f, C("#ff4fa8", 0.9f), C("#ff4fa8", 0.2f), 1.2f, 1f, lite: true),
                    Glow("chest green", 0.54f, 0.12f, 0.07f, C("#3fff7a", 0.2f), C("#3fff7a", 0.9f), 1.2f, 1f, lite: true)
                },
                Shines = { Shine("helmet glass", V(0.14f, 0.32f), V(0.86f, 0.93f), C("#e8f6ff", 0.32f), 5f, 0.1f, -35f) },
                Signature = Sig.Wink | Sig.PartBoing | Sig.ShineFlash, SignatureInterval = V(8f, 11f), SignatureDuration = 1.6f
            },

            // ============================================================ MYTHIC (richest: signature + flares + shines)
            new AvatarAnimationProfile
            {
                Id = "a_019", Intensity = 3,
                Description = "Elite Commander: cool head bob, eyebrows raise over the shades, lens gleam, fang glint; signature = brow raise + shades flash + fang flare.",
                HeadCenter = V(0.5f, 0.55f), HeadRadius = V(0.3f, 0.32f), NeckPivot = V(0.5f, 0.23f),
                TiltDegrees = 1.8f, TiltPeriod = 5f, NodAmount = 0.005f, NodPeriod = 1.6f, BreathAmount = 0.006f, BreathPeriod = 3.6f,
                Lifts =
                {
                    new AvatarLift { Name = "brow L", Center = V(0.36f, 0.65f), Radius = V(0.085f, 0.035f), Offset = V(0f, 0.02f) },
                    new AvatarLift { Name = "brow R", Center = V(0.59f, 0.65f), Radius = V(0.085f, 0.035f), Offset = V(0f, 0.02f) }
                },
                Glows =
                {
                    Glow("fang", 0.545f, 0.405f, 0.06f, C("#ffffff", 0.85f), C("#fff6d0", 1f), 3f, 0.9f, flare: true, lite: true, sprite: CosmeticFxSprite.Glint),
                    Glow("lens glint", 0.3f, 0.57f, 0.07f, C("#ffffff", 0.8f), C("#c8fff0", 0.9f), 2.6f, 0.9f, flare: true, sprite: CosmeticFxSprite.Glint)
                },
                Shines = { Shine("shades", V(0.23f, 0.45f), V(0.73f, 0.6f), C("#ffffff", 0.55f), 3.6f, 0.05f, -30f) },
                Signature = Sig.Lift | Sig.ShineFlash | Sig.GlowFlare, SignatureInterval = V(8f, 11f), SignatureDuration = 1.7f
            },
            new AvatarAnimationProfile
            {
                Id = "a_020", Intensity = 3,
                Description = "Golden Emperor: regal slow sway, big eyes blink, crown and chest gems pulse, gold crown gleam; signature = proud rise + gem flare + crown flash.",
                HeadCenter = V(0.5f, 0.64f), HeadRadius = V(0.3f, 0.33f), NeckPivot = V(0.5f, 0.3f),
                TiltDegrees = 1.8f, TiltPeriod = 6.5f, NodAmount = 0.006f, NodPeriod = 4.4f, BreathAmount = 0.006f, BreathPeriod = 4.2f,
                Eyes = { Eye(0.348f, 0.593f, 0.11f, 0.106f), Eye(0.613f, 0.596f, 0.124f, 0.108f) }, BlinkInterval = V(3f, 5.5f),
                Glows =
                {
                    Glow("crown gem", 0.5f, 0.845f, 0.09f, C("#b46cff", 0.7f), C("#e0b8ff", 0.95f), 2.2f, 0.5f, flare: true, lite: true),
                    Glow("chest gem", 0.5f, 0.147f, 0.11f, C("#ff3f8a", 0.65f), C("#ff9ac8", 0.9f), 2.6f, 0.5f, flare: true, lite: true),
                    Glow("crown glint", 0.62f, 0.86f, 0.06f, C("#fff6c8", 0.9f), C("#ffd36a", 1f), 3.2f, 0.9f, flare: true, sprite: CosmeticFxSprite.Glint)
                },
                Shines = { Shine("crown", V(0.3f, 0.78f), V(0.7f, 0.93f), C("#fff1b0", 0.6f), 4f, 0.06f) },
                Signature = Sig.ProudRise | Sig.GlowFlare | Sig.ShineFlash, SignatureInterval = V(8f, 11f), SignatureDuration = 1.9f
            }
        };
    }
}
