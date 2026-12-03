using System;
using UnityEditor;
using UnityEngine;
using static AlienDefense.EditorTools.Galactic.GalacticUiArt;

namespace AlienDefense.EditorTools.Galactic
{
    /// <summary>"Alien Galactic Command" sprite set (V2): glass hologram panels with corner brackets, alien-green tabs,
    /// energy progress bar parts, radial objective ring, energy capsules, chapter plates, Bronze / Silver / Gold /
    /// Legendary badge frames, one emblem per achievement, distinct mission icons, 7 season rank badges and a radar.
    /// All procedural vector art (signed-distance shapes, anti-aliased) painted in this project - no external assets.
    /// Saved into Art/UI/Galactic (prefix Gal2_ / Emb_ / Ic_ / Rank_). Re-runnable.</summary>
    public static class GalacticUiArtV2
    {
        private static readonly Color Space = Hex(0x081526), PanelNavy = Hex(0x102B4A), Holo = Hex(0x31DBFF);
        private static readonly Color AlienGreen = Hex(0x38F252), AlienGreen2 = Hex(0x73FF8C), Gold = Hex(0xFFD45B), Epic = Hex(0xAB65FF);

        [MenuItem("AlienDefense/Galactic/2b. Paint Galactic V2 Sprites (Command Center)")]
        public static void PaintMenu() => Debug.Log(PaintAll());

        public static string PaintAll()
        {
            GalacticDataSetup.EnsureFolder(Folder);
            int n = 0;
            void S(string name, Color[] px, int w, int h, Vector4 border) { GalacticUiArt.Save(name, px, w, h, border); n++; }
            Vector4 B(int b) => new Vector4(b, b, b, b);

            // panels / chrome
            S("Gal2_Window", Glass(256, 256, 46, Holo, Hex(0x12345C), Hex(0x091A33), true), 256, 256, B(70));
            S("Gal2_Card", Glass(256, 160, 34, Hex(0x2C8FD0), Hex(0x15365F), Hex(0x0D2445), false), 256, 160, B(44));
            S("Gal2_Card_Active", Glass(256, 160, 34, Holo, Hex(0x15365F), Hex(0x0D2445), false), 256, 160, B(44));
            S("Gal2_Card_Ready", Glass(256, 160, 34, Gold, Hex(0x3A3A52), Hex(0x1C2440), false), 256, 160, B(44));
            S("Gal2_Card_Done", Glass(256, 160, 34, AlienGreen, Hex(0x123E3A), Hex(0x0B2A2A), false), 256, 160, B(44));
            S("Gal2_Card_Locked", Glass(256, 160, 34, Hex(0x5E6B80), Hex(0x1D2636), Hex(0x141B28), false), 256, 160, B(44));
            S("Gal2_Plate", Glass(256, 128, 30, Hex(0x2C8FD0), Hex(0x173E6B), Hex(0x0E284A), false), 256, 128, B(40));
            S("Gal2_HeaderPlate", HeaderPlate(256, 128), 256, 128, new Vector4(70, 30, 70, 30));
            S("Gal2_Tab_Active", Tab(true), 256, 112, new Vector4(48, 40, 48, 40));
            S("Gal2_Tab_Idle", Tab(false), 256, 112, new Vector4(48, 40, 48, 40));
            S("Gal2_Pill", Pill(128, 48), 128, 48, new Vector4(23, 22, 23, 22));
            S("Gal2_Bracket", Bracket(64), 64, 64, Vector4.zero);
            S("Gal2_Scan", Scanlines(64), 64, 64, Vector4.zero);

            // progress
            S("Gal2_BarTrack", BarTrack(128, 44), 128, 44, new Vector4(21, 20, 21, 20));
            S("Gal2_BarFill", BarFill(128, 44), 128, 44, new Vector4(21, 20, 21, 20));
            S("Gal2_Glint", Glint(128, 44), 128, 44, Vector4.zero);
            S("Gal2_Ring", Ring(256, 0.40f, 0.085f, Color.white, false), 256, 256, Vector4.zero);
            S("Gal2_RingTrack", Ring(256, 0.40f, 0.10f, Hex(0x0A1C36), true), 256, 256, Vector4.zero);
            S("Gal2_Capsule", Capsule(192, false), 192, 192, Vector4.zero);
            S("Gal2_Capsule_Open", Capsule(192, true), 192, 192, Vector4.zero);

            // tier frames
            S("Gal2_Frame_Bronze", Frame(256, Hex(0xFFC08A), Hex(0x8A4418), 0), 256, 256, Vector4.zero);
            S("Gal2_Frame_Silver", Frame(256, Hex(0xF4F8FF), Hex(0x66748F), 1), 256, 256, Vector4.zero);
            S("Gal2_Frame_Gold", Frame(256, Hex(0xFFE58A), Hex(0xC07A10), 2), 256, 256, Vector4.zero);
            S("Gal2_Frame_Legendary", Frame(256, Hex(0xE6B0FF), Hex(0x6A22B8), 3), 256, 256, Vector4.zero);
            S("Gal2_Frame_Locked", Frame(256, Hex(0x8C96A8), Hex(0x2E3646), 0), 256, 256, Vector4.zero);

            // achievement emblems
            S("Emb_FirstVictory", EmbFirstVictory(256), 256, 256, Vector4.zero);
            S("Emb_ZombieExterminator", EmbZombie(256), 256, 256, Vector4.zero);
            S("Emb_MasterBuilder", EmbBuilder(256), 256, 256, Vector4.zero);
            S("Emb_PerfectCommander", EmbPerfect(256), 256, 256, Vector4.zero);
            S("Emb_BossDestroyer", BossSkull(256), 256, 256, Vector4.zero);
            S("Emb_GalacticCollector", EnergyCore(256), 256, 256, Vector4.zero);
            S("Emb_UfoEngineer", UfoGear(256), 256, 256, Vector4.zero);
            S("Emb_AlienScientist", Flask(256), 256, 256, Vector4.zero);
            S("Emb_BaseCommander", Dome(256), 256, 256, Vector4.zero);
            S("Emb_AtlantisConqueror", EmbAtlantis(256), 256, 256, Vector4.zero);

            // mission icons
            S("Ic_Energy", EnergyCore(128), 128, 128, Vector4.zero);
            S("Ic_TowerBuild", TowerPlus(128), 128, 128, Vector4.zero);
            S("Ic_TowerUpgrade", Chevrons(128), 128, 128, Vector4.zero);
            S("Ic_Boss", BossSkull(128), 128, 128, Vector4.zero);
            S("Ic_Research", Flask(128), 128, 128, Vector4.zero);
            S("Ic_Base", Dome(128), 128, 128, Vector4.zero);
            S("Ic_Equipment", UfoGear(128), 128, 128, Vector4.zero);
            S("Ic_Campaign", Planet(128), 128, 128, Vector4.zero);
            S("Ic_Victory", EmbFirstVictory(128), 128, 128, Vector4.zero);
            S("Ic_Perfect", EmbPerfect(128), 128, 128, Vector4.zero);
            S("Ic_Specialist", Clipboard(128), 128, 128, Vector4.zero);
            S("Ic_Zombie", ZombieHead(128), 128, 128, Vector4.zero);
            S("Ic_MissionHolo", Hologram(192), 192, 192, Vector4.zero);

            // season ranks + radar
            for (int r = 1; r <= 7; r++) S("Rank_" + r, RankBadge(192, r), 192, 192, Vector4.zero);
            S("Gal2_Radar", Radar(256), 256, 256, Vector4.zero);
            S("Gal2_RadarSweep", RadarSweep(256), 256, 256, Vector4.zero);

            AssetDatabase.Refresh();
            return "[GalacticUiArtV2] painted " + n + " sprites into " + Folder;
        }

