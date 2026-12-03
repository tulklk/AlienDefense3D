using System.Collections.Generic;
using AlienDefense.EditorTools.TowerModels;
using UnityEngine;
using static AlienDefense.EditorTools.Level02Farm.FarmKit;

namespace AlienDefense.EditorTools.Level02Farm
{
    /// <summary>Procedural farm structures and props (one baked vertex-coloured mesh each, pivot on the ground).</summary>
    public static partial class FarmModels
    {
        private static readonly Color RopeC = Hex(0xB28B57);

        // ------------------------------------------------------------------ landmarks

        /// <summary>Big wooden ranch gate spanning a road: two log towers, a cross beam with a hanging sign board,
        /// lanterns and a skull nailed on top (the farm fell). Width = distance between the towers.</summary>
        public static Mesh Gate(float width, bool infected = true)
        {
            var pm = new ProcMesh();
            float h = 5.2f;
            foreach (float s in new[] { -1f, 1f })
            {
                float x = s * width * 0.5f;
                for (int k = 0; k < 2; k++)
                {
                    using (pm.At(new Vector3(x + s * 0.25f * (k == 0 ? -1 : 1), 0f, 0f))) pm.Cylinder(C(Wood), 0.22f, 0.19f, h, 8);
                }

                using (pm.At(new Vector3(x, 0.8f, 0f))) pm.Box(C(WoodDark), new Vector3(0.9f, 0.12f, 0.5f));
                using (pm.At(new Vector3(x, 2.4f, 0f))) pm.Box(C(WoodDark), new Vector3(0.9f, 0.12f, 0.5f));
                using (pm.At(new Vector3(x, h + 0.05f, 0f))) pm.Cylinder(C(BarnRed), 0.5f, 0.05f, 0.6f, 4); // little roof caps
                using (pm.At(new Vector3(x - s * 0.55f, 3.6f, 0.25f))) pm.Sphere(C(Lamp), 0.13f, 8, 6); // lantern
                using (pm.At(new Vector3(x - s * 0.55f, 3.82f, 0.25f))) pm.Cylinder(C(MetalDark), 0.08f, 0.02f, 0.12f, 6);
            }

            using (pm.At(new Vector3(0f, h - 0.35f, 0f))) pm.Box(C(WoodDark), new Vector3(width + 1.4f, 0.32f, 0.36f));
            using (pm.At(new Vector3(0f, h - 0.9f, 0f))) pm.Box(C(Wood), new Vector3(width + 0.6f, 0.18f, 0.24f));
            foreach (float s in new[] { -1f, 1f })
            {
                using (pm.At(new Vector3(s * (width * 0.5f - 0.6f), h - 1.35f, 0f), new Vector3(0f, 0f, s * 45f))) pm.Box(C(Wood), new Vector3(0.16f, 1.3f, 0.16f));
            }

            // hanging sign board
            float sw = Mathf.Min(width * 0.62f, 5.5f);
            using (pm.At(new Vector3(0f, h - 1.75f, 0.12f))) pm.Box(C(WoodLight), new Vector3(sw, 0.85f, 0.1f));
            using (pm.At(new Vector3(0f, h - 1.75f, 0.13f))) pm.Box(C(WoodDark), new Vector3(sw + 0.12f, 0.95f, 0.06f));
            foreach (float s in new[] { -1f, 1f })
            {
                using (pm.At(new Vector3(s * sw * 0.35f, h - 1.15f, 0.12f))) pm.Box(C(MetalDark), new Vector3(0.04f, 0.4f, 0.04f));
            }

            // painted letters (stylised bars); the infected version adds a necro "X" and a cow skull: the farm is lost
            for (int k = 0; k < 7; k++)
            {
                using (pm.At(new Vector3(-sw * 0.38f + k * sw * 0.127f, h - 1.72f, 0.19f))) pm.Box(C(BarnRedDark), new Vector3(sw * 0.07f, 0.42f, 0.02f));
            }

            if (infected)
            {
            using (pm.At(new Vector3(0f, h - 1.75f, 0.22f), new Vector3(0f, 0f, 28f))) pm.Box(C(Necro), new Vector3(sw * 0.9f, 0.08f, 0.02f));
            using (pm.At(new Vector3(0f, h - 1.75f, 0.23f), new Vector3(0f, 0f, -28f))) pm.Box(C(Necro), new Vector3(sw * 0.9f, 0.08f, 0.02f));
            // cow skull on the beam
            using (pm.At(new Vector3(0f, h - 0.05f, 0.1f), Vector3.zero, new Vector3(1f, 0.8f, 0.8f))) pm.Sphere(C(White), 0.28f, 8, 6);
            foreach (float s in new[] { -1f, 1f })
            {
                using (pm.At(new Vector3(s * 0.25f, h + 0.05f, 0.1f), new Vector3(0f, 0f, -s * 70f))) pm.Cylinder(C(White), 0.07f, 0.01f, 0.45f, 5);
            }
            }

            return BakeSave(pm, "Farm_Gate_" + Mathf.RoundToInt(width) + (infected ? "" : "_Clean"));
        }

