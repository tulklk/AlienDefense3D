using System;
using System.Collections.Generic;
using UnityEngine;
using static AlienDefense.EditorTools.Cosmetics.CosmeticCanvas;

namespace AlienDefense.EditorTools.Cosmetics
{
    /// <summary>Paints the 20 avatar frames of the Galactic Commanders Collection on one shared geometry (see COSMETICS_ART_BIBLE.md):
    /// rounded-square portrait opening 74% of the canvas, ring 5.5% thick, ornaments within 98%. Fully transparent inside the opening
    /// and outside the frame; every frame fits every avatar.</summary>
    public static class CosmeticFramePainter
    {
        public static readonly Vector2 C = new Vector2(0.5f, 0.5f);
        public const float OpeningHalf = 0.37f, OpeningRadius = 0.1f, Ring = 0.056f;
        public const float OuterHalf = OpeningHalf + Ring;
        private static readonly Color Ink = Hex("#1c1830");

        public static Sdf Opening => RoundBox(C, new Vector2(OpeningHalf, OpeningHalf), OpeningRadius);
        private static Sdf Outer(float grow = 0f) => RoundBox(C, new Vector2(OuterHalf + grow, OuterHalf + grow), OpeningRadius + Ring + grow);
        private static Sdf RingSdf(float grow = 0f) => Subtract(Outer(grow), Opening);

        /// <summary>Material of the ring at point p: t = 0 at the opening edge .. 1 at the outer edge; ang = 0..1 around the frame.</summary>
        private delegate Color Mat(Vector2 p, float t, float ang);

        private sealed class Spec
        {
            public string Id, File;
            public Mat Base;
            public float Metal = 0.6f, Shine = 28f, Bevel = 1f;
            public Color? Glow;
            public float GlowR = 0.035f;
            public Action<CosmeticCanvas> Behind, Front;
        }

        public static IEnumerable<(string id, string file)> Catalog()
        {
            foreach (Spec s in Specs()) yield return (s.Id, s.File);
        }

        public static Texture2D Paint(string id, int size)
        {
            foreach (Spec s in Specs())
            {
                if (s.Id == id) return Paint(s, size);
            }

            throw new ArgumentException("unknown frame " + id);
        }

        private static Texture2D Paint(Spec s, int size)
        {
            var cv = new CosmeticCanvas(size);
            if (s.Glow.HasValue) cv.Glow(Outer(), s.Glow.Value, s.GlowR);
            s.Behind?.Invoke(cv);
            Sdf open = Opening;
            float T = Ring;
            Vector3 L = new Vector3(-0.45f, 0.62f, 0.64f).normalized, H = (L + Vector3.forward).normalized;
            cv.Shape(RingSdf(), p =>
            {
                float dIn = open(p);
                float t = Mathf.Clamp01(dIn / T);
                const float e = 0.0015f;
                var g = new Vector2(open(p + new Vector2(e, 0f)) - open(p - new Vector2(e, 0f)), open(p + new Vector2(0f, e)) - open(p - new Vector2(0f, e))).normalized;
                float slope = Mathf.Cos(Mathf.PI * t) * 1.6f * s.Bevel; // dome profile: rises at the inner edge, falls at the outer edge
                var n = new Vector3(-g.x * slope, -g.y * slope, 1f).normalized;
                float ang = (Mathf.Atan2(p.y - 0.5f, p.x - 0.5f) / (2f * Mathf.PI) + 1f) % 1f;
                Color b = s.Base(p, t, ang);
                float diff = Mathf.Clamp01(Vector3.Dot(n, L)) * 0.65f + 0.45f;
                float spec = Mathf.Pow(Mathf.Clamp01(Vector3.Dot(n, H)), s.Shine) * s.Metal;
                Color c = new Color(b.r * diff + spec, b.g * diff + spec, b.b * diff + spec, b.a);
                return c;
            }, 0.0045f, Ink, new Rect(0.5f - OuterHalf, 0.5f - OuterHalf, OuterHalf * 2f, OuterHalf * 2f));
            // inner lip: a thin dark line that seats the portrait
            cv.Shape(Subtract(Offset(open, 0.006f), open), Solid(Shade(Ink, 1.3f)));
            s.Front?.Invoke(cv);
            return cv.ToTexture();
        }

        // ------------------------------------------------------------------ ornament helpers

        private static void Gem(CosmeticCanvas cv, Vector2 c, float r, Color col, int sides = 0, float rot = 0f)
        {
            Sdf shape = sides <= 0 ? Circle(c, r) : RegularPoly(c, r, sides, rot);
            cv.Glow(shape, new Color(col.r, col.g, col.b, 0.45f), r * 0.7f);
            cv.Shape(shape, p =>
            {
                float d = (p - (c + new Vector2(-r * 0.3f, r * 0.35f))).magnitude / (r * 1.6f);
                Color k = Color.Lerp(Color.Lerp(col, Color.white, 0.45f), Shade(col, 0.55f), Mathf.Clamp01(d));
                return k;
            }, 0.004f, Ink);
            cv.Shape(Ellipse(c + new Vector2(-r * 0.32f, r * 0.36f), r * 0.32f, r * 0.2f, 35f), Solid(new Color(1f, 1f, 1f, 0.85f)));
        }

