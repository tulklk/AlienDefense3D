using System.Collections.Generic;
using AlienDefense.EditorTools.TowerModels;
using AlienDefense.Player.Saucers;
using UnityEngine;

namespace AlienDefense.EditorTools.Saucers
{
    /// <summary>Galactic Saucer hull assemblies 01-05. Model units, origin = hull centre, +Y up, +Z = flight direction
    /// (the pilot faces +Z). See SaucerKit for the shared conventions.</summary>
    public static partial class SaucerModels
    {
        public sealed class Hull
        {
            public GameObject Root;
            public readonly List<SaucerPartAnimator.Part> Parts = new List<SaucerPartAnimator.Part>();
            public int Triangles;
        }

        private static ProcMesh P() => new ProcMesh();

        private static Hull Begin(SaucerKit k, string name)
        {
            k.TriangleCount = 0;
            return new Hull { Root = k.Root(name) };
        }

        private static Hull End(SaucerKit k, Hull h)
        {
            h.Root.AddComponent<SaucerPartAnimator>().EditorSetup(h.Parts.ToArray());
            h.Triangles = k.TriangleCount;
            return h;
        }

        // ------------------------------------------------------------------ 01 Galactic Scout (overlay on the original hull)

        /// <summary>The default saucer keeps the original hull (SaucerDefinition.KeepBaseHull); this overlay adds the
        /// upgrade: twelve white sequential status lights on the upper rim and soft green propulsion motes.</summary>
        public static Hull GalacticScout(SaucerKit k)
        {
            Hull h = Begin(k, "Saucer_001_GalacticScout");
            Transform lights = k.Node(h.Root.transform, "StatusLights", Vector3.zero);
            Material white = k.Glow("ScoutStatus", new Color(1.6f, 1.7f, 1.8f), 0.55f, 0.9f);
            for (int i = 0; i < 12; i++)
            {
                ProcMesh pm = P();
                pm.Sphere(white, 0.0085f, 8, 6);
                Transform t = k.Part(lights, "Light" + i, pm, SaucerKit.Polar(0.318f, i * 30f + 15f, -0.214f), default, "Saucer_001_StatusLight");
                h.Parts.Add(SaucerKit.Pulse(t, 0.45f, 0.5f, -i / 12f));
            }

            k.Particles(h.Root.transform, "FX_Propulsion", k.ParticleGlow, new Vector3(0f, -0.4f, 0f), new Vector3(90f, 0f, 0f),
                new Color(0.4f, 1f, 0.55f, 0.8f), new Color(0.6f, 1f, 0.9f, 0.6f), 10f, 16, new Vector2(0.6f, 1.0f), new Vector2(0.05f, 0.12f),
                new Vector2(0.025f, 0.05f), ParticleSystemShapeType.Circle, 0.08f);
            return End(k, h);
        }

        // ------------------------------------------------------------------ 02 Nova Defender (COMMON)

