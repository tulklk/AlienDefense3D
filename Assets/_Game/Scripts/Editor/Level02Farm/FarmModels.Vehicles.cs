using System.Collections.Generic;
using AlienDefense.EditorTools.TowerModels;
using UnityEngine;
using static AlienDefense.EditorTools.Level02Farm.FarmKit;

namespace AlienDefense.EditorTools.Level02Farm
{
    /// <summary>Procedural farm vehicles for Level 02 (low-poly cartoon). Every vehicle: root pivot on the ground
    /// between the axles, +Z forward, body as one baked vertex-coloured mesh, each wheel a separate child whose local
    /// X axis is the axle (FarmMachineRoute spins it), working parts (harvester reel, sprinkler head) as separate
    /// children for AmbientSpinner.</summary>
    public static partial class FarmModels
    {
        public sealed class VehicleRig
        {
            public GameObject Root;
            public Renderer Body;
            public readonly List<Transform> Wheels = new List<Transform>();
            public readonly List<float> Radii = new List<float>();
            public readonly List<Transform> Spinners = new List<Transform>();
            public Transform Hitch;
        }

        private static readonly Dictionary<string, Mesh> WheelCache = new Dictionary<string, Mesh>();

        public static void ClearCaches()
        {
            WheelCache.Clear();
            CropCache.Clear();
            SharedMeshes.Clear();
        }

        /// <summary>Tyre + coloured rim + hub, axle along local X, pivot at the hub.</summary>
        private static Mesh WheelMesh(float r, float w, Color rim)
        {
            string key = "Farm_Wheel_" + Mathf.RoundToInt(r * 100) + "_" + Mathf.RoundToInt(w * 100) + "_" + ColorUtility.ToHtmlStringRGB(rim);
            if (WheelCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;
            var pm = new ProcMesh();
            using (pm.At(new Vector3(-w * 0.5f, 0f, 0f), new Vector3(0f, 0f, -90f)))
            {
                pm.Cylinder(C(Tyre), r, r, w, 14);
                // tread blocks
                for (int k = 0; k < 10; k++)
                {
                    float a = k * 36f;
                    using (pm.At(new Vector3(0f, w * 0.5f, 0f), new Vector3(0f, a, 0f)))
                    using (pm.At(new Vector3(r, 0f, 0f), new Vector3(0f, 0f, 0f)))
                    {
                        pm.Box(C(Tyre), new Vector3(0.08f, w * 0.9f, 0.16f * r));
                    }
                }
            }

            using (pm.At(new Vector3(w * 0.5f + 0.005f, 0f, 0f), new Vector3(0f, 0f, -90f)))
            {
                pm.Cylinder(C(rim), r * 0.62f, r * 0.55f, 0.04f, 12);
            }

            using (pm.At(new Vector3(-w * 0.5f - 0.045f, 0f, 0f), new Vector3(0f, 0f, -90f)))
            {
                pm.Cylinder(C(rim), r * 0.55f, r * 0.62f, 0.04f, 12);
            }

            using (pm.At(new Vector3(w * 0.5f + 0.04f, 0f, 0f), new Vector3(0f, 0f, -90f)))
            {
                pm.Cylinder(C(MetalDark), r * 0.18f, r * 0.12f, 0.08f, 8);
            }

            Mesh m = BakeSave(pm, key);
            WheelCache[key] = m;
            return m;
        }

        private static void AddWheel(VehicleRig rig, float r, float w, Color rim, Vector3 pos, bool left)
        {
            Mesh mesh = WheelMesh(r, w, rim);
            GameObject go = Part("Wheel", rig.Root.transform, mesh, pos, left ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity);
            rig.Wheels.Add(go.transform);
            rig.Radii.Add(left ? -r : r); // left wheels are turned 180 deg (rim outward): negative radius spins them the right way
        }

        private static VehicleRig NewRig(string name, Transform parent)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            return new VehicleRig { Root = root };
        }