        private static Sdf RegularPoly(Vector2 c, float r, int n, float rotDeg)
        {
            var v = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                float a = (rotDeg + 90f + i * 360f / n) * Mathf.Deg2Rad;
                v[i] = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
            }

            return Poly(v);
        }

        private static void Rivet(CosmeticCanvas cv, Vector2 c, float r, Color col)
        {
            cv.Shape(Circle(c, r), Cel(Circle(c, r), col, Shade(col, 0.6f), new Vector2(-r * 0.4f, r * 0.4f), c + new Vector2(-r * 0.3f, r * 0.3f), r * 0.6f, 0.7f), 0.003f, Ink);
        }

        private static IEnumerable<Vector2> Corners(float k = 1f)
        {
            float d = (OuterHalf - Ring * 0.5f) * k;
            yield return new Vector2(0.5f - d, 0.5f + d);
            yield return new Vector2(0.5f + d, 0.5f + d);
            yield return new Vector2(0.5f + d, 0.5f - d);
            yield return new Vector2(0.5f - d, 0.5f - d);
        }

        private static IEnumerable<Vector2> Mids()
        {
            float d = OuterHalf - Ring * 0.5f;
            yield return new Vector2(0.5f, 0.5f + d);
            yield return new Vector2(0.5f + d, 0.5f);
            yield return new Vector2(0.5f, 0.5f - d);
            yield return new Vector2(0.5f - d, 0.5f);
        }

        private static void Leaf(CosmeticCanvas cv, Vector2 c, float len, float angle, Color col)
        {
            Sdf s = Ellipse(c, len, len * 0.42f, angle);
            cv.Shape(s, Cel(s, col, Shade(col, 0.72f), new Vector2(0.004f, -0.004f)), 0.0035f, Ink);
            float a = angle * Mathf.Deg2Rad;
            var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            cv.Shape(Capsule(c - dir * len * 0.8f, c + dir * len * 0.8f, 0.0016f), Solid(Shade(col, 0.55f)));
        }

        private static void Wing(CosmeticCanvas cv, Vector2 root, float dirSign, float scale, Color light, Color dark, float tilt)
        {
            // stacked feathers fanning out and up from the root
            for (int i = 4; i >= 0; i--)
            {
                float a = (tilt + i * 13f) * Mathf.Deg2Rad;
                var d = new Vector2(Mathf.Cos(a) * dirSign, Mathf.Sin(a));
                float len = scale * (0.55f + i * 0.11f);
                Vector2 c = root + d * len * 0.55f;
                Sdf f = Subtract(Ellipse(c, len * 0.55f, scale * 0.075f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg), Offset(Opening, 0.006f)); // never over the portrait
                Color col = Color.Lerp(dark, light, i / 4f);
                cv.Shape(f, Cel(f, col, Shade(col, 0.8f), new Vector2(0f, 0.006f)), 0.0035f, Ink);
            }
        }

        private static void Crown(CosmeticCanvas cv, Vector2 baseCenter, float w, float h, Color gold, Color gem)
        {
            var v = new[]
            {
                baseCenter + new Vector2(-w, 0f), baseCenter + new Vector2(-w * 1.05f, h * 0.75f), baseCenter + new Vector2(-w * 0.55f, h * 0.45f),
                baseCenter + new Vector2(-w * 0.28f, h * 1.05f), baseCenter + new Vector2(0f, h * 0.55f), baseCenter + new Vector2(w * 0.28f, h * 1.05f),
                baseCenter + new Vector2(w * 0.55f, h * 0.45f), baseCenter + new Vector2(w * 1.05f, h * 0.75f), baseCenter + new Vector2(w, 0f),
            };
            Sdf crown = Poly(v);
            cv.Shape(crown, Cel(crown, gold, Shade(gold, 0.72f), new Vector2(0.006f, 0f), baseCenter + new Vector2(-w * 0.3f, h * 0.5f), w * 0.5f, 0.4f), 0.0045f, Ink);
            Sdf band = RoundBox(baseCenter + new Vector2(0f, h * 0.12f), new Vector2(w * 1.02f, h * 0.14f), 0.004f);
            cv.Shape(band, Solid(Shade(gold, 0.85f)), 0.004f, Ink);
            Gem(cv, baseCenter + new Vector2(0f, h * 0.13f), h * 0.12f, gem);
            Gem(cv, baseCenter + new Vector2(-w * 0.28f, h * 1.05f), h * 0.09f, gem);
            Gem(cv, baseCenter + new Vector2(w * 0.28f, h * 1.05f), h * 0.09f, gem);
        }

