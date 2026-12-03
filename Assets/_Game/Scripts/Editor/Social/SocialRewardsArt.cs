using System;
using AlienDefense.EditorTools.Galactic;
using UnityEditor;
using UnityEngine;
using static AlienDefense.EditorTools.Galactic.GalacticUiArt;

namespace AlienDefense.EditorTools.Social
{
    /// <summary>Social Phase 3 art, painted with the project's cartoon SDF painter into Art/UI/Galactic (no external, generated or
    /// emoji art): eight avatar frames by rarity (Frame_f_*), the title plate, the energy gift chest (bronze chest + cyan bolt),
    /// the bolt icon, a pin, a padlock and the emblems of the five new achievement groups (golden winged hexagon badges).
    /// Frames are 256 px with the avatar hole 124 px wide in the middle: an overlay is FrameScale x the avatar size.</summary>
    public static class SocialRewardsArt
    {
        public const float FrameScale = 256f / 124f;
        private const int F = 256;

        public static readonly string[] FrameIds = { "f_basic", "f_bronze", "f_silver", "f_alliance", "f_gold", "f_giver", "f_champion", "f_nebula" };

        public static readonly (string group, string sprite)[] NewEmblems =
        {
            ("earth_defender", "Emb_EarthDefender"), ("elite_commander", "Emb_EliteCommander"), ("galactic_warrior", "Emb_GalacticWarrior"),
            ("social_commander", "Emb_SocialCommander"), ("generous_commander", "Emb_GenerousCommander"),
        };

        [MenuItem("AlienDefense/Social/UI 4. Paint Phase 3 Art (frames, gifts, emblems)")]
        public static void PaintMenu() => Debug.Log(PaintAll());

        public static string PaintAll()
        {
            GalacticDataSetup.EnsureFolder(Folder);
            foreach (string id in FrameIds) GalacticUiArt.Save("Frame_" + id, Frame(id), F, F, Vector4.zero);
            GalacticUiArt.Save("Soc_TitlePlate", TitlePlate(), 256, 72, new Vector4(36, 0, 36, 0));
            GalacticUiArt.Save("Soc_GiftChest", GiftChest(), F, F, Vector4.zero);
            GalacticUiArt.Save("Soc_Bolt", Bolt(128), 128, 128, Vector4.zero);
            GalacticUiArt.Save("Soc_Pin", Pin(96), 96, 96, Vector4.zero);
            GalacticUiArt.Save("Soc_Lock", Padlock(96), 96, 96, Vector4.zero);
            GalacticUiArt.Save("Soc_Chip", Chip(true), 160, 64, new Vector4(30, 0, 30, 0));
            GalacticUiArt.Save("Soc_ChipIdle", Chip(false), 160, 64, new Vector4(30, 0, 30, 0));
            GalacticUiArt.Save("Emb_EarthDefender", Emblem(EarthGlyph), F, F, Vector4.zero);
            GalacticUiArt.Save("Emb_EliteCommander", Emblem(ChevronGlyph), F, F, Vector4.zero);
            GalacticUiArt.Save("Emb_GalacticWarrior", Emblem(SwordsGlyph), F, F, Vector4.zero);
            GalacticUiArt.Save("Emb_SocialCommander", Emblem(FriendsGlyph), F, F, Vector4.zero);
            GalacticUiArt.Save("Emb_GenerousCommander", Emblem(GiftGlyph), F, F, Vector4.zero);
            AssetDatabase.Refresh();
            return "[SocialRewardsArt] painted " + (FrameIds.Length + 12) + " Phase 3 sprites into " + Folder;
        }

        // ------------------------------------------------------------------ shapes

        private static float Ellipse(float x, float y, float cx, float cy, float rx, float ry, float angle = 0f)
        {
            float dx = x - cx, dy = y - cy;
            if (angle != 0f)
            {
                float a = angle * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
                float tx = dx * c + dy * s;
                dy = -dx * s + dy * c;
                dx = tx;
            }

            float px = dx / rx, py = dy / ry;
            return (Mathf.Sqrt(px * px + py * py) - 1f) * Mathf.Min(rx, ry);
        }

        /// <summary>Regular hexagon (pointy top) of circumradius r.</summary>
        private static float HexSd(float x, float y, float cx, float cy, float r)
        {
            float px = Mathf.Abs(x - cx), py = Mathf.Abs(y - cy);
            const float k = 0.8660254f;
            return Mathf.Max(px * k + py * 0.5f, py) - r * k;
        }