        private static void Lights(ProcMesh pm, float x, float y, float z, float r = 0.11f)
        {
            foreach (float s in new[] { -1f, 1f })
            {
                using (pm.At(new Vector3(s * x, y, z), Vector3.zero, new Vector3(1f, 1f, 0.6f)))
                {
                    pm.Sphere(C(Lamp), r, 8, 6);
                }
            }
        }

        // ------------------------------------------------------------------ 01 tractor

        public static VehicleRig Tractor(Transform parent, string name, Color body, Color bodyDark)
        {
            VehicleRig rig = NewRig(name, parent);
            var pm = new ProcMesh();
            // chassis + engine hood with a rounded nose
            using (pm.At(new Vector3(0f, 0.95f, 0.15f))) pm.Box(C(MetalDark), new Vector3(0.8f, 0.35f, 3.2f));
            using (pm.At(new Vector3(0f, 1.25f, 1.0f))) pm.Box(C(body), new Vector3(0.95f, 0.75f, 1.55f));
            using (pm.At(new Vector3(0f, 1.25f, 1.78f), new Vector3(0f, 0f, 90f))) pm.Cylinder(C(body), 0.375f, 0.375f, 0.001f, 12);
            using (pm.At(new Vector3(0f, 1.18f, 1.79f))) pm.Box(C(MetalDark), new Vector3(0.62f, 0.5f, 0.06f)); // grille
            for (int k = 0; k < 4; k++)
            {
                using (pm.At(new Vector3(0f, 0.98f + k * 0.12f, 1.83f))) pm.Box(C(Metal), new Vector3(0.58f, 0.03f, 0.03f));
            }

            Lights(pm, 0.34f, 1.42f, 1.8f);
            // hood stripes (decal)
            foreach (float s in new[] { -1f, 1f })
            {
                using (pm.At(new Vector3(s * 0.48f, 1.32f, 1.0f))) pm.Box(C(Lamp), new Vector3(0.02f, 0.08f, 1.3f));
            }

            // rear body, fenders over the big wheels, step
            using (pm.At(new Vector3(0f, 1.15f, -0.85f))) pm.Box(C(bodyDark), new Vector3(1.05f, 0.55f, 1.4f));
            foreach (float s in new[] { -1f, 1f })
            {
                using (pm.At(new Vector3(s * 0.85f, 1.72f, -0.9f))) pm.Box(C(body), new Vector3(0.6f, 0.1f, 1.55f));
                using (pm.At(new Vector3(s * 0.85f, 1.62f, -0.16f), new Vector3(35f, 0f, 0f))) pm.Box(C(body), new Vector3(0.6f, 0.08f, 0.32f));
                using (pm.At(new Vector3(s * 0.85f, 1.62f, -1.64f), new Vector3(-35f, 0f, 0f))) pm.Box(C(body), new Vector3(0.6f, 0.08f, 0.32f));
            }

            // cabin: posts, roof, glass
            foreach (float sx in new[] { -1f, 1f })
            {
                foreach (float z in new[] { -1.5f, -0.35f })
                {
                    using (pm.At(new Vector3(sx * 0.55f, 1.4f, z))) pm.Cylinder(C(MetalDark), 0.04f, 0.04f, 1.3f, 6);
                }
            }

            using (pm.At(new Vector3(0f, 2.75f, -0.92f))) pm.Box(C(body), new Vector3(1.35f, 0.12f, 1.5f));
            using (pm.At(new Vector3(0f, 2.15f, -0.34f))) pm.Box(C(Glass), new Vector3(1.05f, 1.05f, 0.03f));
            using (pm.At(new Vector3(0f, 2.15f, -1.5f))) pm.Box(C(Glass), new Vector3(1.05f, 1.05f, 0.03f));
            // seat, steering wheel, exhaust, hitch
            using (pm.At(new Vector3(0f, 1.6f, -1.05f))) pm.Box(C(Black), new Vector3(0.5f, 0.12f, 0.45f));
            using (pm.At(new Vector3(0f, 1.85f, -1.3f))) pm.Box(C(Black), new Vector3(0.5f, 0.5f, 0.1f));
            using (pm.At(new Vector3(0f, 2.0f, -0.55f), new Vector3(-55f, 0f, 0f))) pm.Torus(C(Black), 0.17f, 0.025f, 12, 4);
            using (pm.At(new Vector3(0f, 1.7f, -0.6f), new Vector3(35f, 0f, 0f))) pm.Cylinder(C(MetalDark), 0.025f, 0.025f, 0.35f, 5);
            using (pm.At(new Vector3(0.32f, 1.55f, 1.45f))) pm.Cylinder(C(MetalDark), 0.06f, 0.06f, 1.1f, 8);
            using (pm.At(new Vector3(0.32f, 2.66f, 1.45f))) pm.Cylinder(C(MetalDark), 0.08f, 0.07f, 0.1f, 8);
            using (pm.At(new Vector3(0f, 0.75f, -1.75f))) pm.Box(C(MetalDark), new Vector3(0.3f, 0.12f, 0.5f));
            var body1 = Part("Body", rig.Root.transform, BakeSave(pm, "Farm_" + name + "_Body"), Vector3.zero, Quaternion.identity);
            rig.Body = body1.GetComponent<Renderer>();

            AddWheel(rig, 0.8f, 0.48f, Rim, new Vector3(0.86f, 0.8f, -0.9f), false);
            AddWheel(rig, 0.8f, 0.48f, Rim, new Vector3(-0.86f, 0.8f, -0.9f), true);
            AddWheel(rig, 0.45f, 0.28f, Rim, new Vector3(0.74f, 0.45f, 1.3f), false);
            AddWheel(rig, 0.45f, 0.28f, Rim, new Vector3(-0.74f, 0.45f, 1.3f), true);
            var hitch = new GameObject("Hitch");
            hitch.transform.SetParent(rig.Root.transform, false);
            hitch.transform.localPosition = new Vector3(0f, 0f, -2.0f);
            rig.Hitch = hitch.transform;
            return rig;
        }

