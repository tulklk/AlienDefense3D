using System.Collections.Generic;
using AlienDefense.EditorTools.TowerModels;
using UnityEngine;
using static AlienDefense.EditorTools.Level02Farm.FarmKit;

namespace AlienDefense.EditorTools.Level02Farm
{
    /// <summary>Farm Expansion V2 kit: the Farm Fresh delivery truck, livestock buildings and fittings, fish lake
    /// pieces and the fish themselves. Same rules as the rest of the farm kit: ProcMesh colour keys baked into ONE
    /// vertex-coloured mesh on the shared Level 02 material, pivots on the ground, forward = +Z.</summary>
    public static partial class FarmModels
    {
        private static readonly Color TruckGreen = Hex(0x5DAA4A), TruckGreenDark = Hex(0x3F8236), Cream = Hex(0xF2E6C2);
        private static readonly Color Banana = Hex(0xF5D547), Melon = Hex(0x3E8B3A), MelonStripe = Hex(0x2A6129), Egg = Hex(0xF4EBD9);
        private static readonly Color Reed = Hex(0x7A9A45), ReedTip = Hex(0x8C6A3E), Stone = Hex(0x9A9A92), StoneDark = Hex(0x6E6E68);

        // ------------------------------------------------------------------ Farm Fresh delivery truck

