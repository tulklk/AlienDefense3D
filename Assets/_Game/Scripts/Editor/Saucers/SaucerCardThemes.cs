using System;
using UnityEngine;

namespace AlienDefense.EditorTools.Saucers
{
    /// <summary>Themed procedural backgrounds for the 15 Saucer Card artworks (512 x 512), composited with the saucer's
    /// own model render: background -> holographic platform glow -> soft shadow -> model -> foreground sparkles ->
    /// vignette. Each saucer gets its own scene (starfield, blueprint grid, race track, reactor bubbles, volcano,
    /// storm, frost, void, temple, magma, solar bloom, neon track, haunted night, celestial nebula). No text.</summary>
    public static class SaucerCardThemes
    {
        private const int N = 512;

        private static Color H(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out Color c); return c; }

        public static Texture2D Compose(int index, Texture2D model, Color theme)
        {
            var px = new Color[N * N];
            Background(index, px);
            Platform(px, theme);
            Color[] m = model.GetPixels();
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                int sx = Mathf.Clamp(x - 8, 0, N - 1), sy = Mathf.Clamp(y + 10, 0, N - 1);
                Color c = px[x + y * N];
                c = Color.Lerp(c, Color.black, m[sx + sy * N].a * 0.3f);
                Color s = m[x + y * N];
                c = new Color(Mathf.Lerp(c.r, s.r, s.a), Mathf.Lerp(c.g, s.g, s.a), Mathf.Lerp(c.b, s.b, s.a), 1f);
                px[x + y * N] = c;
            }

            Sparkles(px, index, theme);
            Vignette(px);
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        // ------------------------------------------------------------------ helpers

        private static void Fill(Color[] px, Func<float, float, Color> f)
        {
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
                px[x + y * N] = f((x + 0.5f) / N, (y + 0.5f) / N);
        }

        private static void Add(Color[] px, int x, int y, Color c, float a)
        {
            if (x < 0 || y < 0 || x >= N || y >= N) return;
            Color d = px[x + y * N];
            px[x + y * N] = new Color(d.r + c.r * a, d.g + c.g * a, d.b + c.b * a, 1f);
        }

        private static void Glow(Color[] px, float cx, float cy, float radius, Color c, float strength)
        {
            int r = Mathf.CeilToInt(radius * N);
            int ox = Mathf.RoundToInt(cx * N), oy = Mathf.RoundToInt(cy * N);
            for (int y = -r; y <= r; y++)
            for (int x = -r; x <= r; x++)
            {
                float d = Mathf.Sqrt(x * x + y * y) / Mathf.Max(1, r);
                if (d > 1f) continue;
                Add(px, ox + x, oy + y, c, strength * (1f - d) * (1f - d));
            }
        }

        private static void Line(Color[] px, Vector2 a, Vector2 b, Color c, float width, float strength)
        {
            float len = Vector2.Distance(a, b) * N;
            int steps = Mathf.Max(2, Mathf.CeilToInt(len));
            int w = Mathf.CeilToInt(width);
            for (int i = 0; i <= steps; i++)
            {
                Vector2 p = Vector2.Lerp(a, b, i / (float)steps) * N;
                for (int y = -w; y <= w; y++)
                for (int x = -w; x <= w; x++)
                {
                    float d = Mathf.Sqrt(x * x + y * y) / Mathf.Max(0.5f, width);
                    if (d <= 1f) Add(px, Mathf.RoundToInt(p.x) + x, Mathf.RoundToInt(p.y) + y, c, strength * (1f - d) / Mathf.Max(1f, width));
                }
            }
        }

        private static void Stars(Color[] px, int seed, int count, Color c)
        {
            var rnd = new System.Random(seed);
            for (int i = 0; i < count; i++)
            {
                float x = (float)rnd.NextDouble(), y = (float)rnd.NextDouble(), s = (float)rnd.NextDouble();
                Glow(px, x, y, 0.004f + s * 0.008f, c, 0.6f + s);
            }
        }