        // ------------------------------------------------------------------ 05 plough

        public static GameObject Plough(Transform parent)
        {
            var pm = new ProcMesh();
            using (pm.At(new Vector3(0f, 0.75f, -0.15f))) pm.Box(C(MetalDark), new Vector3(0.2f, 0.12f, 0.6f)); // drawbar
            using (pm.At(new Vector3(0f, 0.7f, -0.6f))) pm.Box(C(Rust), new Vector3(2.2f, 0.16f, 0.2f)); // cross beam
            using (pm.At(new Vector3(0f, 0.55f, -1.25f), new Vector3(0f, 0f, 0f))) pm.Box(C(Rust), new Vector3(0.18f, 0.12f, 1.4f));
            for (int k = 0; k < 4; k++)
            {
                float x = -0.8f + k * 0.53f;
                float z = -0.75f - k * 0.18f;
                using (pm.At(new Vector3(x, 0.45f, z), new Vector3(0f, 25f, 0f)))
                {
                    pm.Box(C(MetalDark), new Vector3(0.08f, 0.5f, 0.08f));
                    using (pm.At(new Vector3(0.06f, -0.22f, 0.08f), new Vector3(0f, 0f, -35f))) pm.Box(C(Metal), new Vector3(0.36f, 0.06f, 0.32f)); // share
                    using (pm.At(new Vector3(0.12f, -0.06f, -0.05f), new Vector3(10f, 0f, -55f))) pm.Box(C(Rust), new Vector3(0.36f, 0.04f, 0.42f)); // mouldboard
                }
            }

            foreach (float s in new[] { -1f, 1f })
            {
                using (pm.At(new Vector3(s * 1.05f, 0.25f, -0.62f), new Vector3(0f, 0f, -90f))) pm.Cylinder(C(Tyre), 0.25f, 0.25f, 0.14f, 10);
            }

            return Part("Plough", parent, BakeSave(pm, "Farm_Plough"), Vector3.zero, Quaternion.identity);
        }

        // ------------------------------------------------------------------ 02 combine harvester

