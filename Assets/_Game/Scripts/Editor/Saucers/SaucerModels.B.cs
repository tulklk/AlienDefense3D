using AlienDefense.EditorTools.TowerModels;
using UnityEngine;

namespace AlienDefense.EditorTools.Saucers
{
    /// <summary>Galactic Saucer hull assemblies 06-10.</summary>
    public static partial class SaucerModels
    {
        /// <summary>Swept blade in its node's local space: root at the origin, reaching +X (outward), curling up and
        /// sweeping back (-Z), tapering to a tip. Thickness gives it a real edge.</summary>
        private static void Blade(ProcMesh pm, Material mat, float length, float rootWidth, float lift, float sweep, float thickness, float tipWidth = 0.006f)
        {
            pm.Surface(mat, (u, v) =>
            {
                float w = Mathf.Lerp(rootWidth, tipWidth, Mathf.Pow(u, 0.8f));
                float x = u * length;
                float y = lift * u * u;
                float z = (v - 0.5f) * w - sweep * u * u;
                return new Vector3(x, y, z);
            }, 10, 3, thickness);
        }

        // ------------------------------------------------------------------ 06 Inferno Phoenix (EPIC)

        /// <summary>Fire saucer: dark forged body with red-orange armour, molten seams that flow around the hull, a glowing
        /// thermal reactor underneath, five swept phoenix fins flaring backwards (gently flapping), gold edges, three
        /// exhaust nozzles, rising embers.</summary>
        public static Hull InfernoPhoenix(SaucerKit k)
        {
            Hull h = Begin(k, "Saucer_006_InfernoPhoenix");
            Material red = k.Lit("PhoenixRed", new Color(0.82f, 0.2f, 0.06f), 0.45f, 0.62f, new Vector2(10f, 2f));
            Material dark = k.Lit("PhoenixDark", new Color(0.14f, 0.11f, 0.1f), 0.7f, 0.5f);
            Material gold = k.Lit("PhoenixGold", new Color(1f, 0.7f, 0.25f), 0.95f, 0.75f, default, false);
            Material molten = k.Glow("PhoenixMolten", new Color(2.6f, 0.9f, 0.15f), 0.3f, 1.1f, false, "flow", new Vector2(0.35f, 0f));
            Material reactor = k.Glow("PhoenixReactor", new Color(3f, 1.3f, 0.3f), 0.35f, 1.6f);
            Material fin = k.Lit("PhoenixFin", new Color(0.95f, 0.36f, 0.08f), 0.4f, 0.65f, new Vector2(2f, 1f));

            ProcMesh body = P();
            SaucerKit.Sharp(body, dark, new[] { new Vector2(0f, -0.33f), new Vector2(0.14f, -0.33f), new Vector2(0.3f, -0.262f), new Vector2(0.36f, -0.232f) }, 56);
            SaucerKit.Sharp(body, red, new[]
            {
                new Vector2(0.36f, -0.232f), new Vector2(0.375f, -0.212f), new Vector2(0.362f, -0.192f), new Vector2(0.29f, -0.176f),
                new Vector2(0.23f, -0.165f), new Vector2(0.178f, -0.163f),
            }, 56, a => 1f + 0.025f * Mathf.Cos(5f * a));
            using (body.At(new Vector3(0f, -0.228f, 0f))) body.Torus(molten, 0.364f, 0.007f, 56, 6);
            using (body.At(new Vector3(0f, -0.178f, 0f))) body.Torus(molten, 0.27f, 0.004f, 48, 4);
            using (body.At(new Vector3(0f, -0.2f, 0f))) body.Torus(gold, 0.376f, 0.005f, 56, 6);
            SaucerKit.Collar(body, gold, dark);
            k.Part(h.Root.transform, "Body", body);

            Transform fins = k.Node(h.Root.transform, "PhoenixFins", Vector3.zero);
            float[] angles = { 200f, 235f, 270f, 305f, 340f };
            for (int i = 0; i < angles.Length; i++)
            {
                float a = angles[i];
                Transform f = k.Node(fins, "Fin" + i, SaucerKit.Polar(0.33f, a, -0.19f), new Vector3(0f, -a, 18f));
                ProcMesh pm = P();
                Blade(pm, fin, i == 2 ? 0.2f : 0.15f, 0.08f, 0.09f, 0.06f, 0.008f);
                using (pm.At(new Vector3(0.0f, 0.004f, 0f))) Blade(pm, molten, i == 2 ? 0.17f : 0.12f, 0.012f, 0.085f, 0.06f, 0.003f, 0.002f);
                k.Part(f, "Blade", pm, default, default, "Saucer_006_Fin" + (i == 2 ? "Long" : "Short"));
                h.Parts.Add(SaucerKit.Swing(f, Vector3.right, 4f, 0.4f, i * 0.12f));
            }

            ProcMesh nozzles = P();
            foreach (float a in new[] { 250f, 270f, 290f })
            {
                using (nozzles.At(SaucerKit.Polar(0.27f, a, -0.255f), new Vector3(0f, -a + 90f, 0f)))
                using (nozzles.At(Vector3.zero, new Vector3(100f, 0f, 0f)))
                {
                    nozzles.Cylinder(dark, 0.03f, 0.024f, 0.05f, 14);
                    using (nozzles.At(new Vector3(0f, 0.048f, 0f))) nozzles.Cylinder(reactor, 0.02f, 0.02f, 0.004f, 14);
                }
            }

            k.Part(h.Root.transform, "Exhausts", nozzles);
            ProcMesh core = P();
            using (core.At(new Vector3(0f, -0.335f, 0f))) core.Sphere(reactor, 0.065f, 18, 10);
            using (core.At(new Vector3(0f, -0.33f, 0f))) core.Torus(gold, 0.07f, 0.008f, 32, 6);
            Transform c = k.Part(h.Root.transform, "ThermalReactor", core);
            h.Parts.Add(SaucerKit.Pulse(c, 0.05f, 0.9f));

            k.Particles(h.Root.transform, "FX_Embers", k.ParticleSpark, new Vector3(0f, -0.2f, -0.2f), default, new Color(1f, 0.6f, 0.15f, 1f),
                new Color(1f, 0.3f, 0.05f, 0.9f), 10f, 16, new Vector2(0.8f, 1.3f), new Vector2(0.02f, 0.06f), new Vector2(0.008f, 0.016f),
                ParticleSystemShapeType.Circle, 0.3f, -0.06f, default, 0.06f);
            k.Particles(h.Root.transform, "FX_FireRing", k.ParticleFlame, new Vector3(0f, -0.36f, 0f), new Vector3(90f, 0f, 0f), new Color(1f, 0.55f, 0.15f, 0.7f),
                new Color(1f, 0.3f, 0.1f, 0.6f), 12f, 14, new Vector2(0.3f, 0.5f), new Vector2(0.08f, 0.14f), new Vector2(0.04f, 0.07f),
                ParticleSystemShapeType.Circle, 0.06f);
            return End(k, h);
        }