        /// <summary>Reinforced defensive disc: red armour over a silver core, a thick gold-trimmed armour belt, six
        /// bolted armour modules with orange reactor cores and moving vent louvres, orange propulsion ring.</summary>
        public static Hull NovaDefender(SaucerKit k)
        {
            Hull h = Begin(k, "Saucer_002_NovaDefender");
            Material red = k.Lit("NovaRed", new Color(0.78f, 0.12f, 0.1f), 0.45f, 0.62f, new Vector2(12f, 2f));
            Material silver = k.Lit("NovaSilver", new Color(0.78f, 0.8f, 0.84f), 0.85f, 0.7f);
            Material gold = k.Lit("NovaGold", new Color(1f, 0.74f, 0.32f), 0.95f, 0.75f, default, false);
            Material dark = k.Lit("NovaDark", new Color(0.12f, 0.13f, 0.16f), 0.6f, 0.45f);
            Material core = k.Glow("NovaCore", new Color(2.4f, 1.0f, 0.2f), 0.35f, 1.4f);
            Material ring = k.Glow("NovaThruster", new Color(2.0f, 0.9f, 0.3f), 0.3f, 0.8f, true);

            ProcMesh body = P();
            SaucerKit.Sharp(body, silver, new[]
            {
                new Vector2(0f, -0.335f), new Vector2(0.1f, -0.335f), new Vector2(0.16f, -0.315f), new Vector2(0.3f, -0.26f),
                new Vector2(0.355f, -0.235f),
            }, 48);
            SaucerKit.Sharp(body, red, new[]
            {
                new Vector2(0.355f, -0.235f), new Vector2(0.372f, -0.222f), new Vector2(0.374f, -0.19f), new Vector2(0.36f, -0.176f),
                new Vector2(0.3f, -0.168f), new Vector2(0.22f, -0.158f), new Vector2(0.178f, -0.163f),
            }, 48);
            using (body.At(new Vector3(0f, -0.205f, 0f))) body.Torus(gold, 0.375f, 0.011f, 56, 8);
            using (body.At(new Vector3(0f, -0.172f, 0f))) body.Torus(gold, 0.3f, 0.005f, 48, 6);
            SaucerKit.Collar(body, silver, dark);
            k.Part(h.Root.transform, "Body", body);

            Transform modules = k.Node(h.Root.transform, "ArmorModules", Vector3.zero);
            SaucerKit.Around(6, 30f, (a, q) =>
            {
                Transform m = k.Node(modules, "Module" + Mathf.RoundToInt(a), SaucerKit.Polar(0.33f, a, -0.2f), new Vector3(0f, 90f - a, 0f));
                ProcMesh pm = P();
                using (pm.At(Vector3.zero, new Vector3(-6f, 0f, 0f))) pm.BevelBox(red, new Vector3(0.11f, 0.07f, 0.1f), 0.014f);
                using (pm.At(new Vector3(0f, 0.037f, -0.005f))) pm.BevelBox(silver, new Vector3(0.08f, 0.012f, 0.07f), 0.004f);
                using (pm.At(new Vector3(0f, 0f, 0.052f), new Vector3(90f, 0f, 0f))) pm.Cylinder(gold, 0.026f, 0.022f, 0.012f, 16);
                using (pm.At(new Vector3(0f, 0f, 0.062f))) pm.Sphere(core, 0.016f, 12, 8);
                foreach (float x in new[] { -0.044f, 0.044f })
                    using (pm.At(new Vector3(x, 0.02f, 0.045f))) pm.Cylinder(dark, 0.006f, 0.006f, 0.008f, 8);
                k.Part(m, "Shell", pm, default, default, "Saucer_002_ModuleShell");
                ProcMesh vent = P();
                for (int i = 0; i < 3; i++)
                    using (vent.At(new Vector3(0f, 0f, -0.012f + i * 0.014f))) vent.BevelBox(dark, new Vector3(0.06f, 0.004f, 0.011f), 0.0015f);
                Transform v = k.Part(m, "Vent", vent, new Vector3(0f, 0.045f, -0.008f), default, "Saucer_002_ModuleVent");
                h.Parts.Add(SaucerKit.Swing(v, Vector3.right, 10f, 0.35f, a / 360f));
                ProcMesh lamp = P();
                lamp.Sphere(core, 0.007f, 8, 6);
                Transform l = k.Part(m, "ArmorLight", lamp, new Vector3(0.042f, 0.022f, 0.052f), default, "Saucer_002_ArmorLight");
                h.Parts.Add(SaucerKit.Pulse(l, 0.5f, 0.6f, -a / 360f));
            });

            ProcMesh thruster = P();
            using (thruster.At(new Vector3(0f, -0.337f, 0f))) thruster.Torus(ring, 0.1f, 0.009f, 40, 6);
            using (thruster.At(new Vector3(0f, -0.3f, 0f))) thruster.Torus(ring, 0.22f, 0.005f, 48, 4);
            Transform thr = k.Part(h.Root.transform, "PropulsionRing", thruster);
            h.Parts.Add(SaucerKit.Pulse(thr, 0.04f, 0.8f));
            k.Particles(h.Root.transform, "FX_Propulsion", k.ParticleGlow, new Vector3(0f, -0.35f, 0f), new Vector3(90f, 0f, 0f),
                new Color(1f, 0.6f, 0.2f, 0.9f), new Color(0.4f, 0.9f, 1f, 0.7f), 14f, 20, new Vector2(0.5f, 0.8f), new Vector2(0.08f, 0.16f),
                new Vector2(0.025f, 0.05f), ParticleSystemShapeType.Circle, 0.09f);
            return End(k, h);
        }

