using System.Collections.Generic;
using AlienDefense.Meta.Saucers;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AlienDefense.EditorTools.Saucers
{
    /// <summary>Offline premium cartoon card artwork for the Galactic Saucer Collection (v2, 2026-11-29). Per saucer:
    /// 1. the real showcase UFO (UFO_ProfilePreview + SaucerVisual) is posed in a temporary scene, pilot and particles
    ///    hidden; its URP Lit materials are swapped - for this render only - for "Hidden/AlienDefense/SaucerCardToon"
    ///    instances (coloured cel shadow, toy gloss, rim, cartoon chrome band) with a fixed artwork light; glass gets a
    ///    brighter highlight copy. No gameplay material asset is touched; instances are destroyed afterwards.
    /// 2. rendered supersampled (2200 px) on transparency at an elevated three-quarter front view, re-rendered farther
    ///    away if any part touches the frame, then cropped to its alpha bounds;
    /// 3. composited at 1024 px: deep sci-fi radial background + theme halo + a few themed motes, the identity-green
    ///    tractor beam with rings, soft outer glow, dark cartoon outline, painted top-left edge highlight, the saucer
    ///    scaled to ~84 % of the width, bloom, colour grade, vignette, rounded corners (transparent).
    /// Also returns the transparent saucer illustration (no background) for icons. Nothing here runs in the game.</summary>
    public static class SaucerCardArtRenderer
    {
        public const int Size = 1024;
        private static readonly Color BeamGreen = new Color(0.36f, 1f, 0.52f); // AlienDefense identity green (never hue-shift)
        private static readonly Quaternion CameraRotation = Quaternion.Euler(26f, 205f, 0f);

        public sealed class Result
        {
            public Texture2D Card;
            public Texture2D Illustration;
            public string Note;
        }

        // ================================================================== render

        public static Result Render(Scene scene, SaucerBuilder.Pose pose, SaucerDefinition def, int index, Dictionary<Material, Material> toonCache)
        {
            SaucerBuilder.Apply(pose, def, 1.3f);
            if (pose.Cockpit != null && pose.Cockpit.PilotRenderer != null) pose.Cockpit.PilotRenderer.enabled = false; // the saucer only (user request)
            var hidden = new List<Renderer>();
            foreach (ParticleSystemRenderer p in pose.Root.GetComponentsInChildren<ParticleSystemRenderer>(true))
            {
                if (p.enabled) { p.enabled = false; hidden.Add(p); }
            }

            var restore = SwapToToon(pose.Root, def, toonCache);
            Texture2D raw = null;
            string note = string.Empty;
            try
            {
                Bounds b = SaucerBuilder.Bounds(pose.Root);
                float k = 2.5f;
                for (int attempt = 0; attempt < 4; attempt++)
                {
                    if (raw != null) Object.DestroyImmediate(raw);
                    raw = SaucerBuilder.Render(scene, b.center, CameraRotation, b.extents.magnitude * k, 30f, 1100, 1100, true);
                    if (!TouchesEdge(raw)) break;
                    k += 0.3f;
                    note = "re-framed x" + (attempt + 1);
                }
            }
            finally
            {
                foreach (KeyValuePair<Renderer, Material[]> r in restore) if (r.Key != null) r.Key.sharedMaterials = r.Value;
                foreach (Renderer r in hidden) if (r != null) r.enabled = true;
            }

            RectInt box = AlphaBounds(raw);
            var result = Compose(raw, box, def, index);
            result.Note = note;
            Object.DestroyImmediate(raw);
            return result;
        }

        // ================================================================== toon swap (render only)

        private static Dictionary<Renderer, Material[]> SwapToToon(GameObject root, SaucerDefinition def, Dictionary<Material, Material> cache)
        {
            var restore = new Dictionary<Renderer, Material[]>();
            Shader toon = Shader.Find("Hidden/AlienDefense/SaucerCardToon");
            Vector3 light = (CameraRotation * new Vector3(-0.55f, 0.75f, -0.4f)).normalized;
            Color rim = Color.Lerp(Color.white, def.ThemeColor, 0.3f);
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(false))
            {
                if (r is ParticleSystemRenderer || !r.enabled || r.forceRenderingOff) continue;
                Material[] original = r.sharedMaterials;
                var swapped = new Material[original.Length];
                bool changed = false;
                for (int i = 0; i < original.Length; i++)
                {
                    Material src = original[i];
                    swapped[i] = src;
                    if (src == null || src.shader == null) continue;
                    if (!cache.TryGetValue(src, out Material art))
                    {
                        art = MakeArtMaterial(src, toon);
                        cache[src] = art;
                    }

                    if (art == null) continue;
                    if (art.shader == toon)
                    {
                        art.SetVector("_LightDir", light);
                        art.SetColor("_RimColor", rim);
                    }

                    swapped[i] = art;
                    changed = true;
                }

                if (!changed) continue;
                restore[r] = original;
                r.sharedMaterials = swapped;
            }

            return restore;
        }

        private static Material MakeArtMaterial(Material src, Shader toon)
        {
            string shader = src.shader.name;
            if (shader == "Universal Render Pipeline/Lit" && toon != null)
            {
                var m = new Material(toon) { hideFlags = HideFlags.HideAndDontSave, name = src.name + " (CardToon)" };
                Texture tex = src.HasProperty("_BaseMap") ? src.GetTexture("_BaseMap") : null;
                m.SetTexture("_BaseMap", tex);
                if (tex != null)
                {
                    m.SetTextureScale("_BaseMap", src.GetTextureScale("_BaseMap"));
                    m.SetTextureOffset("_BaseMap", src.GetTextureOffset("_BaseMap"));
                }

                bool panels = tex != null && tex.name.StartsWith("T_Saucer_Panels");
                m.SetFloat("_MapStrength", tex == null ? 0f : panels ? 0.28f : 0.85f); // soft panel lines, keep painted textures
                m.SetColor("_BaseColor", src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor") : Color.white);
                float metallic = src.HasProperty("_Metallic") ? src.GetFloat("_Metallic") : 0f;
                float smooth = src.HasProperty("_Smoothness") ? src.GetFloat("_Smoothness") : 0.5f;
                m.SetFloat("_Metallic", Mathf.Clamp01(metallic));
                m.SetFloat("_SpecPower", Mathf.Lerp(14f, 80f, smooth));
                m.SetFloat("_SpecStrength", Mathf.Lerp(0.25f, 0.6f, smooth));
                Color baseColor = src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor") : Color.white;
                float peak = Mathf.Max(baseColor.r, Mathf.Max(baseColor.g, baseColor.b));
                if (peak > 0.82f) m.SetColor("_BaseColor", baseColor * (0.82f / peak)); // near-white paint: keep room for the gloss
                if (src.IsKeywordEnabled("_EMISSION") && src.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", src.GetColor("_EmissionColor"));
                return m;
            }

            if (shader == "AlienDefense/Saucer Pearl" && toon != null)
            {
                // pearl armour: cel-shaded soft lavender-white with a metallic band (its view-angle sheen comes back as the rim)
                var m = new Material(toon) { hideFlags = HideFlags.HideAndDontSave, name = src.name + " (CardToonPearl)" };
                m.SetTexture("_BaseMap", src.GetTexture("_BaseMap"));
                m.SetTextureScale("_BaseMap", src.GetTextureScale("_BaseMap"));
                m.SetFloat("_MapStrength", 0.25f);
                m.SetColor("_BaseColor", src.GetColor("_BaseColor") * new Color(0.86f, 0.85f, 0.95f));
                m.SetColor("_ShadowColor", new Color(0.55f, 0.5f, 0.85f));
                m.SetFloat("_Metallic", 0.35f);
                m.SetFloat("_SpecPower", 60f);
                m.SetFloat("_SpecStrength", 0.5f);
                m.SetFloat("_RimStrength", 1.1f);
                return m;
            }

            if (shader == "AlienDefense/UFO Cockpit Glass")
            {
                var m = new Material(src) { hideFlags = HideFlags.HideAndDontSave, name = src.name + " (CardGlass)" };
                m.SetFloat("_HighlightStrength", 0.75f);
                m.SetFloat("_SpecStrength", 0.45f);
                m.SetFloat("_CenterAlpha", Mathf.Min(0.22f, src.GetFloat("_CenterAlpha") + 0.04f));
                m.SetFloat("_ReflectStrength", 0.3f);
                return m;
            }

            return null; // energy / pearl / other shaders render as authored
        }

        public static void DestroyCache(Dictionary<Material, Material> cache)
        {
            foreach (Material m in cache.Values) if (m != null) Object.DestroyImmediate(m);
            cache.Clear();
        }

        // ================================================================== framing

        private static bool TouchesEdge(Texture2D t)
        {
            Color32[] px = t.GetPixels32();
            int w = t.width, h = t.height;
            const int m = 3;
            for (int x = 0; x < w; x++)
            {
                for (int y = 0; y < m; y++) if (px[x + y * w].a > 8 || px[x + (h - 1 - y) * w].a > 8) return true;
            }

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < m; x++) if (px[x + y * w].a > 8 || px[w - 1 - x + y * w].a > 8) return true;
            }

            return false;
        }

        private static RectInt AlphaBounds(Texture2D t)
        {
            Color32[] px = t.GetPixels32();
            int w = t.width, h = t.height, x0 = w, y0 = h, x1 = -1, y1 = -1;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (px[x + y * w].a < 6) continue;
                if (x < x0) x0 = x;
                if (x > x1) x1 = x;
                if (y < y0) y0 = y;
                if (y > y1) y1 = y;
            }

            return x1 < 0 ? new RectInt(0, 0, w, h) : new RectInt(x0, y0, x1 - x0 + 1, y1 - y0 + 1);
        }

        // ================================================================== compositing

        private static Result Compose(Texture2D raw, RectInt box, SaucerDefinition def, int index)
        {
            const int n = Size;
            Color theme = def.ThemeColor;
            float scale = Mathf.Min(n * 0.84f / box.width, n * 0.6f / box.height);
            float ufoW = box.width * scale, ufoH = box.height * scale;
            float cx = n * 0.5f, cy = n * 0.585f; // centre of the saucer (texture space, y up): beam room below
            if (cy + ufoH * 0.5f > n - 56f) cy = n - 56f - ufoH * 0.5f;
            float left = cx - ufoW * 0.5f, bottom = cy - ufoH * 0.5f;

            // ---- saucer layer (premultiplied), area-filtered from the supersampled render
            Color[] src = raw.GetPixels();
            int rw = raw.width;
            var ufo = new Color[n * n];
            float inv = 1f / scale;
            for (int y = 0; y < n; y++)
            {
                float sy0 = (y - bottom) * inv + box.y;
                if (sy0 < box.y - 2 || sy0 > box.yMax + 2) continue;
                for (int x = 0; x < n; x++)
                {
                    float sx0 = (x - left) * inv + box.x;
                    if (sx0 < box.x - 2 || sx0 > box.xMax + 2) continue;
                    Color acc = Color.clear;
                    for (int j = 0; j < 3; j++)
                    for (int i = 0; i < 3; i++)
                        acc += Sample(src, rw, raw.height, sx0 + (i - 1) * inv * 0.33f, sy0 + (j - 1) * inv * 0.33f);
                    ufo[x + y * n] = acc / 9f;
                }
            }

            // ---- background
            var px = new Color[n * n];
            Color centre = Color.Lerp(new Color(0.2f, 0.42f, 0.9f), theme, 0.22f);
            Color edge = new Color(0.035f, 0.07f, 0.2f);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x - cx) / n, dy = (y - cy) / n;
                float d = Mathf.Sqrt(dx * dx * 1.1f + dy * dy);
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(d / 0.72f));
                Color c = Color.Lerp(centre, edge, t);
                c = Color.Lerp(c, Color.Lerp(edge, centre, 0.4f), Mathf.Clamp01(1f - y / (n * 0.25f)) * 0.25f);
                px[x + y * n] = c;
            }

            Glow(px, cx, cy, 0.46f * n, Color.Lerp(theme, Color.white, 0.25f), 0.38f);
            Stars(px, index * 13 + 5, 70);
            Motes(px, index, theme);

            // ---- tractor beam behind the saucer: its own beam colour (Galactic Scout = identity green)
            Color beamColor = def != null && def.Beam != null && def.Beam.Enabled ? def.Beam.DisplayColor : BeamGreen;
            Beam(px, cx, bottom + ufoH * 0.42f, ufoW, beamColor);

            // ---- outer glow + outline + saucer + painted edge highlight
            float[] alpha = new float[n * n];
            for (int i = 0; i < alpha.Length; i++) alpha[i] = ufo[i].a;
            float[] glow = BlurAlpha(alpha, n, 8, 3);
            Color glowColor = Color.Lerp(theme, Color.white, 0.45f);
            for (int i = 0; i < px.Length; i++) px[i] = Add(px[i], glowColor, glow[i] * 0.55f);
            float[] dilated = Dilate(alpha, n, 4);
            Color outline = new Color(0.04f, 0.06f, 0.18f);
            for (int i = 0; i < px.Length; i++)
            {
                float o = Mathf.Clamp01(dilated[i] - alpha[i]) * 0.9f;
                if (o > 0f) px[i] = Color.Lerp(px[i], outline, o);
            }

            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int i = x + y * n;
                Color s = ufo[i];
                if (s.a <= 0.001f) continue;
                Color d = px[i];
                Color c = new Color(s.r + d.r * (1f - s.a), s.g + d.g * (1f - s.a), s.b + d.b * (1f - s.a), 1f);
                // painted highlight on the edge facing the light (top-left)
                int lx = Mathf.Clamp(x - 5, 0, n - 1), ly = Mathf.Clamp(y + 5, 0, n - 1);
                float edgeLit = s.a > 0.85f ? Mathf.Clamp01(1f - alpha[lx + ly * n] * 1.6f) : 0f;
                c = Color.Lerp(c, Color.white, edgeLit * 0.24f);
                px[i] = c;
            }

            Sparkles(px, index * 7 + 3, theme, cx, cy, ufoW, ufoH);

            // ---- bloom (bright parts), grade, vignette
            Bloom(px, n);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int i = x + y * n;
                Color c = px[i];
                float l = c.r * 0.299f + c.g * 0.587f + c.b * 0.114f;
                c = Color.Lerp(new Color(l, l, l), c, 1.12f);
                c = new Color(Contrast(c.r), Contrast(c.g), Contrast(c.b));
                float dx = (x - n * 0.5f) / n, dy = (y - n * 0.5f) / n;
                float v = Mathf.Clamp01((Mathf.Sqrt(dx * dx + dy * dy) - 0.42f) / 0.35f);
                c *= 1f - v * 0.42f;
                c.a = 1f;
                px[i] = c;
            }

            // ---- rounded corners
            const float radius = 72f;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = Mathf.Max(Mathf.Abs(x + 0.5f - n * 0.5f) - (n * 0.5f - radius), 0f);
                float dy = Mathf.Max(Mathf.Abs(y + 0.5f - n * 0.5f) - (n * 0.5f - radius), 0f);
                float a = Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
                if (a < 1f) px[x + y * n].a = a;
            }

            var card = new Texture2D(n, n, TextureFormat.RGBA32, false);
            card.SetPixels(px);
            card.Apply();

            // ---- transparent illustration (saucer + outline + highlight, straight alpha)
            var ill = new Color[n * n];
            for (int i = 0; i < ill.Length; i++)
            {
                Color s = ufo[i];
                float o = Mathf.Clamp01(dilated[i] - alpha[i]) * 0.9f;
                float a = s.a + o * (1f - s.a);
                Color c = s + new Color(outline.r, outline.g, outline.b) * o * (1f - s.a);
                ill[i] = a > 0.001f ? new Color(c.r / a, c.g / a, c.b / a, a) : Color.clear;
            }

            var illustration = new Texture2D(n, n, TextureFormat.RGBA32, false);
            illustration.SetPixels(ill);
            illustration.Apply();
            return new Result { Card = card, Illustration = illustration };
        }

        // ================================================================== helpers

        private static float Contrast(float v)
        {
            v = Mathf.Clamp01(v);
            return Mathf.Lerp(v, v * v * (3f - 2f * v), 0.22f);
        }

        private static Color Add(Color d, Color c, float a) => new Color(d.r + c.r * a, d.g + c.g * a, d.b + c.b * a, 1f);

        private static Color Sample(Color[] px, int w, int h, float x, float y)
        {
            x = Mathf.Clamp(x, 0f, w - 1.001f);
            y = Mathf.Clamp(y, 0f, h - 1.001f);
            int x0 = (int)x, y0 = (int)y;
            float fx = x - x0, fy = y - y0;
            Color a = px[x0 + y0 * w], b = px[x0 + 1 + y0 * w], c = px[x0 + (y0 + 1) * w], d = px[x0 + 1 + (y0 + 1) * w];
            return Color.Lerp(Color.Lerp(a, b, fx), Color.Lerp(c, d, fx), fy);
        }

        private static void Glow(Color[] px, float cx, float cy, float radius, Color c, float strength)
        {
            int n = Size;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / radius;
                if (d >= 1f) continue;
                float k = (1f - d) * (1f - d);
                px[x + y * n] = Add(px[x + y * n], c, k * strength);
            }
        }

        private static void Dot(Color[] px, float cx, float cy, float r, Color c, float strength)
        {
            int n = Size;
            int x0 = Mathf.Max(0, (int)(cx - r)), x1 = Mathf.Min(n - 1, (int)(cx + r)), y0 = Mathf.Max(0, (int)(cy - r)), y1 = Mathf.Min(n - 1, (int)(cy + r));
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / r;
                if (d < 1f) px[x + y * n] = Add(px[x + y * n], c, strength * (1f - d) * (1f - d));
            }
        }

        private static void Stars(Color[] px, int seed, int count)
        {
            var rnd = new System.Random(seed);
            for (int i = 0; i < count; i++)
            {
                float x = (float)rnd.NextDouble() * Size, y = (float)rnd.NextDouble() * Size, s = (float)rnd.NextDouble();
                Dot(px, x, y, 1.5f + s * 3f, Color.white, 0.35f + s * 0.45f);
            }
        }

        /// <summary>A few themed motes behind the saucer (embers, snow, bubbles, gold dust...) - same density on every card.</summary>
        private static void Motes(Color[] px, int index, Color theme)
        {
            var rnd = new System.Random(index * 31 + 7);
            Color c = Color.Lerp(theme, Color.white, 0.35f);
            for (int i = 0; i < 16; i++)
            {
                float x = (float)rnd.NextDouble() * Size, y = Size * (0.18f + (float)rnd.NextDouble() * 0.8f);
                float r = 5f + (float)rnd.NextDouble() * 9f;
                Dot(px, x, y, r * 2.4f, c, 0.12f);
                Dot(px, x, y, r, c, 0.45f);
            }
        }

        private static void Sparkles(Color[] px, int seed, Color theme, float cx, float cy, float w, float h)
        {
            var rnd = new System.Random(seed);
            Color c = Color.Lerp(theme, Color.white, 0.6f);
            for (int i = 0; i < 6; i++)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f;
                float x = cx + Mathf.Cos(a) * w * (0.45f + (float)rnd.NextDouble() * 0.12f);
                float y = cy + Mathf.Sin(a) * h * (0.6f + (float)rnd.NextDouble() * 0.35f);
                float s = 10f + (float)rnd.NextDouble() * 14f;
                for (int k = -(int)s; k <= (int)s; k++)
                {
                    float f = 1f - Mathf.Abs(k) / s;
                    Dot(px, x + k, y, 2f, c, f * 0.7f);
                    Dot(px, x, y + k, 2f, c, f * 0.7f);
                }

                Dot(px, x, y, 7f, Color.white, 0.6f);
            }
        }

        /// <summary>Soft tractor beam cone (the saucer's beam colour) from under the saucer to the card bottom with two hover rings.</summary>
        private static void Beam(Color[] px, float cx, float top, float ufoW, Color beamColor)
        {
            int n = Size;
            float wTop = ufoW * 0.34f, wBottom = Mathf.Min(n * 0.86f, ufoW * 0.8f);
            for (int y = 0; y < (int)top && y < n; y++)
            {
                float t = 1f - y / Mathf.Max(1f, top); // 0 at the bottom, 1 at the saucer
                float half = Mathf.Lerp(wBottom, wTop, t) * 0.5f;
                float alpha = Mathf.Lerp(0.12f, 0.5f, t);
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Abs(x - cx) / half;
                    if (d >= 1.15f) continue;
                    float edgeSoft = Mathf.Clamp01((1.15f - d) / 0.3f);
                    float core = Mathf.Pow(Mathf.Clamp01(1f - d), 2f) * 0.6f;
                    float streak = 0.85f + 0.15f * Mathf.Sin(d * 18f);
                    px[x + y * n] = Add(px[x + y * n], beamColor, alpha * edgeSoft * (0.35f + core) * streak);
                }
            }

            foreach (float f in new[] { 0.32f, 0.62f })
            {
                float ry = top * f;
                float rx = Mathf.Lerp(wBottom, wTop, 1f - f) * 0.5f * 0.92f;
                float rh = rx * 0.16f;
                for (int y = (int)(ry - rh - 4); y <= (int)(ry + rh + 4); y++)
                for (int x = (int)(cx - rx - 4); x <= (int)(cx + rx + 4); x++)
                {
                    if (x < 0 || y < 0 || x >= n || y >= n) continue;
                    float ex = (x - cx) / rx, ey = (y - ry) / rh;
                    float e = Mathf.Abs(Mathf.Sqrt(ex * ex + ey * ey) - 1f) * rh;
                    if (e < 4f) px[x + y * n] = Add(px[x + y * n], Color.Lerp(beamColor, Color.white, 0.4f), (1f - e / 4f) * 0.55f);
                }
            }

            Glow(px, cx, 0f, wBottom * 0.55f, beamColor, 0.35f);
        }

        private static float[] Dilate(float[] a, int n, int r)
        {
            var tmp = new float[a.Length];
            var outp = new float[a.Length];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float m = 0f;
                for (int k = -r; k <= r; k++) { int xx = x + k; if (xx >= 0 && xx < n && a[xx + y * n] > m) m = a[xx + y * n]; }
                tmp[x + y * n] = m;
            }

            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float m = 0f;
                for (int k = -r; k <= r; k++)
                {
                    int yy = y + k;
                    if (yy < 0 || yy >= n) continue;
                    // round-ish kernel: corners count less
                    float v = tmp[x + yy * n] * (Mathf.Abs(k) == r ? 0.6f : 1f);
                    if (v > m) m = v;
                }

                outp[x + y * n] = m;
            }

            return outp;
        }

        /// <summary>Box-blurred alpha at 1/down resolution (passes x box radius 1), returned at full resolution.</summary>
        private static float[] BlurAlpha(float[] a, int n, int down, int passes)
        {
            int m = n / down;
            var small = new float[m * m];
            for (int y = 0; y < m; y++)
            for (int x = 0; x < m; x++)
            {
                float s = 0f;
                for (int j = 0; j < down; j++)
                for (int i = 0; i < down; i++) s += a[x * down + i + (y * down + j) * n];
                small[x + y * m] = s / (down * down);
            }

            var tmp = new float[small.Length];
            for (int p = 0; p < passes; p++)
            {
                for (int y = 0; y < m; y++)
                for (int x = 0; x < m; x++)
                {
                    float s = 0f;
                    int c = 0;
                    for (int j = -2; j <= 2; j++)
                    for (int i = -2; i <= 2; i++)
                    {
                        int xx = x + i, yy = y + j;
                        if (xx < 0 || yy < 0 || xx >= m || yy >= m) continue;
                        s += small[xx + yy * m];
                        c++;
                    }

                    tmp[x + y * m] = s / c;
                }

                System.Array.Copy(tmp, small, small.Length);
            }

            var full = new float[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float fx = Mathf.Clamp((x + 0.5f) / down - 0.5f, 0f, m - 1.001f), fy = Mathf.Clamp((y + 0.5f) / down - 0.5f, 0f, m - 1.001f);
                int x0 = (int)fx, y0 = (int)fy;
                float tx = fx - x0, ty = fy - y0;
                full[x + y * n] = Mathf.Lerp(Mathf.Lerp(small[x0 + y0 * m], small[x0 + 1 + y0 * m], tx), Mathf.Lerp(small[x0 + (y0 + 1) * m], small[x0 + 1 + (y0 + 1) * m], tx), ty);
            }

            return full;
        }

        private static void Bloom(Color[] px, int n)
        {
            const int down = 8;
            int m = n / down;
            var bright = new Color[m * m];
            for (int y = 0; y < m; y++)
            for (int x = 0; x < m; x++)
            {
                Color s = Color.clear;
                for (int j = 0; j < down; j += 2)
                for (int i = 0; i < down; i += 2)
                {
                    Color c = px[x * down + i + (y * down + j) * n];
                    float l = c.r * 0.299f + c.g * 0.587f + c.b * 0.114f;
                    s += c * Mathf.Clamp01((l - 0.86f) / 0.14f);
                }

                bright[x + y * m] = s / 16f;
            }

            var tmp = new Color[bright.Length];
            for (int p = 0; p < 3; p++)
            {
                for (int y = 0; y < m; y++)
                for (int x = 0; x < m; x++)
                {
                    Color s = Color.clear;
                    int c = 0;
                    for (int j = -2; j <= 2; j++)
                    for (int i = -2; i <= 2; i++)
                    {
                        int xx = x + i, yy = y + j;
                        if (xx < 0 || yy < 0 || xx >= m || yy >= m) continue;
                        s += bright[xx + yy * m];
                        c++;
                    }

                    tmp[x + y * m] = s / c;
                }

                System.Array.Copy(tmp, bright, bright.Length);
            }

            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float fx = Mathf.Clamp((x + 0.5f) / down - 0.5f, 0f, m - 1.001f), fy = Mathf.Clamp((y + 0.5f) / down - 0.5f, 0f, m - 1.001f);
                int x0 = (int)fx, y0 = (int)fy;
                float tx = fx - x0, ty = fy - y0;
                Color b = Color.Lerp(Color.Lerp(bright[x0 + y0 * m], bright[x0 + 1 + y0 * m], tx), Color.Lerp(bright[x0 + (y0 + 1) * m], bright[x0 + 1 + (y0 + 1) * m], tx), ty);
                px[x + y * n] = Add(px[x + y * n], b, 0.35f);
            }
        }
    }
}