        private static float Stripe(Vector2 p, float freq) => Mathf.Repeat((p.x + p.y) * freq, 1f);

        // ------------------------------------------------------------------ the 20 frames

        private static IEnumerable<Spec> Specs()
        {
            Color silver = Hex("#cfd6e2"), gold = Hex("#f2c14e"), bronze = Hex("#c07a3a");

            yield return new Spec
            {
                Id = "f_basic", File = "frame_001_silver_standard",
                Base = (p, t, a) => Color.Lerp(silver, Hex("#9aa4b5"), Mathf.Clamp01(0.5f - p.y + 0.3f)),
                Metal = 0.75f, Shine = 30f,
            };
            yield return new Spec
            {
                Id = "f_holo", File = "frame_002_holographic_glow",
                Base = (p, t, a) => HueShift(0.48f + a * 0.9f + t * 0.15f, 0.35f, 1f),
                Metal = 0.85f, Shine = 40f, Glow = new Color(0.7f, 0.85f, 1f, 0.35f), GlowR = 0.02f,
                Front = cv => cv.Shape(Subtract(Offset(Opening, 0.012f), Offset(Opening, 0.009f)), Solid(new Color(1f, 1f, 1f, 0.7f))),
            };
            yield return new Spec
            {
                Id = "f_bronze", File = "frame_003_bronze_recruit",
                Base = (p, t, a) => Shade(bronze, 0.85f + 0.25f * Noise(new Vector2(a * 260f, t * 3f))),
                Metal = 0.55f, Shine = 22f,
                Front = cv =>
                {
                    foreach (Vector2 c in Corners())
                    {
                        Sdf plate = RoundBox(c, new Vector2(0.05f, 0.05f), 0.012f, 45f);
                        cv.Shape(plate, Cel(plate, Shade(bronze, 1.05f), Shade(bronze, 0.7f), new Vector2(0.006f, -0.006f)), 0.0045f, Ink);
                        Rivet(cv, c, 0.012f, Hex("#e8b27a"));
                    }

                    foreach (Vector2 m in Mids()) Rivet(cv, m, 0.011f, Hex("#e8b27a"));
                },
            };
            yield return new Spec
            {
                Id = "f_jungle", File = "frame_004_jungle_survivor",
                Base = (p, t, a) => Shade(Hex("#8a5a2e"), 0.8f + 0.35f * Fbm(new Vector2(a * 90f, t * 2f), 3)),
                Metal = 0.12f, Shine = 10f,
                Front = cv =>
                {
                    foreach (Vector2 c in Corners())
                    {
                        Sdf stone = RegularPoly(c, 0.052f, 6, 12f);
                        cv.Shape(stone, Cel(stone, Hex("#9ba3a8"), Hex("#6c7378"), new Vector2(0.006f, -0.006f)), 0.0045f, Ink);
                    }

                    cv.Shape(Arc(new Vector2(0.5f, 0.66f), 0.33f, 55f, 125f, 0.006f), Solid(Hex("#3f8f3a")), 0.003f, Ink);
                    cv.Shape(Arc(new Vector2(0.5f, 0.34f), 0.33f, 235f, 305f, 0.006f), Solid(Hex("#3f8f3a")), 0.003f, Ink);
                    Color leaf = Hex("#5cc04a");
                    Leaf(cv, new Vector2(0.13f, 0.93f), 0.045f, -30f, leaf); Leaf(cv, new Vector2(0.2f, 0.95f), 0.04f, 10f, Hex("#46a83a"));
                    Leaf(cv, new Vector2(0.06f, 0.84f), 0.04f, -75f, Hex("#46a83a"));
                    Leaf(cv, new Vector2(0.87f, 0.07f), 0.045f, 150f, leaf); Leaf(cv, new Vector2(0.94f, 0.16f), 0.04f, 105f, Hex("#46a83a"));
                    Leaf(cv, new Vector2(0.8f, 0.05f), 0.035f, 190f, leaf);
                    Leaf(cv, new Vector2(0.38f, 0.955f), 0.03f, 20f, leaf); Leaf(cv, new Vector2(0.62f, 0.045f), 0.03f, 200f, leaf);
                },
            };
            yield return new Spec
            {
                Id = "f_hazard", File = "frame_005_zombie_hazard",
                Base = (p, t, a) => t > 0.22f && t < 0.78f ? (Stripe(p, 18f) < 0.5f ? Hex("#f5c518") : Hex("#24242a")) : Hex("#7d8796"),
                Metal = 0.5f, Shine = 24f,
                Front = cv =>
                {
                    foreach (Vector2 m in Mids())
                    {
                        bool horizontal = Mathf.Abs(m.y - 0.5f) > 0.1f;
                        Vector2 a = m + (horizontal ? new Vector2(-0.05f, 0f) : new Vector2(0f, -0.05f)), b = m + (horizontal ? new Vector2(0.05f, 0f) : new Vector2(0f, 0.05f));
                        Sdf vial = Capsule(a, b, 0.019f);
                        cv.Glow(vial, new Color(0.5f, 1f, 0.3f, 0.5f), 0.02f);
                        cv.Shape(vial, p => Color.Lerp(Hex("#b6ff5c"), Hex("#3fbf2a"), Mathf.Clamp01((p - m).magnitude / 0.05f)), 0.004f, Ink);
                    }

                    foreach (Vector2 c in Corners()) Rivet(cv, c, 0.013f, Hex("#aab4c2"));
                },
            };
            yield return new Spec
            {
                Id = "f_silver", File = "frame_006_cyber_circuit",
                Base = (p, t, a) =>
                {
                    Color b = Hex("#3d4a5e");
                    float line = Mathf.Abs(t - 0.5f) < 0.07f || (Mathf.Repeat(a * 40f, 1f) < 0.06f && t > 0.3f && t < 0.7f) ? 1f : 0f;
                    return Color.Lerp(b, Hex("#5ff2ff"), line);
                },
                Metal = 0.6f, Shine = 30f, Glow = new Color(0.3f, 0.95f, 1f, 0.35f), GlowR = 0.02f,
                Front = cv =>
                {
                    foreach (Vector2 c in Corners())
                    {
                        Sdf con = RoundBox(c, new Vector2(0.038f, 0.038f), 0.008f);
                        cv.Shape(con, Cel(con, Hex("#5a6a82"), Hex("#2c3646"), new Vector2(0.006f, -0.006f)), 0.0045f, Ink);
                        Gem(cv, c, 0.016f, Hex("#5ff2ff"), 4, 45f);
                    }
                },
            };
            yield return new Spec
            {
                Id = "f_frost", File = "frame_007_frozen_crystal",
                Base = (p, t, a) =>
                {
                    float cell = Hash(Mathf.Floor(a * 36f), Mathf.Floor(t * 2.5f));
                    return Color.Lerp(Hex("#bfe9ff"), Hex("#6fb8ff"), 0.25f + cell * 0.55f);
                },
                Metal = 0.9f, Shine = 50f, Glow = new Color(0.7f, 0.9f, 1f, 0.35f), GlowR = 0.022f,
                Front = cv =>
                {
                    int k = 0;
                    foreach (Vector2 c in Corners())
                    {
                        Vector2 o = (c - C).normalized;
                        for (int i = -1; i <= 1; i++)
                        {
                            Vector2 dir = (Vector2)(Quaternion.Euler(0f, 0f, i * 28f) * o);
                            float len = i == 0 ? 0.085f : 0.06f;
                            Vector2 tip = c + dir * len, side = new Vector2(-dir.y, dir.x) * 0.017f;
                            Sdf shard = Poly(c - side, tip, c + side);
                            cv.Shape(shard, p => Color.Lerp(Hex("#e8f8ff"), Hex("#7cc4ff"), Mathf.Clamp01(Vector2.Dot(p - c, side.normalized) * 30f + 0.5f)), 0.0035f, Ink);
                        }

                        k++;
                    }
                },
            };
            yield return new Spec
            {
                Id = "f_toxic", File = "frame_008_toxic_reactor",
                Base = (p, t, a) => Shade(Hex("#6f7b74"), 0.85f + 0.2f * Noise(new Vector2(a * 120f, t * 4f))),
                Metal = 0.55f, Shine = 24f,
                Front = cv =>
                {
                    foreach (float y in new[] { 0.5f + OuterHalf - Ring * 0.5f, 0.5f - OuterHalf + Ring * 0.5f })
                    {
                        Sdf tube = Capsule(new Vector2(0.27f, y), new Vector2(0.73f, y), 0.017f);
                        cv.Glow(tube, new Color(0.55f, 1f, 0.2f, 0.4f), 0.025f);
                        cv.Shape(tube, p => Color.Lerp(Hex("#d8ff7a"), Hex("#3fae1f"), Mathf.Abs(p.y - y) / 0.017f), 0.004f, Ink);
                        for (int i = 0; i < 4; i++) cv.Shape(Circle(new Vector2(0.33f + i * 0.11f, y + 0.004f), 0.004f), Solid(new Color(1f, 1f, 1f, 0.8f)));
                    }

                    foreach (Vector2 c in Corners())
                    {
                        Sdf cap = Circle(c, 0.042f);
                        cv.Glow(cap, new Color(0.55f, 1f, 0.2f, 0.5f), 0.03f);
                        cv.Shape(cap, Solid(Hex("#5c6660")), 0.0045f, Ink);
                        cv.Shape(Circle(c, 0.026f), p => Color.Lerp(Hex("#efffb0"), Hex("#4ccf22"), (p - c).magnitude / 0.026f), 0.003f, Ink);
                    }
                },
            };
            yield return new Spec
            {
                Id = "f_desert", File = "frame_009_desert_relic",
                Base = (p, t, a) =>
                {
                    Color b = Shade(Hex("#dcb47a"), 0.88f + 0.2f * Fbm(new Vector2(a * 150f, t * 6f), 3));
                    bool glyph = t > 0.32f && t < 0.68f && Mathf.Repeat(a * 32f, 1f) < 0.22f;
                    return glyph ? Shade(b, 0.62f) : b;
                },
                Metal = 0.15f, Shine = 12f,
                Front = cv =>
                {
                    foreach (Vector2 c in Corners())
                    {
                        Sdf cap = RegularPoly(c, 0.05f, 4, 0f);
                        cv.Shape(cap, Cel(cap, Hex("#b8843c"), Hex("#7d5523"), new Vector2(0.006f, -0.006f)), 0.0045f, Ink);
                    }

                    foreach (Vector2 m in Mids()) Gem(cv, m, 0.02f, Hex("#2ed3c6"), 4, 45f);
                },
            };
            yield return new Spec
            {
                Id = "f_alliance", File = "frame_010_ocean_ruins",
                Base = (p, t, a) => Shade(Color.Lerp(Hex("#5f9c97"), Hex("#3f6f78"), Fbm(new Vector2(a * 70f, t * 5f), 3)), 1.0f),
                Metal = 0.2f, Shine = 14f,
                Front = cv =>
                {
                    Color coral = Hex("#ff7a8a");
                    foreach (float sx in new[] { -1f, 1f })
                    {
                        Vector2 root = new Vector2(0.5f + sx * 0.4f, 0.06f);
                        cv.Shape(Capsule(root, root + new Vector2(sx * 0.02f, 0.11f), 0.011f), Solid(coral), 0.0035f, Ink);
                        cv.Shape(Capsule(root + new Vector2(sx * 0.01f, 0.05f), root + new Vector2(-sx * 0.04f, 0.1f), 0.009f), Solid(coral), 0.0035f, Ink);
                        cv.Shape(Capsule(root + new Vector2(sx * 0.015f, 0.07f), root + new Vector2(sx * 0.055f, 0.12f), 0.008f), Solid(Shade(coral, 0.9f)), 0.0035f, Ink);
                    }

                    for (int i = 0; i < 5; i++)
                    {
                        Vector2 pc = new Vector2(0.38f + i * 0.06f, 0.5f - OuterHalf + Ring * 0.5f);
                        cv.Shape(Circle(pc, 0.012f), Radial(pc + new Vector2(-0.004f, 0.004f), 0.015f, Color.white, Hex("#c9d6e6")), 0.003f, Ink);
                    }

                    Gem(cv, new Vector2(0.5f, 0.5f + OuterHalf - Ring * 0.5f), 0.028f, Hex("#3fe0d0"), 6, 0f);
                },
            };
            yield return new Spec
            {
                Id = "f_inferno", File = "frame_011_inferno_core",
                Base = (p, t, a) =>
                {
                    float n = Fbm(new Vector2(a * 40f, t * 3f) + new Vector2(3.1f, 1.7f), 4);
                    float crack = Mathf.Clamp01(1f - Mathf.Abs(n - 0.5f) * 14f);
                    return Color.Lerp(Hex("#2e2422"), Shade(Hex("#ff8a1f"), 1.4f), crack);
                },
                Metal = 0.3f, Shine = 16f, Glow = new Color(1f, 0.45f, 0.1f, 0.45f), GlowR = 0.035f,
                Front = cv =>
                {
                    foreach (Vector2 c in Corners())
                    {
                        Sdf plate = RegularPoly(c, 0.05f, 4, 45f);
                        cv.Shape(plate, Cel(plate, Hex("#5d4a44"), Hex("#2f2523"), new Vector2(0.006f, -0.006f)), 0.0045f, Ink);
                        Gem(cv, c, 0.017f, Hex("#ff7a1a"));
                    }
                },
            };
            yield return new Spec
            {
                Id = "f_shadow", File = "frame_012_shadow_rift",
                Base = (p, t, a) =>
                {
                    float n = Fbm(new Vector2(a * 55f, t * 3f), 4);
                    float crack = Mathf.Clamp01(1f - Mathf.Abs(n - 0.48f) * 16f);
                    return Color.Lerp(Hex("#1b1424"), Shade(Hex("#c04dff"), 1.3f), crack);
                },
                Metal = 0.9f, Shine = 45f, Glow = new Color(0.65f, 0.25f, 1f, 0.45f), GlowR = 0.035f,
                Front = cv =>
                {
                    foreach (Vector2 c in Corners())
                    {
                        Vector2 o = (c - C).normalized;
                        Vector2 side = new Vector2(-o.y, o.x);
                        Sdf shard = Poly(c - side * 0.03f - o * 0.02f, c + o * 0.09f + side * 0.01f, c + side * 0.03f - o * 0.02f);
                        cv.Shape(shard, Cel(shard, Hex("#3a1f55"), Hex("#1a0f28"), side * 0.01f), 0.0045f, Hex("#c07bff"));
                    }
                },
            };
            yield return new Spec
            {
                Id = "f_giver", File = "frame_013_thunder_reactor",
                Base = (p, t, a) => Color.Lerp(Hex("#dfe6f0"), Hex("#8d9bb0"), Mathf.Clamp01(0.4f - p.y + 0.3f)),
                Metal = 0.85f, Shine = 40f, Glow = new Color(0.35f, 0.7f, 1f, 0.4f), GlowR = 0.03f,
                Front = cv =>
                {
                    Color blue = Hex("#4fb6ff");
                    foreach (float y in new[] { 0.5f + OuterHalf + 0.012f, 0.5f - OuterHalf - 0.012f })
                    {
                        var bolt = new List<Vector2>();
                        for (int i = 0; i <= 10; i++) bolt.Add(new Vector2(0.28f + i * 0.044f, y + (i % 2 == 0 ? 0.008f : -0.008f)));
                        for (int i = 0; i < bolt.Count - 1; i++)
                        {
                            Sdf seg = Capsule(bolt[i], bolt[i + 1], 0.0035f);
                            cv.Glow(seg, new Color(0.4f, 0.8f, 1f, 0.5f), 0.012f);
                            cv.Shape(seg, Solid(Color.Lerp(blue, Color.white, 0.6f)));
                        }
                    }

                    foreach (Vector2 m in Mids()) Gem(cv, m, 0.024f, blue);
                    foreach (Vector2 c in Corners()) Rivet(cv, c, 0.014f, Hex("#c8d2e0"));
                },
            };
            yield return new Spec
            {
                Id = "f_phantom", File = "frame_014_phantom_skull",
                Base = (p, t, a) => Shade(Hex("#4a2a6e"), 0.85f + 0.2f * Noise(new Vector2(a * 100f, t * 3f))),
                Metal = 0.5f, Shine = 26f, Glow = new Color(0.6f, 0.3f, 1f, 0.3f), GlowR = 0.025f,
                Behind = cv =>
                {
                    foreach (float sx in new[] { -1f, 1f })
                    {
                        Vector2 root = new Vector2(0.5f + sx * 0.36f, 0.12f);
                        var v = new[] { root, root + new Vector2(sx * 0.12f, 0.02f), root + new Vector2(sx * 0.1f, -0.03f), root + new Vector2(sx * 0.07f, -0.01f),
                            root + new Vector2(sx * 0.05f, -0.06f), root + new Vector2(sx * 0.02f, -0.03f) };
                        Sdf wing = Poly(v);
                        cv.Shape(wing, Solid(Hex("#2b1840")), 0.0045f, Ink);
                    }
                },
                Front = cv =>
                {
                    Vector2 s = new Vector2(0.5f, 0.06f);
                    Sdf skull = Union(Circle(s + new Vector2(0f, 0.012f), 0.042f), RoundBox(s + new Vector2(0f, -0.026f), new Vector2(0.025f, 0.018f), 0.008f));
                    cv.Shape(skull, Cel(skull, Hex("#efe9f5"), Hex("#b9add0"), new Vector2(0.006f, 0f)), 0.0045f, Ink);
                    cv.Shape(Circle(s + new Vector2(-0.016f, 0.012f), 0.011f), Solid(Ink));
                    cv.Shape(Circle(s + new Vector2(0.016f, 0.012f), 0.011f), Solid(Ink));
                    cv.Shape(Poly(s + new Vector2(-0.005f, -0.006f), s + new Vector2(0.005f, -0.006f), s + new Vector2(0f, 0.003f)), Solid(Ink));
                    Gem(cv, new Vector2(0.5f, 0.5f + OuterHalf - Ring * 0.4f), 0.03f, Hex("#b45cff"), 6, 0f);
                    foreach (Vector2 c in Corners()) Rivet(cv, c, 0.012f, Hex("#9b7ac2"));
                },
            };
            yield return new Spec
            {
                Id = "f_gold", File = "frame_015_pharaohs_treasure",
                Base = (p, t, a) => t > 0.36f && t < 0.64f && Mathf.Repeat(a * 24f, 1f) < 0.5f ? Hex("#2a4fbf") : Color.Lerp(gold, Hex("#c8902a"), Mathf.Clamp01(0.5f - p.y + 0.3f)),
                Metal = 0.8f, Shine = 34f,
                Front = cv =>
                {
                    foreach (Vector2 c in Corners())
                    {
                        Sdf cap = RegularPoly(c, 0.05f, 4, 0f);
                        cv.Shape(cap, Cel(cap, gold, Hex("#a8741f"), new Vector2(0.006f, -0.006f)), 0.0045f, Ink);
                        Gem(cv, c, 0.02f, Hex("#2f64ff"), 0, 0f);
                    }

                    Vector2 top = new Vector2(0.5f, 0.5f + OuterHalf - Ring * 0.3f);
                    foreach (float sx in new[] { -1f, 1f })
                    {
                        Sdf w = Ellipse(top + new Vector2(sx * 0.06f, 0.008f), 0.06f, 0.016f, sx * 12f);
                        cv.Shape(w, Cel(w, gold, Hex("#a8741f"), new Vector2(0f, 0.005f)), 0.004f, Ink);
                    }

                    Gem(cv, top, 0.028f, Hex("#2f64ff"), 0, 0f);
                },
            };
            yield return new Spec
            {
                Id = "f_champion", File = "frame_016_royal_commander",
                Base = (p, t, a) => Color.Lerp(Hex("#ffd86b"), Hex("#c98a1e"), Mathf.Clamp01(0.5f - p.y + 0.3f)),
                Metal = 0.9f, Shine = 42f, Glow = new Color(1f, 0.8f, 0.3f, 0.35f), GlowR = 0.03f,
                Front = cv =>
                {
                    foreach (Vector2 c in Corners())
                    {
                        Vector2 o = (c - C).normalized;
                        cv.Shape(Arc(c + o * 0.012f, 0.03f, 0f, 300f, 0.005f), Solid(gold), 0.003f, Ink);
                        Gem(cv, c, 0.02f, Hex("#ff2d55"));
                    }

                    Crown(cv, new Vector2(0.5f, 0.5f + OuterHalf - 0.03f), 0.085f, 0.064f, Hex("#ffd24a"), Hex("#ff2d55"));
                },
            };
            yield return new Spec
            {
                Id = "f_celestial", File = "frame_017_celestial_wings",
                Base = (p, t, a) => Color.Lerp(Hex("#fff6e0"), Hex("#e0b85a"), Mathf.Clamp01(Mathf.Abs(t - 0.5f) * 2.2f)),
                Metal = 0.9f, Shine = 46f, Glow = new Color(1f, 0.95f, 0.8f, 0.45f), GlowR = 0.035f,
                Front = cv =>
                {
                    Wing(cv, new Vector2(0.13f, 0.8f), -1f, 0.13f, Hex("#ffffff"), Hex("#e6c977"), 30f);
                    Wing(cv, new Vector2(0.87f, 0.8f), 1f, 0.13f, Hex("#ffffff"), Hex("#e6c977"), 30f);
                    Gem(cv, new Vector2(0.5f, 0.5f + OuterHalf - Ring * 0.35f), 0.034f, Hex("#5ab8ff"), 4, 0f);
                    Gem(cv, new Vector2(0.5f, 0.5f - OuterHalf + Ring * 0.4f), 0.022f, Hex("#5ab8ff"), 4, 0f);
                    foreach (Vector2 c in Corners()) Gem(cv, c, 0.014f, Hex("#9fd8ff"), 4, 45f);
                },
            };
            yield return new Spec
            {
                Id = "f_dragon", File = "frame_018_inferno_dragon",
                Base = (p, t, a) =>
                {
                    float sc = Mathf.Repeat(a * 70f + (Mathf.Floor(t * 3f) % 2f) * 0.5f, 1f);
                    float edge = Mathf.Abs(sc - 0.5f) * 2f;
                    return Color.Lerp(Hex("#d8342a"), Hex("#f2b440"), edge * edge);
                },
                Metal = 0.7f, Shine = 30f, Glow = new Color(1f, 0.5f, 0.15f, 0.4f), GlowR = 0.035f,
                Behind = cv =>
                {
                    foreach (float sx in new[] { -1f, 1f })
                    {
                        for (int i = 0; i < 3; i++)
                        {
                            Vector2 b = new Vector2(0.5f + sx * (0.16f + i * 0.085f), 0.5f + OuterHalf - 0.005f);
                            Sdf spike = Poly(b + new Vector2(-0.025f, 0f), b + new Vector2(sx * 0.02f, 0.06f - i * 0.012f), b + new Vector2(0.025f, 0f));
                            cv.Shape(spike, Cel(spike, Hex("#f2b440"), Hex("#b8741c"), new Vector2(0.005f, 0f)), 0.004f, Ink);
                        }

                        Vector2 f = new Vector2(0.5f + sx * 0.42f, 0.05f);
                        Sdf flame = Union(Ellipse(f, 0.03f, 0.05f, sx * 20f), Ellipse(f + new Vector2(sx * 0.03f, 0.02f), 0.02f, 0.04f, sx * 35f));
                        cv.Glow(flame, new Color(1f, 0.6f, 0.1f, 0.6f), 0.02f);
                        cv.Shape(flame, p => Color.Lerp(Hex("#fff1a8"), Hex("#ff5a1a"), Mathf.Clamp01((p.y - f.y + 0.05f) / 0.1f)), 0.004f, Ink);
                    }
                },
                Front = cv =>
                {
                    Vector2 h = new Vector2(0.5f, 0.5f + OuterHalf - 0.012f);
                    Sdf head = Union(Ellipse(h, 0.07f, 0.045f), Poly(h + new Vector2(-0.03f, -0.02f), h + new Vector2(0f, -0.075f), h + new Vector2(0.03f, -0.02f)));
                    cv.Shape(head, Cel(head, Hex("#c92a22"), Hex("#7d1712"), new Vector2(0.008f, 0f), h + new Vector2(-0.02f, 0.015f), 0.03f), 0.0045f, Ink);
                    foreach (float sx in new[] { -1f, 1f })
                    {
                        Sdf horn = Poly(h + new Vector2(sx * 0.04f, 0.025f), h + new Vector2(sx * 0.1f, 0.062f), h + new Vector2(sx * 0.06f, 0.012f));
                        cv.Shape(horn, Cel(horn, Hex("#f2d08a"), Hex("#b8904a"), new Vector2(0.004f, 0f)), 0.004f, Ink);
                        Gem(cv, h + new Vector2(sx * 0.03f, 0.008f), 0.011f, Hex("#ffd23a"));
                    }

                    foreach (Vector2 c in Corners(0.98f)) Gem(cv, c, 0.016f, Hex("#ff3a2a"));
                },
            };
            yield return new Spec
            {
                Id = "f_nebula", File = "frame_019_nebula_portal",
                Base = (p, t, a) =>
                {
                    float n = Fbm(p * 9f + new Vector2(2.3f, 7.1f), 5);
                    Color c = Color.Lerp(Hex("#2a1a6e"), Hex("#c04dff"), n);
                    c = Color.Lerp(c, Hex("#39c6ff"), Mathf.Clamp01(Fbm(p * 13f, 3) - 0.45f) * 2f);
                    if (Hash(Mathf.Floor(p.x * 420f), Mathf.Floor(p.y * 420f)) > 0.985f) c = Color.white;
                    return Shade(c, 1.15f);
                },
                Metal = 0.6f, Shine = 36f, Glow = new Color(0.6f, 0.4f, 1f, 0.55f), GlowR = 0.045f,
                Front = cv =>
                {
                    cv.Shape(Subtract(Offset(Opening, 0.01f), Offset(Opening, 0.006f)), p => HueShift(0.55f + p.x * 0.6f + p.y * 0.3f, 0.5f, 1f));
                    for (int i = 0; i < 14; i++)
                    {
                        float ang = i * 0.449f * 2f * Mathf.PI, r = 0.47f + 0.02f * Hash(i, 3f);
                        Vector2 sp = C + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * r;
                        float sz = 0.004f + 0.006f * Hash(i, 7f);
                        Sdf star = Union(Ellipse(sp, sz * 2.4f, sz * 0.45f), Ellipse(sp, sz * 0.45f, sz * 2.4f));
                        cv.Glow(star, new Color(0.8f, 0.85f, 1f, 0.7f), sz * 2f);
                        cv.Shape(star, Solid(Color.white));
                    }

                    foreach (Vector2 c in Corners()) Gem(cv, c, 0.017f, Hex("#c07bff"), 6, 0f);
                },
            };
            yield return new Spec
            {
                Id = "f_genesis", File = "frame_020_genesis_crown",
                Base = (p, t, a) =>
                {
                    Color w = Hex("#fffaf0"), g = Hex("#e9c46a");
                    Color b = t < 0.33f || t > 0.67f ? g : w;
                    float iri = Mathf.Clamp01(Mathf.Sin(a * 50f) * 0.5f + 0.5f) * 0.18f;
                    return Color.Lerp(b, HueShift(0.5f + a, 0.4f, 1f), iri);
                },
                Metal = 0.95f, Shine = 50f, Glow = new Color(0.55f, 0.95f, 1f, 0.55f), GlowR = 0.045f,
                Front = cv =>
                {
                    Wing(cv, new Vector2(0.14f, 0.82f), -1f, 0.12f, Hex("#ffffff"), Hex("#e9c46a"), 35f);
                    Wing(cv, new Vector2(0.86f, 0.82f), 1f, 0.12f, Hex("#ffffff"), Hex("#e9c46a"), 35f);
                    foreach (Vector2 c in Corners())
                    {
                        Sdf plate = RegularPoly(c, 0.048f, 4, 45f);
                        cv.Shape(plate, Cel(plate, Hex("#fff3d0"), Hex("#d6ae52"), new Vector2(0.006f, -0.006f)), 0.0045f, Ink);
                        Gem(cv, c, 0.019f, HueShift(0.52f, 0.6f, 1f), 6, 0f);
                    }

                    Crown(cv, new Vector2(0.5f, 0.5f + OuterHalf - 0.03f), 0.095f, 0.068f, Hex("#fff0c0"), Hex("#4fe3ff"));
                    Gem(cv, new Vector2(0.5f, 0.5f - OuterHalf + Ring * 0.45f), 0.026f, Hex("#c07bff"), 4, 0f);
                },
            };
        }
    }
}