        // ------------------------------------------------------------------ 03 Quantum Engineer (RARE, quality reference)

        /// <summary>Engineering saucer: emerald hull with a silver work deck and yellow industrial plates, two articulated
        /// robot arms (turret / shoulder / elbow / wrist / two-finger claw, every joint on its own pivot), construction
        /// lights, cyan repair energy at the claws and a rotating scanner ring.</summary>
        public static Hull QuantumEngineer(SaucerKit k)
        {
            Hull h = Begin(k, "Saucer_003_QuantumEngineer");
            Material green = k.Lit("EngineerGreen", new Color(0.16f, 0.66f, 0.38f), 0.35f, 0.6f, new Vector2(12f, 2f));
            Material silver = k.Lit("EngineerSilver", new Color(0.8f, 0.83f, 0.86f), 0.85f, 0.68f);
            Material yellow = k.Lit("EngineerYellow", new Color(1f, 0.8f, 0.12f), 0.2f, 0.55f, default, false);
            Material dark = k.Lit("EngineerDark", new Color(0.13f, 0.15f, 0.17f), 0.55f, 0.45f);
            Material work = k.Glow("EngineerLight", new Color(2.2f, 1.7f, 0.4f), 0.6f, 1.6f, false, null, default, 1f);
            Material cyan = k.Glow("EngineerRepair", new Color(0.4f, 1.8f, 2.2f), 0.4f, 2.2f);
            Material scan = k.Glow("EngineerScan", new Color(0.2f, 0.9f, 1.2f), 0.5f, 1.5f, true);

            ProcMesh body = P();
            SaucerKit.Sharp(body, dark, new[] { new Vector2(0f, -0.34f), new Vector2(0.09f, -0.34f), new Vector2(0.13f, -0.325f) }, 40);
            SaucerKit.Sharp(body, green, new[]
            {
                new Vector2(0.13f, -0.325f), new Vector2(0.26f, -0.285f), new Vector2(0.36f, -0.245f), new Vector2(0.385f, -0.228f),
                new Vector2(0.388f, -0.205f), new Vector2(0.37f, -0.192f), new Vector2(0.3f, -0.182f),
            }, 56);
            SaucerKit.Sharp(body, silver, new[]
            {
                new Vector2(0.3f, -0.182f), new Vector2(0.29f, -0.168f), new Vector2(0.24f, -0.158f), new Vector2(0.178f, -0.162f),
            }, 56);
            using (body.At(new Vector3(0f, -0.215f, 0f))) body.Torus(dark, 0.388f, 0.006f, 56, 6);
            SaucerKit.Collar(body, silver, dark);
            SaucerKit.Around(8, 22.5f, (a, q) =>
            {
                using (body.At(SaucerKit.Polar(0.34f, a, -0.2f), new Vector3(0f, 90f - a, -24f))) body.BevelBox(yellow, new Vector3(0.05f, 0.008f, 0.03f), 0.003f);
            });
            k.Part(h.Root.transform, "Body", body);

            Transform lights = k.Node(h.Root.transform, "ConstructionLights", Vector3.zero);
            SaucerKit.Around(8, 0f, (a, q) =>
            {
                ProcMesh lamp = P();
                lamp.BevelBox(work, new Vector3(0.024f, 0.01f, 0.012f), 0.003f);
                Transform t = k.Part(lights, "Light" + Mathf.RoundToInt(a), lamp, SaucerKit.Polar(0.385f, a, -0.214f), new Vector3(0f, 90f - a, 0f), "Saucer_003_Light");
                h.Parts.Add(SaucerKit.Pulse(t, 0.35f, 0.7f, -a / 360f));
            });

            foreach (float side in new[] { -1f, 1f })
            {
                string s = side < 0f ? "L" : "R";
                Transform turret = k.Node(h.Root.transform, "Arm" + s, new Vector3(side * 0.25f, -0.175f, -0.1f), new Vector3(0f, side * 30f, 0f));
                ProcMesh baseMesh = P();
                baseMesh.Cylinder(dark, 0.04f, 0.034f, 0.025f, 20);
                using (baseMesh.At(new Vector3(0f, 0.025f, 0f))) baseMesh.Cylinder(yellow, 0.03f, 0.03f, 0.012f, 20);
                foreach (float x in new[] { -0.018f, 0.018f })
                    using (baseMesh.At(new Vector3(x, 0.05f, 0f))) baseMesh.BevelBox(yellow, new Vector3(0.01f, 0.03f, 0.03f), 0.003f);
                k.Part(turret, "Turret", baseMesh, default, default, "Saucer_003_ArmTurret");
                h.Parts.Add(SaucerKit.Swing(turret, Vector3.up, 18f, 0.18f, side * 0.25f));

                Transform shoulder = k.Node(turret, "Shoulder", new Vector3(0f, 0.055f, 0f), new Vector3(-28f, 0f, side * -28f)); // leans out, away from the canopy
                ProcMesh upper = P();
                upper.Tube(silver, new[] { Vector3.zero, new Vector3(0f, 0.1f, 0f) }, 0.011f, 10);
                using (upper.At(new Vector3(0f, 0.05f, 0.012f))) upper.BevelBox(yellow, new Vector3(0.016f, 0.07f, 0.008f), 0.003f);
                using (upper.At(Vector3.zero, new Vector3(0f, 0f, 90f))) upper.Cylinder(dark, 0.016f, 0.016f, 0.03f, 14);
                k.Part(shoulder, "UpperArm", upper, default, default, "Saucer_003_UpperArm");
                h.Parts.Add(SaucerKit.Swing(shoulder, Vector3.right, 12f, 0.22f, 0.1f + side * 0.2f));

                Transform elbow = k.Node(shoulder, "Elbow", new Vector3(0f, 0.1f, 0f), new Vector3(62f, 0f, side * 18f));
                ProcMesh fore = P();
                using (fore.At(new Vector3(-0.012f, 0f, 0f), new Vector3(0f, 0f, 90f))) fore.Cylinder(dark, 0.013f, 0.013f, 0.024f, 14);
                fore.Tube(silver, new[] { Vector3.zero, new Vector3(0f, 0.085f, 0f) }, 0.009f, 10);
                using (fore.At(new Vector3(0f, 0.04f, 0.01f))) fore.Cylinder(cyan, 0.004f, 0.004f, 0.03f, 8);
                k.Part(elbow, "Forearm", fore, default, default, "Saucer_003_Forearm");
                h.Parts.Add(SaucerKit.Swing(elbow, Vector3.right, 16f, 0.3f, 0.3f + side * 0.15f));

                Transform wrist = k.Node(elbow, "Wrist", new Vector3(0f, 0.085f, 0f));
                ProcMesh hand = P();
                hand.Sphere(dark, 0.013f, 12, 8);
                using (hand.At(new Vector3(0f, 0.014f, 0f))) hand.Cylinder(yellow, 0.012f, 0.009f, 0.012f, 12);
                using (hand.At(new Vector3(0f, 0.045f, 0f))) hand.Sphere(cyan, 0.007f, 10, 6);
                k.Part(wrist, "Hand", hand, default, default, "Saucer_003_Hand");
                h.Parts.Add(SaucerKit.Spin(wrist, Vector3.up, 40f * side));
                foreach (float f in new[] { -1f, 1f })
                {
                    Transform finger = k.Node(wrist, "Finger" + (f < 0 ? "A" : "B"), new Vector3(f * 0.008f, 0.024f, 0f), new Vector3(0f, 0f, f * -12f));
                    ProcMesh pm = P();
                    pm.Tube(silver, new[] { Vector3.zero, new Vector3(f * 0.008f, 0.018f, 0f), new Vector3(f * 0.002f, 0.032f, 0f) }, 0.0035f, 6, true, 0.0022f);
                    k.Part(finger, "Claw", pm, default, default, "Saucer_003_Finger" + (f < 0 ? "A" : "B"));
                    h.Parts.Add(SaucerKit.Swing(finger, Vector3.forward, 14f, 0.45f, f > 0 ? 0f : 0.5f));
                }

                k.Particles(wrist, "FX_Repair", k.ParticleGlow, new Vector3(0f, 0.045f, 0f), default, new Color(0.3f, 1f, 1f, 0.9f),
                    new Color(0.6f, 1f, 0.8f, 0.7f), 8f, 10, new Vector2(0.3f, 0.6f), new Vector2(0.01f, 0.04f), new Vector2(0.012f, 0.025f),
                    ParticleSystemShapeType.Sphere, 0.01f);
            }

            ProcMesh scanner = P();
            scanner.Torus(scan, 0.4f, 0.0035f, 56, 4);
            Transform sc = k.Part(h.Root.transform, "ShowcaseOnly_Scanner", scanner, new Vector3(0f, -0.26f, 0f));
            h.Parts.Add(SaucerKit.Bob(sc, Vector3.up, 0.05f, 0.25f));

            ProcMesh thrust = P();
            using (thrust.At(new Vector3(0f, -0.342f, 0f))) thrust.Torus(scan, 0.075f, 0.008f, 32, 6);
            k.Part(h.Root.transform, "PropulsionRing", thrust);
            k.Particles(h.Root.transform, "FX_Propulsion", k.ParticleGlow, new Vector3(0f, -0.35f, 0f), new Vector3(90f, 0f, 0f),
                new Color(0.3f, 1f, 0.6f, 0.8f), new Color(0.3f, 0.9f, 1f, 0.7f), 12f, 18, new Vector2(0.5f, 0.8f), new Vector2(0.06f, 0.14f),
                new Vector2(0.02f, 0.045f), ParticleSystemShapeType.Circle, 0.07f);
            return End(k, h);
        }