        // ------------------------------------------------------------------ chrome

        /// <summary>Glass hologram panel: navy outline, bright rim, dark gradient glass, inner hairline, optional corner
        /// brackets and a soft top sheen.</summary>
        private static Color[] Glass(int w, int h, float r, Color rim, Color top, Color bottom, bool brackets)
        {
            var px = new Color[w * h];
            float cx = w * 0.5f, cy = h * 0.5f;
            Shape(px, w, h, (x, y) => Box(x, y, cx, cy, cx - 4f, cy - 4f, r), Color.Lerp(rim, Color.white, 0.15f), Color.Lerp(rim, Space, 0.45f), 0f, h, 3f, 0f, Space);
            Shape(px, w, h, (x, y) => Box(x, y, cx, cy, cx - 9f, cy - 9f, r - 5f), top, bottom, 0f, h, 0f, 0f);
            Fill(px, w, h, (x, y) => Mathf.Abs(Box(x, y, cx, cy, cx - 15f, cy - 15f, r - 10f)) - 0.8f, new Color(rim.r, rim.g, rim.b, 0.28f));
            Fill(px, w, h, (x, y) => Box(x, y, cx, h - 20f, cx - 30f, 2.2f, 2f), new Color(1f, 1f, 1f, 0.16f));
            if (brackets)
            {
                Color b = Color.Lerp(rim, Color.white, 0.4f);
                foreach (var c in new[] { new Vector2(1, 1), new Vector2(-1, 1), new Vector2(1, -1), new Vector2(-1, -1) })
                {
                    float bx = cx + c.x * (cx - 20f), by = cy + c.y * (cy - 20f);
                    Fill(px, w, h, (x, y) => Mathf.Min(Segment(x, y, bx, by, bx - c.x * 26f, by, 2.4f), Segment(x, y, bx, by, bx, by - c.y * 26f, 2.4f)), b);
                }
            }

            return px;
        }

        private static float Chamfer(float x, float y, float cx, float cy, float hw, float hh, float c)
        {
            var pts = new[]
            {
                new Vector2(cx - hw + c, cy - hh), new Vector2(cx + hw - c, cy - hh), new Vector2(cx + hw, cy - hh + c), new Vector2(cx + hw, cy + hh - c),
                new Vector2(cx + hw - c, cy + hh), new Vector2(cx - hw + c, cy + hh), new Vector2(cx - hw, cy + hh - c), new Vector2(cx - hw, cy - hh + c),
            };
            return Convex(x, y, pts);
        }

