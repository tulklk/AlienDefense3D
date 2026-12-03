using System;
using System.Collections.Generic;
using System.IO;
using AlienDefense.Vfx;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace AlienDefense.EditorTools.TowerVfx
{
    /// <summary>Tower Combat VFX overhaul (2026-11-12): builds every tower's signature muzzle flashes, projectile
    /// visuals, impacts, accents and status visuals from code, and wires them into the existing data (TowerDefinition
    /// muzzle slots, ProjectileDefinition hit / follow-up / accent slots, TowerMechanics Impact / Special VFX,
    /// StatusEffectDefinition attached visuals) and tower prefabs (TowerFireMotion). Gameplay numbers are never
    /// written.
    ///
    /// Everything is ParticleSystems on 13 shared procedural textures / 14 shared materials (one draw material per
    /// shape, colour comes from the particles), pooled through VfxService like before. Menu
    /// AlienDefense/Setup/45. Build Tower Combat VFX; re-run after 39 (collection towers) and 40 (tower phases) -
    /// both call it at their end. Files: this one (textures, materials, particle layers, prefab plumbing),
    /// .Recipes.cs (the per-tower effects), .Wiring.cs (data + prefab wiring).</summary>
    public static partial class TowerCombatVfxBuilder
    {
        private const string Root = "Assets/_Game/Art/Vfx/TowerCombat";
        private const string TextureFolder = Root + "/Textures";
        private const string MaterialFolder = Root + "/Materials";
        private const string PrefabFolder = "Assets/_Game/Prefabs/Vfx/TowerCombat";
        private const string DataFolder = "Assets/_Game/Data/Vfx/TowerCombat";
        private const string ProjectilePrefabFolder = "Assets/_Game/Prefabs/Projectiles/TowerCombat";
        private const string ProjectileDataFolder = "Assets/_Game/Data/Projectiles/TowerCombat";

        private static readonly List<string> Report = new List<string>();
        private static int _prefabs, _particleSystems;

        [MenuItem("AlienDefense/Setup/45. Build Tower Combat VFX")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[TowerCombatVfx] Leave Play mode first.");
                return;
            }

            Report.Clear();
            _prefabs = 0;
            _particleSystems = 0;
            foreach (string f in new[] { TextureFolder, MaterialFolder, PrefabFolder, DataFolder, ProjectilePrefabFolder, ProjectileDataFolder })
            {
                EnsureFolder(f);
            }

            LoadOrBuildLibrary();
            Recipes();
            Wire();
            AssetDatabase.SaveAssets();
            Debug.Log("[TowerCombatVfx] built " + _prefabs + " VFX prefabs (" + _particleSystems + " particle systems), "
                + _textures.Count + " textures, " + _materials.Count + " materials.\n" + string.Join("\n", Report));
        }

        // =================================================================== textures + materials (shared library)

        private static readonly Dictionary<string, Texture2D> _textures = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<string, Material> _materials = new Dictionary<string, Material>();

        /// <summary>Additive material for a texture key; Smoke and Dark are alpha blended.</summary>
        private static Material Mat(string key) => _materials[key];

        private static void LoadOrBuildLibrary()
        {
            _textures.Clear();
            _materials.Clear();
            Tex("Glow", 128, (u, v) => { float r = R(u, v); return A(Mathf.Pow(Mathf.Clamp01(1f - r), 2.2f)); });
            Tex("Core", 128, (u, v) => { float r = R(u, v); return A(Mathf.Clamp01(1f - Ss(0.25f, 0.55f, r)) + Mathf.Pow(Mathf.Clamp01(1f - r), 3f) * 0.6f); });
            Tex("Ring", 128, (u, v) => { float r = R(u, v); return A(1f - Ss(0.02f, 0.09f, Mathf.Abs(r - 0.86f))); });
            Tex("RingSoft", 128, (u, v) => { float r = R(u, v); return A(Mathf.Clamp01(1f - Mathf.Abs(r - 0.78f) / 0.2f) * Mathf.Clamp01((r - 0.3f) * 3f)); });
            Tex("Flare", 128, (u, v) =>
            {
                float r = R(u, v), a = Ang(u, v);
                float spikes = Mathf.Pow(Mathf.Abs(Mathf.Cos(a * 2f)), 24f);
                float diag = Mathf.Pow(Mathf.Abs(Mathf.Cos(a * 2f + Mathf.PI * 0.5f)), 40f) * 0.45f;
                float beam = Mathf.Clamp01(1f - r / (0.18f + Mathf.Max(spikes, diag) * 0.82f));
                return A(Mathf.Max(beam * beam, Mathf.Pow(Mathf.Clamp01(1f - r * 2.2f), 2f)));
            });
            Tex("Spark", 64, (u, v) =>
            {
                float dx = (u - 0.5f) * 2f, dy = (v - 0.5f) * 2f;
                return A(Mathf.Clamp01(1f - Mathf.Abs(dx) / 0.22f) * Mathf.Clamp01(1f - dy * dy));
            });
            Tex("Shard", 64, (u, v) =>
            {
                float dx = Mathf.Abs(u - 0.5f) * 2f, dy = (v - 0.5f) * 2f;
                float width = dy > 0f ? (1f - dy) * 0.55f : (1f + dy) * 0.38f;
                float edge = width - dx;
                return A(Mathf.Clamp01(edge * 12f)) * (0.75f + 0.25f * (1f - dx / Mathf.Max(0.01f, width)));
            });
            Tex("Petal", 64, (u, v) =>
            {
                float dx = (u - 0.5f) * 2f, dy = v;
                float width = Mathf.Sin(dy * Mathf.PI) * 0.75f * (1f - dy * 0.35f);
                return A(Mathf.Clamp01((width - Mathf.Abs(dx)) * 8f) * (0.6f + 0.4f * dy));
            });
            Tex("Hex", 128, (u, v) =>
            {
                float dx = Mathf.Abs(u - 0.5f) * 2f, dy = Mathf.Abs(v - 0.5f) * 2f;
                float hex = Mathf.Max(dx * 0.866f + dy * 0.5f, dy);
                return A(1f - Ss(0.025f, 0.07f, Mathf.Abs(hex - 0.84f)));
            });
            Tex("Rune", 128, (u, v) =>
            {
                float r = R(u, v), a = Ang(u, v);
                float outer = 1f - Ss(0.015f, 0.05f, Mathf.Abs(r - 0.9f));
                float inner = 1f - Ss(0.012f, 0.04f, Mathf.Abs(r - 0.62f));
                float ticks = r > 0.66f && r < 0.86f ? Mathf.Clamp01((Mathf.Abs(Mathf.Sin(a * 12f)) - 0.93f) * 20f) : 0f;
                float star = r < 0.6f ? Mathf.Clamp01(1f - Mathf.Abs(Mathf.Sin(a * 2.5f) * r - 0.0f) * 0f) * 0f : 0f;
                return A(Mathf.Max(outer, Mathf.Max(inner * 0.8f, Mathf.Max(ticks, star))));
            });
            Tex("Bolt", 64, (u, v) =>
            {
                // jagged vertical lightning strip
                float x = 0.5f + 0.18f * Mathf.Sin(v * 19f) * Mathf.Sin(v * 7f + 1.3f) + 0.08f * Mathf.Sign(Mathf.Sin(v * 31f));
                float d = Mathf.Abs(u - x);
                float fade = Mathf.Clamp01(Mathf.Min(v, 1f - v) * 6f);
                return A((Mathf.Clamp01(1f - d / 0.05f) + Mathf.Clamp01(1f - d / 0.16f) * 0.35f) * fade);
            });
            Tex("Swirl", 128, (u, v) =>
            {
                float r = R(u, v), a = Ang(u, v);
                float arms = Mathf.Pow(Mathf.Abs(Mathf.Sin(a * 1.5f + r * 7f)), 6f);
                return A(arms * Mathf.Clamp01(1f - r) * Mathf.Clamp01(r * 4f));
            });
            Tex("Wisp", 64, (u, v) =>
            {
                float dx = (u - 0.5f) * 2f;
                float width = Mathf.Pow(Mathf.Clamp01(1f - v), 0.6f) * Mathf.Clamp01(v * 3f) * 0.8f;
                return A(Mathf.Clamp01((width - Mathf.Abs(dx + 0.12f * Mathf.Sin(v * 9f))) * 5f));
            });
            Tex("Smoke", 128, (u, v) =>
            {
                float r = R(u, v), a = Ang(u, v);
                float lumpy = 0.75f + 0.12f * Mathf.Sin(a * 5f + 0.7f) + 0.08f * Mathf.Sin(a * 9f + 2.1f);
                float n = Mathf.PerlinNoise(u * 6f, v * 6f);
                return new Color(1f, 1f, 1f, Mathf.Clamp01(1f - r / lumpy) * (0.55f + 0.45f * n));
            });
            Tex("Trail", 64, (u, v) =>
            {
                // u along the trail (0 head .. 1 tail), v across: bright centre line, soft edges
                float across = 1f - Mathf.Abs(v - 0.5f) * 2f;
                return A(Mathf.Pow(Mathf.Clamp01(across), 1.6f) * Mathf.Clamp01(1f - u * 0.9f));
            });

            foreach (string key in new List<string>(_textures.Keys))
            {
                _materials[key] = MakeMaterial("MAT_TC_" + key, _textures[key], key != "Smoke");
            }

            _materials["Dark"] = MakeMaterial("MAT_TC_Dark", _textures["Glow"], false);
        }

        private static Color A(float alpha) => new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));

        /// <summary>GLSL-style smoothstep: 0 below e0, 1 above e1. (Mathf.SmoothStep is an eased lerp between its
        /// first two arguments - using it here turned the ring / hex / rune masks into near-solid squares.)</summary>
        private static float Ss(float e0, float e1, float x)
        {
            float t = Mathf.Clamp01((x - e0) / (e1 - e0));
            return t * t * (3f - 2f * t);
        }

        private static float R(float u, float v)
        {
            float dx = u - 0.5f, dy = v - 0.5f;
            return Mathf.Sqrt(dx * dx + dy * dy) * 2f;
        }

        private static float Ang(float u, float v) => Mathf.Atan2(v - 0.5f, u - 0.5f);

        private static void Tex(string key, int size, Func<float, float, Color> pixel)
        {
            string path = TextureFolder + "/T_TC_" + key + ".png";
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    pixels[y * size + x] = pixel((x + 0.5f) / size, (y + 0.5f) / size);
                }
            }

            texture.SetPixels(pixels);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.alphaIsTransparency = true;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.wrapMode = key == "Trail" ? TextureWrapMode.Clamp : TextureWrapMode.Clamp;
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.maxTextureSize = size;
            var android = importer.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = size;
            android.format = TextureImporterFormat.ASTC_6x6;
            importer.SetPlatformTextureSettings(android);
            importer.SaveAndReimport();
            _textures[key] = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Material MakeMaterial(string name, Texture2D texture, bool additive)
        {
            string path = MaterialFolder + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool created = material == null;
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (created)
            {
                material = new Material(shader);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
            }

            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", additive ? 2f : 0f);
            material.SetFloat("_BlendOp", (float)BlendOp.Add);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.SetFloat("_SoftParticlesEnabled", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            material.DisableKeyword("_SOFTPARTICLES_ON");
            material.enableInstancing = true;
            material.renderQueue = (int)RenderQueue.Transparent;
            if (created)
            {
                AssetDatabase.CreateAsset(material, path);
            }
            else
            {
                EditorUtility.SetDirty(material);
            }

            return material;
        }

        // =================================================================== particle layers

        /// <summary>How a layer is drawn.</summary>
        private enum Draw
        {
            Billboard,   // faces the camera
            Ground,      // lies flat on the ground (shock rings, runes) - reads well from the top-down camera
            Stretch,     // stretched along its velocity (sparks, streaks, tracers)
            Upright,     // vertical, faces the camera around the Y axis (wisps, bolts, flames)
        }

        private enum Emit
        {
            Point,
            Sphere,      // radius
            Hemisphere,  // radius, upward half
            Cone,        // along +Z: angle, radius
            Ring,        // flat circle edge on the ground: radius
            Disc,        // flat circle area: radius
        }

        /// <summary>One particle layer of an effect. Sizes are diameters in metres, times in seconds.</summary>
        private sealed class Layer
        {
            public string Name = "Layer";
            public string Material = "Glow";
            public Draw Draw = Draw.Billboard;
            public Emit Emit = Emit.Point;
            public float EmitRadius, EmitAngle = 25f;
            public int Count = 1;
            public float Delay;
            public float LifeMin = 0.2f, LifeMax = 0.2f;
            public float SpeedMin, SpeedMax;
            public float SizeMin = 1f, SizeMax = 1f;
            public Color ColorA = Color.white, ColorB = Color.white;
            public Color FadeTo = Color.white;    // colour multiplier at the end of life
            public float AlphaPeak = 0.12f;       // when it reaches full alpha (0 = born opaque)
            public float SizeStart = 1f, SizeEnd = 1f, SizePeakAt = -1f, SizePeak = 1f; // relative curve
            public float Gravity, Drag;
            public float Orbital, Radial;         // velocity over lifetime (orbit around Y, out(+)/in(-) from centre)
            public float SpinMin, SpinMax;        // degrees / s
            public bool RandomRotation = true;
            public float StretchLength = 2.5f, StretchVelocity = 0.06f;
            public bool Local;                    // simulate in the effect's own space (follows a moving parent)
            public bool Loop;                     // looping emitter (projectiles, statuses)
            public float Rate;                    // loop: particles / s
            public float RateOverDistance;        // loop: particles / m travelled
            public int MaxParticles = -1;
            public int Sorting;
            public Vector3 Offset;
        }

        private static Layer L(string name, string material, Draw draw = Draw.Billboard) => new Layer { Name = name, Material = material, Draw = draw };

        private static ParticleSystem BuildLayer(Transform parent, Layer l)
        {
            var go = new GameObject(l.Name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = l.Offset;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            _particleSystems++;

            var main = ps.main;
            main.playOnAwake = l.Loop;
            main.loop = l.Loop;
            main.duration = l.Loop ? 1f : Mathf.Max(0.05f, l.LifeMax + l.Delay);
            main.startDelay = l.Delay;
            main.startLifetime = new ParticleSystem.MinMaxCurve(l.LifeMin, l.LifeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(l.SpeedMin, l.SpeedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(l.SizeMin, l.SizeMax);
            main.startColor = new ParticleSystem.MinMaxGradient(l.ColorA, l.ColorB);
            main.gravityModifier = l.Gravity;
            main.simulationSpace = l.Local ? ParticleSystemSimulationSpace.Local : ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = l.MaxParticles > 0 ? l.MaxParticles : Mathf.Max(1, l.Loop ? Mathf.CeilToInt((l.Rate + l.RateOverDistance * 12f) * l.LifeMax) + 2 : l.Count);
            main.startRotation = l.RandomRotation ? new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f) : new ParticleSystem.MinMaxCurve(0f);
            main.cullingMode = ParticleSystemCullingMode.Automatic;
            main.ringBufferMode = ParticleSystemRingBufferMode.Disabled;

            var emission = ps.emission;
            if (l.Loop)
            {
                emission.rateOverTime = l.Rate;
                emission.rateOverDistance = l.RateOverDistance;
                emission.SetBursts(Array.Empty<ParticleSystem.Burst>());
            }
            else
            {
                emission.rateOverTime = 0f;
                emission.rateOverDistance = 0f;
                emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)l.Count) });
            }

            var shape = ps.shape;
            switch (l.Emit)
            {
                case Emit.Point:
                    shape.enabled = false;
                    break;
                case Emit.Sphere:
                    shape.enabled = true;
                    shape.shapeType = ParticleSystemShapeType.Sphere;
                    shape.radius = Mathf.Max(0.001f, l.EmitRadius);
                    break;
                case Emit.Hemisphere:
                    shape.enabled = true;
                    shape.shapeType = ParticleSystemShapeType.Hemisphere;
                    shape.radius = Mathf.Max(0.001f, l.EmitRadius);
                    shape.rotation = new Vector3(-90f, 0f, 0f);
                    break;
                case Emit.Cone:
                    shape.enabled = true;
                    shape.shapeType = ParticleSystemShapeType.Cone;
                    shape.angle = l.EmitAngle;
                    shape.radius = Mathf.Max(0.001f, l.EmitRadius);
                    break;
                case Emit.Ring:
                case Emit.Disc:
                    shape.enabled = true;
                    shape.shapeType = ParticleSystemShapeType.Circle;
                    shape.radius = Mathf.Max(0.001f, l.EmitRadius);
                    shape.radiusThickness = l.Emit == Emit.Ring ? 0f : 1f;
                    shape.rotation = new Vector3(90f, 0f, 0f); // lie flat on XZ
                    break;
            }

            // size over life: start -> (peak) -> end, relative to the start size
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            var keys = new List<Keyframe> { new Keyframe(0f, l.SizeStart) };
            if (l.SizePeakAt > 0f && l.SizePeakAt < 1f)
            {
                keys.Add(new Keyframe(l.SizePeakAt, l.SizePeak));
            }

            keys.Add(new Keyframe(1f, l.SizeEnd));
            float max = 0.0001f;
            foreach (Keyframe k in keys)
            {
                max = Mathf.Max(max, k.value);
            }

            for (int i = 0; i < keys.Count; i++)
            {
                keys[i] = new Keyframe(keys[i].time, keys[i].value / max);
            }

            sol.size = new ParticleSystem.MinMaxCurve(max, new AnimationCurve(keys.ToArray()));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(l.FadeTo, 1f) },
                l.AlphaPeak > 0f
                    ? new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, l.AlphaPeak), new GradientAlphaKey(0f, 1f) }
                    : new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.45f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(gradient);

            if (l.Drag > 0f)
            {
                var limit = ps.limitVelocityOverLifetime;
                limit.enabled = true;
                limit.limit = 1000f;
                limit.drag = l.Drag;
                limit.multiplyDragByParticleSize = false;
                limit.multiplyDragByParticleVelocity = true;
            }

            if (Mathf.Abs(l.Orbital) > 0f || Mathf.Abs(l.Radial) > 0f)
            {
                var vel = ps.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.Local;
                vel.orbitalX = 0f;
                vel.orbitalY = l.Orbital;
                vel.orbitalZ = 0f;
                vel.radial = l.Radial;
                vel.x = vel.y = vel.z = 0f;
            }

            if (l.SpinMin != 0f || l.SpinMax != 0f)
            {
                var rot = ps.rotationOverLifetime;
                rot.enabled = true;
                rot.z = new ParticleSystem.MinMaxCurve(l.SpinMin * Mathf.Deg2Rad, l.SpinMax * Mathf.Deg2Rad);
            }

            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = Mat(l.Material);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.sortingOrder = l.Sorting;
            renderer.alignment = ParticleSystemRenderSpace.View;
            renderer.maxParticleSize = 3f;
            switch (l.Draw)
            {
                case Draw.Billboard:
                    renderer.renderMode = ParticleSystemRenderMode.Billboard;
                    break;
                case Draw.Ground:
                    renderer.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
                    break;
                case Draw.Upright:
                    renderer.renderMode = ParticleSystemRenderMode.VerticalBillboard;
                    break;
                case Draw.Stretch:
                    renderer.renderMode = ParticleSystemRenderMode.Stretch;
                    renderer.lengthScale = l.StretchLength;
                    renderer.velocityScale = l.StretchVelocity;
                    renderer.cameraVelocityScale = 0f;
                    break;
            }

            return ps;
        }

        // =================================================================== effect prefabs

        /// <summary>A built one-shot effect: prefab + VfxDefinition.</summary>
        private static VfxDefinition Effect(string name, IList<Layer> layers, int poolMax = 32, int maxConcurrent = 0, bool upright = true, int prewarm = 2)
        {
            var root = new GameObject("Vfx_TC_" + name);
            try
            {
                var systems = new List<ParticleSystem>();
                float life = 0.1f;
                foreach (Layer l in layers)
                {
                    systems.Add(BuildLayer(root.transform, l));
                    life = Mathf.Max(life, l.Delay + l.LifeMax);
                }

                var pooled = root.AddComponent<PooledVfx>();
                var so = new SerializedObject(pooled);
                SerializedProperty array = so.FindProperty("_particleSystems");
                array.arraySize = systems.Count;
                for (int i = 0; i < systems.Count; i++)
                {
                    array.GetArrayElementAtIndex(i).objectReferenceValue = systems[i];
                }

                so.FindProperty("_keepWorldUpright").boolValue = upright;
                so.ApplyModifiedPropertiesWithoutUndo();

                string prefabPath = PrefabFolder + "/Vfx_TC_" + name + ".prefab";
                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                _prefabs++;

                string defPath = DataFolder + "/VfxDefinition_TC_" + name + ".asset";
                var definition = AssetDatabase.LoadAssetAtPath<VfxDefinition>(defPath);
                if (definition == null)
                {
                    definition = ScriptableObject.CreateInstance<VfxDefinition>();
                    AssetDatabase.CreateAsset(definition, defPath);
                }

                var dso = new SerializedObject(definition);
                dso.FindProperty("_id").stringValue = "vfx_tc_" + name.ToLowerInvariant();
                dso.FindProperty("_prefab").objectReferenceValue = prefab.GetComponent<PooledVfx>();
                dso.FindProperty("_lifetime").floatValue = life + 0.05f;
                dso.FindProperty("_poolPrewarmCount").intValue = prewarm;
                dso.FindProperty("_poolDefaultCapacity").intValue = Mathf.Max(prewarm, Mathf.Min(8, poolMax));
                dso.FindProperty("_poolMaximumSize").intValue = poolMax;
                dso.FindProperty("_maxConcurrent").intValue = maxConcurrent;
                dso.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(definition);
                return definition;
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>A looping attached visual (status effects): plain particle prefab, no PooledVfx.</summary>
        private static GameObject LoopingPrefab(string name, IList<Layer> layers)
        {
            var root = new GameObject("Vfx_TC_" + name);
            try
            {
                foreach (Layer l in layers)
                {
                    l.Loop = true;
                    BuildLayer(root.transform, l).GetComponent<ParticleSystem>();
                }

                _prefabs++;
                return PrefabUtility.SaveAsPrefabAsset(root, PrefabFolder + "/Vfx_TC_" + name + ".prefab");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void EnsureFolder(string path)
        {
            string[] parts = path.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }

                current = next;
            }
        }

        private static Color C(int rgb, float a = 1f) => new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, a);
    }
}
