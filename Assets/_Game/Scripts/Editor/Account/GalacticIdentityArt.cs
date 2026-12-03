using System;
using System.IO;
using AlienDefense.UI.Profile;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.EditorTools.Account
{
    /// <summary>Art for GALACTIC IDENTITY, made once and saved as normal sprites in Assets/_Game/Art/UI/Identity:
    /// - a handful of flat white glyphs drawn procedurally (signed-distance shapes, 4x supersampled): a generic gamepad,
    ///   a device, an ID card and a warning sign. They are our own neutral icons - NOT Google or Play Games marks.
    ///   The official Play Games badge, if the owner adds it as PlayGames_Official.png (from Google's brand
    ///   resources), is used instead of the gamepad - never redrawn, recoloured or stretched;
    /// - the hero UFO, rendered from the real Profile UFO model (MainMenu preview camera) into a transparent PNG, so
    ///   the screen needs no second RenderTexture or 3D model at runtime (cheap on Android; UFO colours unchanged).
    /// Sprites import uncompressed (crisp edges, they are small) with no mipmaps.</summary>
    internal static class GalacticIdentityArt
    {
        public const string Folder = "Assets/_Game/Art/UI/Identity";
        public const string Gamepad = Folder + "/T_Id_Gamepad.png";
        public const string Device = Folder + "/T_Id_Device.png";
        public const string IdCard = Folder + "/T_Id_IdCard.png";
        public const string Warning = Folder + "/T_Id_Warning.png";
        public const string Ufo = Folder + "/T_Id_Ufo.png";
        public const string OfficialPlayGames = Folder + "/PlayGames_Official.png";

        // ---- Google sign-in (official assets: see Google/SOURCE.txt; only the button SHAPE is drawn here)
        public const string GoogleFolder = Folder + "/Google";
        public const string GoogleLogo = GoogleFolder + "/T_Google_G_Logo.png";
        public const string GoogleButton = Folder + "/T_Id_GoogleButton.png";
        public const string RobotoMediumTtf = GoogleFolder + "/Roboto-Medium.ttf";
        public const string RobotoMediumSdf = GoogleFolder + "/Roboto-Medium SDF.asset";

        private const int Size = 256;
        private const int Super = 4;

        /// <summary>Creates the glyphs that are missing (never overwrites an existing file) and returns true when the UFO exists.</summary>
        public static void EnsureIcons()
        {
            Directory.CreateDirectory(Folder);
            Make(Gamepad, GamepadSdf);
            Make(Device, DeviceSdf);
            Make(IdCard, IdCardSdf);
            Make(Warning, WarningSdf);
            MakeGoogleButton();
            if (File.Exists(GoogleLogo)) ConfigureSprite(GoogleLogo);
        }

        /// <summary>Google light theme button SHAPE (branding guidelines): fill #FFFFFF, thin stroke #747775, rounded
        /// corners. 9-sliced so it stretches to any width without blurring the corners. The logo is a separate image.</summary>
        private static void MakeGoogleButton()
        {
            if (File.Exists(GoogleButton)) return;
            const int size = 128;
            const float radius = 30f, stroke = 3f;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color32[size * size];
            var fill = new Color(1f, 1f, 1f, 1f);
            var line = new Color(0x74 / 255f, 0x77 / 255f, 0x75 / 255f, 1f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float cover = 0f, inner = 0f;
                    for (int sy = 0; sy < Super; sy++)
                    {
                        for (int sx = 0; sx < Super; sx++)
                        {
                            var p = new Vector2(x + (sx + 0.5f) / Super - size * 0.5f, y + (sy + 0.5f) / Super - size * 0.5f);
                            float d = RoundBox(p, new Vector2(size * 0.5f - 1f, size * 0.5f - 1f), radius);
                            if (d <= 0f) cover += 1f;
                            if (d <= -stroke) inner += 1f;
                        }
                    }

                    cover /= Super * Super;
                    inner /= Super * Super;
                    Color c = Color.Lerp(line, fill, cover > 0f ? inner / cover : 0f);
                    c.a = cover;
                    px[y * size + x] = c;
                }
            }

            tex.SetPixels32(px);
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(GoogleButton, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(GoogleButton);
            ConfigureSprite(GoogleButton);
            var importer = (TextureImporter)AssetImporter.GetAtPath(GoogleButton);
            importer.spriteBorder = new Vector4(40f, 40f, 40f, 40f);
            importer.SaveAndReimport();
        }

        /// <summary>Roboto Medium - the font Google specifies for Android sign-in buttons - as a dynamic TMP font asset;
        /// Basic Latin is pre-added so the labels never wait for glyphs.</summary>
        public static TMPro.TMP_FontAsset EnsureRobotoMedium()
        {
            var existing = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>(RobotoMediumSdf);
            if (existing != null) return existing;
            var font = AssetDatabase.LoadAssetAtPath<Font>(RobotoMediumTtf);
            if (font == null) return null;
            TMPro.TMP_FontAsset asset = TMPro.TMP_FontAsset.CreateFontAsset(font, 90, 9, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024,
                TMPro.AtlasPopulationMode.Dynamic, true);
            asset.name = "Roboto-Medium SDF";
            AssetDatabase.CreateAsset(asset, RobotoMediumSdf);
            asset.material.name = "Roboto-Medium SDF Material";
            AssetDatabase.AddObjectToAsset(asset.material, asset);
            asset.atlasTextures[0].name = "Roboto-Medium SDF Atlas";
            AssetDatabase.AddObjectToAsset(asset.atlasTextures[0], asset);
            var basicLatin = new System.Text.StringBuilder();
            for (char c = (char)32; c < (char)127; c++) basicLatin.Append(c);
            basicLatin.Append('…');
            asset.TryAddCharacters(basicLatin.ToString());
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return asset;
        }

        // ------------------------------------------------------------------ glyph shapes (distance in 0..1 UV space, <0 inside)

        private static float GamepadSdf(Vector2 p)
        {
            // body: wide rounded capsule with two grips
            float body = RoundBox(p - new Vector2(0.5f, 0.54f), new Vector2(0.3f, 0.13f), 0.12f);
            float gripL = Circle(p - new Vector2(0.27f, 0.38f), 0.13f);
            float gripR = Circle(p - new Vector2(0.73f, 0.38f), 0.13f);
            float shape = Mathf.Min(body, Mathf.Min(gripL, gripR));
            // cut-outs: d-pad (left) and two buttons (right)
            float dpadH = Box(p - new Vector2(0.31f, 0.55f), new Vector2(0.075f, 0.024f));
            float dpadV = Box(p - new Vector2(0.31f, 0.55f), new Vector2(0.024f, 0.075f));
            float b1 = Circle(p - new Vector2(0.66f, 0.6f), 0.032f);
            float b2 = Circle(p - new Vector2(0.73f, 0.51f), 0.032f);
            float holes = Mathf.Min(Mathf.Min(dpadH, dpadV), Mathf.Min(b1, b2));
            return Mathf.Max(shape, -holes);
        }

        private static float DeviceSdf(Vector2 p)
        {
            float outer = RoundBox(p - new Vector2(0.5f, 0.5f), new Vector2(0.2f, 0.36f), 0.06f);
            float inner = RoundBox(p - new Vector2(0.5f, 0.53f), new Vector2(0.155f, 0.27f), 0.02f);
            float button = Circle(p - new Vector2(0.5f, 0.2f), 0.03f);
            return Mathf.Max(outer, -Mathf.Min(inner, button));
        }

        private static float IdCardSdf(Vector2 p)
        {
            float outer = RoundBox(p - new Vector2(0.5f, 0.5f), new Vector2(0.38f, 0.26f), 0.06f);
            float inner = RoundBox(p - new Vector2(0.5f, 0.5f), new Vector2(0.33f, 0.21f), 0.03f);
            float frame = Mathf.Max(outer, -inner);
            float head = Circle(p - new Vector2(0.33f, 0.57f), 0.06f);
            float shoulders = RoundBox(p - new Vector2(0.33f, 0.4f), new Vector2(0.09f, 0.05f), 0.04f);
            float line1 = RoundBox(p - new Vector2(0.62f, 0.58f), new Vector2(0.13f, 0.025f), 0.02f);
            float line2 = RoundBox(p - new Vector2(0.59f, 0.46f), new Vector2(0.1f, 0.025f), 0.02f);
            return Mathf.Min(Mathf.Min(frame, Mathf.Min(head, shoulders)), Mathf.Min(line1, line2));
        }

        private static float WarningSdf(Vector2 p)
        {
            float tri = RoundTriangle(p - new Vector2(0.5f, 0.46f), 0.36f, 0.05f);
            float bar = RoundBox(p - new Vector2(0.5f, 0.52f), new Vector2(0.03f, 0.12f), 0.03f);
            float dot = Circle(p - new Vector2(0.5f, 0.31f), 0.038f);
            return Mathf.Max(tri, -Mathf.Min(bar, dot));
        }

        private static float Circle(Vector2 p, float r) => p.magnitude - r;

        private static float Box(Vector2 p, Vector2 b)
        {
            Vector2 d = new Vector2(Mathf.Abs(p.x) - b.x, Mathf.Abs(p.y) - b.y);
            return new Vector2(Mathf.Max(d.x, 0f), Mathf.Max(d.y, 0f)).magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0f);
        }

        private static float RoundBox(Vector2 p, Vector2 b, float r) => Box(p, b - new Vector2(r, r)) - r;

        private static float RoundTriangle(Vector2 p, float size, float r)
        {
            // equilateral triangle pointing up, centred at the origin (iq's sdEquilateralTriangle)
            float k = Mathf.Sqrt(3f);
            float s = size - r;
            p.x = Mathf.Abs(p.x) - s;
            p.y = p.y + s / k;
            if (p.x + k * p.y > 0f) p = new Vector2(p.x - k * p.y, -k * p.x - p.y) / 2f;
            p.x -= Mathf.Clamp(p.x, -2f * s, 0f);
            return -p.magnitude * Mathf.Sign(p.y) - r;
        }

        private static void Make(string path, Func<Vector2, float> sdf)
        {
            if (File.Exists(path)) return;
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            var pixels = new Color32[Size * Size];
            float aa = 1.2f / (Size * Super);
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float cover = 0f;
                    for (int sy = 0; sy < Super; sy++)
                    {
                        for (int sx = 0; sx < Super; sx++)
                        {
                            var uv = new Vector2((x + (sx + 0.5f) / Super) / Size, (y + (sy + 0.5f) / Super) / Size);
                            cover += Mathf.Clamp01(0.5f - sdf(uv) / aa);
                        }
                    }

                    pixels[y * Size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255f * cover / (Super * Super)));
                }
            }

            tex.SetPixels32(pixels);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            ConfigureSprite(path);
        }

        public static void ConfigureSprite(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 1024;
            importer.SaveAndReimport();
        }

        // ------------------------------------------------------------------ hero UFO (rendered from the real model)

        /// <summary>The hero UFO comes from the Profile UFO preview while it is LIVE (Play mode, Profile open): that is
        /// the only moment the rig is framed and lit exactly like the Profile screen (in Edit mode the preview camera is
        /// not framed and renders nothing). The builder never writes an empty sprite: it only reports when it is missing.</summary>
        public static string BakeUfo(bool force)
        {
            if (File.Exists(Ufo) && !force) return "UFO sprite kept";
            return "UFO sprite missing: enter Play mode, open the Profile, then run AlienDefense/Account/Bake Galactic Identity UFO";
        }

        [MenuItem("AlienDefense/Account/Bake Galactic Identity UFO (Play mode, Profile open)")]
        private static void BakeUfoMenu() => Debug.Log("[GalacticIdentity] " + BakeUfoFromLivePreview());

        /// <summary>Reads the Profile preview RenderTexture (transparent background, real UFO with its green lights),
        /// crops it to the model with 24 px padding and saves it as the hero sprite.</summary>
        public static string BakeUfoFromLivePreview()
        {
            if (!EditorApplication.isPlaying) return "enter Play mode and open the Profile first";
            var preview = UnityEngine.Object.FindFirstObjectByType<ProfileUfoPreviewController>(FindObjectsInactive.Include);
            var raw = preview != null ? new SerializedObject(preview).FindProperty("_targetImage").objectReferenceValue as UnityEngine.UI.RawImage : null;
            var rt = raw != null ? raw.texture as RenderTexture : null;
            if (rt == null || !raw.gameObject.activeInHierarchy) return "open the Profile screen first (the UFO preview is not rendering)";

            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = previous;
            Color32[] px = tex.GetPixels32();
            int minX = rt.width, minY = rt.height, maxX = -1, maxY = -1;
            for (int y = 0; y < rt.height; y++)
            {
                for (int x = 0; x < rt.width; x++)
                {
                    if (px[y * rt.width + x].a <= 8) continue;
                    minX = Mathf.Min(minX, x);
                    maxX = Mathf.Max(maxX, x);
                    minY = Mathf.Min(minY, y);
                    maxY = Mathf.Max(maxY, y);
                }
            }

            if (maxX < 0)
            {
                UnityEngine.Object.Destroy(tex);
                return "the preview is empty - wait for the UFO to appear and run again";
            }

            const int pad = 24;
            minX = Mathf.Max(0, minX - pad);
            minY = Mathf.Max(0, minY - pad);
            maxX = Mathf.Min(rt.width - 1, maxX + pad);
            maxY = Mathf.Min(rt.height - 1, maxY + pad);
            int w = maxX - minX + 1, h = maxY - minY + 1;
            var crop = new Texture2D(w, h, TextureFormat.RGBA32, false);
            crop.SetPixels(tex.GetPixels(minX, minY, w, h));
            crop.Apply();
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(Ufo, crop.EncodeToPNG());
            UnityEngine.Object.Destroy(tex);
            UnityEngine.Object.Destroy(crop);
            AssetDatabase.ImportAsset(Ufo);
            ConfigureSprite(Ufo);
            return "UFO sprite baked from the live Profile preview (" + w + "x" + h + ")";
        }
    }
}
