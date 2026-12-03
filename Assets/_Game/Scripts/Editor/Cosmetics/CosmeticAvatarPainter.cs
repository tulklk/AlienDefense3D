using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static AlienDefense.EditorTools.Cosmetics.CosmeticCanvas;

namespace AlienDefense.EditorTools.Cosmetics
{
    /// <summary>Paints the 20 avatar portraits of the Galactic Commanders Collection in the game's existing 2D cartoon style (bold ink
    /// outline, two-tone cel shading, like the default alien Avatar.png). a_001 reuses that existing hand-made art on the new background;
    /// a_002..a_020 are procedural TEMPORARY ART (see COSMETICS_ART_BIBLE.md) until premium illustrated portraits replace them.</summary>
    public static class CosmeticAvatarPainter
    {
        public const string ExistingDefaultAvatar = "Assets/_Game/Art/Sprite/MainMenu/Avatar/Avatar.png";
        private static readonly Color Ink = Hex("#17142a");
        private const float Line = 0.0075f;
        private static readonly Vector2 HC = new Vector2(0.5f, 0.6f); // head centre
        private static readonly Vector2 LightShift = new Vector2(0.032f, -0.022f);

        private enum Head { Alien, Round, Square, Robot, Long }
        private enum Eyes { Almond, Round, Glow, Visor, Slit }
        private enum Mouth { Smile, Grin, Smirk, Stern, Open, None }
        private enum Fx { None, Stars, Snow, Embers, Bubbles, Sparks, Toxic, Sand, Nebula }

        private sealed class Ch
        {
            public string Id, File, Name;
            public Color Bg1, Bg2, Skin, Outfit, Accent, EyeColor = Color.black;
            public Head HeadShape = Head.Alien;
            public Eyes EyeType = Eyes.Almond;
            public Mouth MouthType = Mouth.Smile;
            public Fx Particles = Fx.Stars;
            public Fill SkinFill; // optional patterned skin
            public bool Pauldrons, Nostrils = true;
            public Action<CosmeticCanvas> Behind, Front, Face;
        }

        public static IEnumerable<(string id, string file)> Catalog()
        {
            foreach (Ch c in Chars()) yield return (c.Id, c.File);
        }

        public static Texture2D Paint(string id, int size)
        {
            foreach (Ch c in Chars())
            {
                if (c.Id == id) return Paint(c, size);
            }

            throw new ArgumentException("unknown avatar " + id);
        }

        // ------------------------------------------------------------------ painting

        private static Texture2D Paint(Ch ch, int size)
        {
            var cv = new CosmeticCanvas(size);
            Background(cv, ch);
            if (ch.Id == "a_001" && File.Exists(ExistingDefaultAvatar))
            {
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                t.LoadImage(File.ReadAllBytes(ExistingDefaultAvatar));
                cv.DrawTexture(t, new Rect(0.02f, -0.06f, 0.96f, 0.96f));
                UnityEngine.Object.DestroyImmediate(t);
            }
            else
            {
                ch.Behind?.Invoke(cv);
                Body(cv, ch);
                HeadPaint(cv, ch);
                EyesPaint(cv, ch);
                MouthPaint(cv, ch);
                ch.Face?.Invoke(cv);
                ch.Front?.Invoke(cv);
            }

            ParticlesPaint(cv, ch.Particles);
            // rounded portrait plate: the same corner rounding as the frames' opening (frame radius / opening width)
            cv.MaskAlpha(RoundBox(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), CosmeticFramePainter.OpeningRadius / (CosmeticFramePainter.OpeningHalf * 2f)));
            return cv.ToTexture();
        }