        public static VehicleRig Harvester(Transform parent, string name)
        {
            VehicleRig rig = NewRig(name, parent);
            Color yellow = HarvesterYellow, dark = Hex(0xB98A26);
            var pm = new ProcMesh();
            using (pm.At(new Vector3(0f, 2.0f, -0.6f))) pm.Box(C(yellow), new Vector3(2.3f, 1.9f, 4.4f));
            using (pm.At(new Vector3(0f, 1.0f, -0.6f))) pm.Box(C(MetalDark), new Vector3(1.6f, 0.4f, 4.6f));
            using (pm.At(new Vector3(0f, 3.25f, -1.4f))) pm.Box(C(dark), new Vector3(2.0f, 0.75f, 2.2f)); // grain tank
            using (pm.At(new Vector3(0f, 3.66f, -1.4f))) pm.Box(C(Wheat), new Vector3(1.8f, 0.08f, 2.0f)); // grain heap
            for (int k = 0; k < 3; k++)
            {
                using (pm.At(new Vector3(-1.16f, 1.6f + k * 0.45f, -0.6f))) pm.Box(C(dark), new Vector3(0.04f, 0.06f, 4.2f));
            }

            // unloading auger along the left side, folded back
            using (pm.At(new Vector3(-1.25f, 3.2f, -2.6f), new Vector3(-80f, 0f, 0f))) pm.Cylinder(C(yellow), 0.16f, 0.16f, 3.2f, 8);
            using (pm.At(new Vector3(-1.25f, 2.6f, -2.75f))) pm.Cylinder(C(yellow), 0.18f, 0.18f, 0.7f, 8);
            // cabin
            using (pm.At(new Vector3(0f, 3.05f, 1.15f))) pm.Box(C(Glass), new Vector3(1.4f, 1.15f, 1.2f));
            using (pm.At(new Vector3(0f, 3.7f, 1.15f))) pm.Box(C(yellow), new Vector3(1.55f, 0.15f, 1.35f));
            foreach (float sx in new[] { -1f, 1f })
            {
                foreach (float z in new[] { 0.55f, 1.75f })
                {
                    using (pm.At(new Vector3(sx * 0.7f, 2.45f, z))) pm.Cylinder(C(MetalDark), 0.04f, 0.04f, 1.2f, 6);
                }
            }

            Lights(pm, 0.55f, 3.62f, 1.82f, 0.09f);
            // ladder + exhaust + rear grill
            for (int k = 0; k < 5; k++)
            {
                using (pm.At(new Vector3(0.95f, 1.3f + k * 0.32f, 1.3f))) pm.Box(C(MetalDark), new Vector3(0.3f, 0.03f, 0.04f));
            }

            using (pm.At(new Vector3(0.7f, 3.0f, -2.3f))) pm.Cylinder(C(MetalDark), 0.07f, 0.07f, 1.1f, 8);
            using (pm.At(new Vector3(0f, 1.9f, -2.82f))) pm.Box(C(MetalDark), new Vector3(1.6f, 1.1f, 0.05f));
            // feeder house + header (cutting table)
            using (pm.At(new Vector3(0f, 1.15f, 1.7f), new Vector3(20f, 0f, 0f))) pm.Box(C(dark), new Vector3(1.2f, 0.7f, 1.3f));
            using (pm.At(new Vector3(0f, 0.55f, 2.55f))) pm.Box(C(BarnRed), new Vector3(4.6f, 0.35f, 1.1f));
            using (pm.At(new Vector3(0f, 0.85f, 2.1f))) pm.Box(C(BarnRed), new Vector3(4.6f, 0.5f, 0.12f));
            using (pm.At(new Vector3(0f, 0.42f, 3.12f))) pm.Box(C(Metal), new Vector3(4.6f, 0.06f, 0.1f)); // cutter bar
            for (int k = 0; k < 15; k++)
            {
                using (pm.At(new Vector3(-2.2f + k * 0.314f, 0.42f, 3.22f), new Vector3(90f, 0f, 0f))) pm.Cylinder(C(Metal), 0.04f, 0f, 0.16f, 4);
            }

            foreach (float s in new[] { -1f, 1f })
            {
                using (pm.At(new Vector3(s * 2.33f, 0.6f, 2.6f), new Vector3(90f, 0f, 0f))) pm.Cylinder(C(yellow), 0.2f, 0.02f, 1.0f, 6); // crop dividers
                using (pm.At(new Vector3(s * 2.3f, 1.25f, 2.4f), new Vector3(-60f, 0f, 0f))) pm.Box(C(MetalDark), new Vector3(0.06f, 0.06f, 0.9f)); // reel arms
            }

            var body = Part("Body", rig.Root.transform, BakeSave(pm, "Farm_" + name + "_Body"), Vector3.zero, Quaternion.identity);
            rig.Body = body.GetComponent<Renderer>();

            // rotating reel (spins around its local X)
            var reel = new ProcMesh();
            using (reel.At(new Vector3(-2.2f, 0f, 0f), new Vector3(0f, 0f, -90f))) reel.Cylinder(C(MetalDark), 0.06f, 0.06f, 4.4f, 6);
            for (int k = 0; k < 6; k++)
            {
                float a = k * 60f;
                using (reel.At(Vector3.zero, new Vector3(a, 0f, 0f)))
                {
                    using (reel.At(new Vector3(0f, 0.55f, 0f))) reel.Box(C(Rim), new Vector3(4.3f, 0.06f, 0.06f));
                    for (int j = 0; j < 4; j++)
                    {
                        using (reel.At(new Vector3(-1.8f + j * 1.2f, 0.28f, 0f))) reel.Box(C(MetalDark), new Vector3(0.03f, 0.55f, 0.03f));
                    }
                }
            }

            GameObject reelGo = Part("Reel", rig.Root.transform, BakeSave(reel, "Farm_HarvesterReel"), new Vector3(0f, 1.25f, 2.85f), Quaternion.identity);
            rig.Spinners.Add(reelGo.transform);

            AddWheel(rig, 0.9f, 0.55f, Rim, new Vector3(1.25f, 0.9f, 0.6f), false);
            AddWheel(rig, 0.9f, 0.55f, Rim, new Vector3(-1.25f, 0.9f, 0.6f), true);
            AddWheel(rig, 0.55f, 0.32f, Rim, new Vector3(1.05f, 0.55f, -2.3f), false);
            AddWheel(rig, 0.55f, 0.32f, Rim, new Vector3(-1.05f, 0.55f, -2.3f), true);
            return rig;
        }