        /// <summary>Wooden water tower: four splayed legs with cross bracing, a staved barrel tank, conical roof,
        /// ladder and a leaking pipe.</summary>
        public static Mesh WaterTower()
        {
            var pm = new ProcMesh();
            const float legH = 5.5f, half = 1.35f;
            foreach (Vector2 c in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1) })
            {
                Vector3 bottom = new Vector3(c.x * (half + 0.35f), 0f, c.y * (half + 0.35f));
                Vector3 top = new Vector3(c.x * half, legH, c.y * half);
                pm.Tube(C(Wood), new[] { bottom, top }, 0.14f, 6);
            }

            foreach (float y in new[] { 1.6f, 3.6f })
            {
                foreach (int side in new[] { 0, 1, 2, 3 })
                {
                    float a = side * 90f;
                    Vector3 p0 = Quaternion.Euler(0f, a, 0f) * new Vector3(-half - 0.2f, y, half + 0.2f);
                    Vector3 p1 = Quaternion.Euler(0f, a, 0f) * new Vector3(half + 0.2f, y + 1.6f, half + 0.2f);
                    pm.Tube(C(WoodDark), new[] { p0, p1 }, 0.06f, 4);
                }
            }

            using (pm.At(new Vector3(0f, legH, 0f))) pm.Box(C(WoodDark), new Vector3(3.4f, 0.2f, 3.4f)); // platform
            using (pm.At(new Vector3(0f, legH + 0.1f, 0f))) pm.Cylinder(C(Wood), 1.45f, 1.5f, 2.6f, 16);
            foreach (float y in new[] { 0.5f, 1.4f, 2.3f })
            {
                using (pm.At(new Vector3(0f, legH + 0.1f + y, 0f))) pm.Torus(C(MetalDark), 1.5f, 0.05f, 16, 4);
            }

            using (pm.At(new Vector3(0f, legH + 2.7f, 0f))) pm.Cylinder(C(BarnRed), 1.75f, 0.1f, 1.3f, 16);
            using (pm.At(new Vector3(0f, legH + 3.95f, 0f))) pm.Sphere(C(MetalDark), 0.14f, 6, 4);
            for (int k = 0; k < 14; k++)
            {
                using (pm.At(new Vector3(half + 0.42f, 0.3f + k * 0.42f, 0f))) pm.Box(C(WoodDark), new Vector3(0.06f, 0.05f, 0.5f));
            }

            foreach (float s in new[] { -1f, 1f })
            {
                using (pm.At(new Vector3(half + 0.42f, 0f, s * 0.25f))) pm.Box(C(Wood), new Vector3(0.07f, legH * 2f, 0.07f));
            }