        private static float Diamond(float x, float y, float cx, float cy, float rx, float ry) =>
            (Mathf.Abs(x - cx) / rx + Mathf.Abs(y - cy) / ry - 1f) * Mathf.Min(rx, ry) * 0.7f;

        /// <summary>Zig-zag lightning bolt around (cx, cy), height ~2s.</summary>
        private static float BoltSd(float x, float y, float cx, float cy, float s)
        {
            float a = Segment(x, y, cx + 0.35f * s, cy + 1.0f * s, cx - 0.3f * s, cy - 0.05f * s, 0.2f * s);
            float b = Segment(x, y, cx - 0.3f * s, cy - 0.05f * s, cx + 0.3f * s, cy + 0.05f * s, 0.2f * s);
            float c = Segment(x, y, cx + 0.3f * s, cy + 0.05f * s, cx - 0.35f * s, cy - 1.0f * s, 0.2f * s);
            return Mathf.Min(a, Mathf.Min(b, c));
        }

        private static Func<float, float, float> Ring(float half, float width, float radius) =>
            (x, y) => Mathf.Max(Box(x, y, 128, 128, half, half, radius), -Box(x, y, 128, 128, half - width, half - width, Mathf.Max(4f, radius - width * 0.6f)));

        // ------------------------------------------------------------------ frames

        private static Color[] Frame(string id)
        {
            var px = new Color[F * F];
            Color light, dark;
            float width = 16f;
            switch (id)
            {
                case "f_bronze": light = Hex(0xFFD2A0); dark = Hex(0xA0521E); break;
                case "f_silver": light = Hex(0xFFFFFF); dark = Hex(0x8CA0BA); width = 17f; break;
                case "f_alliance": light = Hex(0xA8E4FF); dark = Hex(0x2A78D2); width = 17f; break;
                case "f_gold": light = Hex(0xFFF2A8); dark = Hex(0xD8820E); width = 18f; break;
                case "f_giver": light = Hex(0xE6B8FF); dark = Hex(0x8A3CD6); width = 18f; break;
                case "f_champion": light = Hex(0xFFF2A8); dark = Hex(0xD8820E); width = 19f; break;
                case "f_nebula": light = Hex(0xFFB0D2); dark = Hex(0xC8245A); width = 19f; break;
                default: light = Hex(0xD8E6F5); dark = Hex(0x5C7898); width = 12f; break;
            }

            // back ornaments (under the ring)
            if (id == "f_champion")
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    for (int f = 0; f < 3; f++)
                    {
                        float cx = 128 + side * (84 + f * 10), cy = 132 - f * 16, ang = side * (28 + f * 18);
                        Shape(px, F, F, (x, y) => Ellipse(x, y, cx, cy, 20, 46 - f * 6, ang), Hex(0xFFF6C8), Hex(0xE0A020), cy - 46, cy + 46, 4f, 0.25f);
                    }
                }
            }