        // ------------------------------------------------------------------ 03 farm transport truck

        public static VehicleRig Truck(Transform parent, string name)
        {
            VehicleRig rig = NewRig(name, parent);
            Color cab = TruckBlue, cabDark = Hex(0x2D5486);
            var pm = new ProcMesh();
            using (pm.At(new Vector3(0f, 0.75f, 0f))) pm.Box(C(MetalDark), new Vector3(1.5f, 0.3f, 5.0f)); // frame
            using (pm.At(new Vector3(0f, 1.3f, 1.65f))) pm.Box(C(cab), new Vector3(1.9f, 1.1f, 1.5f));
            using (pm.At(new Vector3(0f, 2.05f, 1.55f))) pm.Box(C(cab), new Vector3(1.85f, 0.5f, 1.15f));
            using (pm.At(new Vector3(0f, 2.05f, 2.14f))) pm.Box(C(Glass), new Vector3(1.6f, 0.4f, 0.03f));
            foreach (float s in new[] { -1f, 1f })
            {
                using (pm.At(new Vector3(s * 0.93f, 2.05f, 1.5f))) pm.Box(C(Glass), new Vector3(0.03f, 0.38f, 0.8f));
                using (pm.At(new Vector3(s * 0.95f, 0.95f, 2.0f))) pm.Box(C(cabDark), new Vector3(0.2f, 0.12f, 0.8f)); // fender
                using (pm.At(new Vector3(s * 0.98f, 0.95f, -1.35f))) pm.Box(C(cabDark), new Vector3(0.22f, 0.12f, 1.2f));
            }

            using (pm.At(new Vector3(0f, 1.15f, 2.42f))) pm.Box(C(MetalDark), new Vector3(1.4f, 0.55f, 0.06f));
            using (pm.At(new Vector3(0f, 0.85f, 2.46f))) pm.Box(C(Metal), new Vector3(1.9f, 0.16f, 0.1f)); // bumper
            Lights(pm, 0.72f, 1.3f, 2.45f, 0.1f);
            // bed with plank sides
            using (pm.At(new Vector3(0f, 1.0f, -0.95f))) pm.Box(C(WoodDark), new Vector3(1.95f, 0.14f, 3.2f));
            foreach (float s in new[] { -1f, 1f })
            {
                for (int k = 0; k < 3; k++)
                {
                    using (pm.At(new Vector3(s * 0.95f, 1.2f + k * 0.18f, -0.95f))) pm.Box(C(Wood), new Vector3(0.06f, 0.12f, 3.2f));
                }
            }

            for (int k = 0; k < 3; k++)
            {
                using (pm.At(new Vector3(0f, 1.2f + k * 0.18f, -2.52f))) pm.Box(C(Wood), new Vector3(1.95f, 0.12f, 0.06f));
            }

            // cargo: crates of veg + grain sacks
            Crate(pm, new Vector3(-0.45f, 1.07f, -0.2f), 0f, Cabbage);
            Crate(pm, new Vector3(0.45f, 1.07f, -0.2f), 8f, Tomato);
            Crate(pm, new Vector3(-0.45f, 1.07f, -0.9f), -6f, Carrot);
            Crate(pm, new Vector3(0.0f, 1.55f, -0.55f), 12f, Pumpkin);
            Sack(pm, new Vector3(0.45f, 1.07f, -1.0f), 20f);
            Sack(pm, new Vector3(-0.35f, 1.07f, -1.7f), -15f);
            Sack(pm, new Vector3(0.4f, 1.07f, -1.8f), 70f);
            var body = Part("Body", rig.Root.transform, BakeSave(pm, "Farm_" + name + "_Body"), Vector3.zero, Quaternion.identity);
            rig.Body = body.GetComponent<Renderer>();
            AddWheel(rig, 0.48f, 0.3f, White, new Vector3(0.9f, 0.48f, 1.75f), false);
            AddWheel(rig, 0.48f, 0.3f, White, new Vector3(-0.9f, 0.48f, 1.75f), true);
            AddWheel(rig, 0.48f, 0.34f, White, new Vector3(0.9f, 0.48f, -1.35f), false);
            AddWheel(rig, 0.48f, 0.34f, White, new Vector3(-0.9f, 0.48f, -1.35f), true);
            return rig;
        }

