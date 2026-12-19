using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AlienDefense.UI;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.U2D;
using UnityEngine.U2D.Animation;

namespace AlienDefense.EditorTools.VictoryAlien
{
    /// <summary>Rigs the supplied AlienVictory_PurpleAvatar_Kit (upper body only) with Unity 2D Animation. The kit is read, never written:
    /// its PNGs are resampled to the proportions of the kit's finished mascot into one rig sheet, then bones, mesh and weights are
    /// written to the sheet's sprites through the Sprite Editor data providers (so they open in the Skinning Editor), and
    /// PF_VictoryAlien_UpperBody is assembled in a relaxed "arms half up" rest pose.
    ///
    /// Coordinates: kit layout pixels with y up and the origin at the middle of the suit's hem; 100 layout px = 1 unit. Left / right are
    /// the viewer's.</summary>
    internal static class VictoryAlienRigBuilder
    {
        public const string Kit = "Assets/AlienVictory_PurpleAvatar_Kit/Sprites/";
        public const string ArtDir = "Assets/_Game/Art/UI/VictoryAlien";
        public const string SheetPath = ArtDir + "/T_VictoryAlien_Rig.png";
        public const string PrefabPath = "Assets/_Game/Prefabs/UI/Play/PF_VictoryAlien_UpperBody.prefab";
        private const float Px = 1.25f;        // sheet pixels per layout pixel
        private const float Unit = 0.01f;      // layout pixels -> units
        private const int SheetSize = 1024;

        // ------------------------------------------------------------------ 2D rigid transforms

        internal readonly struct Pose
        {
            public readonly Vector2 P;
            public readonly float A;
            public Pose(float x, float y, float a) { P = new Vector2(x, y); A = a; }
            public Pose(Vector2 p, float a) { P = p; A = a; }
            public Vector2 Apply(Vector2 v) => P + Rot(v, A);
            public Pose Mul(Pose b) => new Pose(Apply(b.P), A + b.A);
            public Pose Inverse() => new Pose(Rot(-P, -A), -A);
            public Pose Mirror() => new Pose(new Vector2(-P.x, P.y), 180f - A);
        }

        private static Vector2 Rot(Vector2 v, float deg)
        {
            float r = deg * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }

        /// <summary>Kit layout (top-left origin, 640 wide) to rig space.</summary>
        private static Vector2 K(float x, float y) => new Vector2(x - 320f, 492f - y);

        // ------------------------------------------------------------------ skeleton (rest pose)

        internal sealed class Bone
        {
            public string Name, Parent;
            public Pose Rest;
            public float Length;
        }

        // ---- proportions measured on the kit's finished mascot (Preview/Mascot_Celebrate_Reference.png, 2.559 layout px per pixel):
        // short chunky arms, fists as wide as the collar is tall, elbows down, forearms leaning out.
        private const float UpperLength = 71f, ForeLength = 62f, HandLength = 49f;
        private const float RestUpper = 210f, RestFore = 119f, HandTurn = -3.6f; // world angles of the viewer's left arm

        internal static readonly List<Bone> Bones = BuildBones(); // after the measurements above (static initialisation order)
        private static Dictionary<string, Bone> _byName;
        internal static Bone B(string name) => (_byName ??= Bones.ToDictionary(b => b.Name))[name];

        private static float Angle(Vector2 d) => Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;