        /// <summary>Small cartoon delivery truck: rounded green cab with cream trim, mirrors, fenders, fruit logo on
        /// the doors, and an open wooden cargo box loaded with crates of apples and oranges, bananas, watermelons,
        /// pumpkins and vegetable baskets (all readable from the top-down camera). ~5.2 x 2.1 m, 4 spinning wheels.</summary>
        public static VehicleRig DeliveryTruck(Transform parent, string name)
        {
            VehicleRig rig = NewRig(name, parent);
            var pm = new ProcMesh();
            // chassis + bumpers
            using (pm.At(new Vector3(0f, 0.62f, 0.1f))) pm.Box(C(MetalDark), new Vector3(1.7f, 0.28f, 4.9f));
            using (pm.At(new Vector3(0f, 0.62f, 2.6f))) pm.Box(C(Metal), new Vector3(2.0f, 0.24f, 0.18f));
            using (pm.At(new Vector3(0f, 0.62f, -2.42f))) pm.Box(C(Metal), new Vector3(1.9f, 0.2f, 0.14f));
            // cab: body, rounded nose, hood, roof
            using (pm.At(new Vector3(0f, 1.42f, 1.15f))) pm.Box(C(TruckGreen), new Vector3(2.0f, 1.3f, 1.5f));
            using (pm.At(new Vector3(0f, 1.0f, 2.05f))) pm.Box(C(TruckGreen), new Vector3(1.96f, 0.62f, 0.9f));
            using (pm.At(new Vector3(-0.98f, 1.0f, 2.5f), new Vector3(0f, 0f, -90f))) pm.Cylinder(C(TruckGreen), 0.31f, 0.31f, 1.96f, 12);
            using (pm.At(new Vector3(0f, 2.12f, 1.12f))) pm.Box(C(Cream), new Vector3(2.04f, 0.12f, 1.62f));
            using (pm.At(new Vector3(0f, 1.32f, 2.36f))) pm.Box(C(Cream), new Vector3(1.98f, 0.05f, 0.5f)); // hood stripe
            // glass
            using (pm.At(new Vector3(0f, 1.72f, 1.92f), new Vector3(-18f, 0f, 0f))) pm.Box(C(Glass), new Vector3(1.75f, 0.62f, 0.04f));
            foreach (float s in new[] { -1f, 1f })
            {
                using (pm.At(new Vector3(s * 1.005f, 1.72f, 1.2f))) pm.Box(C(Glass), new Vector3(0.03f, 0.5f, 0.85f));
                // door outline + fruit logo (apple + leaf)
                using (pm.At(new Vector3(s * 1.01f, 1.15f, 1.15f))) pm.Box(C(TruckGreenDark), new Vector3(0.02f, 0.75f, 1.0f));
                using (pm.At(new Vector3(s * 1.03f, 1.12f, 1.15f), Vector3.zero, new Vector3(0.25f, 1f, 1f))) pm.Sphere(C(Apple), 0.22f, 8, 6);
                using (pm.At(new Vector3(s * 1.05f, 1.36f, 1.2f), new Vector3(0f, 0f, 0f), new Vector3(0.2f, 0.5f, 1f))) pm.Sphere(C(Leaf), 0.12f, 6, 4);
                // mirrors
                using (pm.At(new Vector3(s * 1.12f, 1.78f, 1.85f))) pm.Box(C(MetalDark), new Vector3(0.22f, 0.04f, 0.04f));
                using (pm.At(new Vector3(s * 1.24f, 1.78f, 1.85f))) pm.Box(C(Black), new Vector3(0.05f, 0.24f, 0.16f));
                // fenders
                foreach (float z in new[] { 1.55f, -1.4f })
                {
                    using (pm.At(new Vector3(s * 0.95f, 0.98f, z))) pm.Box(C(z > 0f ? TruckGreenDark : MetalDark), new Vector3(0.36f, 0.08f, 1.0f));
                    using (pm.At(new Vector3(s * 0.95f, 0.8f, z + 0.5f), new Vector3(-50f, 0f, 0f))) pm.Box(C(z > 0f ? TruckGreenDark : MetalDark), new Vector3(0.36f, 0.06f, 0.4f));
                }
            }

            Lights(pm, 0.68f, 1.05f, 2.78f, 0.13f);
            using (pm.At(new Vector3(0f, 0.98f, 2.79f))) pm.Box(C(MetalDark), new Vector3(0.8f, 0.3f, 0.04f)); // grille
            foreach (float s in new[] { -1f, 1f })
            {
                using (pm.At(new Vector3(s * 0.75f, 1.0f, -2.45f))) pm.Box(C(Tomato), new Vector3(0.22f, 0.12f, 0.04f)); // tail lights
            }

            // cargo box: floor, slatted sides, tail gate
            using (pm.At(new Vector3(0f, 0.86f, -0.95f))) pm.Box(C(WoodDark), new Vector3(2.0f, 0.12f, 2.9f));
            foreach (float s in new[] { -1f, 1f })
            {
                for (int k = 0; k < 3; k++)
                {
                    using (pm.At(new Vector3(s * 0.96f, 1.02f + k * 0.2f, -0.95f))) pm.Box(C(k == 2 ? WoodLight : Wood), new Vector3(0.08f, 0.14f, 2.9f));
                }

                for (int k = 0; k < 4; k++)
                {
                    using (pm.At(new Vector3(s * 0.96f, 1.2f, 0.45f - k * 0.94f))) pm.Box(C(WoodDark), new Vector3(0.1f, 0.6f, 0.08f));
                }
            }

            for (int k = 0; k < 3; k++)
            {
                using (pm.At(new Vector3(0f, 1.02f + k * 0.2f, -2.38f))) pm.Box(C(k == 2 ? WoodLight : Wood), new Vector3(2.0f, 0.14f, 0.08f));
                using (pm.At(new Vector3(0f, 1.02f + k * 0.2f, 0.5f))) pm.Box(C(Wood), new Vector3(2.0f, 0.14f, 0.08f));
            }

            // cargo (front to back): apple + orange crates, banana bunches, watermelons, pumpkins, veg baskets
            Crate(pm, new Vector3(-0.45f, 0.92f, 0.1f), 0f, Apple);
            Crate(pm, new Vector3(0.45f, 0.92f, 0.1f), 0f, Orange);
            for (int b = 0; b < 2; b++)
            {
                float x = b == 0 ? -0.45f : 0.45f;
                for (int k = 0; k < 5; k++)
                {
                    float off = (k - 2) * 0.09f;
                    pm.Tube(C(Banana), new List<Vector3> { new Vector3(x + off, 1.0f, -0.5f), new Vector3(x + off * 1.3f, 1.12f, -0.75f), new Vector3(x + off * 1.6f, 1.06f, -1.0f) }, 0.05f, 5);
                }

                using (pm.At(new Vector3(x, 1.0f, -0.48f))) pm.Sphere(C(Leaf), 0.06f, 5, 3);
            }

            foreach (Vector3 m in new[] { new Vector3(-0.5f, 1.12f, -1.45f), new Vector3(0.45f, 1.12f, -1.4f), new Vector3(0f, 1.38f, -1.5f) })
            {
                using (pm.At(m, new Vector3(0f, 20f, 0f), new Vector3(0.95f, 0.85f, 1.25f))) pm.Sphere(C(Melon), 0.27f, 10, 6);
                using (pm.At(m + new Vector3(0f, 0.2f, 0f), new Vector3(0f, 20f, 0f), new Vector3(0.12f, 0.1f, 1.2f))) pm.Sphere(C(MelonStripe), 0.25f, 6, 4);
            }

            foreach (Vector3 p in new[] { new Vector3(-0.55f, 1.06f, -2.0f), new Vector3(0.05f, 1.06f, -2.05f) })
            {
                using (pm.At(p, Vector3.zero, new Vector3(1f, 0.75f, 1f))) pm.Sphere(C(Pumpkin), 0.24f, 10, 6);
                using (pm.At(p + new Vector3(0f, 0.17f, 0f))) pm.Cylinder(C(CornDark), 0.03f, 0.02f, 0.1f, 5);
            }

            using (pm.At(new Vector3(0.6f, 0.92f, -2.0f))) pm.Cylinder(C(Wood), 0.24f, 0.28f, 0.3f, 10, true, true, false);
            for (int k = 0; k < 4; k++)
            {
                using (pm.At(new Vector3(0.6f + (k % 2) * 0.14f - 0.07f, 1.24f, -2.0f + (k / 2) * 0.14f - 0.07f))) pm.Sphere(C(k % 2 == 0 ? Cabbage : Carrot), 0.1f, 6, 4);
            }

            var body = Part("Body", rig.Root.transform, BakeSave(pm, "Farm_DeliveryTruck_Body"), Vector3.zero, Quaternion.identity);
            rig.Body = body.GetComponent<Renderer>();
            AddWheel(rig, 0.42f, 0.3f, Cream, new Vector3(0.92f, 0.42f, 1.55f), false);
            AddWheel(rig, 0.42f, 0.3f, Cream, new Vector3(-0.92f, 0.42f, 1.55f), true);
            AddWheel(rig, 0.42f, 0.3f, Cream, new Vector3(0.92f, 0.42f, -1.4f), false);
            AddWheel(rig, 0.42f, 0.3f, Cream, new Vector3(-0.92f, 0.42f, -1.4f), true);
            return rig;
        }

