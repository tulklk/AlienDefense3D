using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace AlienDefense.EditorTools.BaseDamage
{
    /// <summary>Original procedural art for the base damage VFX (no downloaded / store textures): stylised cartoon flame
    /// flipbook, puffy toon smoke, glow, ember / spark dot, electric arcs, shockwave ring, metal debris and the HUD
    /// edge vignette, plus the URP particle materials. Deterministic (fixed seeds) so reruns give identical files.</summary>
    public static class BaseDamageVfxArt
    {
        public const string ArtDir = "Assets/_Game/Art/Vfx/BaseDamage";
        public const string MatDir = ArtDir + "/Materials";

        public static Texture2D Flame, Smoke, Glow, Spark, Arc, Ring, Debris;
        public static Sprite Vignette;
        public static Material FlameMat, FlameAddMat, SmokeMat, GlowMat, SparkMat, ArcMat, RingMat, DebrisMat;

        public static void BuildAll()
        {
            Directory.CreateDirectory(ArtDir);
            Directory.CreateDirectory(MatDir);
            Flame = Save("T_BD_Flame_Sheet", PaintFlameSheet(512), 512, false);
            Smoke = Save("T_BD_Smoke_Sheet", PaintSmokeSheet(512), 512, false);
            Glow = Save("T_BD_Glow", PaintGlow(128), 128, false);
            Spark = Save("T_BD_Spark", PaintSpark(64), 64, false);
            Arc = Save("T_BD_Arc_Sheet", PaintArcSheet(256), 256, false);
            Ring = Save("T_BD_Ring", PaintRing(256), 256, false);
            Debris = Save("T_BD_Debris_Sheet", PaintDebris(128), 128, false);
            Vignette = SaveSprite("T_BD_Vignette", PaintVignette(256));

            FlameMat = Mat("M_BD_Flame", Flame, false);        // baked toon colours: alpha blend keeps them saturated on bright ground
            FlameAddMat = Mat("M_BD_FlameAdd", Flame, true);   // inner licks / wisps glow on top
            SmokeMat = Mat("M_BD_Smoke", Smoke, false);
            GlowMat = Mat("M_BD_Glow", Glow, true);
            SparkMat = Mat("M_BD_Spark", Spark, true);
            ArcMat = Mat("M_BD_Arc", Arc, true);
            RingMat = Mat("M_BD_Ring", Ring, true);
            DebrisMat = Mat("M_BD_Debris", Debris, false);
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------ noise

        private static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + seed * 1442695041;
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0xffffff) / 16777215f;
            }
        }

        private static float Noise(float x, float y, int seed)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float fx = x - xi, fy = y - yi;
            float u = fx * fx * (3f - 2f * fx), v = fy * fy * (3f - 2f * fy);
            float a = Hash(xi, yi, seed), b = Hash(xi + 1, yi, seed), c = Hash(xi, yi + 1, seed), d = Hash(xi + 1, yi + 1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
        }

        private static float Fbm(float x, float y, int seed, int octaves = 4)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += Noise(x, y, seed + i * 17) * amp;
                norm += amp;
                x *= 2.03f;
                y *= 2.03f;
                amp *= 0.5f;
            }

            return sum / norm;
        }

        private static float Ss(float e0, float e1, float x)
        {
            float t = Mathf.Clamp01((x - e0) / (e1 - e0));
            return t * t * (3f - 2f * t);
        }

        // ------------------------------------------------------------------ flame: one licking flame lifecycle over 16 frames

        private static Color[] PaintFlameSheet(int size)
        {
            var px = new Color[size * size];
            int cell = size / 4;
            Color core = new Color(1f, 0.97f, 0.78f), gold = new Color(1f, 0.8f, 0.22f), orange = new Color(1f, 0.47f, 0.09f), red = new Color(0.86f, 0.18f, 0.05f);
            for (int f = 0; f < 16; f++)
            {
                float t = f / 15f;
                int cx = f % 4, cy = 3 - f / 4; // Unity flipbook: frame 0 = top-left
                float grow = Ss(0f, 0.28f, t) * (1f - 0.3f * Ss(0.55f, 1f, t));
                float lift = Ss(0.45f, 1f, t) * 0.22f;         // the flame climbs and thins at the end
                float cut = t > 0.62f ? Mathf.Lerp(0.78f, 0.45f, Ss(0.62f, 1f, t)) : 2f; // detached tip band
                for (int y = 0; y < cell; y++)
                for (int x = 0; x < cell; x++)
                {
                    float u = (x + 0.5f) / cell * 2f - 1f;            // -1..1
                    float v = (y + 0.5f) / cell;                      // 0 bottom .. 1 top
                    float vv = (v - 0.04f - lift) / Mathf.Max(0.05f, 0.9f * grow);
                    float alpha = 0f;
                    Color col = Color.clear;
                    if (vv > 0f && vv < 1.15f)
                    {
                        float n = Fbm(u * 2.2f + f * 0.37f, vv * 3.1f - t * 4.5f, 11);
                        float sway = (Fbm(vv * 1.7f - t * 3f, 3.3f, 29) - 0.5f) * 0.55f * vv;
                        float width = 0.62f * Mathf.Pow(Mathf.Clamp01(1f - vv), 0.85f) * Mathf.Sqrt(Ss(0f, 0.22f, vv) + 0.05f);
                        width *= 0.75f + 0.5f * n;
                        float d = Mathf.Abs(u - sway) / Mathf.Max(0.001f, width);
                        // detached licks: carve a wavy gap below the tip late in the cycle
                        float gapCentre = cut - 0.03f + 0.035f * Mathf.Sin(u * 7f + f);
                        float gap = Ss(0.045f, 0.015f, Mathf.Abs(vv - gapCentre));
                        float edge = 1f - d;
                        alpha = width < 0.003f ? 0f : Mathf.Clamp01(edge * width * cell * 0.5f + 0.5f); // ~1 px anti-aliased silhouette
                        alpha *= 1f - gap;
                        float heat = (1f - d) * (1f - 0.75f * vv) + (n - 0.5f) * 0.25f; // hotter low and centred
                        col = heat > 0.62f ? core : heat > 0.42f ? gold : heat > 0.18f ? orange : red;
                        // soft 1-2 px band transitions (toon but not jagged)
                        float b1 = Ss(0.6f, 0.66f, heat), b2 = Ss(0.4f, 0.46f, heat), b3 = Ss(0.16f, 0.22f, heat);
                        col = Color.Lerp(Color.Lerp(Color.Lerp(red, orange, b3), gold, b2), core, b1);
                    }

                    alpha *= 1f - Ss(0.75f, 1f, t) * 0.5f; // the last frames fade a little (particle alpha does the rest)
                    int px0 = (cx * cell + x) + (cy * cell + y) * size;
                    px[px0] = new Color(col.r, col.g, col.b, Mathf.Clamp01(alpha));
                }
            }

            return px;
        }

        // ------------------------------------------------------------------ smoke: 4 puffy toon clusters (2x2)

        private static Color[] PaintSmokeSheet(int size)
        {
            var px = new Color[size * size];
            int cell = size / 2;
            var rnd = new System.Random(4242);
            for (int k = 0; k < 4; k++)
            {
                int cx = k % 2, cy = 1 - k / 2;
                int blobs = 6 + k;
                var centers = new Vector3[blobs];
                for (int i = 0; i < blobs; i++)
                {
                    float a = (float)rnd.NextDouble() * Mathf.PI * 2f;
                    float r = (float)rnd.NextDouble() * 0.22f;
                    centers[i] = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r * 0.8f, 0.17f + (float)rnd.NextDouble() * 0.13f);
                }

                for (int y = 0; y < cell; y++)
                for (int x = 0; x < cell; x++)
                {
                    float u = (x + 0.5f) / cell * 2f - 1f, v = (y + 0.5f) / cell * 2f - 1f;
                    float field = 0f, lightField = 0f;
                    for (int i = 0; i < blobs; i++)
                    {
                        float dx = u - centers[i].x, dy = v - centers[i].y, r = centers[i].z * 2.2f;
                        float q = Mathf.Max(0f, 1f - (dx * dx + dy * dy) / (r * r));
                        field += q * q;
                        // light from the upper left: the same blob shifted towards the light
                        float lx = dx + r * 0.28f, ly = dy - r * 0.32f;
                        float ql = Mathf.Max(0f, 1f - (lx * lx + ly * ly) / (r * r));
                        lightField += ql * ql;
                    }

                    float n = Fbm(u * 3.2f + k * 5f, v * 3.2f, 77);
                    float body = field - 0.32f + (n - 0.5f) * 0.32f;
                    float alpha = Ss(0f, 0.16f, body) * Ss(1.05f, 0.75f, Mathf.Max(Mathf.Abs(u), Mathf.Abs(v)));
                    float lit = Ss(0.2f, 0.65f, lightField - field * 0.35f + (n - 0.5f) * 0.25f);
                    // three soft toon tones: shadow / mid / highlight (tinted dark by the particle colour)
                    float tone = Mathf.Lerp(0.36f, 0.72f, Ss(0.15f, 0.3f, lit));
                    tone = Mathf.Lerp(tone, 1f, Ss(0.62f, 0.78f, lit));
                    int idx = (cx * cell + x) + (cy * cell + y) * size;
                    px[idx] = new Color(tone, tone, tone * 1.02f, alpha);
                }
            }

            return px;
        }

        // ------------------------------------------------------------------ small sprites

        private static Color[] PaintGlow(int n)
        {
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                float a = Mathf.Pow(Mathf.Clamp01(1f - r), 2.2f);
                px[x + y * n] = new Color(1f, 1f, 1f, a);
            }

            return px;
        }

        private static Color[] PaintSpark(int n)
        {
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                float core = Ss(0.32f, 0f, r);
                float halo = Mathf.Pow(Mathf.Clamp01(1f - r), 3f) * 0.6f;
                float a = Mathf.Clamp01(core + halo);
                float white = Ss(0.18f, 0f, r);
                px[x + y * n] = new Color(1f, 1f, Mathf.Lerp(0.85f, 1f, white), a);
            }

            return px;
        }

        private static Color[] PaintArcSheet(int n)
        {
            // 4 rows (n x n/4 each): jagged lightning bolts across the cell, white core + cyan glow
            var px = new Color[n * n];
            int rowH = n / 4;
            var rnd = new System.Random(909);
            for (int row = 0; row < 4; row++)
            {
                const int segs = 24;
                var path = new float[segs + 1];
                path[0] = 0.5f;
                path[segs] = 0.5f;
                Subdivide(path, 0, segs, 0.32f, rnd);
                // one side branch
                int bStart = 6 + rnd.Next(10);
                for (int y = 0; y < rowH; y++)
                for (int x = 0; x < n; x++)
                {
                    float fx = (x + 0.5f) / n, fy = (y + 0.5f) / rowH;
                    float p = fx * segs;
                    int i0 = Mathf.Min(segs - 1, Mathf.FloorToInt(p));
                    float center = Mathf.Lerp(path[i0], path[i0 + 1], p - i0);
                    float d = Mathf.Abs(fy - center) * rowH; // pixels
                    float branchD = 999f;
                    if (i0 >= bStart && i0 < bStart + 6)
                    {
                        float bc = path[bStart] + (i0 - bStart + (p - i0)) * (row % 2 == 0 ? 0.06f : -0.06f);
                        branchD = Mathf.Abs(fy - bc) * rowH + 0.6f;
                    }

                    d = Mathf.Min(d, branchD);
                    float taper = Ss(0f, 0.08f, fx) * Ss(1f, 0.92f, fx);
                    float coreA = Ss(1.6f, 0.4f, d) * taper;
                    float glowA = Mathf.Exp(-d * d / 18f) * 0.65f * taper;
                    float a = Mathf.Clamp01(coreA + glowA);
                    Color c = Color.Lerp(new Color(0.35f, 0.85f, 1f), Color.white, Mathf.Clamp01(coreA * 1.2f));
                    px[x + (row * rowH + y) * n] = new Color(c.r, c.g, c.b, a);
                }
            }

            return px;
        }

        private static void Subdivide(float[] path, int a, int b, float amp, System.Random rnd)
        {
            if (b - a < 2) return;
            int m = (a + b) / 2;
            path[m] = Mathf.Clamp((path[a] + path[b]) * 0.5f + ((float)rnd.NextDouble() - 0.5f) * amp, 0.12f, 0.88f);
            Subdivide(path, a, m, amp * 0.55f, rnd);
            Subdivide(path, m, b, amp * 0.55f, rnd);
        }

        private static Color[] PaintRing(int n)
        {
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                float ring = Mathf.Exp(-(r - 0.82f) * (r - 0.82f) / 0.0035f);
                float inner = Ss(0.82f, 0.3f, r) * 0.22f * Ss(0f, 0.6f, r);
                float a = Mathf.Clamp01(ring + inner) * Ss(1f, 0.95f, r);
                px[x + y * n] = new Color(Mathf.Lerp(0.6f, 1f, ring), Mathf.Lerp(0.85f, 1f, ring), 1f, a);
            }

            return px;
        }

        private static Color[] PaintDebris(int n)
        {
            // 2x2 small metal plates: irregular polygons, purple-grey hull with a light edge
            var px = new Color[n * n];
            int cell = n / 2;
            var rnd = new System.Random(5150);
            for (int k = 0; k < 4; k++)
            {
                int cx = k % 2, cy = k / 2;
                int corners = 4 + rnd.Next(3);
                var radii = new float[corners];
                for (int i = 0; i < corners; i++) radii[i] = 0.55f + (float)rnd.NextDouble() * 0.35f;
                float rot = (float)rnd.NextDouble() * 6.28f;
                for (int y = 0; y < cell; y++)
                for (int x = 0; x < cell; x++)
                {
                    float u = (x + 0.5f) / cell * 2f - 1f, v = (y + 0.5f) / cell * 2f - 1f;
                    float ang = Mathf.Atan2(v, u) - rot;
                    float sector = Mathf.Repeat(ang / (Mathf.PI * 2f), 1f) * corners;
                    int s0 = Mathf.FloorToInt(sector) % corners, s1 = (s0 + 1) % corners;
                    float limit = Mathf.Lerp(radii[s0], radii[s1], sector - Mathf.Floor(sector)) * 0.85f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float a = Ss(limit + 0.03f, limit - 0.03f, r);
                    float edge = Ss(limit - 0.2f, limit - 0.05f, r);
                    Color hull = k % 2 == 0 ? new Color(0.46f, 0.4f, 0.62f) : new Color(0.55f, 0.57f, 0.63f);
                    Color c = Color.Lerp(hull * (0.75f + 0.25f * (v + 1f) * 0.5f), new Color(0.92f, 0.9f, 1f), edge * 0.55f);
                    px[(cx * cell + x) + (cy * cell + y) * n] = new Color(c.r, c.g, c.b, a);
                }
            }

            return px;
        }

        private static Color[] PaintVignette(int n)
        {
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                float box = Mathf.Max(Mathf.Abs(u), Mathf.Abs(v));
                float round = Mathf.Sqrt(u * u + v * v) / 1.4142f;
                float d = Mathf.Lerp(round, box, 0.55f);
                float a = Mathf.Pow(Ss(0.62f, 1f, d), 1.4f);
                px[x + y * n] = new Color(1f, 1f, 1f, a);
            }

            return px;
        }

        // ------------------------------------------------------------------ save

        private static Texture2D Save(string name, Color[] px, int size, bool sprite)
        {
            string path = ArtDir + "/" + name + ".png";
            int w = size, h = px.Length / size;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = sprite ? TextureImporterType.Sprite : TextureImporterType.Default;
            if (sprite) imp.spriteImportMode = SpriteImportMode.Single; // Multiple (the default) gives no single sprite -> a solid full-screen Image
            imp.alphaIsTransparency = true;
            imp.alphaSource = TextureImporterAlphaSource.FromInput;
            imp.mipmapEnabled = !sprite;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.maxTextureSize = size;
            imp.textureCompression = TextureImporterCompression.CompressedHQ;
            TextureImporterPlatformSettings android = imp.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = size;
            android.format = TextureImporterFormat.ASTC_6x6;
            imp.SetPlatformTextureSettings(android);
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Sprite SaveSprite(string name, Color[] px)
        {
            int size = Mathf.RoundToInt(Mathf.Sqrt(px.Length));
            Save(name, px, size, true);
            return AssetDatabase.LoadAssetAtPath<Sprite>(ArtDir + "/" + name + ".png");
        }

        private static Material Mat(string name, Texture2D texture, bool additive)
        {
            string path = MatDir + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool created = material == null;
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (created) material = new Material(shader);
            else if (material.shader != shader) material.shader = shader;
            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", additive ? 2f : 0f);
            material.SetFloat("_BlendOp", (float)BlendOp.Add);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.SetFloat("_SoftParticlesEnabled", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            material.DisableKeyword("_SOFTPARTICLES_ON");
            material.enableInstancing = true;
            material.renderQueue = (int)RenderQueue.Transparent;
            if (created) AssetDatabase.CreateAsset(material, path);
            else EditorUtility.SetDirty(material);
            return material;
        }
    }
}
