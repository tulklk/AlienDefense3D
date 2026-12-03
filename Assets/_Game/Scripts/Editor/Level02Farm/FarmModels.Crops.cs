using System.Collections.Generic;
using UnityEngine;
using static AlienDefense.EditorTools.Level02Farm.FarmKit;

namespace AlienDefense.EditorTools.Level02Farm
{
    public enum CropKind { Wheat, Stubble, Soil, Furrow, Corn, Cabbage, Carrot, Tomato, Pumpkin, Sunflower }

    public enum CropStage { Sprout, Mature, Harvested }

    /// <summary>Crop kit: every field is a set of strips (W across x, L along z, centred, ground at y = 0). Strips are
    /// RawMesh triangle soups in ONE vertex-coloured mesh each, drawn with the wind material (blade tips carry a sway
    /// weight in vertex alpha). Same kind/stage/size/seed = same mesh asset, so repeated strips share one mesh.</summary>
    public static partial class FarmModels
    {
        private static readonly Dictionary<string, Mesh> CropCache = new Dictionary<string, Mesh>();

        public static Mesh CropStrip(CropKind kind, CropStage stage, float width, float length, int seed)
        {
            string key = "Farm_Crop_" + kind + "_" + stage + "_" + Mathf.RoundToInt(width * 10) + "x" + Mathf.RoundToInt(length * 10) + "_" + seed;
            if (CropCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var rm = new RawMesh
            {
                NormalUpBias = kind == CropKind.Wheat || kind == CropKind.Stubble ? 0.7f : kind == CropKind.Soil || kind == CropKind.Furrow ? 0.3f : 0.45f
            };
            var rnd = new System.Random(seed * 7919 + (int)kind * 131 + (int)stage);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            switch (kind)
            {
                case CropKind.Wheat:
                    if (stage == CropStage.Harvested) Stubble(rm, width, length, R);
                    else if (stage == CropStage.Sprout) Sprouts(rm, width, length, 0.6f, CornGreen, R);
                    else WheatField(rm, width, length, R);
                    break;
                case CropKind.Stubble:
                    Stubble(rm, width, length, R);
                    break;
                case CropKind.Soil:
                    Soil(rm, width, length, R);
                    break;
                case CropKind.Furrow:
                    Furrows(rm, width, length);
                    break;
                case CropKind.Corn:
                    CornField(rm, width, length, stage, R);
                    break;
                default:
                    VegBed(rm, kind, stage, width, length, R);
                    break;
            }

            Mesh mesh = FarmKit.Save(rm.ToMesh(key), key);
            CropCache[key] = mesh;
            return mesh;
        }

        // ------------------------------------------------------------------ fields

        private static Color Vary(Color a, Color b, float t) => Color.Lerp(a, b, Mathf.Clamp01(t));

        private static void Soil(RawMesh rm, float w, float l, System.Func<float, float, float> R)
        {
            rm.HeightField(w, l, 0.9f, 0.9f, (x, z) => 0.03f + 0.025f * Mathf.PerlinNoise(x * 0.9f + 11f, z * 0.9f + 3f),
                (x, y, z) => Vary(DrySoil, WetSoil, 0.15f + 0.35f * Mathf.PerlinNoise(x * 0.7f + 5f, z * 0.7f)), false);
        }

        /// <summary>Fresh plough furrows: ridges along the strip, dark wet troughs, light dry crests.</summary>
        private static void Furrows(RawMesh rm, float w, float l)
        {
            const float period = 0.7f;
            rm.HeightField(w, l, period / 4f, 1.0f, (x, z) => 0.04f + 0.15f * (0.5f + 0.5f * Mathf.Cos(x / period * Mathf.PI * 2f)),
                (x, y, z) => Vary(Hex(0x5E402D), Vary(WetSoil, DrySoil, 0.4f), (y - 0.04f) / 0.15f), true);
        }

        /// <summary>Standing wheat: a gently rowed golden canopy at ~1 m (tops sway) plus scattered ear tufts.</summary>
        private static void WheatField(RawMesh rm, float w, float l, System.Func<float, float, float> R)
        {
            const float top = 0.95f, period = 0.55f;
            Color light = Hex(0xF4DC8A), pale = Hex(0xEFD27C);
            // the noise fades out towards the strip ends so neighbouring strips meet at the same height (no seams)
            float Fade(float x, float z) => Mathf.Clamp01((l * 0.5f - Mathf.Abs(z)) / 0.6f) * Mathf.Clamp01((w * 0.5f - Mathf.Abs(x)) / 0.4f);
            rm.HeightField(w, l, period / 2f, 0.6f,
                (x, z) => top + 0.05f * Mathf.Cos(x / period * Mathf.PI * 2f) + 0.08f * Fade(x, z) * (Mathf.PerlinNoise(x * 1.3f + 2f, z * 1.3f) - 0.5f),
                (x, y, z) => Sway(y < 0.6f ? Vary(Wheat, WheatDark, 0.4f) : Vary(Vary(light, Wheat, Mathf.PerlinNoise(x * 0.8f + 9f, z * 0.6f)), pale, (top + 0.05f - y) * 4f), y > 0.5f ? 0.55f : 0f), true);
            // dense ears poking out of the canopy: the field reads as wheat, not as a slab
            int tufts = Mathf.RoundToInt(w * l * 3.6f);
            for (int i = 0; i < tufts; i++)
            {
                float x = R(-w * 0.5f + 0.08f, w * 0.5f - 0.08f), z = R(-l * 0.5f + 0.08f, l * 0.5f - 0.08f);
                float h = top + R(0.1f, 0.34f), yaw = R(0f, Mathf.PI);
                var d = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw)) * 0.06f;
                var b = new Vector3(x, top - 0.06f, z);
                Color c = Vary(light, Straw, R(0f, 0.7f));
                rm.Blade(b - d, b + d, b + new Vector3(R(-0.07f, 0.07f), h - top + 0.06f, R(-0.07f, 0.07f)), Sway(Vary(Wheat, c, 0.5f), 0.55f), Sway(c, 1f));
            }
        }

