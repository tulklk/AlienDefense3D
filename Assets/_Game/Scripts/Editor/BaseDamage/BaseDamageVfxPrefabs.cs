using System.IO;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.EditorTools.BaseDamage
{
    /// <summary>Particle prefabs of the base damage VFX. Sizes are in HQ-local metres (the HQ root is scaled ~0.9 per
    /// level; systems use Hierarchy scaling). Flames are local (they sit on the hull), smoke / embers are world space so
    /// released puffs rise straight up. Budgets are bounded by maxParticles on every system.</summary>
    public static class BaseDamageVfxPrefabs
    {
        public const string PrefabDir = "Assets/_Game/Prefabs/Vfx/BaseDamage";
        public const string FirePath = PrefabDir + "/PF_BaseDamage_Fire.prefab";
        public const string SmokePath = PrefabDir + "/PF_BaseDamage_Smoke.prefab";
        public const string EmbersPath = PrefabDir + "/PF_BaseDamage_Embers.prefab";
        public const string SparksPath = PrefabDir + "/PF_BaseDamage_ElectricalSparks.prefab";
        public const string ShockwavePath = PrefabDir + "/PF_BaseDamage_Shockwave.prefab";
        public const string ExplosionPath = PrefabDir + "/PF_BaseDamage_Explosion.prefab";
        public const string SitePath = PrefabDir + "/PF_BaseDamage_FireSite.prefab";
        public const string SiteLitePath = PrefabDir + "/PF_BaseDamage_FireSiteLite.prefab";

        public static void BuildAll()
        {
            Directory.CreateDirectory(PrefabDir);
            Save(BuildFire(null), FirePath);
            Save(BuildSmoke(null), SmokePath);
            Save(BuildEmbers(null), EmbersPath);
            Save(BuildSparks(null), SparksPath);
            Save(BuildShockwave(null), ShockwavePath);
            Save(BuildExplosion(), ExplosionPath);
            Save(BuildSite(), SitePath);
            Save(BuildSiteLite(), SiteLitePath);
            AssetDatabase.SaveAssets();
        }

        private static void Save(GameObject go, string path)
        {
            PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
        }

        // ------------------------------------------------------------------ generic system

        private static ParticleSystem Sys(string name, Transform parent, Material mat, bool world, bool loop, int max)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.loop = loop;
            main.duration = loop ? 2f : 1f;
            main.simulationSpace = world ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = max;
            main.startRotation = 0f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.alignment = ParticleSystemRenderSpace.View;
            r.maxParticleSize = 2f;
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = false;
            ParticleSystem.EmissionModule em = ps.emission;
            em.rateOverTime = 0f;
            return ps;
        }

        private static ParticleSystem.MinMaxCurve Range(float a, float b) => new ParticleSystem.MinMaxCurve(a, b);

        private static AnimationCurve Curve(params float[] tv)
        {
            var keys = new Keyframe[tv.Length / 2];
            for (int i = 0; i < keys.Length; i++) keys[i] = new Keyframe(tv[i * 2], tv[i * 2 + 1]);
            var c = new AnimationCurve(keys);
            for (int i = 0; i < keys.Length; i++) c.SmoothTangents(i, 0f);
            return c;
        }

        private static Gradient Grad(Color[] colors, float[] colorTimes, float[] alphas, float[] alphaTimes)
        {
            var g = new Gradient();
            var ck = new GradientColorKey[colors.Length];
            for (int i = 0; i < colors.Length; i++) ck[i] = new GradientColorKey(colors[i], colorTimes[i]);
            var ak = new GradientAlphaKey[alphas.Length];
            for (int i = 0; i < alphas.Length; i++) ak[i] = new GradientAlphaKey(alphas[i], alphaTimes[i]);
            g.SetKeys(ck, ak);
            return g;
        }

        private static void Flipbook(ParticleSystem ps, int x, int y, bool randomStart, float cycles, bool rowMode = false)
        {
            ParticleSystem.TextureSheetAnimationModule t = ps.textureSheetAnimation;
            t.enabled = true;
            t.numTilesX = x;
            t.numTilesY = y;
            t.animation = rowMode ? ParticleSystemAnimationType.SingleRow : ParticleSystemAnimationType.WholeSheet;
            if (rowMode) t.rowMode = ParticleSystemAnimationRowMode.Random;
            t.cycleCount = Mathf.Max(1, Mathf.RoundToInt(cycles));
            if (cycles <= 0f) t.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            t.startFrame = randomStart ? new ParticleSystem.MinMaxCurve(0f, x * y - 1) : new ParticleSystem.MinMaxCurve(0f);
        }

        private static void Cone(ParticleSystem ps, float angle, float radius, Vector3 position)
        {
            ParticleSystem.ShapeModule s = ps.shape;
            s.enabled = true;
            s.shapeType = ParticleSystemShapeType.Cone;
            s.angle = angle;
            s.radius = radius;
            s.rotation = new Vector3(-90f, 0f, 0f); // cone axis = up
            s.position = position;
            s.radiusThickness = 1f;
        }

        private static void Sphere(ParticleSystem ps, float radius, Vector3 position, bool hemisphereUp = false)
        {
            ParticleSystem.ShapeModule s = ps.shape;
            s.enabled = true;
            s.shapeType = hemisphereUp ? ParticleSystemShapeType.Hemisphere : ParticleSystemShapeType.Sphere;
            s.radius = radius;
            s.position = position;
            if (hemisphereUp) s.rotation = new Vector3(-90f, 0f, 0f);
        }

        private static void Noise(ParticleSystem ps, float strength, float frequency, float scroll)
        {
            ParticleSystem.NoiseModule n = ps.noise;
            n.enabled = true;
            n.strength = strength;
            n.frequency = frequency;
            n.scrollSpeed = scroll;
            n.damping = true;
            n.quality = ParticleSystemNoiseQuality.Low; // mobile
            n.octaveCount = 1;
        }

        private static void Burst(ParticleSystem ps, int min, int max)
        {
            ParticleSystem.EmissionModule em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)min, (short)max) });
        }

        // ------------------------------------------------------------------ continuous: fire

        /// <summary>Layered fire: core licks (toon flipbook), larger red-orange outer flames, rising wisps, warm glow.</summary>
        public static GameObject BuildFire(Transform parent)
        {
            ParticleSystem core = Sys("Flame_Core", parent, BaseDamageVfxArt.FlameMat, false, true, 26);
            var m = core.main;
            m.startLifetime = Range(0.6f, 1.0f);
            m.startSpeed = Range(0.7f, 1.3f);
            m.startSize = Range(1.6f, 2.3f);
            m.startRotation = Range(-0.14f, 0.14f);
            m.startColor = Color.white;
            ParticleSystem.EmissionModule em = core.emission;
            em.rateOverTime = 12f;
            Cone(core, 9f, 0.28f, Vector3.zero);
            Flipbook(core, 4, 4, false, 1f);
            ParticleSystem.SizeOverLifetimeModule sol = core.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, Curve(0f, 0.55f, 0.3f, 1f, 1f, 0.75f));
            ParticleSystem.ColorOverLifetimeModule col = core.colorOverLifetime;
            col.enabled = true;
            col.color = Grad(new[] { Color.white, Color.white }, new[] { 0f, 1f }, new[] { 0f, 1f, 1f, 0f }, new[] { 0f, 0.1f, 0.72f, 1f });
            Noise(core, 0.18f, 1.3f, 0.7f);
            core.GetComponent<ParticleSystemRenderer>().sortingFudge = -12f;

            ParticleSystem outer = Sys("Flame_Outer", core.transform, BaseDamageVfxArt.FlameMat, false, true, 16);
            m = outer.main;
            m.startLifetime = Range(0.8f, 1.2f);
            m.startSpeed = Range(0.4f, 0.8f);
            m.startSize = Range(2.3f, 3.1f);
            m.startRotation = Range(-0.2f, 0.2f);
            m.startColor = new Color(1f, 0.62f, 0.45f, 0.88f); // redder, softer silhouette around the core
            em = outer.emission;
            em.rateOverTime = 7f;
            Cone(outer, 12f, 0.32f, new Vector3(0f, -0.05f, 0f));
            Flipbook(outer, 4, 4, true, 1f);
            sol = outer.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, Curve(0f, 0.5f, 0.35f, 1f, 1f, 0.8f));
            col = outer.colorOverLifetime;
            col.enabled = true;
            col.color = Grad(new[] { Color.white, new Color(1f, 0.7f, 0.6f) }, new[] { 0f, 1f }, new[] { 0f, 0.9f, 0.7f, 0f }, new[] { 0f, 0.12f, 0.6f, 1f });
            Noise(outer, 0.22f, 1f, 0.5f);
            outer.GetComponent<ParticleSystemRenderer>().sortingFudge = -8f;

            ParticleSystem wisps = Sys("Wisp_Licks", core.transform, BaseDamageVfxArt.FlameAddMat, true, true, 20);
            m = wisps.main;
            m.startLifetime = Range(0.4f, 0.7f);
            m.startSpeed = Range(1.3f, 2.1f);
            m.startSize = Range(0.55f, 0.85f);
            m.startColor = new Color(1f, 0.72f, 0.32f, 0.85f);
            em = wisps.emission;
            em.rateOverTime = 7f;
            Cone(wisps, 18f, 0.25f, new Vector3(0f, 0.35f, 0f));
            Flipbook(wisps, 4, 4, true, 1f);
            col = wisps.colorOverLifetime;
            col.enabled = true;
            col.color = Grad(new[] { Color.white, new Color(1f, 0.45f, 0.2f) }, new[] { 0f, 1f }, new[] { 0f, 1f, 0f }, new[] { 0f, 0.2f, 1f });
            Noise(wisps, 0.5f, 1.6f, 1f);
            wisps.GetComponent<ParticleSystemRenderer>().sortingFudge = -14f;

            ParticleSystem glow = Sys("Glow_Fire", core.transform, BaseDamageVfxArt.GlowMat, false, true, 6);
            m = glow.main;
            m.startLifetime = Range(0.55f, 0.85f);
            m.startSpeed = 0f;
            m.startSize = Range(3.6f, 4.6f);
            m.startColor = new Color(1f, 0.5f, 0.14f, 0.38f); // localised warm illumination, no real light
            em = glow.emission;
            em.rateOverTime = 4f;
            Sphere(glow, 0.05f, new Vector3(0f, 0.35f, 0f));
            col = glow.colorOverLifetime;
            col.enabled = true;
            col.color = Grad(new[] { Color.white, Color.white }, new[] { 0f, 1f }, new[] { 0f, 1f, 0f }, new[] { 0f, 0.4f, 1f });
            glow.GetComponent<ParticleSystemRenderer>().sortingFudge = 5f;
            glow.GetComponent<ParticleSystemRenderer>().maxParticleSize = 3f;

            core.gameObject.name = parent == null ? "PF_BaseDamage_Fire" : "Flame_Core";
            return core.gameObject;
        }

        // ------------------------------------------------------------------ continuous: smoke

        /// <summary>Dark charcoal puffs warmed by the fire at birth, expanding and fading as they rise; a softer lighter layer
        /// widens higher up. Alpha capped so the battlefield stays readable.</summary>
        public static GameObject BuildSmoke(Transform parent)
        {
            ParticleSystem dark = Sys("Smoke_Dark", parent, BaseDamageVfxArt.SmokeMat, true, true, 26);
            var m = dark.main;
            m.startLifetime = Range(2.6f, 4.2f);
            m.startSpeed = 0f;
            m.startSize = Range(2.0f, 2.9f);
            m.startRotation = Range(0f, Mathf.PI * 2f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.13f, 0.12f, 0.14f, 1f), new Color(0.21f, 0.2f, 0.22f, 0.96f));
            ParticleSystem.EmissionModule em = dark.emission;
            em.rateOverTime = 5.4f;
            Sphere(dark, 0.3f, new Vector3(0f, 0.9f, 0f));
            ParticleSystem.VelocityOverLifetimeModule vel = dark.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = Range(-0.22f, 0.32f);
            vel.y = Range(0.85f, 1.35f);
            vel.z = Range(-0.2f, 0.2f);
            ParticleSystem.RotationOverLifetimeModule rot = dark.rotationOverLifetime;
            rot.enabled = true;
            rot.z = Range(-0.25f, 0.25f);
            ParticleSystem.SizeOverLifetimeModule sol = dark.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, Curve(0f, 0.55f, 0.35f, 1.05f, 1f, 2.1f));
            ParticleSystem.ColorOverLifetimeModule col = dark.colorOverLifetime;
            col.enabled = true;
            col.color = Grad(new[] { new Color(1f, 0.62f, 0.4f), Color.white, new Color(1.0f, 1.0f, 1.0f) }, new[] { 0f, 0.25f, 1f },
                new[] { 0f, 1f, 0.9f, 0f }, new[] { 0f, 0.07f, 0.5f, 1f });
            Flipbook(dark, 2, 2, true, 0f);
            Noise(dark, 0.22f, 0.45f, 0.25f);
            var r = dark.GetComponent<ParticleSystemRenderer>();
            r.sortingFudge = 20f;
            r.maxParticleSize = 3f;

            ParticleSystem soft = Sys("Smoke_Soft", dark.transform, BaseDamageVfxArt.SmokeMat, true, true, 10);
            m = soft.main;
            m.startLifetime = Range(3.4f, 4.8f);
            m.startSpeed = 0f;
            m.startSize = Range(2.4f, 3.2f);
            m.startRotation = Range(0f, Mathf.PI * 2f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.3f, 0.29f, 0.31f, 0.6f), new Color(0.4f, 0.39f, 0.41f, 0.5f));
            em = soft.emission;
            em.rateOverTime = 1.6f;
            Sphere(soft, 0.35f, new Vector3(0f, 1.5f, 0f));
            vel = soft.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = Range(-0.3f, 0.4f);
            vel.y = Range(0.65f, 0.95f);
            vel.z = Range(-0.3f, 0.3f);
            rot = soft.rotationOverLifetime;
            rot.enabled = true;
            rot.z = Range(-0.18f, 0.18f);
            sol = soft.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, Curve(0f, 0.6f, 1f, 2.3f));
            col = soft.colorOverLifetime;
            col.enabled = true;
            col.color = Grad(new[] { Color.white, Color.white }, new[] { 0f, 1f }, new[] { 0f, 1f, 0f }, new[] { 0f, 0.2f, 1f });
            Flipbook(soft, 2, 2, true, 0f);
            Noise(soft, 0.3f, 0.35f, 0.2f);
            r = soft.GetComponent<ParticleSystemRenderer>();
            r.sortingFudge = 24f;
            r.maxParticleSize = 3f;

            dark.gameObject.name = parent == null ? "PF_BaseDamage_Smoke" : "Smoke_Dark";
            return dark.gameObject;
        }

        // ------------------------------------------------------------------ continuous: embers

        public static GameObject BuildEmbers(Transform parent)
        {
            ParticleSystem em = Sys("Ember_Float", parent, BaseDamageVfxArt.SparkMat, true, true, 30);
            var m = em.main;
            m.startLifetime = Range(1.2f, 2.2f);
            m.startSpeed = Range(0.8f, 1.7f);
            m.startSize = Range(0.14f, 0.26f);
            m.gravityModifier = -0.08f;
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.35f), new Color(1f, 0.5f, 0.12f));
            ParticleSystem.EmissionModule e = em.emission;
            e.rateOverTime = 9f;
            Cone(em, 26f, 0.4f, new Vector3(0f, 0.4f, 0f));
            ParticleSystem.ColorOverLifetimeModule col = em.colorOverLifetime;
            col.enabled = true;
            col.color = Grad(new[] { Color.white, new Color(1f, 0.45f, 0.15f) }, new[] { 0f, 1f }, new[] { 0f, 1f, 1f, 0f }, new[] { 0f, 0.1f, 0.6f, 1f });
            Noise(em, 0.7f, 1.4f, 0.8f);
            var r = em.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch; // short glowing trails
            r.velocityScale = 0.06f;
            r.lengthScale = 1.6f;
            r.sortingFudge = -16f;
            ParticleSystem.TrailModule trail = em.trails;
            trail.enabled = false; // stretched billboards are cheaper than trails
            em.gameObject.name = parent == null ? "PF_BaseDamage_Embers" : "Ember_Float";
            return em.gameObject;
        }

        // ------------------------------------------------------------------ bursts: electrical failure

        public static GameObject BuildSparks(Transform parent)
        {
            ParticleSystem sparks = Sys("Spark_Burst", parent, BaseDamageVfxArt.SparkMat, true, false, 24);
            var m = sparks.main;
            m.duration = 0.4f;
            m.startLifetime = Range(0.22f, 0.5f);
            m.startSpeed = Range(2.4f, 5f);
            m.startSize = Range(0.1f, 0.17f);
            m.gravityModifier = 1.3f;
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.75f, 0.97f, 1f), new Color(0.4f, 0.8f, 1f));
            Burst(sparks, 9, 16);
            Sphere(sparks, 0.12f, Vector3.zero, true);
            ParticleSystem.ColorOverLifetimeModule col = sparks.colorOverLifetime;
            col.enabled = true;
            col.color = Grad(new[] { Color.white, new Color(0.3f, 0.6f, 1f) }, new[] { 0f, 1f }, new[] { 1f, 0f }, new[] { 0.5f, 1f });
            var r = sparks.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.07f;
            r.lengthScale = 2.2f;
            r.sortingFudge = -20f;

            ParticleSystem arc = Sys("Spark_Arc", sparks.transform, BaseDamageVfxArt.ArcMat, false, false, 4);
            m = arc.main;
            m.duration = 0.4f;
            m.startLifetime = Range(0.1f, 0.2f);
            m.startSpeed = 0f;
            m.startSize = Range(1.5f, 2.2f);
            m.startRotation = Range(0f, Mathf.PI * 2f);
            m.startColor = new Color(0.6f, 0.92f, 1f, 1f);
            Burst(arc, 1, 2);
            Sphere(arc, 0.15f, Vector3.zero);
            Flipbook(arc, 1, 4, true, 0f, true);
            col = arc.colorOverLifetime;
            col.enabled = true;
            col.color = Grad(new[] { Color.white, Color.white }, new[] { 0f, 1f }, new[] { 1f, 0.6f, 0f }, new[] { 0f, 0.5f, 1f });
            arc.GetComponent<ParticleSystemRenderer>().sortingFudge = -21f;

            ParticleSystem flash = Sys("Spark_Flash", sparks.transform, BaseDamageVfxArt.GlowMat, false, false, 2);
            m = flash.main;
            m.duration = 0.4f;
            m.startLifetime = 0.16f;
            m.startSpeed = 0f;
            m.startSize = 1.8f;
            m.startColor = new Color(0.45f, 0.85f, 1f, 0.75f);
            Burst(flash, 1, 1);
            col = flash.colorOverLifetime;
            col.enabled = true;
            col.color = Grad(new[] { Color.white, Color.white }, new[] { 0f, 1f }, new[] { 1f, 0f }, new[] { 0f, 1f });

            sparks.gameObject.name = parent == null ? "PF_BaseDamage_ElectricalSparks" : "Spark_Burst";
            return sparks.gameObject;
        }

        // ------------------------------------------------------------------ one-shot: shockwave + explosion

        public static GameObject BuildShockwave(Transform parent)
        {
            ParticleSystem ring = Sys("Shockwave_Ring", parent, BaseDamageVfxArt.RingMat, false, false, 2);
            var m = ring.main;
            m.duration = 0.8f;
            m.startLifetime = 0.65f;
            m.startSpeed = 0f;
            m.startSize = 10f;
            m.startColor = new Color(0.55f, 0.9f, 1f, 0.95f);
            Burst(ring, 1, 1);
            ParticleSystem.SizeOverLifetimeModule sol = ring.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, Curve(0f, 0.08f, 0.5f, 0.75f, 1f, 1f));
            ParticleSystem.ColorOverLifetimeModule col = ring.colorOverLifetime;
            col.enabled = true;
            col.color = Grad(new[] { Color.white, new Color(0.7f, 0.5f, 1f) }, new[] { 0f, 1f }, new[] { 1f, 0.8f, 0f }, new[] { 0f, 0.45f, 1f });
            var r = ring.GetComponent<ParticleSystemRenderer>();
            r.alignment = ParticleSystemRenderSpace.World;
            r.renderMode = ParticleSystemRenderMode.HorizontalBillboard; // flat energy ring on the ground plane
            r.maxParticleSize = 6f;
            ring.gameObject.name = parent == null ? "PF_BaseDamage_Shockwave" : "Shockwave_Ring";
            return ring.gameObject;
        }

        /// <summary>Destruction: reactor flash, fireball, energy arcs, sparks, decorative debris (gravity, no collision,
        /// gone in ~2 s), dark blast smoke and the energy shockwave. One shot - no loop.</summary>
        public static GameObject BuildExplosion()
        {
            ParticleSystem flash = Sys("PF_BaseDamage_Explosion", null, BaseDamageVfxArt.GlowMat, false, false, 2);
            var m = flash.main;
            m.duration = 2f;
            m.startLifetime = 0.35f;
            m.startSpeed = 0f;
            m.startSize = 8f;
            m.startColor = new Color(1f, 0.92f, 0.7f, 1f);
            Burst(flash, 1, 1);
            ParticleSystem.ColorOverLifetimeModule col = flash.colorOverLifetime;
            col.enabled = true;
            col.color = Grad(new[] { Color.white, new Color(1f, 0.6f, 0.2f) }, new[] { 0f, 1f }, new[] { 1f, 0f }, new[] { 0f, 1f });
            flash.GetComponent<ParticleSystemRenderer>().maxParticleSize = 6f;
            Transform root = flash.transform;

            ParticleSystem fire = Sys("Blast_Fireball", root, BaseDamageVfxArt.FlameMat, true, false, 14);
            m = fire.main;
            m.duration = 2f;
            m.startLifetime = Range(0.6f, 1.1f);
            m.startSpeed = Range(1.6f, 4f);
            m.startSize = Range(2f, 3.4f);
            m.startRotation = Range(0f, Mathf.PI * 2f);
            Burst(fire, 10, 14);
            Sphere(fire, 1f, Vector3.zero);
            Flipbook(fire, 4, 4, false, 1f);
            col = fire.colorOverLifetime;
            col.enabled = true;
            col.color = Grad(new[] { Color.white, new Color(1f, 0.5f, 0.3f) }, new[] { 0f, 1f }, new[] { 1f, 1f, 0f }, new[] { 0f, 0.5f, 1f });
            ParticleSystem.LimitVelocityOverLifetimeModule lim = fire.limitVelocityOverLifetime;
            lim.enabled = true;
            lim.limit = 0.6f;
            lim.dampen = 0.15f;
            fire.GetComponent<ParticleSystemRenderer>().maxParticleSize = 4f;

            ParticleSystem smoke = Sys("Blast_Smoke", root, BaseDamageVfxArt.SmokeMat, true, false, 12);
            m = smoke.main;
            m.duration = 2f;
            m.startDelay = 0.12f;
            m.startLifetime = Range(2.6f, 4f);
            m.startSpeed = Range(0.8f, 2.2f);
            m.startSize = Range(2.4f, 3.8f);
            m.startRotation = Range(0f, Mathf.PI * 2f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.1f, 0.09f, 0.1f, 0.78f), new Color(0.22f, 0.2f, 0.22f, 0.7f));
            Burst(smoke, 9, 12);
            Sphere(smoke, 1.2f, new Vector3(0f, 0.5f, 0f));
            ParticleSystem.VelocityOverLifetimeModule vel = smoke.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = Range(-0.15f, 0.15f); // all three axes in the same (two-constants) mode
            vel.y = Range(0.6f, 1.1f);
            vel.z = Range(-0.15f, 0.15f);
            ParticleSystem.SizeOverLifetimeModule sol = smoke.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, Curve(0f, 0.6f, 1f, 1.7f));
            col = smoke.colorOverLifetime;
            col.enabled = true;
            col.color = Grad(new[] { new Color(1f, 0.55f, 0.3f), Color.white }, new[] { 0f, 0.3f }, new[] { 0f, 1f, 0.7f, 0f }, new[] { 0f, 0.1f, 0.6f, 1f });
            Flipbook(smoke, 2, 2, true, 0f);
            lim = smoke.limitVelocityOverLifetime;
            lim.enabled = true;
            lim.limit = 0.9f;
            lim.dampen = 0.2f;
            smoke.GetComponent<ParticleSystemRenderer>().sortingFudge = 20f;
            smoke.GetComponent<ParticleSystemRenderer>().maxParticleSize = 4f;

            ParticleSystem sparks = Sys("Blast_Sparks", root, BaseDamageVfxArt.SparkMat, true, false, 40);
            m = sparks.main;
            m.duration = 2f;
            m.startLifetime = Range(0.4f, 0.9f);
            m.startSpeed = Range(5f, 10f);
            m.startSize = Range(0.07f, 0.14f);
            m.gravityModifier = 1f;
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.9f, 0.5f), new Color(1f, 0.55f, 0.15f));
            Burst(sparks, 30, 40);
            Sphere(sparks, 0.6f, Vector3.zero, true);
            var sr = sparks.GetComponent<ParticleSystemRenderer>();
            sr.renderMode = ParticleSystemRenderMode.Stretch;
            sr.velocityScale = 0.05f;
            sr.lengthScale = 2f;

            ParticleSystem debris = Sys("Blast_Debris", root, BaseDamageVfxArt.DebrisMat, true, false, 14);
            m = debris.main;
            m.duration = 2f;
            m.startLifetime = Range(1.1f, 1.7f);
            m.startSpeed = Range(4f, 8f);
            m.startSize = Range(0.22f, 0.48f);
            m.startRotation = Range(0f, Mathf.PI * 2f);
            m.gravityModifier = 2.2f;
            Burst(debris, 10, 14);
            Cone(debris, 42f, 0.8f, new Vector3(0f, 0.4f, 0f));
            Flipbook(debris, 2, 2, true, 0f);
            ParticleSystem.RotationOverLifetimeModule rot = debris.rotationOverLifetime;
            rot.enabled = true;
            rot.z = Range(-6f, 6f);
            col = debris.colorOverLifetime;
            col.enabled = true;
            col.color = Grad(new[] { Color.white, Color.white }, new[] { 0f, 1f }, new[] { 1f, 1f, 0f }, new[] { 0f, 0.8f, 1f });
            // decorative only: no collision module, no physics objects

            ParticleSystem arcs = Sys("Blast_Arcs", root, BaseDamageVfxArt.ArcMat, false, false, 6);
            m = arcs.main;
            m.duration = 2f;
            m.startLifetime = Range(0.18f, 0.32f);
            m.startSpeed = 0f;
            m.startSize = Range(2f, 3.2f);
            m.startRotation = Range(0f, Mathf.PI * 2f);
            m.startColor = new Color(0.6f, 0.9f, 1f, 1f);
            ParticleSystem.EmissionModule aem = arcs.emission;
            aem.SetBursts(new[] { new ParticleSystem.Burst(0f, 3, 4), new ParticleSystem.Burst(0.25f, 2, 3) });
            Sphere(arcs, 1.2f, new Vector3(0f, 0.6f, 0f));
            Flipbook(arcs, 1, 4, true, 0f, true);

            GameObject wave = BuildShockwave(root);
            wave.transform.localPosition = new Vector3(0f, -1.4f, 0f); // on the deck
            return flash.gameObject;
        }

        // ------------------------------------------------------------------ composed burning site

        /// <summary>One burning site = fire + smoke + embers under a silent root system (Play / Stop cascade to children).</summary>
        public static GameObject BuildSite()
        {
            ParticleSystem root = Sys("PF_BaseDamage_FireSite", null, BaseDamageVfxArt.GlowMat, false, true, 1);
            root.GetComponent<ParticleSystemRenderer>().enabled = false;
            ParticleSystem.EmissionModule em = root.emission;
            em.enabled = false;
            Nested(FirePath, root.transform, "Fire");
            Nested(SmokePath, root.transform, "Smoke");
            Nested(EmbersPath, root.transform, "Embers");
            return root.gameObject;
        }

        /// <summary>Burning compound building (hangar, reactor, labs, towers...): the same look with fewer layers and a
        /// smaller budget - core + outer flames + glow, dark smoke, a few embers (no wisps, no soft smoke layer).</summary>
        public static GameObject BuildSiteLite()
        {
            ParticleSystem root = Sys("PF_BaseDamage_FireSiteLite", null, BaseDamageVfxArt.GlowMat, false, true, 1);
            root.GetComponent<ParticleSystemRenderer>().enabled = false;
            ParticleSystem.EmissionModule em = root.emission;
            em.enabled = false;
            GameObject fire = BuildFire(root.transform);
            Object.DestroyImmediate(fire.transform.Find("Wisp_Licks").gameObject);
            GameObject smoke = BuildSmoke(root.transform);
            Object.DestroyImmediate(smoke.transform.Find("Smoke_Soft").gameObject);
            BuildEmbers(root.transform);
            foreach (ParticleSystem ps in root.GetComponentsInChildren<ParticleSystem>(true))
            {
                if (ps == root) continue;
                ParticleSystem.EmissionModule e = ps.emission;
                e.rateOverTimeMultiplier *= 0.7f;
                ParticleSystem.MainModule m = ps.main;
                m.maxParticles = Mathf.Max(4, Mathf.RoundToInt(m.maxParticles * 0.6f));
            }

            return root.gameObject;
        }

        private static void Nested(string prefabPath, Transform parent, string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = name.StartsWith("Fire") ? "Flame_Core" : name.StartsWith("Smoke") ? "Smoke_Dark" : "Ember_Float";
            go.transform.localPosition = Vector3.zero;
        }
    }
}