        private static float Noise(float u, float v, float scale, int seed) =>
            Mathf.PerlinNoise(u * scale + seed * 13.7f, v * scale + seed * 7.3f) * 0.65f + Mathf.PerlinNoise(u * scale * 2.3f + seed, v * scale * 2.3f) * 0.35f;

        private static Color Grad(float v, Color bottom, Color top) => Color.Lerp(bottom, top, v);

        // ------------------------------------------------------------------ themes

        private static void Background(int i, Color[] px)
        {
            switch (i)
            {
                case 0: // Galactic Scout - green nebula starfield
                    Fill(px, (u, v) => Grad(v, H("071512"), H("0D2E2A")) + H("1E7A45") * Mathf.Pow(Noise(u, v, 3f, 1), 3f) * 0.9f);
                    Stars(px, 1, 140, Color.white);
                    Glow(px, 0.78f, 0.82f, 0.18f, H("3CFF7A"), 0.25f);
                    break;
                case 1: // Nova Defender - battlefield with hex shield
                    Fill(px, (u, v) => Grad(v, H("1A0808"), H("3D1410")) + H("6A2010") * Noise(u, v, 4f, 2) * 0.5f);
                    for (int k = 0; k < 7; k++)
                    for (int j = 0; j < 7; j++)
                    {
                        float cx = 0.1f + k * 0.14f + (j % 2) * 0.07f, cy = 0.35f + j * 0.1f;
                        for (int s = 0; s < 6; s++)
                        {
                            float a0 = s * Mathf.PI / 3f, a1 = (s + 1) * Mathf.PI / 3f;
                            Line(px, new Vector2(cx + Mathf.Cos(a0) * 0.06f, cy + Mathf.Sin(a0) * 0.06f), new Vector2(cx + Mathf.Cos(a1) * 0.06f, cy + Mathf.Sin(a1) * 0.06f), H("FF8A40"), 1f, 0.22f);
                        }
                    }

                    Glow(px, 0.5f, 0.55f, 0.45f, H("FF6A30"), 0.18f);
                    break;
                case 2: // Quantum Engineer - holographic blueprint
                    Fill(px, (u, v) => Grad(v, H("061A16"), H("0A3A33")));
                    for (int k = 0; k <= 16; k++)
                    {
                        float t = k / 16f;
                        Line(px, new Vector2(t, 0f), new Vector2(t, 1f), H("3AFFB0"), k % 4 == 0 ? 1.4f : 0.8f, k % 4 == 0 ? 0.3f : 0.14f);
                        Line(px, new Vector2(0f, t), new Vector2(1f, t), H("3AFFB0"), k % 4 == 0 ? 1.4f : 0.8f, k % 4 == 0 ? 0.3f : 0.14f);
                    }

                    for (int k = 0; k < 3; k++)
                    {
                        float r = 0.12f + k * 0.08f;
                        for (int s = 0; s < 64; s++)
                        {
                            float a0 = s * Mathf.PI * 2f / 64f, a1 = (s + 1) * Mathf.PI * 2f / 64f;
                            if (s % 4 == 3) continue;
                            Line(px, new Vector2(0.82f + Mathf.Cos(a0) * r * 0.5f, 0.82f + Mathf.Sin(a0) * r * 0.5f), new Vector2(0.82f + Mathf.Cos(a1) * r * 0.5f, 0.82f + Mathf.Sin(a1) * r * 0.5f), H("FFD84A"), 1f, 0.35f);
                        }
                    }

                    break;
                case 3: // Velocity X - race track speed lines
                    Fill(px, (u, v) => Grad(v, H("08122E"), H("13307A")));
                    {
                        var rnd = new System.Random(4);
                        for (int k = 0; k < 40; k++)
                        {
                            float y = (float)rnd.NextDouble(), x = (float)rnd.NextDouble() * 0.6f, l = 0.2f + (float)rnd.NextDouble() * 0.5f;
                            Line(px, new Vector2(x, y), new Vector2(Mathf.Min(1f, x + l), y + 0.04f), k % 3 == 0 ? H("FF8A30") : H("7FD8FF"), 1.2f, 0.4f);
                        }
                    }

                    for (int k = 0; k < 12; k++) Line(px, new Vector2(0.5f, 0.42f), new Vector2(k / 11f, 0f), H("FFFFFF"), 0.8f, 0.07f);
                    break;
                case 4: // Biohazard Reactor - toxic containment
                    Fill(px, (u, v) => Grad(v, H("12061E"), H("2E0A40")) + H("3A6A10") * Mathf.Pow(Noise(u, v, 5f, 5), 4f));
                    {
                        var rnd = new System.Random(5);
                        for (int k = 0; k < 60; k++)
                        {
                            float x = (float)rnd.NextDouble(), y = (float)rnd.NextDouble(), r = 0.008f + (float)rnd.NextDouble() * 0.025f;
                            for (int s = 0; s < 24; s++)
                            {
                                float a0 = s * Mathf.PI / 12f, a1 = (s + 1) * Mathf.PI / 12f;
                                Line(px, new Vector2(x + Mathf.Cos(a0) * r, y + Mathf.Sin(a0) * r), new Vector2(x + Mathf.Cos(a1) * r, y + Mathf.Sin(a1) * r), H("A6FF3A"), 0.8f, 0.45f);
                            }
                        }
                    }

                    for (int k = 0; k < 10; k++)
                    {
                        float x = k / 10f;
                        Line(px, new Vector2(x, 0.06f), new Vector2(x + 0.05f, 0.0f), H("FFD400"), 6f, 0.5f);
                    }

                    break;
                case 5: // Inferno Phoenix - volcano sky
                    Fill(px, (u, v) => Grad(v, H("2A0603"), H("6A1A06")) + H("FF5A10") * Mathf.Pow(1f - v, 3f) * 0.5f + H("B03A10") * Mathf.Pow(Noise(u, v, 3f, 6), 3f) * 0.6f);
                    Stars(px, 6, 90, H("FFB040"));
                    Glow(px, 0.5f, 0.0f, 0.6f, H("FF7020"), 0.35f);
                    break;
                case 6: // Tesla Overdrive - ion storm
                    Fill(px, (u, v) => Grad(v, H("0A0828"), H("24125A")) + H("3A2A90") * Mathf.Pow(Noise(u, v, 3.5f, 7), 3f));
                    {
                        var rnd = new System.Random(7);
                        for (int k = 0; k < 7; k++)
                        {
                            Vector2 a = new Vector2((float)rnd.NextDouble(), 1f);
                            for (int s = 0; s < 9; s++)
                            {
                                Vector2 b = a + new Vector2(((float)rnd.NextDouble() - 0.5f) * 0.12f, -0.07f - (float)rnd.NextDouble() * 0.05f);
                                Line(px, a, b, H("7FE8FF"), 1.6f, 0.55f);
                                a = b;
                            }
                        }
                    }

                    break;
                case 7: // Cryo Titan - frozen mist
                    Fill(px, (u, v) => Grad(v, H("0A1E3A"), H("2A5A90")) + H("CFEFFF") * Mathf.Pow(Noise(u, v, 3f, 8), 2f) * 0.3f * (1f - v));
                    {
                        var rnd = new System.Random(8);
                        for (int k = 0; k < 26; k++)
                        {
                            float x = (float)rnd.NextDouble(), y = (float)rnd.NextDouble() * 0.5f, h = 0.08f + (float)rnd.NextDouble() * 0.2f;
                            Line(px, new Vector2(x, y), new Vector2(x + 0.02f, y + h), H("BFF4FF"), 2.5f, 0.35f);
                            Line(px, new Vector2(x + 0.02f, y + h), new Vector2(x + 0.045f, y), H("BFF4FF"), 2.5f, 0.35f);
                        }
                    }

                    Stars(px, 8, 70, Color.white);
                    break;
                case 8: // Phantom Eclipse - void swirl
                    Fill(px, (u, v) =>
                    {
                        float dx = u - 0.5f, dy = v - 0.62f, r = Mathf.Sqrt(dx * dx + dy * dy), a = Mathf.Atan2(dy, dx);
                        float swirl = Mathf.Sin(a * 3f + r * 18f) * 0.5f + 0.5f;
                        return Grad(v, H("040308"), H("120A24")) + H("2A0A50") * swirl * Mathf.Clamp01(1f - r * 1.6f) + H("10FF8A") * Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(r - 0.32f) * 25f), 2f) * 0.6f;
                    });
                    Stars(px, 9, 60, H("B0FFD0"));
                    break;
                case 9: // Pharaoh Ascendant - golden temple rays
                    Fill(px, (u, v) =>
                    {
                        float a = Mathf.Atan2(v - 0.2f, u - 0.5f);
                        float rays = Mathf.Pow(Mathf.Abs(Mathf.Sin(a * 9f)), 8f);
                        return Grad(v, H("1A1206"), H("0E1A4A")) + H("FFC24A") * rays * 0.25f * v;
                    });
                    for (int k = 0; k < 2; k++)
                    {
                        float y = 0.08f + k * 0.08f;
                        Line(px, new Vector2(0f, y), new Vector2(1f, y), H("FFD27A"), 2f, 0.4f);
                        for (int g = 0; g < 16; g++) Glow(px, g / 16f + 0.03f, y + 0.04f, 0.012f, H("5AA0FF"), 0.8f);
                    }

