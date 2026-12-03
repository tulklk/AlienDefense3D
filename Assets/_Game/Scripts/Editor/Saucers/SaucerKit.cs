using System;
using System.Collections.Generic;
using System.IO;
using AlienDefense.EditorTools.TowerModels;
using AlienDefense.Player.Saucers;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace AlienDefense.EditorTools.Saucers
{
    /// <summary>Shared modelling kit of the Galactic Saucer Collection: material library (panel-textured URP Lit metals,
    /// pearl, BaseHQ Energy glows, cockpit-glass variants, particle materials), procedural textures, and hull helpers on
    /// top of ProcMesh. Every hull is authored in UFO model units around its own origin (= the original hull centre):
    /// rim radius ~0.33-0.42, body between y -0.36 and -0.12, cockpit collar seat at radius 0.13-0.16, top y -0.135,
    /// well floor y -0.15 - so the shared glass cockpit + AlienDrive pilot fit every saucer unchanged.</summary>
    public sealed class SaucerKit
    {
        public const string ArtRoot = "Assets/_Game/Art/UFO/Saucers";
        public const string MaterialDir = ArtRoot + "/Materials";
        public const string TextureDir = ArtRoot + "/Textures";
        public const string ModelRoot = "Assets/_Game/Models/UFO/Saucers";

        public const float CollarY = -0.135f, FloorY = -0.15f, CollarInner = 0.128f, CollarOuter = 0.158f;

        private readonly Dictionary<string, Material> _materials = new Dictionary<string, Material>();
        private Texture2D _panels, _flow, _glyphs;
        public Material ParticleGlow, ParticleSpark, ParticleSmoke, ParticleFlame;

        public string MeshFolder;
        public int TriangleCount;

        public SaucerKit()
        {
            Directory.CreateDirectory(MaterialDir);
            Directory.CreateDirectory(TextureDir);
            Directory.CreateDirectory(ModelRoot);
            _panels = PanelTexture();
            _flow = FlowTexture();
            _glyphs = GlyphTexture();
            ParticleGlow = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/VFX/BaseDamage/Materials/M_BD_Glow.mat");
            ParticleSpark = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/VFX/BaseDamage/Materials/M_BD_Spark.mat");
            ParticleSmoke = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/VFX/BaseDamage/Materials/M_BD_Smoke.mat");
            ParticleFlame = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/VFX/BaseDamage/Materials/M_BD_FlameAdd.mat");
        }

        // ================================================================== materials

        private Material Mat(string name, Shader shader, Action<Material> setup)
        {
            if (_materials.TryGetValue(name, out Material cached)) return cached;
            string path = MaterialDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool created = m == null;
            if (created) m = new Material(shader);
            else m.shader = shader;
            setup(m);
            m.enableInstancing = true;
            if (created) AssetDatabase.CreateAsset(m, path);
            else EditorUtility.SetDirty(m);
            _materials[name] = m;
            return m;
        }

        /// <summary>Painted / metal armour: URP Lit with the panel-line texture (tiling around x along y).</summary>
        public Material Lit(string name, Color color, float metallic, float smoothness, Vector2 tiling = default, bool panels = true) =>
            Mat("M_Saucer_" + name, Shader.Find("Universal Render Pipeline/Lit"), m =>
            {
                m.SetColor("_BaseColor", color);
                m.SetTexture("_BaseMap", panels ? _panels : null);
                m.SetTextureScale("_BaseMap", tiling == default ? new Vector2(8f, 2f) : tiling);
                m.SetFloat("_Metallic", metallic);
                m.SetFloat("_Smoothness", smoothness);
            });

        public Material Pearl(string name, Color color, float iridescence, float hueOffset) =>
            Mat("M_Saucer_" + name, Shader.Find("AlienDefense/Saucer Pearl"), m =>
            {
                m.SetColor("_BaseColor", color);
                m.SetTexture("_BaseMap", _panels);
                m.SetTextureScale("_BaseMap", new Vector2(8f, 2f));
                m.SetFloat("_IriStrength", iridescence);
                m.SetFloat("_IriOffset", hueOffset);
            });

        /// <summary>Emissive energy (BaseHQ Energy, base-damage flicker off). flow = scrolling stripes; glyphs = engraved symbols.</summary>
        public Material Glow(string name, Color hdr, float pulse = 0.25f, float pulseSpeed = 1.2f, bool additive = false, string texture = null, Vector2 scroll = default, float pulseByU = 0f) =>
            Mat("M_Saucer_" + name, Shader.Find("AlienDefense/BaseHQ Energy"), m =>
            {
                m.SetColor("_Color", hdr);
                m.SetTexture("_MainTex", texture == "flow" ? _flow : texture == "glyphs" ? _glyphs : null);
                m.SetVector("_Scroll", new Vector4(scroll.x, scroll.y, 0f, 0f));
                m.SetFloat("_PulseAmount", pulse);
                m.SetFloat("_PulseSpeed", pulseSpeed);
                m.SetFloat("_PulsePhaseByU", pulseByU);
                m.SetFloat("_AlertResponse", 0f);
                m.SetFloat("_DamageResponse", 0f);
                m.SetFloat("_SrcBlend", (float)BlendMode.One);
                m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.Zero);
                m.SetFloat("_ZWrite", additive ? 0f : 1f);
                m.renderQueue = additive ? (int)RenderQueue.Transparent : (int)RenderQueue.Geometry;
            });

        /// <summary>Cockpit / reactor / crystal glass (the UFO Cockpit Glass shader with its own tint).</summary>
        public Material Glass(string name, Color tint, Color rim, float center = 0.12f, float edge = 0.72f, float highlight = 0.5f) =>
            Mat("M_Saucer_" + name, Shader.Find("AlienDefense/UFO Cockpit Glass"), m =>
            {
                m.SetColor("_Tint", tint);
                m.SetColor("_RimColor", rim);
                m.SetFloat("_CenterAlpha", center);
                m.SetFloat("_EdgeAlpha", edge);
                m.SetFloat("_HighlightStrength", highlight);
                m.SetFloat("_SpecStrength", 0.4f);
                m.SetFloat("_ReflectStrength", 0.38f);
                m.renderQueue = (int)RenderQueue.Transparent + 10;
            });

        // ================================================================== procedural textures

        private static Texture2D SaveTexture(string name, int size, Func<float, float, Color> f, bool srgb, TextureWrapMode wrap = TextureWrapMode.Repeat)
        {
            string path = TextureDir + "/" + name + ".png";
            if (!File.Exists(path))
            {
                var px = new Color[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    px[x + y * size] = f((x + 0.5f) / size, (y + 0.5f) / size);
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                tex.SetPixels(px);
                tex.Apply();
                File.WriteAllBytes(path, tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path);
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                imp.sRGBTexture = srgb;
                imp.wrapMode = wrap;
                imp.mipmapEnabled = true;
                TextureImporterPlatformSettings android = imp.GetPlatformTextureSettings("Android");
                android.overridden = true;
                android.maxTextureSize = 256;
                android.format = TextureImporterFormat.ASTC_6x6;
                imp.SetPlatformTextureSettings(android);
                imp.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Hard-surface panel multiplier: soft panel seams, rivet dots at the seam crossings, a faint bevel
        /// highlight and very light grain. Tiles in both directions.</summary>
        private static Texture2D PanelTexture() => SaveTexture("T_Saucer_Panels", 256, (u, v) =>
        {
            float cu = Mathf.Repeat(u * 2f, 1f), cv = Mathf.Repeat(v * 2f, 1f);
            float du = Mathf.Min(cu, 1f - cu), dv = Mathf.Min(cv, 1f - cv);
            float seam = Mathf.Min(du, dv);
            float c = 0.97f;
            c -= Mathf.Clamp01(1f - seam / 0.012f) * 0.38f; // seam line
            c += Mathf.Clamp01(1f - Mathf.Abs(seam - 0.022f) / 0.01f) * 0.05f; // bevel highlight
            float ru = Mathf.Repeat(u * 2f + 0.06f, 0.5f) - 0.25f, rv = Mathf.Repeat(v * 2f + 0.06f, 0.5f) - 0.25f;
            float rivet = Mathf.Sqrt((Mathf.Abs(ru) - 0.19f) * (Mathf.Abs(ru) - 0.19f) + (Mathf.Abs(rv) - 0.19f) * (Mathf.Abs(rv) - 0.19f));
            if (rivet < 0.012f) c -= 0.22f;
            c -= Mathf.PerlinNoise(u * 40f, v * 40f) * 0.04f;
            return new Color(c, c, c, 1f);
        }, true);

        /// <summary>Scrolling energy stripes (molten seams, conduits, circuits).</summary>
        private static Texture2D FlowTexture() => SaveTexture("T_Saucer_Flow", 128, (u, v) =>
        {
            float s = 0.55f + 0.45f * Mathf.Sin((u * 3f + v * 1f) * Mathf.PI * 2f);
            float n = Mathf.PerlinNoise(u * 6f, v * 6f) * 0.35f;
            float c = Mathf.Clamp01(s * 0.8f + n);
            return new Color(c, c, c, 1f);
        }, false);

        /// <summary>Abstract alien glyph band (Pharaoh engravings) - geometric marks, no readable text.</summary>
        private static Texture2D GlyphTexture() => SaveTexture("T_Saucer_Glyphs", 256, (u, v) =>
        {
            int cell = Mathf.FloorToInt(u * 8f);
            float cu = Mathf.Repeat(u * 8f, 1f) - 0.5f, cv = v - 0.5f;
            float c = 0.08f;
            int kind = (cell * 7 + 3) % 4;
            float r = Mathf.Sqrt(cu * cu + cv * cv);
            if (kind == 0 && Mathf.Abs(r - 0.28f) < 0.05f) c = 1f;
            if (kind == 1 && (Mathf.Abs(cu) < 0.05f && Mathf.Abs(cv) < 0.35f || Mathf.Abs(cv + 0.1f) < 0.05f && Mathf.Abs(cu) < 0.25f)) c = 1f;
            if (kind == 2 && Mathf.Abs(Mathf.Abs(cu) + Mathf.Abs(cv) - 0.3f) < 0.05f) c = 1f;
            if (kind == 3 && (Mathf.Abs(cv - cu * 1.5f) < 0.06f && Mathf.Abs(cu) < 0.22f || r < 0.08f)) c = 1f;
            if (Mathf.Abs(cv) > 0.42f) c = 0.7f;
            return new Color(c, c, c, 1f);
        }, false);

        // ================================================================== hull helpers

        /// <summary>Lathe with hard creases: the profile is split wherever it turns more than <paramref name="creaseDeg"/>
        /// so bevels read as crisp edges while curved stretches stay smooth.</summary>
        public static void Sharp(ProcMesh pm, Material mat, Vector2[] profile, int segments, Func<float, float> radial = null, float creaseDeg = 32f, bool smooth = true)
        {
            var run = new List<Vector2> { profile[0] };
            for (int i = 1; i < profile.Length; i++)
            {
                run.Add(profile[i]);
                bool last = i == profile.Length - 1;
                bool crease = false;
                if (!last)
                {
                    Vector2 a = profile[i] - profile[i - 1], b = profile[i + 1] - profile[i];
                    crease = Vector2.Angle(a, b) > creaseDeg;
                }

                if (crease || last)
                {
                    if (run.Count >= 2) pm.Lathe(mat, run.ToArray(), segments, radial, smooth);
                    run = new List<Vector2> { profile[i] };
                }
            }
        }

        /// <summary>The cockpit seat every hull carries: a collar ring the canopy mount sits on, an inner wall down to
        /// the dark well floor.</summary>
        public static void Collar(ProcMesh pm, Material rim, Material dark, int segments = 40, float outer = CollarOuter, float lip = 0.012f)
        {
            Sharp(pm, rim, new[]
            {
                new Vector2(outer + 0.02f, CollarY - 0.03f),
                new Vector2(outer, CollarY - lip),
                new Vector2(outer - 0.006f, CollarY),
                new Vector2(CollarInner + 0.004f, CollarY),
                new Vector2(CollarInner, CollarY - 0.004f),
                new Vector2(CollarInner, FloorY - 0.004f),
            }, segments);
            using (pm.At(new Vector3(0f, FloorY - 0.012f, 0f))) pm.Cylinder(dark, CollarInner, CollarInner, 0.01f, segments, true, false, true);
        }

        /// <summary>n copies around Y (angle in degrees, 0 = +X turning towards +Z).</summary>
        public static void Around(int n, float offsetDeg, Action<float, Quaternion> place)
        {
            for (int i = 0; i < n; i++)
            {
                float a = offsetDeg + i * 360f / n;
                place(a, Quaternion.Euler(0f, -a, 0f));
            }
        }

        public static Vector3 Polar(float radius, float angleDeg, float y) =>
            new Vector3(Mathf.Cos(angleDeg * Mathf.Deg2Rad) * radius, y, Mathf.Sin(angleDeg * Mathf.Deg2Rad) * radius);

        // ================================================================== scene graph

        public GameObject Root(string name)
        {
            var go = new GameObject(name);
            return go;
        }

        public Transform Node(Transform parent, string name, Vector3 pos, Vector3 euler = default)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            return go.transform;
        }

        /// <summary>Saves the ProcMesh as a mesh asset (rewritten in place on rebuilds) on a new child renderer.</summary>
        public Transform Part(Transform parent, string name, ProcMesh pm, Vector3 pos = default, Vector3 euler = default, string meshKey = null)
        {
            Transform t = Node(parent, name, pos, euler);
            if (pm == null || pm.TriangleCount == 0) return t;
            string key = meshKey ?? (parent.root.name + "_" + name);
            Mesh mesh = SaveMesh(pm.ToMesh(key), key);
            TriangleCount += pm.TriangleCount;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterials = pm.Materials;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.lightProbeUsage = LightProbeUsage.BlendProbes;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return t;
        }

        private Mesh SaveMesh(Mesh fresh, string name)
        {
            string path = MeshFolder + "/" + name + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                AssetDatabase.CreateAsset(fresh, path);
                return fresh;
            }

            mesh.Clear();
            mesh.indexFormat = fresh.indexFormat;
            mesh.SetVertices(fresh.vertices);
            mesh.SetNormals(fresh.normals);
            mesh.SetUVs(0, fresh.uv);
            mesh.subMeshCount = fresh.subMeshCount;
            for (int i = 0; i < fresh.subMeshCount; i++) mesh.SetTriangles(fresh.GetTriangles(i), i);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            UnityEngine.Object.DestroyImmediate(fresh);
            return mesh;
        }

        // ================================================================== particles

        /// <summary>Small local-space particle system (bounded, no collision, no lights). Shape = circle / sphere /
        /// cone around the given local pose. Speeds are in model units.</summary>
        public ParticleSystem Particles(Transform parent, string name, Material material, Vector3 pos, Vector3 euler, Color colorA, Color colorB,
            float rate, int max, Vector2 life, Vector2 speed, Vector2 size, ParticleSystemShapeType shape, float radius, float gravity = 0f,
            Vector3 velocity = default, float noise = 0f, bool world = false)
        {
            Transform t = Node(parent, name, pos, euler);
            var ps = t.gameObject.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.duration = 4f;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startColor = new ParticleSystem.MinMaxGradient(colorA, colorB);
            main.gravityModifier = gravity;
            main.maxParticles = max;
            main.simulationSpace = world ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = rate;
            ParticleSystem.ShapeModule sh = ps.shape;
            sh.shapeType = shape;
            sh.radius = radius;
            sh.radiusThickness = 1f;
            if (shape == ParticleSystemShapeType.Cone) sh.angle = 12f;
            if (velocity != default)
            {
                ParticleSystem.VelocityOverLifetimeModule vel = ps.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.Local;
                vel.x = new ParticleSystem.MinMaxCurve(velocity.x, velocity.x);
                vel.y = new ParticleSystem.MinMaxCurve(velocity.y, velocity.y);
                vel.z = new ParticleSystem.MinMaxCurve(velocity.z, velocity.z);
            }

            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.18f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            ParticleSystem.SizeOverLifetimeModule sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 1.1f));
            if (noise > 0f)
            {
                ParticleSystem.NoiseModule nm = ps.noise;
                nm.enabled = true;
                nm.strength = noise;
                nm.frequency = 1.2f;
                nm.quality = ParticleSystemNoiseQuality.Low;
            }

            var r = t.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = material;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sortingFudge = -2f;
            r.maxParticleSize = 0.2f;
            return ps;
        }

        // ================================================================== animation

        public static SaucerPartAnimator.Part Spin(Transform t, Vector3 axis, float degPerSec, float phase = 0f) =>
            new SaucerPartAnimator.Part { Target = t, Motion = SaucerPartAnimator.Motion.Spin, Axis = axis, Speed = degPerSec, Phase = phase };

        public static SaucerPartAnimator.Part Swing(Transform t, Vector3 axis, float amplitudeDeg, float cyclesPerSec, float phase = 0f) =>
            new SaucerPartAnimator.Part { Target = t, Motion = SaucerPartAnimator.Motion.Swing, Axis = axis, Amplitude = amplitudeDeg, Speed = cyclesPerSec, Phase = phase };

        public static SaucerPartAnimator.Part Bob(Transform t, Vector3 axis, float amplitude, float cyclesPerSec, float phase = 0f) =>
            new SaucerPartAnimator.Part { Target = t, Motion = SaucerPartAnimator.Motion.Bob, Axis = axis, Amplitude = amplitude, Speed = cyclesPerSec, Phase = phase };

        public static SaucerPartAnimator.Part Pulse(Transform t, float amplitude, float cyclesPerSec, float phase = 0f) =>
            new SaucerPartAnimator.Part { Target = t, Motion = SaucerPartAnimator.Motion.Pulse, Amplitude = amplitude, Speed = cyclesPerSec, Phase = phase };
    }
}