        // ------------------------------------------------------------------ 04 Velocity X (RARE)

        /// <summary>Racer: a teardrop hull stretched forward with a raked nose and a cut-off tail, white body over a royal
        /// blue skirt, orange racing stripes, side intakes, two rear turbo pods with spinning turbines and blue-white
        /// exhaust glow. Directional - does not take the idle hull spin.</summary>
        public static Hull VelocityX(SaucerKit k)
        {
            Hull h = Begin(k, "Saucer_004_VelocityX");
            Material white = k.Lit("VelocityWhite", new Color(0.93f, 0.94f, 0.96f), 0.25f, 0.78f, new Vector2(10f, 2f));
            Material blue = k.Lit("VelocityBlue", new Color(0.12f, 0.24f, 0.78f), 0.5f, 0.7f, new Vector2(10f, 2f));
            Material orange = k.Lit("VelocityOrange", new Color(1f, 0.45f, 0.08f), 0.3f, 0.7f, default, false);
            Material dark = k.Lit("VelocityDark", new Color(0.1f, 0.11f, 0.14f), 0.6f, 0.5f);
            Material turbo = k.Glow("VelocityTurbo", new Color(0.9f, 1.6f, 2.6f), 0.3f, 2.2f);
            Material exhaust = k.Glow("VelocityExhaust", new Color(0.5f, 1.0f, 2.2f), 0.4f, 1.8f, true);
            System.Func<float, float> shape = a => 1f + 0.16f * Mathf.Sin(a) - 0.04f * Mathf.Cos(2f * a); // longer nose (+Z), slimmer sides

            ProcMesh body = P();
            SaucerKit.Sharp(body, blue, new[]
            {
                new Vector2(0f, -0.32f), new Vector2(0.12f, -0.318f), new Vector2(0.25f, -0.28f), new Vector2(0.33f, -0.235f), new Vector2(0.35f, -0.215f),
            }, 56, shape);
            SaucerKit.Sharp(body, white, new[]
            {
                new Vector2(0.35f, -0.215f), new Vector2(0.348f, -0.195f), new Vector2(0.32f, -0.178f), new Vector2(0.25f, -0.165f), new Vector2(0.178f, -0.162f),
            }, 56, shape);
            using (body.At(new Vector3(0f, -0.212f, 0f))) body.Torus(orange, 0.352f, 0.004f, 64, 4);
            SaucerKit.Collar(body, white, dark);
            foreach (float x in new[] { -0.035f, 0.035f })
            {
                // two racing stripes over the nose: (z, y) samples of the white top, one slanted plate per stretch
                Vector2[] nose = { new Vector2(0.185f, -0.161f), new Vector2(0.29f, -0.167f), new Vector2(0.37f, -0.18f), new Vector2(0.405f, -0.198f) };
                for (int i = 0; i < nose.Length - 1; i++)
                {
                    Vector2 a0 = nose[i], a1 = nose[i + 1];
                    float len = Vector2.Distance(a0, a1);
                    float pitch = Mathf.Atan2(a0.y - a1.y, a1.x - a0.x) * Mathf.Rad2Deg;
                    using (body.At(new Vector3(x, (a0.y + a1.y) * 0.5f + 0.003f, (a0.x + a1.x) * 0.5f), new Vector3(pitch, 0f, 0f)))
                        body.BevelBox(orange, new Vector3(0.022f, 0.004f, len + 0.004f), 0.0015f);
                }
            }

            foreach (float side in new[] { -1f, 1f })
            {
                using (body.At(new Vector3(side * 0.31f, -0.215f, 0.06f), new Vector3(0f, side * -12f, 0f)))
                {
                    body.BevelBox(white, new Vector3(0.05f, 0.05f, 0.14f), 0.012f);
                    using (body.At(new Vector3(side * 0.012f, 0f, 0.06f))) body.BevelBox(dark, new Vector3(0.032f, 0.032f, 0.03f), 0.006f);
                }
            }

            k.Part(h.Root.transform, "Body", body);

            foreach (float side in new[] { -1f, 1f })
            {
                Transform pod = k.Node(h.Root.transform, "TurboPod" + (side < 0 ? "L" : "R"), new Vector3(side * 0.13f, -0.205f, -0.3f));
                ProcMesh shell = P();
                using (shell.At(new Vector3(0f, 0f, -0.07f), new Vector3(90f, 0f, 0f))) shell.Cylinder(white, 0.05f, 0.046f, 0.15f, 24);
                using (shell.At(new Vector3(0f, 0f, -0.073f), new Vector3(90f, 0f, 0f))) shell.Torus(orange, 0.05f, 0.006f, 24, 6);
                using (shell.At(new Vector3(0f, 0.046f, 0f), new Vector3(0f, 0f, 0f))) shell.BevelBox(blue, new Vector3(0.012f, 0.03f, 0.12f), 0.004f);
                using (shell.At(new Vector3(0f, 0f, -0.07f), new Vector3(90f, 0f, 0f))) shell.Cylinder(exhaust, 0.038f, 0.038f, 0.002f, 20, true, false, true);
                k.Part(pod, "Shell", shell, default, default, "Saucer_004_PodShell");
                ProcMesh fan = P();
                using (fan.At(Vector3.zero, new Vector3(90f, 0f, 0f))) fan.Gear(dark, 0.04f, 0.008f, 9, 0.02f, 0.014f, turbo);
                Transform f = k.Part(pod, "Turbine", fan, new Vector3(0f, 0f, 0.068f), default, "Saucer_004_Turbine");
                h.Parts.Add(SaucerKit.Spin(f, Vector3.forward, 540f * side));
                k.Particles(pod, "FX_Turbo", k.ParticleGlow, new Vector3(0f, 0f, -0.08f), new Vector3(0f, 180f, 0f), new Color(0.6f, 0.9f, 1f, 0.9f),
                    new Color(1f, 1f, 1f, 0.7f), 18f, 18, new Vector2(0.25f, 0.4f), new Vector2(0.2f, 0.35f), new Vector2(0.02f, 0.04f),
                    ParticleSystemShapeType.Circle, 0.025f);
            }

            ProcMesh fins = P();
            foreach (float side in new[] { -1f, 1f })
                using (fins.At(new Vector3(side * 0.13f, -0.15f, -0.3f), new Vector3(0f, 0f, side * -18f)))
                    fins.BevelBox(blue, new Vector3(0.008f, 0.06f, 0.09f), 0.003f);
            Transform finT = k.Part(h.Root.transform, "TailFins", fins);
            h.Parts.Add(SaucerKit.Swing(finT, Vector3.right, 2f, 0.6f));

            ProcMesh glow = P();
            using (glow.At(new Vector3(0f, -0.322f, 0f))) glow.Torus(turbo, 0.12f, 0.006f, 40, 4);
            k.Part(h.Root.transform, "PropulsionRing", glow);
            return End(k, h);
        }