        // ------------------------------------------------------------------ 07 Tesla Overdrive (EPIC)

        /// <summary>Electric saucer: royal purple and silver, cyan circuit pathways running around and across the hull,
        /// four Tesla coils (helix + capacitor sphere) on the rim, blue crystal modules between them, a rear antenna mast
        /// with signal rings, a spinning generator ring underneath, small cyan sparks at the coil tops.</summary>
        public static Hull TeslaOverdrive(SaucerKit k)
        {
            Hull h = Begin(k, "Saucer_007_TeslaOverdrive");
            Material purple = k.Lit("TeslaPurple", new Color(0.32f, 0.16f, 0.72f), 0.55f, 0.66f, new Vector2(10f, 2f));
            Material silver = k.Lit("TeslaSilver", new Color(0.8f, 0.82f, 0.88f), 0.9f, 0.72f);
            Material dark = k.Lit("TeslaDark", new Color(0.1f, 0.1f, 0.16f), 0.6f, 0.45f);
            Material circuit = k.Glow("TeslaCircuit", new Color(0.3f, 1.6f, 2.6f), 0.45f, 2.2f, false, "flow", new Vector2(1.2f, 0f), 2f);
            Material coil = k.Lit("TeslaCopper", new Color(0.85f, 0.5f, 0.25f), 0.95f, 0.7f, default, false);
            Material cap = k.Glow("TeslaCapacitor", new Color(0.5f, 1.6f, 2.8f), 0.4f, 3f);
            Material crystal = k.Glass("TeslaCrystal", new Color(0.45f, 0.7f, 1f), new Color(0.4f, 0.9f, 2.2f), 0.35f, 0.85f, 0.8f);
            Material ring = k.Glow("TeslaGenerator", new Color(0.4f, 1.2f, 2.4f), 0.5f, 2.5f, true);

            ProcMesh body = P();
            SaucerKit.Sharp(body, dark, new[] { new Vector2(0f, -0.325f), new Vector2(0.13f, -0.325f), new Vector2(0.2f, -0.3f) }, 48);
            SaucerKit.Sharp(body, purple, new[]
            {
                new Vector2(0.2f, -0.3f), new Vector2(0.33f, -0.248f), new Vector2(0.37f, -0.226f), new Vector2(0.372f, -0.2f),
                new Vector2(0.34f, -0.182f),
            }, 56);
            SaucerKit.Sharp(body, silver, new[] { new Vector2(0.34f, -0.182f), new Vector2(0.25f, -0.166f), new Vector2(0.178f, -0.163f) }, 56);
            using (body.At(new Vector3(0f, -0.183f, 0f))) body.Torus(circuit, 0.335f, 0.004f, 56, 4);
            using (body.At(new Vector3(0f, -0.252f, 0f))) body.Torus(circuit, 0.32f, 0.004f, 56, 4);
            SaucerKit.Around(16, 11.25f, (a, q) =>
            {
                Vector3 p0 = SaucerKit.Polar(0.19f, a, -0.164f), p1 = SaucerKit.Polar(0.33f, a, -0.18f);
                float len = Vector3.Distance(p0, p1);
                using (body.At((p0 + p1) * 0.5f + Vector3.up * 0.002f, new Vector3(4f, 90f - a, 0f)))
                    body.Box(circuit, new Vector3(0.004f, 0.002f, len));
                using (body.At(p1 + Vector3.up * 0.002f)) body.Cylinder(circuit, 0.006f, 0.006f, 0.003f, 8);
            });
            SaucerKit.Collar(body, silver, dark);
            k.Part(h.Root.transform, "Body", body);

            Transform coils = k.Node(h.Root.transform, "TeslaCoils", Vector3.zero);
            SaucerKit.Around(4, 45f, (a, q) =>
            {
                Transform t = k.Node(coils, "Coil" + Mathf.RoundToInt(a), SaucerKit.Polar(0.3f, a, -0.185f));
                ProcMesh pm = P();
                pm.Cylinder(dark, 0.026f, 0.022f, 0.016f, 14);
                using (pm.At(new Vector3(0f, 0.016f, 0f))) pm.Cylinder(silver, 0.006f, 0.006f, 0.075f, 8);
                pm.Tube(coil, ProcMesh.Helix(0.013f, 0.022f, 0.078f, 6f, 60), 0.0028f, 5);
                using (pm.At(new Vector3(0f, 0.04f, 0f))) pm.Torus(silver, 0.018f, 0.0025f, 16, 4);
                k.Part(t, "Coil", pm, default, default, "Saucer_007_Coil");
                ProcMesh top = P();
                top.Sphere(cap, 0.016f, 14, 8);
                Transform s = k.Part(t, "Capacitor", top, new Vector3(0f, 0.098f, 0f), default, "Saucer_007_Capacitor");
                h.Parts.Add(SaucerKit.Pulse(s, 0.18f, 1.2f, a / 360f));
                k.Particles(t, "FX_Arc", k.ParticleSpark, new Vector3(0f, 0.098f, 0f), default, new Color(0.5f, 0.9f, 1f, 1f), new Color(1f, 1f, 1f, 1f),
                    5f, 6, new Vector2(0.12f, 0.22f), new Vector2(0.08f, 0.18f), new Vector2(0.008f, 0.016f), ParticleSystemShapeType.Sphere, 0.012f);
            });

            Transform crystals = k.Node(h.Root.transform, "Crystals", Vector3.zero);
            SaucerKit.Around(4, 0f, (a, q) =>
            {
                ProcMesh pm = P();
                using (pm.At(Vector3.zero, new Vector3(0f, 0f, -20f))) pm.Crystal(crystal, 0.022f, 0.05f, 0.016f, 6);
                Transform t = k.Part(crystals, "Crystal" + Mathf.RoundToInt(a), pm, SaucerKit.Polar(0.33f, a, -0.18f), new Vector3(0f, -a, 0f), "Saucer_007_Crystal");
                h.Parts.Add(SaucerKit.Bob(t, Vector3.up, 0.006f, 0.5f, a / 360f));
            });

            Transform mast = k.Node(h.Root.transform, "Antenna", new Vector3(0f, -0.168f, -0.24f));
            ProcMesh ant = P();
            ant.Cylinder(dark, 0.018f, 0.014f, 0.02f, 12);
            ant.Tube(silver, new[] { Vector3.zero, new Vector3(0f, 0.13f, -0.02f) }, 0.004f, 6);
            using (ant.At(new Vector3(0f, 0.135f, -0.021f))) ant.Sphere(cap, 0.008f, 8, 6);
            k.Part(mast, "Mast", ant, default, default, "Saucer_007_Mast");
            for (int i = 0; i < 3; i++)
            {
                ProcMesh r = P();
                r.Torus(circuit, 0.012f + i * 0.007f, 0.0018f, 20, 4);
                Transform rt = k.Part(mast, "SignalRing" + i, r, new Vector3(0f, 0.05f + i * 0.03f, -0.006f - i * 0.004f), new Vector3(-10f, 0f, 0f), "Saucer_007_Signal" + i);
                h.Parts.Add(SaucerKit.Pulse(rt, 0.3f, 1.4f, -i * 0.2f));
            }

            ProcMesh gen = P();
            gen.Torus(ring, 0.2f, 0.008f, 48, 6);
            SaucerKit.Around(6, 0f, (a, q) => { using (gen.At(SaucerKit.Polar(0.2f, a, 0f))) gen.Sphere(cap, 0.012f, 8, 6); });
            Transform g = k.Part(h.Root.transform, "Generator", gen, new Vector3(0f, -0.31f, 0f));
            h.Parts.Add(SaucerKit.Spin(g, Vector3.up, 90f));
            k.Particles(h.Root.transform, "FX_Propulsion", k.ParticleGlow, new Vector3(0f, -0.33f, 0f), new Vector3(90f, 0f, 0f), new Color(0.4f, 0.8f, 1f, 0.9f),
                new Color(0.7f, 0.5f, 1f, 0.7f), 12f, 16, new Vector2(0.4f, 0.7f), new Vector2(0.06f, 0.12f), new Vector2(0.02f, 0.04f),
                ParticleSystemShapeType.Circle, 0.2f);
            return End(k, h);
        }