        /// <summary>Harvested wheat: pale stubble rows on dry soil and one straw windrow down the middle.</summary>
        private static void Stubble(RawMesh rm, float w, float l, System.Func<float, float, float> R)
        {
            const float period = 0.5f;
            Color stub = Vary(DrySoil, StrawDark, 0.55f);
            rm.HeightField(w, l, period / 2f, 1.0f, (x, z) => 0.04f + 0.06f * Mathf.Max(0f, Mathf.Cos(x / period * Mathf.PI * 2f)),
                (x, y, z) => Vary(Vary(DrySoil, WetSoil, 0.2f), stub, (y - 0.04f) / 0.06f + 0.2f * Mathf.PerlinNoise(x + 3f, z * 0.5f)), true);
            // windrow: lumpy straw ridge along z
            int n = Mathf.Max(2, Mathf.RoundToInt(l / 0.8f));
            for (int i = 0; i < n; i++)
            {
                float z = -l * 0.5f + (i + 0.5f) * l / n;
                rm.Dome(new Vector3(R(-0.08f, 0.08f), 0.02f, z), R(0.32f, 0.42f), R(0.18f, 0.28f), 5, Vary(Straw, StrawDark, R(0.2f, 0.6f)), Vary(Straw, Wheat, R(0f, 0.5f)), R(0f, 70f));
            }
        }