        // ------------------------------------------------------------------ 04 hay trailer

        public static VehicleRig HayTrailer(Transform parent, string name)
        {
            VehicleRig rig = NewRig(name, parent);
            var pm = new ProcMesh();
            using (pm.At(new Vector3(0f, 0.85f, 0f))) pm.Box(C(WoodDark), new Vector3(2.0f, 0.16f, 3.2f));
            using (pm.At(new Vector3(0f, 0.7f, 0f))) pm.Box(C(MetalDark), new Vector3(0.3f, 0.16f, 3.0f));
            foreach (float s in new[] { -1f, 1f })
            {
                for (int k = 0; k < 5; k++)
                {
                    using (pm.At(new Vector3(s * 0.97f, 1.25f, -1.5f + k * 0.75f))) pm.Box(C(Wood), new Vector3(0.07f, 0.8f, 0.07f));
                }

                using (pm.At(new Vector3(s * 0.97f, 1.55f, 0f))) pm.Box(C(Wood), new Vector3(0.06f, 0.1f, 3.2f));
                using (pm.At(new Vector3(s * 0.97f, 1.1f, 0f))) pm.Box(C(Wood), new Vector3(0.06f, 0.1f, 3.2f));
            }

            using (pm.At(new Vector3(0f, 0.75f, 2.1f))) pm.Box(C(MetalDark), new Vector3(0.12f, 0.1f, 1.2f)); // tongue
            using (pm.At(new Vector3(0f, 0.75f, 2.72f))) pm.Torus(C(MetalDark), 0.08f, 0.02f, 8, 4);
            for (int layer = 0; layer < 2; layer++)
            {
                for (int k = 0; k < 3; k++)
                {
                    for (int j = 0; j < 2; j++)
                    {
                        if (layer == 1 && k == 2 && j == 1) continue;
                        HayBale(pm, new Vector3(-0.45f + j * 0.9f, 1.25f + layer * 0.55f, -1.0f + k * 1.0f), (k + j) * 7f - 5f);
                    }
                }
            }

            pm.Tube(C(Rope), new[] { new Vector3(-1.0f, 1.55f, -0.2f), new Vector3(-0.5f, 2.42f, -0.2f), new Vector3(0.5f, 2.42f, -0.2f), new Vector3(1.0f, 1.55f, -0.2f) }, 0.025f, 4);
            var body = Part("Body", rig.Root.transform, BakeSave(pm, "Farm_" + name + "_Body"), Vector3.zero, Quaternion.identity);
            rig.Body = body.GetComponent<Renderer>();
            AddWheel(rig, 0.45f, 0.28f, Rim, new Vector3(1.1f, 0.45f, -0.2f), false);
            AddWheel(rig, 0.45f, 0.28f, Rim, new Vector3(-1.1f, 0.45f, -0.2f), true);
            return rig;
        }