        private static Color[] HeaderPlate(int w, int h)
        {
            var px = new Color[w * h];
            float cx = w * 0.5f, cy = h * 0.5f;
            Shape(px, w, h, (x, y) => Chamfer(x, y, cx, cy, cx - 4f, cy - 6f, 30f), Hex(0x8BF6FF), Hex(0x1F9FC8), 0f, h, 4f, 0.45f, Space);
            Shape(px, w, h, (x, y) => Chamfer(x, y, cx, cy, cx - 12f, cy - 14f, 24f), Hex(0x2AB8E0), Hex(0x0E5C8A), 0f, h, 0f, 0.35f);
            Fill(px, w, h, (x, y) => Box(x, y, cx, 18f, cx - 46f, 3f, 3f), new Color(AlienGreen2.r, AlienGreen2.g, AlienGreen2.b, 0.9f));
            Fill(px, w, h, (x, y) => Box(x, y, cx, h - 22f, cx - 50f, 1.6f, 1.6f), new Color(1f, 1f, 1f, 0.45f));
            return px;
        }

        private static Color[] Tab(bool active)
        {
            const int w = 256, h = 112;
            var px = new Color[w * h];
            float cx = w * 0.5f, cy = h * 0.5f;
            Color rim = active ? AlienGreen : Hex(0x2D7FB8);
            Shape(px, w, h, (x, y) => Chamfer(x, y, cx, cy, cx - 4f, cy - 4f, 22f), Color.Lerp(rim, Color.white, 0.2f), Color.Lerp(rim, Space, 0.4f), 0f, h, 3f, 0f, Space);
            Shape(px, w, h, (x, y) => Chamfer(x, y, cx, cy, cx - 9f, cy - 9f, 18f), active ? Hex(0x1E6B3E) : Hex(0x163659), active ? Hex(0x0E3A24) : Hex(0x0C213F), 0f, h, 0f, active ? 0.3f : 0.15f);
            if (active)
            {
                Fill(px, w, h, (x, y) => Box(x, y, cx, 16f, cx - 34f, 4f, 4f), AlienGreen2);
            }

            return px;
        }

        private static Color[] Pill(int w, int h)
        {
            var px = new Color[w * h];
            Shape(px, w, h, (x, y) => Box(x, y, w * 0.5f, h * 0.5f, w * 0.5f - 2f, h * 0.5f - 2f, h * 0.5f - 2f), Hex(0x14324F), Hex(0x0A1A30), 0f, h, 2f, 0f, Holo);
            return px;
        }

        private static Color[] Bracket(int s)
        {
            var px = new Color[s * s];
            Fill(px, s, s, (x, y) => Mathf.Min(Segment(x, y, 8f, s - 8f, 8f, 20f, 3f), Segment(x, y, 8f, s - 8f, s - 20f, s - 8f, 3f)), Color.white);
            return px;
        }

        private static Color[] Scanlines(int s)
        {
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
            {
                float a = (y % 4 == 0) ? 0.10f : 0f;
                for (int x = 0; x < s; x++) px[y * s + x] = new Color(1f, 1f, 1f, a);
            }

            return px;
        }

        // ------------------------------------------------------------------ progress

        private static Color[] BarTrack(int w, int h)
        {
            var px = new Color[w * h];
            float r = h * 0.5f - 2f;
            Shape(px, w, h, (x, y) => Box(x, y, w * 0.5f, h * 0.5f, w * 0.5f - 2f, h * 0.5f - 2f, r), Hex(0x04101F), Hex(0x0B2140), 0f, h, 2f, 0f, Hex(0x2C7FB8));
            Fill(px, w, h, (x, y) => Box(x, y, w * 0.5f, 7f, w * 0.5f - 16f, 1f, 1f), new Color(0.3f, 0.86f, 1f, 0.35f));
            return px;
        }

        private static Color[] BarFill(int w, int h)
        {
            var px = new Color[w * h];
            float r = h * 0.5f - 5f;
            Shape(px, w, h, (x, y) => Box(x, y, w * 0.5f, h * 0.5f, w * 0.5f - 5f, h * 0.5f - 5f, r), Color.white, new Color(0.72f, 0.82f, 0.92f, 1f), 0f, h, 0f, 0.5f);
            return px;
        }

        private static Color[] Glint(int w, int h)
        {
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w * 2f - 1f, v = (y + 0.5f) / h * 2f - 1f;
                    float a = Mathf.Clamp01(1f - u * u) * Mathf.Clamp01(1f - v * v * 0.8f);
                    px[y * w + x] = new Color(1f, 1f, 1f, a * a * 0.85f);
                }
            }