        private static void Sprouts(RawMesh rm, float w, float l, float rowGap, Color green, System.Func<float, float, float> R)
        {
            Soil(rm, w, l, R);
            for (float x = -w * 0.5f + rowGap * 0.5f; x < w * 0.5f; x += rowGap)
            {
                for (float z = -l * 0.5f + 0.25f; z < l * 0.5f; z += 0.45f)
                {
                    var b = new Vector3(x + R(-0.05f, 0.05f), 0.04f, z + R(-0.08f, 0.08f));
                    float yaw = R(0f, Mathf.PI);
                    var d = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw)) * 0.06f;
                    rm.Blade(b - d, b + d, b + new Vector3(R(-0.05f, 0.05f), R(0.18f, 0.3f), R(-0.05f, 0.05f)), Sway(CornDark, 0f), Sway(green, 0.4f));
                }
            }
        }

        /// <summary>Corn rows along z (0.9 m apart): crossed stalk blades, four leaves, tassel and a cob per plant.</summary>
        private static void CornField(RawMesh rm, float w, float l, CropStage stage, System.Func<float, float, float> R)
        {
            rm.HeightField(w, l, 0.9f, 1.2f, (x, z) => 0.03f + 0.02f * Mathf.PerlinNoise(x + 1f, z * 0.8f),
                (x, y, z) => Vary(WetSoil, DrySoil, 0.25f + 0.3f * Mathf.PerlinNoise(x * 0.6f, z * 0.6f)), true);
            float scale = stage == CropStage.Sprout ? 0.3f : 1f;
            const float rowGap = 0.9f, plantGap = 0.62f;
            for (float x = -w * 0.5f + rowGap * 0.5f; x < w * 0.5f; x += rowGap)
            {
                for (float z = -l * 0.5f + plantGap * 0.5f; z < l * 0.5f; z += plantGap)
                {
                    var b = new Vector3(x + R(-0.07f, 0.07f), 0.03f, z + R(-0.1f, 0.1f));
                    if (stage == CropStage.Harvested)
                    {
                        rm.Blade(b + new Vector3(-0.03f, 0f, 0f), b + new Vector3(0.03f, 0f, 0f), b + new Vector3(R(-0.1f, 0.1f), R(0.35f, 0.55f), 0f), Sway(StrawDark, 0f), Sway(Straw, 0.2f));
                        continue;
                    }

                    CornPlant(rm, b, R(1.8f, 2.3f) * scale, R, stage == CropStage.Mature);
                }
            }
        }

        private static void CornPlant(RawMesh rm, Vector3 b, float h, System.Func<float, float, float> R, bool mature)
        {
            Color stalk = Vary(CornDark, CornGreen, R(0f, 0.4f));
            Vector3 top = b + new Vector3(R(-0.08f, 0.08f), h, R(-0.08f, 0.08f));
            rm.Blade(b + new Vector3(-0.05f, 0f, 0f), b + new Vector3(0.05f, 0f, 0f), top, Sway(stalk, 0f), Sway(stalk, 0.7f));
            rm.Blade(b + new Vector3(0f, 0f, -0.05f), b + new Vector3(0f, 0f, 0.05f), top, Sway(stalk, 0f), Sway(stalk, 0.7f));
            for (int k = 0; k < 6; k++)
            {
                float y = h * (0.22f + 0.12f * k);
                float yaw = R(0f, Mathf.PI * 2f);
                var dir = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
                var side = new Vector3(-dir.z, 0f, dir.x) * 0.11f;
                Vector3 root = b + Vector3.up * y;
                float reach = R(0.6f, 0.85f) * Mathf.Min(1f, h);
                // two-triangle leaf: wide middle, arching tip
                Vector3 mid = root + dir * (reach * 0.5f) + Vector3.up * R(0.05f, 0.15f);
                Vector3 tip = root + dir * reach + Vector3.up * R(-0.25f, 0.02f);
                Color leaf = Vary(CornGreen, Leaf, R(0f, 0.5f));
                float wRoot = 0.7f * y / h;
                rm.Blade(root - side * 0.4f, root + side * 0.4f, mid + side, Sway(leaf, wRoot), Sway(leaf, Mathf.Lerp(wRoot, 1f, 0.5f)));
                rm.Blade(root - side * 0.4f, mid + side, tip, Sway(leaf, wRoot), Sway(Vary(leaf, Straw, 0.15f), 1f));
            }

            if (!mature) return;
            // tassel + cob
            // slim, muted tassel (a bright wide one read as a yellow spike) + a green-husked cob
            Color tassel = Vary(Straw, CornGreen, 0.35f);
            rm.Blade(top + new Vector3(-0.025f, -0.04f, 0f), top + new Vector3(0.025f, -0.04f, 0f), top + new Vector3(R(-0.04f, 0.04f), 0.2f, 0f), Sway(tassel, 0.7f), Sway(Vary(tassel, Straw, 0.4f), 1f));
            Vector3 cob = b + Vector3.up * (h * 0.55f) + new Vector3(0.07f, 0f, 0f);
            rm.Blade(cob + new Vector3(0f, 0f, -0.045f), cob + new Vector3(0f, 0f, 0.045f), cob + new Vector3(0.09f, 0.22f, 0f), Sway(CornGreen, 0.5f), Sway(Vary(CornGreen, Sunflower, 0.45f), 0.6f));
        }

        // ------------------------------------------------------------------ vegetable beds

        /// <summary>Raised soil bed (two plant rows along z) with cabbages, carrots, tomatoes on stakes, pumpkins or
        /// sunflowers. Sprout = tiny seedlings, Harvested = empty bed with leftover leaves.</summary>
        private static void VegBed(RawMesh rm, CropKind kind, CropStage stage, float w, float l, System.Func<float, float, float> R)
        {
            rm.HeightField(w, l, w * 0.25f, 1.0f, (x, z) =>
                {
                    float edge = Mathf.Clamp01((w * 0.5f - Mathf.Abs(x)) / 0.18f) * Mathf.Clamp01((l * 0.5f - Mathf.Abs(z)) / 0.18f);
                    return 0.03f + 0.17f * edge;
                },
                (x, y, z) => Vary(WetSoil, DrySoil, 0.2f + 0.25f * Mathf.PerlinNoise(x * 2f, z * 0.8f) + (0.2f - y) * 1.2f), true);
            float gap = kind == CropKind.Pumpkin ? 1.0f : kind == CropKind.Sunflower ? 0.7f : 0.5f;
            int rows = kind == CropKind.Pumpkin ? 1 : 2;
            for (int r = 0; r < rows; r++)
            {
                float x = rows == 1 ? 0f : (r == 0 ? -1f : 1f) * w * 0.22f;
                for (float z = -l * 0.5f + gap * 0.6f; z < l * 0.5f - gap * 0.3f; z += gap)
                {
                    var p = new Vector3(x + R(-0.05f, 0.05f), 0.19f, z + R(-0.06f, 0.06f));
                    if (stage == CropStage.Sprout)
                    {
                        Tuft(rm, p, 0.18f, 3, Cabbage, R);
                        continue;
                    }

                    if (stage == CropStage.Harvested)
                    {
                        if (R(0f, 1f) < 0.35f) Tuft(rm, p, 0.12f, 2, Vary(Leaf, StrawDark, 0.5f), R);
                        continue;
                    }

                    switch (kind)
                    {
                        case CropKind.Cabbage:
                            rm.Dome(p, R(0.24f, 0.3f), R(0.22f, 0.28f), 6, Vary(Leaf, Cabbage, 0.3f), Vary(Cabbage, White, 0.15f), R(0f, 60f));
                            break;
                        case CropKind.Carrot:
                            Tuft(rm, p, R(0.3f, 0.4f), 4, Leaf, R);
                            rm.Dome(p - Vector3.up * 0.01f, 0.06f, 0.05f, 4, Carrot, Carrot);
                            break;
                        case CropKind.Tomato:
                            TomatoPlant(rm, p, R);
                            break;
                        case CropKind.Pumpkin:
                            rm.Dome(p, R(0.36f, 0.44f), R(0.3f, 0.36f), 8, Vary(Pumpkin, BarnRed, 0.15f), Pumpkin, R(0f, 45f));
                            rm.Dome(p + Vector3.up * 0.3f, 0.04f, 0.1f, 4, CornDark, CornDark);
                            Tuft(rm, p + new Vector3(0.3f, 0f, 0.2f), 0.25f, 2, Leaf, R);
                            break;
                        case CropKind.Sunflower:
                            SunflowerPlant(rm, p, R(1.4f, 1.8f), R);
                            break;
                    }
                }
            }
        }

        private static void Tuft(RawMesh rm, Vector3 p, float h, int blades, Color c, System.Func<float, float, float> R)
        {
            for (int k = 0; k < blades; k++)
            {
                float yaw = R(0f, Mathf.PI * 2f);
                var dir = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
                var side = new Vector3(-dir.z, 0f, dir.x) * 0.05f;
                rm.Blade(p - side, p + side, p + dir * h * 0.45f + Vector3.up * h, Sway(Vary(c, CornDark, 0.3f), 0f), Sway(c, 0.6f));
            }
        }

        private static void TomatoPlant(RawMesh rm, Vector3 p, System.Func<float, float, float> R)
        {
            rm.Blade(p + new Vector3(-0.025f, 0f, 0f), p + new Vector3(0.025f, 0f, 0f), p + Vector3.up * 1.05f, Sway(Wood, 0f), Sway(Wood, 0.05f)); // stake
            rm.Dome(p + Vector3.up * 0.15f, 0.28f, 0.75f, 5, Vary(Leaf, CornDark, 0.3f), Leaf, R(0f, 70f));
            for (int k = 0; k < 3; k++)
            {
                float a = R(0f, Mathf.PI * 2f);
                rm.Dome(p + new Vector3(Mathf.Cos(a) * 0.24f, R(0.35f, 0.65f), Mathf.Sin(a) * 0.24f), 0.07f, 0.11f, 4, Tomato, Vary(Tomato, Pumpkin, 0.3f));
            }
        }

        private static void SunflowerPlant(RawMesh rm, Vector3 p, float h, System.Func<float, float, float> R)
        {
            Color stalk = Vary(CornGreen, CornDark, R(0f, 0.5f));
            Vector3 top = p + new Vector3(R(-0.05f, 0.05f), h, R(-0.05f, 0.05f));
            rm.Blade(p + new Vector3(-0.04f, 0f, 0f), p + new Vector3(0.04f, 0f, 0f), top, Sway(stalk, 0f), Sway(stalk, 0.5f));
            rm.Blade(p + new Vector3(0f, 0f, -0.04f), p + new Vector3(0f, 0f, 0.04f), top, Sway(stalk, 0f), Sway(stalk, 0.5f));
            for (int k = 0; k < 2; k++)
            {
                float s = k == 0 ? 1f : -1f;
                Vector3 root = p + Vector3.up * (h * (0.4f + 0.2f * k));
                rm.Blade(root + new Vector3(0f, 0f, -0.05f), root + new Vector3(0f, 0.05f, 0.05f), root + new Vector3(0f, 0.08f, 0f) + new Vector3(s * 0.4f, 0f, R(-0.1f, 0.1f)), Sway(Leaf, 0.2f), Sway(Leaf, 0.6f));
            }

            // head faces +x (the builder turns whole beds so the heads look at the camera/sun)
            Vector3 c = top + new Vector3(0.05f, 0f, 0f);
            const int petals = 8;
            for (int k = 0; k < petals; k++)
            {
                float a0 = k * Mathf.PI * 2f / petals, a1 = (k + 1) * Mathf.PI * 2f / petals, am = (a0 + a1) * 0.5f;
                Vector3 v0 = c + new Vector3(0f, Mathf.Cos(a0), Mathf.Sin(a0)) * 0.13f;
                Vector3 v1 = c + new Vector3(0f, Mathf.Cos(a1), Mathf.Sin(a1)) * 0.13f;
                Vector3 tip = c + new Vector3(-0.02f, Mathf.Cos(am), Mathf.Sin(am)) * 0.3f;
                rm.Tri2(v0, tip, v1, Sway(Sunflower, 0.5f), Sway(Vary(Sunflower, Pumpkin, 0.2f), 0.6f), Sway(Sunflower, 0.5f));
                rm.Tri2(c + new Vector3(0.03f, 0f, 0f), v0, v1, Sway(Hex(0x4A2F1E), 0.5f), Sway(Hex(0x6A4426), 0.5f), Sway(Hex(0x6A4426), 0.5f));
            }
        }
    }
}