        // ------------------------------------------------------------------ livestock buildings

        /// <summary>Open-front cattle shed: plank back and side walls, posts, gabled red roof, hay inside, a feed
        /// rack along the back. Width along X, open toward +Z.</summary>
        public static Mesh CattleShed(float width, float depth)
        {
            var pm = new ProcMesh();
            float h = 2.6f, ridge = 3.7f;
            using (pm.At(new Vector3(0f, h * 0.5f, -depth * 0.5f))) pm.Box(C(Wood), new Vector3(width, h, 0.14f));
            for (int k = 0; k < (int)(width / 0.45f); k++)
            {
                using (pm.At(new Vector3(-width * 0.5f + 0.22f + k * 0.45f, h * 0.5f, -depth * 0.5f + 0.08f))) pm.Box(C(WoodDark), new Vector3(0.04f, h, 0.02f));
            }

            foreach (float s in new[] { -1f, 1f })
            {
                using (pm.At(new Vector3(s * width * 0.5f, h * 0.5f, 0f))) pm.Box(C(Wood), new Vector3(0.14f, h, depth));
                using (pm.At(new Vector3(s * width * 0.5f, 0f, depth * 0.5f))) pm.Box(C(WoodDark), new Vector3(0.2f, h * 2f, 0.2f));
                // gable ends + roof slopes
                float a = Mathf.Atan2(ridge - h, depth * 0.5f) * Mathf.Rad2Deg;
                float slope = Mathf.Sqrt((ridge - h) * (ridge - h) + depth * depth * 0.25f) + 0.5f;
                using (pm.At(new Vector3(0f, (ridge + h) * 0.5f, s * depth * 0.25f), new Vector3(s * -a, 0f, 0f))) pm.Box(C(BarnRed), new Vector3(width + 0.5f, 0.1f, slope));
            }

            for (int k = 0; k < 3; k++)
            {
                using (pm.At(new Vector3(-width * 0.25f + k * width * 0.25f, 0f, depth * 0.5f))) pm.Box(C(WoodDark), new Vector3(0.16f, h * 2f, 0.16f));
            }

            using (pm.At(new Vector3(0f, h, depth * 0.5f))) pm.Box(C(WoodDark), new Vector3(width, 0.22f, 0.2f));
            using (pm.At(new Vector3(0f, ridge - 0.3f, -0.1f))) pm.Box(C(White), new Vector3(0.9f, 0.6f, 0.05f)); // hay-loft door
            // hay + feed rack inside
            for (int k = 0; k < 3; k++)
            {
                HayBale(pm, new Vector3(-width * 0.32f + k * 0.9f, 0.25f, -depth * 0.32f), k * 7f);
            }

            HayBale(pm, new Vector3(-width * 0.32f + 0.45f, 0.75f, -depth * 0.32f), 3f);
            using (pm.At(new Vector3(width * 0.15f, 0.7f, -depth * 0.36f))) pm.Box(C(WoodDark), new Vector3(width * 0.5f, 0.5f, 0.4f));
            using (pm.At(new Vector3(width * 0.15f, 0.96f, -depth * 0.36f))) pm.Box(C(Straw), new Vector3(width * 0.48f, 0.06f, 0.34f));
            return BakeSave(pm, "Farm_CattleShed_" + Mathf.RoundToInt(width * 10));
        }

