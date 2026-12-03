using AlienDefense.EditorTools.TowerModels;
using UnityEngine;
using static AlienDefense.EditorTools.Level02Farm.FarmKit;

namespace AlienDefense.EditorTools.Level02Farm
{
    /// <summary>Procedural small farm animals for FarmCritter: a root (moved by the behaviour), a Body pivot that bobs /
    /// pitches / rolls, and for chickens two wing pivots that flap. Forward = +Z, feet on y = 0.</summary>
    public static partial class FarmModels
    {
        public sealed class CritterRig
        {
            public GameObject Root;
            public Transform Body;
            public Transform[] Wings = new Transform[0];
            public Renderer Visibility;
        }

        public static CritterRig Pig(Transform parent, string name, int variant)
        {
            Color skin = variant % 3 == 2 ? Hex(0xD9B39A) : Pink;
            Color dark = variant % 3 == 2 ? Hex(0xB08A72) : PinkDark;
            string key = "Farm_Pig_" + (variant % 3 == 2 ? "Tan" : "Pink");
            Mesh mesh = MeshCache(key, () =>
            {
                var pm = new ProcMesh();
                // body is authored relative to a pivot on the ground under the hips (z = 0) so a pitch lowers the snout
                using (pm.At(new Vector3(0f, 0.55f, 0.4f), Vector3.zero, new Vector3(0.85f, 0.78f, 1.35f))) pm.Sphere(C(skin), 0.5f, 12, 8);
                using (pm.At(new Vector3(0f, 0.62f, 1.02f), Vector3.zero, new Vector3(1f, 0.95f, 1f))) pm.Sphere(C(skin), 0.3f, 10, 7);
                using (pm.At(new Vector3(0f, 0.56f, 1.22f), new Vector3(90f, 0f, 0f))) pm.Cylinder(C(dark), 0.13f, 0.12f, 0.16f, 10);
                foreach (float s in new[] { -1f, 1f })
                {
                    using (pm.At(new Vector3(s * 0.05f, 0.58f, 1.385f))) pm.Sphere(C(Black), 0.025f, 5, 3);
                    using (pm.At(new Vector3(s * 0.13f, 0.72f, 1.27f))) pm.Sphere(C(Black), 0.035f, 6, 4);
                    using (pm.At(new Vector3(s * 0.17f, 0.88f, 0.98f), new Vector3(-30f, s * 20f, s * -35f))) pm.Box(C(dark), new Vector3(0.16f, 0.03f, 0.2f));
                    foreach (float z in new[] { 0.05f, 0.75f })
                    {
                        using (pm.At(new Vector3(s * 0.22f, 0f, z))) pm.Cylinder(C(dark), 0.075f, 0.08f, 0.32f, 6);
                    }
                }

                using (pm.At(new Vector3(0f, 0.68f, -0.28f), new Vector3(0f, 90f, 30f))) pm.Torus(C(dark), 0.06f, 0.018f, 8, 4);
                // muddy patches
                using (pm.At(new Vector3(0.22f, 0.42f, 0.2f), Vector3.zero, new Vector3(0.6f, 0.5f, 1f))) pm.Sphere(C(WetSoil), 0.2f, 6, 4);
                using (pm.At(new Vector3(-0.2f, 0.36f, 0.6f), Vector3.zero, new Vector3(0.6f, 0.4f, 1f))) pm.Sphere(C(WetSoil), 0.16f, 6, 4);
                return pm;
            });

            var rig = new CritterRig { Root = new GameObject(name) };
            rig.Root.transform.SetParent(parent, false);
            var body = new GameObject("Body").transform;
            body.SetParent(rig.Root.transform, false);
            body.localPosition = new Vector3(0f, 0f, -0.4f);
            var part = Part("Mesh", body, mesh, Vector3.zero, Quaternion.identity);
            rig.Body = body;
            rig.Visibility = part.GetComponent<Renderer>();
            return rig;
        }

