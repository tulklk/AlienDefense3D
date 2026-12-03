using System.IO;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.EditorTools.Cosmetics
{
    /// <summary>Procedural UI chrome for the Edit Profile collection grid (user request 2026-11-27): the four gold corner brackets of the
    /// selected tile, a silver padlock, the squarer price bar, and the rounded-portrait material. Interface pieces only - the supplied
    /// avatar / frame art is never touched (portrait corners are rounded by a shader).</summary>
    public static class CosmeticUiPainter
    {
        public const string Dir = "Assets/_Game/Art/Cosmetics/UI";
        public const string SelectPath = Dir + "/T_Cos_SelectCorners.png";
        public const string LockPath = Dir + "/T_Cos_Lock.png";
        public const string PricePath = Dir + "/T_Cos_PriceBar.png";
        public const string RoundedMatPath = Dir + "/M_UI_RoundedPortrait.mat";
        public const string RoundedShader = "AlienDefense/UI/RoundedImage";

        /// <summary>Portrait corner radius as a fraction of the portrait size.</summary>
        public const float PortraitRadius = 0.13f;

        public const int SelectBorder = 56, PriceBorder = 16;

        public static Sprite SelectCorners() => Save(SelectPath, PaintCorners(128), new Vector4(SelectBorder, SelectBorder, SelectBorder, SelectBorder));
        public static Sprite Lock() => Save(LockPath, PaintLock(128), Vector4.zero);
        public static Sprite PriceBar() => Save(PricePath, PaintPriceBar(64), new Vector4(PriceBorder, PriceBorder, PriceBorder, PriceBorder));

        public static Material RoundedPortrait()
        {
            Directory.CreateDirectory(Dir);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(RoundedMatPath);
            Shader shader = Shader.Find(RoundedShader);
            if (shader == null) return null;
            if (mat == null)
            {
                mat = new Material(shader) { name = "M_UI_RoundedPortrait" };
                AssetDatabase.CreateAsset(mat, RoundedMatPath);
            }

            mat.shader = shader;
            mat.SetFloat("_Radius", PortraitRadius);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ------------------------------------------------------------------ helpers

        private static float Aa(float d) => Mathf.Clamp01(0.5f - d);

        private static float RoundRect(Vector2 p, Vector2 centre, Vector2 half, float r)
        {
            float qx = Mathf.Abs(p.x - centre.x) - (half.x - r), qy = Mathf.Abs(p.y - centre.y) - (half.y - r);
            float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
            return outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        private static Color Over(Color dst, Color src, float a)
        {
            a *= src.a;
            float outA = a + dst.a * (1f - a);
            if (outA <= 0f) return new Color(0f, 0f, 0f, 0f);
            Color c = (src * a + dst * dst.a * (1f - a)) / outA;
            c.a = outA;
            return c;
        }

        private static Sprite Save(string path, Color[] px, Vector4 border)
        {
            int n = Mathf.RoundToInt(Mathf.Sqrt(px.Length));
            int w = n, h = px.Length / n;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            tex.Apply();
            Directory.CreateDirectory(Dir);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.mipmapEnabled = false;
            imp.alphaIsTransparency = true;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.spriteBorder = border;
            imp.textureCompression = TextureImporterCompression.Uncompressed; // tiny POT UI sprites: crisp edges
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        // ------------------------------------------------------------------ selected: four gold corner brackets

        private static Color[] PaintCorners(int n)
        {
            var px = new Color[n * n];
            var c = new Vector2(n * 0.5f, n * 0.5f);
            const float inset = 8f, radius = 24f, thick = 12f, outline = 3f, leg = 46f;
            var half = new Vector2(n * 0.5f - inset - thick * 0.5f, n * 0.5f - inset - thick * 0.5f);
            Color top = new Color(1f, 0.92f, 0.36f, 1f), bottom = new Color(0.97f, 0.62f, 0.1f, 1f), dark = new Color(0.36f, 0.19f, 0.02f, 1f);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                // rounded-rect band, kept only inside the four corner zones (the L legs end at `leg` from each corner)
                float ring = Mathf.Abs(RoundRect(p, c, half, radius)) - thick * 0.5f;
                float zone = Mathf.Min(Mathf.Abs(p.x - c.x) - (n * 0.5f - leg), Mathf.Abs(p.y - c.y) - (n * 0.5f - leg)); // > 0 inside a corner zone
                float shape = Mathf.Max(ring, -zone);
                Color col = new Color(0f, 0f, 0f, 0f);
                col = Over(col, dark, Aa(shape));                                                   // dark outline = the whole bracket
                col = Over(col, Color.Lerp(bottom, top, y / (float)(n - 1)), Aa(shape + outline));  // gold fill inset by the outline
                col = Over(col, new Color(1f, 1f, 0.85f, 0.4f), Aa(Mathf.Max(ring + outline + thick * 0.22f, -zone + outline))); // gloss stripe
                px[y * n + x] = col;
            }

            return px;
        }

        // ------------------------------------------------------------------ silver padlock

        private static Color[] PaintLock(int n)
        {
            var px = new Color[n * n];
            Color outline = new Color(0.16f, 0.18f, 0.22f, 1f);
            Color bodyTop = new Color(0.93f, 0.94f, 0.96f, 1f), bodyBottom = new Color(0.56f, 0.6f, 0.67f, 1f);
            Color shTop = new Color(0.86f, 0.88f, 0.91f, 1f), shBottom = new Color(0.55f, 0.58f, 0.64f, 1f);
            var bodyC = new Vector2(64f, 42f);
            var bodyHalf = new Vector2(44f, 34f);
            var arcC = new Vector2(64f, 78f);
            const float rOut = 31f, rIn = 17f, ow = 4f;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                Color col = new Color(0f, 0f, 0f, 0f);

                // shackle: upper half ring + two legs into the body
                float dr = (p - arcC).magnitude;
                float ring = Mathf.Max(dr - rOut, rIn - dr);
                float upper = p.y >= arcC.y ? ring : float.MaxValue;
                float legL = Mathf.Max(Mathf.Abs(p.x - (arcC.x - (rOut + rIn) * 0.5f)) - (rOut - rIn) * 0.5f, Mathf.Max(p.y - arcC.y, bodyC.y - p.y));
                float legR = Mathf.Max(Mathf.Abs(p.x - (arcC.x + (rOut + rIn) * 0.5f)) - (rOut - rIn) * 0.5f, Mathf.Max(p.y - arcC.y, bodyC.y - p.y));
                float shackle = Mathf.Min(upper, Mathf.Min(legL, legR));
                col = Over(col, outline, Aa(shackle - ow));
                col = Over(col, Color.Lerp(shBottom, shTop, Mathf.InverseLerp(70f, 112f, p.y)), Aa(shackle));
                // shackle highlight stripe
                col = Over(col, new Color(1f, 1f, 1f, 0.45f), Aa(Mathf.Max(shackle + 4f, Mathf.Abs(dr - (rOut - 6f)) - 2f)) * (p.y >= arcC.y ? 1f : 0f));

                // body
                float body = RoundRect(p, bodyC, bodyHalf, 12f);
                col = Over(col, outline, Aa(body - ow));
                Color bodyCol = Color.Lerp(bodyBottom, bodyTop, Mathf.InverseLerp(8f, 76f, p.y));
                col = Over(col, bodyCol, Aa(body));
                // top gloss band + bottom shade
                col = Over(col, new Color(1f, 1f, 1f, 0.35f), Aa(Mathf.Max(body + 5f, 60f - p.y)));
                col = Over(col, new Color(0.2f, 0.24f, 0.3f, 0.18f), Aa(Mathf.Max(body + 2f, p.y - 18f)));

                // keyhole: circle + tapered slot
                float hole = (p - new Vector2(64f, 48f)).magnitude - 8.5f;
                float w = Mathf.Lerp(3.2f, 6f, Mathf.InverseLerp(46f, 24f, p.y));
                float slot = Mathf.Max(Mathf.Abs(p.x - 64f) - w, Mathf.Max(p.y - 46f, 23f - p.y));
                col = Over(col, outline, Aa(Mathf.Min(hole, slot)));
                px[y * n + x] = col;
            }

            return px;
        }

        // ------------------------------------------------------------------ price bar (squarer: small corner radius)

        private static Color[] PaintPriceBar(int n)
        {
            var px = new Color[n * n];
            var c = new Vector2(n * 0.5f, n * 0.5f);
            var half = new Vector2(n * 0.5f - 1f, n * 0.5f - 1f);
            Color edge = new Color(0.42f, 0.62f, 1f, 0.95f);
            Color top = new Color(0.07f, 0.14f, 0.32f, 0.96f), bottom = new Color(0.02f, 0.05f, 0.14f, 0.96f);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                float d = RoundRect(p, c, half, 10f);
                Color col = new Color(0f, 0f, 0f, 0f);
                col = Over(col, edge, Aa(d));
                col = Over(col, Color.Lerp(bottom, top, y / (float)(n - 1)), Aa(d + 2f));
                col = Over(col, new Color(1f, 1f, 1f, 0.08f), Aa(Mathf.Max(d + 3f, n * 0.62f - p.y)));
                px[y * n + x] = col;
            }

            return px;
        }
    }
}
