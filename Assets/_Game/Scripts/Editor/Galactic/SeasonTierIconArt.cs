using System;
using UnityEditor;
using UnityEngine;
using static AlienDefense.EditorTools.Galactic.GalacticUiArt;

namespace AlienDefense.EditorTools.Galactic
{
    /// <summary>GALACTIC UI 8.0 season tier badges (Tier_1..Tier_7, 256 px, transparent) plus the two accent sprites the
    /// SEASON RANKS gallery animates (Tier_Sweep light sweep, Tier_Arc energy ring). One visual family: same canvas,
    /// same outline weight, metallic vertical gradient + top gloss, dark inner plate with a light insignia; each tier
    /// adds one distinct silhouette so they read apart even when animation is off:
    /// Bronze star shield, Silver winged shield, Gold rayed shield, Platinum layered hexagon, Diamond faceted crystal,
    /// Galactic Elite purple winged crest with a ringed planet, Cosmic Legend crowned medallion with the alien emblem.
    /// Procedural signed-distance painting in this project (no external / AI art). Re-runnable.</summary>
    public static class SeasonTierIconArt
    {
        private const int S = 256;
        private static readonly Color Ink = Hex(0x071226);
        private static readonly Color Plate = Hex(0x0B1D38);

        [MenuItem("AlienDefense/Galactic/2c. Paint Season Tier Icons (UI 8.0)")]
        public static void PaintMenu() => Debug.Log(PaintAll());

        public static string PaintAll()
        {
            GalacticDataSetup.EnsureFolder(Folder);
            GalacticUiArt.Save("Tier_1", Bronze(), S, S, Vector4.zero);
            GalacticUiArt.Save("Tier_2", Silver(), S, S, Vector4.zero);
            GalacticUiArt.Save("Tier_3", Gold(), S, S, Vector4.zero);
            GalacticUiArt.Save("Tier_4", Platinum(), S, S, Vector4.zero);
            GalacticUiArt.Save("Tier_5", Diamond(), S, S, Vector4.zero);
            GalacticUiArt.Save("Tier_6", Elite(), S, S, Vector4.zero);
            GalacticUiArt.Save("Tier_7", Legend(), S, S, Vector4.zero);
            GalacticUiArt.Save("Tier_Sweep", Sweep(64, 256), 64, 256, Vector4.zero);
            GalacticUiArt.Save("Tier_Arc", Arc(256), 256, 256, Vector4.zero);
            // rankings thumbnails: one rounded frame / stencil mask / rim for every map and avatar thumbnail
            var b = new Vector4(20, 20, 20, 20);
            GalacticUiArt.Save("Gal3_ThumbFrame", RoundRect(64, 16f, Hex(0x13305A), Hex(0x0A1A33), 0f), 64, 64, b);
            GalacticUiArt.Save("Gal3_ThumbMask", RoundRect(64, 13f, Color.white, Color.white, 0f), 64, 64, b);
            GalacticUiArt.Save("Gal3_ThumbRim", RoundRect(64, 16f, Color.white, Color.white, 3f), 64, 64, b);
            AssetDatabase.Refresh();
            return "[SeasonTierIconArt] painted Tier_1..7 + Tier_Sweep + Tier_Arc + Gal3 thumbnail frame/mask/rim into " + Folder;
        }

        // ------------------------------------------------------------------ shared pieces

        private const float C = S * 0.5f;

        /// <summary>Counter-clockwise copy of a convex polygon (Convex() needs CCW in y-up pixel space).</summary>
        private static Vector2[] Ccw(params Vector2[] p)
        {
            float area = 0f;
            for (int i = 0; i < p.Length; i++)
            {
                Vector2 a = p[i], b = p[(i + 1) % p.Length];
                area += a.x * b.y - b.x * a.y;
            }

            return area < 0f ? Reverse(p) : p;
        }

        private static float Poly(float x, float y, Vector2[] ccw) => Convex(x, y, ccw);

        private static float Ellipse(float x, float y, float cx, float cy, float rx, float ry)
        {
            float dx = (x - cx) / rx, dy = (y - cy) / ry;
            return (Mathf.Sqrt(dx * dx + dy * dy) - 1f) * Mathf.Min(rx, ry);
        }