        // ------------------------------------------------------------------ 06 irrigation vehicle

        public static VehicleRig Irrigator(Transform parent, string name)
        {
            VehicleRig rig = NewRig(name, parent);
            var pm = new ProcMesh();
            using (pm.At(new Vector3(0f, 0.7f, 0f))) pm.Box(C(MetalDark), new Vector3(1.2f, 0.25f, 3.6f));
            using (pm.At(new Vector3(0f, 1.2f, 1.25f))) pm.Box(C(TractorGreen), new Vector3(1.4f, 0.8f, 1.0f));
            using (pm.At(new Vector3(0f, 1.85f, 1.15f))) pm.Box(C(Glass), new Vector3(1.2f, 0.5f, 0.8f));
            using (pm.At(new Vector3(0f, 2.15f, 1.15f))) pm.Box(C(TractorGreen), new Vector3(1.4f, 0.1f, 1.0f));
            Lights(pm, 0.5f, 1.3f, 1.76f, 0.09f);
            using (pm.At(new Vector3(0f, 1.45f, -0.6f), new Vector3(90f, 0f, 0f))) pm.Cylinder(C(White), 0.68f, 0.68f, 2.0f, 14); // tank
            foreach (float z in new[] { -1.55f, -0.6f, 0.35f })
            {
                using (pm.At(new Vector3(0f, 1.45f, z), new Vector3(90f, 0f, 0f))) pm.Torus(C(Water), 0.69f, 0.035f, 16, 4);
            }

            using (pm.At(new Vector3(0f, 2.15f, -0.6f))) pm.Cylinder(C(MetalDark), 0.16f, 0.16f, 0.12f, 8);
            using (pm.At(new Vector3(0f, 2.2f, -1.8f))) pm.Cylinder(C(Metal), 0.05f, 0.05f, 0.7f, 6); // riser
            pm.Tube(C(Metal), new[] { new Vector3(0f, 1.0f, -1.65f), new Vector3(0f, 1.6f, -1.85f), new Vector3(0f, 2.2f, -1.8f) }, 0.05f, 6);
            var body = Part("Body", rig.Root.transform, BakeSave(pm, "Farm_" + name + "_Body"), Vector3.zero, Quaternion.identity);
            rig.Body = body.GetComponent<Renderer>();

            var head = new ProcMesh();
            using (head.At(new Vector3(-1.1f, 0f, 0f), new Vector3(0f, 0f, -90f))) head.Cylinder(C(Metal), 0.04f, 0.04f, 2.2f, 6);
            foreach (float s in new[] { -1f, 1f })
            {
                using (head.At(new Vector3(s * 1.1f, 0f, 0f), new Vector3(0f, 0f, s * 30f))) head.Cylinder(C(MetalDark), 0.06f, 0.03f, 0.2f, 6);
                // water fan (stylised spray)
                using (head.At(new Vector3(s * 1.15f, 0.05f, 0f), new Vector3(0f, 0f, -s * 70f), new Vector3(1f, 1f, 0.25f))) head.Cylinder(C(Water), 0.02f, 0.28f, 1.1f, 8, true, false, false);
            }

            GameObject headGo = Part("Sprinkler", rig.Root.transform, BakeSave(head, "Farm_IrrigatorHead"), new Vector3(0f, 2.92f, -1.8f), Quaternion.identity);
            rig.Spinners.Add(headGo.transform);
            AddWheel(rig, 0.5f, 0.3f, Rim, new Vector3(0.8f, 0.5f, 1.15f), false);
            AddWheel(rig, 0.5f, 0.3f, Rim, new Vector3(-0.8f, 0.5f, 1.15f), true);
            AddWheel(rig, 0.55f, 0.32f, Rim, new Vector3(0.8f, 0.55f, -1.1f), false);
            AddWheel(rig, 0.55f, 0.32f, Rim, new Vector3(-0.8f, 0.55f, -1.1f), true);
            return rig;
        }