        // ------------------------------------------------------------------ 08 Cryo Titan (EPIC)

        /// <summary>Ice saucer: deep blue / violet layered frost armour, a crown of real translucent ice crystals leaning
        /// out from the rim (faceted geometry, glass shader), crystal cooling modules, a glowing ice generator core,
        /// frost vapour and drifting ice particles.</summary>
        public static Hull CryoTitan(SaucerKit k)
        {
            Hull h = Begin(k, "Saucer_008_CryoTitan");
            Material blue = k.Lit("CryoBlue", new Color(0.12f, 0.22f, 0.58f), 0.5f, 0.7f, new Vector2(10f, 2f));
            Material violet = k.Lit("CryoViolet", new Color(0.36f, 0.26f, 0.7f), 0.45f, 0.72f, new Vector2(10f, 2f));
            Material frost = k.Lit("CryoFrost", new Color(0.86f, 0.94f, 1f), 0.1f, 0.85f, new Vector2(6f, 1f));
            Material dark = k.Lit("CryoDark", new Color(0.08f, 0.1f, 0.18f), 0.6f, 0.5f);
            Material ice = k.Glass("CryoIce", new Color(0.55f, 0.88f, 1f), new Color(0.5f, 1.4f, 2.4f), 0.32f, 0.88f, 0.9f);
            Material core = k.Glow("CryoCore", new Color(0.6f, 1.7f, 2.8f), 0.3f, 1.0f);
            Material flowIce = k.Glow("CryoFlow", new Color(0.4f, 1.2f, 2.2f), 0.4f, 0.8f, false, "flow", new Vector2(0.25f, 0f));

            ProcMesh body = P();
            SaucerKit.Sharp(body, dark, new[] { new Vector2(0f, -0.33f), new Vector2(0.12f, -0.33f), new Vector2(0.18f, -0.31f) }, 48);
            SaucerKit.Sharp(body, blue, new[]
            {
                new Vector2(0.18f, -0.31f), new Vector2(0.31f, -0.256f), new Vector2(0.36f, -0.232f), new Vector2(0.365f, -0.214f),
            }, 48, a => 1f + 0.03f * Mathf.Abs(Mathf.Sin(5f * a)));
            SaucerKit.Sharp(body, violet, new[]
            {
                new Vector2(0.365f, -0.214f), new Vector2(0.35f, -0.198f), new Vector2(0.3f, -0.186f), new Vector2(0.285f, -0.176f),
            }, 48, a => 1f + 0.03f * Mathf.Abs(Mathf.Sin(5f * a)));
            SaucerKit.Sharp(body, frost, new[] { new Vector2(0.285f, -0.176f), new Vector2(0.22f, -0.166f), new Vector2(0.178f, -0.163f) }, 48);
            using (body.At(new Vector3(0f, -0.226f, 0f))) body.Torus(flowIce, 0.362f, 0.005f, 56, 4);
            SaucerKit.Collar(body, frost, dark);
            k.Part(h.Root.transform, "Body", body);

            Transform crown = k.Node(h.Root.transform, "CrystalCrown", Vector3.zero);
            for (int i = 0; i < 10; i++)
            {
                float a = i * 36f + 18f;
                bool tall = i % 2 == 0;
                ProcMesh pm = P();
                using (pm.At(Vector3.zero, new Vector3(0f, 0f, -28f))) pm.Crystal(ice, tall ? 0.038f : 0.028f, tall ? 0.15f : 0.095f, 0.03f, 6, 0.3f);
                using (pm.At(new Vector3(0.022f, 0f, 0.012f), new Vector3(10f, 0f, -45f))) pm.Crystal(ice, 0.014f, 0.045f, 0.01f, 5);
                Transform t = k.Part(crown, "Shard" + i, pm, SaucerKit.Polar(0.31f, a, -0.19f), new Vector3(0f, -a, 0f), "Saucer_008_Shard" + (tall ? "Tall" : "Short"));
                h.Parts.Add(SaucerKit.Pulse(t, 0.025f, 0.35f, i * 0.1f));
            }

            Transform modules = k.Node(h.Root.transform, "CoolingModules", Vector3.zero);
            SaucerKit.Around(4, 0f, (a, q) =>
            {
                ProcMesh pm = P();
                pm.BevelBox(violet, new Vector3(0.07f, 0.03f, 0.05f), 0.01f);
                using (pm.At(new Vector3(0f, 0.016f, 0f))) pm.Cylinder(core, 0.012f, 0.012f, 0.006f, 12);
                for (int i = 0; i < 3; i++) using (pm.At(new Vector3(-0.022f + i * 0.022f, 0.014f, 0.02f))) pm.Box(frost, new Vector3(0.012f, 0.008f, 0.004f));
                k.Part(modules, "Module" + Mathf.RoundToInt(a), pm, SaucerKit.Polar(0.24f, a, -0.172f), new Vector3(-6f, 90f - a, 0f), "Saucer_008_Module");
            });

            ProcMesh gen = P();
            using (gen.At(new Vector3(0f, -0.34f, 0f), new Vector3(180f, 0f, 0f))) gen.Crystal(ice, 0.06f, 0.06f, 0.02f, 8);
            using (gen.At(new Vector3(0f, -0.335f, 0f))) gen.Sphere(core, 0.035f, 14, 8);
            using (gen.At(new Vector3(0f, -0.33f, 0f))) gen.Torus(flowIce, 0.11f, 0.006f, 40, 4);
            Transform g = k.Part(h.Root.transform, "IceGenerator", gen);
            h.Parts.Add(SaucerKit.Spin(g, Vector3.up, -25f));
            k.Particles(h.Root.transform, "FX_Frost", k.ParticleSmoke, new Vector3(0f, -0.25f, 0f), default, new Color(0.8f, 0.95f, 1f, 0.3f),
                new Color(0.6f, 0.8f, 1f, 0.2f), 5f, 8, new Vector2(0.9f, 1.4f), new Vector2(0.01f, 0.03f), new Vector2(0.06f, 0.1f),
                ParticleSystemShapeType.Circle, 0.34f, 0.01f, default, 0.04f);
            k.Particles(h.Root.transform, "FX_Snow", k.ParticleGlow, new Vector3(0f, -0.15f, 0f), default, new Color(0.85f, 0.95f, 1f, 1f),
                new Color(0.6f, 0.9f, 1f, 0.9f), 8f, 14, new Vector2(1f, 1.6f), new Vector2(0.01f, 0.03f), new Vector2(0.006f, 0.012f),
                ParticleSystemShapeType.Circle, 0.36f, 0.03f, default, 0.05f);
            return End(k, h);
        }