        /// <summary>Soft radial halo (tier light) behind the badge.</summary>
        private static void Halo(Color[] px, Color tint, float radius, float alpha)
        {
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float d = Mathf.Sqrt((x + 0.5f - C) * (x + 0.5f - C) + (y + 0.5f - C) * (y + 0.5f - C));
                    float a = alpha * Mathf.Pow(Mathf.Clamp01(1f - d / radius), 2.2f);
                    if (a <= 0.002f) continue;
                    Color c = px[y * S + x];
                    Over(ref c, tint, a);
                    px[y * S + x] = c;
                }
            }
        }

        /// <summary>Metal body: dark ink outline, light-to-dark gradient, gloss, then a thin bright bevel inside the edge.</summary>
        private static void Metal(Color[] px, Func<float, float, float> sd, Color light, Color dark, float y0, float y1)
        {
            Shape(px, S, S, sd, light, dark, y0, y1, 6f, 0.38f, Ink);
            Fill(px, S, S, (x, y) => Mathf.Abs(sd(x, y) + 7f) - 1.2f, new Color(1f, 1f, 1f, 0.45f));
        }

        private static void InnerPlate(Color[] px, Func<float, float, float> sd, Color rim)
        {
            Shape(px, S, S, sd, Color.Lerp(Plate, rim, 0.18f), Plate, 40f, 210f, 3f, 0f, Color.Lerp(rim, Ink, 0.35f));
        }

        private static void StarGlyph(Color[] px, float cx, float cy, float rOuter, Color color)
        {
            Shape(px, S, S, (x, y) => Star(x, y, cx, cy, rOuter, rOuter * 0.4f), Color.white, color, cy - rOuter, cy + rOuter, 2f, 0.3f, Color.Lerp(color, Ink, 0.5f));
        }

        private static void Chevron(Color[] px, float cy, float halfWidth, float drop, float thick, Color color)
        {
            Fill(px, S, S, (x, y) => Mathf.Min(Segment(x, y, C - halfWidth, cy + drop, C, cy, thick), Segment(x, y, C, cy, C + halfWidth, cy + drop, thick)), color);
        }

        private static void Sparkle(Color[] px, float cx, float cy, float r, Color color)
        {
            Fill(px, S, S, (x, y) => Mathf.Min(
                Poly(x, y, Ccw(new Vector2(cx, cy + r), new Vector2(cx - r * 0.22f, cy), new Vector2(cx, cy - r), new Vector2(cx + r * 0.22f, cy))),
                Poly(x, y, Ccw(new Vector2(cx + r, cy), new Vector2(cx, cy + r * 0.22f), new Vector2(cx - r, cy), new Vector2(cx, cy - r * 0.22f)))), color);
        }

        private static Vector2[] ShieldPts(float halfW, float top, float shoulder, float tip) => Ccw(
            new Vector2(C - halfW, top), new Vector2(C + halfW, top), new Vector2(C + halfW, shoulder), new Vector2(C, tip), new Vector2(C - halfW, shoulder));

        /// <summary>Shield with a rounded top: union of the polygon and a rounded box on its upper part.</summary>
        private static float Shield(float x, float y, float halfW, float top, float shoulder, float tip)
        {
            float poly = Poly(x, y, ShieldPts(halfW, top - 14f, shoulder, tip));
            float cap = Box(x, y, C, top - 28f, halfW, 28f, 22f);
            return Mathf.Min(poly, cap);
        }

        // ------------------------------------------------------------------ tiers

        private static Color[] Bronze()
        {
            var px = new Color[S * S];
            Color light = Hex(0xFFC79A), dark = Hex(0x7A3A14);
            Halo(px, Hex(0xFF9A4D), 118f, 0.35f);
            Metal(px, (x, y) => Shield(x, y, 78f, 216f, 120f, 30f), light, dark, 30f, 216f);
            InnerPlate(px, (x, y) => Shield(x, y, 56f, 196f, 120f, 58f), light);
            StarGlyph(px, C, 140f, 40f, Hex(0xFFB27A));
            return px;
        }

        private static Color[] Silver()
        {
            var px = new Color[S * S];
            Color light = Hex(0xF7FBFF), dark = Hex(0x5D6B86);
            Halo(px, Hex(0xBFD9FF), 120f, 0.35f);
            // swept wings behind the shield
            foreach (float side in new[] { -1f, 1f })
            {
                Vector2[] wing = Ccw(new Vector2(C + side * 60f, 196f), new Vector2(C + side * 118f, 214f), new Vector2(C + side * 100f, 150f), new Vector2(C + side * 60f, 120f));
                Metal(px, (x, y) => Poly(x, y, wing), light, dark, 110f, 214f);
            }

            Metal(px, (x, y) => Shield(x, y, 74f, 216f, 118f, 28f), light, dark, 28f, 216f);
            InnerPlate(px, (x, y) => Shield(x, y, 52f, 196f, 118f, 56f), light);
            Chevron(px, 104f, 34f, 20f, 6.5f, Hex(0xE6F0FF));
            Chevron(px, 128f, 34f, 20f, 6.5f, Hex(0xE6F0FF));
            StarGlyph(px, C, 170f, 20f, Hex(0xDDE8F7));
            return px;
        }

        private static Color[] Gold()
        {
            var px = new Color[S * S];
            Color light = Hex(0xFFEC9A), dark = Hex(0xB46A08);
            Halo(px, Hex(0xFFD45B), 124f, 0.42f);
            // soft gold rays
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI / 6f + Mathf.PI / 12f;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                var perp = new Vector2(-dir.y, dir.x);
                Vector2 centre = new Vector2(C, 128f);
                Vector2[] ray = Ccw(centre + dir * 70f + perp * 9f, centre + dir * (i % 2 == 0 ? 112f : 98f), centre + dir * 70f - perp * 9f);
                Fill(px, S, S, (x, y) => Poly(x, y, ray), new Color(1f, 0.86f, 0.42f, 0.55f));
            }

            Metal(px, (x, y) => Shield(x, y, 76f, 214f, 120f, 30f), light, dark, 30f, 214f);
            InnerPlate(px, (x, y) => Shield(x, y, 54f, 194f, 120f, 58f), light);
            Fill(px, S, S, (x, y) => Mathf.Abs(Circle(x, y, C, 136f, 40f)) - 3f, new Color(1f, 0.88f, 0.5f, 0.9f));
            StarGlyph(px, C, 136f, 32f, Hex(0xFFD45B));
            return px;
        }

        private static Vector2[] Hex6(float cx, float cy, float r)
        {
            var p = new Vector2[6];
            for (int i = 0; i < 6; i++)
            {
                float a = Mathf.PI / 2f + i * Mathf.PI / 3f;
                p[i] = new Vector2(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r);
            }

            return Ccw(p);
        }

        private static Color[] Platinum()
        {
            var px = new Color[S * S];
            Color light = Hex(0xEFFFFF), dark = Hex(0x4C7E98);
            Halo(px, Hex(0x7FE9FF), 124f, 0.4f);
            Metal(px, (x, y) => Poly(x, y, Hex6(C, 128f, 112f)), light, dark, 16f, 240f);
            Metal(px, (x, y) => Poly(x, y, Hex6(C, 128f, 90f)), Hex(0xD3F6FF), Hex(0x3B6A86), 38f, 218f);
            InnerPlate(px, (x, y) => Poly(x, y, Hex6(C, 128f, 70f)), Hex(0x8FEFFF));
            Chevron(px, 92f, 34f, 18f, 6f, Hex(0xBFF6FF));
            Chevron(px, 114f, 34f, 18f, 6f, Hex(0xBFF6FF));
            Chevron(px, 136f, 34f, 18f, 6f, Hex(0xBFF6FF));
            // small top gem
            Shape(px, S, S, (x, y) => Poly(x, y, Ccw(new Vector2(C, 186f), new Vector2(C + 15f, 168f), new Vector2(C, 150f), new Vector2(C - 15f, 168f))),
                Color.white, Hex(0x2DDFFF), 150f, 186f, 2.5f, 0.4f, Ink);
            return px;
        }

        private static Color[] Diamond()
        {
            var px = new Color[S * S];
            Halo(px, Hex(0x2DDFFF), 126f, 0.45f);
            // brilliant cut: crown (table + upper facets) over a long pavilion
            Vector2 tl = new Vector2(C - 54f, 204f), tr = new Vector2(C + 54f, 204f), ml = new Vector2(C - 100f, 158f), mr = new Vector2(C + 100f, 158f), tip = new Vector2(C, 26f);
            Vector2[] crown = Ccw(tl, tr, mr, ml);
            Vector2[] pavilion = Ccw(ml, mr, tip);
            Shape(px, S, S, (x, y) => Mathf.Min(Poly(x, y, crown), Poly(x, y, pavilion)), Hex(0xC9F7FF), Hex(0x1A49B8), 26f, 204f, 6f, 0.3f, Ink);
            // facets
            Color facet = new Color(1f, 1f, 1f, 0.55f);
            Fill(px, S, S, (x, y) => Segment(x, y, ml.x, ml.y, mr.x, mr.y, 1.6f), facet);
            foreach (float fx in new[] { -54f, -18f, 18f, 54f })
            {
                Fill(px, S, S, (x, y) => Segment(x, y, C + fx, 204f, C + fx * 1.4f, 158f, 1.3f), new Color(1f, 1f, 1f, 0.35f));
                Fill(px, S, S, (x, y) => Segment(x, y, C + fx * 1.4f, 158f, C, 26f, 1.3f), new Color(1f, 1f, 1f, 0.28f));
            }

            // refraction highlight + sparkle
            Fill(px, S, S, (x, y) => Poly(x, y, Ccw(new Vector2(C - 46f, 198f), new Vector2(C - 14f, 198f), new Vector2(C - 40f, 164f), new Vector2(C - 70f, 164f))), new Color(1f, 1f, 1f, 0.5f));
            Sparkle(px, C + 66f, 196f, 22f, new Color(1f, 1f, 1f, 0.95f));
            return px;
        }

        private static Color[] Elite()
        {
            var px = new Color[S * S];
            Color light = Hex(0xEBC2FF), dark = Hex(0x5A1AA8);
            Halo(px, Hex(0xA576FF), 128f, 0.48f);
            // layered wings
            foreach (float side in new[] { -1f, 1f })
            {
                Vector2[] upper = Ccw(new Vector2(C + side * 50f, 200f), new Vector2(C + side * 116f, 220f), new Vector2(C + side * 106f, 176f), new Vector2(C + side * 56f, 150f));
                Vector2[] lower = Ccw(new Vector2(C + side * 50f, 160f), new Vector2(C + side * 110f, 150f), new Vector2(C + side * 92f, 112f), new Vector2(C + side * 52f, 104f));
                Metal(px, (x, y) => Poly(x, y, upper), light, dark, 140f, 222f);
                Metal(px, (x, y) => Poly(x, y, lower), Hex(0xD9A6FF), Hex(0x4A1590), 100f, 160f);
            }

            Metal(px, (x, y) => Shield(x, y, 70f, 222f, 118f, 24f), light, dark, 24f, 222f);
            InnerPlate(px, (x, y) => Shield(x, y, 50f, 202f, 118f, 52f), light);
            // ringed planet + stars (cosmic)
            Shape(px, S, S, (x, y) => Circle(x, y, C, 134f, 26f), Hex(0xF2D9FF), Hex(0x8A47E6), 108f, 160f, 2.5f, 0.35f, Ink);
            Fill(px, S, S, (x, y) => Mathf.Abs(Ellipse(x, y, C, 132f, 50f, 13f)) - 3f, new Color(0.95f, 0.85f, 1f, 0.95f));
            Shape(px, S, S, (x, y) => Mathf.Max(Circle(x, y, C, 134f, 26f), -(y - 132f)), Hex(0xF2D9FF), Hex(0x8A47E6), 108f, 160f, 0f, 0.3f); // planet over the back ring
            Sparkle(px, C - 30f, 182f, 10f, Color.white);
            Sparkle(px, C + 32f, 92f, 8f, Color.white);
            return px;
        }

        private static Color[] Legend()
        {
            var px = new Color[S * S];
            Color light = Hex(0xB8FFD6), dark = Hex(0x137A47);
            Halo(px, Hex(0x66F1A1), 128f, 0.5f);
            // holographic outer ring
            Fill(px, S, S, (x, y) => Mathf.Abs(Circle(x, y, C, 116f, 108f)) - 3f, new Color(0.45f, 0.95f, 1f, 0.75f));
            // crown on top
            Vector2[] crownBase = Ccw(new Vector2(C - 62f, 182f), new Vector2(C + 62f, 182f), new Vector2(C + 62f, 204f), new Vector2(C - 62f, 204f));
            Func<float, float, float> crown = (x, y) => Mathf.Min(Poly(x, y, crownBase), Mathf.Min(
                Poly(x, y, Ccw(new Vector2(C - 62f, 200f), new Vector2(C - 34f, 200f), new Vector2(C - 58f, 230f))),
                Mathf.Min(Poly(x, y, Ccw(new Vector2(C - 22f, 200f), new Vector2(C + 22f, 200f), new Vector2(C, 238f))),
                    Poly(x, y, Ccw(new Vector2(C + 34f, 200f), new Vector2(C + 62f, 200f), new Vector2(C + 58f, 230f))))));
            Metal(px, crown, Hex(0xFFF2A8), Hex(0xC98A12), 182f, 238f);
            // medallion
            Metal(px, (x, y) => Circle(x, y, C, 112f, 80f), light, dark, 32f, 192f);
            InnerPlate(px, (x, y) => Circle(x, y, C, 112f, 60f), light);
            // alien commander emblem
            Shape(px, S, S, (x, y) => Ellipse(x, y, C, 116f, 34f, 42f), Hex(0xC9FFC9), Hex(0x38F252), 74f, 158f, 2.5f, 0.35f, Ink);
            Fill(px, S, S, (x, y) => Mathf.Min(Ellipse(x, y, C - 14f, 116f, 10f, 14f), Ellipse(x, y, C + 14f, 116f, 10f, 14f)), Ink);
            Shape(px, S, S, (x, y) => Circle(x, y, C, 212f, 7f), Color.white, Hex(0x66F1A1), 205f, 219f, 2f, 0.4f, Ink);
            Sparkle(px, C + 82f, 70f, 14f, new Color(0.8f, 1f, 0.9f, 1f));
            return px;
        }

        /// <summary>Rounded square, 9-slice friendly. stroke 0 = filled (vertical gradient), else an outline of that width.</summary>
        private static Color[] RoundRect(int s, float radius, Color top, Color bottom, float stroke)
        {
            var px = new Color[s * s];
            float c = s * 0.5f;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float d = Box(x + 0.5f, y + 0.5f, c, c, c - 1f, c - 1f, radius);
                    float a = stroke > 0f ? Cover(Mathf.Abs(d + stroke * 0.5f) - stroke * 0.5f) : Cover(d);
                    if (a <= 0f) continue;
                    Color col = Color.Lerp(bottom, top, (y + 0.5f) / s);
                    col.a = a;
                    px[y * s + x] = col;
                }
            }

            return px;
        }

        // ------------------------------------------------------------------ accents

        /// <summary>Soft vertical light bar (the view tilts and slides it across the selected card).</summary>
        private static Color[] Sweep(int w, int h)
        {
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float u = Mathf.Abs((x + 0.5f) / w - 0.5f) * 2f;
                    float v = Mathf.Abs((y + 0.5f) / h - 0.5f) * 2f;
                    float a = Mathf.Pow(1f - u, 2f) * (1f - v * v) * 0.8f;
                    px[y * w + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a));
                }
            }

            return px;
        }

        /// <summary>Broken energy ring (three arcs) for the Galactic Elite idle trace.</summary>
        private static Color[] Arc(int s)
        {
            var px = new Color[s * s];
            float c = s * 0.5f;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float dx = x + 0.5f - c, dy = y + 0.5f - c;
                    float d = Mathf.Abs(Mathf.Sqrt(dx * dx + dy * dy) - s * 0.44f) - 3f;
                    float ang = Mathf.Repeat(Mathf.Atan2(dy, dx) / (Mathf.PI * 2f) * 3f, 1f); // three segments
                    float segment = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.15f, ang)) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.75f, 0.45f, ang));
                    float a = Cover(d) * segment;
                    if (a > 0f) px[y * s + x] = new Color(1f, 1f, 1f, a);
                }
            }

            return px;
        }
    }
}