        private static void Background(CosmeticCanvas cv, Ch ch)
        {
            Vector2 c = new Vector2(0.42f, 0.62f);
            cv.Shape(RoundBox(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), 0f), p =>
            {
                float d = (p - c).magnitude / 0.8f;
                Color k = Color.Lerp(ch.Bg1, ch.Bg2, Mathf.Clamp01(d));
                float rays = Mathf.Repeat(Mathf.Atan2(p.y - c.y, p.x - c.x) / (2f * Mathf.PI) * 18f, 1f) < 0.5f ? 0.04f : 0f;
                return Color.Lerp(k, Color.white, rays * (1f - Mathf.Clamp01(d)));
            });
        }

        private static Sdf HeadSdf(Head h)
        {
            switch (h)
            {
                case Head.Round: return Ellipse(HC, 0.175f, 0.19f);
                case Head.Square: return RoundBox(HC, new Vector2(0.155f, 0.18f), 0.06f);
                case Head.Robot: return RoundBox(HC, new Vector2(0.165f, 0.175f), 0.045f);
                case Head.Long: return Ellipse(HC + new Vector2(0f, 0.015f), 0.155f, 0.215f);
                default: return SmoothUnion(Circle(HC + new Vector2(0f, 0.055f), 0.195f), Ellipse(HC + new Vector2(0f, -0.08f), 0.105f, 0.12f), 0.07f);
            }
        }

        private static void Body(CosmeticCanvas cv, Ch ch)
        {
            Sdf shoulders = Ellipse(new Vector2(0.5f, 0.05f), 0.4f, 0.27f);
            cv.Shape(shoulders, Cel(shoulders, ch.Outfit, Shade(ch.Outfit, 0.72f), LightShift, new Vector2(0.36f, 0.2f), 0.12f, 0.18f), Line, Ink);
            if (ch.Pauldrons)
            {
                foreach (float sx in new[] { -1f, 1f })
                {
                    Sdf pd = Ellipse(new Vector2(0.5f + sx * 0.27f, 0.235f), 0.11f, 0.075f, sx * -18f);
                    cv.Shape(pd, Cel(pd, ch.Accent, Shade(ch.Accent, 0.7f), LightShift, new Vector2(0.5f + sx * 0.25f, 0.265f), 0.05f, 0.45f), Line, Ink);
                }
            }

            Sdf neck = Capsule(new Vector2(0.5f, 0.24f), new Vector2(0.5f, 0.42f), 0.058f);
            Fill skin = ch.SkinFill ?? Solid(ch.Skin);
            cv.Shape(neck, p => p.x > 0.52f ? Shade(skin(p), 0.75f) : skin(p), Line, Ink);
            Sdf collar = RoundBox(new Vector2(0.5f, 0.29f), new Vector2(0.1f, 0.03f), 0.02f);
            cv.Shape(collar, Cel(collar, ch.Accent, Shade(ch.Accent, 0.7f), LightShift), Line, Ink);
        }

        private static void HeadPaint(CosmeticCanvas cv, Ch ch)
        {
            Sdf head = HeadSdf(ch.HeadShape);
            Fill skin = ch.SkinFill ?? Solid(ch.Skin);
            cv.Shape(head, p =>
            {
                Color b = skin(p);
                bool shadow = head(p + LightShift) > 0f;
                Color c = shadow ? Shade(b, 0.74f) : b;
                float hl = (p - (HC + new Vector2(-0.07f, 0.12f))).magnitude / 0.08f;
                if (hl < 1f) c = Color.Lerp(c, Color.white, (1f - hl * hl) * 0.22f);
                return c;
            }, Line, Ink);
        }

        private static void EyesPaint(CosmeticCanvas cv, Ch ch)
        {
            foreach (float sx in new[] { -1f, 1f })
            {
                Vector2 e = HC + new Vector2(sx * 0.078f, -0.005f);
                switch (ch.EyeType)
                {
                    case Eyes.Almond:
                    {
                        Sdf eye = Ellipse(e, 0.062f, 0.04f, sx * 24f);
                        cv.Shape(eye, Solid(Hex("#101018")), 0.004f, Ink);
                        cv.Shape(Ellipse(e + new Vector2(-0.016f, 0.014f), 0.014f, 0.01f, 30f), Solid(Color.white));
                        cv.Shape(Circle(e + new Vector2(0.018f, -0.012f), 0.005f), Solid(new Color(1f, 1f, 1f, 0.7f)));
                        break;
                    }
                    case Eyes.Round:
                    {
                        Sdf eye = Ellipse(e, 0.045f, 0.05f);
                        cv.Shape(eye, Solid(Color.white), 0.005f, Ink);
                        cv.Shape(Circle(e + new Vector2(sx * -0.004f, -0.004f), 0.028f), Radial(e + new Vector2(-0.008f, 0.004f), 0.03f, Color.Lerp(ch.EyeColor, Color.white, 0.3f), Shade(ch.EyeColor, 0.6f)));
                        cv.Shape(Circle(e + new Vector2(sx * -0.004f, -0.004f), 0.013f), Solid(Hex("#101018")));
                        cv.Shape(Circle(e + new Vector2(-0.012f, 0.014f), 0.008f), Solid(Color.white));
                        break;
                    }
                    case Eyes.Glow:
                    {
                        Sdf eye = Ellipse(e, 0.05f, 0.028f, sx * 14f);
                        cv.Glow(eye, new Color(ch.EyeColor.r, ch.EyeColor.g, ch.EyeColor.b, 0.6f), 0.04f);
                        cv.Shape(eye, Radial(e, 0.05f, Color.white, ch.EyeColor), 0.004f, Ink);
                        break;
                    }
                    case Eyes.Slit:
                    {
                        Sdf eye = Ellipse(e, 0.048f, 0.036f, sx * 18f);
                        cv.Shape(eye, Radial(e, 0.05f, Color.Lerp(ch.EyeColor, Color.white, 0.4f), ch.EyeColor), 0.005f, Ink);
                        cv.Shape(Ellipse(e, 0.008f, 0.03f), Solid(Hex("#101018")));
                        cv.Shape(Circle(e + new Vector2(-0.014f, 0.014f), 0.007f), Solid(Color.white));
                        break;
                    }
                }
            }

            if (ch.EyeType == Eyes.Visor)
            {
                Sdf visor = RoundBox(HC + new Vector2(0f, 0f), new Vector2(0.14f, 0.038f), 0.03f);
                cv.Glow(visor, new Color(ch.EyeColor.r, ch.EyeColor.g, ch.EyeColor.b, 0.55f), 0.04f);
                cv.Shape(visor, p => Color.Lerp(Color.white, ch.EyeColor, Mathf.Clamp01(Mathf.Abs(p.y - HC.y) / 0.04f + 0.3f)), Line, Ink);
            }

            if (ch.Nostrils && ch.HeadShape == Head.Alien)
            {
                cv.Shape(Circle(HC + new Vector2(-0.012f, -0.075f), 0.0055f), Solid(Ink));
                cv.Shape(Circle(HC + new Vector2(0.012f, -0.075f), 0.0055f), Solid(Ink));
            }
        }

        private static void MouthPaint(CosmeticCanvas cv, Ch ch)
        {
            Vector2 m = HC + new Vector2(0f, -0.115f);
            switch (ch.MouthType)
            {
                case Mouth.Smile: cv.Shape(Arc(m + new Vector2(0f, 0.03f), 0.04f, 215f, 325f, 0.0045f), Solid(Ink)); break;
                case Mouth.Smirk: cv.Shape(Arc(m + new Vector2(0.012f, 0.03f), 0.035f, 225f, 320f, 0.0045f), Solid(Ink)); break;
                case Mouth.Stern: cv.Shape(Capsule(m + new Vector2(-0.03f, 0f), m + new Vector2(0.03f, 0f), 0.0045f), Solid(Ink)); break;
                case Mouth.Open:
                {
                    Sdf mo = Ellipse(m, 0.03f, 0.018f);
                    cv.Shape(mo, Solid(Hex("#5a1f2a")), 0.0045f, Ink);
                    break;
                }
                case Mouth.Grin:
                {
                    Sdf mo = RoundBox(m, new Vector2(0.055f, 0.022f), 0.015f);
                    cv.Shape(mo, Solid(Hex("#3a1418")), 0.005f, Ink);
                    for (int i = -2; i <= 2; i++) cv.Shape(RoundBox(m + new Vector2(i * 0.021f, 0.006f), new Vector2(0.0085f, 0.01f), 0.003f), Solid(Hex("#fff6dc")), 0.0025f, Ink);
                    break;
                }
            }
        }

        private static void ParticlesPaint(CosmeticCanvas cv, Fx fx)
        {
            if (fx == Fx.None) return;
            for (int i = 0; i < 16; i++)
            {
                float x = Hash(i, 1.7f), y = Hash(i, 9.3f);
                if (x > 0.24f && x < 0.76f && y < 0.82f) continue; // keep the face clear
                var p = new Vector2(0.04f + x * 0.92f, 0.04f + y * 0.92f);
                float s = 0.006f + 0.01f * Hash(i, 4.1f);
                switch (fx)
                {
                    case Fx.Stars:
                    case Fx.Sparks:
                    {
                        Sdf star = Union(Ellipse(p, s * 2.2f, s * 0.4f), Ellipse(p, s * 0.4f, s * 2.2f));
                        cv.Glow(star, new Color(1f, 1f, 1f, 0.5f), s * 2f);
                        cv.Shape(star, Solid(fx == Fx.Sparks ? Hex("#bfe8ff") : Color.white));
                        break;
                    }
                    case Fx.Snow:
                        for (int k = 0; k < 3; k++) cv.Shape(Capsule(p - (Vector2)(Quaternion.Euler(0, 0, k * 60f) * Vector2.right) * s * 1.6f,
                            p + (Vector2)(Quaternion.Euler(0, 0, k * 60f) * Vector2.right) * s * 1.6f, s * 0.22f), Solid(new Color(1f, 1f, 1f, 0.9f)));
                        break;
                    case Fx.Embers: cv.Glow(Circle(p, s * 0.5f), new Color(1f, 0.55f, 0.15f, 0.8f), s * 1.6f); cv.Shape(Circle(p, s * 0.5f), Solid(Hex("#ffd27a"))); break;
                    case Fx.Bubbles: cv.Shape(Circle(p, s), Solid(new Color(1f, 1f, 1f, 0.18f)), 0.0025f, new Color(1f, 1f, 1f, 0.7f)); break;
                    case Fx.Toxic: cv.Glow(Circle(p, s * 0.6f), new Color(0.6f, 1f, 0.2f, 0.8f), s * 1.6f); cv.Shape(Circle(p, s * 0.6f), Solid(Hex("#e6ff9a"))); break;
                    case Fx.Sand: cv.Shape(Circle(p, s * 0.35f), Solid(new Color(1f, 0.9f, 0.6f, 0.75f))); break;
                    case Fx.Nebula: cv.Glow(Circle(p, s * 0.5f), new Color(0.75f, 0.55f, 1f, 0.8f), s * 2f); cv.Shape(Circle(p, s * 0.4f), Solid(Color.white)); break;
                }
            }
        }

        // ------------------------------------------------------------------ accessories

        private static void Goggles(CosmeticCanvas cv, float y, float r, Color glass, Color rim, bool onEyes)
        {
            if (!onEyes) cv.Shape(Intersect(RoundBox(new Vector2(0.5f, y), new Vector2(0.21f, 0.022f), 0.01f), Offset(HeadSdf(Head.Alien), 0.02f)), Solid(Hex("#3b2f2a")), Line * 0.8f, Ink);
            foreach (float sx in new[] { -1f, 1f })
            {
                Vector2 c = new Vector2(0.5f + sx * 0.078f, y);
                cv.Shape(Circle(c, r), Solid(rim), Line, Ink);
                cv.Shape(Circle(c, r * 0.72f), Radial(c + new Vector2(-r * 0.25f, r * 0.25f), r, Color.Lerp(glass, Color.white, 0.55f), glass), 0.004f, Ink);
                cv.Shape(Ellipse(c + new Vector2(-r * 0.25f, r * 0.28f), r * 0.22f, r * 0.12f, 35f), Solid(new Color(1f, 1f, 1f, 0.85f)));
            }

            cv.Shape(Capsule(new Vector2(0.5f - 0.078f + r, y), new Vector2(0.5f + 0.078f - r, y), 0.008f), Solid(rim), 0.003f, Ink);
        }

        private static void CrownOn(CosmeticCanvas cv, Vector2 b, float w, float h, Color gold, Color gem)
        {
            var v = new[]
            {
                b + new Vector2(-w, 0f), b + new Vector2(-w * 1.1f, h * 0.8f), b + new Vector2(-w * 0.5f, h * 0.45f), b + new Vector2(0f, h * 1.1f),
                b + new Vector2(w * 0.5f, h * 0.45f), b + new Vector2(w * 1.1f, h * 0.8f), b + new Vector2(w, 0f),
            };
            Sdf crown = Poly(v);
            cv.Shape(crown, Cel(crown, gold, Shade(gold, 0.72f), LightShift * 0.6f, b + new Vector2(-w * 0.3f, h * 0.5f), w * 0.4f, 0.45f), Line, Ink);
            Sdf band = RoundBox(b + new Vector2(0f, h * 0.12f), new Vector2(w * 1.02f, h * 0.16f), 0.008f);
            cv.Shape(band, Cel(band, Shade(gold, 0.9f), Shade(gold, 0.65f), LightShift * 0.4f), Line, Ink);
            Jewel(cv, b + new Vector2(0f, h * 0.13f), h * 0.14f, gem);
            Jewel(cv, b + new Vector2(0f, h * 1.1f), h * 0.1f, gem);
            Jewel(cv, b + new Vector2(-w * 1.1f, h * 0.8f), h * 0.08f, gem);
            Jewel(cv, b + new Vector2(w * 1.1f, h * 0.8f), h * 0.08f, gem);
        }

        private static void Jewel(CosmeticCanvas cv, Vector2 c, float r, Color col)
        {
            cv.Glow(Circle(c, r), new Color(col.r, col.g, col.b, 0.4f), r * 0.8f);
            cv.Shape(Circle(c, r), Radial(c + new Vector2(-r * 0.3f, r * 0.3f), r * 1.5f, Color.Lerp(col, Color.white, 0.5f), Shade(col, 0.6f)), 0.004f, Ink);
            cv.Shape(Ellipse(c + new Vector2(-r * 0.3f, r * 0.35f), r * 0.3f, r * 0.18f, 35f), Solid(new Color(1f, 1f, 1f, 0.85f)));
        }

        private static void Shard(CosmeticCanvas cv, Vector2 baseP, Vector2 tip, float w, Color light, Color dark)
        {
            Vector2 d = (tip - baseP).normalized, side = new Vector2(-d.y, d.x) * w;
            Sdf s = Poly(baseP - side, tip, baseP + side);
            cv.Shape(s, p => Vector2.Dot(p - baseP, side) < 0f ? light : dark, Line * 0.8f, Ink);
        }

        private static void Pauldron(CosmeticCanvas cv, float sx, Color col)
        {
            Sdf pd = Ellipse(new Vector2(0.5f + sx * 0.27f, 0.235f), 0.115f, 0.08f, sx * -18f);
            cv.Shape(pd, Cel(pd, col, Shade(col, 0.68f), LightShift, new Vector2(0.5f + sx * 0.24f, 0.275f), 0.05f, 0.5f), Line, Ink);
        }

        private static void ChestCore(CosmeticCanvas cv, Color col)
        {
            Vector2 c = new Vector2(0.5f, 0.155f);
            cv.Glow(Circle(c, 0.03f), new Color(col.r, col.g, col.b, 0.7f), 0.05f);
            cv.Shape(Circle(c, 0.032f), Radial(c, 0.035f, Color.white, col), Line * 0.8f, Ink);
        }

        // ------------------------------------------------------------------ the 20 characters

        private static IEnumerable<Ch> Chars()
        {
            Color gold = Hex("#f6c64a"), silver = Hex("#c9d2e0");

            yield return new Ch { Id = "a_001", File = "avatar_001_alien_commander", Name = "Alien Commander", Bg1 = Hex("#9ff3ff"), Bg2 = Hex("#2a8fd6"), Particles = Fx.Stars };

            yield return new Ch
            {
                Id = "a_002", File = "avatar_002_zombie_engineer", Name = "Zombie Engineer", Bg1 = Hex("#ffd59a"), Bg2 = Hex("#c0642a"), Particles = Fx.Sparks,
                Skin = Hex("#8fd06a"), Outfit = Hex("#3f6fb5"), Accent = Hex("#f2a23a"), HeadShape = Head.Square, EyeType = Eyes.Round, EyeColor = Hex("#e8d25a"),
                MouthType = Mouth.Grin, Nostrils = false,
                Behind = cv => { foreach (float sx in new[] { -1f, 1f }) cv.Shape(RoundBox(new Vector2(0.5f + sx * 0.075f, 0.36f), new Vector2(0.02f, 0.018f), 0.006f), Solid(silver), Line, Ink); },
                Face = cv =>
                {
                    cv.Shape(Capsule(HC + new Vector2(-0.12f, 0.1f), HC + new Vector2(0.05f, 0.13f), 0.004f), Solid(Ink));
                    for (int i = 0; i < 5; i++) cv.Shape(Capsule(HC + new Vector2(-0.11f + i * 0.04f, 0.09f + i * 0.0075f), HC + new Vector2(-0.1f + i * 0.04f, 0.125f + i * 0.0075f), 0.0035f), Solid(Ink));
                    cv.Shape(Capsule(HC + new Vector2(-0.12f, 0.06f), HC + new Vector2(-0.04f, 0.045f), 0.008f), Solid(Ink)); // brows
                    cv.Shape(Capsule(HC + new Vector2(0.04f, 0.055f), HC + new Vector2(0.12f, 0.075f), 0.008f), Solid(Ink));
                },
                Front = cv => Goggles(cv, HC.y + 0.165f, 0.042f, Hex("#7fd8ff"), Hex("#9aa4b5"), false),
            };

            yield return new Ch
            {
                Id = "a_003", File = "avatar_003_nova_valkyrie", Name = "Nova Valkyrie", Bg1 = Hex("#ffc3f0"), Bg2 = Hex("#8a3fd1"), Particles = Fx.Stars,
                Skin = Hex("#8fe07a"), Outfit = Hex("#6b3fb0"), Accent = silver, HeadShape = Head.Round, EyeType = Eyes.Slit, EyeColor = Hex("#ffb23a"),
                MouthType = Mouth.Smirk, Pauldrons = true, Nostrils = false,
                Behind = cv =>
                {
                    Sdf hairBack = Union(Ellipse(HC + new Vector2(0.06f, 0.06f), 0.23f, 0.25f, -20f), Ellipse(HC + new Vector2(0.19f, -0.09f), 0.08f, 0.17f, 15f));
                    cv.Shape(hairBack, Cel(hairBack, Hex("#d63fbf"), Hex("#8f2585"), LightShift), Line, Ink);
                },
                Front = cv =>
                {
                    Sdf bangs = Union(Ellipse(HC + new Vector2(0.03f, 0.15f), 0.19f, 0.08f, -18f), Ellipse(HC + new Vector2(0.14f, 0.11f), 0.07f, 0.11f, 30f));
                    cv.Shape(Intersect(bangs, Offset(HeadSdf(Head.Round), 0.04f)), Cel(bangs, Hex("#e65ad0"), Hex("#a32e96"), LightShift, HC + new Vector2(-0.05f, 0.18f), 0.06f, 0.35f), Line, Ink);
                    Jewel(cv, HC + new Vector2(0f, 0.1f), 0.016f, Hex("#ff5ad6"));
                },
            };

            yield return new Ch
            {
                Id = "a_004", File = "avatar_004_rookie_astronaut", Name = "Rookie Astronaut", Bg1 = Hex("#6fb6ff"), Bg2 = Hex("#16206a"), Particles = Fx.Stars,
                Skin = Hex("#9fe36a"), Outfit = Hex("#f2f4f8"), Accent = Hex("#ff8a2a"), HeadShape = Head.Alien, EyeType = Eyes.Round, EyeColor = Hex("#3a8bff"),
                MouthType = Mouth.Open,
                Front = cv =>
                {
                    Sdf dome = Circle(HC + new Vector2(0f, 0.01f), 0.265f);
                    cv.Shape(Subtract(dome, Offset(dome, -0.012f)), Solid(new Color(0.85f, 0.95f, 1f, 0.9f)), 0.004f, Ink);
                    cv.Shape(Offset(dome, -0.012f), Solid(new Color(0.6f, 0.85f, 1f, 0.12f)));
                    cv.Shape(Arc(HC + new Vector2(0f, 0.01f), 0.215f, 105f, 160f, 0.012f), Solid(new Color(1f, 1f, 1f, 0.7f)));
                    cv.Shape(Circle(HC + new Vector2(0.14f, 0.15f), 0.012f), Solid(new Color(1f, 1f, 1f, 0.8f)));
                    Sdf ring = RoundBox(new Vector2(0.5f, 0.335f), new Vector2(0.2f, 0.035f), 0.03f);
                    cv.Shape(ring, Cel(ring, Hex("#ff8a2a"), Hex("#c05a14"), LightShift), Line, Ink);
                },
            };

            yield return new Ch
            {
                Id = "a_005", File = "avatar_005_space_mechanic", Name = "Space Mechanic", Bg1 = Hex("#ffcf8a"), Bg2 = Hex("#b5541f"), Particles = Fx.Sparks,
                Skin = Hex("#4fd0c0"), Outfit = Hex("#5a6472"), Accent = Hex("#f2b43a"), HeadShape = Head.Alien, EyeType = Eyes.Almond, MouthType = Mouth.Smile,
                Front = cv =>
                {
                    Goggles(cv, HC.y - 0.005f, 0.06f, Hex("#ffb84a"), Hex("#6b7482"), true);
                    cv.Shape(Arc(HC + new Vector2(0f, 0.04f), 0.215f, 20f, 160f, 0.012f), Solid(Hex("#3b4350")), 0.004f, Ink);
                    cv.Shape(Circle(HC + new Vector2(-0.205f, 0.0f), 0.035f), Cel(Circle(HC + new Vector2(-0.205f, 0f), 0.035f), Hex("#6b7482"), Hex("#3b4350"), LightShift * 0.5f), Line, Ink);
                    cv.Shape(Capsule(HC + new Vector2(-0.2f, -0.03f), HC + new Vector2(-0.07f, -0.12f), 0.006f), Solid(Hex("#3b4350")), 0.003f, Ink);
                },
            };

            yield return new Ch
            {
                Id = "a_006", File = "avatar_006_cyber_sentinel", Name = "Cyber Sentinel", Bg1 = Hex("#8fe8ff"), Bg2 = Hex("#1f3e6e"), Particles = Fx.Sparks,
                Skin = Hex("#c8d2de"), Outfit = Hex("#8d9bb0"), Accent = Hex("#ff8a2a"), HeadShape = Head.Robot, EyeType = Eyes.Visor, EyeColor = Hex("#3fe6ff"),
                MouthType = Mouth.None, Nostrils = false, Pauldrons = true,
                Face = cv =>
                {
                    cv.Shape(Capsule(HC + new Vector2(-0.1f, -0.09f), HC + new Vector2(0.1f, -0.09f), 0.0045f), Solid(Ink));
                    for (int i = -2; i <= 2; i++) cv.Shape(Capsule(HC + new Vector2(i * 0.035f, -0.11f), HC + new Vector2(i * 0.035f, -0.14f), 0.004f), Solid(Ink));
                    cv.Shape(Capsule(HC + new Vector2(0f, 0.175f), HC + new Vector2(0f, 0.24f), 0.008f), Solid(Hex("#8d9bb0")), 0.004f, Ink);
                    Jewel(cv, HC + new Vector2(0f, 0.25f), 0.018f, Hex("#ff8a2a"));
                },
                Front = cv => ChestCore(cv, Hex("#3fe6ff")),
            };

            yield return new Ch
            {
                Id = "a_007", File = "avatar_007_toxic_mutant", Name = "Toxic Mutant", Bg1 = Hex("#d9ff7a"), Bg2 = Hex("#2f5a1f"), Particles = Fx.Toxic,
                Skin = Hex("#7fb85a"), Outfit = Hex("#4a5a48"), Accent = Hex("#8a9488"), HeadShape = Head.Square, EyeType = Eyes.Glow, EyeColor = Hex("#c6ff3a"),
                MouthType = Mouth.Grin, Pauldrons = true, Nostrils = false,
                Face = cv =>
                {
                    foreach (var (a, b) in new[] { (new Vector2(-0.12f, 0.12f), new Vector2(-0.08f, 0.05f)), (new Vector2(0.1f, -0.04f), new Vector2(0.14f, -0.1f)), (new Vector2(0.05f, 0.15f), new Vector2(0.1f, 0.09f)) })
                    {
                        Sdf vein = Capsule(HC + a, HC + b, 0.006f);
                        cv.Glow(vein, new Color(0.7f, 1f, 0.2f, 0.7f), 0.02f);
                        cv.Shape(vein, Solid(Hex("#e6ff7a")));
                    }

                    cv.Shape(Ellipse(HC + new Vector2(0.1f, 0.13f), 0.04f, 0.025f, 20f), Solid(Shade(Hex("#7fb85a"), 0.8f)), 0.004f, Ink);
                },
                Front = cv =>
                {
                    Vector2 c = new Vector2(0.38f, 0.13f);
                    cv.Glow(Circle(c, 0.035f), new Color(0.6f, 1f, 0.2f, 0.7f), 0.05f);
                    cv.Shape(RoundBox(c, new Vector2(0.03f, 0.045f), 0.012f), Radial(c, 0.05f, Hex("#f0ffb0"), Hex("#58c41f")), Line, Ink);
                },
            };

            yield return new Ch
            {
                Id = "a_008", File = "avatar_008_phantom_scout", Name = "Phantom Scout", Bg1 = Hex("#7ff0d9"), Bg2 = Hex("#123c46"), Particles = Fx.Sparks,
                Skin = Hex("#7ad1a5"), Outfit = Hex("#1f5a5e"), Accent = Hex("#2f7a7e"), HeadShape = Head.Alien, EyeType = Eyes.Visor, EyeColor = Hex("#5affd0"),
                MouthType = Mouth.None, Nostrils = false,
                Behind = cv =>
                {
                    Sdf hood = Union(Ellipse(HC + new Vector2(0f, 0.02f), 0.27f, 0.3f), Ellipse(new Vector2(0.5f, 0.26f), 0.3f, 0.12f));
                    cv.Shape(hood, Cel(hood, Hex("#1f6a6e"), Hex("#123f42"), LightShift), Line, Ink);
                },
                Front = cv =>
                {
                    Sdf mask = Intersect(HeadSdf(Head.Alien), RoundBox(HC + new Vector2(0f, -0.11f), new Vector2(0.2f, 0.07f), 0.02f));
                    cv.Shape(mask, Cel(mask, Hex("#2d3a44"), Hex("#1a232a"), LightShift), Line, Ink);
                    cv.Shape(Arc(HC + new Vector2(0f, 0.02f), 0.245f, 25f, 155f, 0.014f), Solid(Hex("#2a8a8e")), 0.004f, Ink);
                },
            };

            yield return new Ch
            {
                Id = "a_009", File = "avatar_009_frost_guardian", Name = "Frost Guardian", Bg1 = Hex("#e8fbff"), Bg2 = Hex("#3f8fd6"), Particles = Fx.Snow,
                Skin = Hex("#bdefff"), Outfit = Hex("#5aa8e6"), Accent = Hex("#e8f8ff"), HeadShape = Head.Long, EyeType = Eyes.Glow, EyeColor = Hex("#3fa8ff"),
                MouthType = Mouth.Stern, Pauldrons = true, Nostrils = false,
                Behind = cv =>
                {
                    for (int i = -2; i <= 2; i++)
                    {
                        Vector2 b = HC + new Vector2(i * 0.06f, 0.17f);
                        Shard(cv, b, b + new Vector2(i * 0.03f, 0.13f - Mathf.Abs(i) * 0.03f), 0.03f, Hex("#ffffff"), Hex("#8fd2ff"));
                    }
                },
                Face = cv =>
                {
                    cv.Shape(Capsule(HC + new Vector2(-0.12f, 0.055f), HC + new Vector2(-0.04f, 0.04f), 0.007f), Solid(Hex("#ffffff")), 0.003f, Ink);
                    cv.Shape(Capsule(HC + new Vector2(0.04f, 0.04f), HC + new Vector2(0.12f, 0.055f), 0.007f), Solid(Hex("#ffffff")), 0.003f, Ink);
                },
            };

            yield return new Ch
            {
                Id = "a_010", File = "avatar_010_desert_nomad", Name = "Desert Nomad", Bg1 = Hex("#ffe9a8"), Bg2 = Hex("#d0862a"), Particles = Fx.Sand,
                Skin = Hex("#d6b05a"), Outfit = Hex("#b5763a"), Accent = Hex("#c99a4a"), HeadShape = Head.Alien, EyeType = Eyes.Almond, MouthType = Mouth.None,
                Front = cv =>
                {
                    Sdf scarf = Union(Intersect(HeadSdf(Head.Alien), RoundBox(HC + new Vector2(0f, -0.13f), new Vector2(0.2f, 0.075f), 0.03f)),
                        Ellipse(new Vector2(0.5f, 0.335f), 0.17f, 0.07f));
                    cv.Shape(scarf, Cel(scarf, Hex("#e0c08a"), Hex("#a8824a"), LightShift), Line, Ink);
                    cv.Shape(Capsule(new Vector2(0.58f, 0.27f), new Vector2(0.66f, 0.12f), 0.03f), Solid(Hex("#c9a46a")), Line, Ink);
                    Goggles(cv, HC.y + 0.14f, 0.045f, Hex("#ff9a3a"), Hex("#8a6a3a"), false);
                },
            };

            yield return new Ch
            {
                Id = "a_011", File = "avatar_011_shadow_assassin", Name = "Shadow Assassin", Bg1 = Hex("#b56aff"), Bg2 = Hex("#140a24"), Particles = Fx.Nebula,
                Skin = Hex("#5a4a7a"), Outfit = Hex("#221a33"), Accent = Hex("#6b3fb0"), HeadShape = Head.Alien, EyeType = Eyes.Glow, EyeColor = Hex("#c45aff"),
                MouthType = Mouth.None, Nostrils = false, Pauldrons = true,
                Behind = cv =>
                {
                    Sdf hood = Union(Poly(HC + new Vector2(-0.27f, -0.25f), HC + new Vector2(0f, 0.36f), HC + new Vector2(0.27f, -0.25f)), Ellipse(HC + new Vector2(0f, 0f), 0.25f, 0.28f));
                    cv.Shape(hood, Cel(hood, Hex("#2a1f3f"), Hex("#150f22"), LightShift), Line, Ink);
                },
                Front = cv =>
                {
                    Sdf mask = Intersect(HeadSdf(Head.Alien), Poly(HC + new Vector2(-0.22f, -0.04f), HC + new Vector2(0f, -0.075f), HC + new Vector2(0.22f, -0.04f), HC + new Vector2(0.22f, -0.3f), HC + new Vector2(-0.22f, -0.3f)));
                    cv.Shape(mask, Cel(mask, Hex("#1c1528"), Hex("#0d0914"), LightShift), Line, Ink);
                    cv.Shape(Capsule(HC + new Vector2(-0.06f, -0.12f), HC + new Vector2(0.06f, -0.12f), 0.004f), Solid(Hex("#c45aff")));
                },
            };

            yield return new Ch
            {
                Id = "a_012", File = "avatar_012_crimson_warlord", Name = "Crimson Warlord", Bg1 = Hex("#ffb05a"), Bg2 = Hex("#5a0f12"), Particles = Fx.Embers,
                Skin = Hex("#d65a4a"), Outfit = Hex("#2a1a1c"), Accent = Hex("#b8282a"), HeadShape = Head.Square, EyeType = Eyes.Slit, EyeColor = Hex("#ffb43a"),
                MouthType = Mouth.Stern, Nostrils = false,
                Behind = cv => { Pauldron(cv, -1f, Hex("#c0282a")); Pauldron(cv, 1f, Hex("#c0282a")); },
                Face = cv =>
                {
                    cv.Shape(Capsule(HC + new Vector2(-0.13f, 0.065f), HC + new Vector2(-0.035f, 0.035f), 0.009f), Solid(Ink));
                    cv.Shape(Capsule(HC + new Vector2(0.035f, 0.035f), HC + new Vector2(0.13f, 0.065f), 0.009f), Solid(Ink));
                    Sdf scar = Capsule(HC + new Vector2(0.06f, 0.13f), HC + new Vector2(0.1f, -0.03f), 0.006f);
                    cv.Glow(scar, new Color(1f, 0.55f, 0.1f, 0.7f), 0.02f);
                    cv.Shape(scar, Solid(Hex("#ffb43a")));
                },
                Front = cv =>
                {
                    Sdf helm = Intersect(Offset(HeadSdf(Head.Square), 0.018f), RoundBox(HC + new Vector2(0f, 0.17f), new Vector2(0.2f, 0.06f), 0.02f));
                    cv.Shape(helm, Cel(helm, Hex("#3a2628"), Hex("#1f1415"), LightShift, HC + new Vector2(-0.06f, 0.2f), 0.05f, 0.3f), Line, Ink);
                    foreach (float sx in new[] { -1f, 1f }) Shard(cv, HC + new Vector2(sx * 0.13f, 0.2f), HC + new Vector2(sx * 0.21f, 0.3f), 0.025f, Hex("#ff8a3a"), Hex("#b8282a"));
                    ChestCore(cv, Hex("#ff7a1a"));
                },
            };

            yield return new Ch
            {
                Id = "a_013", File = "avatar_013_ocean_guardian", Name = "Ocean Guardian", Bg1 = Hex("#7ff2e0"), Bg2 = Hex("#0e3f5e"), Particles = Fx.Bubbles,
                Skin = Hex("#5fd6c8"), Outfit = Hex("#2f7f8a"), Accent = Hex("#d9c08a"), HeadShape = Head.Long, EyeType = Eyes.Round, EyeColor = Hex("#2fb8ff"),
                MouthType = Mouth.Smile, Nostrils = false, Pauldrons = true,
                Behind = cv =>
                {
                    foreach (float sx in new[] { -1f, 1f })
                    {
                        Sdf fin = Poly(HC + new Vector2(sx * 0.13f, 0.06f), HC + new Vector2(sx * 0.27f, 0.12f), HC + new Vector2(sx * 0.24f, 0.01f), HC + new Vector2(sx * 0.27f, -0.06f), HC + new Vector2(sx * 0.13f, -0.06f));
                        cv.Shape(fin, Cel(fin, Hex("#3fb8c8"), Hex("#22808e"), LightShift), Line, Ink);
                    }

                    Sdf crest = Poly(HC + new Vector2(-0.05f, 0.2f), HC + new Vector2(0f, 0.33f), HC + new Vector2(0.05f, 0.2f));
                    cv.Shape(crest, Cel(crest, Hex("#3fb8c8"), Hex("#22808e"), LightShift), Line, Ink);
                },
                Front = cv =>
                {
                    for (int i = -3; i <= 3; i++)
                    {
                        Vector2 pc = new Vector2(0.5f + i * 0.035f, 0.315f - Mathf.Abs(i) * 0.008f);
                        cv.Shape(Circle(pc, 0.013f), Radial(pc + new Vector2(-0.004f, 0.004f), 0.016f, Color.white, Hex("#d0dce8")), 0.003f, Ink);
                    }

                    cv.Shape(Capsule(new Vector2(0.32f, 0.07f), new Vector2(0.35f, 0.16f), 0.01f), Solid(Hex("#ff7a8a")), 0.004f, Ink);
                    cv.Shape(Capsule(new Vector2(0.34f, 0.12f), new Vector2(0.3f, 0.17f), 0.008f), Solid(Hex("#ff7a8a")), 0.004f, Ink);
                    Jewel(cv, HC + new Vector2(0f, 0.17f), 0.02f, Hex("#3fe0d0"));
                },
            };

            yield return new Ch
            {
                Id = "a_014", File = "avatar_014_ancient_pharaoh", Name = "Ancient Pharaoh", Bg1 = Hex("#ffe08a"), Bg2 = Hex("#6a3f12"), Particles = Fx.Sand,
                Skin = Hex("#a6c86a"), Outfit = Hex("#2f4fbf"), Accent = gold, HeadShape = Head.Long, EyeType = Eyes.Slit, EyeColor = Hex("#2fd0c8"),
                MouthType = Mouth.Stern, Nostrils = false,
                Behind = cv =>
                {
                    Sdf nemes = Poly(HC + new Vector2(-0.19f, 0.18f), HC + new Vector2(0.19f, 0.18f), HC + new Vector2(0.27f, -0.26f), HC + new Vector2(-0.27f, -0.26f));
                    cv.Shape(nemes, p => Mathf.Repeat((p.y - HC.y) * 22f, 1f) < 0.5f ? gold : Hex("#2f4fbf"), Line, Ink);
                },
                Front = cv =>
                {
                    Sdf band = Intersect(Offset(HeadSdf(Head.Long), 0.012f), RoundBox(HC + new Vector2(0f, 0.13f), new Vector2(0.2f, 0.035f), 0.01f));
                    cv.Shape(band, Cel(band, gold, Shade(gold, 0.7f), LightShift), Line, Ink);
                    Jewel(cv, HC + new Vector2(0f, 0.14f), 0.024f, Hex("#2fd0c8"));
                    Sdf collar = Ellipse(new Vector2(0.5f, 0.24f), 0.2f, 0.07f);
                    cv.Shape(collar, p => Mathf.Repeat((p - new Vector2(0.5f, 0.24f)).magnitude * 60f, 1f) < 0.5f ? gold : Hex("#2fd0c8"), Line, Ink);
                    foreach (float sx in new[] { -1f, 1f }) cv.Shape(Capsule(HC + new Vector2(sx * 0.1f, -0.02f), HC + new Vector2(sx * 0.15f, -0.035f), 0.005f), Solid(Ink));
                },
            };

            yield return new Ch
            {
                Id = "a_015", File = "avatar_015_thunder_knight", Name = "Thunder Knight", Bg1 = Hex("#9fd8ff"), Bg2 = Hex("#16285e"), Particles = Fx.Sparks,
                Skin = Hex("#b8c6d8"), Outfit = Hex("#4a6a9a"), Accent = Hex("#c9d6ea"), HeadShape = Head.Robot, EyeType = Eyes.Visor, EyeColor = Hex("#4fb6ff"),
                MouthType = Mouth.None, Nostrils = false,
                Behind = cv => { Pauldron(cv, -1f, Hex("#c9d6ea")); Pauldron(cv, 1f, Hex("#c9d6ea")); },
                Face = cv =>
                {
                    Sdf crest = Poly(HC + new Vector2(-0.025f, 0.17f), HC + new Vector2(0f, 0.31f), HC + new Vector2(0.025f, 0.17f));
                    cv.Shape(crest, Cel(crest, Hex("#4fb6ff"), Hex("#2a6ab8"), LightShift * 0.5f), Line, Ink);
                    foreach (float sx in new[] { -1f, 1f }) Shard(cv, HC + new Vector2(sx * 0.15f, 0.1f), HC + new Vector2(sx * 0.25f, 0.2f), 0.02f, Hex("#e8f0ff"), Hex("#9aa8c2"));
                    cv.Shape(RoundBox(HC + new Vector2(0f, -0.1f), new Vector2(0.09f, 0.035f), 0.01f), Solid(Hex("#8d9bb0")), Line * 0.8f, Ink);
                },
                Front = cv =>
                {
                    ChestCore(cv, Hex("#4fb6ff"));
                    var pts = new[] { new Vector2(0.18f, 0.9f), new Vector2(0.22f, 0.83f), new Vector2(0.19f, 0.82f), new Vector2(0.24f, 0.74f) };
                    for (int i = 0; i < pts.Length - 1; i++)
                    {
                        Sdf seg = Capsule(pts[i], pts[i + 1], 0.006f);
                        cv.Glow(seg, new Color(0.4f, 0.8f, 1f, 0.6f), 0.02f);
                        cv.Shape(seg, Solid(Color.white));
                    }
                },
            };

            yield return new Ch
            {
                Id = "a_016", File = "avatar_016_galactic_emperor", Name = "Galactic Emperor", Bg1 = Hex("#ffe08a"), Bg2 = Hex("#4a1f7a"), Particles = Fx.Stars,
                Skin = Hex("#b9a2ff"), Outfit = Hex("#5a2fa0"), Accent = gold, HeadShape = Head.Long, EyeType = Eyes.Slit, EyeColor = Hex("#ffc83a"),
                MouthType = Mouth.Smirk, Nostrils = false, Pauldrons = true,
                Behind = cv =>
                {
                    Sdf cape = Ellipse(new Vector2(0.5f, 0.15f), 0.47f, 0.22f);
                    cv.Shape(cape, Cel(cape, Hex("#8a1f3f"), Hex("#5a1228"), LightShift), Line, Ink);
                },
                Front = cv =>
                {
                    CrownOn(cv, HC + new Vector2(0f, 0.19f), 0.13f, 0.12f, gold, Hex("#ff3a6a"));
                    Jewel(cv, new Vector2(0.5f, 0.29f), 0.02f, Hex("#9a5aff"));
                },
            };

            yield return new Ch
            {
                Id = "a_017", File = "avatar_017_celestial_queen", Name = "Celestial Queen", Bg1 = Hex("#ffffff"), Bg2 = Hex("#7ab8ff"), Particles = Fx.Stars,
                Skin = Hex("#f2eaff"), Outfit = Hex("#fff6e0"), Accent = Hex("#e9c46a"), HeadShape = Head.Round, EyeType = Eyes.Round, EyeColor = Hex("#8a6aff"),
                MouthType = Mouth.Smile, Nostrils = false, Pauldrons = true,
                SkinFill = p => Color.Lerp(Hex("#f6f0ff"), Hex("#d8ecff"), Mathf.Clamp01((p.x - 0.35f) * 2f)),
                Behind = cv =>
                {
                    Sdf hair = Union(Ellipse(HC + new Vector2(0f, -0.04f), 0.25f, 0.27f), Ellipse(new Vector2(0.5f, 0.26f), 0.27f, 0.12f));
                    cv.Shape(hair, p => Color.Lerp(Hex("#bfe6ff"), Hex("#d9c2ff"), Mathf.Clamp01((p.y - 0.25f) * 2.5f)), Line, Ink);
                },
                Front = cv =>
                {
                    for (int i = -2; i <= 2; i++)
                    {
                        Vector2 b = HC + new Vector2(i * 0.055f, 0.235f + (2 - Mathf.Abs(i)) * 0.012f);
                        Shard(cv, b, b + new Vector2(0f, 0.08f - Mathf.Abs(i) * 0.015f), 0.018f, Hex("#ffffff"), Hex("#9fd2ff"));
                    }

                    cv.Shape(Arc(HC + new Vector2(0f, 0.04f), 0.2f, 35f, 145f, 0.008f), Solid(Hex("#e9c46a")), 0.003f, Ink);
                    Jewel(cv, HC + new Vector2(0f, 0.15f), 0.018f, Hex("#5ab8ff"));
                },
            };

            yield return new Ch
            {
                Id = "a_018", File = "avatar_018_dragon_commander", Name = "Dragon Commander", Bg1 = Hex("#ffc46a"), Bg2 = Hex("#7a1212"), Particles = Fx.Embers,
                Skin = Hex("#3fbf8a"), Outfit = Hex("#b8282a"), Accent = gold, HeadShape = Head.Long, EyeType = Eyes.Slit, EyeColor = Hex("#ffd23a"),
                MouthType = Mouth.Smirk, Nostrils = false, Pauldrons = true,
                SkinFill = p =>
                {
                    float sc = Mathf.Repeat(p.x * 40f + Mathf.Floor(p.y * 40f) * 0.5f, 1f);
                    return Color.Lerp(Hex("#3fbf8a"), Hex("#2a8a6a"), Mathf.Abs(sc - 0.5f) * 1.2f);
                },
                Behind = cv =>
                {
                    foreach (float sx in new[] { -1f, 1f })
                    {
                        Sdf horn = Poly(HC + new Vector2(sx * 0.07f, 0.17f), HC + new Vector2(sx * 0.2f, 0.33f), HC + new Vector2(sx * 0.14f, 0.15f));
                        cv.Shape(horn, Cel(horn, Hex("#f2e2b0"), Hex("#b89a5a"), LightShift * 0.5f), Line, Ink);
                    }
                },
                Front = cv =>
                {
                    Sdf plate = Intersect(Offset(HeadSdf(Head.Long), 0.012f), RoundBox(HC + new Vector2(0f, 0.17f), new Vector2(0.2f, 0.045f), 0.015f));
                    cv.Shape(plate, Cel(plate, gold, Shade(gold, 0.7f), LightShift), Line, Ink);
                    Jewel(cv, HC + new Vector2(0f, 0.17f), 0.02f, Hex("#ff3a2a"));
                    ChestCore(cv, Hex("#ff8a2a"));
                },
            };

            yield return new Ch
            {
                Id = "a_019", File = "avatar_019_cosmic_overlord", Name = "Cosmic Overlord", Bg1 = Hex("#7a5aff"), Bg2 = Hex("#0a0820"), Particles = Fx.Nebula,
                Skin = Hex("#4a3aa8"), Outfit = Hex("#22184a"), Accent = Hex("#9a7aff"), HeadShape = Head.Alien, EyeType = Eyes.Glow, EyeColor = Hex("#7af2ff"),
                MouthType = Mouth.None, Nostrils = false, Pauldrons = true,
                SkinFill = p =>
                {
                    float n = Fbm(p * 11f + new Vector2(4.2f, 1.3f), 4);
                    Color c = Color.Lerp(Hex("#2a1f7a"), Hex("#b04dff"), n);
                    c = Color.Lerp(c, Hex("#39c6ff"), Mathf.Clamp01(Fbm(p * 17f, 3) - 0.5f) * 2f);
                    return Hash(Mathf.Floor(p.x * 300f), Mathf.Floor(p.y * 300f)) > 0.985f ? Color.white : c;
                },
                Front = cv =>
                {
                    for (int i = 0; i < 5; i++)
                    {
                        float a = (60f + i * 15f) * Mathf.Deg2Rad;
                        Vector2 c = HC + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.3f;
                        Sdf frag = RoundBox(c, new Vector2(0.014f, 0.022f), 0.004f, i * 25f);
                        cv.Glow(frag, new Color(0.6f, 0.9f, 1f, 0.7f), 0.025f);
                        cv.Shape(frag, Solid(Hex("#bff6ff")), 0.003f, Ink);
                    }

                    Jewel(cv, HC + new Vector2(0f, 0.13f), 0.022f, Hex("#7af2ff"));
                },
            };

            yield return new Ch
            {
                Id = "a_020", File = "avatar_020_genesis_guardian", Name = "Genesis Guardian", Bg1 = Hex("#fffbe8"), Bg2 = Hex("#2fa8c8"), Particles = Fx.Stars,
                Skin = Hex("#e8fbff"), Outfit = Hex("#fff3d0"), Accent = Hex("#e9c46a"), HeadShape = Head.Long, EyeType = Eyes.Glow, EyeColor = Hex("#4fe3ff"),
                MouthType = Mouth.Smile, Nostrils = false, Pauldrons = true,
                SkinFill = p => Color.Lerp(Hex("#f2fdff"), Hex("#bfeaff"), Mathf.Clamp01((p.x - 0.35f) * 2.2f)),
                Behind = cv =>
                {
                    Vector2 c = HC + new Vector2(0f, 0.05f);
                    cv.Glow(Circle(c, 0.27f), new Color(0.6f, 0.95f, 1f, 0.55f), 0.06f);
                    cv.Shape(Subtract(Circle(c, 0.29f), Circle(c, 0.27f)), p => HueShift(0.5f + (p.x - 0.5f) * 0.6f, 0.45f, 1f), 0.003f, Ink);
                },
                Front = cv =>
                {
                    for (int i = -2; i <= 2; i++)
                    {
                        Vector2 b = HC + new Vector2(i * 0.05f, 0.21f);
                        Shard(cv, b, b + new Vector2(i * 0.02f, 0.11f - Mathf.Abs(i) * 0.025f), 0.022f, Hex("#fff8e0"), Hex("#e0b85a"));
                    }

                    Sdf circlet = Intersect(Offset(HeadSdf(Head.Long), 0.014f), RoundBox(HC + new Vector2(0f, 0.16f), new Vector2(0.2f, 0.03f), 0.01f));
                    cv.Shape(circlet, Cel(circlet, Hex("#ffe9a8"), Hex("#d6ae52"), LightShift), Line, Ink);
                    Jewel(cv, HC + new Vector2(0f, 0.165f), 0.024f, Hex("#4fe3ff"));
                    ChestCore(cv, Hex("#4fe3ff"));
                    Jewel(cv, new Vector2(0.5f + 0.27f, 0.24f), 0.016f, Hex("#c07bff"));
                    Jewel(cv, new Vector2(0.5f - 0.27f, 0.24f), 0.016f, Hex("#c07bff"));
                },
            };
        }
    }
}