        /// <summary>Low pig shed with a corrugated tin roof sloping to the back, half-height plank front.</summary>
        public static Mesh PigShed(float width, float depth)
        {
            var pm = new ProcMesh();
            foreach (float x in new[] { -width * 0.5f, 0f, width * 0.5f })
            {
                using (pm.At(new Vector3(x, 0f, depth * 0.5f))) pm.Box(C(WoodDark), new Vector3(0.14f, 2.0f * 2f, 0.14f));
                using (pm.At(new Vector3(x, 0f, -depth * 0.5f))) pm.Box(C(WoodDark), new Vector3(0.14f, 1.4f * 2f, 0.14f));
            }

            using (pm.At(new Vector3(0f, 0.7f, -depth * 0.5f))) pm.Box(C(Wood), new Vector3(width, 1.4f, 0.1f));
            foreach (float s in new[] { -1f, 1f })
            {
                using (pm.At(new Vector3(s * width * 0.5f, 0.7f, 0f))) pm.Box(C(Wood), new Vector3(0.1f, 1.4f, depth));
            }

            using (pm.At(new Vector3(0f, 0.35f, depth * 0.5f))) pm.Box(C(WoodLight), new Vector3(width, 0.7f, 0.08f));
            using (pm.At(new Vector3(0f, 1.75f, 0f), new Vector3(13f, 0f, 0f))) pm.Box(C(Metal), new Vector3(width + 0.4f, 0.06f, depth + 0.6f));
            for (int k = 0; k <= (int)(width / 0.4f); k++)
            {
                using (pm.At(new Vector3(-width * 0.5f - 0.2f + k * 0.4f, 1.8f, 0f), new Vector3(13f, 0f, 0f))) pm.Box(C(Rust), new Vector3(0.04f, 0.04f, depth + 0.6f));
            }

            using (pm.At(new Vector3(width * 0.3f, 0.02f, -depth * 0.2f), Vector3.zero, new Vector3(1.4f, 0.04f, 0.9f))) pm.Sphere(C(Straw), 0.5f, 8, 4); // bedding
            return BakeSave(pm, "Farm_PigShed_" + Mathf.RoundToInt(width * 10));
        }

        /// <summary>Row of three straw nest boxes with eggs, on legs.</summary>
        public static Mesh EggNests()
        {
            var pm = new ProcMesh();
            using (pm.At(new Vector3(0f, 0.3f, 0f))) pm.Box(C(WoodDark), new Vector3(1.8f, 0.08f, 0.6f));
            foreach (float s in new[] { -1f, 1f })
            {
                using (pm.At(new Vector3(s * 0.85f, 0f, 0f))) pm.Box(C(WoodDark), new Vector3(0.08f, 0.6f, 0.08f));
            }

            for (int k = 0; k < 3; k++)
            {
                float x = -0.58f + k * 0.58f;
                using (pm.At(new Vector3(x, 0.52f, 0f))) pm.Box(C(Wood), new Vector3(0.52f, 0.4f, 0.55f));
                using (pm.At(new Vector3(x, 0.66f, 0.06f), Vector3.zero, new Vector3(1f, 0.35f, 1f))) pm.Sphere(C(Straw), 0.2f, 6, 4);
                for (int e = 0; e < 2; e++)
                {
                    using (pm.At(new Vector3(x - 0.06f + e * 0.12f, 0.73f, 0.08f), Vector3.zero, new Vector3(1f, 1.3f, 1f))) pm.Sphere(C(Egg), 0.05f, 6, 4);
                }
            }

            using (pm.At(new Vector3(0f, 0.9f, -0.05f), new Vector3(-15f, 0f, 0f))) pm.Box(C(BarnRed), new Vector3(1.9f, 0.05f, 0.75f));
            return BakeSave(pm, "Farm_EggNests");
        }

        public static Mesh FeedBin(Color lid)
        {
            var pm = new ProcMesh();
            pm.Cylinder(C(Metal), 0.38f, 0.42f, 0.95f, 12);
            using (pm.At(new Vector3(0f, 0.95f, 0f))) pm.Cylinder(C(lid), 0.45f, 0.4f, 0.1f, 12);
            using (pm.At(new Vector3(0f, 1.05f, 0f))) pm.Box(C(MetalDark), new Vector3(0.3f, 0.06f, 0.06f));
            foreach (float y in new[] { 0.2f, 0.7f })
            {
                using (pm.At(new Vector3(0f, y, 0f))) pm.Torus(C(MetalDark), 0.41f, 0.025f, 12, 4);
            }

            return BakeSave(pm, "Farm_FeedBin_" + ColorUtility.ToHtmlStringRGB(lid));
        }

        public static Mesh WaterTub(float radius)
        {
            var pm = new ProcMesh();
            pm.Cylinder(C(Metal), radius, radius * 1.08f, 0.45f, 14, true, true, false);
            using (pm.At(new Vector3(0f, 0.38f, 0f))) pm.Cylinder(C(Water), radius * 1.02f, radius * 1.02f, 0.02f, 14);
            using (pm.At(new Vector3(0f, 0.45f, 0f))) pm.Torus(C(MetalDark), radius * 1.08f, 0.03f, 14, 4);
            return BakeSave(pm, "Farm_WaterTub_" + Mathf.RoundToInt(radius * 100));
        }

