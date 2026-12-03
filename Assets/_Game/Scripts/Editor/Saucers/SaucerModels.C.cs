using System.Collections.Generic;
using AlienDefense.EditorTools.TowerModels;
using UnityEngine;

namespace AlienDefense.EditorTools.Saucers
{
    /// <summary>Galactic Saucer hull assemblies 11-15 (Legendary / Mythic).</summary>
    public static partial class SaucerModels
    {
        // ------------------------------------------------------------------ 11 Hellstorm Reaper (LEGENDARY)

        /// <summary>Volcanic war-saucer: serrated twelve-sided forged armour (flat-shaded) floating over a magma
        /// under-layer that glows through the armour gaps, engraved bronze rim, six armoured claws curving down from the
        /// rim with molten tips, two counter-rotating reactor rings, short flame bursts and dark smoke.</summary>
        public static Hull HellstormReaper(SaucerKit k)
        {
            Hull h = Begin(k, "Saucer_011_HellstormReaper");
            Material forged = k.Lit("ReaperForged", new Color(0.1f, 0.09f, 0.09f), 0.85f, 0.55f, new Vector2(12f, 2f));
            Material steel = k.Lit("ReaperSteel", new Color(0.28f, 0.26f, 0.27f), 0.9f, 0.62f, new Vector2(12f, 2f));
            Material bronze = k.Lit("ReaperBronze", new Color(0.55f, 0.3f, 0.14f), 0.9f, 0.6f, default, false);
            Material magma = k.Glow("ReaperMagma", new Color(2.8f, 0.6f, 0.08f), 0.35f, 0.7f, false, "flow", new Vector2(0.2f, 0.1f));
            Material hot = k.Glow("ReaperHot", new Color(3f, 1.2f, 0.2f), 0.4f, 1.3f);
            Material engrave = k.Glow("ReaperEngrave", new Color(1.8f, 0.5f, 0.1f), 0.3f, 0.6f, false, "glyphs", new Vector2(0.03f, 0f));
            System.Func<float, float> saw = a => 1f + 0.06f * Mathf.Abs(Mathf.Repeat(a * 6f / Mathf.PI, 2f) - 1f);

            ProcMesh body = P();
            SaucerKit.Sharp(body, magma, new[] { new Vector2(0f, -0.3f), new Vector2(0.3f, -0.26f), new Vector2(0.355f, -0.23f), new Vector2(0.35f, -0.2f), new Vector2(0.2f, -0.17f) }, 36);
            SaucerKit.Sharp(body, forged, new[]
            {
                new Vector2(0f, -0.335f), new Vector2(0.14f, -0.335f), new Vector2(0.24f, -0.3f), new Vector2(0.33f, -0.258f),
            }, 12, saw, 20f, false);
            SaucerKit.Sharp(body, forged, new[]
            {
                new Vector2(0.37f, -0.236f), new Vector2(0.39f, -0.222f), new Vector2(0.385f, -0.205f), new Vector2(0.33f, -0.192f),
            }, 12, saw, 20f, false);
            using (body.At(Vector3.zero, new Vector3(0f, 15f, 0f)))
                SaucerKit.Sharp(body, steel, new[]
                {
                    new Vector2(0.31f, -0.186f), new Vector2(0.29f, -0.172f), new Vector2(0.22f, -0.162f), new Vector2(0.178f, -0.164f),
                }, 12, saw, 20f, false);
            using (body.At(new Vector3(0f, -0.213f, 0f))) body.Band(engrave, 0.392f, -0.005f, 0.005f, 48, 8f);
            SaucerKit.Collar(body, bronze, forged, 36, 0.164f, 0.018f);
            SaucerKit.Around(12, 15f, (a, q) =>
            {
                // molten cracks across the upper armour and glowing vents in the rim
                using (body.At(SaucerKit.Polar(0.25f, a, -0.166f), new Vector3(5f, 90f - a, 0f))) body.BevelBox(magma, new Vector3(0.006f, 0.006f, 0.1f), 0.002f);
                using (body.At(SaucerKit.Polar(0.388f, a + 15f, -0.214f), new Vector3(0f, 90f - a - 15f, 0f))) body.BevelBox(hot, new Vector3(0.008f, 0.01f, 0.03f), 0.002f);
            });
            k.Part(h.Root.transform, "Body", body);

            Transform claws = k.Node(h.Root.transform, "Claws", Vector3.zero);
            SaucerKit.Around(6, 0f, (a, q) =>
            {
                Transform t = k.Node(claws, "Claw" + Mathf.RoundToInt(a), SaucerKit.Polar(0.36f, a, -0.235f), new Vector3(0f, -a, 0f));
                ProcMesh pm = P();
                pm.Tube(forged, ProcMesh.Bezier(Vector3.zero, new Vector3(0.06f, 0f, 0f), new Vector3(0.09f, -0.04f, 0f), new Vector3(0.075f, -0.1f, 0f), 12), 0.018f, 8, true, 0.006f);
                using (pm.At(new Vector3(0.075f, -0.1f, 0f))) pm.Sphere(hot, 0.008f, 8, 6);
                using (pm.At(new Vector3(0.02f, 0.006f, 0f))) pm.BevelBox(bronze, new Vector3(0.04f, 0.012f, 0.03f), 0.004f);
                k.Part(t, "Claw", pm, default, default, "Saucer_011_Claw");
                h.Parts.Add(SaucerKit.Swing(t, Vector3.forward, 4f, 0.3f, a / 360f));
            });

            for (int i = 0; i < 2; i++)
            {
                ProcMesh r = P();
                r.Torus(i == 0 ? steel : bronze, 0.13f + i * 0.06f, 0.01f, 36, 6);
                SaucerKit.Around(6, i * 30f, (a, q) => { using (r.At(SaucerKit.Polar(0.13f + i * 0.06f, a, 0f))) r.Sphere(hot, 0.009f, 8, 6); });
                Transform rt = k.Part(h.Root.transform, "ReactorRing" + i, r, new Vector3(0f, -0.34f - i * 0.012f, 0f));
                h.Parts.Add(SaucerKit.Spin(rt, Vector3.up, i == 0 ? 60f : -40f));
            }

            ProcMesh core = P();
            using (core.At(new Vector3(0f, -0.35f, 0f))) core.Sphere(magma, 0.05f, 14, 8);
            k.Part(h.Root.transform, "MagmaCore", core);
            ParticleSystem bursts = k.Particles(h.Root.transform, "FX_FlameBursts", k.ParticleFlame, new Vector3(0f, -0.2f, 0f), default, new Color(1f, 0.5f, 0.1f, 0.85f),
                new Color(1f, 0.25f, 0.05f, 0.8f), 0f, 12, new Vector2(0.25f, 0.4f), new Vector2(0.05f, 0.1f), new Vector2(0.04f, 0.07f),
                ParticleSystemShapeType.Circle, 0.36f);
            ParticleSystem.EmissionModule em = bursts.emission;
            em.SetBursts(new[] { new ParticleSystem.Burst(0.5f, 3, 5, 1, 1.7f) });
            k.Particles(h.Root.transform, "FX_Smoke", k.ParticleSmoke, new Vector3(0f, -0.34f, 0f), new Vector3(90f, 0f, 0f), new Color(0.1f, 0.08f, 0.08f, 0.4f),
                new Color(0.25f, 0.1f, 0.05f, 0.3f), 4f, 8, new Vector2(0.9f, 1.3f), new Vector2(0.04f, 0.08f), new Vector2(0.06f, 0.1f),
                ParticleSystemShapeType.Circle, 0.1f, 0f, default, 0.05f);
            k.Particles(h.Root.transform, "FX_Embers", k.ParticleSpark, new Vector3(0f, -0.25f, 0f), default, new Color(1f, 0.5f, 0.1f, 1f),
                new Color(1f, 0.2f, 0.05f, 1f), 8f, 12, new Vector2(0.7f, 1.1f), new Vector2(0.02f, 0.05f), new Vector2(0.007f, 0.014f),
                ParticleSystemShapeType.Circle, 0.34f, -0.06f, default, 0.06f);
            return End(k, h);
        }