                    Line(px, new Vector2(0.15f, 0.18f), new Vector2(0.3f, 0.48f), H("FFC24A"), 2f, 0.35f);
                    Line(px, new Vector2(0.3f, 0.48f), new Vector2(0.45f, 0.18f), H("FFC24A"), 2f, 0.35f);
                    Line(px, new Vector2(0.62f, 0.18f), new Vector2(0.8f, 0.55f), H("FFC24A"), 2f, 0.35f);
                    Line(px, new Vector2(0.8f, 0.55f), new Vector2(0.98f, 0.18f), H("FFC24A"), 2f, 0.35f);
                    Stars(px, 10, 70, H("FFE6A0"));
                    break;
                case 10: // Hellstorm Reaper - magma cracks
                    Fill(px, (u, v) =>
                    {
                        float n = Noise(u, v, 6f, 11);
                        float crack = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(n - 0.5f) * 14f), 2f);
                        return Grad(v, H("120404"), H("2A0A0A")) + H("FF4A10") * crack * (1f - v * 0.6f);
                    });
                    Glow(px, 0.5f, 0.1f, 0.5f, H("FF3A0A"), 0.3f);
                    break;
                case 11: // Solar Blossom - radiant sun
                    Fill(px, (u, v) =>
                    {
                        float dx = u - 0.5f, dy = v - 0.66f, r = Mathf.Sqrt(dx * dx + dy * dy), a = Mathf.Atan2(dy, dx);
                        float rays = Mathf.Pow(Mathf.Abs(Mathf.Sin(a * 12f)), 6f) * Mathf.Clamp01(1f - r);
                        return Grad(v, H("4A1A06"), H("C86A1A")) + H("FFE08A") * (rays * 0.35f + Mathf.Pow(Mathf.Clamp01(1f - r * 2.2f), 2f) * 0.8f);
                    });
                    Stars(px, 12, 60, H("FFF2C0"));
                    break;
                case 12: // Crimson Predator - neon night track
                    Fill(px, (u, v) => Grad(v, H("0A0608"), H("2A0A14")));
                    for (int k = 0; k < 14; k++)
                    {
                        float x = k / 13f;
                        Line(px, new Vector2(0.5f, 0.45f), new Vector2(x * 1.6f - 0.3f, 0f), k % 2 == 0 ? H("FF2A4A") : H("FFFFFF"), 1f, 0.18f);
                    }

                    for (int k = 0; k < 6; k++) Line(px, new Vector2(0f, 0.45f - k * 0.07f), new Vector2(1f, 0.45f - k * 0.07f), H("FF2A4A"), 0.8f, 0.12f);
                    Stars(px, 13, 40, H("FF8AA0"));
                    break;
                case 13: // Pumpkin Phantom - haunted night
                    Fill(px, (u, v) => Grad(v, H("12061A"), H("3A145A")) + H("6A2A9A") * Mathf.Pow(Noise(u, v, 3f, 14), 3f) * 0.5f);
                    Glow(px, 0.8f, 0.82f, 0.13f, H("FFE6A0"), 0.9f);
                    Glow(px, 0.8f, 0.82f, 0.28f, H("FFB040"), 0.2f);
                    {
                        var rnd = new System.Random(14);
                        for (int k = 0; k < 5; k++)
                        {
                            float x = 0.1f + (float)rnd.NextDouble() * 0.6f, y = 0.72f + (float)rnd.NextDouble() * 0.2f, s = 0.02f + (float)rnd.NextDouble() * 0.015f;
                            Line(px, new Vector2(x - s * 2f, y + s), new Vector2(x, y), Color.white, 2.2f, -0.9f);
                            Line(px, new Vector2(x, y), new Vector2(x + s * 2f, y + s), Color.white, 2.2f, -0.9f);
                        }
                    }

                    Stars(px, 15, 50, H("FFB060"));
                    break;
                default: // Genesis Celestial - pearl nebula with orbit rings
                    Fill(px, (u, v) => Grad(v, H("0E0A2A"), H("2A1A5A")) + H("8A6AFF") * Mathf.Pow(Noise(u, v, 2.5f, 16), 3f) * 0.8f + H("FF8AD8") * Mathf.Pow(Noise(u, v, 4f, 17), 5f) * 0.6f);
                    for (int k = 0; k < 2; k++)
                    {
                        float rx = 0.42f + k * 0.06f, ry = 0.1f + k * 0.02f;
                        for (int s = 0; s < 120; s++)
                        {
                            float a0 = s * Mathf.PI * 2f / 120f, a1 = (s + 1) * Mathf.PI * 2f / 120f;
                            Line(px, new Vector2(0.5f + Mathf.Cos(a0) * rx, 0.5f + Mathf.Sin(a0) * ry), new Vector2(0.5f + Mathf.Cos(a1) * rx, 0.5f + Mathf.Sin(a1) * ry), H("CFE0FF"), 1f, 0.3f);
                        }
                    }

                    Stars(px, 18, 160, Color.white);
                    break;
            }
        }

        private static void Platform(Color[] px, Color theme)
        {
            Color c = Color.Lerp(theme, Color.white, 0.25f);
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float dx = (x / (float)N - 0.5f) / 0.36f, dy = (y / (float)N - 0.2f) / 0.075f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float ring = Mathf.Clamp01(1f - Mathf.Abs(r - 1f) * 9f);
                float fill = Mathf.Clamp01(1f - r) * 0.35f;
                if (ring > 0f || fill > 0f) Add(px, x, y, c, ring * 0.55f + fill);
            }
        }

        private static void Sparkles(Color[] px, int seed, Color theme)
        {
            var rnd = new System.Random(seed * 31 + 3);
            Color c = Color.Lerp(theme, Color.white, 0.5f);
            for (int i = 0; i < 18; i++)
            {
                float x = (float)rnd.NextDouble(), y = 0.15f + (float)rnd.NextDouble() * 0.8f, s = (float)rnd.NextDouble();
                Glow(px, x, y, 0.006f + s * 0.01f, c, 0.8f);
                if (s > 0.7f)
                {
                    Line(px, new Vector2(x - 0.02f, y), new Vector2(x + 0.02f, y), c, 0.8f, 0.6f);
                    Line(px, new Vector2(x, y - 0.02f), new Vector2(x, y + 0.02f), c, 0.8f, 0.6f);
                }
            }
        }

        private static void Vignette(Color[] px)
        {
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float dx = x / (float)N - 0.5f, dy = y / (float)N - 0.5f;
                float k = Mathf.Clamp01((Mathf.Sqrt(dx * dx + dy * dy) - 0.38f) / 0.35f);
                Color c = px[x + y * N];
                px[x + y * N] = new Color(Mathf.Clamp01(c.r * (1f - k * 0.55f)), Mathf.Clamp01(c.g * (1f - k * 0.55f)), Mathf.Clamp01(c.b * (1f - k * 0.55f)), 1f);
            }
        }
    }
}