            return px;
        }

        private static Color[] Ring(int s, float radius, float thickness, Color c, bool ticks)
        {
            var px = new Color[s * s];
            float cx = s * 0.5f, R = s * radius, T = s * thickness * 0.5f;
            Fill(px, s, s, (x, y) => Mathf.Abs(Circle(x, y, cx, cx, R)) - T, c);
            if (ticks)
            {
                for (int i = 0; i < 24; i++)
                {
                    float a = i * Mathf.PI * 2f / 24f;
                    float x0 = cx + Mathf.Cos(a) * (R + T + 6f), y0 = cx + Mathf.Sin(a) * (R + T + 6f);
                    float x1 = cx + Mathf.Cos(a) * (R + T + 14f), y1 = cx + Mathf.Sin(a) * (R + T + 14f);
                    Fill(px, s, s, (x, y) => Segment(x, y, x0, y0, x1, y1, 1.6f), new Color(0.3f, 0.86f, 1f, 0.55f));
                }
            }

            return px;
        }

        private static Color[] Capsule(int s, bool open)
        {
            var px = new Color[s * s];
            float k = s / 192f, cx = s * 0.5f;
            Color metalTop = Hex(0xDDE8F8), metalBot = Hex(0x6A7B96);
            // energy core glass
            Shape(px, s, s, (x, y) => Box(x, y, cx, 92 * k, 34 * k, 50 * k, 22 * k), open ? Hex(0xC8FFD8) : Hex(0x7CFFA0), open ? Hex(0x38F252) : Hex(0x139A44), 40 * k, 145 * k, 5 * k, 0.5f, Space);
            Fill(px, s, s, (x, y) => Star(x, y, cx, 94 * k, 18 * k, 7 * k), new Color(1f, 1f, 1f, open ? 0.95f : 0.65f));
            // bottom cap
            Shape(px, s, s, (x, y) => Box(x, y, cx, 34 * k, 52 * k, 18 * k, 10 * k), metalTop, metalBot, 14 * k, 54 * k, 5 * k, 0.35f, Space);
            Fill(px, s, s, (x, y) => Box(x, y, cx, 34 * k, 30 * k, 3 * k, 2 * k), Holo);
            // top cap (lifted and tilted when open)
            float lift = open ? 34 * k : 0f;
            float tilt = open ? 0.18f : 0f;
            Func<float, float, float> cap = (x, y) =>
            {
                float dx = x - cx, dy = y - (152 * k + lift);
                float rx = dx * Mathf.Cos(tilt) + dy * Mathf.Sin(tilt), ry = -dx * Mathf.Sin(tilt) + dy * Mathf.Cos(tilt);
                return Box(rx, ry, 0f, 0f, 52 * k, 18 * k, 10 * k);
            };
            Shape(px, s, s, cap, metalTop, metalBot, 134 * k + lift, 172 * k + lift, 5 * k, 0.35f, Space);
            if (open)
            {
                Fill(px, s, s, (x, y) => Circle(x, y, cx, 120 * k, 40 * k), new Color(0.75f, 1f, 0.8f, 0.35f));
            }

            return px;
        }

        // ------------------------------------------------------------------ badge frames

        /// <summary>Hex shield frame: outer metal ring in the tier gradient, dark inner face for the emblem, rivets;
        /// Silver adds side fins, Gold wings, Legendary wings + crown star + gold trim.</summary>
        private static Color[] Frame(int s, Color light, Color dark, int level)
        {
            var px = new Color[s * s];
            float c = s * 0.5f;
            Vector2[] Hexagon(float r) { var p = new Vector2[6]; for (int i = 0; i < 6; i++) { float a = Mathf.PI / 6f + i * Mathf.PI / 3f; p[i] = new Vector2(c + Mathf.Cos(a) * r, c + Mathf.Sin(a) * r); } return p; }
            if (level >= 1)
            {
                // fins / wings behind the hex
                float span = level >= 2 ? 0.47f : 0.42f;
                foreach (float side in new[] { -1f, 1f })
                {
                    Vector2[] wing = side < 0
                        ? new[] { new Vector2(c - s * 0.22f, c + s * 0.16f), new Vector2(c - s * span, c + s * 0.06f), new Vector2(c - s * (span - 0.06f), c - s * 0.12f), new Vector2(c - s * 0.22f, c - s * 0.08f) }
                        : new[] { new Vector2(c + s * 0.22f, c - s * 0.08f), new Vector2(c + s * (span - 0.06f), c - s * 0.12f), new Vector2(c + s * span, c + s * 0.06f), new Vector2(c + s * 0.22f, c + s * 0.16f) };
                    Shape(px, s, s, (x, y) => Convex(x, y, side < 0 ? Reverse(wing) : wing), light, dark, c - s * 0.15f, c + s * 0.18f, 4f, 0.3f, Space);
                }
            }

            Shape(px, s, s, (x, y) => Convex(x, y, Hexagon(s * 0.38f)), light, dark, c - s * 0.38f, c + s * 0.38f, 5f, 0.4f, Space);
            Shape(px, s, s, (x, y) => Convex(x, y, Hexagon(s * 0.31f)), Hex(0x183C66), Hex(0x081830), c - s * 0.31f, c + s * 0.31f, 2f, 0.15f, Color.Lerp(dark, Space, 0.5f));
            Fill(px, s, s, (x, y) => Mathf.Abs(Convex(x, y, Hexagon(s * 0.285f))) - 1.2f, new Color(light.r, light.g, light.b, 0.35f));
            for (int i = 0; i < 6; i++)
            {
                float a = Mathf.PI / 6f + i * Mathf.PI / 3f;
                float rx = c + Mathf.Cos(a) * s * 0.345f, ry = c + Mathf.Sin(a) * s * 0.345f;
                Shape(px, s, s, (x, y) => Circle(x, y, rx, ry, s * 0.018f), Color.white, light, ry - 5f, ry + 5f, 1.5f, 0f, Space);
            }

            if (level >= 3)
            {
                Shape(px, s, s, (x, y) => Star(x, y, c, c + s * 0.40f, s * 0.085f, s * 0.038f), Hex(0xFFF2B0), Gold, c + s * 0.32f, c + s * 0.48f, 4f, 0.4f, Space);
            }

            return px;
        }

        // ------------------------------------------------------------------ emblems / icons

        private static Color[] EmbFirstVictory(int s)
        {
            Color[] px = Flag(s);
            float k = s / 128f;
            Fill(px, s, s, (x, y) => Mathf.Abs(Circle(x, y, 70 * k, 88 * k, 30 * k)) - 1.5f * k, new Color(1f, 0.95f, 0.6f, 0.6f));
            return px;
        }

        private static Color[] EmbZombie(int s)
        {
            Color[] px = ZombieHead(s);
            float k = s / 128f;
            // plasma bolt across
            Shape(px, s, s, (x, y) => Mathf.Min(Segment(x, y, 96 * k, 118 * k, 76 * k, 74 * k, 5 * k), Mathf.Min(Segment(x, y, 76 * k, 74 * k, 96 * k, 70 * k, 5 * k), Segment(x, y, 96 * k, 70 * k, 74 * k, 18 * k, 5 * k))),
                Hex(0xEFFFA0), Hex(0x8CE83A), 18 * k, 118 * k, 3 * k, 0f, Space);
            return px;
        }

        /// <summary>Master Builder: an alien tower crossed with a wrench.</summary>
        private static Color[] EmbBuilder(int s)
        {
            var px = new Color[s * s];
            float k = s / 128f;
            Shape(px, s, s, (x, y) => Mathf.Min(Box(x, y, 64 * k, 26 * k, 40 * k, 12 * k, 5 * k), Box(x, y, 64 * k, 54 * k, 22 * k, 22 * k, 7 * k)), Hex(0xB8C8E0), Hex(0x4E5E7C), 14 * k, 78 * k, 4 * k, 0.35f, Space);
            Shape(px, s, s, (x, y) => Mathf.Min(Circle(x, y, 64 * k, 86 * k, 18 * k), Segment(x, y, 64 * k, 86 * k, 64 * k, 116 * k, 6 * k)), Hex(0x8AE6FF), Hex(0x1B7FD8), 70 * k, 118 * k, 4 * k, 0.4f, Space);
            Fill(px, s, s, (x, y) => Circle(x, y, 64 * k, 86 * k, 7 * k), AlienGreen2);
            // wrench across the tower
            Shape(px, s, s, (x, y) => Mathf.Max(Mathf.Min(Segment(x, y, 26 * k, 30 * k, 96 * k, 100 * k, 7 * k), Circle(x, y, 100 * k, 104 * k, 15 * k)), -Circle(x, y, 108 * k, 112 * k, 8 * k)),
                Hex(0xFFE58A), Hex(0xC07A10), 20 * k, 118 * k, 4 * k, 0.35f, Space);
            return px;
        }

        private static Color[] TowerPlus(int s)
        {
            var px = new Color[s * s];
            float k = s / 128f;
            Shape(px, s, s, (x, y) => Mathf.Min(Box(x, y, 54 * k, 30 * k, 34 * k, 12 * k, 4 * k), Box(x, y, 54 * k, 56 * k, 20 * k, 20 * k, 6 * k)), Hex(0xB8C8E0), Hex(0x4E5E7C), 16 * k, 78 * k, 4 * k, 0.35f, Space);
            Shape(px, s, s, (x, y) => Mathf.Min(Box(x, y, 54 * k, 84 * k, 18 * k, 12 * k, 6 * k), Segment(x, y, 60 * k, 88 * k, 92 * k, 104 * k, 6 * k)), Hex(0x8AE6FF), Hex(0x1B7FD8), 70 * k, 108 * k, 4 * k, 0.35f, Space);
            Shape(px, s, s, (x, y) => Mathf.Min(Box(x, y, 100 * k, 34 * k, 18 * k, 5 * k, 2 * k), Box(x, y, 100 * k, 34 * k, 5 * k, 18 * k, 2 * k)), AlienGreen2, AlienGreen, 14 * k, 54 * k, 3 * k, 0.3f, Space);
            return px;
        }

        private static Color[] Chevrons(int s)
        {
            var px = new Color[s * s];
            float k = s / 128f;
            for (int i = 0; i < 2; i++)
            {
                float y0 = (40 + i * 34) * k;
                Shape(px, s, s, (x, y) => Mathf.Min(Segment(x, y, 30 * k, y0, 64 * k, y0 + 30 * k, 9 * k), Segment(x, y, 64 * k, y0 + 30 * k, 98 * k, y0, 9 * k)),
                    AlienGreen2, Hex(0x149A3C), y0 - 10 * k, y0 + 40 * k, 4 * k, 0.3f, Space);
            }

            return px;
        }

        private static Color[] BossSkull(int s)
        {
            var px = new Color[s * s];
            float k = s / 128f;
            Vector2[] hornL = { new Vector2(30, 82) * k, new Vector2(46, 84) * k, new Vector2(16, 120) * k };
            Vector2[] hornR = { new Vector2(82, 84) * k, new Vector2(98, 82) * k, new Vector2(112, 120) * k };
            Shape(px, s, s, (x, y) => Mathf.Min(Convex(x, y, hornL), Convex(x, y, hornR)), Hex(0xFFE0B0), Hex(0xB06A20), 80 * k, 120 * k, 4 * k, 0.3f, Space);
            Shape(px, s, s, (x, y) => Mathf.Min(Circle(x, y, 64 * k, 72 * k, 38 * k), Box(x, y, 64 * k, 36 * k, 24 * k, 18 * k, 8 * k)), Hex(0xF2E6D0), Hex(0xB8A890), 18 * k, 110 * k, 5 * k, 0.35f, Space);
            Fill(px, s, s, (x, y) => Mathf.Min(Circle(x, y, 48 * k, 68 * k, 11 * k), Circle(x, y, 80 * k, 68 * k, 11 * k)), Hex(0x2A0A10));
            Fill(px, s, s, (x, y) => Mathf.Min(Circle(x, y, 48 * k, 68 * k, 5 * k), Circle(x, y, 80 * k, 68 * k, 5 * k)), Hex(0xFF3B4E));
            for (int i = 0; i < 3; i++)
            {
                float tx = (54 + i * 10) * k;
                Fill(px, s, s, (x, y) => Segment(x, y, tx, 24 * k, tx, 36 * k, 2.5f * k), Hex(0x6A5A48));
            }

            return px;
        }

        private static Color[] EnergyCore(int s)
        {
            var px = new Color[s * s];
            float k = s / 128f, c = s * 0.5f;
            Fill(px, s, s, (x, y) => Circle(x, y, c, c, 54 * k), new Color(0.3f, 0.86f, 1f, 0.18f));
            Fill(px, s, s, (x, y) => Mathf.Abs(Circle(x, y, c, c, 46 * k)) - 2.5f * k, new Color(0.3f, 0.86f, 1f, 0.8f));
            Vector2[] gem = { new Vector2(64, 20) * k, new Vector2(94, 52) * k, new Vector2(64, 108) * k, new Vector2(34, 52) * k };
            Shape(px, s, s, (x, y) => Convex(x, y, Reverse(gem)), Hex(0xCFFBFF), Hex(0x1A9FE0), 20 * k, 108 * k, 4 * k, 0.5f, Space);
            Fill(px, s, s, (x, y) => Segment(x, y, 64 * k, 22 * k, 64 * k, 104 * k, 1.5f * k), new Color(1f, 1f, 1f, 0.5f));
            Fill(px, s, s, (x, y) => Star(x, y, 92 * k, 98 * k, 10 * k, 3 * k), Color.white);
            return px;
        }

        private static Color[] UfoGear(int s)
        {
            var px = new Color[s * s];
            float k = s / 128f;
            // gear behind
            Func<float, float, float> gear = (x, y) =>
            {
                float dx = x - 88 * k, dy = y - 40 * k, a = Mathf.Atan2(dy, dx);
                float r = 24 * k + (Mathf.Repeat(a * 8f / (Mathf.PI * 2f), 1f) < 0.5f ? 6 * k : 0f);
                return Mathf.Max(Mathf.Sqrt(dx * dx + dy * dy) - r, -(Mathf.Sqrt(dx * dx + dy * dy) - 9 * k));
            };
            Shape(px, s, s, gear, Hex(0xFFD45B), Hex(0xB07A10), 10 * k, 70 * k, 4 * k, 0.3f, Space);
            // saucer
            Shape(px, s, s, (x, y) => Mathf.Min(Box(x, y, 56 * k, 68 * k, 48 * k, 12 * k, 12 * k), Circle(x, y, 56 * k, 80 * k, 22 * k)), Hex(0xDDE8F8), Hex(0x6A7B96), 56 * k, 102 * k, 4 * k, 0.35f, Space);
            Shape(px, s, s, (x, y) => Mathf.Max(Circle(x, y, 56 * k, 82 * k, 18 * k), 78 * k - y), Hex(0xC8FFD8), Hex(0x38F252), 78 * k, 100 * k, 0f, 0.5f);
            for (int i = 0; i < 4; i++)
            {
                float lx = (28 + i * 19) * k;
                Fill(px, s, s, (x, y) => Circle(x, y, lx, 66 * k, 3.2f * k), AlienGreen2);
            }

            return px;
        }

        private static Color[] Flask(int s)
        {
            var px = new Color[s * s];
            float k = s / 128f;
            Vector2[] body = { new Vector2(52, 92) * k, new Vector2(76, 92) * k, new Vector2(106, 22) * k, new Vector2(22, 22) * k };
            Shape(px, s, s, (x, y) => Mathf.Min(Convex(x, y, Reverse(body)), Box(x, y, 64 * k, 100 * k, 14 * k, 14 * k, 4 * k)), Hex(0xEAF6FF), Hex(0x9FC2E0), 14 * k, 116 * k, 5 * k, 0.4f, Space);
            Vector2[] liquid = { new Vector2(38, 56) * k, new Vector2(90, 56) * k, new Vector2(100, 28) * k, new Vector2(28, 28) * k };
            Shape(px, s, s, (x, y) => Convex(x, y, Reverse(liquid)), AlienGreen2, Hex(0x179A40), 28 * k, 56 * k, 0f, 0.4f);
            Fill(px, s, s, (x, y) => Mathf.Min(Circle(x, y, 56 * k, 44 * k, 4 * k), Mathf.Min(Circle(x, y, 74 * k, 36 * k, 3 * k), Circle(x, y, 64 * k, 70 * k, 3.5f * k))), new Color(1f, 1f, 1f, 0.8f));
            return px;
        }

        private static Color[] Dome(int s)
        {
            var px = new Color[s * s];
            float k = s / 128f;
            Fill(px, s, s, (x, y) => Segment(x, y, 64 * k, 96 * k, 64 * k, 118 * k, 2.5f * k), Hex(0xB8C8E0));
            Fill(px, s, s, (x, y) => Circle(x, y, 64 * k, 118 * k, 5 * k), Hex(0xFF596B));
            Shape(px, s, s, (x, y) => Mathf.Max(Circle(x, y, 64 * k, 44 * k, 48 * k), 44 * k - y), Hex(0x9FEFFF), Hex(0x2C8FD0), 44 * k, 96 * k, 5 * k, 0.5f, Space);
            Shape(px, s, s, (x, y) => Box(x, y, 64 * k, 32 * k, 56 * k, 14 * k, 6 * k), Hex(0xDDE8F8), Hex(0x6A7B96), 18 * k, 46 * k, 5 * k, 0.3f, Space);
            Fill(px, s, s, (x, y) => Box(x, y, 64 * k, 28 * k, 9 * k, 10 * k, 3 * k), Hex(0x0E284A));
            Fill(px, s, s, (x, y) => Segment(x, y, 40 * k, 60 * k, 52 * k, 84 * k, 2.5f * k), new Color(1f, 1f, 1f, 0.5f));
            return px;
        }

        private static Color[] Planet(int s)
        {
            var px = new Color[s * s];
            float k = s / 128f;
            Fill(px, s, s, (x, y) => Mathf.Abs(Box(x, y, 64 * k, 64 * k, 58 * k, 16 * k, 16 * k)) - 3 * k, new Color(1f, 0.83f, 0.36f, 0.9f));
            Shape(px, s, s, (x, y) => Circle(x, y, 64 * k, 64 * k, 34 * k), Hex(0x8BF06A), Hex(0x1F7A47), 30 * k, 98 * k, 5 * k, 0.45f, Space);
            Fill(px, s, s, (x, y) => Mathf.Min(Circle(x, y, 54 * k, 74 * k, 8 * k), Circle(x, y, 76 * k, 54 * k, 6 * k)), new Color(0.1f, 0.4f, 0.25f, 0.6f));
            Fill(px, s, s, (x, y) => Mathf.Max(Mathf.Abs(Box(x, y, 64 * k, 64 * k, 58 * k, 16 * k, 16 * k)) - 3 * k, 64 * k - y), new Color(1f, 0.83f, 0.36f, 0.9f));
            return px;
        }

        private static Color[] EmbPerfect(int s)
        {
            Color[] px = Shield(s);
            float k = s / 128f;
            Shape(px, s, s, (x, y) => Star(x, y, 64 * k, 112 * k, 14 * k, 6 * k), Hex(0xFFF2B0), Gold, 98 * k, 126 * k, 3 * k, 0.3f, Space);
            return px;
        }

        private static Color[] EmbAtlantis(int s)
        {
            Color[] px = Crown(s);
            float k = s / 256f;
            Shape(px, s, s, (x, y) => Circle(x, y, 128 * k, 92 * k, 26 * k), Hex(0xBFFBFF), Hex(0x14A0C8), 66 * k, 118 * k, 5 * k, 0.6f, Space);
            for (int i = 0; i < 3; i++)
            {
                float y0 = (38 - i * 12) * k;
                Fill(px, s, s, (x, y) => Mathf.Abs(y - (y0 + Mathf.Sin(x / (14 * k)) * 4 * k)) - 2.2f * k + Mathf.Max(0f, Mathf.Abs(x - 128 * k) - 90 * k), new Color(0.3f, 0.86f, 1f, 0.85f - i * 0.2f));
            }

            return px;
        }

        private static Color[] Hologram(int s)
        {
            var px = new Color[s * s];
            float k = s / 192f, c = s * 0.5f;
            Fill(px, s, s, (x, y) => Mathf.Abs(Circle(x, y, c, 52 * k, 70 * k)) - 3 * k + Mathf.Max(0f, y - 60 * k), new Color(0.3f, 0.86f, 1f, 0.8f));
            Vector2[] beam = { new Vector2(60, 52) * k, new Vector2(132, 52) * k, new Vector2(160, 170) * k, new Vector2(32, 170) * k };
            Fill(px, s, s, (x, y) => Convex(x, y, beam), new Color(0.3f, 0.86f, 1f, 0.16f));
            Color[] clip = Clipboard(s);
            for (int i = 0; i < px.Length; i++)
            {
                int y = i / s, x = i % s;
                int sy = Mathf.Clamp((int)((y - 40 * k) / 0.62f), 0, s - 1), sx = Mathf.Clamp((int)((x - c) / 0.62f + c), 0, s - 1);
                Color src = clip[sy * s + sx];
                if (y > 40 * k && src.a > 0f) Over(ref px[i], new Color(src.r * 0.6f + 0.2f, src.g * 0.8f + 0.2f, 1f, src.a * 0.9f), 1f);
            }

            return px;
        }

        // ------------------------------------------------------------------ season ranks

        private static Color[] RankBadge(int s, int rank)
        {
            var px = new Color[s * s];
            float k = s / 192f, c = s * 0.5f;
            Color[] light = { Hex(0xFFC08A), Hex(0xF4F8FF), Hex(0xFFE58A), Hex(0xC8FFFF), Hex(0x9FD4FF), Hex(0xE6B0FF), Hex(0x9CFF9C) };
            Color[] dark = { Hex(0x8A4418), Hex(0x66748F), Hex(0xC07A10), Hex(0x3AA6B8), Hex(0x1F55C4), Hex(0x6A22B8), Hex(0x15803A) };
            Color L = light[rank - 1], D = dark[rank - 1];
            if (rank >= 6)
            {
                Fill(px, s, s, (x, y) => Mathf.Abs(Box(x, y, c, 96 * k, 88 * k, 24 * k, 24 * k)) - 3 * k, new Color(L.r, L.g, L.b, 0.85f));
            }

            Vector2[] shield = { new Vector2(c - 54 * k, 150 * k), new Vector2(c + 54 * k, 150 * k), new Vector2(c + 54 * k, 80 * k), new Vector2(c, 24 * k), new Vector2(c - 54 * k, 80 * k) };
            Shape(px, s, s, (x, y) => Convex(x, y, Reverse(shield)), L, D, 24 * k, 150 * k, 5 * k, 0.4f, Space);
            int chevrons = Mathf.Min(rank, 3);
            for (int i = 0; i < chevrons; i++)
            {
                float y0 = (60 + i * 22) * k;
                Fill(px, s, s, (x, y) => Mathf.Min(Segment(x, y, c - 30 * k, y0 + 16 * k, c, y0, 6 * k), Segment(x, y, c, y0, c + 30 * k, y0 + 16 * k, 6 * k)), new Color(1f, 1f, 1f, 0.9f));
            }

            if (rank >= 4)
            {
                Shape(px, s, s, (x, y) => Convex(x, y, Reverse(new[] { new Vector2(c, 168 * k), new Vector2(c + 18 * k, 146 * k), new Vector2(c, 124 * k), new Vector2(c - 18 * k, 146 * k) })),
                    Color.white, L, 124 * k, 168 * k, 3 * k, 0.5f, Space);
            }

            if (rank == 7)
            {
                // alien eyes on the shield
                Fill(px, s, s, (x, y) => Mathf.Min(Circle(x, y, c - 18 * k, 128 * k, 9 * k), Circle(x, y, c + 18 * k, 128 * k, 9 * k)), Space);
            }

            return px;
        }

        private static Color[] Radar(int s)
        {
            var px = new Color[s * s];
            float c = s * 0.5f;
            Fill(px, s, s, (x, y) => Circle(x, y, c, c, s * 0.46f), new Color(0.02f, 0.12f, 0.2f, 0.85f));
            for (int i = 1; i <= 3; i++)
            {
                float r = s * 0.46f * i / 3f;
                Fill(px, s, s, (x, y) => Mathf.Abs(Circle(x, y, c, c, r)) - 1.2f, new Color(0.3f, 0.86f, 1f, 0.5f));
            }

            Fill(px, s, s, (x, y) => Mathf.Min(Segment(x, y, c, c - s * 0.46f, c, c + s * 0.46f, 0.8f), Segment(x, y, c - s * 0.46f, c, c + s * 0.46f, c, 0.8f)), new Color(0.3f, 0.86f, 1f, 0.35f));
            Fill(px, s, s, (x, y) => Mathf.Abs(Circle(x, y, c, c, s * 0.47f)) - 2.5f, Holo);
            return px;
        }

        private static Color[] RadarSweep(int s)
        {
            var px = new Color[s * s];
            float c = s * 0.5f, R = s * 0.46f;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float dx = x + 0.5f - c, dy = y + 0.5f - c, d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d > R) continue;
                    float a = Mathf.Repeat(Mathf.Atan2(dy, dx) / (Mathf.PI * 2f), 1f);
                    float wedge = a < 0.18f ? 1f - a / 0.18f : 0f;
                    px[y * s + x] = new Color(0.45f, 1f, 0.6f, wedge * 0.55f * Cover(d - R));
                }
            }

            return px;
        }
    }
}
