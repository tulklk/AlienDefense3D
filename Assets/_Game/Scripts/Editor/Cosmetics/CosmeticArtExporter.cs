using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.EditorTools.Cosmetics
{
    /// <summary>Writes the Galactic Commanders Collection art: individual 1024 px PNG masters into Assets/_Game/Art/Cosmetics/{Avatars,Frames}
    /// (imported as 512 px UI sprites) and review contact sheets into Docs/Cosmetics/Review (outside Assets: never runtime textures).</summary>
    public static class CosmeticArtExporter
    {
        public const string AvatarDir = "Assets/_Game/Art/Cosmetics/Avatars";
        public const string FrameDir = "Assets/_Game/Art/Cosmetics/Frames";
        public const string ReviewDir = "Docs/Cosmetics/Review";
        public const int MasterSize = 1024;

        [MenuItem("AlienDefense/Cosmetics/1. Paint Frames (20)")]
        public static void PaintFrames() => PaintFrames(null);

        public static int PaintFrames(ICollection<string> only)
        {
            Directory.CreateDirectory(FrameDir);
            int n = 0;
            foreach ((string id, string file) in CosmeticFramePainter.Catalog())
            {
                if (only != null && !only.Contains(id)) continue;
                Texture2D t = CosmeticFramePainter.Paint(id, MasterSize);
                File.WriteAllBytes(FrameDir + "/" + file + ".png", t.EncodeToPNG());
                Object.DestroyImmediate(t);
                n++;
            }

            AssetDatabase.Refresh();
            ConfigureImports(FrameDir);
            return n;
        }

        [MenuItem("AlienDefense/Cosmetics/2. Paint Avatars (20)")]
        public static void PaintAvatars() => PaintAvatars(null);

        public static int PaintAvatars(ICollection<string> only)
        {
            Directory.CreateDirectory(AvatarDir);
            int n = 0;
            foreach ((string id, string file) in CosmeticAvatarPainter.Catalog())
            {
                if (only != null && !only.Contains(id)) continue;
                Texture2D t = CosmeticAvatarPainter.Paint(id, MasterSize);
                File.WriteAllBytes(AvatarDir + "/" + file + ".png", t.EncodeToPNG());
                Object.DestroyImmediate(t);
                n++;
            }

            AssetDatabase.Refresh();
            ConfigureImports(AvatarDir);
            return n;
        }

        /// <summary>UI sprite import: single sprite, alpha, clamp, bilinear, no mipmaps, 512 max, ASTC 6x6 on Android, not readable.</summary>
        public static void ConfigureImports(string dir)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { dir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                if (imp == null) continue;
                bool dirty = imp.textureType != TextureImporterType.Sprite || imp.mipmapEnabled || imp.maxTextureSize != 512 || imp.isReadable;
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.alphaIsTransparency = true;
                imp.alphaSource = TextureImporterAlphaSource.FromInput;
                imp.mipmapEnabled = false;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.filterMode = FilterMode.Bilinear;
                imp.isReadable = false;
                imp.maxTextureSize = 512;
                imp.textureCompression = TextureImporterCompression.Compressed;
                TextureImporterPlatformSettings android = imp.GetPlatformTextureSettings("Android");
                if (!android.overridden || android.format != TextureImporterFormat.ASTC_6x6 || android.maxTextureSize != 512)
                {
                    android.overridden = true;
                    android.maxTextureSize = 512;
                    android.format = TextureImporterFormat.ASTC_6x6;
                    imp.SetPlatformTextureSettings(android);
                    dirty = true;
                }

                if (dirty) imp.SaveAndReimport();
            }
        }

        [MenuItem("AlienDefense/Cosmetics/3. Contact Sheets")]
        public static void ContactSheets()
        {
            Directory.CreateDirectory(ReviewDir);
            Sheet(AvatarDir, CosmeticAvatarPainter.Catalog(), ReviewDir + "/Avatar_Collection_20.png", new Color(0.12f, 0.16f, 0.28f, 1f), false);
            Sheet(FrameDir, CosmeticFramePainter.Catalog(), ReviewDir + "/Frame_Collection_20.png", new Color(0.12f, 0.16f, 0.28f, 1f), true);
            Combined(ReviewDir + "/Combined_Avatar_Frame_Preview.png");
        }

        private static Texture2D Load(string dir, string file)
        {
            string path = dir + "/" + file + ".png";
            if (!File.Exists(path)) return null;
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.LoadImage(File.ReadAllBytes(path));
            return t;
        }

        private static void Sheet(string dir, IEnumerable<(string id, string file)> items, string outPath, Color bg, bool frames)
        {
            const int cell = 256, pad = 16, cols = 4, rows = 5;
            int w = cols * (cell + pad) + pad, h = rows * (cell + pad) + pad;
            var sheet = new CosmeticCanvas(Mathf.Max(w, h));
            int size = sheet.Size;
            sheet.Shape(CosmeticCanvas.RoundBox(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), 0f), CosmeticCanvas.Solid(bg));
            int i = 0;
            foreach ((string id, string file) in items)
            {
                Texture2D t = Load(dir, file);
                int cx = i % cols, cy = rows - 1 - i / cols;
                var r = new Rect((pad + cx * (cell + pad)) / (float)size, (pad + cy * (cell + pad)) / (float)size, cell / (float)size, cell / (float)size);
                if (frames) sheet.Shape(CosmeticCanvas.RoundBox(r.center, new Vector2(r.width * 0.37f, r.height * 0.37f), r.width * 0.1f), CosmeticCanvas.Solid(new Color(0.25f, 0.45f, 0.85f, 1f)));
                if (t != null) { sheet.DrawTexture(t, r); Object.DestroyImmediate(t); }
                i++;
            }

            File.WriteAllBytes(outPath, sheet.ToTexture().EncodeToPNG());
        }

        private static void Combined(string outPath)
        {
            var pairs = new (string a, string f)[]
            {
                ("avatar_001_alien_commander", "frame_001_silver_standard"), ("avatar_003_nova_valkyrie", "frame_002_holographic_glow"),
                ("avatar_007_toxic_mutant", "frame_008_toxic_reactor"), ("avatar_009_frost_guardian", "frame_007_frozen_crystal"),
                ("avatar_012_crimson_warlord", "frame_011_inferno_core"), ("avatar_014_ancient_pharaoh", "frame_015_pharaohs_treasure"),
                ("avatar_016_galactic_emperor", "frame_016_royal_commander"), ("avatar_018_dragon_commander", "frame_018_inferno_dragon"),
                ("avatar_019_cosmic_overlord", "frame_019_nebula_portal"), ("avatar_020_genesis_guardian", "frame_020_genesis_crown"),
                ("avatar_002_zombie_engineer", "frame_020_genesis_crown"), ("avatar_017_celestial_queen", "frame_005_zombie_hazard"),
            };
            const int cell = 256, pad = 16, cols = 4;
            int rows = Mathf.CeilToInt(pairs.Length / (float)cols);
            int w = cols * (cell + pad) + pad, h = rows * (cell + pad) + pad + 140;
            var sheet = new CosmeticCanvas(Mathf.Max(w, h));
            int size = sheet.Size;
            sheet.Shape(CosmeticCanvas.RoundBox(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), 0f), CosmeticCanvas.Solid(new Color(0.12f, 0.16f, 0.28f, 1f)));
            for (int i = 0; i < pairs.Length; i++)
            {
                int cx = i % cols, cy = rows - 1 - i / cols;
                var r = new Rect((pad + cx * (cell + pad)) / (float)size, (140 + pad + cy * (cell + pad)) / (float)size, cell / (float)size, cell / (float)size);
                Compose(sheet, r, pairs[i].a, pairs[i].f);
            }

            // small-size row: the same first four pairs at 96 / 64 / 48 px equivalents
            int[] small = { 96, 64, 48, 64 };
            float x = pad;
            for (int i = 0; i < 4; i++)
            {
                var r = new Rect(x / size, pad / (float)size, small[i] / (float)size, small[i] / (float)size);
                Compose(sheet, r, pairs[i + 4].a, pairs[i + 4].f);
                x += small[i] + pad * 2;
            }

            File.WriteAllBytes(outPath, sheet.ToTexture().EncodeToPNG());
        }

        /// <summary>The runtime layering: avatar inside the portrait opening (74%), frame over the full cell.</summary>
        public static void Compose(CosmeticCanvas sheet, Rect r, string avatarFile, string frameFile)
        {
            Texture2D a = Load(AvatarDir, avatarFile), f = Load(FrameDir, frameFile);
            float k = CosmeticFramePainter.OpeningHalf * 2f;
            var inner = new Rect(r.center.x - r.width * k * 0.5f, r.center.y - r.height * k * 0.5f, r.width * k, r.height * k);
            if (a != null) { sheet.DrawTexture(a, inner); Object.DestroyImmediate(a); }
            if (f != null) { sheet.DrawTexture(f, r); Object.DestroyImmediate(f); }
        }
    }
}