        // ------------------------------------------------------------------ 12 Solar Blossom (MYTHIC)

        /// <summary>Solar flower: a white-gold pearl dome hull opening two rings of mechanical petals (eight orange outer,
        /// eight pearl inner, offset) that breathe open and closed together, sun engravings, a radiant solar core with a
        /// rotating ray ring underneath, three floating golden ornaments and drifting light fragments.</summary>
        public static Hull SolarBlossom(SaucerKit k)
        {
            Hull h = Begin(k, "Saucer_012_SolarBlossom");
            Material pearl = k.Pearl("BlossomPearl", new Color(1f, 0.96f, 0.88f), 0.7f, 0.08f);
            Material gold = k.Lit("BlossomGold", new Color(1f, 0.78f, 0.32f), 0.95f, 0.8f, default, false);
            Material petalOuter = k.Lit("BlossomPetal", new Color(1f, 0.5f, 0.12f), 0.35f, 0.7f, new Vector2(1f, 1f), false);
            Material petalEdge = k.Glow("BlossomEdge", new Color(2.6f, 1.6f, 0.4f), 0.3f, 0.7f);
            Material sun = k.Glow("BlossomSun", new Color(3f, 2.1f, 0.7f), 0.3f, 1.0f);
            Material engrave = k.Glow("BlossomEngrave", new Color(2f, 1.3f, 0.4f), 0.25f, 0.5f, false, "glyphs", new Vector2(0.04f, 0f));
            Material dark = k.Lit("BlossomDark", new Color(0.2f, 0.14f, 0.1f), 0.6f, 0.5f);

            ProcMesh body = P();
            SaucerKit.Sharp(body, gold, new[] { new Vector2(0f, -0.33f), new Vector2(0.12f, -0.33f), new Vector2(0.22f, -0.3f), new Vector2(0.3f, -0.258f) }, 48);
            SaucerKit.Sharp(body, pearl, new[]
            {
                new Vector2(0.3f, -0.258f), new Vector2(0.33f, -0.236f), new Vector2(0.335f, -0.214f), new Vector2(0.3f, -0.192f),
                new Vector2(0.23f, -0.172f), new Vector2(0.178f, -0.164f),
            }, 48, a => 1f + 0.035f * Mathf.Cos(8f * a));
            using (body.At(new Vector3(0f, -0.226f, 0f))) body.Band(engrave, 0.338f, -0.005f, 0.005f, 48, 8f);
            using (body.At(new Vector3(0f, -0.17f, 0f))) body.Torus(gold, 0.2f, 0.006f, 48, 6);
            SaucerKit.Collar(body, gold, dark);
            k.Part(h.Root.transform, "Body", body);

            Transform petals = k.Node(h.Root.transform, "Petals", Vector3.zero);
            // two overlapping rings of cupped petals rising around the hull like an opening flower (the inner ring
            // stays low enough to keep the pilot in view)
            for (int ring = 0; ring < 2; ring++)
            {
                bool outer = ring == 0;
                for (int i = 0; i < 10; i++)
                {
                    float a = i * 36f + (outer ? 0f : 18f);
                    Transform pivot = k.Node(petals, (outer ? "Outer" : "Inner") + i, SaucerKit.Polar(outer ? 0.27f : 0.205f, a, outer ? -0.215f : -0.18f),
                        new Vector3(0f, -a, outer ? 30f : 42f));
                    ProcMesh pm = P();
                    float len = outer ? 0.2f : 0.1f, width = outer ? 0.13f : 0.085f;
                    System.Func<float, float, Vector3> leaf = (u, v) =>
                    {
                        float w = width * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Lerp(0.1f, 0.96f, u)), 0.65f) + 0.004f;
                        float s = v * 2f - 1f;
                        return new Vector3(u * len, 0.035f * u * u - 0.03f * u * u * u + 0.022f * (s * s) * u, s * w * 0.5f);
                    };
                    pm.Surface(outer ? petalOuter : pearl, leaf, 12, 6, 0.006f);
                    var spine = new System.Collections.Generic.List<Vector3>();
                    for (int j = 1; j <= 8; j++) spine.Add(leaf(j / 9f, 0.5f) + Vector3.up * 0.004f);
                    pm.Tube(petalEdge, spine, 0.0028f, 5, true, 0.0015f);
                    k.Part(pivot, "Petal", pm, default, default, outer ? "Saucer_012_PetalOuter" : "Saucer_012_PetalInner");
                    h.Parts.Add(SaucerKit.Swing(pivot, Vector3.forward, outer ? 8f : 6f, 0.16f, outer ? 0f : 0.5f));
                }
            }