        /// <summary>Signboard on two posts: coloured board, "lettering" bars and a simple icon (0 cow, 1 fish,
        /// 2 barn). Faces +Z.</summary>
        public static Mesh SignBoard(string key, Color board, int icon)
        {
            var pm = new ProcMesh();
            foreach (float s in new[] { -1f, 1f })
            {
                using (pm.At(new Vector3(s * 1.1f, 0f, 0f))) pm.Box(C(WoodDark), new Vector3(0.12f, 4.4f, 0.12f));
            }

            using (pm.At(new Vector3(0f, 1.75f, 0.04f))) pm.Box(C(WoodDark), new Vector3(2.7f, 1.05f, 0.08f));
            using (pm.At(new Vector3(0f, 1.75f, 0.08f))) pm.Box(C(board), new Vector3(2.55f, 0.9f, 0.04f));
            for (int k = 0; k < 6; k++)
            {
                using (pm.At(new Vector3(-0.25f + k * 0.28f, 1.88f, 0.11f))) pm.Box(C(White), new Vector3(0.18f, 0.26f, 0.02f));
            }

            using (pm.At(new Vector3(0.35f, 1.52f, 0.11f))) pm.Box(C(White), new Vector3(1.5f, 0.06f, 0.02f));
            Vector3 c = new Vector3(-0.85f, 1.75f, 0.12f);
            switch (icon)
            {
                case 0: // cow head
                    using (pm.At(c, Vector3.zero, new Vector3(1f, 1.1f, 0.3f))) pm.Sphere(C(White), 0.26f, 8, 6);
                    using (pm.At(c + new Vector3(0.08f, 0.06f, 0.02f), Vector3.zero, new Vector3(1f, 1f, 0.3f))) pm.Sphere(C(Black), 0.12f, 6, 4);
                    using (pm.At(c + new Vector3(0f, -0.18f, 0.03f), Vector3.zero, new Vector3(1.3f, 0.8f, 0.3f))) pm.Sphere(C(Pink), 0.12f, 6, 4);
                    foreach (float s in new[] { -1f, 1f })
                    {
                        using (pm.At(c + new Vector3(s * 0.26f, 0.2f, 0f), new Vector3(0f, 0f, -s * 60f))) pm.Box(C(Straw), new Vector3(0.06f, 0.2f, 0.04f));
                    }

                    break;
                case 1: // fish
                    using (pm.At(c, Vector3.zero, new Vector3(1.6f, 0.8f, 0.3f))) pm.Sphere(C(Orange), 0.2f, 8, 6);
                    using (pm.At(c + new Vector3(-0.38f, 0f, 0f), new Vector3(0f, 0f, 45f))) pm.Box(C(Orange), new Vector3(0.18f, 0.18f, 0.04f));
                    using (pm.At(c + new Vector3(0.18f, 0.05f, 0.05f))) pm.Sphere(C(Black), 0.03f, 4, 3);
                    break;
                default: // barn
                    using (pm.At(c + new Vector3(0f, -0.08f, 0f))) pm.Box(C(BarnRed), new Vector3(0.45f, 0.35f, 0.04f));
                    using (pm.At(c + new Vector3(0f, 0.14f, 0f), new Vector3(0f, 0f, 45f))) pm.Box(C(BarnRedDark), new Vector3(0.34f, 0.34f, 0.03f));
                    using (pm.At(c + new Vector3(0f, -0.12f, 0.02f))) pm.Box(C(White), new Vector3(0.16f, 0.22f, 0.03f));
                    break;
            }

            return BakeSave(pm, "Farm_Sign_" + key);
        }

        // ------------------------------------------------------------------ fish lake

