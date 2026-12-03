using System;
using System.Collections.Generic;
using System.IO;
using AlienDefense.EditorTools.UfoCockpit;
using AlienDefense.Meta.Saucers;
using AlienDefense.Player;
using AlienDefense.Player.Saucers;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace AlienDefense.EditorTools.Saucers
{
    /// <summary>AlienDefense/Setup/54. Build Saucer Tractor Beams. Visual only - nothing here touches the capture radius,
    /// rate or targets. Builds:
    /// - 14 SaucerBeamProfiles (Galactic Scout keeps the authored identity-green beam: profile disabled);
    /// - rarity layers: Rare = a second coloured stream, Epic = elemental rising particles, Legendary = + rotating ground
    ///   seal, Mythic = + vortex particles and a second counter-rotating seal. Every system is bounded (<= 18 particles),
    ///   local space, no lights, rising from the beam base and converging inward as it climbs (the pull);
    /// - procedural particle sprites + seal textures (Art/UFO/Saucers/Beam), additive particle materials copied from
    ///   the Base Damage VFX glow material;
    /// - the Hangar beam preview (SaucerBeamPreview) on UFO_ProfilePreview, copied from the gameplay beam's cone and
    ///   ground glow (same meshes / materials / proportions);
    /// - a review sheet of the 15 beams. Idempotent; refuses in Play mode. Run after 51 (and before 53 for card art).</summary>
    public static class SaucerBeamBuilder
    {
        public const string BeamDir = SaucerKit.ArtRoot + "/Beam";
        public const string FxDir = "Assets/_Game/Prefabs/Player/Saucers/BeamFx";
        private const string GlowTemplate = "Assets/_Game/Art/VFX/BaseDamage/Materials/M_BD_Glow.mat";
        private const string RingMaterialPath = "Assets/_Game/Art/Materials/VFX/MAT_TractorBeam_GroundRing.mat";

        private static Color C(float r, float g, float b, float a = 1f) => new Color(r, g, b, a);

        [MenuItem("AlienDefense/Setup/54. Build Saucer Tractor Beams")]
        private static void Menu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[SaucerBeams] exit Play mode first"); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Debug.Log(Build());
        }

        public static string Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "ABORT: exit Play mode first";
            var catalog = AssetDatabase.LoadAssetAtPath<SaucerCatalog>(SaucerBuilder.CatalogPath);
            if (catalog == null || catalog.Count != 15) return "ABORT: run menu 51 first";
            Directory.CreateDirectory(BeamDir);
            Directory.CreateDirectory(FxDir);
            var report = new List<string>();
            var mats = new Mats();
            for (int i = 0; i < catalog.Count; i++)
            {
                SaucerDefinition def = catalog.Saucers[i];
                SaucerBeamProfile profile = Profile(i, def, mats);
                def.EditorSetBeam(profile);
                EditorUtility.SetDirty(def);
                report.Add(def.Id + " " + def.DisplayName + " (" + def.Rarity + "): " + (profile.Enabled ? Describe(profile) : "default identity-green beam"));
            }

            AssetDatabase.SaveAssets();
            report.Add(MountPreview());
            report.Add(Capture(catalog));
            AssetDatabase.SaveAssets();
            return "[SaucerBeams]\n  " + string.Join("\n  ", report);
        }

        private static string Describe(SaucerBeamProfile p) =>
            "beam " + ColorUtility.ToHtmlStringRGB(p.DisplayColor) + ", ring " + ColorUtility.ToHtmlStringRGB(p.Ring) +
            " ripple x" + p.RippleSpeed.ToString("0.00") + (p.Rim != null ? ", rim" : "") + (p.Aura != null ? ", aura" : "") +
            (p.RingFx != null ? ", ring fx" : "") + (p.ThemeFx != null ? ", theme fx " + p.ThemeFx.name : "") +
            (p.Seal != null ? ", seal" : "") + (p.SealInner != null ? " x2" : "");


        // ================================================================== art

        private sealed class Mats
        {
            public readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();
            public readonly Dictionary<string, Texture2D> Textures = new Dictionary<string, Texture2D>();
        }

        private static Texture2D CachedTex(Mats mats, string key, Func<Texture2D> make)
        {
            if (!mats.Textures.TryGetValue(key, out Texture2D t) || t == null)
            {
                t = make();
                mats.Textures[key] = t;
            }

            return t;
        }

        /// <summary>Per-saucer coloured copy of an additive layer material (rim / aura).</summary>
        private static Material Tinted(Mats m, string name, Texture2D tex, Color color)
        {
            Material mat = Additive(m, name, tex);
            mat.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(mat);
            return mat;
        }


        private static Material Additive(Mats mats, string name, Texture2D tex)
        {
            if (mats.Cache.TryGetValue(name, out Material cached)) return cached;
            string path = BeamDir + "/M_Beam_" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(AssetDatabase.LoadAssetAtPath<Material>(GlowTemplate));
                AssetDatabase.CreateAsset(m, path);
            }

            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", Color.white);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            mats.Cache[name] = m;
            return m;
        }

        private static Texture2D Tex(string name, int n, Func<float, float, float> alpha)
        {
            string path = BeamDir + "/T_Beam_" + name + ".png";
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                float a = Mathf.Clamp01(alpha(u, v));
                px[x + y * n] = new Color(1f, 1f, 1f, a);
            }

            var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            t.SetPixels(px);
            t.Apply();
            File.WriteAllBytes(path, t.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.alphaIsTransparency = true;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.mipmapEnabled = true;
            TextureImporterPlatformSettings android = imp.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = Mathf.Min(n, 256);
            android.format = TextureImporterFormat.ASTC_6x6;
            imp.SetPlatformTextureSettings(android);
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static float Soft(float d, float w) => Mathf.Clamp01(1f - d / w);
        private static float Line(float d, float w) => Mathf.Clamp01(1f - Mathf.Abs(d) / w);

        // ---- particle sprites (white, alpha shape; tinted by the particle colour)
        private static Texture2D Hex() => Tex("Hex", 128, (u, v) =>
        {
            float a = Mathf.Atan2(v, u), r = Mathf.Sqrt(u * u + v * v);
            float hex = Mathf.Cos(Mathf.PI / 6f) / Mathf.Cos(Mathf.Repeat(a, Mathf.PI / 3f) - Mathf.PI / 6f) * 0.7f;
            return Line(r - hex, 0.09f) + Soft(r, 0.35f) * 0.35f;
        });

        private static Texture2D Bubble() => Tex("Bubble", 128, (u, v) =>
        {
            float r = Mathf.Sqrt(u * u + v * v);
            float hl = Soft(Mathf.Sqrt((u + 0.3f) * (u + 0.3f) + (v - 0.32f) * (v - 0.32f)), 0.18f);
            return Line(r - 0.72f, 0.1f) + Soft(r, 0.75f) * 0.22f + hl;
        });

        private static Texture2D Petal() => Tex("Petal", 128, (u, v) =>
        {
            float x = u / 0.42f, y = v / 0.85f;
            float d = x * x + y * y * (1f + 0.5f * y);
            return Soft(d, 1f) * 1.4f;
        });

        private static Texture2D Snowflake() => Tex("Snowflake", 128, (u, v) =>
        {
            float r = Mathf.Sqrt(u * u + v * v), a = Mathf.Atan2(v, u);
            float arm = Mathf.Abs(Mathf.Sin(a * 3f)) < 0.12f / Mathf.Max(r, 0.12f) ? 1f : 0f;
            float branch = Mathf.Abs(Mathf.Sin(a * 3f + 0.9f)) < 0.07f / Mathf.Max(r, 0.1f) && r > 0.35f && r < 0.65f ? 1f : 0f;
            return (Mathf.Max(arm, branch) * Soft(r, 0.92f) * 1.6f) + Soft(r, 0.2f);
        });

        private static Texture2D Diamond() => Tex("Diamond", 128, (u, v) =>
        {
            float d = Mathf.Abs(u) / 0.55f + Mathf.Abs(v) / 0.9f;
            return Soft(d, 1f) * 1.5f + Line(d - 1.05f, 0.08f) * 0.6f;
        });

        private static Texture2D Star4() => Tex("Star4", 128, (u, v) =>
        {
            float r = Mathf.Sqrt(u * u + v * v);
            float cross = Mathf.Max(Soft(Mathf.Abs(u), 0.08f) * Soft(Mathf.Abs(v), 0.9f), Soft(Mathf.Abs(v), 0.08f) * Soft(Mathf.Abs(u), 0.9f));
            return cross + Soft(r, 0.35f) * 1.2f;
        });

        private static Texture2D Bolt() => Tex("Bolt", 128, (u, v) =>
        {
            float x = Mathf.Abs(Mathf.Repeat(v * 2.2f + 1f, 2f) - 1f) * 0.6f - 0.3f; // zig-zag spine
            return Line(u - x, 0.09f) * Soft(Mathf.Abs(v), 0.95f) * 1.6f;
        });

        private static Texture2D Streak() => Tex("Streak", 128, (u, v) => Soft(Mathf.Abs(u), 0.22f) * Soft(Mathf.Abs(v), 0.95f) * 1.4f);

        private static Texture2D Mote() => Tex("Mote", 64, (u, v) => { float r = Mathf.Sqrt(u * u + v * v); return Soft(r, 1f) * Soft(r, 1f) * 1.3f + Soft(r, 0.25f); });

        // ---- ground seals (256, rings + style pattern), UV-centred on the ground glow quad
        private static Texture2D Seal(string name, int style) => Tex("Seal_" + name, 256, (u, v) =>
        {
            float r = Mathf.Sqrt(u * u + v * v) / 0.9f, a = Mathf.Atan2(v, u);
            float rings = Line(r - 0.98f, 0.025f) + Line(r - 0.86f, 0.012f) * 0.8f;
            float p = 0f;
            switch (style)
            {
                case 0: // hex void: hexagon + 6 spokes
                {
                    float hex = Mathf.Cos(Mathf.PI / 6f) / Mathf.Cos(Mathf.Repeat(a, Mathf.PI / 3f) - Mathf.PI / 6f) * 0.62f;
                    p = Line(r - hex, 0.02f) + (Mathf.Abs(Mathf.Sin(a * 3f)) < 0.03f && r > 0.62f && r < 0.86f ? 0.8f : 0f);
                    break;
                }
                case 1: // ancient glyph ring: ticks + diamonds
                    p = (Mathf.Repeat(a / (Mathf.PI * 2f) * 24f, 1f) < 0.12f && r > 0.88f && r < 0.96f ? 1f : 0f)
                        + Line(r - 0.6f, 0.015f) + (Mathf.Abs(Mathf.Repeat(a / (Mathf.PI * 2f) * 8f, 1f) - 0.5f) * 0.4f + Mathf.Abs(r - 0.73f) < 0.06f ? 0.9f : 0f);
                    break;
                case 2: // infernal: flame teeth
                    p = (r > 0.62f && r < 0.62f + 0.18f * Mathf.Pow(Mathf.Abs(Mathf.Sin(a * 6f)), 3f) ? 0.9f : 0f) + Line(r - 0.6f, 0.02f);
                    break;
                case 3: // sunburst
                    p = (Mathf.Pow(Mathf.Abs(Mathf.Sin(a * 12f)), 12f) > 0.5f && r > 0.35f && r < 0.84f ? 0.8f : 0f) + Line(r - 0.32f, 0.02f);
                    break;
                case 4: // chevrons
                    p = Mathf.Repeat(a / (Mathf.PI * 2f) * 16f + r * 2f, 1f) < 0.18f && r > 0.62f && r < 0.84f ? 0.9f : 0f;
                    break;
                case 5: // rune circle
                    p = Line(r - 0.7f, 0.015f) + (Mathf.Repeat(a / (Mathf.PI * 2f) * 5f, 1f) < 0.06f && r < 0.86f ? 0.9f : 0f);
                    break;
                case 6: // celestial: orbits + stars
                    p = Line(r - 0.7f, 0.01f) + Line(r - 0.5f, 0.01f) * 0.7f + (Mathf.Repeat(a / (Mathf.PI * 2f) * 7f, 1f) < 0.05f && Mathf.Abs(r - 0.7f) < 0.06f ? 1f : 0f);
                    break;
                default: // inner petal ring / inner star
                    p = Mathf.Pow(Mathf.Abs(Mathf.Cos(a * (style == 7 ? 4f : 5f))), 6f) > r * 1.05f ? 0.7f : 0f;
                    break;
            }

            return (rings + p) * (r < 1.02f ? 1f : 0f);
        });

        // ---- capture-ring layers. Drawn in the ring texture's own space: T_BeamGroundRing puts its bright rim at
        // r = 0.9 of the quad (UFOTractorBeamVisual.RingTextureRimRadius), so these sit just inside / on that rim.
        private static float Dash(float t, float count, float duty, float r, float r0, float w) =>
            (Mathf.Repeat(t * count, 1f) < duty ? 1f : 0f) * Line(r - r0, w);

        /// <summary>count small separate diamond markers centred on radius r0 (half-size in texture units).</summary>
        private static float Notches(float t, float count, float r, float r0, float size)
        {
            float along = Mathf.Abs(Mathf.Repeat(t * count + 0.5f, 1f) - 0.5f) * (Mathf.PI * 2f * r / count); // arc distance to the nearest marker
            float d = along / (size * 0.6f) + Mathf.Abs(r - r0) / size;
            return Mathf.Clamp01((1f - d) * 6f);
        }

        /// <summary>Rotating rim. style 0 Rare: dashes + hairline; 1 Epic: + outer ticks; 2 Legendary: + double
        /// line + outward notches; 3 Mythic: double dash track + notches + inner marks.</summary>
        private static Texture2D RimTex(int style) => Tex("RingRim" + style, 256, (u, v) =>
        {
            float r = Mathf.Sqrt(u * u + v * v), t = Mathf.Atan2(v, u) / (Mathf.PI * 2f);
            float a;
            switch (style)
            {
                case 0:
                    a = Dash(t, 24f, 0.55f, r, 0.835f, 0.018f) + Line(r - 0.79f, 0.006f) * 0.45f;
                    break;
                case 1:
                    a = Dash(t, 32f, 0.5f, r, 0.835f, 0.018f) + Line(r - 0.79f, 0.006f) * 0.55f
                        + (Mathf.Repeat(t * 12f, 1f) < 0.07f && r > 0.93f && r < 0.985f ? 0.9f : 0f);
                    break;
                case 2:
                    a = Dash(t, 36f, 0.6f, r, 0.835f, 0.02f) + Line(r - 0.775f, 0.007f) * 0.75f + Line(r - 0.755f, 0.005f) * 0.5f
                        + Notches(t, 8f, r, 0.952f, 0.036f);
                    break;
                default:
                    a = Dash(t, 48f, 0.5f, r, 0.84f, 0.016f) + Dash(t + 0.03f, 16f, 0.35f, r, 0.775f, 0.014f)
                        + Line(r - 0.805f, 0.005f) * 0.6f + Notches(t, 12f, r, 0.952f, 0.034f)
                        + (Mathf.Repeat(t * 12f + 0.5f, 1f) < 0.05f && r > 0.7f && r < 0.75f ? 0.8f : 0f);
                    break;
            }

            return a * (r < 0.995f ? 1f : 0f);
        });

        /// <summary>Soft glow filling the ring, brightest just inside the rim, zero at the quad border.</summary>
        private static Texture2D AuraTex() => Tex("RingAura", 128, (u, v) =>
        {
            float r = Mathf.Sqrt(u * u + v * v);
            float body = 0.1f + 0.9f * Mathf.Pow(Mathf.Clamp01(r / 0.9f), 4f);
            return body * Mathf.Clamp01((0.905f - r) / 0.05f);
        });

        // ================================================================== theme particles

        private struct Ps
        {
            public string Name;
            public Material Mat;
            public Color A, B;
            public float Rate, Rise, Size, Life, Radius, Inward, Spin, Orbit, Stretch;
            public int Max;
            public bool Edge;
        }

        private static GameObject FxPrefab(string name, params Ps[] systems)
        {
            var root = new GameObject(name);
            try
            {
                foreach (Ps s in systems) AddSystem(root.transform, s);
                return PrefabUtility.SaveAsPrefabAsset(root, FxDir + "/" + name + ".prefab");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AddSystem(Transform parent, Ps s)
        {
            var go = new GameObject(s.Name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.prewarm = true;
            main.duration = 3f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(s.Life * 0.8f, s.Life * 1.15f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0.15f);
            main.startSize = new ParticleSystem.MinMaxCurve(s.Size * 0.7f, s.Size * 1.2f);
            main.startColor = new ParticleSystem.MinMaxGradient(s.A, s.B);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.maxParticles = Mathf.Min(18, s.Max);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = s.Rate;
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.rotation = new Vector3(90f, 0f, 0f); // flat on the ground
            shape.radius = s.Radius; // FRACTION of the visual beam radius (scaled at runtime)
            shape.radiusThickness = s.Edge ? 0f : 1f; // Edge: spawn on the rim only (ring-edge particles)
            ParticleSystem.VelocityOverLifetimeModule vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.y = new ParticleSystem.MinMaxCurve(s.Rise * 0.85f, s.Rise * 1.15f); // ground -> UFO
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.radial = new ParticleSystem.MinMaxCurve(-s.Inward, -s.Inward * 0.6f); // converge inward while rising (the pull)
            vel.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.orbitalY = new ParticleSystem.MinMaxCurve(s.Orbit, s.Orbit * 1.2f);
            vel.orbitalZ = new ParticleSystem.MinMaxCurve(0f, 0f);
            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.85f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            ParticleSystem.SizeOverLifetimeModule sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.7f, 1f, 0.35f)); // shrink as it is pulled in
            if (s.Spin != 0f)
            {
                ParticleSystem.RotationOverLifetimeModule rot = ps.rotationOverLifetime;
                rot.enabled = true;
                rot.z = new ParticleSystem.MinMaxCurve(-s.Spin * Mathf.Deg2Rad, s.Spin * Mathf.Deg2Rad);
            }

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = s.Mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.maxParticleSize = 0.12f;
            if (s.Stretch > 0f)
            {
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.velocityScale = s.Stretch;
                r.lengthScale = 1.5f;
            }
        }

        private static Ps P(string name, Material mat, Color a, Color b, float rate, float size, float radius, float rise = 2.1f, float life = 1.55f, float inward = 0.5f,
            float spin = 0f, float orbit = 0f, float stretch = 0f, int max = 14, bool edge = false) =>
            new Ps { Name = name, Mat = mat, A = a, B = b, Rate = rate, Size = size, Radius = radius, Rise = rise, Life = life, Inward = inward, Spin = spin, Orbit = orbit, Stretch = stretch, Max = max, Edge = edge };

        // ================================================================== the 15 profiles

        private static SaucerBeamProfile Profile(int i, SaucerDefinition def, Mats m)
        {
            var p = new SaucerBeamProfile { Enabled = i != 0 };
            if (!p.Enabled) return p; // Galactic Scout: the authored identity-green beam

            Material mote = Additive(m, "Mote", Mote());
            Func<Material> spark = () => AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/VFX/BaseDamage/Materials/M_BD_Spark.mat");
            void Set(Color beam, Color core, Color flow, Color sparks, float flowSpeed = 1.6f, float density = 18f, float pulse = 0.08f)
            {
                p.Beam = beam;
                p.Core = core;
                p.Flow = flow;
                p.FlowSpeed = flowSpeed;
                p.FlowDensity = density;
                p.PulseAmount = pulse;
                p.Sparks = sparks;
                p.Streaks = Color.Lerp(sparks, Color.white, 0.35f);
                p.GroundGlow = new Color(beam.r, beam.g, beam.b, 0.2f) / Mathf.Max(1f, Mathf.Max(beam.r, Mathf.Max(beam.g, beam.b)));
                p.GroundGlow.a = 0.2f;
                p.TopGlow = Color.Lerp(core, Color.white, 0.2f);
                p.TopGlow.a = 0.9f;
            }

            switch (i)
            {
                case 1: // Nova Defender - crimson defence (Common: colours + pulse)
                    Set(C(1.05f, 0.2f, 0.14f), C(1.2f, 0.8f, 0.45f), C(1.1f, 0.55f, 0.25f), C(1f, 0.5f, 0.28f), 1.4f, 16f, 0.12f);
                    break;
                case 2: // Quantum Engineer - teal tech, hex fragments (Rare)
                    Set(C(0.1f, 0.95f, 0.72f), C(0.65f, 1.1f, 1.1f), C(0.35f, 1.1f, 1.2f), C(0.4f, 1f, 0.95f), 2.2f, 24f);
                    p.ThemeFx = FxPrefab("BeamFx_003_QuantumEngineer", P("Hex", Additive(m, "Hex", Hex()), C(0.4f, 1f, 0.9f), C(0.6f, 1f, 1f), 7f, 0.22f, 0.75f, spin: 90f));
                    break;
                case 3: // Velocity X - fast blue-white streams (Rare)
                    Set(C(0.25f, 0.55f, 1.3f), C(0.95f, 0.98f, 1.25f), C(1.1f, 1.1f, 1.2f), C(0.7f, 0.85f, 1f), 3.4f, 28f, 0.05f);
                    p.ThemeFx = FxPrefab("BeamFx_004_VelocityX", P("SpeedStreams", Additive(m, "Streak", Streak()), C(0.6f, 0.8f, 1f), Color.white, 12f, 0.16f, 0.7f, rise: 3.6f, life: 0.9f, stretch: 0.25f));
                    break;
                case 4: // Biohazard Reactor - toxic bubbles (Epic)
                    Set(C(0.55f, 1.15f, 0.1f), C(0.9f, 1.1f, 0.5f), C(0.95f, 0.45f, 1.15f), C(0.7f, 1f, 0.25f), 1.3f, 14f, 0.14f);
                    p.ThemeFx = FxPrefab("BeamFx_005_BiohazardReactor",
                        P("Bubbles", Additive(m, "Bubble", Bubble()), C(0.7f, 1f, 0.2f), C(0.9f, 1f, 0.5f), 7f, 0.26f, 0.7f, rise: 1.7f, life: 1.9f),
                        P("BioMotes", mote, C(0.85f, 0.35f, 1f), C(1f, 0.5f, 0.9f), 6f, 0.12f, 0.8f));
                    break;
                case 5: // Inferno Phoenix - rising embers (Epic)
                    Set(C(1.2f, 0.45f, 0.08f), C(1.35f, 0.95f, 0.4f), C(1.25f, 0.7f, 0.2f), C(1f, 0.6f, 0.15f), 1.9f, 18f, 0.12f);
                    p.ThemeFx = FxPrefab("BeamFx_006_InfernoPhoenix",
                        P("Embers", spark(), C(1f, 0.55f, 0.1f), C(1f, 0.85f, 0.3f), 12f, 0.1f, 0.8f, rise: 2.4f, life: 1.4f),
                        P("ThermalWisps", Additive(m, "Streak", Streak()), C(1f, 0.4f, 0.1f), C(1f, 0.7f, 0.2f), 5f, 0.22f, 0.55f, stretch: 0.15f));
                    break;
                case 6: // Tesla Overdrive - charged arcs (Epic)
                    Set(C(0.5f, 0.32f, 1.3f), C(0.6f, 0.95f, 1.35f), C(0.5f, 1.05f, 1.35f), C(0.55f, 0.85f, 1f), 2.6f, 22f, 0.1f);
                    p.ThemeFx = FxPrefab("BeamFx_007_TeslaOverdrive",
                        P("Arcs", Additive(m, "Bolt", Bolt()), C(0.5f, 0.9f, 1f), C(0.8f, 0.7f, 1f), 6f, 0.3f, 0.7f, rise: 2.6f, life: 0.8f, spin: 220f),
                        P("Charges", mote, C(0.5f, 0.9f, 1f), Color.white, 8f, 0.1f, 0.85f));
                    break;
                case 7: // Cryo Titan - snowflakes + crystal glints (Epic)
                    Set(C(0.42f, 0.85f, 1.3f), C(0.98f, 1.02f, 1.2f), C(0.82f, 0.96f, 1.2f), C(0.75f, 0.92f, 1f), 1.2f, 16f, 0.06f);
                    p.ThemeFx = FxPrefab("BeamFx_008_CryoTitan",
                        P("Snowflakes", Additive(m, "Snowflake", Snowflake()), C(0.8f, 0.95f, 1f), Color.white, 7f, 0.24f, 0.75f, rise: 1.6f, life: 2f, spin: 70f),
                        P("Crystals", Additive(m, "Diamond", Diamond()), C(0.6f, 0.9f, 1f), C(0.9f, 1f, 1f), 5f, 0.14f, 0.65f, spin: 40f));
                    break;
                case 8: // Phantom Eclipse - void spiral + hex seal (Legendary)
                    Set(C(0.12f, 0.85f, 0.5f), C(0.82f, 0.5f, 1.3f), C(0.6f, 0.3f, 1.2f), C(0.3f, 1f, 0.6f), 1.5f, 18f, 0.1f);
                    p.ThemeFx = FxPrefab("BeamFx_009_PhantomEclipse",
                        P("VoidMotes", mote, C(0.55f, 0.25f, 1f), C(0.2f, 1f, 0.55f), 10f, 0.13f, 0.85f, orbit: 1.4f),
                        P("Glints", Additive(m, "Diamond", Diamond()), C(0.3f, 1f, 0.6f), C(0.7f, 0.5f, 1f), 4f, 0.16f, 0.6f, spin: 60f));
                    p.Seal = SealMat(m, "PhantomEclipse", 0, C(0.3f, 1f, 0.6f, 0.75f));
                    p.SealSpin = 16f;
                    break;
                case 9: // Pharaoh Ascendant - golden glyphs + glyph seal (Legendary)
                    Set(C(1.2f, 0.85f, 0.25f), C(1.3f, 1.2f, 0.8f), C(1.2f, 1f, 0.5f), C(1f, 0.82f, 0.3f), 1.4f, 14f, 0.1f);
                    p.ThemeFx = FxPrefab("BeamFx_010_PharaohAscendant",
                        P("GoldGlyphs", Additive(m, "Diamond", Diamond()), C(1f, 0.8f, 0.3f), C(1f, 0.95f, 0.6f), 6f, 0.18f, 0.7f, spin: 45f),
                        P("GoldDust", mote, C(1f, 0.85f, 0.4f), C(1f, 1f, 0.7f), 10f, 0.08f, 0.85f, orbit: 0.6f));
                    p.Seal = SealMat(m, "PharaohAscendant", 1, C(1f, 0.82f, 0.35f, 0.8f));
                    p.SealSpin = 12f;
                    break;
                case 10: // Hellstorm Reaper - magma + red bolts + flame seal (Legendary)
                    Set(C(1.05f, 0.12f, 0.08f), C(1.45f, 0.62f, 0.15f), C(1.35f, 0.5f, 0.1f), C(1f, 0.4f, 0.12f), 1.7f, 18f, 0.14f);
                    p.ThemeFx = FxPrefab("BeamFx_011_HellstormReaper",
                        P("Magma", spark(), C(1f, 0.35f, 0.05f), C(1f, 0.7f, 0.15f), 12f, 0.12f, 0.8f, rise: 2.2f),
                        P("RedBolts", Additive(m, "Bolt", Bolt()), C(1f, 0.3f, 0.1f), C(1f, 0.6f, 0.2f), 3f, 0.28f, 0.6f, life: 0.7f, spin: 200f));
                    p.Seal = SealMat(m, "HellstormReaper", 2, C(1f, 0.45f, 0.12f, 0.8f));
                    p.SealSpin = -22f;
                    break;
                case 11: // Solar Blossom - petals + sunburst seals (Mythic)
                    Set(C(1.25f, 0.75f, 0.3f), C(1.3f, 1.12f, 0.82f), C(1.25f, 0.55f, 0.78f), C(1f, 0.78f, 0.45f), 1.3f, 14f, 0.12f);
                    p.ThemeFx = FxPrefab("BeamFx_012_SolarBlossom",
                        P("Petals", Additive(m, "Petal", Petal()), C(1f, 0.65f, 0.75f), C(1f, 0.85f, 0.4f), 7f, 0.24f, 0.75f, rise: 1.6f, life: 2f, spin: 80f, orbit: 0.7f),
                        P("SunMotes", mote, C(1f, 0.9f, 0.5f), Color.white, 8f, 0.1f, 0.85f, orbit: 1.1f));
                    p.Seal = SealMat(m, "SolarBlossom", 3, C(1f, 0.8f, 0.4f, 0.8f));
                    p.SealInner = SealMat(m, "SolarBlossomInner", 7, C(1f, 0.6f, 0.75f, 0.7f));
                    p.SealSpin = 14f;
                    break;
                case 12: // Crimson Predator - racing red-white streams (Mythic)
                    Set(C(1.2f, 0.15f, 0.3f), C(1.25f, 1.05f, 1.12f), C(1.2f, 0.92f, 0.96f), C(1f, 0.4f, 0.5f), 3.2f, 26f, 0.06f);
                    p.ThemeFx = FxPrefab("BeamFx_013_CrimsonPredator",
                        P("RedStreams", Additive(m, "Streak", Streak()), C(1f, 0.25f, 0.35f), Color.white, 12f, 0.16f, 0.7f, rise: 3.6f, life: 0.9f, stretch: 0.3f, orbit: 1.6f),
                        P("Sparks", mote, Color.white, C(1f, 0.5f, 0.6f), 6f, 0.08f, 0.8f, rise: 2.8f));
                    p.Seal = SealMat(m, "CrimsonPredator", 4, C(1f, 0.3f, 0.4f, 0.8f));
                    p.SealInner = SealMat(m, "CrimsonPredatorInner", 5, C(1f, 0.9f, 0.95f, 0.6f));
                    p.SealSpin = 30f;
                    break;
                case 13: // Pumpkin Phantom - green flames + purple motes (Mythic)
                    Set(C(1.1f, 0.5f, 0.08f), C(0.6f, 1.25f, 0.3f), C(0.75f, 0.32f, 1.15f), C(0.7f, 1f, 0.3f), 1.3f, 16f, 0.16f);
                    p.ThemeFx = FxPrefab("BeamFx_014_PumpkinPhantom",
                        P("GhostFlames", spark(), C(0.5f, 1f, 0.2f), C(0.8f, 1f, 0.3f), 10f, 0.12f, 0.8f, rise: 2f),
                        P("PurpleMotes", mote, C(0.7f, 0.3f, 1f), C(1f, 0.6f, 0.2f), 7f, 0.13f, 0.75f, orbit: -0.9f));
                    p.Seal = SealMat(m, "PumpkinPhantom", 5, C(1f, 0.55f, 0.12f, 0.8f));
                    p.SealInner = SealMat(m, "PumpkinPhantomInner", 8, C(0.6f, 1f, 0.3f, 0.6f));
                    p.SealSpin = 18f;
                    break;
                default: // Genesis Celestial - celestial vortex (Mythic flagship)
                    Set(C(0.78f, 0.68f, 1.3f), C(1.22f, 1.12f, 1.32f), C(0.5f, 1.1f, 1.32f), C(0.8f, 0.75f, 1f), 1.6f, 20f, 0.1f);
                    p.ThemeFx = FxPrefab("BeamFx_015_GenesisCelestial",
                        P("StarVortex", Additive(m, "Star4", Star4()), C(0.85f, 0.8f, 1f), Color.white, 9f, 0.18f, 0.85f, orbit: 1.6f, spin: 60f),
                        P("CelestialMotes", mote, C(0.5f, 1f, 1f), C(1f, 0.7f, 1f), 9f, 0.1f, 0.7f, orbit: -1.2f),
                        P("Glyphs", Additive(m, "Diamond", Diamond()), C(1f, 0.9f, 0.6f), C(0.8f, 0.8f, 1f), 3f, 0.16f, 0.5f, spin: 90f));
                    p.Seal = SealMat(m, "GenesisCelestial", 6, C(0.85f, 0.8f, 1f, 0.8f));
                    p.SealInner = SealMat(m, "GenesisCelestialInner", 7, C(0.5f, 1f, 1f, 0.6f));
                    p.SealSpin = 10f;
                    break;
            }

            Ground(p, i, def, m);
            p.TakeoffFx = SaucerTakeoffJoystickBuilder.TakeoffFx(i, def, p); // menu 56 owns the takeoff look
            return p;
        }

        // ================================================================== ground capture ring (per saucer + rarity)

        // Ring colour + ripple colour per saucer, index = catalog order. Each its own hue (Galactic Scout, index 0,
        // keeps the authored identity green and never gets here).
        private static readonly Color[,] RingColours =
        {
            { C(0.45f, 1f, 0.55f), C(0.6f, 1f, 0.65f) },   // 0 Galactic Scout (unused: default beam)
            { C(1f, 0.26f, 0.2f), C(1f, 0.62f, 0.4f) },    // 1 Nova Defender - crimson
            { C(0.2f, 1f, 0.86f), C(0.6f, 1f, 1f) },       // 2 Quantum Engineer - teal
            { C(0.32f, 0.58f, 1f), C(0.85f, 0.92f, 1f) },  // 3 Velocity X - electric blue
            { C(0.72f, 1f, 0.12f), C(0.88f, 0.45f, 1f) },  // 4 Biohazard Reactor - toxic lime / purple ripple
            { C(1f, 0.62f, 0.12f), C(1f, 0.85f, 0.4f) },   // 5 Inferno Phoenix - amber
            { C(0.62f, 0.4f, 1f), C(0.55f, 0.9f, 1f) },    // 6 Tesla Overdrive - violet / cyan ripple
            { C(0.62f, 0.9f, 1f), C(0.95f, 1f, 1f) },      // 7 Cryo Titan - ice
            { C(0.72f, 0.35f, 1f), C(0.3f, 1f, 0.62f) },   // 8 Phantom Eclipse - void purple / phantom-green ripple
            { C(1f, 0.8f, 0.28f), C(1f, 0.95f, 0.65f) },   // 9 Pharaoh Ascendant - gold
            { C(1f, 0.3f, 0.06f), C(1f, 0.7f, 0.15f) },    // 10 Hellstorm Reaper - magma
            { C(1f, 0.58f, 0.68f), C(1f, 0.86f, 0.45f) },  // 11 Solar Blossom - blossom pink / sun ripple
            { C(1f, 0.16f, 0.36f), C(1f, 0.88f, 0.92f) },  // 12 Crimson Predator - predator red / white ripple
            { C(1f, 0.45f, 0.05f), C(0.6f, 1f, 0.3f) },    // 13 Pumpkin Phantom - pumpkin / ghost-green ripple
            { C(0.82f, 0.72f, 1f), C(0.5f, 1f, 1f) },      // 14 Genesis Celestial - lilac / cyan ripple
        };

        /// <summary>Recolours the capture ring + ripple and adds the rarity's ground layers. Every tier keeps all
        /// the layers of the tiers below it:
        /// Common = coloured ring + ripple; Rare = + rotating dashed rim, faster ripple; Epic = + ticked rim +
        /// breathing aura; Legendary = + notched double rim + particles orbiting the ring edge (+ seal, set above);
        /// Mythic = + double-track rim, denser two-colour ring particles, fastest ripple (+ two seals).</summary>
        private static void Ground(SaucerBeamProfile p, int i, SaucerDefinition def, Mats m)
        {
            int row = Mathf.Clamp(i, 0, RingColours.GetLength(0) - 1);
            Color ring = RingColours[row, 0];
            Color ripple = RingColours[row, 1];
            p.Ring = new Color(ring.r, ring.g, ring.b, 0.9f);
            p.Ripple = new Color(ripple.r, ripple.g, ripple.b, 0.85f);
            string key = (i + 1).ToString("00") + "_" + def.DisplayName.Replace(" ", "");
            SaucerRarity rarity = def.Rarity;

            p.RippleSpeed = rarity switch
            {
                SaucerRarity.Rare => 1.15f,
                SaucerRarity.Epic => 1.3f,
                SaucerRarity.Legendary => 1.45f,
                SaucerRarity.Mythic => 1.6f,
                _ => 1f,
            };

            if (rarity >= SaucerRarity.Rare)
            {
                int style = Mathf.Clamp((int)rarity - (int)SaucerRarity.Rare, 0, 3);
                Texture2D rimTex = CachedTex(m, "rim" + style, () => RimTex(style));
                Color rim = Color.Lerp(ring, Color.white, 0.3f);
                rim.a = 0.85f;
                p.Rim = Tinted(m, "RingRim_" + key, rimTex, rim);
                p.RimSpin = -(14f + 6f * style);
            }

            if (rarity >= SaucerRarity.Epic)
            {
                Texture2D auraTex = CachedTex(m, "aura", AuraTex);
                p.Aura = Tinted(m, "RingAura_" + key, auraTex, new Color(ring.r, ring.g, ring.b, 0.26f));
                p.AuraPulse = rarity == SaucerRarity.Epic ? 0.35f : rarity == SaucerRarity.Legendary ? 0.45f : 0.5f;
            }

            if (rarity >= SaucerRarity.Legendary)
            {
                Material mote = Additive(m, "Mote", CachedTex(m, "mote", Mote));
                Color light = Color.Lerp(ring, Color.white, 0.45f);
                if (rarity == SaucerRarity.Legendary)
                {
                    p.RingFx = FxPrefab("RingFx_" + key,
                        P("RingMotes", mote, ring, light, 8f, 0.14f, 0.97f, rise: 0.45f, life: 1.6f, inward: 0f, orbit: 0.5f, max: 12, edge: true));
                }
                else
                {
                    Material glint = Additive(m, "Diamond", CachedTex(m, "diamond", Diamond));
                    p.RingFx = FxPrefab("RingFx_" + key,
                        P("RingMotes", mote, ring, light, 10f, 0.14f, 0.97f, rise: 0.5f, life: 1.5f, inward: 0f, orbit: 0.6f, max: 14, edge: true),
                        P("RingGlints", glint, ripple, Color.white, 5f, 0.16f, 0.9f, rise: 0.8f, life: 1.2f, inward: 0f, spin: 60f, orbit: -0.8f, max: 8, edge: true));
                }
            }
        }

        private static Material SealMat(Mats m, string name, int style, Color color)
        {
            Material mat = Additive(m, "Seal_" + name, Seal(name, style));
            mat.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ================================================================== Hangar preview

        /// <summary>Copies the gameplay beam's cone + ground glow under UFO_ProfilePreview as a hidden BeamPreview
        /// (names contain "Beam", so preview framing and evolution measuring ignore it).</summary>
        private static string MountPreview()
        {
            var player = AssetDatabase.LoadAssetAtPath<GameObject>(UfoCockpitBuilder.PlayerPrefabPath);
            UFOTractorBeamVisual beam = player.GetComponentInChildren<UFOTractorBeamVisual>(true);
            Transform ufo = player.transform.Find("ufo");
            Transform cone = beam.transform.Find("BeamConeOuter");
            Transform glow = beam.transform.Find("BeamGroundAnchor/BeamGroundGlow");
            Transform socket = beam.transform.Find("CaptureSocket");
            if (cone == null || glow == null || socket == null || ufo == null) return "beam preview: gameplay beam parts not found - skipped";

            GameObject contents = PrefabUtility.LoadPrefabContents(UfoCockpitBuilder.ProfilePrefabPath);
            try
            {
                Transform old = contents.transform.Find("BeamPreview");
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
                // TractorBeamRoot space expressed in the model root (ufo) space
                Matrix4x4 toModel = ufo.worldToLocalMatrix * beam.transform.localToWorldMatrix;
                var root = new GameObject("BeamPreview");
                root.layer = contents.layer;
                root.transform.SetParent(contents.transform, false);
                root.transform.localPosition = toModel.MultiplyPoint3x4(Vector3.zero);
                root.transform.localScale = Vector3.one / ufo.lossyScale.x;
                float baseY = cone.localPosition.y;
                float length = socket.localPosition.y - baseY;
                float radius = Mathf.Min(cone.localScale.x * 0.5f, 1.15f); // about the hull width, like the in-battle beam

                var coneGo = new GameObject("BeamPreviewCone");
                coneGo.layer = contents.layer;
                coneGo.transform.SetParent(root.transform, false);
                coneGo.transform.localPosition = new Vector3(0f, baseY, 0f);
                coneGo.transform.localScale = new Vector3(radius * 2f, length, radius * 2f);
                coneGo.AddComponent<MeshFilter>().sharedMesh = cone.GetComponent<MeshFilter>().sharedMesh;
                var coneR = coneGo.AddComponent<MeshRenderer>();
                coneR.sharedMaterial = cone.GetComponent<MeshRenderer>().sharedMaterial;
                coneR.shadowCastingMode = ShadowCastingMode.Off;

                var glowGo = new GameObject("BeamPreviewGroundGlow");
                glowGo.layer = contents.layer;
                glowGo.transform.SetParent(root.transform, false);
                glowGo.transform.localPosition = new Vector3(0f, baseY + 0.02f, 0f);
                glowGo.transform.localScale = new Vector3(radius * 2f, 1f, radius * 2f);
                glowGo.AddComponent<MeshFilter>().sharedMesh = glow.GetComponent<MeshFilter>().sharedMesh;
                var glowR = glowGo.AddComponent<MeshRenderer>();
                glowR.sharedMaterial = glow.GetComponent<MeshRenderer>().sharedMaterial;
                glowR.shadowCastingMode = ShadowCastingMode.Off;

                // Copy of the level capture ring (BeamGroundRing/RingDisc: Quad + MAT_TractorBeam_GroundRing),
                // rim at ringRadius - wider than the cone, as in battle, but kept compact for the Hangar framing.
                float ringRadius = radius * 1.7f;
                var ringGo = new GameObject("BeamPreviewRing");
                ringGo.layer = contents.layer;
                ringGo.transform.SetParent(root.transform, false);
                ringGo.transform.localPosition = new Vector3(0f, baseY + 0.03f, 0f);
                ringGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                float quad = ringRadius * 2f / 0.9f; // T_BeamGroundRing draws its rim at 0.9 of the quad
                ringGo.transform.localScale = new Vector3(quad, quad, 1f);
                ringGo.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
                var ringR = ringGo.AddComponent<MeshRenderer>();
                ringR.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(RingMaterialPath);
                ringR.shadowCastingMode = ShadowCastingMode.Off;
                ringR.receiveShadows = false;

                var anchor = new GameObject("BeamPreviewFxAnchor").transform;
                anchor.SetParent(root.transform, false);
                anchor.localPosition = new Vector3(0f, baseY, 0f);

                var preview = contents.GetComponent<SaucerBeamPreview>();
                if (preview == null) preview = contents.AddComponent<SaucerBeamPreview>();
                preview.EditorSetup(root, coneR, glowR, ringR, ringRadius, anchor, radius);
                root.SetActive(false);
                PrefabUtility.SaveAsPrefabAsset(contents, UfoCockpitBuilder.ProfilePrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }

            return "Hangar beam preview mounted on UFO_ProfilePreview (hidden; shown by the Hangar for the selected saucer)";
        }

        // ================================================================== review sheet

        private static string Capture(SaucerCatalog catalog)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            var tiles = new List<Texture2D>();
            var ringTiles = new List<Texture2D>();
            try
            {
                SaucerBuilder.Lights(scene);
                SaucerBuilder.Pose pose = SaucerBuilder.SpawnShowcase(scene);
                SaucerBeamPreview preview = pose.Root.GetComponentInChildren<SaucerBeamPreview>(true);
                foreach (SaucerDefinition def in catalog.Saucers)
                {
                    SaucerBuilder.Apply(pose, def, 1.4f);
                    preview.Hide();
                    Bounds hull = SaucerBuilder.Bounds(pose.Root); // the saucer alone (beam hidden)
                    preview.Show(def.Beam);
                    preview.Simulate(1.2f);
                    float size = Mathf.Max(hull.extents.x, hull.extents.z);
                    tiles.Add(SaucerBuilder.Render(scene, hull.center + Vector3.down * size * 1.55f, Quaternion.Euler(16f, 200f, 0f),
                        size * 7.2f, 30f, 300, 360, false));

                    // the ground capture ring seen from the gameplay camera's steep angle
                    Transform ring = FindDeep(pose.Root.transform, "BeamPreviewRing");
                    if (ring != null)
                    {
                        float ringR = ring.GetComponent<Renderer>().bounds.extents.x * 0.9f;
                        ringTiles.Add(SaucerBuilder.Render(scene, ring.position, Quaternion.Euler(58f, 200f, 0f), ringR * 4.3f, 30f, 300, 300, false));
                    }
                }

                preview.Hide();
                SaucerBuilder.Sheet(tiles, 5, 300, SaucerBuilder.ReviewDir + "/Saucer_Beams_15.png", new Color(0.12f, 0.15f, 0.22f), 360);
                if (ringTiles.Count > 0)
                {
                    SaucerBuilder.Sheet(ringTiles, 5, 300, SaucerBuilder.ReviewDir + "/Saucer_BeamRings_15.png", new Color(0.3f, 0.29f, 0.26f), 300);
                }
            }
            finally
            {
                foreach (Texture2D t in tiles) UnityEngine.Object.DestroyImmediate(t);
                foreach (Texture2D t in ringTiles) UnityEngine.Object.DestroyImmediate(t);
                EditorSceneManager.CloseScene(scene, true);
            }

            return "review sheets " + SaucerBuilder.ReviewDir + "/Saucer_Beams_15.png + Saucer_BeamRings_15.png";
        }

        private static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++)
            {
                Transform f = FindDeep(t.GetChild(i), name);
                if (f != null) return f;
            }

            return null;
        }
    }
}