            ProcMesh core = P();
            using (core.At(new Vector3(0f, -0.34f, 0f))) core.Sphere(sun, 0.06f, 18, 10);
            using (core.At(new Vector3(0f, -0.33f, 0f))) core.Torus(gold, 0.075f, 0.008f, 36, 6);
            k.Part(h.Root.transform, "SolarCore", core);
            ProcMesh rays = P();
            SaucerKit.Around(12, 0f, (a, q) => { using (rays.At(SaucerKit.Polar(0.14f, a, 0f), new Vector3(0f, 90f - a, 0f))) rays.BevelBox(sun, new Vector3(0.006f, 0.004f, 0.07f), 0.0015f); });
            rays.Torus(gold, 0.1f, 0.004f, 36, 4);
            Transform rr = k.Part(h.Root.transform, "SunRays", rays, new Vector3(0f, -0.335f, 0f));
            h.Parts.Add(SaucerKit.Spin(rr, Vector3.up, 25f));

            Transform orbs = k.Node(h.Root.transform, "Ornaments", Vector3.zero);
            h.Parts.Add(SaucerKit.Spin(orbs, Vector3.up, -18f));
            SaucerKit.Around(3, 90f, (a, q) =>
            {
                ProcMesh pm = P();
                pm.Sphere(gold, 0.016f, 12, 8);
                using (pm.At(Vector3.zero)) pm.Torus(sun, 0.024f, 0.0025f, 16, 4);
                Transform t = k.Part(orbs, "Orb" + Mathf.RoundToInt(a), pm, SaucerKit.Polar(0.5f, a, -0.12f), default, "Saucer_012_Orb");
                h.Parts.Add(SaucerKit.Bob(t, Vector3.up, 0.015f, 0.3f, a / 360f));
            });

