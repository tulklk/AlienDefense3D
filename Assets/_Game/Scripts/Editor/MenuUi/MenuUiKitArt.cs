using System.IO;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.EditorTools.MenuUi
{
    /// <summary>Paints the shared "Alien Sci-Fi" UI kit used by every redesigned main-menu screen (popups, item
    /// cards, rewards, deals): layered rounded panels with a cyan rim, glossy 3D buttons with a bottom lip, glossy
    /// headers, rarity card frames, a currency capsule, a round close button and a shine strip. Everything is drawn
    /// with signed-distance rounded rectangles (anti-aliased), saved as 9-sliced sprites into Art/UI/Kit, so all
    /// screens share the same few textures (one atlas-friendly set, no per-screen art). Re-runnable: overwrites.</summary>
    public static class MenuUiKitArt
    {
        public const string Folder = "Assets/_Game/Art/UI/Kit";

        // design tokens (sRGB) - shared with the runtime palette in MenuUiPalette
        public static readonly Color Navy = Hex(0x0A1838), DeepBlue = Hex(0x14317A), RoyalBlue = Hex(0x1F55C4), Cyan = Hex(0x4FE0FF);
        public static readonly Color AlienGreen = Hex(0x48D45A), Gold = Hex(0xFFC93C), Orange = Hex(0xFF8A1F), Purple = Hex(0x8A3FE0);
        public static readonly Color Magenta = Hex(0xE04FC2), Red = Hex(0xE8393A), Gray = Hex(0x7C8799), Turquoise = Hex(0x2FD1C2);

        [MenuItem("AlienDefense/UI Kit/Paint Menu UI Kit Sprites")]
        public static void PaintAll()
        {
            EnsureFolder(Folder);
            // panels
            Save("Kit_Panel", Panel(256, 256, 54, Hex(0x2C66DA), Hex(0x1A409F), Cyan, 0.45f), 72);
            Save("Kit_PanelPurple", Panel(256, 256, 54, Hex(0x5A2BB0), Hex(0x3A1A82), Hex(0xC79BFF), 0.4f), 72);
            Save("Kit_PanelInset", Inset(256, 256, 40, Hex(0x2560CF), Hex(0x1B4AA8)), 56);
            Save("Kit_PanelInsetDark", Inset(256, 256, 40, Hex(0x14306F), Hex(0x0E2456)), 56);
            // headers / buttons (glossy, bottom lip)
            Save("Kit_Header_Orange", Glossy(256, 128, 40, Hex(0xFFB13A), Hex(0xF06A14), Hex(0x8C3205), 0), 52);
            Save("Kit_Header_Blue", Glossy(256, 128, 40, Hex(0x5AB8FF), Hex(0x2366E0), Hex(0x0E2C7A), 0), 52);
            Save("Kit_Header_Green", Glossy(256, 128, 40, Hex(0x7BEA6C), Hex(0x2FB047), Hex(0x0F5A22), 0), 52);
            Save("Kit_Header_Purple", Glossy(256, 128, 40, Hex(0xC07BFF), Hex(0x7A34D8), Hex(0x3A1176), 0), 52);
            Save("Kit_Button_Green", Glossy(256, 128, 40, Hex(0x8BF06A), Hex(0x2FB043), Hex(0x166B25), 12), 54);
            Save("Kit_Button_Gold", Glossy(256, 128, 40, Hex(0xFFE27A), Hex(0xF59A12), Hex(0x9A4C05), 12), 54);
            Save("Kit_Button_Blue", Glossy(256, 128, 40, Hex(0x6FCBFF), Hex(0x2C72E6), Hex(0x123C8C), 12), 54);
            Save("Kit_Button_Purple", Glossy(256, 128, 40, Hex(0xD18BFF), Hex(0x8840E0), Hex(0x441488), 12), 54);
            Save("Kit_Button_Gray", Glossy(256, 128, 40, Hex(0xB8C2D2), Hex(0x7C8799), Hex(0x3F4757), 12), 54);
            Save("Kit_Button_Red", Glossy(256, 128, 40, Hex(0xFF8A7A), Hex(0xE23A33), Hex(0x861714), 12), 54);
            Save("Kit_Tab_Active", Glossy(256, 128, 34, Hex(0x8BF06A), Hex(0x34B547), Hex(0x15652A), 6), 46);
            Save("Kit_Tab_Idle", Glossy(256, 128, 34, Hex(0x3E7FE8), Hex(0x2557BF), Hex(0x112F78), 6), 46);
            // rarity cards
            Save("Kit_Card_Common", Card(Hex(0x8AA4C8), Hex(0x4E6A96), Hex(0x2B4A80), Hex(0x1C335E)), 48);
            Save("Kit_Card_Uncommon", Card(Hex(0x7CF08C), Hex(0x25A64B), Hex(0x1F7A47), Hex(0x124A2E)), 48);
            Save("Kit_Card_Rare", Card(Hex(0x7FE6FF), Hex(0x1B9FD8), Hex(0x1C6CC0), Hex(0x10357A)), 48);
            Save("Kit_Card_Epic", Card(Hex(0xE3A0FF), Hex(0x9A3FE8), Hex(0x6A2BC0), Hex(0x341372)), 48);
            Save("Kit_Card_Legendary", Card(Hex(0xFFE58A), Hex(0xF2A21A), Hex(0xD07A12), Hex(0x7A3A08)), 48);
            Save("Kit_Card_Locked", Card(Hex(0x9AA3B2), Hex(0x5B6475), Hex(0x3C4352), Hex(0x262B36)), 48);
            Save("Kit_Card_Selected", Ring(256, 256, 44, 10, Hex(0xFFFFFF), Cyan), 56);
            // small parts
            Save("Kit_Capsule", Capsule(256, 96, Hex(0x081430), Hex(0x2B5CB8)), 46);
            Save("Kit_Badge", Badge(64), 0);
            Save("Kit_Close", CloseButton(128), 0);
            Save("Kit_Shine", Shine(128, 256), 0);
            Save("Kit_Glow", Glow(256, Cyan), 0);
            Save("Kit_GlowGold", Glow(256, Gold), 0);
            Save("Kit_Dot", Disc(32, Color.white), 0);
            Save("Kit_Connector", Glossy(64, 32, 14, Hex(0x6FCBFF), Hex(0x2C72E6), Hex(0x123C8C), 0), 16);
            Save("Kit_ConnectorDone", Glossy(64, 32, 14, Hex(0x8BF06A), Hex(0x2FB043), Hex(0x166B25), 0), 16);
            Save("Kit_Ribbon", Glossy(256, 96, 20, Hex(0xFF7A6E), Hex(0xD9342D), Hex(0x7A1110), 0), 30);
            Save("Kit_Vignette", Vignette(256), 0);
            // reward reveal FX (white, tinted at runtime)
            Save("Kit_Rays", Rays(256, 14), 0);
            Save("Kit_Sparkle", Sparkle(64), 0);
            Save("Kit_EnergyRing", EnergyRing(256, 28), 0);
            Save("Kit_Hex", HexOutline(128), 0);
            Save("Kit_Flash", Glow(256, Color.white), 0);
            AssetDatabase.Refresh();
            Debug.Log("[MenuUiKitArt] painted the menu UI kit into " + Folder);
        }

        // ------------------------------------------------------------------ painters

        private static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);

        private static float RoundRect(float px, float py, float cx, float cy, float hw, float hh, float r)
        {
            float qx = Mathf.Abs(px - cx) - hw + r, qy = Mathf.Abs(py - cy) - hh + r;
            return Mathf.Min(Mathf.Max(qx, qy), 0f) + new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude - r;
        }

        private static float Cover(float sd) => Mathf.Clamp01(0.5f - sd); // 1 px anti-aliasing

        private static void Over(ref Color dst, Color src, float a)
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

        /// <summary>Deep panel: navy outline, bright rim, gradient body, top gloss band, bottom inner shade.</summary>
        private static Color[] Panel(int w, int h, float r, Color top, Color bottom, Color rim, float gloss)
        {
            var px = new Color[w * h];
            float cx = w * 0.5f, cy = h * 0.5f;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float fx = x + 0.5f, fy = y + 0.5f;
                    Color c = Color.clear;
                    float sOuter = RoundRect(fx, fy, cx, cy, w * 0.5f - 2f, h * 0.5f - 2f, r);
                    Over(ref c, Navy, Cover(sOuter));
                    float sRim = RoundRect(fx, fy, cx, cy, w * 0.5f - 6f, h * 0.5f - 6f, r - 4f);
                    Color rimC = Color.Lerp(rim, Color.Lerp(rim, Navy, 0.45f), 1f - fy / h);
                    Over(ref c, rimC, Cover(sRim));
                    float sBody = RoundRect(fx, fy, cx, cy, w * 0.5f - 12f, h * 0.5f - 12f, r - 10f);
                    Color body = Color.Lerp(bottom, top, fy / h);
                    Over(ref c, body, Cover(sBody));
                    // top gloss (inside the body, upper part)
                    float g = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(h * 0.72f, h * 0.9f, fy)) * gloss * Cover(sBody + 3f);
                    Over(ref c, Color.white, g * 0.35f);
                    // bottom inner shade
                    float sh = (1f - Mathf.Clamp01(-sBody / 14f)) * Cover(sBody) * Mathf.InverseLerp(h * 0.4f, 0f, fy);
                    Over(ref c, Navy, sh * 0.45f);
                    px[y * w + x] = c;
                }
            }

            return px;
        }

        /// <summary>Recessed inner area (list wells): darker rim on top, light rim at the bottom.</summary>
        private static Color[] Inset(int w, int h, float r, Color top, Color bottom)
        {
            var px = new Color[w * h];
            float cx = w * 0.5f, cy = h * 0.5f;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float fx = x + 0.5f, fy = y + 0.5f;
                    Color c = Color.clear;
                    float s = RoundRect(fx, fy, cx, cy, w * 0.5f - 2f, h * 0.5f - 2f, r);
                    Over(ref c, Color.Lerp(Navy, Cyan, 0.25f), Cover(s));
                    float sb = RoundRect(fx, fy, cx, cy, w * 0.5f - 5f, h * 0.5f - 5f, r - 3f);
                    Over(ref c, Color.Lerp(bottom, top, fy / h), Cover(sb));
                    float shade = (1f - Mathf.Clamp01(-sb / 16f)) * Cover(sb) * Mathf.InverseLerp(h * 0.5f, h, fy);
                    Over(ref c, Navy, shade * 0.55f);
                    px[y * w + x] = c;
                }
            }

            return px;
        }

        /// <summary>Glossy cartoon button / header: dark outline, darker lip under the face (3D), face gradient,
        /// soft upper gloss and a thin top highlight line. lip = 0 for flat headers.</summary>
        private static Color[] Glossy(int w, int h, float r, Color top, Color bottom, Color dark, float lip)
        {
            var px = new Color[w * h];
            float cx = w * 0.5f, cy = h * 0.5f;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float fx = x + 0.5f, fy = y + 0.5f;
                    Color c = Color.clear;
                    float sOut = RoundRect(fx, fy, cx, cy, w * 0.5f - 1f, h * 0.5f - 1f, r);
                    Over(ref c, Color.Lerp(dark, Color.black, 0.35f), Cover(sOut));
                    float sLip = RoundRect(fx, fy, cx, cy, w * 0.5f - 4f, h * 0.5f - 4f, r - 3f);
                    Over(ref c, dark, Cover(sLip));
                    float faceCy = cy + lip * 0.5f, faceHh = h * 0.5f - 4f - lip * 0.5f;
                    float sFace = RoundRect(fx, fy, cx, faceCy, w * 0.5f - 4f, faceHh, r - 3f);
                    float t = Mathf.InverseLerp(faceCy - faceHh, faceCy + faceHh, fy);
                    Over(ref c, Color.Lerp(bottom, top, t), Cover(sFace));
                    // gloss: upper 45% of the face, inset
                    float sGloss = RoundRect(fx, fy, cx, faceCy + faceHh * 0.48f, w * 0.5f - 12f, faceHh * 0.42f, Mathf.Max(4f, r - 12f));
                    Over(ref c, Color.white, Cover(sGloss) * 0.28f * Mathf.InverseLerp(faceCy, faceCy + faceHh, fy));
                    // top highlight line
                    float line = Cover(sFace) * Mathf.Clamp01(1f - Mathf.Abs(-sFace - 2.5f) / 1.5f) * Mathf.InverseLerp(faceCy, faceCy + faceHh, fy);
                    Over(ref c, Color.white, line * 0.55f);
                    px[y * w + x] = c;
                }
            }

            return px;
        }

        /// <summary>Rarity card: outline, bright frame (light->dark), body (rarity tint), centre glow, top gloss.</summary>
        private static Color[] Card(Color frameLight, Color frameDark, Color bodyTop, Color bodyBottom)
        {
            const int w = 256, h = 256;
            const float r = 40f;
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float fx = x + 0.5f, fy = y + 0.5f;
                    Color c = Color.clear;
                    float sOut = RoundRect(fx, fy, 128f, 128f, 126f, 126f, r);
                    Over(ref c, Navy, Cover(sOut));
                    float sFrame = RoundRect(fx, fy, 128f, 128f, 122f, 122f, r - 4f);
                    Over(ref c, Color.Lerp(frameDark, frameLight, fy / h), Cover(sFrame));
                    float sBody = RoundRect(fx, fy, 128f, 128f, 110f, 110f, r - 14f);
                    Over(ref c, Color.Lerp(bodyBottom, bodyTop, fy / h), Cover(sBody));
                    float d = new Vector2(fx - 128f, fy - 120f).magnitude / 120f;
                    Over(ref c, Color.Lerp(frameLight, Color.white, 0.3f), Cover(sBody) * Mathf.Clamp01(1f - d) * 0.32f);
                    float sGloss = RoundRect(fx, fy, 128f, 196f, 100f, 38f, 22f);
                    Over(ref c, Color.white, Cover(sGloss) * Cover(sBody) * 0.14f);
                    // fine inner rim
                    float rim = Cover(sBody) * Mathf.Clamp01(1f - Mathf.Abs(-sBody - 1.5f) / 1.2f);
                    Over(ref c, Navy, rim * 0.6f);
                    px[y * w + x] = c;
                }
            }

            return px;
        }

        private static Color[] Ring(int w, int h, float r, float thickness, Color inner, Color outer)
        {
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float s = RoundRect(x + 0.5f, y + 0.5f, w * 0.5f, h * 0.5f, w * 0.5f - 4f, h * 0.5f - 4f, r);
                    float band = Cover(s) * Cover(-s - thickness);
                    Color c = Color.clear;
                    Over(ref c, Color.Lerp(outer, inner, Mathf.Clamp01(-s / thickness)), band);
                    float glow = Mathf.Clamp01(1f - Mathf.Abs(s + thickness * 0.5f) / (thickness * 2.2f)) * 0.35f;
                    Over(ref c, outer, glow * (1f - band));
                    px[y * w + x] = c;
                }
            }

            return px;
        }

        private static Color[] Capsule(int w, int h, Color body, Color rim)
        {
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float fx = x + 0.5f, fy = y + 0.5f;
                    Color c = Color.clear;
                    float s = RoundRect(fx, fy, w * 0.5f, h * 0.5f, w * 0.5f - 2f, h * 0.5f - 2f, h * 0.5f - 2f);
                    Over(ref c, rim, Cover(s));
                    float sb = RoundRect(fx, fy, w * 0.5f, h * 0.5f, w * 0.5f - 6f, h * 0.5f - 6f, h * 0.5f - 6f);
                    Color b = body;
                    b.a = 0.92f;
                    Over(ref c, Color.Lerp(b, Color.Lerp(b, rim, 0.35f), fy / h), Cover(sb));
                    float sGloss = RoundRect(fx, fy, w * 0.5f, h * 0.72f, w * 0.5f - 18f, h * 0.12f, h * 0.12f);
                    Over(ref c, Color.white, Cover(sGloss) * 0.12f);
                    px[y * w + x] = c;
                }
            }

            return px;
        }

        private static Color[] Badge(int size)
        {
            var px = new Color[size * size];
            float c0 = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = new Vector2(x + 0.5f - c0, y + 0.5f - c0).magnitude;
                    Color c = Color.clear;
                    Over(ref c, Color.white, Cover(d - (c0 - 1f)));
                    Over(ref c, Color.Lerp(Hex(0xB71C1C), Hex(0xFF5A4F), (y + 0.5f) / size), Cover(d - (c0 - 5f)));
                    Over(ref c, Color.white, Cover(new Vector2(x + 0.5f - c0, y + 0.5f - c0 * 1.35f).magnitude - c0 * 0.35f) * Cover(d - (c0 - 5f)) * 0.3f);
                    px[y * size + x] = c;
                }
            }

            return px;
        }

        private static Color[] CloseButton(int size)
        {
            var px = new Color[size * size];
            float c0 = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float fx = x + 0.5f - c0, fy = y + 0.5f - c0;
                    Color c = Color.clear;
                    float sOut = RoundRect(x + 0.5f, y + 0.5f, c0, c0, c0 - 2f, c0 - 2f, 26f);
                    Over(ref c, Hex(0x5A0B08), Cover(sOut));
                    float sFace = RoundRect(x + 0.5f, y + 0.5f, c0, c0 + 3f, c0 - 7f, c0 - 10f, 22f);
                    Over(ref c, Color.Lerp(Hex(0xC9261F), Hex(0xFF7A5C), (y + 0.5f) / size), Cover(sFace));
                    float sGloss = RoundRect(x + 0.5f, y + 0.5f, c0, size * 0.74f, c0 - 18f, size * 0.12f, 12f);
                    Over(ref c, Color.white, Cover(sGloss) * 0.25f);
                    // X: two thick segments, white with dark outline
                    float d1 = Mathf.Abs(fx - (fy - 3f)) / 1.4142f, d2 = Mathf.Abs(fx + (fy - 3f)) / 1.4142f;
                    float within = Mathf.Max(Mathf.Abs(fx), Mathf.Abs(fy - 3f)) - size * 0.24f;
                    float xs = Mathf.Max(Mathf.Min(d1, d2) - size * 0.075f, within);
                    Over(ref c, Hex(0x4A0A06), Cover(xs - 3f) * Cover(sFace));
                    Over(ref c, Color.white, Cover(xs));
                    px[y * size + x] = c;
                }
            }

            return px;
        }

        private static Color[] Shine(int w, int h)
        {
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w - 0.5f;
                    float a = Mathf.Exp(-u * u * 18f) * 0.85f;
                    px[y * w + x] = new Color(1f, 1f, 1f, a);
                }
            }

            return px;
        }

        private static Color[] Glow(int size, Color tint)
        {
            var px = new Color[size * size];
            float c0 = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = new Vector2(x + 0.5f - c0, y + 0.5f - c0).magnitude / c0;
                    float a = Mathf.Pow(Mathf.Clamp01(1f - d), 2.2f);
                    px[y * size + x] = new Color(tint.r, tint.g, tint.b, a);
                }
            }

            return px;
        }

        private static Color[] Disc(int size, Color tint)
        {
            var px = new Color[size * size];
            float c0 = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = new Vector2(x + 0.5f - c0, y + 0.5f - c0).magnitude;
                    px[y * size + x] = new Color(tint.r, tint.g, tint.b, Cover(d - (c0 - 1f)));
                }
            }

            return px;
        }

        /// <summary>Soft radial light rays (white), fading toward the edge and the centre.</summary>
        private static Color[] Rays(int size, int count)
        {
            var px = new Color[size * size];
            float c0 = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - c0, dy = y + 0.5f - c0;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) / c0;
                    float ang = Mathf.Atan2(dy, dx);
                    float ray = Mathf.Pow(Mathf.Max(0f, Mathf.Cos(ang * count * 0.5f)), 6f);
                    float fall = Mathf.Clamp01(1f - d) * Mathf.SmoothStep(0f, 1f, d * 4f);
                    px[y * size + x] = new Color(1f, 1f, 1f, ray * fall * 0.9f);
                }
            }

            return px;
        }

        /// <summary>Four-point star sparkle with a soft core.</summary>
        private static Color[] Sparkle(int size)
        {
            var px = new Color[size * size];
            float c0 = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = Mathf.Abs((x + 0.5f - c0) / c0), v = Mathf.Abs((y + 0.5f - c0) / c0);
                    float armH = Mathf.Clamp01(1f - u) * Mathf.Clamp01(1f - v / (0.16f * (1f - u) + 0.015f));
                    float armV = Mathf.Clamp01(1f - v) * Mathf.Clamp01(1f - u / (0.16f * (1f - v) + 0.015f));
                    float r = Mathf.Sqrt(u * u + v * v);
                    float core = Mathf.Pow(Mathf.Clamp01(1f - r / 0.45f), 2f);
                    px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(Mathf.Max(armH, armV) + core * 0.8f));
                }
            }

            return px;
        }

        /// <summary>Thin dashed energy ring with a soft halo.</summary>
        private static Color[] EnergyRing(int size, int dashes)
        {
            var px = new Color[size * size];
            float c0 = size * 0.5f, radius = c0 - 14f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - c0, dy = y + 0.5f - c0;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = (Mathf.Atan2(dy, dx) / (Mathf.PI * 2f) + 0.5f) * dashes;
                    float dash = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((0.36f - Mathf.Abs(ang - Mathf.Floor(ang) - 0.5f)) * 8f));
                    float line = Cover(Mathf.Abs(d - radius) - 3f) * dash;
                    float halo = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(d - radius) / 12f), 2f) * 0.45f;
                    px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(line + halo));
                }
            }

            return px;
        }

        /// <summary>Flat-top hexagon outline (sci-fi background motif).</summary>
        private static Color[] HexOutline(int size)
        {
            var px = new Color[size * size];
            float c0 = size * 0.5f, r = c0 - 8f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float ax = Mathf.Abs(x + 0.5f - c0), ay = Mathf.Abs(y + 0.5f - c0);
                    float sd = Mathf.Max(ax * 0.866f + ay * 0.5f, ay) - r * 0.866f;
                    px[y * size + x] = new Color(1f, 1f, 1f, Cover(Mathf.Abs(sd) - 2.5f));
                }
            }

            return px;
        }

        private static Color[] Vignette(int size)
        {
            var px = new Color[size * size];
            float c0 = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = new Vector2(x + 0.5f - c0, y + 0.5f - c0).magnitude / c0;
                    px[y * size + x] = new Color(0.01f, 0.03f, 0.1f, Mathf.Lerp(0.72f, 0.92f, Mathf.Clamp01(d)));
                }
            }

            return px;
        }

        // ------------------------------------------------------------------ io

        private static void Save(string name, Color[] pixels, int border)
        {
            // width/height follow from the painter used for that name
            Vector2Int dims = Dimensions(name, pixels.Length);
            var tex = new Texture2D(dims.x, dims.y, TextureFormat.RGBA32, false);
            tex.SetPixels(pixels);
            tex.Apply();
            string path = Folder + "/" + name + ".png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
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
            if (border > 0)
            {
                int bx = Mathf.Min(border, dims.x / 2 - 1), by = Mathf.Min(border, dims.y / 2 - 1);
                importer.spriteBorder = new Vector4(bx, by, bx, by);
            }

            importer.SaveAndReimport();
        }

        private static Vector2Int Dimensions(string name, int count)
        {
            if (name.StartsWith("Kit_Header") || name.StartsWith("Kit_Button") || name.StartsWith("Kit_Tab")) return new Vector2Int(256, 128);
            if (name == "Kit_Capsule" || name == "Kit_Ribbon") return new Vector2Int(256, 96);
            if (name.StartsWith("Kit_Connector")) return new Vector2Int(64, 32);
            if (name == "Kit_Shine") return new Vector2Int(128, 256);
            int s = Mathf.RoundToInt(Mathf.Sqrt(count));
            return new Vector2Int(s, s);
        }

        private static void EnsureFolder(string path)
        {
            string[] parts = path.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }
    }
}
