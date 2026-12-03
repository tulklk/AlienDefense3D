using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.EditorTools.Galactic
{
    /// <summary>Paints the Galactic Leaderboard / Missions sprites (trophy, crown, medals, podium blocks, rank row cards,
    /// mission card frames, progress bar, holographic window, a few mission icons, offline / spinner glyphs) with
    /// anti-aliased signed-distance shapes, in the same cartoon sci-fi language as the menu UI kit (navy outline,
    /// gradient body, top gloss). Saved as sprites into Art/UI/Galactic (9-sliced where they stretch). Re-runnable.</summary>
    public static class GalacticUiArt
    {
        public const string Folder = "Assets/_Game/Art/UI/Galactic";

        internal static readonly Color Navy = Hex(0x0A1838);
        internal static readonly Color Outline = Hex(0x081230);

        [MenuItem("AlienDefense/Galactic/2. Paint Galactic UI Sprites")]
        public static void PaintMenu()
        {
            Debug.Log(PaintAll());
        }

        public static string PaintAll()
        {
            GalacticDataSetup.EnsureFolder(Folder);
            int count = 0;

            // emblems
            Save("Gal_Trophy", Trophy(256), 256, 256, Vector4.zero); count++;
            Save("Gal_Crown", Crown(256), 256, 256, Vector4.zero); count++;
            Save("Gal_Medal_Gold", Medal(128, Hex(0xFFE27A), Hex(0xE89A12), Hex(0x7A3A08), Hex(0xE8393A)), 128, 128, Vector4.zero); count++;
            Save("Gal_Medal_Silver", Medal(128, Hex(0xF2F6FF), Hex(0x9AA8C2), Hex(0x3C4660), Hex(0x2C72E6)), 128, 128, Vector4.zero); count++;
            Save("Gal_Medal_Bronze", Medal(128, Hex(0xFFC38A), Hex(0xC06A2A), Hex(0x5A2A0A), Hex(0x2FB047)), 128, 128, Vector4.zero); count++;
            Save("Gal_Missions", Clipboard(256), 256, 256, Vector4.zero); count++;

            // icons
            Save("Gal_Icon_Zombie", ZombieHead(128), 128, 128, Vector4.zero); count++;
            Save("Gal_Icon_Shield", Shield(128), 128, 128, Vector4.zero); count++;
            Save("Gal_Icon_Checklist", Clipboard(128), 128, 128, Vector4.zero); count++;
            Save("Gal_Icon_Flag", Flag(128), 128, 128, Vector4.zero); count++;
            Save("Gal_Offline", Offline(128), 128, 128, Vector4.zero); count++;
            Save("Gal_Spinner", Spinner(128), 128, 128, Vector4.zero); count++;

            // podium blocks (top face kept by a tall top border)
            Save("Gal_Podium_Gold", Podium(256, Hex(0xFFE58A), Hex(0xF2A21A), Hex(0xB86A0C)), 256, 256, new Vector4(48, 30, 48, 86)); count++;
            Save("Gal_Podium_Silver", Podium(256, Hex(0xF4F8FF), Hex(0xA9B6CE), Hex(0x6A7896)), 256, 256, new Vector4(48, 30, 48, 86)); count++;
            Save("Gal_Podium_Bronze", Podium(256, Hex(0xFFC896), Hex(0xD07A3A), Hex(0x8A4418)), 256, 256, new Vector4(48, 30, 48, 86)); count++;

            // rank rows (256 x 128)
            Save("Gal_Row_Gold", Row(Hex(0xFFE27A), Hex(0x7A5212), Hex(0x4A300A)), 256, 128, Border(40)); count++;
            Save("Gal_Row_Silver", Row(Hex(0xE6EEFF), Hex(0x4A5878), Hex(0x2C3650)), 256, 128, Border(40)); count++;
            Save("Gal_Row_Bronze", Row(Hex(0xFFB27A), Hex(0x6A3418), Hex(0x40200E)), 256, 128, Border(40)); count++;
            Save("Gal_Row_Top10", Row(Hex(0x6FE6FF), Hex(0x1E4FA8), Hex(0x13306E)), 256, 128, Border(40)); count++;
            Save("Gal_Row_Standard", Row(Hex(0x3E6FC8), Hex(0x183A7E), Hex(0x10285A)), 256, 128, Border(40)); count++;
            Save("Gal_Row_Current", Row(Hex(0x8BF06A), Hex(0x1C6A3A), Hex(0x0F4224)), 256, 128, Border(40)); count++;

            // mission card frames
            Save("Gal_Card_Active", Row(Hex(0x4FE0FF), Hex(0x1A3F8E), Hex(0x10275E)), 256, 128, Border(40)); count++;
            Save("Gal_Card_Ready", Row(Hex(0xFFD54A), Hex(0x2A3F86), Hex(0x18265A)), 256, 128, Border(40)); count++;
            Save("Gal_Card_Done", Row(Hex(0x7CF08C), Hex(0x1A4A5E), Hex(0x10303E)), 256, 128, Border(40)); count++;
            Save("Gal_Card_Locked", Row(Hex(0x8A94A6), Hex(0x2A3242), Hex(0x1A202C)), 256, 128, Border(40)); count++;

            // bars + window
            Save("Gal_BarTrack", Bar(128, 48, Hex(0x06102A), Hex(0x14306A), true), 128, 48, new Vector4(23, 22, 23, 22)); count++;
            Save("Gal_BarFill", Bar(128, 48, Color.white, Hex(0xC8D8F0), false), 128, 48, new Vector4(23, 22, 23, 22)); count++;
            Save("Gal_Window", Window(256), 256, 256, Border(72)); count++;
            Save("Gal_HoloPanel", HoloPanel(256), 256, 256, Border(56)); count++;

            AssetDatabase.Refresh();
            return "[GalacticUiArt] painted " + count + " sprites into " + Folder;
        }

        private static Vector4 Border(int b) => new Vector4(b, b, b, b);

        // ------------------------------------------------------------------ sdf helpers

        internal static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);

        internal static float Circle(float x, float y, float cx, float cy, float r) => Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r;

        internal static float Box(float x, float y, float cx, float cy, float hw, float hh, float r)
        {
            r = Mathf.Min(r, Mathf.Min(hw, hh));
            float qx = Mathf.Abs(x - cx) - hw + r, qy = Mathf.Abs(y - cy) - hh + r;
            return Mathf.Min(Mathf.Max(qx, qy), 0f) + new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude - r;
        }

        internal static float Segment(float x, float y, float ax, float ay, float bx, float by, float r)
        {
            float px = x - ax, py = y - ay, dx = bx - ax, dy = by - ay;
            float h = Mathf.Clamp01((px * dx + py * dy) / (dx * dx + dy * dy));
            float ex = px - dx * h, ey = py - dy * h;
            return Mathf.Sqrt(ex * ex + ey * ey) - r;
        }

        /// <summary>Convex polygon (counter-clockwise) - max of edge half-plane distances (exact inside, close outside).</summary>
        internal static float Convex(float x, float y, Vector2[] pts)
        {
            float d = float.MinValue;
            for (int i = 0; i < pts.Length; i++)
            {
                Vector2 a = pts[i], b = pts[(i + 1) % pts.Length];
                Vector2 e = b - a;
                Vector2 n = new Vector2(e.y, -e.x).normalized;
                d = Mathf.Max(d, Vector2.Dot(new Vector2(x, y) - a, n));
            }

            return d;
        }

        /// <summary>Five-point star (approximate distance in polar form).</summary>
        internal static float Star(float x, float y, float cx, float cy, float rOuter, float rInner)
        {
            float dx = x - cx, dy = y - cy;
            float len = Mathf.Sqrt(dx * dx + dy * dy);
            float a = Mathf.Atan2(dx, dy); // 0 = up
            float seg = Mathf.PI * 2f / 5f;
            float t = Mathf.Abs(Mathf.Repeat(a + seg * 0.5f, seg) - seg * 0.5f) / (seg * 0.5f); // 0 at tip, 1 between
            float r = Mathf.Lerp(rOuter, rInner, t);
            return (len - r) * 0.85f;
        }

        internal static float Cover(float sd) => Mathf.Clamp01(0.5f - sd);

        internal static void Over(ref Color dst, Color src, float a)
        {
            a = Mathf.Clamp01(a * src.a);
            float outA = a + dst.a * (1f - a);
            if (outA <= 1e-5f)
            {
                dst = Color.clear;
                return;
            }

            dst.r = (src.r * a + dst.r * dst.a * (1f - a)) / outA;
            dst.g = (src.g * a + dst.g * dst.a * (1f - a)) / outA;
            dst.b = (src.b * a + dst.b * dst.a * (1f - a)) / outA;
            dst.a = outA;
        }

        /// <summary>Paints one cartoon shape: dark outline, vertical gradient body (y range [y0, y1]), top gloss.</summary>
        internal static void Shape(Color[] px, int w, int h, Func<float, float, float> sd, Color top, Color bottom, float y0, float y1,
            float outline = 6f, float gloss = 0.35f, Color? outlineColor = null)
        {
            Color oc = outlineColor ?? Outline;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float fx = x + 0.5f, fy = y + 0.5f;
                    float d = sd(fx, fy);
                    if (d > outline + 1f) continue;
                    Color c = px[y * w + x];
                    if (outline > 0f) Over(ref c, oc, Cover(d - outline));
                    float t = Mathf.InverseLerp(y0, y1, fy);
                    Over(ref c, Color.Lerp(bottom, top, t), Cover(d));
                    if (gloss > 0f)
                    {
                        // soft highlight on the upper part of the body
                        float g = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Mathf.Lerp(y0, y1, 0.55f), Mathf.Lerp(y0, y1, 0.95f), fy));
                        Over(ref c, Color.white, g * gloss * Cover(d + 4f));
                    }

                    px[y * w + x] = c;
                }
            }
        }

        internal static void Fill(Color[] px, int w, int h, Func<float, float, float> sd, Color color)
        {
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float d = sd(x + 0.5f, y + 0.5f);
                    if (d > 1f) continue;
                    Color c = px[y * w + x];
                    Over(ref c, color, Cover(d));
                    px[y * w + x] = c;
                }
            }
        }

        // ------------------------------------------------------------------ emblems

        internal static Color[] Trophy(int s)
        {
            var px = new Color[s * s];
            float k = s / 256f;
            Color top = Hex(0xFFE88A), bottom = Hex(0xE08A10);
            // handles (rings), behind the cup
            Func<float, float, float> handles = (x, y) => Mathf.Min(
                Mathf.Max(Mathf.Abs(Circle(x, y, 62 * k, 170 * k, 34 * k)) - 9 * k, x - 84 * k),
                Mathf.Max(Mathf.Abs(Circle(x, y, 194 * k, 170 * k, 34 * k)) - 9 * k, 172 * k - x));
            Shape(px, s, s, handles, top, bottom, 130 * k, 210 * k, 6 * k, 0.2f);
            // bowl: circle cut flat at the top, plus a rim
            Func<float, float, float> bowl = (x, y) => Mathf.Min(
                Mathf.Max(Circle(x, y, 128 * k, 168 * k, 70 * k), y - 196 * k),
                Box(x, y, 128 * k, 198 * k, 78 * k, 12 * k, 8 * k));
            Shape(px, s, s, bowl, top, bottom, 100 * k, 210 * k, 7 * k, 0.45f);
            // stem + base
            Func<float, float, float> stem = (x, y) => Mathf.Min(Box(x, y, 128 * k, 88 * k, 14 * k, 22 * k, 4 * k),
                Mathf.Min(Box(x, y, 128 * k, 62 * k, 40 * k, 9 * k, 5 * k), Box(x, y, 128 * k, 40 * k, 58 * k, 14 * k, 7 * k)));
            Shape(px, s, s, stem, top, bottom, 26 * k, 110 * k, 7 * k, 0.3f);
            // star emblem on the bowl
            Fill(px, s, s, (x, y) => Star(x, y, 128 * k, 160 * k, 30 * k, 13 * k), Hex(0xFFF6C8));
            // plaque on the base
            Fill(px, s, s, (x, y) => Box(x, y, 128 * k, 40 * k, 40 * k, 6 * k, 3 * k), Hex(0x8C4A08));
            return px;
        }

        internal static Color[] Crown(int s)
        {
            var px = new Color[s * s];
            float k = s / 256f;
            Color top = Hex(0xFFE88A), bottom = Hex(0xE08A10);
            Vector2[] left = { new Vector2(40, 96) * k, new Vector2(98, 96) * k, new Vector2(52, 196) * k };
            Vector2[] mid = { new Vector2(86, 96) * k, new Vector2(170, 96) * k, new Vector2(128, 214) * k };
            Vector2[] right = { new Vector2(158, 96) * k, new Vector2(216, 96) * k, new Vector2(204, 196) * k };
            Func<float, float, float> crown = (x, y) => Mathf.Min(Mathf.Min(Box(x, y, 128 * k, 92 * k, 92 * k, 30 * k, 10 * k),
                Convex(x, y, left)), Mathf.Min(Convex(x, y, mid), Convex(x, y, right)));
            Shape(px, s, s, crown, top, bottom, 60 * k, 214 * k, 7 * k, 0.4f);
            // tip balls
            Func<float, float, float> balls = (x, y) => Mathf.Min(Circle(x, y, 52 * k, 200 * k, 12 * k),
                Mathf.Min(Circle(x, y, 128 * k, 218 * k, 13 * k), Circle(x, y, 204 * k, 200 * k, 12 * k)));
            Shape(px, s, s, balls, Hex(0xFFF6C8), Hex(0xF2B23A), 186 * k, 232 * k, 5 * k, 0.4f);
            // jewels
            Shape(px, s, s, (x, y) => Circle(x, y, 128 * k, 92 * k, 16 * k), Hex(0xFF8A8A), Hex(0xC01A2A), 76 * k, 108 * k, 4 * k, 0.5f);
            Shape(px, s, s, (x, y) => Circle(x, y, 76 * k, 92 * k, 11 * k), Hex(0x8AE6FF), Hex(0x1B7FD8), 80 * k, 104 * k, 4 * k, 0.5f);
            Shape(px, s, s, (x, y) => Circle(x, y, 180 * k, 92 * k, 11 * k), Hex(0x9CFF8A), Hex(0x1F9A3A), 80 * k, 104 * k, 4 * k, 0.5f);
            return px;
        }

        private static Color[] Medal(int s, Color light, Color dark, Color edge, Color ribbon)
        {
            var px = new Color[s * s];
            float k = s / 128f;
            Vector2[] rl = { new Vector2(34, 128) * k, new Vector2(56, 128) * k, new Vector2(72, 70) * k, new Vector2(52, 66) * k };
            Vector2[] rr = { new Vector2(72, 128) * k, new Vector2(94, 128) * k, new Vector2(76, 66) * k, new Vector2(56, 70) * k };
            // ConvexPolygon expects CCW; these are given CCW in screen-up space
            Shape(px, s, s, (x, y) => Mathf.Min(Convex(x, y, Reverse(rl)), Convex(x, y, Reverse(rr))), Color.Lerp(ribbon, Color.white, 0.25f), ribbon, 66 * k, 128 * k, 4 * k, 0.2f);
            Shape(px, s, s, (x, y) => Circle(x, y, 64 * k, 50 * k, 40 * k), light, dark, 10 * k, 90 * k, 5 * k, 0.4f, edge);
            Fill(px, s, s, (x, y) => Mathf.Abs(Circle(x, y, 64 * k, 50 * k, 30 * k)) - 2f * k, new Color(edge.r, edge.g, edge.b, 0.55f));
            Fill(px, s, s, (x, y) => Star(x, y, 64 * k, 50 * k, 22 * k, 10 * k), Color.Lerp(light, Color.white, 0.6f));
            return px;
        }

        internal static Vector2[] Reverse(Vector2[] p)
        {
            var r = new Vector2[p.Length];
            for (int i = 0; i < p.Length; i++) r[i] = p[p.Length - 1 - i];
            return r;
        }

        internal static Color[] Clipboard(int s)
        {
            var px = new Color[s * s];
            float k = s / 256f;
            Shape(px, s, s, (x, y) => Box(x, y, 128 * k, 116 * k, 80 * k, 100 * k, 22 * k), Hex(0x6FE6FF), Hex(0x1B6FD8), 16 * k, 216 * k, 8 * k, 0.35f);
            Fill(px, s, s, (x, y) => Box(x, y, 128 * k, 108 * k, 62 * k, 80 * k, 12 * k), Hex(0xEAF6FF));
            Shape(px, s, s, (x, y) => Box(x, y, 128 * k, 214 * k, 40 * k, 18 * k, 9 * k), Hex(0xC8D4E6), Hex(0x7C8799), 196 * k, 232 * k, 6 * k, 0.3f);
            Color green = Hex(0x2FB047), line = Hex(0x8AA4C8);
            for (int i = 0; i < 3; i++)
            {
                float cy = (156 - i * 46) * k;
                float ccy = cy;
                Fill(px, s, s, (x, y) => Mathf.Min(Segment(x, y, 82 * k, ccy, 94 * k, ccy - 12 * k, 6 * k), Segment(x, y, 94 * k, ccy - 12 * k, 116 * k, ccy + 14 * k, 6 * k)), green);
                Fill(px, s, s, (x, y) => Segment(x, y, 132 * k, ccy, 170 * k, ccy, 6 * k), line);
            }

            return px;
        }

        internal static Color[] ZombieHead(int s)
        {
            var px = new Color[s * s];
            float k = s / 128f;
            Shape(px, s, s, (x, y) => Mathf.Min(Box(x, y, 64 * k, 66 * k, 44 * k, 46 * k, 26 * k), Circle(x, y, 22 * k, 66 * k, 10 * k)),
                Hex(0x9CF07A), Hex(0x3E9A3A), 20 * k, 112 * k, 5 * k, 0.3f);
            Fill(px, s, s, (x, y) => Circle(x, y, 46 * k, 74 * k, 13 * k), Hex(0xF4FFE8));
            Fill(px, s, s, (x, y) => Circle(x, y, 84 * k, 70 * k, 10 * k), Hex(0xF4FFE8));
            Fill(px, s, s, (x, y) => Circle(x, y, 47 * k, 73 * k, 5 * k), Hex(0xE8393A));
            Fill(px, s, s, (x, y) => Circle(x, y, 85 * k, 69 * k, 4 * k), Hex(0xE8393A));
            Fill(px, s, s, (x, y) => Segment(x, y, 40 * k, 42 * k, 90 * k, 46 * k, 3.5f * k), Hex(0x1E3A1A));
            for (int i = 0; i < 4; i++)
            {
                float sx = (48 + i * 12) * k;
                Fill(px, s, s, (x, y) => Segment(x, y, sx, 36 * k, sx + 2 * k, 52 * k, 2.5f * k), Hex(0x1E3A1A));
            }

            Fill(px, s, s, (x, y) => Segment(x, y, 70 * k, 104 * k, 80 * k, 92 * k, 2.5f * k), Hex(0x1E3A1A)); // scar
            return px;
        }

        internal static Color[] Shield(int s)
        {
            var px = new Color[s * s];
            float k = s / 128f;
            Vector2[] tip = { new Vector2(20, 72) * k, new Vector2(64, 8) * k, new Vector2(108, 72) * k };
            Func<float, float, float> shield = (x, y) => Mathf.Min(Box(x, y, 64 * k, 88 * k, 44 * k, 30 * k, 12 * k), Convex(x, y, tip));
            Shape(px, s, s, shield, Hex(0x7FE6FF), Hex(0x1B6FD8), 8 * k, 118 * k, 6 * k, 0.35f);
            Fill(px, s, s, (x, y) => Mathf.Min(Segment(x, y, 42 * k, 72 * k, 58 * k, 54 * k, 7 * k), Segment(x, y, 58 * k, 54 * k, 90 * k, 92 * k, 7 * k)), Hex(0xFFFFFF));
            return px;
        }

        internal static Color[] Flag(int s)
        {
            var px = new Color[s * s];
            float k = s / 128f;
            Shape(px, s, s, (x, y) => Segment(x, y, 30 * k, 12 * k, 30 * k, 116 * k, 6 * k), Hex(0xE6EEFF), Hex(0x7C8799), 12 * k, 116 * k, 4 * k, 0.2f);
            Func<float, float, float> cloth = (x, y) =>
            {
                float wave = Mathf.Sin((x - 30 * k) / (18 * k)) * 6f * k;
                return Box(x, y - wave, 70 * k, 88 * k, 40 * k, 24 * k, 6 * k);
            };
            Shape(px, s, s, cloth, Hex(0x8BF06A), Hex(0x2FB047), 60 * k, 116 * k, 5 * k, 0.35f);
            Fill(px, s, s, (x, y) => Star(x, y, 70 * k, 88 * k, 14 * k, 6 * k), Hex(0xFFF6C8));
            return px;
        }

        private static Color[] Offline(int s)
        {
            var px = new Color[s * s];
            float k = s / 128f;
            Func<float, float, float> cloud = (x, y) => Mathf.Min(Mathf.Min(Circle(x, y, 44 * k, 60 * k, 22 * k), Circle(x, y, 70 * k, 72 * k, 28 * k)),
                Mathf.Min(Circle(x, y, 94 * k, 58 * k, 18 * k), Box(x, y, 68 * k, 48 * k, 40 * k, 12 * k, 12 * k)));
            Shape(px, s, s, cloud, Hex(0xC8D4E6), Hex(0x7C8799), 30 * k, 100 * k, 5 * k, 0.3f);
            Shape(px, s, s, (x, y) => Segment(x, y, 30 * k, 26 * k, 100 * k, 104 * k, 6 * k), Hex(0xFF8A7A), Hex(0xE23A33), 26 * k, 104 * k, 4 * k, 0f);
            return px;
        }

        private static Color[] Spinner(int s)
        {
            var px = new Color[s * s];
            float c = s * 0.5f;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float dx = x + 0.5f - c, dy = y + 0.5f - c;
                    float d = Mathf.Abs(Mathf.Sqrt(dx * dx + dy * dy) - s * 0.36f) - s * 0.07f;
                    float a = (Mathf.Atan2(dy, dx) / (Mathf.PI * 2f) + 1f) % 1f; // 0..1 around
                    float alpha = Cover(d) * Mathf.SmoothStep(0f, 1f, a);
                    px[y * s + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            return px;
        }

        // ------------------------------------------------------------------ panels

        private static Color[] Podium(int s, Color topFace, Color front, Color frontDark)
        {
            var px = new Color[s * s];
            // front block
            Shape(px, s, s, (x, y) => Box(x, y, s * 0.5f, s * 0.4f, s * 0.5f - 6f, s * 0.4f - 4f, 18f), front, frontDark, 0f, s * 0.8f, 6f, 0.15f);
            // top face (lighter, slightly wider band)
            Shape(px, s, s, (x, y) => Box(x, y, s * 0.5f, s * 0.84f, s * 0.5f - 4f, s * 0.12f, 22f), Color.Lerp(topFace, Color.white, 0.35f), topFace, s * 0.72f, s * 0.96f, 6f, 0.5f);
            // vertical holo stripes on the front
            for (int i = 0; i < 3; i++)
            {
                float cx = s * (0.3f + 0.2f * i);
                Fill(px, s, s, (x, y) => Box(x, y, cx, s * 0.4f, 3f, s * 0.26f, 3f), new Color(1f, 1f, 1f, 0.16f));
            }

            return px;
        }

        private static Color[] Row(Color rim, Color bodyTop, Color bodyBottom)
        {
            const int w = 256, h = 128;
            var px = new Color[w * h];
            Shape(px, w, h, (x, y) => Box(x, y, w * 0.5f, h * 0.5f, w * 0.5f - 6f, h * 0.5f - 6f, 30f), Color.Lerp(rim, Color.white, 0.2f), Color.Lerp(rim, Navy, 0.35f), 0f, h, 5f, 0f, Navy);
            Shape(px, w, h, (x, y) => Box(x, y, w * 0.5f, h * 0.5f, w * 0.5f - 13f, h * 0.5f - 13f, 24f), bodyTop, bodyBottom, 0f, h, 0f, 0f);
            // gloss line under the top edge
            Fill(px, w, h, (x, y) => Box(x, y, w * 0.5f, h - 22f, w * 0.5f - 34f, 3f, 3f), new Color(1f, 1f, 1f, 0.18f));
            return px;
        }

        private static Color[] Bar(int w, int h, Color top, Color bottom, bool inset)
        {
            var px = new Color[w * h];
            float r = h * 0.5f - 2f;
            Shape(px, w, h, (x, y) => Box(x, y, w * 0.5f, h * 0.5f, w * 0.5f - 2f, h * 0.5f - 2f, r), top, bottom, 0f, h, 0f, inset ? 0f : 0.4f);
            if (inset)
            {
                Fill(px, w, h, (x, y) => Mathf.Abs(Box(x, y, w * 0.5f, h * 0.5f, w * 0.5f - 3f, h * 0.5f - 3f, r - 1f)) - 1.5f, new Color(0.3f, 0.6f, 1f, 0.5f));
            }

            return px;
        }

        private static Color[] Window(int s)
        {
            var px = new Color[s * s];
            Shape(px, s, s, (x, y) => Box(x, y, s * 0.5f, s * 0.5f, s * 0.5f - 4f, s * 0.5f - 4f, 52f), Hex(0x6FE6FF), Hex(0x2C72E6), 0f, s, 4f, 0f, Navy);
            Shape(px, s, s, (x, y) => Box(x, y, s * 0.5f, s * 0.5f, s * 0.5f - 11f, s * 0.5f - 11f, 46f), Hex(0x13306E), Hex(0x081638), 0f, s, 0f, 0f);
            Fill(px, s, s, (x, y) => Mathf.Abs(Box(x, y, s * 0.5f, s * 0.5f, s * 0.5f - 20f, s * 0.5f - 20f, 38f)) - 1.2f, new Color(0.45f, 0.85f, 1f, 0.35f));
            return px;
        }

        private static Color[] HoloPanel(int s)
        {
            var px = new Color[s * s];
            Shape(px, s, s, (x, y) => Box(x, y, s * 0.5f, s * 0.5f, s * 0.5f - 4f, s * 0.5f - 4f, 40f), Hex(0x1C4596), Hex(0x0C2256), 0f, s, 3f, 0f, Hex(0x2C9AE6));
            Fill(px, s, s, (x, y) => Mathf.Abs(Box(x, y, s * 0.5f, s * 0.5f, s * 0.5f - 10f, s * 0.5f - 10f, 34f)) - 1f, new Color(0.45f, 0.85f, 1f, 0.3f));
            return px;
        }

        // ------------------------------------------------------------------ io

        internal static void Save(string name, Color[] pixels, int w, int h, Vector4 border)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(pixels);
            tex.Apply();
            string path = Folder + "/" + name + ".png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 256;
            importer.spritePixelsPerUnit = 100f;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.spriteBorder = border;
            importer.SaveAndReimport();
        }
    }
}