        /// <summary>Fisherman's hut: plank walls on a low stone footing, thatched roof, door and window, a net hung on
        /// the side and fish crates by the door. Front faces +Z.</summary>
        public static Mesh FishHut()
        {
            var pm = new ProcMesh();
            using (pm.At(new Vector3(0f, 0.12f, 0f))) pm.Box(C(StoneDark), new Vector3(2.8f, 0.24f, 2.4f));
            using (pm.At(new Vector3(0f, 1.2f, 0f))) pm.Box(C(Wood), new Vector3(2.5f, 1.9f, 2.1f));
            for (int k = 0; k < 6; k++)
            {
                using (pm.At(new Vector3(0f, 0.45f + k * 0.32f, 1.06f))) pm.Box(C(WoodDark), new Vector3(2.52f, 0.03f, 0.02f));
            }

            using (pm.At(new Vector3(0f, 2.55f, 0f))) pm.Cylinder(C(Straw), 1.95f, 0.15f, 1.3f, 8);
            using (pm.At(new Vector3(0f, 2.5f, 0f))) pm.Torus(C(StrawDark), 1.85f, 0.08f, 8, 4);
            using (pm.At(new Vector3(-0.5f, 0.95f, 1.07f))) pm.Box(C(WoodDark), new Vector3(0.7f, 1.4f, 0.05f));
            using (pm.At(new Vector3(0.6f, 1.45f, 1.07f))) pm.Box(C(Glass), new Vector3(0.6f, 0.5f, 0.04f));
            using (pm.At(new Vector3(0.6f, 1.45f, 1.09f))) pm.Box(C(WoodDark), new Vector3(0.66f, 0.05f, 0.02f));
            using (pm.At(new Vector3(1.27f, 1.3f, 0.2f), Vector3.zero, new Vector3(0.05f, 1f, 1.2f))) pm.Sphere(C(Burlap), 0.6f, 8, 6); // drying net
            Crate(pm, new Vector3(0.75f, 0f, 1.6f), 10f, Metal);
            Crate(pm, new Vector3(0.65f, 0.44f, 1.62f), -6f, Orange);
            return BakeSave(pm, "Farm_FishHut");
        }

        /// <summary>Plank pier: walkway of length along +Z from the shore, posts down into the water, a wider
        /// feeding platform with a rail at the end. Deck top at y = deckY.</summary>
        public static Mesh Pier(float length, float deckY)
        {
            var pm = new ProcMesh();
            int planks = Mathf.RoundToInt(length / 0.28f);
            for (int k = 0; k < planks; k++)
            {
                using (pm.At(new Vector3(0f, deckY - 0.04f, k * 0.28f + 0.14f))) pm.Box(C(k % 3 == 0 ? WoodLight : Wood), new Vector3(1.3f, 0.07f, 0.24f));
            }

            foreach (float s in new[] { -1f, 1f })
            {
                using (pm.At(new Vector3(s * 0.6f, deckY - 0.14f, length * 0.5f))) pm.Box(C(WoodDark), new Vector3(0.12f, 0.12f, length));
                for (int k = 0; k <= (int)(length / 1.4f); k++)
                {
                    using (pm.At(new Vector3(s * 0.62f, deckY - 1.2f, k * 1.4f + 0.2f))) pm.Cylinder(C(WoodDark), 0.08f, 0.08f, 1.3f, 6);
                }
            }

            // platform
            using (pm.At(new Vector3(0f, deckY - 0.04f, length + 0.9f))) pm.Box(C(Wood), new Vector3(2.4f, 0.08f, 1.8f));
            foreach (Vector2 c in new[] { new Vector2(-1.1f, length + 0.1f), new Vector2(1.1f, length + 0.1f), new Vector2(-1.1f, length + 1.7f), new Vector2(1.1f, length + 1.7f) })
            {
                using (pm.At(new Vector3(c.x, deckY - 1.2f, c.y))) pm.Cylinder(C(WoodDark), 0.09f, 0.09f, 2.05f, 6);
            }

            using (pm.At(new Vector3(0f, deckY + 0.75f, length + 1.75f))) pm.Box(C(WoodDark), new Vector3(2.3f, 0.08f, 0.08f));
            foreach (float s in new[] { -1f, 1f })
            {
                using (pm.At(new Vector3(s * 1.12f, deckY + 0.75f, length + 0.9f))) pm.Box(C(WoodDark), new Vector3(0.08f, 0.08f, 1.7f));
            }

            using (pm.At(new Vector3(0.75f, deckY, length + 1.4f))) pm.Cylinder(C(Wood), 0.22f, 0.26f, 0.42f, 10, true, true, false); // feed barrel
            using (pm.At(new Vector3(0.75f, deckY + 0.36f, length + 1.4f))) pm.Cylinder(C(Straw), 0.21f, 0.21f, 0.02f, 10);
            return BakeSave(pm, "Farm_Pier_" + Mathf.RoundToInt(length * 10));
        }

        /// <summary>Floating paddle-wheel aerator body (two pontoons, frame, motor); the wheel is a separate spinner
        /// (PaddleWheel, axis = local X).</summary>
        public static Mesh Aerator()
        {
            var pm = new ProcMesh();
            foreach (float s in new[] { -1f, 1f })
            {
                using (pm.At(new Vector3(s * 0.7f, 0.05f, -0.6f), new Vector3(90f, 0f, 0f))) pm.Cylinder(C(White), 0.2f, 0.2f, 1.2f, 10);
                using (pm.At(new Vector3(s * 0.7f, 0.2f, 0f))) pm.Box(C(MetalDark), new Vector3(0.06f, 0.4f, 0.06f));
            }

            using (pm.At(new Vector3(0f, 0.42f, 0f))) pm.Box(C(Metal), new Vector3(1.6f, 0.06f, 0.2f));
            using (pm.At(new Vector3(0.95f, 0.5f, 0f))) pm.Box(C(Warning), new Vector3(0.3f, 0.3f, 0.36f)); // motor
            return BakeSave(pm, "Farm_Aerator");
        }