            pm.Tube(C(Metal), new[] { new Vector3(-0.6f, legH + 0.3f, 1.3f), new Vector3(-0.6f, legH - 0.4f, 1.7f), new Vector3(-0.6f, 0.6f, 1.9f) }, 0.09f, 6);
            return BakeSave(pm, "Farm_WaterTower");
        }

        public static Mesh Silo(float radius, float height, Color body)
        {
            var pm = new ProcMesh();
            pm.Cylinder(C(body), radius, radius, height, 16);
            for (int k = 1; k < 5; k++)
            {
                using (pm.At(new Vector3(0f, k * height / 5f, 0f))) pm.Torus(C(MetalDark), radius + 0.02f, 0.05f, 16, 4);
            }

            using (pm.At(new Vector3(0f, height, 0f))) pm.Lathe(C(Metal), new[] { new Vector2(radius + 0.05f, 0f), new Vector2(radius * 0.8f, radius * 0.45f), new Vector2(radius * 0.35f, radius * 0.75f), new Vector2(0f, radius * 0.85f) }, 16);
            for (int k = 0; k < (int)(height / 0.5f); k++)
            {
                using (pm.At(new Vector3(radius + 0.1f, 0.3f + k * 0.5f, 0f))) pm.Box(C(MetalDark), new Vector3(0.05f, 0.04f, 0.45f));
            }

            return BakeSave(pm, "Farm_Silo_" + Mathf.RoundToInt(radius * 10) + "_" + Mathf.RoundToInt(height));
        }

        /// <summary>Greenhouse: white frame, pale glass panes, plant benches inside (seen through the roof).</summary>
        public static Mesh Greenhouse(float width, float length)
        {
            var pm = new ProcMesh();
            float wall = 2.0f, ridge = 3.4f;
            using (pm.At(new Vector3(0f, 0.15f, 0f))) pm.Box(C(Metal), new Vector3(width, 0.3f, length));
            int bays = Mathf.Max(2, Mathf.RoundToInt(length / 2f));
            for (int i = 0; i <= bays; i++)
            {
                float z = -length * 0.5f + i * length / bays;
                foreach (float s in new[] { -1f, 1f })
                {
                    pm.Tube(C(White), new[] { new Vector3(s * width * 0.5f, 0.3f, z), new Vector3(s * width * 0.5f, wall, z), new Vector3(0f, ridge, z) }, 0.05f, 4);
                }
            }

            pm.Tube(C(White), new[] { new Vector3(0f, ridge, -length * 0.5f), new Vector3(0f, ridge, length * 0.5f) }, 0.06f, 4);
            // glass: walls + roof slopes, a few panes "broken" (left open)
            foreach (float s in new[] { -1f, 1f })
            {
                using (pm.At(new Vector3(s * width * 0.5f, (wall + 0.3f) * 0.5f, 0f))) pm.Box(C(Glass), new Vector3(0.03f, wall - 0.3f, length));
                float a = Mathf.Atan2(ridge - wall, width * 0.5f) * Mathf.Rad2Deg;
                float slope = Mathf.Sqrt((ridge - wall) * (ridge - wall) + width * width * 0.25f);
                using (pm.At(new Vector3(s * width * 0.25f, (ridge + wall) * 0.5f, 0f), new Vector3(0f, 0f, s * a))) pm.Box(C(Glass), new Vector3(slope, 0.03f, length * 0.86f));
            }

            foreach (float s in new[] { -1f, 1f })
            {
                using (pm.At(new Vector3(0f, (wall + 0.3f) * 0.5f, s * length * 0.5f))) pm.Box(C(Glass), new Vector3(width, wall - 0.3f, 0.03f));
            }

            using (pm.At(new Vector3(0f, 1.05f, length * 0.5f + 0.02f))) pm.Box(C(White), new Vector3(1.0f, 1.9f, 0.05f)); // door frame
            // benches with seedlings
            foreach (float s in new[] { -1f, 1f })
            {
                using (pm.At(new Vector3(s * width * 0.25f, 0.85f, 0f))) pm.Box(C(Wood), new Vector3(width * 0.32f, 0.08f, length * 0.8f));
                for (int k = 0; k < bays * 2; k++)
                {
                    using (pm.At(new Vector3(s * width * 0.25f + ((k % 2) - 0.5f) * width * 0.15f, 1.0f, -length * 0.38f + k * length * 0.76f / (bays * 2)))) pm.Sphere(C(Cabbage), 0.18f, 6, 4);
                }
            }

            return BakeSave(pm, "Farm_Greenhouse");
        }

        /// <summary>Open-front machinery shed with corrugated roof, workbench and tool wall.</summary>
        public static Mesh Garage(float width, float depth)
        {
            var pm = new ProcMesh();
            float h = 3.6f;
            using (pm.At(new Vector3(0f, 0.05f, 0f))) pm.Box(C(Metal), new Vector3(width, 0.1f, depth)); // concrete pad
            using (pm.At(new Vector3(0f, h * 0.5f, -depth * 0.5f))) pm.Box(C(BarnRed), new Vector3(width, h, 0.2f));
            foreach (float s in new[] { -1f, 1f })
            {
                using (pm.At(new Vector3(s * width * 0.5f, h * 0.5f, 0f))) pm.Box(C(BarnRed), new Vector3(0.2f, h, depth));
                using (pm.At(new Vector3(s * width * 0.5f, h * 0.5f, depth * 0.5f))) pm.Box(C(White), new Vector3(0.3f, h, 0.3f));
            }

            for (int k = 0; k < 4; k++)
            {
                using (pm.At(new Vector3(-width * 0.5f + 0.1f, 0.6f + k * 0.8f, 0f))) pm.Box(C(BarnRedDark), new Vector3(0.22f, 0.04f, depth));
            }

            int ribs = Mathf.RoundToInt(width / 0.5f);
            using (pm.At(new Vector3(0f, h + 0.25f, 0f), new Vector3(-8f, 0f, 0f))) pm.Box(C(Metal), new Vector3(width + 0.6f, 0.08f, depth + 1.0f));
            for (int k = 0; k <= ribs; k++)
            {
                using (pm.At(new Vector3(-width * 0.5f - 0.3f + k * (width + 0.6f) / ribs, h + 0.31f, 0f), new Vector3(-8f, 0f, 0f))) pm.Box(C(MetalDark), new Vector3(0.05f, 0.05f, depth + 1.0f));
            }

            using (pm.At(new Vector3(0f, h, depth * 0.5f))) pm.Box(C(White), new Vector3(width, 0.35f, 0.25f));
            // workbench + tools on the back wall
            using (pm.At(new Vector3(-width * 0.25f, 0.9f, -depth * 0.5f + 0.45f))) pm.Box(C(Wood), new Vector3(width * 0.4f, 0.1f, 0.7f));
            for (int k = 0; k < 6; k++)
            {
                using (pm.At(new Vector3(-width * 0.4f + k * 0.4f, 2.0f, -depth * 0.5f + 0.15f), new Vector3(0f, 0f, (k % 2) * 15f))) pm.Box(C(k % 3 == 0 ? Rust : MetalDark), new Vector3(0.06f, 0.7f, 0.05f));
            }

            using (pm.At(new Vector3(width * 0.3f, 1.6f, -depth * 0.5f + 0.15f))) pm.Box(C(Warning), new Vector3(0.9f, 0.6f, 0.04f));
            return BakeSave(pm, "Farm_Garage");
        }

        public static Mesh ChickenCoop()
        {
            var pm = new ProcMesh();
            foreach (Vector2 c in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1) })
            {
                using (pm.At(new Vector3(c.x * 1.1f, 0f, c.y * 0.8f))) pm.Box(C(WoodDark), new Vector3(0.14f, 1.4f, 0.14f));
            }

            using (pm.At(new Vector3(0f, 1.25f, 0f))) pm.Box(C(Wood), new Vector3(2.4f, 1.0f, 1.8f));
            for (int k = 0; k < 5; k++)
            {
                using (pm.At(new Vector3(0f, 0.85f + k * 0.2f, 0.91f))) pm.Box(C(WoodDark), new Vector3(2.42f, 0.04f, 0.02f));
            }

            foreach (float s in new[] { -1f, 1f })
            {
                using (pm.At(new Vector3(0f, 2.05f, s * 0.5f), new Vector3(s * 35f, 0f, 0f))) pm.Box(C(BarnRed), new Vector3(2.7f, 0.08f, 1.3f));
            }

            using (pm.At(new Vector3(0.4f, 1.05f, 0.92f))) pm.Box(C(Black), new Vector3(0.45f, 0.5f, 0.04f));
            using (pm.At(new Vector3(0.4f, 0.4f, 1.45f), new Vector3(-35f, 0f, 0f))) pm.Box(C(WoodLight), new Vector3(0.4f, 0.04f, 1.2f)); // ramp
            return BakeSave(pm, "Farm_ChickenCoop");
        }

        public static Mesh LeanTo(float width, float depth, Color roof)
        {
            var pm = new ProcMesh();
            foreach (float x in new[] { -width * 0.5f, width * 0.5f })
            {
                using (pm.At(new Vector3(x, 0f, -depth * 0.5f))) pm.Box(C(WoodDark), new Vector3(0.14f, 2.4f * 2f, 0.14f));
                using (pm.At(new Vector3(x, 0f, depth * 0.5f))) pm.Box(C(WoodDark), new Vector3(0.14f, 1.8f * 2f, 0.14f));
            }

            using (pm.At(new Vector3(0f, 2.15f, 0f), new Vector3(-12f, 0f, 0f))) pm.Box(C(roof), new Vector3(width + 0.4f, 0.1f, depth + 0.6f));
            using (pm.At(new Vector3(0f, 1.2f, -depth * 0.5f))) pm.Box(C(Wood), new Vector3(width, 2.4f, 0.1f));
            return BakeSave(pm, "Farm_LeanTo_" + Mathf.RoundToInt(width) + "_" + ColorUtility.ToHtmlStringRGB(roof));
        }

        /// <summary>Roadside produce stand: striped canopy, counter, crates of veg and a chalk board.</summary>
        public static Mesh ProduceStand()
        {
            var pm = new ProcMesh();
            foreach (float x in new[] { -1.5f, 1.5f })
            {
                foreach (float z in new[] { -0.8f, 0.8f })
                {
                    using (pm.At(new Vector3(x, 0f, z))) pm.Cylinder(C(Wood), 0.06f, 0.06f, 2.6f, 6);
                }
            }

            for (int k = 0; k < 6; k++)
            {
                using (pm.At(new Vector3(-1.5f + k * 0.6f + 0.3f, 2.65f, 0f), new Vector3(10f, 0f, 0f))) pm.Box(C(k % 2 == 0 ? BarnRed : White), new Vector3(0.6f, 0.06f, 2.0f));
            }

            using (pm.At(new Vector3(0f, 0.95f, 0.5f))) pm.Box(C(Wood), new Vector3(3.2f, 0.12f, 1.0f));
            using (pm.At(new Vector3(0f, 0.45f, 0.5f))) pm.Box(C(WoodDark), new Vector3(3.0f, 0.9f, 0.9f));
            Crate(pm, new Vector3(-1.0f, 1.0f, 0.5f), 0f, Tomato);
            Crate(pm, new Vector3(0f, 1.0f, 0.5f), 4f, Pumpkin);
            Crate(pm, new Vector3(1.0f, 1.0f, 0.5f), -3f, Cabbage);
            using (pm.At(new Vector3(1.9f, 0.6f, 1.2f), new Vector3(-10f, -20f, 0f))) pm.Box(C(Black), new Vector3(0.6f, 0.8f, 0.05f));
            return BakeSave(pm, "Farm_ProduceStand");
        }

        // ------------------------------------------------------------------ props

        public static Mesh Trough(float length, Color content)
        {
            var pm = new ProcMesh();
            using (pm.At(new Vector3(0f, 0.35f, 0f))) pm.Box(C(Wood), new Vector3(length, 0.5f, 0.7f));
            using (pm.At(new Vector3(0f, 0.6f, 0f))) pm.Box(C(content), new Vector3(length - 0.15f, 0.04f, 0.5f));
            foreach (float s in new[] { -1f, 1f })
            {
                using (pm.At(new Vector3(s * (length * 0.5f - 0.15f), 0.0f, 0f))) pm.Box(C(WoodDark), new Vector3(0.12f, 0.7f, 0.8f));
            }

            return BakeSave(pm, "Farm_Trough_" + Mathf.RoundToInt(length * 10) + "_" + ColorUtility.ToHtmlStringRGB(content));
        }

        /// <summary>Wooden rail fence along a polyline (posts every ~2 m, two rails), baked as one mesh in world-ish
        /// local space (pass points relative to the object origin).</summary>
        public static Mesh FenceLine(Vector3[] pts, string name, bool white = false)
        {
            var pm = new ProcMesh();
            Color post = white ? White : WoodDark, rail = white ? White : Wood;
            for (int i = 0; i < pts.Length - 1; i++)
            {
                Vector3 a = pts[i], b = pts[i + 1];
                float len = Vector3.Distance(a, b);
                int n = Mathf.Max(1, Mathf.RoundToInt(len / 2f));
                for (int k = 0; k <= n; k++)
                {
                    if (k == 0 && i > 0) continue;
                    Vector3 p = Vector3.Lerp(a, b, k / (float)n);
                    using (pm.At(p)) pm.Box(C(post), new Vector3(0.14f, 2.3f, 0.14f));
                }

                Quaternion rot = Quaternion.LookRotation(b - a, Vector3.up);
                foreach (float y in new[] { 0.45f, 0.9f })
                {
                    using (pm.At((a + b) * 0.5f + Vector3.up * y, rot, Vector3.one)) pm.Box(C(rail), new Vector3(0.06f, 0.1f, len));
                }
            }

            return BakeSave(pm, "Farm_Fence_" + name);
        }

        public static Mesh StreetLamp()
        {
            var pm = new ProcMesh();
            pm.Cylinder(C(MetalDark), 0.08f, 0.06f, 3.6f, 6);
            using (pm.At(new Vector3(0f, 3.5f, 0.3f))) pm.Box(C(MetalDark), new Vector3(0.06f, 0.06f, 0.7f));
            using (pm.At(new Vector3(0f, 3.25f, 0.6f))) pm.Cylinder(C(MetalDark), 0.18f, 0.06f, 0.2f, 8);
            using (pm.At(new Vector3(0f, 3.2f, 0.6f))) pm.Sphere(C(Lamp), 0.11f, 8, 6);
            return BakeSave(pm, "Farm_StreetLamp");
        }

        /// <summary>Old quarantine sign: yellow board with black chevrons and a necro splash.</summary>
        public static Mesh WarningSign()
        {
            var pm = new ProcMesh();
            foreach (float s in new[] { -1f, 1f })
            {
                using (pm.At(new Vector3(s * 0.55f, 0f, 0f))) pm.Box(C(WoodDark), new Vector3(0.08f, 3.4f, 0.08f));
            }

            using (pm.At(new Vector3(0f, 1.3f, 0.05f), new Vector3(0f, 0f, 4f))) pm.Box(C(Warning), new Vector3(1.4f, 0.8f, 0.05f));
            for (int k = 0; k < 4; k++)
            {
                using (pm.At(new Vector3(-0.5f + k * 0.33f, 1.3f, 0.09f), new Vector3(0f, 0f, 35f))) pm.Box(C(Black), new Vector3(0.1f, 0.85f, 0.02f));
            }

            using (pm.At(new Vector3(0.2f, 1.45f, 0.11f), Vector3.zero, new Vector3(1.3f, 0.9f, 0.1f))) pm.Sphere(C(Necro), 0.18f, 6, 4);
            return BakeSave(pm, "Farm_WarningSign");
        }

        public static Mesh FuelTank()
        {
            var pm = new ProcMesh();
            foreach (float z in new[] { -0.9f, 0.9f })
            {
                using (pm.At(new Vector3(0f, 0f, z))) pm.Box(C(MetalDark), new Vector3(1.4f, 1.2f, 0.15f));
            }

            using (pm.At(new Vector3(0f, 1.45f, -1.3f), new Vector3(90f, 0f, 0f))) pm.Cylinder(C(BarnRed), 0.75f, 0.75f, 2.6f, 14);
            using (pm.At(new Vector3(0f, 2.2f, 0f))) pm.Cylinder(C(MetalDark), 0.15f, 0.15f, 0.12f, 8);
            pm.Tube(C(Black), new[] { new Vector3(0.6f, 1.0f, 1.2f), new Vector3(0.9f, 0.5f, 1.4f), new Vector3(0.8f, 0.1f, 1.7f) }, 0.04f, 5);
            return BakeSave(pm, "Farm_FuelTank");
        }

        public static Mesh TyreStack(int count)
        {
            var pm = new ProcMesh();
            for (int k = 0; k < count; k++)
            {
                using (pm.At(new Vector3((k % 2) * 0.08f, 0.16f + k * 0.3f, 0f))) pm.Torus(C(Tyre), 0.45f, 0.16f, 12, 6);
            }

            return BakeSave(pm, "Farm_TyreStack_" + count);
        }

        public static Mesh Wheelbarrow(Color load)
        {
            var pm = new ProcMesh();
            using (pm.At(new Vector3(0f, 0.55f, 0f), new Vector3(-8f, 0f, 0f))) pm.Box(C(Rust), new Vector3(0.7f, 0.35f, 0.9f));
            using (pm.At(new Vector3(0f, 0.75f, 0f))) pm.Box(C(load), new Vector3(0.6f, 0.08f, 0.8f));
            using (pm.At(new Vector3(-0.1f, 0.25f, 0.55f), new Vector3(0f, 0f, -90f))) pm.Cylinder(C(Tyre), 0.24f, 0.24f, 0.12f, 10);
            foreach (float s in new[] { -1f, 1f })
            {
                pm.Tube(C(Wood), new[] { new Vector3(s * 0.3f, 0.45f, 0.4f), new Vector3(s * 0.3f, 0.6f, -0.9f) }, 0.035f, 4);
                using (pm.At(new Vector3(s * 0.28f, 0.2f, -0.3f))) pm.Box(C(MetalDark), new Vector3(0.04f, 0.4f, 0.04f));
            }

            return BakeSave(pm, "Farm_Wheelbarrow_" + ColorUtility.ToHtmlStringRGB(load));
        }

        public static Mesh Scarecrow()
        {
            var pm = new ProcMesh();
            using (pm.At(Vector3.zero)) pm.Box(C(WoodDark), new Vector3(0.1f, 4.4f, 0.1f));
            using (pm.At(new Vector3(0f, 2.3f, 0f))) pm.Box(C(WoodDark), new Vector3(1.8f, 0.08f, 0.08f));
            using (pm.At(new Vector3(0f, 2.0f, 0f), Vector3.zero, new Vector3(1f, 1.2f, 0.6f))) pm.Sphere(C(BarnRed), 0.4f, 8, 6);
            using (pm.At(new Vector3(0f, 2.75f, 0f))) pm.Sphere(C(Burlap), 0.28f, 8, 6);
            using (pm.At(new Vector3(0f, 2.98f, 0f))) pm.Cylinder(C(Straw), 0.5f, 0.42f, 0.06f, 12);
            using (pm.At(new Vector3(0f, 3.02f, 0f))) pm.Cylinder(C(Straw), 0.24f, 0.2f, 0.28f, 10);
            foreach (float s in new[] { -1f, 1f })
            {
                using (pm.At(new Vector3(s * 0.95f, 2.3f, 0f), new Vector3(0f, 0f, s * 60f))) pm.Cylinder(C(Straw), 0.06f, 0.0f, 0.35f, 4);
                using (pm.At(new Vector3(s * 0.1f, 2.78f, 0.25f))) pm.Sphere(C(Necro), 0.05f, 6, 4); // glowing button eyes
            }

            return BakeSave(pm, "Farm_Scarecrow");
        }

        public static Mesh WaterPumpJack()
        {
            var pm = new ProcMesh();
            using (pm.At(new Vector3(0f, 0.3f, 0f))) pm.Box(C(MetalDark), new Vector3(1.0f, 0.6f, 1.0f));
            using (pm.At(new Vector3(0f, 0.6f, 0f))) pm.Cylinder(C(Metal), 0.12f, 0.12f, 1.2f, 8);
            using (pm.At(new Vector3(0.45f, 1.0f, 0f), new Vector3(0f, 0f, -90f))) pm.Cylinder(C(Metal), 0.06f, 0.06f, 0.8f, 6);
            using (pm.At(new Vector3(1.25f, 0.4f, 0f))) pm.Box(C(WoodDark), new Vector3(0.9f, 0.5f, 0.9f));
            using (pm.At(new Vector3(1.25f, 0.62f, 0f))) pm.Box(C(Water), new Vector3(0.78f, 0.04f, 0.78f));
            return BakeSave(pm, "Farm_WaterPump");
        }

        /// <summary>Pump wheel / flywheel spun by AmbientSpinner (axis = local X).</summary>
        public static Mesh PumpWheel()
        {
            var pm = new ProcMesh();
            using (pm.At(new Vector3(-0.05f, 0f, 0f), new Vector3(0f, 0f, -90f))) pm.Torus(C(BarnRed), 0.5f, 0.05f, 14, 4);
            for (int k = 0; k < 4; k++)
            {
                using (pm.At(Vector3.zero, new Vector3(k * 45f, 0f, 0f))) pm.Box(C(BarnRed), new Vector3(0.04f, 1.0f, 0.05f));
            }

            return BakeSave(pm, "Farm_PumpWheel");
        }

        /// <summary>Orchard tree: trunk, two-lump low-poly canopy, fruit dots.</summary>
        public static Mesh FruitTree(Color fruit, int seed)
        {
            var pm = new ProcMesh();
            var rnd = new System.Random(seed);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            pm.Cylinder(C(WoodDark), 0.22f, 0.16f, 1.8f, 7);
            using (pm.At(new Vector3(0.15f, 1.5f, 0f), new Vector3(0f, 0f, -30f))) pm.Cylinder(C(WoodDark), 0.1f, 0.06f, 0.8f, 5);
            Color leaf = Color.Lerp(Leaf, DarkGrass, R(0f, 0.4f));
            using (pm.At(new Vector3(0f, 2.55f, 0f), Vector3.zero, new Vector3(1.6f, 1.25f, 1.6f))) pm.Sphere(C(leaf), 1f, 9, 6);
            using (pm.At(new Vector3(0.55f, 2.25f, 0.3f), Vector3.zero, new Vector3(1f, 0.85f, 1f))) pm.Sphere(C(Color.Lerp(leaf, Grass, 0.4f)), 0.95f, 8, 5);
            for (int k = 0; k < 9; k++)
            {
                float a = R(0f, Mathf.PI * 2f), y = R(1.8f, 3.2f);
                float rr = Mathf.Sqrt(Mathf.Max(0.1f, 1f - Mathf.Pow((y - 2.55f) / 1.25f, 2f))) * 1.6f;
                using (pm.At(new Vector3(Mathf.Cos(a) * rr, y, Mathf.Sin(a) * rr))) pm.Sphere(C(fruit), 0.14f, 6, 4);
            }

            return BakeSave(pm, "Farm_FruitTree_" + ColorUtility.ToHtmlStringRGB(fruit) + "_" + seed);
        }

        public static Mesh PropCluster(string name, System.Action<ProcMesh> build)
        {
            var pm = new ProcMesh();
            build(pm);
            return BakeSave(pm, "Farm_Cluster_" + name);
        }
    }
}
