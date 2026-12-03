using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AlienDefense.EditorTools
{
    /// <summary>Paints the Tower Collection card art ("Alien Tech Display Case") into
    /// Art/Sprite/MainMenu/Defense/Card: chamfered metal frame + light strip, display panel, inner / outer glow,
    /// blueprint grid, hex field, holographic ring, scan line, info strip, badges, sparkles and the missing glyphs
    /// (lock, calendar, engineer, campaign, void / plasma / poison). White or neutral art tinted at runtime by
    /// TowerCardVisualConfig. Power-of-two sizes so Android compresses them (ASTC). Placeholder quality art: replace
    /// any file by a hand-made one with the same name and import settings.</summary>
    public static class TowerCardSpritePainter
    {
        public const string Folder = "Assets/_Game/Art/Sprite/MainMenu/Defense/Card";

        // Frame geometry in the 256 px textures (the card is ~240 x 328 UI units, so 1 px ~ 1 unit).
        private const int Big = 256;
        private const float Chamfer = 34f;
        private const float FrameBand = 12f;

        public static void PaintAll()
        {
            EnsureFolder(Folder);
            Paint("card_frame", Big, Big, FrameMetal, new Vector4(52, 52, 52, 52));
            Paint("card_frame_light", Big, Big, FrameLight, new Vector4(52, 52, 52, 52));
            Paint("card_panel", Big, Big, Panel, new Vector4(46, 46, 46, 46));
            Paint("card_inner_glow", Big, Big, InnerGlow, new Vector4(60, 60, 60, 60));
            Paint("card_outer_glow", Big, Big, OuterGlow, new Vector4(70, 70, 70, 70));
            Paint("card_strip", 128, 128, Strip, new Vector4(24, 24, 24, 24));
            Paint("blueprint_grid", 64, 64, Grid, Vector4.zero, wrap: true);
            Paint("hex_field", Big, Big, HexField, Vector4.zero);
            Paint("event_pattern", Big, Big, EventPattern, Vector4.zero);
            Paint("radial_glow", 128, 128, Radial, Vector4.zero);
            Paint("holo_ring", Big, Big, HoloRing, Vector4.zero);
            Paint("scan_line", 64, 32, ScanLine, Vector4.zero);
            Paint("level_badge", 128, 64, LevelBadge, new Vector4(26, 16, 26, 16));
            Paint("pill_badge", 128, 64, Pill, new Vector4(30, 30, 30, 30));
            Paint("hex_badge", 128, 128, HexBadge, Vector4.zero);
            Paint("circle_badge", 128, 128, CircleBadge, Vector4.zero);
            Paint("circle_glow", 128, 128, CircleGlow, Vector4.zero);
            Paint("corner_bracket", 64, 64, Corner, Vector4.zero);
            Paint("circuit_line", 64, 256, Circuit, Vector4.zero);
            Paint("sparkle", 64, 64, Sparkle, Vector4.zero);
            Paint("icon_lock", 128, 128, (x, y, w, h) => Glyph(LockShape(x / w, y / h), 1f / w), Vector4.zero);
            Paint("icon_calendar", 128, 128, (x, y, w, h) => Glyph(CalendarShape(x / w, y / h), 1f / w), Vector4.zero);
            Paint("icon_engineer", 128, 128, (x, y, w, h) => Glyph(WrenchShape(x / w, y / h), 1f / w), Vector4.zero);
            Paint("icon_campaign", 128, 128, (x, y, w, h) => Glyph(StarShape(x / w, y / h), 1f / w), Vector4.zero);
            Paint("icon_void", 128, 128, (x, y, w, h) => ColorGlyph(SwirlShape(x / w, y / h), 1f / w, Hex(0xC27CFF), Hex(0x5A1F9E), x / w, y / h), Vector4.zero);
            Paint("icon_plasma", 128, 128, (x, y, w, h) => ColorGlyph(OrbShape(x / w, y / h), 1f / w, Hex(0x8FF4FF), Hex(0x7A3CF0), x / w, y / h), Vector4.zero);
            Paint("icon_poison", 128, 128, (x, y, w, h) => ColorGlyph(DropShape(x / w, y / h), 1f / w, Hex(0x9CFF5E), Hex(0x2E8F1E), x / w, y / h), Vector4.zero);
            AssetDatabase.SaveAssets();
        }

        public static Sprite Load(string name)
        {
            return AssetDatabase.LoadAssetAtPath<Sprite>($"{Folder}/{name}.png");
        }

        // ------------------------------------------------------------------ shapes (pixel space)

        /// <summary>Signed distance to a box with 45 degree cut corners, centred in a w x h texture, inset by margin.</summary>
        private static float ChamferBox(float x, float y, float w, float h, float margin, float chamfer)
        {
            float px = Mathf.Abs(x - w * 0.5f);
            float py = Mathf.Abs(y - h * 0.5f);
            float hx = w * 0.5f - margin;
            float hy = h * 0.5f - margin;
            float box = Mathf.Max(px - hx, py - hy);
            float cut = (px + py - (hx + hy - chamfer)) * 0.70710678f;
            return Mathf.Max(box, cut);
        }

        private static float Cover(float d, float soft = 1f) => Mathf.Clamp01(0.5f - d / soft);

        private static Color FrameMetal(float x, float y, float w, float h)
        {
            float d = ChamferBox(x, y, w, h, 1f, Chamfer);
            float inner = d + FrameBand; // >0 inside the band
            float a = Cover(d) * Cover(-inner);
            if (a <= 0f)
            {
                return Color.clear;
            }

            float t = y / h;
            float metal = Mathf.Lerp(0.62f, 0.95f, t);
            float across = Mathf.Clamp01(-d / FrameBand); // 0 outer edge .. 1 inner edge
            metal *= Mathf.Lerp(1.05f, 0.78f, across);
            metal = Mathf.Lerp(metal, 1f, Cover(Mathf.Abs(d + 1.5f) - 1f) * 0.6f);       // bright outer rim
            metal = Mathf.Lerp(metal, 0.35f, Cover(Mathf.Abs(inner + 1.5f) - 1.2f) * 0.8f); // dark inner bevel
            float notch = Mathf.Abs(((x + y) % 18f) - 9f) < 1f && across > 0.3f && across < 0.7f ? 0.88f : 1f; // machined grooves
            metal *= notch;
            return new Color(metal, metal, metal, a);
        }

        private static Color FrameLight(float x, float y, float w, float h)
        {
            float d = ChamferBox(x, y, w, h, 1f, Chamfer);
            float line = Mathf.Abs(d + FrameBand * 0.5f) - 1.4f;
            float a = Cover(line, 1.2f);
            float glow = Mathf.Exp(-Mathf.Pow((d + FrameBand * 0.5f) / 3.5f, 2f)) * 0.35f;
            float px = Mathf.Abs(x - w * 0.5f) / (w * 0.5f);
            float py = Mathf.Abs(y - h * 0.5f) / (h * 0.5f);
            // Strong on the chamfers and the top / bottom middle, faint elsewhere (light strips, not a full neon box).
            float onChamfer = px + py > 1.55f ? 1f : 0f;
            float onTopBottom = py > 0.85f && px < 0.35f ? 1f : 0f;
            float strength = Mathf.Max(0.22f, Mathf.Max(onChamfer, onTopBottom));
            float alpha = Mathf.Clamp01((a + glow) * strength);
            return new Color(1f, 1f, 1f, alpha);
        }

        private static Color Panel(float x, float y, float w, float h)
        {
            float d = ChamferBox(x, y, w, h, 2f, Chamfer - 4f);
            float a = Cover(d);
            if (a <= 0f)
            {
                return Color.clear;
            }

            float t = y / h;
            float v = Mathf.Lerp(0.72f, 1f, t);
            float r = new Vector2(x / w - 0.5f, y / h - 0.55f).magnitude;
            v *= Mathf.Lerp(1.08f, 0.82f, Mathf.Clamp01(r * 1.6f));
            v = Mathf.Min(v, 1f);
            return new Color(v, v, v, a);
        }

        private static Color InnerGlow(float x, float y, float w, float h)
        {
            float d = ChamferBox(x, y, w, h, 2f, Chamfer - 4f);
            if (d > 0f)
            {
                return Color.clear;
            }

            float k = Mathf.Clamp01(1f + d / 34f);
            return new Color(1f, 1f, 1f, k * k * Cover(d));
        }

        private static Color OuterGlow(float x, float y, float w, float h)
        {
            float d = ChamferBox(x, y, w, h, 26f, Chamfer);
            float a = d > 0f ? Mathf.Pow(Mathf.Clamp01(1f - d / 25f), 2f) : Mathf.Clamp01(1f + d / 6f) * 0.9f;
            return new Color(1f, 1f, 1f, a);
        }

        private static Color Strip(float x, float y, float w, float h)
        {
            // Bottom corners cut, top edge straight with a light line.
            float px = Mathf.Abs(x - w * 0.5f);
            float hx = w * 0.5f - 1f;
            float box = Mathf.Max(px - hx, Mathf.Max(1f - y, y - (h - 1f)));
            float cut = (px - y - (hx - 18f)) * 0.70710678f; // bottom corners cut (y = 0 is the bottom row)
            float d = Mathf.Max(box, cut);
            float a = Cover(d);
            float v = Mathf.Lerp(0.8f, 1f, y / h);
            v = Mathf.Lerp(v, 1.6f, Cover(Mathf.Abs(y - (h - 3f)) - 1.2f) * 0.6f);
            return new Color(Mathf.Min(v, 1f), Mathf.Min(v, 1f), Mathf.Min(v, 1f), a);
        }

        private static Color Grid(float x, float y, float w, float h)
        {
            float gx = Mathf.Min(x % 16f, 16f - x % 16f);
            float gy = Mathf.Min(y % 16f, 16f - y % 16f);
            float minor = Cover(Mathf.Min(gx, gy) - 0.4f) * 0.45f;
            float majorX = Mathf.Min(x, w - x);
            float majorY = Mathf.Min(y, h - y);
            float major = Cover(Mathf.Min(majorX, majorY) - 0.8f);
            return new Color(1f, 1f, 1f, Mathf.Max(minor, major));
        }

        private static Color HexField(float x, float y, float w, float h)
        {
            Vector2 p = new Vector2(x, y) / 22f;
            // Hex lattice distance (pointy top).
            Vector2 a = new Vector2(p.x, p.y);
            Vector2 r = new Vector2(1f, 1.7320508f);
            Vector2 hr = r * 0.5f;
            Vector2 ga = Mod(a, r) - hr;
            Vector2 gb = Mod(a - hr, r) - hr;
            Vector2 g = ga.sqrMagnitude < gb.sqrMagnitude ? ga : gb;
            float hexDist = Mathf.Max(Mathf.Abs(g.x) * 0.8660254f + Mathf.Abs(g.y) * 0.5f, Mathf.Abs(g.y));
            float edge = Cover((Mathf.Abs(hexDist - 0.5f) - 0.03f) * 22f);
            float fade = Mathf.Clamp01(1f - new Vector2(x / w - 0.5f, y / h - 0.5f).magnitude * 2f);
            return new Color(1f, 1f, 1f, edge * fade * fade);
        }

        private static Color EventPattern(float x, float y, float w, float h)
        {
            float stripe = Mathf.Abs(((x + y) % 28f) - 14f);
            float s = Cover(stripe - 3f, 2f) * 0.5f;
            float star = 0f;
            for (int i = 0; i < 9; i++)
            {
                float sx = (i * 73 % 256) + 10f;
                float sy = (i * 151 % 256) + 6f;
                float dd = new Vector2(x - sx, y - sy).magnitude;
                star = Mathf.Max(star, Cover(dd - 1.6f));
            }

            return new Color(1f, 1f, 1f, Mathf.Max(s, star));
        }

        private static Color Radial(float x, float y, float w, float h)
        {
            float r = new Vector2(x / w - 0.5f, y / h - 0.5f).magnitude * 2f;
            float a = Mathf.Clamp01(1f - r);
            return new Color(1f, 1f, 1f, a * a);
        }

        private static Color HoloRing(float x, float y, float w, float h)
        {
            Vector2 p = new Vector2(x / w - 0.5f, y / h - 0.5f) * 2f;
            float r = p.magnitude;
            float angle = Mathf.Atan2(p.y, p.x);
            float dashes = Mathf.Repeat(angle / (Mathf.PI * 2f) * 28f, 1f) < 0.62f ? 1f : 0f;
            float px = 2f / w;
            float outer = Cover((Mathf.Abs(r - 0.9f) - 0.035f) / px) * dashes;
            float inner = Cover((Mathf.Abs(r - 0.68f) - 0.012f) / px) * 0.8f;
            float ticks = Mathf.Repeat(angle / (Mathf.PI * 2f) * 8f, 1f) < 0.05f ? Cover((Mathf.Abs(r - 0.79f) - 0.08f) / px) : 0f;
            float fill = r < 0.9f ? Mathf.Lerp(0.18f, 0.02f, r / 0.9f) : 0f;
            return new Color(1f, 1f, 1f, Mathf.Clamp01(Mathf.Max(Mathf.Max(outer, inner), ticks) + fill));
        }

        private static Color ScanLine(float x, float y, float w, float h)
        {
            float v = y / h - 0.5f;
            float a = Mathf.Exp(-v * v / 0.012f);
            float edge = Mathf.Clamp01(Mathf.Min(x, w - x) / 10f);
            return new Color(1f, 1f, 1f, a * edge);
        }

        private static Color LevelBadge(float x, float y, float w, float h)
        {
            float d = ChamferBox(x, y, w, h, 1f, 16f);
            float a = Cover(d);
            if (a <= 0f)
            {
                return Color.clear;
            }

            float v = Mathf.Lerp(0.7f, 1f, y / h);
            v = Mathf.Lerp(v, 0.35f, Cover(Mathf.Abs(d + 2.5f) - 1.5f));
            return new Color(v, v, v, a);
        }

        private static Color Pill(float x, float y, float w, float h)
        {
            float r = h * 0.5f - 1f;
            float px = Mathf.Max(Mathf.Abs(x - w * 0.5f) - (w * 0.5f - 1f - r), 0f);
            float py = y - h * 0.5f;
            float d = Mathf.Sqrt(px * px + py * py) - r;
            float a = Cover(d);
            float v = Mathf.Lerp(0.78f, 1f, y / h);
            v = Mathf.Lerp(v, 1f, Cover(Mathf.Abs(y - h * 0.78f) - 2f) * 0.35f);
            return new Color(v, v, v, a);
        }

        private static Color HexBadge(float x, float y, float w, float h)
        {
            Vector2 p = new Vector2(x - w * 0.5f, y - h * 0.5f);
            float hex = Mathf.Max(Mathf.Abs(p.y) * 0.8660254f + Mathf.Abs(p.x) * 0.5f, Mathf.Abs(p.y)) - 58f;
            float a = Cover(hex);
            if (a <= 0f)
            {
                return Color.clear;
            }

            bool band = hex > -10f;
            if (band)
            {
                float m = Mathf.Lerp(0.55f, 0.95f, y / h);
                m = Mathf.Lerp(m, 1f, Cover(Mathf.Abs(hex + 1.5f) - 1f) * 0.5f);
                return new Color(m, m, m * 1.04f, a);
            }

            Color navy = Color.Lerp(Hex(0x0A1630), Hex(0x14305A), y / h);
            navy = Color.Lerp(navy, Hex(0x02060F), Cover(Mathf.Abs(hex + 11f) - 1.2f));
            navy.a = a;
            return navy;
        }

        private static Color CircleBadge(float x, float y, float w, float h)
        {
            float r = new Vector2(x - w * 0.5f, y - h * 0.5f).magnitude;
            float d = r - 60f;
            float a = Cover(d);
            if (a <= 0f)
            {
                return Color.clear;
            }

            if (r > 49f)
            {
                float m = Mathf.Lerp(0.5f, 0.95f, y / h);
                m = Mathf.Lerp(m, 1f, Cover(Mathf.Abs(r - 59f) - 1f) * 0.5f);
                m = Mathf.Lerp(m, 0.3f, Cover(Mathf.Abs(r - 50f) - 1.2f) * 0.7f);
                return new Color(m, m, m * 1.05f, a);
            }

            Color navy = Color.Lerp(Hex(0x081428), Hex(0x13284A), y / h);
            navy.a = a;
            return navy;
        }

        private static Color CircleGlow(float x, float y, float w, float h)
        {
            float r = new Vector2(x - w * 0.5f, y - h * 0.5f).magnitude / 49f;
            if (r > 1f)
            {
                return Color.clear;
            }

            float a = Mathf.Lerp(0.85f, 0.15f, r) * Cover((r - 1f) * 49f);
            return new Color(1f, 1f, 1f, a);
        }

        private static Color Corner(float x, float y, float w, float h)
        {
            // L bracket in the top-left corner with a small chevron (rotated per corner at runtime).
            float t = 5f;
            float horizontal = Mathf.Max(Mathf.Abs(y - (h - 6f)) - t * 0.5f, Mathf.Max(4f - x, x - 44f));
            float vertical = Mathf.Max(Mathf.Abs(x - 6f) - t * 0.5f, Mathf.Max((h - 44f) - y, y - (h - 4f)));
            float chevron = Mathf.Max(Mathf.Abs((x - 18f) - ((h - 18f) - y)) - 2f, Mathf.Max(14f - x, x - 30f));
            float d = Mathf.Min(Mathf.Min(horizontal, vertical), chevron);
            return new Color(1f, 1f, 1f, Cover(d));
        }

        private static Color Circuit(float x, float y, float w, float h)
        {
            // Two traces with right-angle steps and round nodes (alien circuitry, very faint at runtime).
            float a = 0f;
            float t1 = y < 90f ? Mathf.Abs(x - 18f) : y < 110f ? Mathf.Abs(x - 18f - (y - 90f)) : Mathf.Abs(x - 38f);
            a = Mathf.Max(a, Cover(t1 - 1.2f));
            float t2 = y > 170f ? Mathf.Abs(x - 46f) : y > 150f ? Mathf.Abs(x - 46f + (170f - y)) : Mathf.Abs(x - 26f);
            a = Mathf.Max(a, Cover(t2 - 1.2f) * (y > 40f ? 1f : 0f));
            float[] nodesY = { 20f, 120f, 200f, 240f };
            float[] nodesX = { 18f, 38f, 46f, 46f };
            for (int i = 0; i < nodesY.Length; i++)
            {
                float dd = new Vector2(x - nodesX[i], y - nodesY[i]).magnitude;
                a = Mathf.Max(a, Cover(dd - 4f));
            }

            return new Color(1f, 1f, 1f, a);
        }

        private static Color Sparkle(float x, float y, float w, float h)
        {
            Vector2 p = new Vector2(x / w - 0.5f, y / h - 0.5f) * 2f;
            float star = Mathf.Abs(p.x) * Mathf.Abs(p.y) * 18f + Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y)) * 0.9f;
            float a = Mathf.Clamp01(1f - star);
            float core = Mathf.Clamp01(1f - p.magnitude * 3f);
            return new Color(1f, 1f, 1f, Mathf.Clamp01(a + core));
        }

        // ------------------------------------------------------------------ glyphs (uv 0..1, distance in uv)

        private static Color Glyph(float d, float px)
        {
            return new Color(1f, 1f, 1f, Cover(d / px));
        }

        private static Color ColorGlyph(float d, float px, Color light, Color dark, float u, float v)
        {
            float a = Cover(d / px);
            if (a <= 0f)
            {
                return Color.clear;
            }

            Color c = Color.Lerp(dark, light, Mathf.Clamp01(v * 0.9f + 0.1f));
            c = Color.Lerp(c, Color.Lerp(dark, Color.black, 0.5f), Cover((Mathf.Abs(d) - 0.025f) / px) * (d > -0.03f ? 1f : 0f));
            c.a = a;
            return c;
        }

        private static float Box(float u, float v, float cx, float cy, float hx, float hy)
        {
            return Mathf.Max(Mathf.Abs(u - cx) - hx, Mathf.Abs(v - cy) - hy);
        }

        private static float LockShape(float u, float v)
        {
            float body = Box(u, v, 0.5f, 0.36f, 0.3f, 0.22f) - 0.03f;
            float r = new Vector2(u - 0.5f, v - 0.6f).magnitude;
            float shackle = Mathf.Max(Mathf.Abs(r - 0.17f) - 0.055f, 0.58f - v);
            float legs = Mathf.Min(Box(u, v, 0.33f, 0.6f, 0.055f, 0.05f), Box(u, v, 0.67f, 0.6f, 0.055f, 0.05f));
            float hole = Mathf.Min(new Vector2(u - 0.5f, v - 0.4f).magnitude - 0.06f, Box(u, v, 0.5f, 0.31f, 0.025f, 0.07f));
            return Mathf.Max(Mathf.Min(Mathf.Min(body, shackle), legs), -hole);
        }

        private static float CalendarShape(float u, float v)
        {
            float body = Box(u, v, 0.5f, 0.45f, 0.34f, 0.3f) - 0.04f;
            float inside = Box(u, v, 0.5f, 0.4f, 0.27f, 0.2f);
            float rings = Mathf.Min(Box(u, v, 0.33f, 0.8f, 0.04f, 0.09f), Box(u, v, 0.67f, 0.8f, 0.04f, 0.09f));
            float cells = 1f;
            for (int i = 0; i < 3; i++)
            {
                for (int j = 0; j < 2; j++)
                {
                    cells = Mathf.Min(cells, Box(u, v, 0.34f + i * 0.16f, 0.46f - j * 0.15f, 0.045f, 0.045f));
                }
            }

            return Mathf.Min(Mathf.Min(Mathf.Max(body, -inside), rings), cells);
        }

        private static float WrenchShape(float u, float v)
        {
            Vector2 p = new Vector2(u - 0.5f, v - 0.5f);
            float c = 0.70710678f;
            Vector2 q = new Vector2(p.x * c + p.y * c, -p.x * c + p.y * c); // rotate 45 degrees
            float handle = Mathf.Max(Mathf.Abs(q.y) - 0.07f, Mathf.Abs(q.x + 0.05f) - 0.3f);
            float head = new Vector2(q.x - 0.28f, q.y).magnitude - 0.16f;
            float jaw = Mathf.Max(Mathf.Abs(q.y) - 0.065f, -(q.x - 0.3f));
            float tail = new Vector2(q.x + 0.34f, q.y).magnitude - 0.1f;
            return Mathf.Min(Mathf.Min(handle, Mathf.Max(head, -jaw)), tail);
        }

        private static float StarShape(float u, float v)
        {
            Vector2 p = new Vector2(u - 0.5f, v - 0.48f);
            float angle = Mathf.Atan2(p.x, p.y);
            float sector = Mathf.PI * 2f / 5f;
            float a = Mathf.Repeat(angle + sector * 0.5f, sector) - sector * 0.5f;
            float r = p.magnitude;
            float edge = Mathf.Lerp(0.4f, 0.17f, Mathf.Abs(a) / (sector * 0.5f));
            return (r - edge) * 0.7f;
        }

        private static float SwirlShape(float u, float v)
        {
            Vector2 p = new Vector2(u - 0.5f, v - 0.5f);
            float r = p.magnitude;
            float angle = Mathf.Atan2(p.y, p.x);
            float spiral = Mathf.Repeat(r * 9f - angle / (Mathf.PI * 2f) * 2f, 1f);
            float arms = (Mathf.Abs(spiral - 0.5f) - 0.2f) / 9f;
            float disc = r - 0.4f;
            float core = r - 0.08f;
            return Mathf.Min(Mathf.Max(arms, disc), core);
        }

        private static float OrbShape(float u, float v)
        {
            Vector2 p = new Vector2(u - 0.5f, v - 0.5f);
            float orb = p.magnitude - 0.22f;
            float ring = Mathf.Abs(new Vector2(p.x, p.y * 2.6f).magnitude - 0.38f) - 0.035f;
            return Mathf.Min(orb, ring);
        }

        private static float DropShape(float u, float v)
        {
            Vector2 p = new Vector2(u - 0.5f, v - 0.42f);
            float round = p.magnitude - 0.25f;
            float tip = Mathf.Max(Mathf.Abs(p.x) - (0.62f - v) * 0.62f, v - 0.86f);
            tip = Mathf.Max(tip, 0.4f - v);
            return Mathf.Min(round, tip);
        }

        // ------------------------------------------------------------------ io

        private static void Paint(string name, int w, int h, Func<float, float, float, float, Color> pixel, Vector4 border, bool wrap = false)
        {
            var pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    pixels[y * w + x] = pixel(x + 0.5f, y + 0.5f, w, h);
                }
            }

            string path = $"{Folder}/{name}.png";
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false);
            texture.SetPixels(pixels);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.spriteBorder = border;
            importer.wrapMode = wrap ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect; // sliced / tiled images need full-rect meshes
            importer.SetTextureSettings(settings);
            TextureImporterPlatformSettings android = importer.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.format = TextureImporterFormat.ASTC_4x4;
            android.maxTextureSize = Mathf.Max(w, h);
            android.compressionQuality = 100;
            importer.SetPlatformTextureSettings(android);
            importer.SaveAndReimport();
        }

        private static Vector2 Mod(Vector2 a, Vector2 m)
        {
            return new Vector2(a.x - m.x * Mathf.Floor(a.x / m.x), a.y - m.y * Mathf.Floor(a.y / m.y));
        }

        private static Color Hex(int rgb)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
