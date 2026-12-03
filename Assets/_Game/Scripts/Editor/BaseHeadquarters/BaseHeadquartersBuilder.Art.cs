using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace AlienDefense.EditorTools.BaseHeadquarters
{
    /// <summary>Textures and materials of the UFO Base headquarters. Every texture is painted here in code (crisp
    /// vector-like art with anti-aliased edges, small sizes, ASTC 4x4 on Android, trilinear + anisotropic filtering
    /// for the 50 degree gameplay camera), so nothing depends on a generated model's baked atlas.</summary>
    public static partial class BaseHeadquartersBuilder
    {
        private static Material _metal, _metalPanel, _purple, _purplePanel, _darkMetal, _gold, _white, _rubber, _floor,
            _deck, _hazard, _crateWood, _glassDome, _energyCyan, _energyMagenta,
            _lightStrip, _beacon, _shield, _hologram, _screen, _core, _padTop, _padRing, _padGlyph, _window,
            _plant, _hay, _water, _produce,
            // Outpost kit (2026-11-18): canopy glass + titanium are palette colours, the fence field and engine glow
            // are energy materials.
            _cockpit, _titanium, _fenceField, _engineGlow;

        private static readonly Material[] SkirtMaterials = new Material[4];

        private static Texture2D _texPanel, _texDeck, _texFloor, _texPad, _texHolo, _texLines, _texDash,
            _texHazard;

        // ------------------------------------------------------------------ textures

        private static void CreateTextures()
        {
            EditorFolderUtility.EnsureFolder(TextureFolder);
            _texPanel = Paint("T_BaseHQ_Panel", 512, PanelPixel, false, TextureWrapMode.Clamp, 1);
            _texDeck = Paint("T_BaseHQ_Deck", 512, DeckPixel, false, TextureWrapMode.Repeat, 1);
            _texFloor = Paint("T_BaseHQ_Floor", 1024, FloorPixel, false, TextureWrapMode.Clamp, 2);
            _texPad = Paint("T_BaseHQ_Pad", 1024, PadPixel, false, TextureWrapMode.Clamp, 2);
            _texHolo = Paint("T_BaseHQ_Holo", 512, HoloPixel, true, TextureWrapMode.Clamp, 2);
            _texLines = Paint("T_BaseHQ_ShieldLines", 256, ShieldPixel, true, TextureWrapMode.Repeat, 1);
            _texDash = Paint("T_BaseHQ_Dash", 128, DashPixel, true, TextureWrapMode.Repeat, 1);
            _texHazard = Paint("T_BaseHQ_Hazard", 256, HazardPixel, false, TextureWrapMode.Repeat, 2);
        }

        /// <summary>Paints size x size pixels (supersampled ss x ss), writes a PNG and imports it for mobile.</summary>
        private static Texture2D Paint(string name, int size, Func<float, float, Color> pixel, bool alpha, TextureWrapMode wrap, int ss)
        {
            string path = $"{TextureFolder}/{name}.png";
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false, false);
            var colors = new Color[size * size];
            float step = 1f / (size * ss);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Color sum = Color.clear;
                    for (int sy = 0; sy < ss; sy++)
                    {
                        for (int sx = 0; sx < ss; sx++)
                        {
                            float u = (x * ss + sx + 0.5f) * step;
                            float v = (y * ss + sy + 0.5f) * step;
                            sum += pixel(u, v);
                        }
                    }

                    colors[y * size + x] = sum / (ss * ss);
                }
            }

            texture.SetPixels(colors);
            texture.Apply(false);
            File.WriteAllBytes(path, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);

            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaSource = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            importer.alphaIsTransparency = alpha;
            importer.mipmapEnabled = true;
            importer.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 4;
            importer.wrapMode = wrap;
            importer.maxTextureSize = size;
            importer.textureCompression = TextureImporterCompression.Compressed;
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android",
                overridden = true,
                maxTextureSize = size,
                format = TextureImporterFormat.ASTC_4x4,
                compressionQuality = 100,
            });
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static float Smooth(float edge0, float edge1, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(edge0, edge1, x));

        /// <summary>1 inside a band [a, b] with soft edges of width w.</summary>
        private static float Band(float x, float a, float b, float w) => Smooth(a - w, a + w, x) * (1f - Smooth(b - w, b + w, x));

        private static float Hash(int x, int y)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263;
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
            }
        }

        /// <summary>Bevelled metal panel (tinted by the material): dark seam, lit top-left bevel, inner groove, rivets.</summary>
        private static Color PanelPixel(float u, float v)
        {
            float e = Mathf.Min(Mathf.Min(u, v), Mathf.Min(1f - u, 1f - v));
            float g = 0.84f + 0.08f * (v - 0.5f);
            if (e < 0.05f)
            {
                float left = u, right = 1f - u, bottom = v, top = 1f - v;
                float m = Mathf.Min(Mathf.Min(left, right), Mathf.Min(bottom, top));
                float light = m == top ? 0.12f : m == left ? 0.07f : m == right ? -0.12f : -0.15f;
                g += light * Smooth(0.012f, 0.02f, e);
            }

            g = Mathf.Lerp(0.30f, g, Smooth(0.006f, 0.014f, e));
            g -= 0.12f * Band(e, 0.140f, 0.150f, 0.003f);
            g += 0.05f * Band(e, 0.152f, 0.160f, 0.003f);

            for (int i = 0; i < 4; i++)
            {
                var c = new Vector2(i % 2 == 0 ? 0.085f : 0.915f, i < 2 ? 0.085f : 0.915f);
                float d = Vector2.Distance(new Vector2(u, v), c);
                g = Mathf.Lerp(g, 0.42f, 1f - Smooth(0.020f, 0.026f, d));
                g = Mathf.Lerp(g, 0.95f, 1f - Smooth(0.006f, 0.012f, Vector2.Distance(new Vector2(u, v), c + new Vector2(-0.004f, 0.004f))));
            }

            return new Color(g, g, g, 1f);
        }

        /// <summary>Tileable deck plating: 2 x 2 plates per tile, seams, bolts, tone variation, one grip plate.</summary>
        private static Color DeckPixel(float u, float v)
        {
            int px = Mathf.FloorToInt(u * 2f), py = Mathf.FloorToInt(v * 2f);
            float pu = u * 2f - px, pv = v * 2f - py;
            float e = Mathf.Min(Mathf.Min(pu, pv), Mathf.Min(1f - pu, 1f - pv));
            float tone = 0.86f + 0.1f * Hash(px, py);
            float g = tone + 0.05f * (pv - 0.5f);
            if (px == 1 && py == 0)
            {
                float grip = Mathf.Repeat((pu + pv) * 12f, 1f);
                g -= 0.06f * Band(grip, 0.1f, 0.3f, 0.04f);
            }

            g += 0.08f * Band(1f - pv, 0.012f, 0.04f, 0.008f) - 0.08f * Band(pv, 0.012f, 0.04f, 0.008f);
            g = Mathf.Lerp(0.35f, g, Smooth(0.006f, 0.013f, e));
            for (int i = 0; i < 4; i++)
            {
                var c = new Vector2(i % 2 == 0 ? 0.07f : 0.93f, i < 2 ? 0.07f : 0.93f);
                g = Mathf.Lerp(g, 0.45f, 1f - Smooth(0.022f, 0.03f, Vector2.Distance(new Vector2(pu, pv), c)));
            }

            var baseColor = new Color(0.62f, 0.67f, 0.78f);
            return new Color(baseColor.r * g, baseColor.g * g, baseColor.b * g, 1f);
        }

        /// <summary>Interior command floor (disc maps to the whole texture): white enamel rings, lavender trim, a cyan
        /// light ring, purple rim, radial seams.</summary>
        private static Color FloorPixel(float u, float v)
        {
            var p = new Vector2(u - 0.5f, v - 0.5f) * 2f;
            float r = p.magnitude;
            float a = Mathf.Atan2(p.y, p.x) / (Mathf.PI * 2f) + 0.5f;
            var white = new Color(0.80f, 0.84f, 0.94f);
            var lavender = new Color(0.52f, 0.42f, 0.86f);
            var steel = new Color(0.58f, 0.64f, 0.84f);
            var cyan = new Color(0.25f, 0.82f, 1f);
            var purple = new Color(0.33f, 0.23f, 0.64f);

            Color c = Color.Lerp(cyan * 0.9f + Color.white * 0.1f, white, Smooth(0.13f, 0.15f, r));
            c = Color.Lerp(c, lavender, Smooth(0.405f, 0.415f, r));
            c = Color.Lerp(c, steel, Smooth(0.465f, 0.475f, r));
            c = Color.Lerp(c, cyan, Smooth(0.795f, 0.805f, r));
            c = Color.Lerp(c, purple, Smooth(0.855f, 0.865f, r));

            float seams = r > 0.15f && r < 0.86f ? (r < 0.41f ? 12f : 24f) : 0f;
            if (seams > 0f)
            {
                float s = Mathf.Abs(Mathf.Repeat(a * seams + 0.5f, 1f) - 0.5f) / seams * Mathf.PI * 2f * r;
                c = Color.Lerp(c * 0.55f, c, Smooth(0.004f, 0.009f, s));
            }

            foreach (float ring in new[] { 0.15f, 0.41f, 0.47f, 0.8f, 0.86f })
            {
                c = Color.Lerp(c * 0.5f, c, Smooth(0.003f, 0.007f, Mathf.Abs(r - ring)));
            }

            if (r > 0.88f && r < 0.98f)
            {
                float cell = Mathf.Repeat(a * 64f, 1f);
                float dot = new Vector2(cell - 0.5f, (r - 0.93f) * 64f / (Mathf.PI * 2f * 0.93f)).magnitude;
                c = Color.Lerp(cyan * 0.8f, c, Smooth(0.16f, 0.24f, dot));
            }

            c.a = 1f;
            return c;
        }

        /// <summary>Landing pad top: gold rim with notches, dark chevron ring, steel ring, cyan line, navy centre with an
        /// original saucer glyph inside a dashed ring.</summary>
        private static Color PadPixel(float u, float v)
        {
            var p = new Vector2(u - 0.5f, v - 0.5f) * 2f;
            float r = p.magnitude;
            float a = Mathf.Atan2(p.y, p.x) / (Mathf.PI * 2f) + 0.5f;
            var gold = new Color(0.98f, 0.74f, 0.26f);
            var dark = new Color(0.17f, 0.19f, 0.26f);
            var steel = new Color(0.58f, 0.62f, 0.72f);
            var cyan = new Color(0.4f, 0.92f, 1f);
            var navy = new Color(0.10f, 0.12f, 0.22f);
            var yellow = new Color(1f, 0.82f, 0.2f);

            Color c = Color.Lerp(navy, cyan, Smooth(0.49f, 0.5f, r));
            c = Color.Lerp(c, steel, Smooth(0.545f, 0.555f, r));
            c = Color.Lerp(c, dark, Smooth(0.795f, 0.805f, r));
            c = Color.Lerp(c, gold, Smooth(0.895f, 0.905f, r));

            if (r > 0.9f)
            {
                float notch = Mathf.Abs(Mathf.Repeat(a * 16f + 0.5f, 1f) - 0.5f);
                c = Color.Lerp(c * 0.6f, c, Smooth(0.04f, 0.07f, notch));
            }
            else if (r > 0.8f)
            {
                float cell = Mathf.Repeat(a * 8f, 1f) - 0.5f;
                float depth = (r - 0.8f) / 0.1f;
                float chevron = Mathf.Abs(Mathf.Abs(cell) * 2.2f - depth * 0.9f + 0.1f);
                c = Color.Lerp(yellow, c, Smooth(0.12f, 0.18f, chevron));
            }
            else if (r > 0.55f)
            {
                float seam = Mathf.Abs(Mathf.Repeat(a * 16f + 0.5f, 1f) - 0.5f) / 16f * Mathf.PI * 2f * r;
                c = Color.Lerp(c * 0.6f, c, Smooth(0.003f, 0.007f, seam));
                c = Color.Lerp(c * 0.6f, c, Smooth(0.003f, 0.007f, Mathf.Abs(r - 0.675f)));
            }
            else if (r < 0.49f)
            {
                float dash = Mathf.Repeat(a * 24f, 1f);
                float ring = Mathf.Abs(r - 0.42f);
                c = Color.Lerp(cyan * 0.85f, c, Mathf.Max(Smooth(0.008f, 0.014f, ring), Band(dash, 0.55f, 1.0f, 0.03f)));
                float glyph = SaucerGlyph(p / 0.36f);
                c = Color.Lerp(c, Color.Lerp(cyan, Color.white, 0.55f), glyph);
            }

            c.a = 1f;
            return c;
        }

        /// <summary>Original saucer glyph (saucer hull, cockpit dome, three landing lights) in a -1..1 box.</summary>
        private static float SaucerGlyph(Vector2 q)
        {
            float hull = 1f - Smooth(0.9f, 1.0f, new Vector2(q.x / 0.95f, (q.y + 0.05f) / 0.26f).magnitude);
            float dome = 1f - Smooth(0.92f, 1.0f, new Vector2(q.x / 0.42f, (q.y - 0.18f) / 0.36f).magnitude);
            dome *= Smooth(0.14f, 0.18f, q.y);
            float cut = Smooth(0.03f, 0.06f, Mathf.Abs(q.y + 0.05f)); // centre band line
            float shape = Mathf.Max(hull * cut, dome);
            for (int i = -1; i <= 1; i++)
            {
                float light = 1f - Smooth(0.07f, 0.1f, Vector2.Distance(q, new Vector2(i * 0.42f, -0.48f)));
                shape = Mathf.Max(shape, light);
            }

            return Mathf.Clamp01(shape);
        }

        /// <summary>2 x 2 flipbook of hologram read-outs, white on transparent: globe, charts, radar, saucer + data.</summary>
        private static Color HoloPixel(float u, float v)
        {
            int frame = (u < 0.5f ? 0 : 1) + (v >= 0.5f ? 0 : 2);
            var q = new Vector2(Mathf.Repeat(u, 0.5f) * 4f - 1f, Mathf.Repeat(v, 0.5f) * 4f - 1f); // -1..1 per cell
            float a = 0f;
            const float w = 0.025f;
            float border = Mathf.Max(Mathf.Abs(q.x), Mathf.Abs(q.y));
            a = Mathf.Max(a, Band(border, 0.9f, 0.94f, 0.01f) * 0.8f);
            switch (frame)
            {
                case 0:
                    float r = q.magnitude;
                    a = Mathf.Max(a, Band(r, 0.68f - w, 0.68f + w, 0.01f));
                    for (int i = 1; i <= 2; i++)
                    {
                        float ex = new Vector2(q.x / (0.68f * i / 3f), q.y / 0.68f).magnitude;
                        a = Mathf.Max(a, Band(ex, 1f - w * 2f, 1f + w * 2f, 0.02f) * (r < 0.7f ? 0.8f : 0f));
                    }

                    foreach (float lat in new[] { -0.4f, 0f, 0.4f })
                    {
                        a = Mathf.Max(a, Band(Mathf.Abs(q.y - lat), 0f, w, 0.01f) * (r < 0.68f ? 0.7f : 0f));
                    }

                    break;
                case 1:
                    for (int i = 0; i < 5; i++)
                    {
                        float x0 = -0.7f + i * 0.3f;
                        float h = 0.25f + 0.9f * Hash(i, 7);
                        float bar = Band(q.x, x0, x0 + 0.18f, 0.01f) * Band(q.y, -0.75f, -0.75f + h, 0.01f);
                        a = Mathf.Max(a, bar * 0.75f);
                    }

                    float graph = 0.35f + 0.25f * Mathf.Sin(q.x * 5f) * Mathf.Cos(q.x * 2.3f);
                    a = Mathf.Max(a, Band(Mathf.Abs(q.y - graph), 0f, w, 0.012f) * (Mathf.Abs(q.x) < 0.8f ? 1f : 0f));
                    break;
                case 2:
                    float rr = q.magnitude;
                    for (int i = 1; i <= 3; i++)
                    {
                        a = Mathf.Max(a, Band(Mathf.Abs(rr - i * 0.25f), 0f, w * 0.8f, 0.01f) * 0.8f);
                    }

                    a = Mathf.Max(a, (Band(Mathf.Abs(q.x), 0f, w * 0.6f, 0.01f) + Band(Mathf.Abs(q.y), 0f, w * 0.6f, 0.01f)) * (rr < 0.78f ? 0.6f : 0f));
                    float ang = Mathf.Repeat(Mathf.Atan2(q.y, q.x) / (Mathf.PI * 2f) + 0.25f, 1f);
                    a = Mathf.Max(a, (1f - ang) * (1f - ang) * 0.55f * (rr < 0.76f ? 1f : 0f) * (ang < 0.3f ? 1f : 0f));
                    a = Mathf.Max(a, 1f - Smooth(0.04f, 0.07f, Vector2.Distance(q, new Vector2(0.3f, 0.35f))));
                    a = Mathf.Max(a, 1f - Smooth(0.04f, 0.07f, Vector2.Distance(q, new Vector2(-0.42f, -0.2f))));
                    break;
                default:
                    a = Mathf.Max(a, SaucerGlyph((q - new Vector2(0f, 0.32f)) / 0.62f));
                    for (int i = 0; i < 3; i++)
                    {
                        float y0 = -0.25f - i * 0.2f;
                        float len = 0.4f + 0.9f * Hash(i, 3);
                        a = Mathf.Max(a, Band(q.y, y0 - 0.04f, y0 + 0.04f, 0.01f) * Band(q.x, -0.75f, -0.75f + len, 0.01f) * 0.8f);
                    }

                    break;
            }

            return new Color(1f, 1f, 1f, Mathf.Clamp01(a));
        }

        /// <summary>Energy fence: bright bottom / top edges, faint middle, thin vertical lines (U scrolls).</summary>
        private static Color ShieldPixel(float u, float v)
        {
            float edges = Mathf.Pow(1f - v, 6f) * 0.9f + Mathf.Pow(v, 10f) * 0.7f;
            float lines = 1f - Smooth(0.02f, 0.06f, Mathf.Abs(Mathf.Repeat(u * 6f + 0.5f, 1f) - 0.5f));
            float body = 0.04f + 0.2f * lines * (0.35f + 0.65f * (1f - v));
            return new Color(1f, 1f, 1f, Mathf.Clamp01(edges + body));
        }

        /// <summary>One soft dash per tile (chasing lights).</summary>
        private static Color DashPixel(float u, float v)
        {
            float d = Band(u, 0.25f, 0.75f, 0.12f) * Band(v, 0.15f, 0.85f, 0.1f);
            return new Color(1f, 1f, 1f, d);
        }

        private static Color HazardPixel(float u, float v)
        {
            float s = Mathf.Repeat((u + v) * 2f, 1f);
            float t = Band(s, 0.0f, 0.5f, 0.02f) + Band(s, 1.0f, 1.5f, 0.02f);
            return Color.Lerp(new Color(0.13f, 0.13f, 0.17f, 1f), new Color(1f, 0.78f, 0.16f, 1f), Mathf.Clamp01(t));
        }

        // ------------------------------------------------------------------ materials

        private static void CreateMaterials()
        {
            EditorFolderUtility.EnsureFolder(MaterialFolder);
            _metal = Lit("M_BaseHQ_MetalPrimary", Hex(0x9FAED3), 0.45f, 0.52f);
            _metalPanel = Lit("M_BaseHQ_MetalPrimary_Panel", Hex(0xB3C0E2), 0.35f, 0.5f, _texPanel);
            _purple = Lit("M_BaseHQ_MetalSecondary", Hex(0x5038A8), 0.35f, 0.55f);
            _purplePanel = Lit("M_BaseHQ_MetalSecondary_Panel", Hex(0x7A5ACB), 0.3f, 0.55f, _texPanel);
            _darkMetal = Lit("M_BaseHQ_DarkMetal", Hex(0x343B4E), 0.45f, 0.5f);
            _gold = Lit("M_BaseHQ_GoldTrim", Hex(0xF2B640), 0.75f, 0.62f);
            _white = Lit("M_BaseHQ_WhiteEnamel", Hex(0xEEF2FA), 0.05f, 0.62f);
            _rubber = Lit("M_BaseHQ_Cable", Hex(0x1E2230), 0.1f, 0.35f);
            _floor = Lit("M_BaseHQ_Floor", Color.white, 0.1f, 0.3f, _texFloor);
            _deck = Lit("M_BaseHQ_DeckPlates", Color.white, 0.25f, 0.42f, _texDeck, new Vector2(1f, 1f));
            _hazard = Lit("M_BaseHQ_Hazard", Color.white, 0.1f, 0.4f, _texHazard, new Vector2(6f, 1f));
            _crateWood = Lit("M_BaseHQ_CargoWood", Hex(0xB98552), 0f, 0.25f);
            _plant = Lit("M_BaseHQ_AlienPlant", Hex(0x2F8F7A), 0f, 0.4f, null, default, Hex(0x0E4A40));
            _hay = Lit("M_BaseHQ_Hay", Hex(0xE2BE5A), 0f, 0.15f);
            _water = Lit("M_BaseHQ_SampleWater", Hex(0x48D6F0), 0.1f, 0.9f, null, default, Hex(0x0B5866), 0.7f);
            _produce = Lit("M_BaseHQ_Produce", Hex(0xE8552E), 0f, 0.55f);
            _padTop = Lit("M_BaseHQ_PadTop", Color.white, 0.3f, 0.5f, _texPad);
            _cockpit = Lit("M_BaseHQ_CockpitGlass", Hex(0x1D4E6E), 0.35f, 0.92f);
            _titanium = Lit("M_BaseHQ_Titanium", Hex(0xC3CBDC), 0.6f, 0.6f);

            SkirtMaterials[(int)BaseTheme.Forest] = Lit("M_BaseHQ_Skirt_Forest", Hex(0x5E6B5A), 0f, 0.18f);
            SkirtMaterials[(int)BaseTheme.Farm] = Lit("M_BaseHQ_Skirt_Farm", Hex(0x8A6A48), 0f, 0.15f);
            SkirtMaterials[(int)BaseTheme.Coastal] = Lit("M_BaseHQ_Skirt_Coastal", Hex(0xE4D6B6), 0f, 0.2f);
            SkirtMaterials[(int)BaseTheme.NeonCity] = Lit("M_BaseHQ_Skirt_NeonCity", Hex(0x2A2E3A), 0.15f, 0.4f);

            _energyCyan = Energy("M_BaseHQ_EnergyCyan", Hex(0x34D8FF) * 1.5f, null, EnergyBlend.Opaque, pulseSpeed: 0.45f, pulseAmount: 0.3f);
            _energyMagenta = Energy("M_BaseHQ_EnergyMagenta", Hex(0xFF4FD8) * 2.4f, null, EnergyBlend.Opaque, pulseSpeed: 0.6f, pulseAmount: 0.2f, alert: 0.5f);
            // Windows, door seams and the energy core share the cyan energy material (one batch instead of three).
            _window = _energyCyan;
            _core = _energyCyan;
            // Flange light strip and every beacon share one signal-light material: slow pulse with three soft
            // waves running around (calm, never a full-fence blink) and full red response to base damage.
            _lightStrip = Energy("M_BaseHQ_SignalLights", Hex(0x34DCFF) * 1.9f, null, EnergyBlend.Opaque, pulseSpeed: 0.35f, pulseAmount: 0.45f, runningWaves: 3f, alert: 1f);
            _beacon = _lightStrip;
            _shield = Energy("M_BaseHQ_ShieldFence", Hex(0x2CC6FF) * 0.8f, _texLines, EnergyBlend.Additive, pulseSpeed: 0.25f, pulseAmount: 0.3f, alert: 0.7f);
            _shield.SetVector("_Scroll", new Vector4(0.12f, 0f, 0f, 0f));
            _shield.SetFloat("_Cull", (float)CullMode.Off);
            _hologram = Energy("M_BaseHQ_Hologram", Hex(0x3FDCFF) * 1.3f, _texHolo, EnergyBlend.Additive, scanlines: 40f);
            _hologram.SetVector("_Flipbook", new Vector4(2f, 2f, 0.35f, 0f));
            _hologram.SetFloat("_Cull", (float)CullMode.Off);
            _screen = _hologram; // console screens: additive read-outs on their dark frames, same batch as the holograms
            _padRing = Energy("M_BaseHQ_PadRunningLights", Hex(0x3FE2FF) * 2.0f, _texDash, EnergyBlend.Additive);
            _padRing.SetVector("_Scroll", new Vector4(-0.6f, 0f, 0f, 0f));
            _padGlyph = Energy("M_BaseHQ_PadGlyph", Hex(0x7CF6FF) * 1.3f, _texHolo, EnergyBlend.Additive, pulseSpeed: 0.4f, pulseAmount: 0.4f);
            _padGlyph.SetTextureScale("_MainTex", new Vector2(0.5f, 0.5f));
            _padGlyph.SetTextureOffset("_MainTex", new Vector2(0.5f, 0f));

            // Perimeter fence field: blue-violet energy lines drifting sideways (additive, double sided, reacts to damage).
            _fenceField = Energy("M_BaseHQ_FenceField", Hex(0x7A6BFF) * 0.85f, _texLines, EnergyBlend.Additive, pulseSpeed: 0.3f, pulseAmount: 0.35f, alert: 0.7f);
            _fenceField.SetVector("_Scroll", new Vector4(0.1f, 0f, 0f, 0f));
            _fenceField.SetFloat("_Cull", (float)CullMode.Off);
            // Parked craft engines: soft cyan idle throb.
            _engineGlow = Energy("M_BaseHQ_EngineGlow", Hex(0x3BE6FF) * 2.2f, null, EnergyBlend.Opaque, pulseSpeed: 0.8f, pulseAmount: 0.35f);

            _glassDome = DomeMaterial("M_BaseHQ_GlassDome");
            CreatePalette();
            CreatePanelAtlas();
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------ palette (one material for all flat colours)

        private static Material _palette;
        private static readonly System.Collections.Generic.Dictionary<Material, Vector2> PaletteUv =
            new System.Collections.Generic.Dictionary<Material, Vector2>();

        private const int PaletteCells = 4;   // 4 x 4 colours
        private const int PaletteCellPx = 8;

        /// <summary>The flat-colour Lit materials above are modelling handles only: at save time every sub-mesh using
        /// one of them is merged into a single sub-mesh drawn with M_BaseHQ_Palette (albedo + metallic/smoothness
        /// palettes, 32 px, point sampled, no mips), its vertices' UVs pointing at the colour's cell. One material for
        /// all painted metal = one batch after static batching instead of ten.</summary>
        /// <summary>Palette cell order. Append only: existing meshes keep pointing at their cells.</summary>
        private static Material[] PaletteEntries() =>
            new[] { _metal, _purple, _darkMetal, _gold, _white, _rubber, _crateWood, _hay, _produce, _plant, _cockpit, _titanium };

        private static void CreatePalette()
        {
            Material[] entries = PaletteEntries();
            int size = PaletteCells * PaletteCellPx;
            var albedo = new Color[size * size];
            var metalGloss = new Color[size * size];
            PaletteUv.Clear();
            for (int i = 0; i < PaletteCells * PaletteCells; i++)
            {
                Material source = i < entries.Length ? entries[i] : null;
                Color color = source != null ? source.GetColor("_BaseColor") : Color.magenta;
                float metallic = source != null ? source.GetFloat("_Metallic") : 0f;
                float smoothness = source != null ? source.GetFloat("_Smoothness") : 0f;
                int cx = i % PaletteCells, cy = i / PaletteCells;
                for (int y = 0; y < PaletteCellPx; y++)
                {
                    for (int x = 0; x < PaletteCellPx; x++)
                    {
                        int index = (cy * PaletteCellPx + y) * size + cx * PaletteCellPx + x;
                        albedo[index] = new Color(color.r, color.g, color.b, 1f);
                        metalGloss[index] = new Color(metallic, metallic, metallic, smoothness);
                    }
                }

                if (source != null)
                {
                    PaletteUv[source] = new Vector2((cx + 0.5f) / PaletteCells, (cy + 0.5f) / PaletteCells);
                }
            }

            Texture2D albedoTex = SavePalette("T_BaseHQ_Palette", size, albedo, true);
            Texture2D glossTex = SavePalette("T_BaseHQ_Palette_MetalGloss", size, metalGloss, false);
            _palette = Lit("M_BaseHQ_Palette", Color.white, 1f, 1f, albedoTex);
            _palette.SetTexture("_MetallicGlossMap", glossTex);
            _palette.EnableKeyword("_METALLICSPECGLOSSMAP");
            _palette.SetFloat("_SmoothnessTextureChannel", 0f);
            _palette.SetFloat("_Smoothness", 1f);
            EditorUtility.SetDirty(_palette);
        }

        private static Texture2D SavePalette(string name, int size, Color[] pixels, bool srgb)
        {
            string path = $"{TextureFolder}/{name}.png";
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false, !srgb);
            texture.SetPixels(pixels);
            texture.Apply(false);
            File.WriteAllBytes(path, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = srgb;
            importer.alphaSource = srgb ? TextureImporterAlphaSource.None : TextureImporterAlphaSource.FromInput;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 32;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android",
                overridden = true,
                maxTextureSize = 32,
                format = TextureImporterFormat.RGBA32,
            });
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static readonly System.Collections.Generic.Dictionary<Mesh, Material[]> PaletteDone =
            new System.Collections.Generic.Dictionary<Mesh, Material[]>();

        // Panel atlas: the silver and the purple panel materials become two halves of one pre-tinted texture.
        private static Material _panelAtlas;
        private static readonly System.Collections.Generic.Dictionary<Material, Rect> AtlasRect =
            new System.Collections.Generic.Dictionary<Material, Rect>();

        private static void CreatePanelAtlas()
        {
            // 2 x 2 cells of 256 px (512 px square: power of two, so ASTC + mips work on Android).
            const int cell = 256;
            const int size = cell * 2;
            Material[] entries = { _metalPanel, _purplePanel, _hazard };
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false, false);
            var pixels = new Color[size * size];
            AtlasRect.Clear();
            for (int e = 0; e < 4; e++)
            {
                int cx = e % 2, cy = e / 2;
                Material entry = e < entries.Length ? entries[e] : null;
                Color tint = entry != null ? entry.GetColor("_BaseColor") : Color.gray;
                for (int y = 0; y < cell; y++)
                {
                    for (int x = 0; x < cell; x++)
                    {
                        float u = (x + 0.5f) / cell, v = (y + 0.5f) / cell;
                        // The hazard cell is pre-tiled 6 x 1 (what its material tiling used to do).
                        Color g = entry == _hazard ? HazardPixel(Mathf.Repeat(u * 6f, 1f), v) : PanelPixel(u, v);
                        pixels[(cy * cell + y) * size + cx * cell + x] = new Color(g.r * tint.r, g.g * tint.g, g.b * tint.b, 1f);
                    }
                }

                if (entry != null)
                {
                    // 3 px inset so mip levels never bleed the neighbour's colour into a cell border.
                    float inset = 3f / size;
                    AtlasRect[entry] = new Rect(cx * 0.5f + inset, cy * 0.5f + inset, 0.5f - inset * 2f, 0.5f - inset * 2f);
                }
            }

            texture.SetPixels(pixels);
            texture.Apply(false);
            string path = $"{TextureFolder}/T_BaseHQ_PanelAtlas.png";
            File.WriteAllBytes(path, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.mipmapEnabled = true;
            importer.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 4;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 512;
            importer.textureCompression = TextureImporterCompression.Compressed;
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android",
                overridden = true,
                maxTextureSize = 512,
                format = TextureImporterFormat.ASTC_4x4,
                compressionQuality = 100,
            });
            importer.SaveAndReimport();
            _panelAtlas = Lit("M_BaseHQ_PanelAtlas", Color.white, 0.32f, 0.52f, AssetDatabase.LoadAssetAtPath<Texture2D>(path));
        }

        /// <summary>Merges the renderer's flat-colour sub-meshes into one palette sub-mesh and its panel sub-meshes into
        /// one atlas sub-mesh (in place, once per mesh, UVs rewritten). Every other material is left as it is.</summary>
        private static void ApplyPalette(MeshFilter filter)
        {
            var renderer = filter.GetComponent<MeshRenderer>();
            Mesh mesh = filter.sharedMesh;
            if (renderer == null || mesh == null || AssetDatabase.Contains(mesh))
            {
                return;
            }

            if (PaletteDone.TryGetValue(mesh, out Material[] done))
            {
                renderer.sharedMaterials = done;
                return;
            }

            Material[] materials = renderer.sharedMaterials;
            Vector2[] uvs = mesh.uv;
            var triangles = new System.Collections.Generic.List<System.Collections.Generic.List<int>>();
            var newMaterials = new System.Collections.Generic.List<Material>();
            bool changed = false;

            System.Collections.Generic.List<int> Target(Material material)
            {
                int index = newMaterials.IndexOf(material);
                if (index < 0)
                {
                    newMaterials.Add(material);
                    triangles.Add(new System.Collections.Generic.List<int>());
                    index = newMaterials.Count - 1;
                }

                return triangles[index];
            }

            var remapped = new System.Collections.Generic.HashSet<int>();
            for (int i = 0; i < mesh.subMeshCount && i < materials.Length; i++)
            {
                int[] tris = mesh.GetTriangles(i);
                Material material = materials[i];
                if (material != null && PaletteUv.TryGetValue(material, out Vector2 uv))
                {
                    foreach (int index in tris)
                    {
                        uvs[index] = uv;
                    }

                    Target(_palette).AddRange(tris);
                    changed = true;
                }
                else if (material != null && AtlasRect.TryGetValue(material, out Rect rect))
                {
                    foreach (int index in tris)
                    {
                        if (remapped.Add(index))
                        {
                            Vector2 local = uvs[index];
                            uvs[index] = new Vector2(rect.x + Mathf.Clamp01(local.x) * rect.width, rect.y + Mathf.Clamp01(local.y) * rect.height);
                        }
                    }

                    Target(_panelAtlas).AddRange(tris);
                    changed = true;
                }
                else
                {
                    Target(material).AddRange(tris);
                }
            }

            if (changed)
            {
                mesh.uv = uvs;
                mesh.subMeshCount = triangles.Count;
                for (int i = 0; i < triangles.Count; i++)
                {
                    mesh.SetTriangles(triangles[i], i);
                }

                renderer.sharedMaterials = newMaterials.ToArray();
            }

            PaletteDone[mesh] = renderer.sharedMaterials;
        }

        /// <summary>For meshes built outside a prefab build (the level integrator's fence / floor): loads the saved
        /// materials and the palette / atlas lookups without repainting any texture.</summary>
        internal static void LoadMaterialLookups()
        {
            Material Load(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{MaterialFolder}/{name}.mat");
            _metal = Load("M_BaseHQ_MetalPrimary");
            _metalPanel = Load("M_BaseHQ_MetalPrimary_Panel");
            _purple = Load("M_BaseHQ_MetalSecondary");
            _purplePanel = Load("M_BaseHQ_MetalSecondary_Panel");
            _darkMetal = Load("M_BaseHQ_DarkMetal");
            _gold = Load("M_BaseHQ_GoldTrim");
            _white = Load("M_BaseHQ_WhiteEnamel");
            _rubber = Load("M_BaseHQ_Cable");
            _floor = Load("M_BaseHQ_Floor");
            _deck = Load("M_BaseHQ_DeckPlates");
            _hazard = Load("M_BaseHQ_Hazard");
            _crateWood = Load("M_BaseHQ_CargoWood");
            _plant = Load("M_BaseHQ_AlienPlant");
            _hay = Load("M_BaseHQ_Hay");
            _produce = Load("M_BaseHQ_Produce");
            _cockpit = Load("M_BaseHQ_CockpitGlass");
            _titanium = Load("M_BaseHQ_Titanium");
            _energyCyan = Load("M_BaseHQ_EnergyCyan");
            _window = _energyCyan;
            _core = _energyCyan;
            _energyMagenta = Load("M_BaseHQ_EnergyMagenta");
            _lightStrip = Load("M_BaseHQ_SignalLights");
            _beacon = _lightStrip;
            _shield = Load("M_BaseHQ_ShieldFence");
            _fenceField = Load("M_BaseHQ_FenceField");
            _engineGlow = Load("M_BaseHQ_EngineGlow");
            _hologram = Load("M_BaseHQ_Hologram");
            _screen = _hologram;
            _padRing = Load("M_BaseHQ_PadRunningLights");
            _padGlyph = Load("M_BaseHQ_PadGlyph");
            _glassDome = Load("M_BaseHQ_GlassDome");
            _palette = Load("M_BaseHQ_Palette");
            _panelAtlas = Load("M_BaseHQ_PanelAtlas");

            PaletteUv.Clear();
            Material[] entries = PaletteEntries();
            for (int i = 0; i < entries.Length; i++)
            {
                if (entries[i] != null)
                {
                    PaletteUv[entries[i]] = new Vector2((i % PaletteCells + 0.5f) / PaletteCells, (i / PaletteCells + 0.5f) / PaletteCells);
                }
            }

            AtlasRect.Clear();
            Material[] atlas = { _metalPanel, _purplePanel, _hazard };
            float inset = 3f / 512f;
            for (int e = 0; e < atlas.Length; e++)
            {
                if (atlas[e] != null)
                {
                    AtlasRect[atlas[e]] = new Rect((e % 2) * 0.5f + inset, (e / 2) * 0.5f + inset, 0.5f - inset * 2f, 0.5f - inset * 2f);
                }
            }

            PaletteDone.Clear();
        }

        /// <summary>Palette / atlas merge for a scene mesh (call <see cref="LoadMaterialLookups"/> first).</summary>
        internal static void PaletteMerge(MeshFilter filter) => ApplyPalette(filter);

        /// <summary>Materials by short key for the level integrator's procedural meshes.</summary>
        internal static Material Mat(string key)
        {
            switch (key)
            {
                case "metal": return _metal;
                case "purple": return _purple;
                case "dark": return _darkMetal;
                case "gold": return _gold;
                case "white": return _white;
                case "titanium": return _titanium;
                case "rubber": return _rubber;
                case "deck": return _deck;
                case "floor": return _floor;
                case "hazard": return _hazard;
                case "cyan": return _energyCyan;
                case "magenta": return _energyMagenta;
                case "beacon": return _beacon;
                case "field": return _fenceField;
                case "padRing": return _padRing;
                case "glyph": return _padGlyph;
                case "holo": return _hologram;
                case "engine": return _engineGlow;
                case "panel": return _metalPanel;
                case "purplePanel": return _purplePanel;
                default: return null;
            }
        }

        private enum EnergyBlend
        {
            Opaque,
            Additive,
            Alpha,
        }

        private static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);

        private static Material LoadOrCreate(string name, Shader shader)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = shader;
            return material;
        }

        private static Material Lit(string name, Color color, float metallic, float smoothness, Texture2D texture = null,
            Vector2 tiling = default, Color emission = default, float alpha = 1f)
        {
            Material material = LoadOrCreate(name, Shader.Find("Universal Render Pipeline/Lit"));
            color.a = alpha;
            material.SetColor("_BaseColor", color);
            material.SetTexture("_BaseMap", texture);
            material.SetTextureScale("_BaseMap", tiling == default ? Vector2.one : tiling);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            bool emissive = emission.maxColorComponent > 0.001f;
            material.SetColor("_EmissionColor", emissive ? emission : Color.black);
            if (emissive)
            {
                material.EnableKeyword("_EMISSION");
            }
            else
            {
                material.DisableKeyword("_EMISSION");
            }

            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            bool transparent = alpha < 0.999f;
            material.SetFloat("_Surface", transparent ? 1f : 0f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", transparent ? (float)BlendMode.SrcAlpha : (float)BlendMode.One);
            material.SetFloat("_DstBlend", transparent ? (float)BlendMode.OneMinusSrcAlpha : (float)BlendMode.Zero);
            material.SetFloat("_ZWrite", transparent ? 0f : 1f);
            if (transparent)
            {
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.renderQueue = (int)RenderQueue.Transparent;
                material.SetOverrideTag("RenderType", "Transparent");
            }
            else
            {
                material.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.renderQueue = -1;
                material.SetOverrideTag("RenderType", "Opaque");
            }

            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material Energy(string name, Color hdr, Texture2D mask, EnergyBlend blend, float pulseSpeed = 0f,
            float pulseAmount = 0f, float runningWaves = 0f, float scanlines = 0f, float alert = 0f)
        {
            Material material = LoadOrCreate(name, Shader.Find("AlienDefense/BaseHQ Energy"));
            material.SetColor("_Color", hdr);
            material.SetTexture("_MainTex", mask);
            material.SetTextureScale("_MainTex", Vector2.one);
            material.SetTextureOffset("_MainTex", Vector2.zero);
            material.SetVector("_Scroll", Vector4.zero);
            material.SetFloat("_PulseSpeed", pulseSpeed);
            material.SetFloat("_PulseAmount", pulseAmount);
            material.SetFloat("_PulsePhaseByU", runningWaves);
            material.SetFloat("_Scanlines", scanlines);
            material.SetVector("_Flipbook", new Vector4(1f, 1f, 0f, 0f));
            material.SetFloat("_FresnelEdge", 0f);
            material.SetFloat("_AlertResponse", alert);
            material.SetFloat("_Alpha", 1f);
            material.SetFloat("_Cull", (float)CullMode.Back);
            switch (blend)
            {
                case EnergyBlend.Opaque:
                    material.SetFloat("_SrcBlend", (float)BlendMode.One);
                    material.SetFloat("_DstBlend", (float)BlendMode.Zero);
                    material.SetFloat("_ZWrite", 1f);
                    material.renderQueue = (int)RenderQueue.Geometry;
                    material.SetOverrideTag("RenderType", "Opaque");
                    break;
                case EnergyBlend.Additive:
                    material.SetFloat("_SrcBlend", (float)BlendMode.One);
                    material.SetFloat("_DstBlend", (float)BlendMode.One);
                    material.SetFloat("_ZWrite", 0f);
                    material.renderQueue = (int)RenderQueue.Transparent + 10;
                    material.SetOverrideTag("RenderType", "Transparent");
                    break;
                default:
                    material.SetFloat("_SrcBlend", (float)BlendMode.One);
                    material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                    material.SetFloat("_ZWrite", 0f);
                    material.renderQueue = (int)RenderQueue.Transparent - 10;
                    material.SetOverrideTag("RenderType", "Transparent");
                    break;
            }

            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material DomeMaterial(string name)
        {
            Material material = LoadOrCreate(name, Shader.Find("AlienDefense/BaseHQ Glass Dome"));
            material.SetColor("_Tint", new Color(0.55f, 0.92f, 1f, 1f));
            material.SetFloat("_CenterAlpha", 0.05f);
            material.SetFloat("_RimAlpha", 0.5f);
            material.SetFloat("_RimPower", 2.6f);
            material.SetColor("_RimColor", new Color(0.35f, 1.1f, 1.4f, 1f));
            material.SetColor("_GridColor", new Color(0.45f, 1.3f, 1.6f, 1f));
            material.SetFloat("_GridU", 16f);
            material.SetFloat("_GridV", 6f);
            material.SetFloat("_GridWidth", 0.6f);
            material.SetFloat("_GridTopFade", 0.8f);
            material.SetFloat("_SweepSpeed", 0.12f);
            material.SetFloat("_SpecPower", 90f);
            material.SetFloat("_SpecStrength", 0.55f);
            material.renderQueue = (int)RenderQueue.Transparent;
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