        public static CritterRig Chicken(Transform parent, string name, int variant)
        {
            Color feather = variant % 3 == 0 ? Hex(0xA0623A) : White;
            Color featherDark = variant % 3 == 0 ? Hex(0x7A4528) : Hex(0xCFC8B8);
            string tag = variant % 3 == 0 ? "Brown" : "White";
            Mesh bodyMesh = MeshCache("Farm_Chicken_" + tag, () =>
            {
                var pm = new ProcMesh();
                using (pm.At(new Vector3(0f, 0.27f, 0f), Vector3.zero, new Vector3(0.85f, 0.85f, 1.2f))) pm.Sphere(C(feather), 0.16f, 9, 6);
                using (pm.At(new Vector3(0f, 0.44f, 0.13f))) pm.Sphere(C(feather), 0.085f, 8, 5);
                using (pm.At(new Vector3(0f, 0.53f, 0.13f))) pm.Box(C(Tomato), new Vector3(0.025f, 0.06f, 0.1f));
                using (pm.At(new Vector3(0f, 0.43f, 0.2f), new Vector3(90f, 0f, 0f))) pm.Cylinder(C(Sunflower), 0.03f, 0.0f, 0.07f, 4);
                using (pm.At(new Vector3(0f, 0.38f, 0.2f))) pm.Sphere(C(Tomato), 0.022f, 5, 3);
                foreach (float s in new[] { -1f, 1f })
                {
                    using (pm.At(new Vector3(s * 0.055f, 0.46f, 0.18f))) pm.Sphere(C(Black), 0.014f, 4, 3);
                    using (pm.At(new Vector3(s * 0.05f, 0f, 0.0f))) pm.Cylinder(C(Sunflower), 0.012f, 0.012f, 0.16f, 4);
                    using (pm.At(new Vector3(s * 0.05f, 0.005f, 0.03f))) pm.Box(C(Sunflower), new Vector3(0.05f, 0.01f, 0.07f));
                }

                using (pm.At(new Vector3(0f, 0.36f, -0.18f), new Vector3(-50f, 0f, 0f))) pm.Box(C(featherDark), new Vector3(0.05f, 0.18f, 0.1f));
                return pm;
            });
            Mesh wingMesh = MeshCache("Farm_ChickenWing_" + tag, () =>
            {
                var pm = new ProcMesh();
                using (pm.At(new Vector3(0f, -0.07f, -0.02f), Vector3.zero, new Vector3(0.25f, 0.6f, 1.1f))) pm.Sphere(C(featherDark), 0.14f, 6, 4);
                return pm;
            });

            var rig = new CritterRig { Root = new GameObject(name) };
            rig.Root.transform.SetParent(parent, false);
            var body = new GameObject("Body").transform;
            body.SetParent(rig.Root.transform, false);
            var part = Part("Mesh", body, bodyMesh, Vector3.zero, Quaternion.identity);
            var wings = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? 1f : -1f;
                var pivot = new GameObject(i == 0 ? "WingR" : "WingL").transform;
                pivot.SetParent(body, false);
                pivot.localPosition = new Vector3(s * 0.12f, 0.33f, 0f);
                Part("Mesh", pivot, wingMesh, Vector3.zero, Quaternion.identity);
                wings[i] = pivot;
            }

            rig.Body = body;
            rig.Wings = wings;
            rig.Visibility = part.GetComponent<Renderer>();
            return rig;
        }

        private static readonly System.Collections.Generic.Dictionary<string, Mesh> SharedMeshes = new System.Collections.Generic.Dictionary<string, Mesh>();

        /// <summary>Bake a mesh once per builder run (every pig of a colour shares one mesh asset).</summary>
        public static Mesh MeshCache(string key, System.Func<ProcMesh> build)
        {
            if (SharedMeshes.TryGetValue(key, out Mesh m) && m != null) return m;
            m = BakeSave(build(), key);
            SharedMeshes[key] = m;
            return m;
        }
    }
}