            if (id == "f_nebula")
            {
                Fill(px, F, F, (x, y) => Circle(x, y, 128, 128, 112), new Color(1f, 0.35f, 0.6f, 0.18f));
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI / 4f + Mathf.PI / 8f, sx = 128 + Mathf.Cos(a) * 100, sy = 128 + Mathf.Sin(a) * 100;
                    Shape(px, F, F, (x, y) => Star(x, y, sx, sy, 20, 7), Hex(0xFFE0F0), Hex(0xFF5C9A), sy - 20, sy + 20, 3f, 0.2f);
                }
            }

            Shape(px, F, F, Ring(78f, width, 30f), light, dark, 50, 206, 5f, 0.35f);
            Fill(px, F, F, (x, y) => Mathf.Abs(Box(x, y, 128, 128, 78f - width * 0.5f, 78f - width * 0.5f, 26f)) - 1.4f, new Color(1f, 1f, 1f, 0.45f));

            // front ornaments
            if (id == "f_bronze" || id == "f_silver" || id == "f_gold")
            {
                Color rivet = id == "f_bronze" ? Hex(0xFFE6C4) : id == "f_silver" ? Hex(0xFFFFFF) : Hex(0xFFF8D0);
                foreach (Vector2 c in new[] { new Vector2(70, 70), new Vector2(186, 70), new Vector2(70, 186), new Vector2(186, 186) })
                {
                    Shape(px, F, F, (x, y) => Circle(x, y, c.x, c.y, 8), rivet, dark, c.y - 8, c.y + 8, 3f, 0.3f);
                }
            }

            if (id == "f_silver") Shape(px, F, F, (x, y) => Star(x, y, 128, 210, 18, 8), Color.white, Hex(0x9FB3CC), 192, 228, 4f, 0.3f);
            if (id == "f_alliance")
            {
                foreach (float sx in new[] { 74f, 182f }) Shape(px, F, F, (x, y) => Star(x, y, sx, 194, 22, 9), Hex(0xFFF2B0), Hex(0xF0A020), 172, 216, 4f, 0.3f);
                Shape(px, F, F, (x, y) => Circle(x, y, 128, 50, 14), Hex(0xC6FF6E), Hex(0x55B52E), 36, 64, 4f, 0.3f);
            }

            if (id == "f_gold" || id == "f_champion")
            {
                Shape(px, F, F, (x, y) => Diamond(x, y, 128, 208, 22, 26), Hex(0xE6B8FF), Hex(0x7A2BC4), 182, 234, 4f, 0.45f);
            }

            if (id == "f_champion")
            {
                foreach (float sx in new[] { 100f, 156f }) Shape(px, F, F, (x, y) => Star(x, y, sx, 216, 13, 5.5f), Hex(0xFFF6C8), Hex(0xE0A020), 203, 229, 3f, 0.3f);
                Shape(px, F, F, (x, y) => Box(x, y, 128, 48, 40, 12, 6), Hex(0x8CE8FF), Hex(0x2A78D2), 36, 60, 4f, 0.3f);
            }

            if (id == "f_giver")
            {
                Shape(px, F, F, (x, y) => Circle(x, y, 128, 50, 26), Hex(0x3A2A6A), Hex(0x1A1240), 24, 76, 4f, 0.1f);
                Shape(px, F, F, (x, y) => BoltSd(x, y, 128, 50, 20), Hex(0xC8FFFF), Hex(0x28C8FF), 30, 70, 2f, 0.3f);
            }

            if (id == "f_nebula")
            {
                for (int i = -1; i <= 1; i++)
                {
                    float sx = 128 + i * 30, sy = 212 + (i == 0 ? 10 : 0);
                    Shape(px, F, F, (x, y) => Star(x, y, sx, sy, i == 0 ? 22 : 15, i == 0 ? 9 : 6), Hex(0xFFF6C8), Hex(0xFF5C9A), sy - 22, sy + 22, 4f, 0.3f);
                }
            }

            return px;
        }

        private static Color[] TitlePlate()
        {
            const int w = 256, h = 72;
            var px = new Color[w * h];
            Shape(px, w, h, (x, y) => Box(x, y, 128, 36, 122, 30, 28), Color.white, Hex(0xB8C4D6), 6, 66, 4f, 0.45f);
            Fill(px, w, h, (x, y) => Mathf.Abs(Box(x, y, 128, 36, 114, 23, 22)) - 1.2f, new Color(1f, 1f, 1f, 0.7f));
            return px;
        }

        private static Color[] GiftChest()
        {
            var px = new Color[F * F];
            Fill(px, F, F, (x, y) => Circle(x, y, 128, 120, 112), new Color(0.3f, 0.9f, 1f, 0.16f));
            // body + lid
            Shape(px, F, F, (x, y) => Box(x, y, 128, 92, 96, 54, 14), Hex(0xD9894A), Hex(0x7A3E1C), 38, 146, 6f, 0.2f);
            Shape(px, F, F, (x, y) => Mathf.Max(Ellipse(x, y, 128, 150, 100, 56), 142 - y), Hex(0xE9A060), Hex(0x8A4A22), 142, 206, 6f, 0.35f);
            // metal bands
            foreach (float bx in new[] { 62f, 194f })
            {
                Shape(px, F, F, (x, y) => Mathf.Max(Box(x, y, bx, 120, 12, 86, 4), Mathf.Min(Box(x, y, 128, 92, 96, 54, 14), Mathf.Max(Ellipse(x, y, 128, 150, 100, 56), 142 - y))),
                    Hex(0xE8EEF6), Hex(0x7E8AA0), 34, 206, 4f, 0.3f);
            }

            Shape(px, F, F, (x, y) => Box(x, y, 128, 142, 100, 8, 4), Hex(0xE8EEF6), Hex(0x7E8AA0), 134, 150, 4f, 0.3f);
            // glowing bolt plate
            Fill(px, F, F, (x, y) => Circle(x, y, 128, 104, 44), new Color(0.35f, 0.95f, 1f, 0.35f));
            Shape(px, F, F, (x, y) => Circle(x, y, 128, 104, 34), Hex(0x2A4A7A), Hex(0x10203E), 70, 138, 5f, 0.15f);
            Shape(px, F, F, (x, y) => BoltSd(x, y, 128, 104, 26), Hex(0xE0FFFF), Hex(0x30D0FF), 78, 130, 3f, 0.4f);
            foreach (Vector3 s in new[] { new Vector3(44, 196, 12), new Vector3(214, 186, 9), new Vector3(228, 70, 8) })
            {
                Fill(px, F, F, (x, y) => Star(x, y, s.x, s.y, s.z, s.z * 0.35f), Hex(0xBFF8FF));
            }

            return px;
        }

        private static Color[] Bolt(int s)
        {
            var px = new Color[s * s];
            Fill(px, s, s, (x, y) => Circle(x, y, 64, 64, 56), new Color(0.35f, 0.95f, 1f, 0.22f));
            Shape(px, s, s, (x, y) => BoltSd(x, y, 64, 64, 44), Hex(0xFFF6A0), Hex(0xFFB020), 16, 112, 5f, 0.35f);
            return px;
        }

        private static Color[] Pin(int s)
        {
            var px = new Color[s * s];
            Shape(px, s, s, (x, y) => Segment(x, y, 48, 52, 30, 14, 4), Hex(0xD8E6F5), Hex(0x6A7E98), 10, 56, 3f, 0.2f);
            Shape(px, s, s, (x, y) => Circle(x, y, 54, 62, 22), Hex(0xFFE08A), Hex(0xD98A1E), 40, 84, 4f, 0.4f);
            return px;
        }

        private static Color[] Padlock(int s)
        {
            var px = new Color[s * s];
            Shape(px, s, s, (x, y) => Mathf.Max(Mathf.Abs(Circle(x, y, 48, 56, 20)) - 6f, 50 - y), Hex(0xD8E6F5), Hex(0x6A7E98), 48, 82, 4f, 0.2f);
            Shape(px, s, s, (x, y) => Box(x, y, 48, 38, 30, 24, 8), Hex(0xFFE08A), Hex(0xC07A18), 14, 62, 4f, 0.35f);
            Fill(px, s, s, (x, y) => Circle(x, y, 48, 40, 6), Hex(0x3A2A10));
            return px;
        }

        private static Color[] Chip(bool on)
        {
            const int w = 160, h = 64;
            var px = new Color[w * h];
            Shape(px, w, h, (x, y) => Box(x, y, 80, 32, 74, 26, 24), on ? Hex(0x9CF26E) : Hex(0x4E6890), on ? Hex(0x2E9C34) : Hex(0x22385A), 6, 58, 4f, on ? 0.35f : 0.15f);
            return px;
        }

        // ------------------------------------------------------------------ emblems (winged golden hexagon + glyph)

        private static Color[] Emblem(Action<Color[]> glyph)
        {
            var px = new Color[F * F];
            for (int side = -1; side <= 1; side += 2)
            {
                for (int f = 0; f < 3; f++)
                {
                    float cx = 128 + side * (70 + f * 16), cy = 150 - f * 20, ang = side * (40 + f * 16);
                    Shape(px, F, F, (x, y) => Ellipse(x, y, cx, cy, 18, 50 - f * 8, ang), Hex(0xFFF6C8), Hex(0xD89420), cy - 50, cy + 50, 4f, 0.25f);
                }
            }

            // ribbon
            Shape(px, F, F, (x, y) => Box(x, y, 128, 42, 70, 16, 6), Hex(0xFF6A7A), Hex(0xB0203A), 26, 58, 4f, 0.3f);
            Shape(px, F, F, (x, y) => HexSd(x, y, 128, 132, 84), Hex(0xFFF0A0), Hex(0xC8780C), 48, 216, 6f, 0.35f);
            Shape(px, F, F, (x, y) => HexSd(x, y, 128, 132, 64), Hex(0x2A4A8A), Hex(0x101E44), 64, 200, 0f, 0.1f);
            Fill(px, F, F, (x, y) => Mathf.Abs(HexSd(x, y, 128, 132, 64)) - 1.6f, new Color(1f, 1f, 1f, 0.5f));
            Fill(px, F, F, (x, y) => Star(x, y, 128, 226, 16, 6.5f), Hex(0xFFF6C8));
            glyph(px);
            return px;
        }

        private static void EarthGlyph(Color[] px)
        {
            Shape(px, F, F, (x, y) => Circle(x, y, 128, 132, 40), Hex(0x8FD8FF), Hex(0x2A6AD0), 92, 172, 4f, 0.3f);
            Fill(px, F, F, (x, y) => Mathf.Max(Circle(x, y, 128, 132, 37), Mathf.Min(Ellipse(x, y, 112, 146, 20, 12, 20), Ellipse(x, y, 144, 118, 18, 14, -30))), Hex(0x6ED85A));
            Shape(px, F, F, (x, y) => Mathf.Abs(Ellipse(x, y, 128, 132, 58, 18, -18)) - 3.5f, Hex(0xFFF2B0), Hex(0xE0A020), 110, 154, 2f, 0.2f);
        }

        private static void ChevronGlyph(Color[] px)
        {
            for (int i = 0; i < 3; i++)
            {
                float cy = 104 + i * 22;
                Shape(px, F, F, (x, y) => Mathf.Min(Segment(x, y, 98, cy + 14, 128, cy - 6, 7), Segment(x, y, 128, cy - 6, 158, cy + 14, 7)), Hex(0xFFF2B0), Hex(0xE0A020), cy - 14, cy + 22, 3f, 0.3f);
            }

            Shape(px, F, F, (x, y) => Star(x, y, 128, 172, 18, 7.5f), Hex(0xFFFFFF), Hex(0xBFE9FF), 154, 190, 3f, 0.3f);
        }

        private static void SwordsGlyph(Color[] px)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                float sx = side;
                Shape(px, F, F, (x, y) => Segment(x, y, 128 - sx * 40, 92, 128 + sx * 34, 170, 6), Hex(0xFFFFFF), Hex(0x9FB3CC), 88, 176, 3f, 0.3f);
                Shape(px, F, F, (x, y) => Segment(x, y, 128 - sx * 52, 104, 128 - sx * 26, 82, 5), Hex(0xFFE08A), Hex(0xD98A1E), 76, 110, 3f, 0.3f);
            }

            Shape(px, F, F, (x, y) => BoltSd(x, y, 128, 132, 16), Hex(0xE0FFFF), Hex(0x30D0FF), 112, 152, 2f, 0.3f);
        }

        private static void FriendsGlyph(Color[] px)
        {
            for (int i = 0; i < 2; i++)
            {
                float cx = i == 0 ? 146 : 112, cy = i == 0 ? 140 : 126, k = i == 0 ? 0.8f : 1f;
                Color light = i == 0 ? Hex(0x9FF3FF) : Hex(0xC6FF6E), dark = i == 0 ? Hex(0x2C9BE0) : Hex(0x55B52E);
                Shape(px, F, F, (x, y) => Ellipse(x, y, cx, cy, 26 * k, 30 * k), light, dark, cy - 30 * k, cy + 30 * k, 4f, 0.35f);
                for (int e = -1; e <= 1; e += 2)
                {
                    float ex = cx + e * 10 * k, ey = cy + 2 * k;
                    Fill(px, F, F, (x, y) => Ellipse(x, y, ex, ey, 6 * k, 10 * k, -e * 22), Hex(0x0A1022));
                }
            }
        }

        private static void GiftGlyph(Color[] px)
        {
            Shape(px, F, F, (x, y) => Box(x, y, 128, 118, 40, 28, 8), Hex(0xD9894A), Hex(0x7A3E1C), 90, 146, 4f, 0.25f);
            Shape(px, F, F, (x, y) => Box(x, y, 128, 152, 44, 10, 6), Hex(0xE9A060), Hex(0x8A4A22), 142, 162, 4f, 0.3f);
            Shape(px, F, F, (x, y) => BoltSd(x, y, 128, 118, 14), Hex(0xE0FFFF), Hex(0x30D0FF), 100, 136, 2f, 0.3f);
        }
    }
}