        private static List<Bone> BuildBones()
        {
            var list = new List<Bone>
            {
                new Bone { Name = "Root", Parent = null, Rest = new Pose(0f, 0f, 0f), Length = 10f },
                new Bone { Name = "Spine", Parent = "Root", Rest = new Pose(K(320f, 480f), 90f), Length = 80f },
                new Bone { Name = "Chest", Parent = "Spine", Rest = new Pose(K(320f, 400f), 90f), Length = 65f },
                new Bone { Name = "Neck", Parent = "Chest", Rest = new Pose(K(320f, 330f), 90f), Length = 18f },
                new Bone { Name = "Head", Parent = "Neck", Rest = new Pose(K(320f, 312f), 90f), Length = 290f },
            };
            Vector2 shoulderBase = K(285f, 362f), joint = K(240.7f, 377f);
            var shoulder = new Pose(shoulderBase, Angle(joint - shoulderBase));
            var upper = new Pose(joint, RestUpper);
            var fore = new Pose(upper.Apply(new Vector2(UpperLength, 0f)), RestFore);
            var hand = new Pose(fore.Apply(new Vector2(ForeLength, 0f)), RestFore + HandTurn);
            var left = new[]
            {
                ("Shoulder", "Chest", shoulder, (joint - shoulderBase).magnitude), ("UpperArm", "Shoulder", upper, UpperLength),
                ("Forearm", "UpperArm", fore, ForeLength), ("Hand", "Forearm", hand, HandLength),
            };
            foreach (string side in new[] { "_L", "_R" })
            {
                foreach ((string name, string parent, Pose pose, float length) in left)
                {
                    list.Add(new Bone { Name = name + side, Parent = parent == "Chest" ? parent : parent + side, Rest = side == "_L" ? pose : pose.Mirror(), Length = length });
                }
            }

            return list;
        }

        /// <summary>Rest transform of a bone relative to its parent.</summary>
        internal static Pose Local(Bone b) => b.Parent == null ? b.Rest : B(b.Parent).Rest.Inverse().Mul(b.Rest);

        // ------------------------------------------------------------------ sprites

        private sealed class Part
        {
            public string Name, File;
            public Rect Art;            // where it is drawn, rig space (y up); arms: their own bone's space, bone pointing up
            public Func<Vector2, Vector3> Source; // drawing point -> kit pixel (y up) + alpha factor; null = the whole kit picture fills Art
            public string Main;         // the bone the artwork hangs on; null = plain sprite on the Head bone
            public Pose MainArt;        // that bone's transform in the artwork
            public Vector3 Tint = Vector3.one; // only on the suit's purple
            public string[] Skin = Array.Empty<string>();
            public Func<Vector2, float[]> Weights;
            public int Order;
            public int Cells = 9;
            public RectInt Sheet;
        }

        private static Rect R(float x, float y, float w, float h) => new Rect(x - 320f, 492f - y - h, w, h);