        // ------------------------------------------------------------------ 09 Phantom Eclipse (LEGENDARY)

        /// <summary>Stealth saucer: low hexagonal obsidian silhouette in two stacked plates turned 30 degrees, faceted
        /// (flat-shaded) armour, emerald and violet energy seams, three folded stealth blades at the tail that slowly
        /// unfold, a holographic scan ring and dark shadow motes.</summary>
        public static Hull PhantomEclipse(SaucerKit k)
        {
            Hull h = Begin(k, "Saucer_009_PhantomEclipse");
            Material obsidian = k.Lit("EclipseObsidian", new Color(0.07f, 0.07f, 0.09f), 0.85f, 0.82f, new Vector2(6f, 1f));
            Material plate = k.Lit("EclipsePlate", new Color(0.16f, 0.15f, 0.2f), 0.8f, 0.7f, new Vector2(6f, 1f));
            Material emerald = k.Glow("EclipseEmerald", new Color(0.2f, 2.2f, 1.0f), 0.4f, 0.9f, false, "flow", new Vector2(0.4f, 0f), 1f);
            Material violet = k.Glow("EclipseViolet", new Color(1.2f, 0.4f, 2.4f), 0.35f, 0.7f);
            Material holo = k.Glow("EclipseHolo", new Color(0.2f, 1.4f, 0.9f), 0.6f, 1.6f, true);
            Material dark = k.Lit("EclipseDark", new Color(0.04f, 0.04f, 0.05f), 0.6f, 0.5f);

            ProcMesh body = P();
            SaucerKit.Sharp(body, obsidian, new[]
            {
                new Vector2(0f, -0.3f), new Vector2(0.16f, -0.3f), new Vector2(0.36f, -0.236f), new Vector2(0.41f, -0.218f), new Vector2(0.4f, -0.206f),
            }, 6, null, 20f, false);
            SaucerKit.Sharp(body, plate, new[]
            {
                new Vector2(0.4f, -0.206f), new Vector2(0.3f, -0.19f), new Vector2(0.2f, -0.176f), new Vector2(0.178f, -0.168f),
            }, 6, null, 20f, false);
            using (body.At(new Vector3(0f, -0.004f, 0f), new Vector3(0f, 30f, 0f)))
            {
                SaucerKit.Sharp(body, obsidian, new[]
                {
                    new Vector2(0.3f, -0.205f), new Vector2(0.33f, -0.2f), new Vector2(0.3f, -0.184f), new Vector2(0.22f, -0.172f), new Vector2(0.178f, -0.166f),
                }, 6, null, 20f, false);
            }

            using (body.At(new Vector3(0f, -0.212f, 0f))) body.Lathe(emerald, new[] { new Vector2(0.404f, -0.002f), new Vector2(0.404f, 0.002f) }, 6, null, false);
            using (body.At(new Vector3(0f, -0.21f, 0f), new Vector3(0f, 30f, 0f))) body.Lathe(violet, new[] { new Vector2(0.322f, 0.004f), new Vector2(0.322f, 0.008f) }, 6, null, false);
            SaucerKit.Collar(body, plate, dark, 6, 0.162f);
            k.Part(h.Root.transform, "Body", body);

            Transform fins = k.Node(h.Root.transform, "StealthBlades", Vector3.zero);
            float[] angles = { 240f, 270f, 300f };
            for (int i = 0; i < 3; i++)
            {
                Transform f = k.Node(fins, "Blade" + i, SaucerKit.Polar(0.3f, angles[i], -0.2f), new Vector3(0f, -angles[i], 6f));
                ProcMesh pm = P();
                Blade(pm, plate, 0.16f, 0.07f, 0.02f, 0.08f, 0.006f, 0.004f);
                using (pm.At(new Vector3(0f, 0.004f, 0f))) Blade(pm, emerald, 0.13f, 0.008f, 0.018f, 0.08f, 0.002f, 0.002f);
                k.Part(f, "Blade", pm, default, default, "Saucer_009_Blade");
                h.Parts.Add(SaucerKit.Swing(f, Vector3.up, 9f, 0.12f, i * 0.08f));
            }

            // six raised kite armour plates with emerald light seams around them, and two rear stealth spires
            ProcMesh plates = P();
            var kite = new System.Collections.Generic.List<Vector2> { new Vector2(0.2f, 0f), new Vector2(0.29f, 0.075f), new Vector2(0.385f, 0f), new Vector2(0.29f, -0.075f) };
            var seam = kite.ConvertAll(p => new Vector2(0.29f + (p.x - 0.29f) * 1.08f, p.y * 1.14f));
            SaucerKit.Around(6, 0f, (a, q) =>
            {
                using (plates.At(new Vector3(0f, -0.2f, 0f), new Vector3(0f, -a, 0f)))
                using (plates.At(Vector3.zero, new Vector3(0f, 0f, 9f)))
                {
                    using (plates.At(new Vector3(0f, -0.004f, 0f))) plates.Extrude(emerald, seam, 0.012f);
                    plates.Extrude(plate, kite, 0.016f, 0.008f);
                }
            });
            foreach (float side in new[] { -1f, 1f })
            {
                var spire = new System.Collections.Generic.List<Vector2> { new Vector2(0f, -0.05f), new Vector2(0.07f, 0.035f), new Vector2(0.0f, 0.02f) };
                using (plates.At(new Vector3(side * 0.1f, -0.178f, -0.2f), new Vector3(0f, 90f + side * 12f, 90f)))
                    plates.Extrude(obsidian, spire, 0.008f, 0.002f);
                using (plates.At(new Vector3(side * 0.1f, -0.176f, -0.2f), new Vector3(0f, 90f + side * 12f, 90f)))
                using (plates.At(new Vector3(0f, -0.001f, 0f))) plates.Extrude(violet, spire.ConvertAll(p => p * 0.6f + new Vector2(0.01f, 0.004f)), 0.01f);
            }

            k.Part(h.Root.transform, "ArmorPlates", plates);

            ProcMesh holoRing = P();
            holoRing.Torus(holo, 0.43f, 0.0035f, 6, 3);
            Transform hr = k.Part(h.Root.transform, "ShowcaseOnly_HoloScan", holoRing, new Vector3(0f, -0.27f, 0f));
            h.Parts.Add(SaucerKit.Bob(hr, Vector3.up, 0.06f, 0.2f));
            h.Parts.Add(SaucerKit.Spin(hr, Vector3.up, 20f));

            ProcMesh under = P();
            using (under.At(new Vector3(0f, -0.304f, 0f))) under.Lathe(violet, new[] { new Vector2(0.1f, 0f), new Vector2(0.09f, 0.004f) }, 6, null, false);
            using (under.At(new Vector3(0f, -0.306f, 0f))) under.Cylinder(emerald, 0.05f, 0.05f, 0.004f, 6, false);
            k.Part(h.Root.transform, "PropulsionCore", under);
            k.Particles(h.Root.transform, "FX_Shadow", k.ParticleSmoke, new Vector3(0f, -0.3f, 0f), new Vector3(90f, 0f, 0f), new Color(0.1f, 0.05f, 0.15f, 0.45f),
                new Color(0.05f, 0.2f, 0.12f, 0.35f), 5f, 8, new Vector2(0.8f, 1.2f), new Vector2(0.03f, 0.07f), new Vector2(0.06f, 0.1f),
                ParticleSystemShapeType.Circle, 0.25f, 0f, default, 0.04f);
            k.Particles(h.Root.transform, "FX_Propulsion", k.ParticleGlow, new Vector3(0f, -0.31f, 0f), new Vector3(90f, 0f, 0f), new Color(0.2f, 1f, 0.6f, 0.9f),
                new Color(0.7f, 0.3f, 1f, 0.8f), 10f, 14, new Vector2(0.4f, 0.7f), new Vector2(0.06f, 0.12f), new Vector2(0.015f, 0.03f),
                ParticleSystemShapeType.Circle, 0.05f);
            return End(k, h);
        }