        // ------------------------------------------------------------------ 05 Biohazard Reactor (EPIC)

        /// <summary>Toxic reactor: faceted octagonal armour in dark purple and magenta, four upright glass reactor
        /// capsules full of lime energy (bubbles rising), conduits pulsing into the cockpit ring, hazard stripes and
        /// angular outer fins, lime toxic propulsion with a thin green vapour.</summary>
        public static Hull BiohazardReactor(SaucerKit k)
        {
            Hull h = Begin(k, "Saucer_005_BiohazardReactor");
            Material purple = k.Lit("BioPurple", new Color(0.26f, 0.1f, 0.36f), 0.55f, 0.6f, new Vector2(8f, 2f));
            Material magenta = k.Lit("BioMagenta", new Color(0.8f, 0.16f, 0.62f), 0.4f, 0.62f, new Vector2(8f, 2f));
            Material dark = k.Lit("BioDark", new Color(0.09f, 0.08f, 0.12f), 0.6f, 0.4f);
            Material hazard = k.Lit("BioHazardYellow", new Color(0.95f, 0.85f, 0.1f), 0.1f, 0.45f, default, false);
            Material lime = k.Glow("BioLime", new Color(0.9f, 2.4f, 0.3f), 0.35f, 1.3f, false, "flow", new Vector2(0f, 0.5f));
            Material conduit = k.Glow("BioConduit", new Color(0.7f, 2.0f, 0.25f), 0.5f, 2.0f, false, "flow", new Vector2(0.9f, 0f));
            Material capsuleGlass = k.Glass("BioReactorGlass", new Color(0.7f, 1f, 0.55f), new Color(0.6f, 1.8f, 0.4f), 0.1f, 0.65f, 0.6f);

            ProcMesh body = P();
            SaucerKit.Sharp(body, dark, new[] { new Vector2(0f, -0.33f), new Vector2(0.12f, -0.33f), new Vector2(0.17f, -0.31f) }, 8, null, 32f, false);
            SaucerKit.Sharp(body, purple, new[]
            {
                new Vector2(0.17f, -0.31f), new Vector2(0.33f, -0.25f), new Vector2(0.375f, -0.225f), new Vector2(0.38f, -0.2f),
            }, 8, null, 32f, false);
            SaucerKit.Sharp(body, magenta, new[]
            {
                new Vector2(0.38f, -0.2f), new Vector2(0.35f, -0.182f), new Vector2(0.26f, -0.166f), new Vector2(0.178f, -0.163f),
            }, 8, null, 32f, false);
            SaucerKit.Collar(body, dark, dark, 32);
            SaucerKit.Around(8, 22.5f, (a, q) =>
            {
                using (body.At(SaucerKit.Polar(0.38f, a, -0.212f), new Vector3(0f, 90f - a, 0f)))
                {
                    body.BevelBox(dark, new Vector3(0.09f, 0.05f, 0.06f), 0.01f);
                    for (int i = 0; i < 4; i++)
                        using (body.At(new Vector3(-0.03f + i * 0.02f, 0.026f, 0.012f), new Vector3(0f, 0f, 35f))) body.Box(hazard, new Vector3(0.007f, 0.002f, 0.03f));
                }
            });
            k.Part(h.Root.transform, "Body", body);

            Transform reactors = k.Node(h.Root.transform, "Reactors", Vector3.zero);
            SaucerKit.Around(4, 45f, (a, q) =>
            {
                Vector3 p = SaucerKit.Polar(0.255f, a, -0.175f);
                Transform r = k.Node(reactors, "Capsule" + Mathf.RoundToInt(a), p);
                ProcMesh frame = P();
                frame.Cylinder(dark, 0.042f, 0.042f, 0.014f, 16);
                using (frame.At(new Vector3(0f, 0.1f, 0f))) frame.Cylinder(dark, 0.042f, 0.034f, 0.014f, 16);
                using (frame.At(new Vector3(0f, 0.114f, 0f))) frame.Sphere(magenta, 0.012f, 10, 6);
                for (int i = 0; i < 3; i++)
                {
                    float ang = i * 120f * Mathf.Deg2Rad;
                    frame.Tube(dark, new[] { new Vector3(Mathf.Cos(ang) * 0.04f, 0.01f, Mathf.Sin(ang) * 0.04f), new Vector3(Mathf.Cos(ang) * 0.038f, 0.104f, Mathf.Sin(ang) * 0.038f) }, 0.004f, 6);
                }

                using (frame.At(new Vector3(0f, 0.014f, 0f))) frame.Cylinder(lime, 0.026f, 0.026f, 0.07f, 16);
                k.Part(r, "Frame", frame, default, default, "Saucer_005_CapsuleFrame");
                ProcMesh glass = P();
                using (glass.At(new Vector3(0f, 0.014f, 0f))) glass.Cylinder(capsuleGlass, 0.036f, 0.036f, 0.086f, 20, true, false, false);
                k.Part(r, "Glass", glass, default, default, "Saucer_005_CapsuleGlass");
                k.Particles(r, "FX_Bubbles", k.ParticleGlow, new Vector3(0f, 0.02f, 0f), new Vector3(-90f, 0f, 0f), new Color(0.8f, 1f, 0.4f, 0.9f),
                    new Color(1f, 1f, 0.7f, 0.8f), 6f, 6, new Vector2(0.6f, 0.9f), new Vector2(0.06f, 0.1f), new Vector2(0.006f, 0.012f),
                    ParticleSystemShapeType.Circle, 0.018f);
                ProcMesh pipe = P();
                Vector3 local = -p;
                pipe.Tube(conduit, new[] { new Vector3(0f, 0.04f, 0f), new Vector3(local.x * 0.3f, 0.07f, local.z * 0.3f), new Vector3(local.x * 0.43f, 0.035f, local.z * 0.43f) }, 0.007f, 8);
                k.Part(r, "Conduit", pipe, default, default, "Saucer_005_Conduit" + Mathf.RoundToInt(a));
            });

            ProcMesh core = P();
            using (core.At(new Vector3(0f, -0.335f, 0f))) core.Torus(lime, 0.09f, 0.012f, 8, 6);
            using (core.At(new Vector3(0f, -0.345f, 0f))) core.Sphere(lime, 0.05f, 16, 8);
            Transform c = k.Part(h.Root.transform, "ToxicCore", core);
            h.Parts.Add(SaucerKit.Spin(c, Vector3.up, 30f));
            k.Particles(h.Root.transform, "FX_Vapour", k.ParticleSmoke, new Vector3(0f, -0.36f, 0f), new Vector3(90f, 0f, 0f), new Color(0.5f, 1f, 0.3f, 0.35f),
                new Color(0.7f, 0.3f, 0.9f, 0.25f), 5f, 8, new Vector2(0.8f, 1.2f), new Vector2(0.04f, 0.08f), new Vector2(0.06f, 0.1f),
                ParticleSystemShapeType.Circle, 0.08f, 0f, default, 0.05f);
            k.Particles(h.Root.transform, "ShowcaseOnly_FX_Motes", k.ParticleGlow, new Vector3(0f, -0.2f, 0f), default, new Color(0.7f, 1f, 0.3f, 0.9f),
                new Color(0.9f, 0.4f, 1f, 0.8f), 6f, 10, new Vector2(0.8f, 1.4f), new Vector2(0.01f, 0.03f), new Vector2(0.008f, 0.016f),
                ParticleSystemShapeType.Circle, 0.38f, -0.02f);
            return End(k, h);
        }
    }
}