        private static float Step(float a, float b, float v)
        {
            float t = Mathf.Clamp01((v - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        // ---- arm artwork: kit pixels, y down. The kit's "Forearm_Fist_R" is the arm that leans out on the viewer's LEFT in the finished
        // mascot (and _L the right one), so the forearms are used crosswise.
        private static readonly Vector2 ForeElbow = new Vector2(118f, 172f), ForeWrist = new Vector2(72f, 93f), ForeSize = new Vector2(163f, 220f);
        private static readonly Vector2 UpperJoint = new Vector2(88f, 108f), UpperElbow = new Vector2(37f, 205f), UpperSize = new Vector2(187f, 236f);
        private const float SleeveWidth = 1.02f, FistScale = 0.913f, JointRadius = 37f;

        /// <summary>Kit point "along" pixels up the limb from a and "across" pixels to its right, returned y up.</summary>
        private static Vector2 OnLimb(Vector2 a, Vector2 b, Vector2 size, float along, float across)
        {
            Vector2 u = new Vector2(b.x - a.x, a.y - b.y).normalized, v = new Vector2(u.y, -u.x);
            return new Vector2(a.x, size.y - a.y) + u * along + v * across;
        }

        /// <summary>The same spot on the other side's picture (the kit's right and left arms are mirrored drawings of slightly different size).</summary>
        private static Vector2 OnSide(Vector2 p, Vector2 size, bool mirrored, Vector2 other) => mirrored ? new Vector2((size.x - p.x) * other.x / size.x, p.y * other.y / size.y) : p;

        private static Vector3 ForearmSource(Vector2 p, bool mirrored)
        {
            float across = mirrored ? -p.x : p.x, artLength = (ForeWrist - ForeElbow).magnitude;
            float along = p.y < 0f ? p.y / SleeveWidth : p.y < ForeLength ? p.y * artLength / ForeLength : artLength + (p.y - ForeLength) / FistScale; // sleeve shortened, fist kept round
            float width = Mathf.Lerp(SleeveWidth, FistScale, Step(ForeLength - 2f, ForeLength + 14f, p.y));
            Vector2 at = OnSide(OnLimb(ForeElbow, ForeWrist, ForeSize, along, across / width), ForeSize, mirrored, new Vector2(168f, 222f));
            // the elbow melts into the round end of the upper arm right under it: no hard ring where the two drawings overlap
            float melt = Step(0.5f, 0.98f, p.magnitude / JointRadius) * Step(6f, -12f, p.y);
            return new Vector3(at.x, at.y, 1f - melt);
        }

        private static Vector3 UpperArmSource(Vector2 p, bool mirrored, bool melt)
        {
            float across = mirrored ? -p.x : p.x;
            // the open sleeve end of the drawing is never reached: its last clean stretch is drawn out over the elbow instead
            float along = p.y < 0f ? p.y * 1.3f : p.y * 92f / (UpperLength + JointRadius);
            float width = Mathf.Lerp(1.05f, 1.22f, Step(0f, UpperLength, p.y));
            Vector2 at = OnSide(OnLimb(UpperJoint, UpperElbow, UpperSize, along, across / width), UpperSize, mirrored, new Vector2(186f, 236f));
            float elbow = p.y > UpperLength ? 1f - Step(0.97f, 1.02f, new Vector2(p.x, p.y - UpperLength).magnitude / JointRadius) : 1f;
            float limit = Mathf.Lerp(41f, JointRadius, Step(0f, UpperLength, p.y));
            float sides = 1f - Step(0.97f, 1.02f, Mathf.Abs(p.x) / limit); // never wider than the round joints it runs between
            float radius = new Vector2(p.x, Mathf.Min(0f, p.y)).magnitude / 41f;
            float shoulder = melt ? 1f - Step(0.3f, 0.95f, radius) * Step(22f, -10f, p.y) : 1f - Step(0.97f, 1.02f, radius);
            elbow *= sides;
            return new Vector3(at.x, at.y, elbow * shoulder);
        }

        // The finished mascot's face outline (pixel rows of Mascot_Celebrate_Reference.png): row, left edge, right edge.
        private static readonly float[,] Face =
        {
            { 10f, 69f, 120.5f }, { 20f, 53.5f, 136.3f }, { 30f, 44.5f, 144.3f }, { 40f, 39f, 149.2f }, { 50f, 35.8f, 151.6f }, { 60f, 34.6f, 152f },
            { 70f, 35.8f, 150.8f }, { 80f, 39.3f, 147f }, { 90f, 45.6f, 140f }, { 97f, 52.2f, 132.3f }, { 104f, 59.8f, 123.3f }, { 113f, 70f, 112f },
            { 118f, 75.5f, 107f }, { 122f, 81f, 102f }, { 125f, 87.5f, 95.5f }, { 126f, 91.5f, 91.5f },
        };

        private static float FaceEdge(float row, int side)
        {
            int last = Face.GetLength(0) - 1;
            for (int i = 0; i < last; i++)
            {
                if (row > Face[i + 1, 0]) continue;
                float span = Face[i + 1, 0] - Face[i, 0], t = Mathf.Clamp01((row - Face[i, 0]) / span);
                float Slope(int k) => k == 0 ? (Face[1, side] - Face[0, side]) / (Face[1, 0] - Face[0, 0]) : k == last ? (Face[k, side] - Face[k - 1, side]) / (Face[k, 0] - Face[k - 1, 0]) : (Face[k + 1, side] - Face[k - 1, side]) / (Face[k + 1, 0] - Face[k - 1, 0]);
                float t2 = t * t, t3 = t2 * t; // Hermite: a round cheek, no corners between the measured rows
                return (2f * t3 - 3f * t2 + 1f) * Face[i, side] + (t3 - 2f * t2 + t) * span * Slope(i) + (3f * t2 - 2f * t3) * Face[i + 1, side] + (t3 - t2) * span * Slope(i + 1);
            }

            return Face[last, side];
        }

        /// <summary>The kit's bare head has a longer, thinner jaw than the finished mascot. From the forehead down each row is
        /// moved and widened to the mascot's own outline, so the cheeks are full and the nostrils sit where its nostrils are.</summary>
        private static Func<Vector2, Vector3> HeadSource(Rect art)
        {
            const int w = 241, h = 273;
            var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            source.LoadImage(File.ReadAllBytes(Kit + "Head.png"));
            Color32[] px = source.GetPixels32();
            UnityEngine.Object.DestroyImmediate(source);
            var left = new float[h];
            var right = new float[h];
            for (int row = 0; row < h; row++) // rows from the top
            {
                int l = w / 2, r = w / 2, at = (h - 1 - row) * w;
                while (l > 0 && px[at + l - 1].a > 128) l--;
                while (r < w - 1 && px[at + r + 1].a > 128) r++;
                left[row] = l;
                right[row] = r + 1;
            }

            float Edge(float[] edge, float row) // averaged over a few rows: the cut-out's pixel steps never reach the face
            {
                float sum = 0f;
                for (int k = -3; k <= 3; k++) sum += edge[Mathf.Clamp(Mathf.RoundToInt(row) + k, 0, h - 1)];
                return sum / 7f;
            }

            return p =>
            {
                float down = (art.yMax - p.y) / art.height, x = (p.x - art.x) / art.width * w;
                float row = (down + 0.047f * Mathf.Sin(Mathf.PI * Mathf.Clamp01((down - 0.35f) / 0.65f))) * h;
                float blend = Step(12f, 45f, 4.5f + down * 121.5f);
                if (blend <= 0f) return new Vector3(x, h - row, 1f);
                float mascotRow = 4.5f + down * 121.5f, toArt = w / 118f;
                float l = Mathf.Lerp(Edge(left, row), (FaceEdge(mascotRow, 1) - 34f) * toArt, blend), r = Mathf.Lerp(Edge(right, row), (FaceEdge(mascotRow, 2) - 34f) * toArt, blend);
                if (r - l < 0.5f) return Vector3.zero;
                float outside = Mathf.Max(l - x, x - r) / toArt * 2.559f; // layout px beyond the outline
                float alpha = 1f - Step(-1.1f, 0.5f, outside);
                if (alpha <= 0f) return Vector3.zero;
                float across = Mathf.Lerp((x - l) / (r - l), Mathf.Clamp((x - l) / (r - l), 0.02f, 0.98f), Step(0f, 0.2f, blend)); // the drawing's own ragged edge stays out
                return new Vector3(Mathf.LerpUnclamped(Edge(left, row), Edge(right, row), across), h - Mathf.Min(row, h - 14f), alpha);
            };
        }

        private static List<Part> Parts()
        {
            Rect head = R(169f, 15f, 302f, 311f);
            var parts = new List<Part>
            {
                new Part
                {
                    Name = "Body", Art = R(217.5f, 305f, 205f, 208f), Main = "Chest", MainArt = B("Chest").Rest, Order = 10, Cells = 14, Tint = new Vector3(0.87f, 1.35f, 0.85f), // the replacement torso is brighter than the sleeves
                    Skin = new[] { "Spine", "Chest", "Neck", "Shoulder_L", "Shoulder_R" },
                    Weights = p =>
                    {
                        float chest = Step(10f, 100f, p.y);                                        // hem stays on the spine, the chest breathes
                        float neck = 0.5f * Step(140f, 165f, p.y) * (1f - Step(55f, 66f, Mathf.Abs(p.x)));
                        float side = 0.55f * Step(50f, 98f, Mathf.Abs(p.x)) * Step(60f, 115f, p.y); // the suit's shoulders shrug with the arms
                        float rest = 1f - neck - side;
                        return new[] { rest * (1f - chest), rest * chest, neck, p.x < 0f ? side : 0f, p.x < 0f ? 0f : side };
                    },
                },
                new Part { Name = "Head", Art = head, Source = HeadSource(head), Order = 40 },
                new Part { Name = "Eyes_Open", Art = R(184f, 134f, 258f, 97f), Order = 41 },
                new Part { Name = "Eyes_Closed", Art = R(184f, 163f, 258f, 52f), Order = 41 },
                new Part { Name = "Mouth_Open", Art = R(263f, 247f, 94f, 53f), Order = 41 },
                new Part { Name = "Mouth_Smile", Art = R(267f, 254f, 86f, 32f), Order = 41 },
            };
            foreach (bool left in new[] { true, false })
            {
                string s = left ? "_L" : "_R";
                foreach (bool melt in new[] { false, true })
                {
                    parts.Add(new Part
                    {
                        // twice: solid behind the suit (a clean outline), and in front with its shoulder melting into the suit (no seam)
                        Name = (melt ? "UpperArm" : "UpperArmBack") + s, File = "UpperArm" + s, Art = new Rect(-46f, -44f, 92f, 154f),
                        Source = p => UpperArmSource(p, !left, melt), Main = "UpperArm" + s,
                        MainArt = new Pose(0f, 0f, 90f), Order = melt ? 15 : 5, Skin = new[] { "UpperArm" + s },
                        Weights = p => new[] { 1f }, // round ball joints at both ends: the limb turns far, so it stays rigid
                    });
                }

                parts.Add(new Part
                {
                    Name = "Forearm_Fist" + s, File = "Forearm_Fist" + (left ? "_R" : "_L"), Art = new Rect(-50f, -45f, 100f, 210f), Source = p => ForearmSource(p, !left),
                    Main = "Forearm" + s, MainArt = new Pose(0f, 0f, 90f), Order = 20, Skin = new[] { "UpperArm" + s, "Forearm" + s, "Hand" + s },
                    Weights = p =>
                    {
                        float elbow = 0f, wrist = Step(48f, 72f, p.y);
                        return new[] { elbow, 1f - elbow - wrist, wrist };
                    },
                });
            }

            return parts;
        }

        // ------------------------------------------------------------------ sheet

        private static void BuildSheet(List<Part> parts)
        {
            const int pad = 6; // simple shelf packing, tallest first
            int x = pad, y = pad, shelf = 0;
            foreach (Part p in parts.OrderByDescending(q => q.Art.height))
            {
                int w = Mathf.CeilToInt(p.Art.width * Px), h = Mathf.CeilToInt(p.Art.height * Px);
                if (x + w + pad > SheetSize) { x = pad; y += shelf + pad; shelf = 0; }
                p.Sheet = new RectInt(x, y, w, h);
                x += w + pad;
                shelf = Mathf.Max(shelf, h);
            }

            if (y + shelf > SheetSize) throw new InvalidOperationException("rig sheet overflow");
            var sheet = new Color32[SheetSize * SheetSize];
            foreach (Part p in parts)
            {
                var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                source.LoadImage(File.ReadAllBytes(Kit + (p.File ?? p.Name) + ".png"));
                Resample(source.GetPixels32(), source.width, source.height, sheet, p);
                UnityEngine.Object.DestroyImmediate(source);
            }

            var texture = new Texture2D(SheetSize, SheetSize, TextureFormat.RGBA32, false);
            texture.SetPixels32(sheet);
            Directory.CreateDirectory(ArtDir);
            File.WriteAllBytes(SheetPath, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
        }

        /// <summary>Premultiplied, 4 x 4 super-sampled bilinear resize (no dark fringes, no aliasing on the big body art). The kit's
        /// almost-invisible matte specks (alpha under 5 %) are dropped.</summary>
        private static void Resample(Color32[] src, int sw, int sh, Color32[] dst, Part part)
        {
            RectInt to = part.Sheet;
            const int n = 4;
            for (int y = 0; y < to.height; y++)
            {
                for (int x = 0; x < to.width; x++)
                {
                    float r = 0f, g = 0f, b = 0f, a = 0f;
                    for (int s = 0; s < n * n; s++)
                    {
                        float fx = (x + (s % n + 0.5f) / n) / to.width, fy = (y + (s / n + 0.5f) / n) / to.height;
                        Vector3 at = part.Source != null ? part.Source(new Vector2(part.Art.x + fx * part.Art.width, part.Art.y + fy * part.Art.height)) : new Vector3(fx * sw, fy * sh, 1f);
                        if (at.z <= 0f || at.x < 0f || at.y < 0f || at.x > sw || at.y > sh) continue;
                        float u = at.x - 0.5f, v = at.y - 0.5f;
                       
                        int x0 = Mathf.FloorToInt(u), y0 = Mathf.FloorToInt(v);
                        for (int k = 0; k < 4; k++)
                        {
                            float w = ((k & 1) == 0 ? 1f - (u - x0) : u - x0) * ((k >> 1) == 0 ? 1f - (v - y0) : v - y0);
                            Color32 c = src[Mathf.Clamp(y0 + (k >> 1), 0, sh - 1) * sw + Mathf.Clamp(x0 + (k & 1), 0, sw - 1)];
                            if (c.a < 13) continue;
                            float ca = c.a / 255f * w * at.z;
                            r += c.r * ca;
                            g += c.g * ca;
                            b += c.b * ca;
                            a += ca;
                        }
                    }

                    if (a <= 0.0001f) continue;
                    float purple = part.Tint == Vector3.one ? 0f : Step(40f, 90f, (r - g) / a); // the black collar keeps its colour
                    r *= Mathf.Lerp(1f, part.Tint.x, purple);
                    g *= Mathf.Lerp(1f, part.Tint.y, purple);
                    b *= Mathf.Lerp(1f, part.Tint.z, purple);
                    dst[(to.y + y) * SheetSize + to.x + x] = new Color32((byte)Mathf.RoundToInt(r / a), (byte)Mathf.RoundToInt(g / a),
                        (byte)Mathf.RoundToInt(b / a), (byte)Mathf.RoundToInt(255f * a / (n * n)));
                }
            }
        }

        // ------------------------------------------------------------------ bones, mesh and weights on the sprites

        private static void ImportRig(List<Part> parts)
        {
            AssetDatabase.ImportAsset(SheetPath, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(SheetPath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = Px / Unit;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.isReadable = false;
            importer.maxTextureSize = SheetSize;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            TextureImporterPlatformSettings android = importer.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = SheetSize;
            android.format = TextureImporterFormat.ASTC_4x4;
            importer.SetPlatformTextureSettings(android);

            var factories = new SpriteDataProviderFactories();
            factories.Init();
            ISpriteEditorDataProvider provider = factories.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            Dictionary<string, SpriteRect> old = provider.GetSpriteRects().GroupBy(r => r.name).ToDictionary(g => g.Key, g => g.First()); // ids survive a rebuild
            var rects = new List<SpriteRect>();
            foreach (Part p in parts)
            {
                SpriteRect rect = old.TryGetValue(p.Name, out SpriteRect found) ? found : new SpriteRect { name = p.Name, spriteID = GUID.Generate() };
                Vector2 pivot = p.Main != null ? p.MainArt.P : p.Art.center;
                rect.rect = new Rect(p.Sheet.x, p.Sheet.y, p.Sheet.width, p.Sheet.height);
                rect.alignment = SpriteAlignment.Custom;
                rect.pivot = new Vector2((pivot.x - p.Art.x) / p.Art.width, (pivot.y - p.Art.y) / p.Art.height);
                rects.Add(rect);
            }

            provider.SetSpriteRects(rects.ToArray());
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>()?.SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
            var boneData = provider.GetDataProvider<ISpriteBoneDataProvider>();
            var meshData = provider.GetDataProvider<ISpriteMeshDataProvider>();
            var pixels = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            pixels.LoadImage(File.ReadAllBytes(SheetPath));
            Color32[] sheet = pixels.GetPixels32();
            UnityEngine.Object.DestroyImmediate(pixels);
            for (int i = 0; i < parts.Count; i++)
            {
                if (parts[i].Main == null) continue;
                boneData.SetBones(rects[i].spriteID, SpriteBones(parts[i]));
                BuildMesh(parts[i], sheet, out Vertex2DMetaData[] vertices, out int[] indices, out Vector2Int[] edges);
                meshData.SetVertices(rects[i].spriteID, vertices);
                meshData.SetIndices(rects[i].spriteID, indices);
                meshData.SetEdges(rects[i].spriteID, edges);
            }

            provider.Apply();
            importer.SaveAndReimport();
        }

        /// <summary>A skin bone's transform in the artwork: the skeleton's rest pose carried back into the part's own drawing.</summary>
        private static Pose ArtPose(Part p, string bone) => p.MainArt.Mul(B(p.Main).Rest.Inverse()).Mul(B(bone).Rest);

        private static List<SpriteBone> SpriteBones(Part p)
        {
            var list = new List<SpriteBone>();
            for (int i = 0; i < p.Skin.Length; i++)
            {
                Pose art = ArtPose(p, p.Skin[i]);
                int parent = -1;
                for (string q = B(p.Skin[i]).Parent; q != null && parent < 0; q = B(q).Parent) parent = Array.IndexOf(p.Skin, q);
                Pose local = parent >= 0 ? ArtPose(p, p.Skin[parent]).Inverse().Mul(art) : new Pose(art.P - p.Art.min, art.A);
                list.Add(new SpriteBone
                {
                    name = p.Skin[i], parentId = parent, length = B(p.Skin[i]).Length * Px, position = local.P * Px,
                    rotation = Quaternion.Euler(0f, 0f, local.A), color = Color.HSVToRGB(i * 0.17f % 1f, 0.7f, 1f), guid = GUID.Generate().ToString(),
                });
            }

            return list;
        }

        private static void BuildMesh(Part p, Color32[] sheet, out Vertex2DMetaData[] vertices, out int[] indices, out Vector2Int[] edges)
        {
            int cols = p.Cells, rows = Mathf.Max(4, Mathf.RoundToInt(p.Cells * p.Art.height / p.Art.width));
            var index = new Dictionary<Vector2Int, int>();
            var verts = new List<Vertex2DMetaData>();
            var tris = new List<int>();
            var edgeUse = new Dictionary<Vector2Int, int>();
            int Vertex(int c, int r)
            {
                var key = new Vector2Int(c, r);
                if (index.TryGetValue(key, out int at)) return at;
                var uv = new Vector2((float)c / cols, (float)r / rows);
                float[] w = p.Weights(new Vector2(p.Art.x + uv.x * p.Art.width, p.Art.y + uv.y * p.Art.height));
                verts.Add(new Vertex2DMetaData { position = new Vector2(uv.x * p.Sheet.width, uv.y * p.Sheet.height), boneWeight = ToBoneWeight(w) });
                return index[key] = verts.Count - 1;
            }

            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    if (!CellHasArt(p, sheet, cols, rows, c, r)) continue;
                    int a = Vertex(c, r), b = Vertex(c, r + 1), d = Vertex(c + 1, r + 1), e = Vertex(c + 1, r);
                    tris.AddRange(new[] { a, b, d, a, d, e });
                    foreach ((int i, int j) in new[] { (a, b), (b, d), (d, e), (e, a) })
                    {
                        var key = new Vector2Int(Mathf.Min(i, j), Mathf.Max(i, j));
                        edgeUse[key] = edgeUse.TryGetValue(key, out int n) ? n + 1 : 1;
                    }
                }
            }

            vertices = verts.ToArray();
            indices = tris.ToArray();
            edges = edgeUse.Where(k => k.Value == 1).Select(k => k.Key).ToArray(); // the outline
        }

        private static bool CellHasArt(Part p, Color32[] sheet, int cols, int rows, int c, int r)
        {
            int x0 = p.Sheet.x + c * p.Sheet.width / cols, x1 = p.Sheet.x + Mathf.CeilToInt((c + 1f) * p.Sheet.width / cols);
            int y0 = p.Sheet.y + r * p.Sheet.height / rows, y1 = p.Sheet.y + Mathf.CeilToInt((r + 1f) * p.Sheet.height / rows);
            for (int y = y0; y < y1; y++)
            {
                for (int x = x0; x < x1; x++)
                {
                    if (sheet[y * SheetSize + x].a > 8) return true;
                }
            }

            return false;
        }

        private static BoneWeight ToBoneWeight(float[] w)
        {
            int[] order = Enumerable.Range(0, w.Length).OrderByDescending(i => w[i]).Take(4).ToArray();
            float sum = order.Sum(i => w[i]);
            float W(int k) => k < order.Length ? w[order[k]] / sum : 0f;
            int I(int k) => k < order.Length && w[order[k]] > 0f ? order[k] : 0;
            return new BoneWeight
            {
                boneIndex0 = I(0), boneIndex1 = I(1), boneIndex2 = I(2), boneIndex3 = I(3), weight0 = W(0), weight1 = W(1), weight2 = W(2), weight3 = W(3),
            };
        }

        // ------------------------------------------------------------------ prefab

        public static void Build()
        {
            List<Part> parts = Parts();
            BuildSheet(parts);
            ImportRig(parts);
            Dictionary<string, Sprite> sprites = AssetDatabase.LoadAllAssetsAtPath(SheetPath).OfType<Sprite>().ToDictionary(s => s.name);
            RuntimeAnimatorController controller = VictoryAlienClips.Build();

            var root = new GameObject("PF_VictoryAlien_UpperBody");
            try
            {
                var bones = new Dictionary<string, Transform>();
                foreach (Bone b in Bones)
                {
                    Transform t = new GameObject(b.Name).transform;
                    t.SetParent(b.Parent == null ? root.transform : bones[b.Parent], false);
                    Pose local = Local(b);
                    t.localPosition = local.P * Unit;
                    t.localEulerAngles = new Vector3(0f, 0f, local.A);
                    bones[b.Name] = t;
                }

                Transform skins = new GameObject("Sprites").transform;
                skins.SetParent(root.transform, false);
                var material = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
                var renderers = new Dictionary<string, SpriteRenderer>();
                foreach (Part p in parts)
                {
                    if (p.Name == "Eyes_Closed" || p.Name == "Mouth_Smile") continue; // swapped in on the same renderer
                    string objectName = p.Name == "Head" ? "HeadArt" : p.Name == "Eyes_Open" ? "Eyes" : p.Name == "Mouth_Open" ? "Mouth" : p.Name;
                    var go = new GameObject(objectName);
                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = sprites[p.Name];
                    sr.sharedMaterial = material;
                    sr.sortingOrder = p.Order;
                    renderers[objectName] = sr;
                    if (p.Main == null)
                    {
                        go.transform.SetParent(bones["Head"], false);
                        go.transform.position = p.Art.center * Unit; // the head art is already in its rest place
                        go.transform.rotation = Quaternion.identity;
                        continue;
                    }

                    Pose place = B(p.Main).Rest.Mul(p.MainArt.Inverse());
                    go.transform.SetParent(skins, false);
                    go.transform.localPosition = place.Apply(p.MainArt.P) * Unit;
                    go.transform.localEulerAngles = new Vector3(0f, 0f, place.A);
                    var skin = go.AddComponent<SpriteSkin>();
                    skin.SetRootBone(bones[p.Skin[0]]);
                    skin.SetBoneTransforms(p.Skin.Select(n => bones[n]).ToArray());
                    var so = new SerializedObject(skin);
                    so.FindProperty("m_Bounds").boundsValue = new Bounds(Vector3.zero, Vector3.one * 8f); // never culled mid-swing
                    so.FindProperty("m_AlwaysUpdate").boolValue = true;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }

                var animator = root.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                animator.updateMode = AnimatorUpdateMode.UnscaledTime;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.applyRootMotion = false;
                root.AddComponent<VictoryAlienRig>().EditorSetup(animator, bones["Hand_L"], bones["Hand_R"], bones["Head"], renderers["Eyes"], renderers["Mouth"],
                    sprites["Eyes_Open"], sprites["Eyes_Closed"], sprites["Mouth_Open"], sprites["Mouth_Smile"]);
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        internal static string PathOf(string bone)
        {
            string path = bone;
            for (string p = B(bone).Parent; p != null; p = B(p).Parent) path = p + "/" + path;
            return path;
        }

        internal static float ToUnits(float layoutPixels) => layoutPixels * Unit;
    }
}