        public static Mesh PaddleWheel()
        {
            var pm = new ProcMesh();
            using (pm.At(new Vector3(-0.6f, 0f, 0f), new Vector3(0f, 0f, -90f))) pm.Cylinder(C(MetalDark), 0.05f, 0.05f, 1.2f, 6);
            for (int k = 0; k < 6; k++)
            {
                using (pm.At(Vector3.zero, new Vector3(k * 60f, 0f, 0f)))
                {
                    using (pm.At(new Vector3(0f, 0.25f, 0f))) pm.Box(C(Warning), new Vector3(1.0f, 0.22f, 0.04f));
                }
            }

            return BakeSave(pm, "Farm_PaddleWheel");
        }

        /// <summary>Reed clump: tall blades with brown cat-tail heads (wind material, tips sway).</summary>
        public static Mesh Reeds(int seed)
        {
            string key = "Farm_Reeds_" + seed;
            if (CropCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;
            var rm = new RawMesh { NormalUpBias = 0.45f };
            var rnd = new System.Random(seed);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            for (int i = 0; i < 16; i++)
            {
                float a = R(0f, Mathf.PI * 2f), d = R(0f, 0.5f), h = R(0.9f, 1.6f);
                var b = new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
                var side = new Vector3(Mathf.Cos(a + 1.5f), 0f, Mathf.Sin(a + 1.5f)) * 0.04f;
                Vector3 tip = b + new Vector3(R(-0.15f, 0.15f), h, R(-0.15f, 0.15f));
                rm.Blade(b - side, b + side, tip, Sway(Reed, 0f), Sway(Color.Lerp(Reed, Wheat, 0.25f), 1f));
                if (i % 3 == 0)
                {
                    Vector3 head = Vector3.Lerp(b, tip, 0.85f);
                    rm.Dome(head - Vector3.up * 0.12f, 0.035f, 0.22f, 4, Sway(ReedTip, 0.85f), Sway(ReedTip, 0.9f));
                }
            }

            Mesh mesh = FarmKit.Save(rm.ToMesh(key), key);
            CropCache[key] = mesh;
            return mesh;
        }

        public static Mesh ShoreRocks(int seed)
        {
            return MeshCache("Farm_ShoreRocks_" + seed, () =>
            {
                var pm = new ProcMesh();
                var rnd = new System.Random(seed);
                for (int i = 0; i < 4; i++)
                {
                    float a = (float)rnd.NextDouble() * 6.28f, d = (float)rnd.NextDouble() * 0.6f;
                    float s = 0.18f + (float)rnd.NextDouble() * 0.3f;
                    using (pm.At(new Vector3(Mathf.Cos(a) * d, s * 0.25f, Mathf.Sin(a) * d), new Vector3(0f, a * 57f, 0f), new Vector3(1.2f, 0.65f, 1f)))
                    {
                        pm.Sphere(C(i % 2 == 0 ? Stone : StoneDark), s, 6, 4);
                    }
                }

                return pm;
            });
        }

        /// <summary>Fish body (pivot at the body centre, forward +Z) and its tail (pivot at the tail root, wagged
        /// around Y). Kinds: 0 carp (orange-gold), 1 perch (green, dark bands), 2 catfish (grey, whiskers), 3 small
        /// silver.</summary>
        public static Mesh FishBody(int kind)
        {
            return MeshCache("Farm_Fish_" + kind, () =>
            {
                var pm = new ProcMesh();
                Color body = kind == 0 ? Hex(0xE9892F) : kind == 1 ? Hex(0x7FA046) : kind == 2 ? Hex(0x5E6470) : Hex(0xC9D3DA);
                Color belly = kind == 2 ? Hex(0x9AA0A8) : Color.Lerp(body, White, 0.55f);
                float len = kind == 2 ? 0.55f : kind == 3 ? 0.22f : 0.42f;
                using (pm.At(Vector3.zero, Vector3.zero, new Vector3(0.38f, 0.45f, 1f))) pm.Sphere(C(body), len * 0.5f, 10, 6);
                using (pm.At(new Vector3(0f, -len * 0.06f, 0f), Vector3.zero, new Vector3(0.3f, 0.3f, 0.85f))) pm.Sphere(C(belly), len * 0.5f, 8, 5);
                using (pm.At(new Vector3(0f, len * 0.2f, -len * 0.05f), new Vector3(0f, 0f, 0f), new Vector3(0.04f, 0.25f, 0.4f))) pm.Sphere(C(body), len * 0.5f, 6, 4); // dorsal fin
                foreach (float s in new[] { -1f, 1f })
                {
                    using (pm.At(new Vector3(s * len * 0.12f, len * 0.05f, len * 0.33f))) pm.Sphere(C(Black), len * 0.04f, 4, 3);
                    if (kind == 2) pm.Tube(C(Black), new List<Vector3> { new Vector3(s * len * 0.05f, 0f, len * 0.48f), new Vector3(s * len * 0.25f, -len * 0.05f, len * 0.62f) }, 0.006f, 3);
                }

                if (kind == 1)
                {
                    for (int k = 0; k < 3; k++)
                    {
                        using (pm.At(new Vector3(0f, len * 0.02f, len * (0.15f - k * 0.15f)), Vector3.zero, new Vector3(0.4f, 0.47f, 0.08f))) pm.Sphere(C(CornDark), len * 0.5f, 8, 4);
                    }
                }

                return pm;
            });
        }

        public static Mesh FishTail(int kind)
        {
            return MeshCache("Farm_FishTail_" + kind, () =>
            {
                var pm = new ProcMesh();
                Color body = kind == 0 ? Hex(0xE07A22) : kind == 1 ? Hex(0x6E8F3C) : kind == 2 ? Hex(0x50555F) : Hex(0xB5C0C8);
                float len = kind == 2 ? 0.55f : kind == 3 ? 0.22f : 0.42f;
                using (pm.At(new Vector3(0f, 0f, -len * 0.18f), Vector3.zero, new Vector3(0.05f, 0.6f, 0.45f))) pm.Sphere(C(body), len * 0.4f, 6, 4);
                return pm;
            });
        }

        /// <summary>Flat ripple ring lying on the water (scaled by FarmFishSchool).</summary>
        public static Mesh RippleRing()
        {
            return MeshCache("Farm_RippleRing", () =>
            {
                var pm = new ProcMesh();
                using (pm.At(Vector3.zero, Vector3.zero, new Vector3(1f, 0.08f, 1f))) pm.Torus(C(Hex(0xDDF3F6)), 0.5f, 0.05f, 24, 4);
                return pm;
            });
        }

        /// <summary>Lake surface: an ellipse disc (radial rings) at y = 0, vertex colour deep teal in the middle to
        /// light shallow green-blue at the rim, alpha lower toward the shallows. Drawn with the pond water shader.</summary>
        public static Mesh PondSurface(Vector2 radii)
        {
            const int seg = 48, rings = 7;
            var v = new List<Vector3>();
            var c = new List<Color>();
            var t = new List<int>();
            Color deep = Hex(0x2C7F8C), shallow = Hex(0x6CC3BE);
            v.Add(Vector3.zero);
            c.Add(new Color(deep.r, deep.g, deep.b, 0.82f));
            for (int r = 1; r <= rings; r++)
            {
                float k = r / (float)rings;
                for (int s = 0; s < seg; s++)
                {
                    float a = s * Mathf.PI * 2f / seg;
                    float wobble = 1f + 0.035f * Mathf.Sin(a * 3f + 1.3f) + 0.02f * Mathf.Sin(a * 5f);
                    v.Add(new Vector3(Mathf.Cos(a) * radii.x * k * wobble, 0f, Mathf.Sin(a) * radii.y * k * wobble));
                    Color col = Color.Lerp(deep, shallow, Mathf.SmoothStep(0.35f, 1f, k));
                    col.a = Mathf.Lerp(0.82f, 0.55f, Mathf.SmoothStep(0.5f, 1f, k));
                    c.Add(col);
                }
            }

            for (int s = 0; s < seg; s++)
            {
                t.Add(0);
                t.Add(1 + (s + 1) % seg);
                t.Add(1 + s);
            }

            for (int r = 1; r < rings; r++)
            {
                int a0 = 1 + (r - 1) * seg, b0 = 1 + r * seg;
                for (int s = 0; s < seg; s++)
                {
                    int s1 = (s + 1) % seg;
                    t.Add(a0 + s); t.Add(a0 + s1); t.Add(b0 + s);
                    t.Add(a0 + s1); t.Add(b0 + s1); t.Add(b0 + s);
                }
            }

            var mesh = new Mesh { name = "Farm_PondSurface" };
            mesh.SetVertices(v);
            mesh.SetColors(c);
            mesh.SetTriangles(t, 0);
            var normals = new Vector3[v.Count];
            for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.up;
            mesh.normals = normals;
            mesh.RecalculateBounds();
            return FarmKit.Save(mesh, "Farm_PondSurface_" + Mathf.RoundToInt(radii.x * 10) + "x" + Mathf.RoundToInt(radii.y * 10));
        }
    }
}