        // ------------------------------------------------------------------ 10 Pharaoh Ascendant (LEGENDARY)

        /// <summary>Ancient alien temple-ship: stepped ziggurat terraces in gold and bronze, a lapis-blue band of glowing
        /// engraved glyphs, curved ceremonial ribs arching over the hull, emerald crystal inserts, four floating relic
        /// obelisks circling the rim, golden dust and a gold propulsion ring.</summary>
        public static Hull PharaohAscendant(SaucerKit k)
        {
            Hull h = Begin(k, "Saucer_010_PharaohAscendant");
            Material gold = k.Lit("PharaohGold", new Color(1f, 0.76f, 0.3f), 0.95f, 0.78f, new Vector2(12f, 2f));
            Material bronze = k.Lit("PharaohBronze", new Color(0.62f, 0.38f, 0.18f), 0.9f, 0.6f, new Vector2(12f, 2f));
            Material lapis = k.Lit("PharaohLapis", new Color(0.1f, 0.22f, 0.62f), 0.3f, 0.7f, new Vector2(10f, 1f));
            Material glyph = k.Glow("PharaohGlyphs", new Color(0.4f, 1.4f, 2.4f), 0.35f, 0.9f, false, "glyphs", new Vector2(0.06f, 0f));
            Material emerald = k.Glass("PharaohEmerald", new Color(0.3f, 1f, 0.55f), new Color(0.3f, 1.8f, 0.8f), 0.4f, 0.9f, 0.8f);
            Material sun = k.Glow("PharaohSun", new Color(2.6f, 1.9f, 0.6f), 0.3f, 0.8f);
            Material dark = k.Lit("PharaohDark", new Color(0.12f, 0.09f, 0.06f), 0.6f, 0.4f);

            ProcMesh body = P();
            SaucerKit.Sharp(body, bronze, new[]
            {
                new Vector2(0f, -0.345f), new Vector2(0.1f, -0.345f), new Vector2(0.1f, -0.33f), new Vector2(0.2f, -0.33f), new Vector2(0.2f, -0.3f),
                new Vector2(0.3f, -0.3f), new Vector2(0.3f, -0.262f), new Vector2(0.38f, -0.25f),
            }, 48, null, 20f);
            SaucerKit.Sharp(body, gold, new[]
            {
                new Vector2(0.38f, -0.25f), new Vector2(0.395f, -0.236f), new Vector2(0.395f, -0.222f), new Vector2(0.36f, -0.21f),
                new Vector2(0.33f, -0.21f), new Vector2(0.33f, -0.193f), new Vector2(0.27f, -0.19f), new Vector2(0.27f, -0.175f),
                new Vector2(0.21f, -0.172f), new Vector2(0.21f, -0.163f), new Vector2(0.178f, -0.163f),
            }, 48, null, 20f);
            using (body.At(new Vector3(0f, -0.229f, 0f))) body.Band(glyph, 0.3965f, -0.006f, 0.006f, 48, 6f);
            SaucerKit.Collar(body, gold, dark, 48, 0.162f);
            SaucerKit.Around(8, 22.5f, (a, q) =>
            {
                using (body.At(SaucerKit.Polar(0.3f, a, -0.183f), new Vector3(0f, -a, 0f))) body.Crystal(emerald, 0.012f, 0.012f, 0.006f, 4);
            });
            k.Part(h.Root.transform, "Body", body);

            ProcMesh lapisBand = P();
            using (lapisBand.At(new Vector3(0f, -0.212f, 0f))) lapisBand.Torus(lapis, 0.362f, 0.006f, 48, 6);
            using (lapisBand.At(new Vector3(0f, -0.258f, 0f))) lapisBand.Torus(lapis, 0.34f, 0.007f, 48, 6);
            k.Part(h.Root.transform, "LapisBands", lapisBand);

            ProcMesh ribs = P();
            SaucerKit.Around(4, 45f, (a, q) =>
            {
                Vector3 p0 = SaucerKit.Polar(0.34f, a, -0.2f), p1 = SaucerKit.Polar(0.24f, a, -0.12f), p2 = SaucerKit.Polar(0.17f, a, -0.15f);
                ribs.Tube(gold, ProcMesh.Bezier(p0, p0 + Vector3.up * 0.07f, p1 + Vector3.up * 0.02f, p2, 12), 0.007f, 8, true, 0.005f);
                using (ribs.At(p1 + Vector3.up * 0.022f)) ribs.Sphere(sun, 0.008f, 8, 6);
            });
            k.Part(h.Root.transform, "CeremonialRibs", ribs);

            Transform relics = k.Node(h.Root.transform, "FloatingRelics", Vector3.zero);
            h.Parts.Add(SaucerKit.Spin(relics, Vector3.up, 14f));
            SaucerKit.Around(4, 0f, (a, q) =>
            {
                ProcMesh pm = P();
                using (pm.At(Vector3.zero, new Vector3(0f, 45f, 0f))) pm.Crystal(gold, 0.018f, 0.05f, 0.022f, 4);
                using (pm.At(new Vector3(0f, 0.01f, 0f))) pm.Torus(lapis, 0.022f, 0.003f, 16, 4);
                using (pm.At(new Vector3(0f, -0.026f, 0f))) pm.Sphere(sun, 0.006f, 8, 6);
                Transform t = k.Part(relics, "Relic" + Mathf.RoundToInt(a), pm, SaucerKit.Polar(0.45f, a, -0.15f), default, "Saucer_010_Relic");
                h.Parts.Add(SaucerKit.Bob(t, Vector3.up, 0.012f, 0.35f, a / 360f));
            });

            ProcMesh under = P();
            using (under.At(new Vector3(0f, -0.35f, 0f))) under.Torus(sun, 0.07f, 0.008f, 32, 6);
            using (under.At(new Vector3(0f, -0.355f, 0f), new Vector3(180f, 0f, 0f))) under.Crystal(emerald, 0.035f, 0.05f, 0.01f, 4);
            Transform u = k.Part(h.Root.transform, "SunCore", under);
            h.Parts.Add(SaucerKit.Spin(u, Vector3.up, 35f));
            k.Particles(h.Root.transform, "FX_GoldDust", k.ParticleGlow, new Vector3(0f, -0.2f, 0f), default, new Color(1f, 0.85f, 0.4f, 1f),
                new Color(1f, 0.7f, 0.2f, 0.8f), 8f, 14, new Vector2(1f, 1.6f), new Vector2(0.01f, 0.03f), new Vector2(0.006f, 0.014f),
                ParticleSystemShapeType.Circle, 0.42f, -0.02f, default, 0.04f);
            k.Particles(h.Root.transform, "FX_Propulsion", k.ParticleGlow, new Vector3(0f, -0.36f, 0f), new Vector3(90f, 0f, 0f), new Color(1f, 0.8f, 0.3f, 0.9f),
                new Color(0.4f, 0.8f, 1f, 0.7f), 12f, 16, new Vector2(0.4f, 0.7f), new Vector2(0.06f, 0.12f), new Vector2(0.02f, 0.04f),
                ParticleSystemShapeType.Circle, 0.06f);
            return End(k, h);
        }
    }
}