            k.Particles(h.Root.transform, "FX_LightFragments", k.ParticleGlow, new Vector3(0f, -0.18f, 0f), default, new Color(1f, 0.9f, 0.5f, 1f),
                new Color(1f, 0.6f, 0.2f, 0.9f), 9f, 14, new Vector2(1f, 1.6f), new Vector2(0.01f, 0.04f), new Vector2(0.006f, 0.014f),
                ParticleSystemShapeType.Circle, 0.42f, -0.02f, default, 0.05f);
            k.Particles(h.Root.transform, "FX_Propulsion", k.ParticleGlow, new Vector3(0f, -0.36f, 0f), new Vector3(90f, 0f, 0f), new Color(1f, 0.85f, 0.4f, 0.9f),
                new Color(1f, 0.5f, 0.2f, 0.8f), 14f, 18, new Vector2(0.4f, 0.7f), new Vector2(0.06f, 0.12f), new Vector2(0.02f, 0.045f),
                ParticleSystemShapeType.Circle, 0.07f);
            return End(k, h);
        }

        // ------------------------------------------------------------------ 13 Crimson Predator (MYTHIC)

        /// <summary>Flying sports hovercraft (not a saucer): a long rounded-rectangle body in red metallic paint with white
        /// racing stripes and carbon sides, an aggressive front fascia (grille, cyan headlight blades), side fins that
        /// flex, twin rear energy intakes with spinning turbines, a rear wing with red tail lights, red-white trails.
        /// Directional - no idle spin. The canopy is stretched into a streamlined bubble.</summary>
        public static Hull CrimsonPredator(SaucerKit k)
        {
            Hull h = Begin(k, "Saucer_013_CrimsonPredator");
            Material red = k.Lit("PredatorRed", new Color(0.78f, 0.04f, 0.06f), 0.6f, 0.82f, new Vector2(8f, 2f), false);
            Material white = k.Lit("PredatorWhite", new Color(0.95f, 0.95f, 0.97f), 0.3f, 0.8f, default, false);
            Material carbon = k.Lit("PredatorCarbon", new Color(0.08f, 0.08f, 0.1f), 0.5f, 0.6f, new Vector2(24f, 4f));
            Material chrome = k.Lit("PredatorChrome", new Color(0.85f, 0.86f, 0.9f), 1f, 0.9f, default, false);
            Material head = k.Glow("PredatorHeadlight", new Color(0.8f, 2.4f, 3f), 0.2f, 0.6f);
            Material tail = k.Glow("PredatorTail", new Color(2.8f, 0.2f, 0.15f), 0.35f, 1.2f);
            Material intake = k.Glow("PredatorIntake", new Color(1.2f, 0.4f, 2.4f), 0.4f, 2f);
            System.Func<float, float> rect = a =>
            {
                float c = Mathf.Abs(Mathf.Cos(a)) / 0.8f, s = Mathf.Abs(Mathf.Sin(a)) / 1.28f;
                return Mathf.Pow(Mathf.Pow(c, 3.2f) + Mathf.Pow(s, 3.2f), -1f / 3.2f);
            };

            ProcMesh body = P();
            SaucerKit.Sharp(body, carbon, new[] { new Vector2(0f, -0.31f), new Vector2(0.18f, -0.31f), new Vector2(0.3f, -0.275f), new Vector2(0.34f, -0.25f) }, 64, rect);
            SaucerKit.Sharp(body, red, new[]
            {
                new Vector2(0.34f, -0.25f), new Vector2(0.352f, -0.23f), new Vector2(0.348f, -0.205f), new Vector2(0.32f, -0.186f),
                new Vector2(0.25f, -0.172f), new Vector2(0.19f, -0.166f),
            }, 64, rect);
            using (body.At(Vector3.zero, Vector3.zero, new Vector3(0.9f, 1f, 1.25f))) SaucerKit.Collar(body, carbon, carbon, 40, 0.165f);
            foreach (float x in new[] { -0.045f, 0.045f })
            {
                Vector2[] hood = { new Vector2(0.22f, -0.17f), new Vector2(0.34f, -0.178f), new Vector2(0.4f, -0.195f), new Vector2(0.43f, -0.222f) };
                for (int i = 0; i < hood.Length - 1; i++)
                {
                    Vector2 a0 = hood[i], a1 = hood[i + 1];
                    float pitch = Mathf.Atan2(a0.y - a1.y, a1.x - a0.x) * Mathf.Rad2Deg;
                    using (body.At(new Vector3(x, (a0.y + a1.y) * 0.5f + 0.003f, (a0.x + a1.x) * 0.5f), new Vector3(pitch, 0f, 0f)))
                        body.BevelBox(white, new Vector3(0.03f, 0.004f, Vector2.Distance(a0, a1) + 0.004f), 0.0015f);
                    using (body.At(new Vector3(x, (a0.y + a1.y) * 0.5f + 0.003f, -(a0.x + a1.x) * 0.5f), new Vector3(-pitch, 0f, 0f)))
                        body.BevelBox(white, new Vector3(0.03f, 0.004f, Vector2.Distance(a0, a1) + 0.004f), 0.0015f);
                }
            }

            using (body.At(new Vector3(0f, -0.235f, 0.43f), new Vector3(-12f, 0f, 0f)))
            {
                body.BevelBox(carbon, new Vector3(0.2f, 0.05f, 0.03f), 0.01f);
                for (int i = 0; i < 4; i++) using (body.At(new Vector3(0f, -0.018f + i * 0.012f, 0.014f))) body.Box(chrome, new Vector3(0.17f, 0.003f, 0.006f));
            }

            foreach (float side in new[] { -1f, 1f })
            {
                using (body.At(new Vector3(side * 0.16f, -0.205f, 0.4f), new Vector3(-8f, side * 22f, side * -6f))) body.BevelBox(head, new Vector3(0.09f, 0.014f, 0.02f), 0.005f);
                using (body.At(new Vector3(side * 0.2f, -0.2f, -0.41f), new Vector3(8f, side * -18f, 0f))) body.BevelBox(tail, new Vector3(0.09f, 0.012f, 0.012f), 0.004f);
                using (body.At(new Vector3(side * 0.282f, -0.22f, 0f))) body.BevelBox(carbon, new Vector3(0.02f, 0.03f, 0.42f), 0.008f);
            }

            k.Part(h.Root.transform, "Body", body);

            foreach (float side in new[] { -1f, 1f })
            {
                string s = side < 0f ? "L" : "R";
                Transform fin = k.Node(h.Root.transform, "SideFin" + s, new Vector3(side * 0.29f, -0.205f, -0.05f), new Vector3(0f, side < 0f ? 180f : 0f, 8f));
                ProcMesh pm = P();
                Blade(pm, red, 0.12f, 0.16f, 0.03f, 0.1f, 0.008f, 0.02f);
                using (pm.At(new Vector3(0f, 0.005f, 0f))) Blade(pm, white, 0.1f, 0.018f, 0.026f, 0.1f, 0.003f, 0.004f);
                k.Part(fin, "Fin", pm, default, default, "Saucer_013_Fin" + s);
                h.Parts.Add(SaucerKit.Swing(fin, Vector3.right, 3f * side, 0.5f));

                Transform pod = k.Node(h.Root.transform, "Intake" + s, new Vector3(side * 0.17f, -0.17f, -0.3f));
                ProcMesh shell = P();
                using (shell.At(new Vector3(0f, 0f, -0.05f), new Vector3(90f, 0f, 0f))) shell.Cylinder(red, 0.055f, 0.05f, 0.12f, 24);
                using (shell.At(new Vector3(0f, 0f, 0.07f), new Vector3(90f, 0f, 0f))) shell.Torus(chrome, 0.052f, 0.007f, 24, 6);
                using (shell.At(new Vector3(0f, 0f, -0.052f), new Vector3(90f, 0f, 0f))) shell.Cylinder(intake, 0.04f, 0.04f, 0.002f, 20, true, false, true);
                k.Part(pod, "Shell", shell, default, default, "Saucer_013_IntakeShell");
                ProcMesh fan = P();
                using (fan.At(Vector3.zero, new Vector3(90f, 0f, 0f))) fan.Gear(carbon, 0.045f, 0.008f, 10, 0.022f, 0.015f, chrome);
                Transform f = k.Part(pod, "Turbine", fan, new Vector3(0f, 0f, 0.062f), default, "Saucer_013_Turbine");
                h.Parts.Add(SaucerKit.Spin(f, Vector3.forward, 620f * side));
                k.Particles(pod, "FX_Trail", k.ParticleGlow, new Vector3(0f, 0f, -0.06f), new Vector3(0f, 180f, 0f), new Color(1f, 0.25f, 0.3f, 0.9f),
                    new Color(1f, 1f, 1f, 0.8f), 18f, 18, new Vector2(0.25f, 0.4f), new Vector2(0.2f, 0.35f), new Vector2(0.02f, 0.04f),
                    ParticleSystemShapeType.Circle, 0.03f);
            }

            ProcMesh wing = P();
            using (wing.At(new Vector3(0f, -0.1f, -0.36f), new Vector3(-8f, 0f, 0f))) wing.BevelBox(red, new Vector3(0.36f, 0.012f, 0.06f), 0.005f);
            using (wing.At(new Vector3(0f, -0.093f, -0.36f), new Vector3(-8f, 0f, 0f))) wing.BevelBox(white, new Vector3(0.36f, 0.004f, 0.012f), 0.0015f);
            foreach (float side in new[] { -1f, 1f })
            {
                using (wing.At(new Vector3(side * 0.1f, -0.14f, -0.355f))) wing.BevelBox(carbon, new Vector3(0.012f, 0.07f, 0.03f), 0.004f);
                using (wing.At(new Vector3(side * 0.18f, -0.1f, -0.36f))) wing.BevelBox(carbon, new Vector3(0.01f, 0.05f, 0.08f), 0.004f);
            }

            k.Part(h.Root.transform, "RearWing", wing);
            ProcMesh under = P();
            using (under.At(new Vector3(0f, -0.312f, 0f), Vector3.zero, new Vector3(0.8f, 1f, 1.25f))) under.Torus(intake, 0.16f, 0.006f, 48, 4);
            k.Part(h.Root.transform, "HoverGlow", under);
            return End(k, h);
        }

        // ------------------------------------------------------------------ 14 Pumpkin Phantom (MYTHIC)

        /// <summary>Halloween saucer: the hull itself is a sculpted ribbed pumpkin (ten lobes) with a carved glowing face
        /// at the front, opened at the top around the glass cockpit; a curling green metal stem and two vines behind the
        /// canopy, a dark mechanical lower body with a purple-green magic ring, embers and a purple mist. Directional -
        /// the face always looks ahead.</summary>
        public static Hull PumpkinPhantom(SaucerKit k)
        {
            Hull h = Begin(k, "Saucer_014_PumpkinPhantom");
            Material pumpkin = k.Lit("PumpkinOrange", new Color(1f, 0.46f, 0.06f), 0.15f, 0.6f, new Vector2(10f, 1f), false);
            Material stem = k.Lit("PumpkinStem", new Color(0.28f, 0.55f, 0.16f), 0.6f, 0.6f, default, false);
            Material dark = k.Lit("PumpkinMech", new Color(0.12f, 0.1f, 0.16f), 0.8f, 0.55f, new Vector2(10f, 2f));
            Material carve = k.Glow("PumpkinCarve", new Color(3f, 1.7f, 0.25f), 0.35f, 1.6f);
            Material magic = k.Glow("PumpkinMagic", new Color(0.9f, 0.4f, 2.4f), 0.4f, 1.2f, false, "flow", new Vector2(0.5f, 0f));
            Material green = k.Glow("PumpkinGreen", new Color(0.5f, 2.2f, 0.4f), 0.4f, 1.0f);
            System.Func<float, float> lobes = a => 1f + 0.075f * Mathf.Pow(Mathf.Abs(Mathf.Cos(5f * a)), 0.6f) - 0.03f;

            ProcMesh body = P();
            var shell = new List<Vector2>();
            for (int i = 0; i <= 12; i++)
            {
                float t = Mathf.Lerp(-0.55f, 1.25f, i / 12f); // squashed sphere from below the equator to the shoulder
                shell.Add(new Vector2(Mathf.Cos(t) * 0.31f + 0.02f, -0.24f + Mathf.Sin(t) * 0.105f));
            }

            shell.Add(new Vector2(0.178f, -0.158f));
            SaucerKit.Sharp(body, pumpkin, shell.ToArray(), 60, lobes, 50f);
            SaucerKit.Sharp(body, dark, new[] { new Vector2(0f, -0.35f), new Vector2(0.12f, -0.35f), new Vector2(0.24f, -0.31f), new Vector2(0.285f, -0.29f) }, 40);
            using (body.At(new Vector3(0f, -0.3f, 0f))) body.Torus(magic, 0.25f, 0.008f, 48, 6);
            SaucerKit.Collar(body, stem, dark);

            // carved face (front, +Z): two triangular eyes, a nose and a zig-zag grin, extruded proud of the shell
            var leftEye = new List<Vector2> { new Vector2(-0.12f, 0.03f), new Vector2(-0.04f, 0.03f), new Vector2(-0.08f, -0.03f) };
            var rightEye = new List<Vector2> { new Vector2(0.04f, 0.03f), new Vector2(0.12f, 0.03f), new Vector2(0.08f, -0.03f) };
            var nose = new List<Vector2> { new Vector2(-0.015f, 0.0f), new Vector2(0.015f, 0.0f), new Vector2(0f, -0.025f) };
            var grin = new List<Vector2>();
            for (int i = 0; i <= 8; i++) grin.Add(new Vector2(-0.14f + i * 0.035f, i % 2 == 0 ? 0.035f : 0.02f));
            for (int i = 8; i >= 0; i--) grin.Add(new Vector2(-0.14f + i * 0.035f, i % 2 == 0 ? -0.005f : -0.02f));
            foreach (var (poly, y, z) in new[] { (leftEye, -0.198f, 0.31f), (rightEye, -0.198f, 0.31f), (nose, -0.222f, 0.322f), (grin, -0.256f, 0.306f) })
            {
                // Euler(90,0,0): the extrusion axis (+Y) points forward (+Z), polygon (x, z) -> (x, -y); a dark carved
                // rim sits just behind each glowing cut-out
                var cut = poly.ConvertAll(p => new Vector2(p.x * 0.8f, -p.y * 0.8f));
                Vector2 mid = Vector2.zero;
                foreach (Vector2 p in cut) mid += p / cut.Count;
                using (body.At(new Vector3(0f, y, z - 0.006f), new Vector3(90f, 0f, 0f))) body.Extrude(dark, cut.ConvertAll(p => mid + (p - mid) * 1.3f), 0.03f);
                using (body.At(new Vector3(0f, y, z), new Vector3(90f, 0f, 0f))) body.Extrude(carve, cut, 0.03f);
            }

            k.Part(h.Root.transform, "Body", body);

            ProcMesh stemMesh = P();
            stemMesh.Tube(stem, ProcMesh.Bezier(new Vector3(0f, -0.155f, -0.165f), new Vector3(0f, -0.08f, -0.2f), new Vector3(0.02f, -0.02f, -0.2f), new Vector3(0.06f, -0.03f, -0.16f), 14), 0.018f, 8, true, 0.009f);
            using (stemMesh.At(new Vector3(0f, -0.155f, -0.165f))) stemMesh.Torus(dark, 0.02f, 0.005f, 16, 4);
            k.Part(h.Root.transform, "Stem", stemMesh);
            foreach (float side in new[] { -1f, 1f })
            {
                Transform vine = k.Node(h.Root.transform, "Vine" + (side < 0 ? "L" : "R"), new Vector3(side * 0.07f, -0.16f, -0.18f));
                ProcMesh pm = P();
                var path = new List<Vector3>();
                for (int i = 0; i <= 24; i++)
                {
                    float t = i / 24f;
                    float ang = t * Mathf.PI * 3f;
                    path.Add(new Vector3(side * (0.02f + t * 0.12f + Mathf.Cos(ang) * 0.02f * t), 0.02f * Mathf.Sin(ang) + t * 0.02f, -t * 0.05f + Mathf.Sin(ang) * 0.015f * t));
                }

                pm.Tube(stem, path, 0.0045f, 6, true, 0.002f);
                using (pm.At(path[12])) pm.Sphere(green, 0.007f, 8, 6);
                k.Part(vine, "Vine", pm, default, default, "Saucer_014_Vine" + (side < 0 ? "L" : "R"));
                h.Parts.Add(SaucerKit.Swing(vine, Vector3.forward, 6f * side, 0.3f));
            }

            ProcMesh glowRing = P();
            using (glowRing.At(new Vector3(0f, -0.352f, 0f))) glowRing.Torus(green, 0.08f, 0.007f, 32, 6);
            Transform gr = k.Part(h.Root.transform, "MagicCore", glowRing);
            h.Parts.Add(SaucerKit.Pulse(gr, 0.08f, 0.7f));
            k.Particles(h.Root.transform, "FX_Embers", k.ParticleSpark, new Vector3(0f, -0.2f, 0.1f), default, new Color(1f, 0.6f, 0.1f, 1f),
                new Color(0.6f, 1f, 0.3f, 1f), 7f, 12, new Vector2(0.8f, 1.3f), new Vector2(0.02f, 0.05f), new Vector2(0.007f, 0.014f),
                ParticleSystemShapeType.Circle, 0.3f, -0.05f, default, 0.06f);
            k.Particles(h.Root.transform, "FX_Mist", k.ParticleSmoke, new Vector3(0f, -0.34f, 0f), new Vector3(90f, 0f, 0f), new Color(0.5f, 0.2f, 0.8f, 0.35f),
                new Color(0.3f, 0.6f, 0.3f, 0.25f), 5f, 8, new Vector2(0.9f, 1.4f), new Vector2(0.03f, 0.06f), new Vector2(0.07f, 0.11f),
                ParticleSystemShapeType.Circle, 0.18f, 0f, default, 0.04f);
            return End(k, h);
        }

        // ------------------------------------------------------------------ 15 Genesis Celestial (MYTHIC flagship)

        /// <summary>Flagship: a pearlescent iridescent double-convex hull with polished gold trims and a raised halo
        /// plate, six celestial wings sweeping out radially (pearl with gold spines and glowing veins) that beat slowly
        /// together, two floating energy rings orbiting on tilted axes, a crystal reactor with a gold cage underneath,
        /// three engine pods under the wing roots, crystal spikes and orbiting star motes.</summary>
        public static Hull GenesisCelestial(SaucerKit k)
        {
            Hull h = Begin(k, "Saucer_015_GenesisCelestial");
            Material pearl = k.Pearl("GenesisPearl", new Color(0.97f, 0.96f, 1f), 0.95f, 0.5f);
            Material pearlWing = k.Pearl("GenesisWing", new Color(0.86f, 0.84f, 1f), 1.3f, 0.62f);
            Material gold = k.Lit("GenesisGold", new Color(1f, 0.8f, 0.38f), 1f, 0.88f, default, false);
            Material vein = k.Glow("GenesisVein", new Color(0.7f, 1.4f, 2.8f), 0.4f, 0.9f, false, "flow", new Vector2(0.6f, 0f), 1f);
            Material ringMat = k.Glow("GenesisRing", new Color(0.9f, 0.9f, 2.8f), 0.35f, 0.8f, true);
            Material ringMat2 = k.Glow("GenesisRing2", new Color(0.4f, 1.6f, 2.4f), 0.35f, 1.1f, true);
            Material crystal = k.Glass("GenesisCrystal", new Color(0.8f, 0.85f, 1f), new Color(0.9f, 1.1f, 2.6f), 0.35f, 0.9f, 0.9f);
            Material core = k.Glow("GenesisCore", new Color(1.8f, 1.9f, 3f), 0.3f, 1.2f);
            Material dark = k.Lit("GenesisDark", new Color(0.14f, 0.14f, 0.2f), 0.7f, 0.6f);

            ProcMesh body = P();
            SaucerKit.Sharp(body, pearl, new[]
            {
                new Vector2(0f, -0.335f), new Vector2(0.1f, -0.33f), new Vector2(0.2f, -0.305f), new Vector2(0.3f, -0.262f), new Vector2(0.355f, -0.232f),
                new Vector2(0.37f, -0.214f), new Vector2(0.36f, -0.198f), new Vector2(0.31f, -0.186f),
            }, 64);
            SaucerKit.Sharp(body, pearl, new[] { new Vector2(0.27f, -0.18f), new Vector2(0.285f, -0.172f), new Vector2(0.255f, -0.158f), new Vector2(0.2f, -0.152f), new Vector2(0.178f, -0.16f) }, 64);
            using (body.At(new Vector3(0f, -0.212f, 0f))) body.Torus(gold, 0.372f, 0.006f, 64, 6);
            using (body.At(new Vector3(0f, -0.182f, 0f))) body.Torus(gold, 0.29f, 0.005f, 64, 6);
            using (body.At(new Vector3(0f, -0.186f, 0f))) body.Torus(vein, 0.31f, 0.003f, 64, 4);
            using (body.At(new Vector3(0f, -0.25f, 0f))) body.Torus(vein, 0.33f, 0.003f, 64, 4);
            SaucerKit.Collar(body, gold, dark, 48, 0.162f);
            SaucerKit.Around(6, 30f, (a, q) =>
            {
                using (body.At(SaucerKit.Polar(0.235f, a, -0.16f), new Vector3(0f, -a, -18f))) body.Crystal(crystal, 0.011f, 0.04f, 0.008f, 6);
            });
            k.Part(h.Root.transform, "Body", body);

            Transform wings = k.Node(h.Root.transform, "CelestialWings", Vector3.zero);
            for (int i = 0; i < 6; i++)
            {
                float a = i * 60f;
                Transform pivot = k.Node(wings, "Wing" + i, SaucerKit.Polar(0.33f, a, -0.205f), new Vector3(0f, -a, 12f));
                ProcMesh pm = P();
                Blade(pm, pearlWing, 0.25f, 0.15f, 0.1f, 0.13f, 0.008f, 0.01f);
                using (pm.At(new Vector3(0f, 0.005f, 0f))) Blade(pm, gold, 0.24f, 0.02f, 0.096f, 0.13f, 0.006f, 0.006f);
                using (pm.At(new Vector3(0f, 0.007f, -0.032f))) Blade(pm, vein, 0.18f, 0.008f, 0.08f, 0.09f, 0.002f, 0.002f);
                using (pm.At(new Vector3(0f, 0.007f, 0.032f))) Blade(pm, vein, 0.16f, 0.008f, 0.07f, 0.16f, 0.002f, 0.002f);
                k.Part(pivot, "Wing", pm, default, default, "Saucer_015_Wing");
                h.Parts.Add(SaucerKit.Swing(pivot, Vector3.right, 6f, 0.16f));
            }

            Transform rings = k.Node(h.Root.transform, "EnergyRings", new Vector3(0f, -0.2f, 0f));
            for (int i = 0; i < 2; i++)
            {
                Transform tilt = k.Node(rings, "Tilt" + i, Vector3.zero, new Vector3(i == 0 ? 14f : -10f, i * 50f, i == 0 ? 6f : -8f));
                ProcMesh r = P();
                r.Torus(i == 0 ? ringMat : ringMat2, 0.44f + i * 0.035f, 0.005f, 72, 4);
                SaucerKit.Around(3, 0f, (a, q) => { using (r.At(SaucerKit.Polar(0.44f + i * 0.035f, a, 0f))) r.Sphere(core, 0.011f, 8, 6); });
                Transform rt = k.Part(tilt, "Ring", r, default, default, "Saucer_015_Ring" + i);
                h.Parts.Add(SaucerKit.Spin(rt, Vector3.up, i == 0 ? 22f : -16f));
            }

            ProcMesh reactor = P();
            using (reactor.At(new Vector3(0f, -0.36f, 0f), new Vector3(180f, 0f, 0f))) reactor.Crystal(crystal, 0.055f, 0.08f, 0.025f, 8);
            using (reactor.At(new Vector3(0f, -0.355f, 0f))) reactor.Sphere(core, 0.03f, 14, 8);
            for (int i = 0; i < 4; i++)
            {
                float ang = i * 90f * Mathf.Deg2Rad;
                reactor.Tube(gold, ProcMesh.Bezier(new Vector3(Mathf.Cos(ang) * 0.07f, -0.335f, Mathf.Sin(ang) * 0.07f),
                    new Vector3(Mathf.Cos(ang) * 0.075f, -0.38f, Mathf.Sin(ang) * 0.075f), new Vector3(Mathf.Cos(ang) * 0.04f, -0.43f, Mathf.Sin(ang) * 0.04f),
                    new Vector3(0f, -0.45f, 0f), 10), 0.004f, 6);
            }

            Transform rc = k.Part(h.Root.transform, "Reactor", reactor);
            h.Parts.Add(SaucerKit.Spin(rc, Vector3.up, 30f));

            SaucerKit.Around(3, 90f, (a, q) =>
            {
                ProcMesh pod = P();
                using (pod.At(Vector3.zero, new Vector3(0f, 0f, 0f))) pod.Cylinder(pearl, 0.032f, 0.026f, 0.05f, 16);
                using (pod.At(new Vector3(0f, -0.002f, 0f))) pod.Torus(gold, 0.032f, 0.005f, 16, 4);
                using (pod.At(new Vector3(0f, -0.003f, 0f))) pod.Cylinder(core, 0.024f, 0.024f, 0.003f, 16, true, true, false);
                k.Part(h.Root.transform, "EnginePod" + Mathf.RoundToInt(a), pod, SaucerKit.Polar(0.24f, a, -0.325f), default, "Saucer_015_EnginePod");
            });

            ParticleSystem stars = k.Particles(h.Root.transform, "FX_OrbitStars", k.ParticleGlow, new Vector3(0f, -0.2f, 0f), default, new Color(0.8f, 0.85f, 1f, 1f),
                new Color(1f, 0.85f, 0.5f, 1f), 10f, 18, new Vector2(1.4f, 2.2f), new Vector2(0f, 0.01f), new Vector2(0.007f, 0.016f),
                ParticleSystemShapeType.Circle, 0.5f);
            ParticleSystem.VelocityOverLifetimeModule orbit = stars.velocityOverLifetime;
            orbit.enabled = true;
            orbit.space = ParticleSystemSimulationSpace.Local;
            orbit.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f); // every orbital axis in the same (two-constant) mode
            orbit.orbitalY = new ParticleSystem.MinMaxCurve(0.8f, 1.2f);
            orbit.orbitalZ = new ParticleSystem.MinMaxCurve(0f, 0f);
            orbit.x = orbit.y = orbit.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            k.Particles(h.Root.transform, "FX_Propulsion", k.ParticleGlow, new Vector3(0f, -0.4f, 0f), new Vector3(90f, 0f, 0f), new Color(0.7f, 0.8f, 1f, 0.9f),
                new Color(1f, 0.85f, 0.5f, 0.8f), 14f, 18, new Vector2(0.4f, 0.7f), new Vector2(0.06f, 0.12f), new Vector2(0.02f, 0.045f),
                ParticleSystemShapeType.Circle, 0.06f);
            return End(k, h);
        }
    }
}
