using System;
using System.Collections.Generic;
using System.IO;
using AlienDefense.Mail;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.EditorTools.Mail
{
    /// <summary>Procedural PLACEHOLDER art of the Galactic Mail Center (no AI credits, no bought assets): the hologram mail
    /// icon, envelope / receipt / trash / arrow glyphs, the screen backdrop and one 4:1 banner per category (sky, planet,
    /// hills, saucer silhouette - no text, date safe zone top-right). Final illustrations follow Docs/Mail/MailArtDirection.md
    /// and replace these files in place (same paths), so nothing else changes. Category ICONS reuse approved project art.</summary>
    public static class MailArtBuilder
    {
        public const string Dir = "Assets/_Game/Art/UI/Mail";

        /// <summary>Owner's official banner artwork (2048x512, 4:1). Never written by any builder; listed in the manifest.</summary>
        public const string BannerDir = "Assets/_Game/Art/Banners";

        public static string OfficialBannerPath(MailCategory c) => BannerDir + "/T_MailBanner_" + c + ".png";

        /// <summary>The official banner sprite of a category, or null when the owner has not delivered it yet.</summary>
        public static Sprite OfficialBanner(MailCategory c)
        {
            string path = OfficialBannerPath(c);
            return File.Exists(path) ? AssetDatabase.LoadAssetAtPath<Sprite>(path) : null;
        }

        public sealed class Art
        {
            public Sprite MailHolo, Envelope, EnvelopeOpen, Receipt, Trash, Arrow, Background, Check, Refresh;
            public readonly Dictionary<MailCategory, Sprite> Banners = new Dictionary<MailCategory, Sprite>();
        }

        private struct Palette
        {
            public Color SkyTop, SkyBottom, Planet, HillFar, HillNear, Accent;
        }

        public static Art Build()
        {
            Directory.CreateDirectory(Dir);
            var art = new Art
            {
                MailHolo = Gen("T_Mail_HoloIcon", 256, 256, MailHoloPixel, 256),
                Envelope = Gen("T_Mail_Envelope", 256, 256, (u, v) => EnvelopePixel(u, v, false), 256),
                EnvelopeOpen = Gen("T_Mail_EnvelopeOpen", 256, 256, (u, v) => EnvelopePixel(u, v, true), 256),
                Receipt = Gen("T_Mail_Receipt", 256, 256, ReceiptPixel, 256),
                Trash = Gen("T_Mail_Trash", 128, 128, TrashPixel, 128),
                Arrow = Gen("T_Mail_ArrowRight", 128, 256, ArrowPixel, 256),
                Check = Gen("T_Mail_Check", 128, 128, CheckPixel, 128),
                Refresh = Gen("T_Mail_Refresh", 128, 128, RefreshPixel, 128),
                Background = Gen("T_Mail_Backdrop", 64, 512, (u, v) =>
                    Color.Lerp(new Color(0.06f, 0.05f, 0.2f), new Color(0.05f, 0.14f, 0.34f), (v + 1f) * 0.5f), 512),
            };

            foreach (MailCategory c in (MailCategory[])Enum.GetValues(typeof(MailCategory)))
            {
                // official artwork first (Assets/_Game/Art/Banners, read only). A category without it gets NO placeholder
                // banner: MailCatalog shows its visual fallback category instead. Only the System banner keeps a procedural
                // last-resort placeholder (in the old folder) while the official System banner is missing.
                Sprite official = OfficialBanner(c);
                if (official != null)
                {
                    art.Banners[c] = official;
                    continue;
                }

                if (c != MailCategory.System)
                {
                    art.Banners[c] = null;
                    continue;
                }

                Palette p = PaletteOf(c);
                int seed = (int)c * 7919 + 13;
                MailCategory cat = c;
                art.Banners[c] = GenAt(Dir, "T_MailBanner_" + c, () =>
                {
                    Texture2D bg = Rasterize(1024, 256, (u, v) => BannerPixel(u, v, p, seed, cat, false));
                    Texture2D composed = MailBannerComposer.Compose(bg, MailBannerComposer.Recipe(cat), p.Accent);
                    UnityEngine.Object.DestroyImmediate(bg);
                    return composed;
                }, 1024);
            }

            return art;
        }

        // ================================================================== banners

        private static Palette PaletteOf(MailCategory c)
        {
            switch (c)
            {
                case MailCategory.Welcome: return P("1B3C8C", "53B6FF", "FFD66B", "2D5FB0", "173C78", "7CF0FF");
                case MailCategory.DeveloperUpdate: return P("221A56", "6A47C9", "FF9B4A", "3A2C82", "211A55", "56E0FF");
                case MailCategory.PatchNotes: return P("16264F", "3A6BC9", "9EF0FF", "24427F", "13284F", "FFD24A");
                case MailCategory.Maintenance: return P("1E2330", "4E5D7A", "FFB347", "2E3648", "1A1F2B", "5CF2B2");
                case MailCategory.EventRewards: return P("3B1460", "C04BD8", "FFD24A", "5A1F86", "34114F", "FFE27A");
                case MailCategory.DailyLogin: return P("0F3E5A", "2FC1D8", "FFF1A8", "17607E", "0D3B52", "FF9EDB");
                case MailCategory.Compensation: return P("173A33", "3FBF8F", "FFE7A0", "1F5E4C", "123A30", "FF8FB1");
                case MailCategory.CampaignRewards: return P("1B2B14", "6BBF4A", "FFD86B", "2F5A22", "1A3412", "FF7A45");
                case MailCategory.RankingRewards: return P("3A2408", "E0A62B", "FFF2B0", "6A4410", "3A250A", "FFE27A");
                case MailCategory.SeasonRewards: return P("2A0F3D", "8E3CC9", "FFCF5C", "4D1F6E", "28103A", "7CF0FF");
                case MailCategory.ClanRewards: return P("3A0F18", "C93C4A", "FFD9A0", "6A1F2B", "3A1018", "FFD24A");
                case MailCategory.SocialGift: return P("3A1438", "FF7AC2", "FFF0B0", "6A2A63", "3A1438", "7CF0FF");
                case MailCategory.Receipt: return P("14202E", "3F6E8E", "C9F3FF", "22384C", "121E2B", "5CF2B2");
                default: return P("12204A", "2F5FC0", "BFE6FF", "1F3A78", "102247", "7CF0FF");
            }
        }

        private static Palette P(string top, string bottom, string planet, string far, string near, string accent) => new Palette
        {
            SkyTop = Hex(top), SkyBottom = Hex(bottom), Planet = Hex(planet), HillFar = Hex(far), HillNear = Hex(near), Accent = Hex(accent),
        };

        /// <summary>u in -4..4, v in -1..1 (4:1). Layers: sky, stars, planet + ring, far / near hills, saucer + beam.</summary>
        private static Color BannerPixel(float u, float v, Palette p, int seed, MailCategory c, bool props = true)
        {
            float x01 = (u + 4f) / 8f, y01 = (v + 1f) * 0.5f;
            Color col = Color.Lerp(p.SkyBottom, p.SkyTop, Mathf.SmoothStep(0f, 1f, y01));
            // soft nebula band
            float neb = Mathf.Exp(-Mathf.Pow((v - 0.25f - 0.15f * Mathf.Sin(u * 0.9f + seed)) * 3f, 2f));
            col = Color.Lerp(col, p.Accent, 0.12f * neb);
            // stars (deterministic cells)
            float sx = Mathf.Floor(x01 * 160f), sy = Mathf.Floor(y01 * 40f);
            float h = Hash(sx, sy, seed);
            if (h > 0.965f && y01 > 0.35f)
            {
                float cx = (sx + 0.5f) / 160f, cy = (sy + 0.5f) / 40f;
                float d = new Vector2((x01 - cx) * 160f, (y01 - cy) * 40f).magnitude;
                col = Color.Lerp(col, Color.white, Mathf.Clamp01(1f - d * 2.2f) * (0.5f + 0.5f * Hash(sy, sx, seed)));
            }

            // planet with ring (left third, varies per category)
            float px = -2.6f + 0.35f * ((int)c % 4), py = 0.35f;
            float pr = 0.42f;
            float pd = new Vector2(u - px, v - py).magnitude;
            if (!props) pd = 99f; // composed banners: the game sprites are the subject, no drawn planet / saucer
            if (pd < pr)
            {
                float shade = Mathf.Clamp01(0.55f + 0.6f * ((px - u) * 0.6f + (v - py) * 0.9f) / pr);
                col = Color.Lerp(p.Planet * 0.55f, p.Planet, shade);
                col.a = 1f;
            }

            float ring = !props ? 1f : Mathf.Abs(new Vector2((u - px) / 1.9f, (v - py) / 0.38f).magnitude - pr * 1.05f);
            if (ring < 0.035f && !(pd < pr && v - py > 0f)) col = Color.Lerp(col, p.Accent, 0.75f);

            // hills
            float far = -0.35f + 0.16f * Mathf.Sin(u * 1.3f + seed) + 0.08f * Mathf.Sin(u * 3.1f + seed * 0.3f);
            float near = -0.62f + 0.12f * Mathf.Sin(u * 0.8f + seed * 0.7f) + 0.06f * Mathf.Sin(u * 4.3f);
            if (v < far) col = Color.Lerp(p.HillFar, p.HillFar * 1.25f, Mathf.Clamp01((v - far + 0.4f) * 2f));
            if (v < near) col = Color.Lerp(p.HillNear * 0.8f, p.HillNear * 1.2f, Mathf.Clamp01((v - near + 0.4f) * 2f));

            // saucer with a soft beam (centre-left, the date sits top-right)
            float ux = -0.3f + 0.25f * ((int)c % 3), uy = 0.2f;
            float beamW = 0.18f + (uy - v) * 0.35f;
            if (!props) uy = -99f; // no saucer, no beam
            if (v < uy && v > near && Mathf.Abs(u - ux) < beamW)
            {
                float k = (1f - Mathf.Abs(u - ux) / beamW) * 0.35f;
                col = Color.Lerp(col, p.Accent, k);
            }

            float disc = new Vector2((u - ux) / 0.55f, (v - uy) / 0.11f).magnitude;
            float dome = new Vector2((u - ux) / 0.24f, (v - uy - 0.1f) / 0.17f).magnitude;
            if (dome < 1f && v > uy) col = Color.Lerp(new Color(0.7f, 0.95f, 1f), Color.white, 0.4f * (1f - dome));
            if (disc < 1f) col = Color.Lerp(new Color(0.55f, 0.6f, 0.72f), new Color(0.9f, 0.93f, 1f), Mathf.Clamp01((v - uy + 0.1f) * 5f));
            if (disc < 1f && Mathf.Abs(v - uy + 0.02f) < 0.025f && Mathf.Repeat((u - ux) * 6f, 1f) < 0.4f) col = p.Accent;

            // vignette
            col *= 0.82f + 0.18f * (1f - Mathf.Pow(Mathf.Abs(x01 - 0.5f) * 2f, 3f));
            col.a = 1f;
            return col;
        }

        // ================================================================== icons

        /// <summary>Cyan hologram envelope floating over a small purple / silver comm base, soft glow.</summary>
        private static Color MailHoloPixel(float u, float v)
        {
            Color c = new Color(0f, 0f, 0f, 0f);
            // glow behind
            float g = Mathf.Clamp01(1f - new Vector2(u, v - 0.1f).magnitude / 0.95f);
            c = new Color(0.3f, 0.9f, 1f, 0.35f * g * g);
            // base (ellipse + body)
            float baseTop = new Vector2(u / 0.62f, (v + 0.62f) / 0.13f).magnitude;
            bool baseBody = Mathf.Abs(u) < 0.62f && v < -0.62f && v > -0.82f;
            float baseBot = new Vector2(u / 0.62f, (v + 0.82f) / 0.12f).magnitude;
            if (baseBody || baseBot < 1f) c = Color.Lerp(new Color(0.35f, 0.18f, 0.6f), new Color(0.58f, 0.36f, 0.86f), Mathf.Clamp01((v + 0.9f) * 3f));
            if (baseTop < 1f) c = Color.Lerp(new Color(0.75f, 0.8f, 0.92f), Color.white, 1f - baseTop);
            if (baseTop < 0.55f) c = Color.Lerp(new Color(0.3f, 0.95f, 1f), Color.white, 0.4f * (1f - baseTop / 0.55f));
            // beam
            if (v > -0.6f && v < -0.05f && Mathf.Abs(u) < 0.18f + (v + 0.6f) * 0.5f)
            {
                c = Color.Lerp(c, new Color(0.45f, 0.95f, 1f, 1f), 0.25f);
                c.a = Mathf.Max(c.a, 0.25f);
            }

            // envelope
            Color env = EnvelopePixel(u / 0.8f, (v - 0.22f) / 0.8f, false, true);
            if (env.a > 0f) c = Color.Lerp(c, env, env.a);
            return c;
        }

        private static Color EnvelopePixel(float u, float v, bool open) => EnvelopePixel(u, v, open, false);

        private static Color EnvelopePixel(float u, float v, bool open, bool holo)
        {
            Color body = holo ? new Color(0.35f, 0.9f, 1f) : new Color(0.93f, 0.96f, 1f);
            Color edge = holo ? new Color(0.05f, 0.35f, 0.65f) : new Color(0.12f, 0.2f, 0.42f);
            Color flapC = holo ? new Color(0.6f, 0.98f, 1f) : new Color(0.8f, 0.88f, 1f);
            bool inBody = Mathf.Abs(u) < 0.78f && Mathf.Abs(v) < 0.5f;
            bool outline = Mathf.Abs(u) < 0.86f && Mathf.Abs(v) < 0.58f;
            if (!outline) return new Color(0f, 0f, 0f, 0f);
            if (!inBody) return edge;
            // flap: closed = V from the top edge, open = triangle above the body
            float flapLine = 0.5f - (0.78f - Mathf.Abs(u)) * 0.62f;
            Color c = Color.Lerp(body * 0.86f, body, (v + 0.5f));
            c.a = 1f;
            if (!open)
            {
                if (v > flapLine) c = Color.Lerp(flapC, Color.white, 0.2f);
                if (Mathf.Abs(v - flapLine) < 0.045f) c = edge;
            }
            else
            {
                float inner = -0.5f + (0.78f - Mathf.Abs(u)) * 0.55f;
                if (v < inner) c = body * 0.92f;
                if (Mathf.Abs(v - inner) < 0.04f) c = edge;
            }

            // bottom fold lines
            if (Mathf.Abs(v + 0.5f - (0.78f - Mathf.Abs(u)) * 0.45f) < 0.03f && v < 0f) c = Color.Lerp(c, edge, 0.6f);
            c.a = 1f;
            return c;
        }

        private static Color ReceiptPixel(float u, float v)
        {
            bool paper = Mathf.Abs(u) < 0.55f && v < 0.8f && v > -0.72f + 0.06f * Mathf.Abs(Mathf.Sin(u * 18f));
            bool outline = Mathf.Abs(u) < 0.62f && v < 0.87f && v > -0.8f;
            if (!outline) return new Color(0f, 0f, 0f, 0f);
            if (!paper) return new Color(0.1f, 0.2f, 0.4f, 1f);
            Color c = new Color(0.96f, 0.98f, 1f, 1f);
            for (int i = 0; i < 4; i++)
            {
                float y = 0.5f - i * 0.25f;
                if (Mathf.Abs(v - y) < 0.035f && u > -0.4f && u < (i == 3 ? 0.1f : 0.4f)) c = new Color(0.45f, 0.55f, 0.75f, 1f);
            }

            float cd = new Vector2(u - 0.25f, v + 0.45f).magnitude;
            if (cd < 0.22f) c = new Color(0.2f, 0.8f, 0.45f, 1f);
            if (cd < 0.22f && CheckShape((u - 0.25f) / 0.22f, (v + 0.45f) / 0.22f)) c = Color.white;
            return c;
        }

        private static Color TrashPixel(float u, float v)
        {
            bool lid = Mathf.Abs(u) < 0.62f && v > 0.42f && v < 0.56f;
            bool handle = Mathf.Abs(u) < 0.2f && v > 0.56f && v < 0.7f && !(Mathf.Abs(u) < 0.1f && v < 0.64f);
            float w = 0.5f - (0.45f - v) * 0.08f;
            bool bin = Mathf.Abs(u) < w && v < 0.36f && v > -0.72f;
            bool slot = bin && Mathf.Abs(Mathf.Repeat(u + 0.125f, 0.25f) - 0.125f) < 0.035f && v < 0.22f && v > -0.58f;
            if (slot) return new Color(0.55f, 0.75f, 1f, 1f);
            if (lid || handle || bin) return Color.white;
            return new Color(0f, 0f, 0f, 0f);
        }

        private static Color ArrowPixel(float u, float v)
        {
            // green chevron pointing right, dark outline (u in -0.5..0.5, v in -1..1)
            bool Shape(float e) => u > -0.42f - e && u < 0.42f + e && Mathf.Abs(v) < (0.42f + e - u) * 2.1f && Mathf.Abs(v) > (0.42f - e - u) * 2.1f - 0.75f - e * 3f;
            if (Shape(0f)) return Color.Lerp(new Color(0.15f, 0.62f, 0.12f), new Color(0.55f, 0.98f, 0.35f), (v + 1f) * 0.5f);
            if (Shape(0.06f)) return new Color(0.05f, 0.25f, 0.06f, 1f);
            return new Color(0f, 0f, 0f, 0f);
        }

        private static Color CheckPixel(float u, float v)
        {
            float d = new Vector2(u, v).magnitude;
            if (d > 0.95f) return new Color(0f, 0f, 0f, 0f);
            if (d > 0.82f) return new Color(0.05f, 0.35f, 0.15f, 1f);
            return CheckShape(u, v) ? Color.white : Color.Lerp(new Color(0.15f, 0.62f, 0.3f), new Color(0.4f, 0.9f, 0.5f), (v + 1f) * 0.5f);
        }

        private static bool CheckShape(float u, float v)
        {
            float a = Mathf.Abs((v + 0.1f) - (-(u + 0.25f))) < 0.16f && u > -0.55f && u < -0.12f ? 1f : 0f;
            float b = Mathf.Abs((v + 0.35f) - (u + 0.12f) * 1.25f) < 0.16f && u > -0.2f && u < 0.55f ? 1f : 0f;
            return a + b > 0f;
        }

        private static Color RefreshPixel(float u, float v)
        {
            float r = Mathf.Sqrt(u * u + v * v);
            float a = Mathf.Atan2(v, u) * Mathf.Rad2Deg;
            bool ring = r > 0.48f && r < 0.68f && a > -140f && a < 160f;
            Vector2 tip = new Vector2(Mathf.Cos(160f * Mathf.Deg2Rad), Mathf.Sin(160f * Mathf.Deg2Rad)) * 0.58f;
            Vector2 p = new Vector2(u, v) - tip;
            bool head = p.y < 0.05f && p.y > -0.38f && Mathf.Abs(p.x) < (p.y + 0.38f) * 0.75f;
            return ring || head ? Color.white : new Color(0f, 0f, 0f, 0f);
        }

        // ================================================================== raster

        private static float Hash(float x, float y, int seed)
        {
            float h = Mathf.Sin(x * 127.1f + y * 311.7f + seed * 0.123f) * 43758.5453f;
            return h - Mathf.Floor(h);
        }

        /// <summary>First 16 hex chars of the SHA-1 of a file (placeholder marker, approvals, import plan).</summary>
        public static string FileHash(string path)
        {
            using (var sha = System.Security.Cryptography.SHA1.Create())
            {
                return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-", "").Substring(0, 16);
            }
        }

        private static Color Hex(string h) => ColorUtility.TryParseHtmlString("#" + h, out Color c) ? c : Color.magenta;

        /// <summary>Rasterises a shape (v in -1..1, u scaled by the same unit) with 2x2 supersampling (ASTC 6x6 on Android).</summary>
        /// <summary>importer.userData of files this builder generated. A PNG at the same path WITHOUT it is the owner's
        /// final art and is never overwritten.</summary>
        public const string ProceduralMarker = "procedural-mail-placeholder";

        public static Sprite Gen(string name, int w, int h, Func<float, float, Color> shape, int androidMax) =>
            GenAt(Dir, name, w, h, shape, androidMax);

        /// <summary>Writes one placeholder unless the PNG at that path is the owner's (no marker, or marker of other content).
        /// Import settings follow MailArtworkManifest.json when the file is listed there (one rule for builder and manager).</summary>
        public static Sprite GenAt(string dir, string name, int w, int h, Func<float, float, Color> shape, int androidMax) =>
            GenAt(dir, name, () => Rasterize(w, h, shape), androidMax);

        /// <summary>True when the PNG at that path is the owner's (no builder marker, or the marker of other content).</summary>
        public static bool IsOwnerFile(string path) =>
            File.Exists(path) && AssetImporter.GetAtPath(path) is TextureImporter imp && imp.userData != ProceduralMarker + ":" + FileHash(path);

        /// <summary>Writes one placeholder produced by make() unless the PNG at that path is the owner's (then make() never runs).</summary>
        public static Sprite GenAt(string dir, string name, Func<Texture2D> make, int androidMax)
        {
            string existing = dir + "/" + name + ".png";
            if (IsOwnerFile(existing))
            {
                return AssetDatabase.LoadAssetAtPath<Sprite>(existing); // user-supplied art: keep it
            }

            Texture2D tex = make();
            return Write(dir, name, tex, androidMax);
        }

        public static Texture2D Rasterize(int w, int h, Func<float, float, Color> shape)
        {
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Color acc = new Color(0f, 0f, 0f, 0f);
                for (int sy = 0; sy < 2; sy++)
                for (int sx = 0; sx < 2; sx++)
                {
                    float u = (x + (sx + 0.5f) / 2f - w * 0.5f) / (h * 0.5f), v = (y + (sy + 0.5f) / 2f - h * 0.5f) / (h * 0.5f);
                    Color c = shape(u, v);
                    acc += new Color(c.r * c.a, c.g * c.a, c.b * c.a, c.a) * 0.25f;
                }

                px[x + y * w] = acc.a > 0f ? new Color(acc.r / acc.a, acc.g / acc.a, acc.b / acc.a, acc.a) : acc;
            }

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Sprite Write(string dir, string name, Texture2D tex, int androidMax)
        {
            string path = dir + "/" + name + ".png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.npotScale = TextureImporterNPOTScale.None;
            imp.userData = ProceduralMarker + ":" + FileHash(path); // a replaced PNG no longer matches -> it is kept
            MailArtworkEntry entry = MailArtwork.Find(name + ".png");
            if (entry != null && entry.AssetPath != path) entry = null; // same name, other folder (e.g. official banners)
            if (entry != null)
            {
                MailArtwork.ApplyImportSettings(entry, imp); // banners ASTC 6x6 / max 1024, icons ASTC 4x4
            }
            else
            {
                TextureImporterPlatformSettings android = imp.GetPlatformTextureSettings("Android");
                android.overridden = true;
                android.maxTextureSize = androidMax;
                android.format = TextureImporterFormat.ASTC_6x6;
                imp.SetPlatformTextureSettings(android);
            }
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