        // ------------------------------------------------------------------ small shared props (added into a ProcMesh)

        public static void HayBale(ProcMesh pm, Vector3 at, float yaw)
        {
            using (pm.At(at, new Vector3(0f, yaw, 0f)))
            {
                pm.Box(C(Straw), new Vector3(0.85f, 0.5f, 0.95f));
                foreach (float z in new[] { -0.25f, 0.25f })
                {
                    using (pm.At(new Vector3(0f, 0f, z))) pm.Box(C(StrawDark), new Vector3(0.87f, 0.52f, 0.04f));
                }
            }
        }

        public static void RoundBale(ProcMesh pm, Vector3 at, float yaw)
        {
            using (pm.At(at + Vector3.up * 0.65f, new Vector3(0f, yaw, 90f)))
            {
                pm.Cylinder(C(Straw), 0.65f, 0.65f, 1.1f, 12);
                using (pm.At(new Vector3(0f, -0.005f, 0f))) pm.Cylinder(C(StrawDark), 0.45f, 0.45f, 1.12f, 10, true, true, true);
            }
        }

        public static void Crate(ProcMesh pm, Vector3 at, float yaw, Color produce)
        {
            using (pm.At(at + Vector3.up * 0.22f, new Vector3(0f, yaw, 0f)))
            {
                pm.Box(C(WoodLight), new Vector3(0.75f, 0.44f, 0.55f));
                using (pm.At(new Vector3(0f, 0f, 0.28f))) pm.Box(C(Wood), new Vector3(0.76f, 0.08f, 0.02f));
                using (pm.At(new Vector3(0f, 0f, -0.28f))) pm.Box(C(Wood), new Vector3(0.76f, 0.08f, 0.02f));
                for (int k = 0; k < 6; k++)
                {
                    using (pm.At(new Vector3(-0.22f + (k % 3) * 0.22f, 0.24f, -0.12f + (k / 3) * 0.24f))) pm.Sphere(C(produce), 0.12f, 6, 4);
                }
            }
        }

        public static void Sack(ProcMesh pm, Vector3 at, float yaw)
        {
            using (pm.At(at + Vector3.up * 0.25f, new Vector3(0f, yaw, 0f), new Vector3(0.8f, 1f, 0.55f)))
            {
                pm.Sphere(C(Burlap), 0.33f, 8, 6);
                using (pm.At(new Vector3(0f, 0.3f, 0f))) pm.Cylinder(C(Burlap), 0.12f, 0.08f, 0.16f, 6);
                using (pm.At(new Vector3(0f, 0.31f, 0f))) pm.Torus(C(Rope), 0.12f, 0.025f, 8, 4);
            }
        }

        private static readonly Color Rope = Hex(0xB28B57);
    }
}
