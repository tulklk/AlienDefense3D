using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static AlienDefense.EditorTools.Campaign.CampaignAssets;

namespace AlienDefense.EditorTools.Campaign
{
    /// <summary>Level 05 underwater atmosphere assets (2026-11-19 visual overhaul): the tileable caustics texture, the
    /// SeaLit conversion every SeaKit material goes through (caustics from above + optional kelp sway), the sea-floor
    /// caustics overlay material, light-shaft material + mesh, and the particle prefabs (plankton / marine snow zone,
    /// three bubble emitters, current streaks). Everything is written to fixed paths and rewritten on every build.
    /// Shaders: Assets/_Game/Shaders/Level05 (SeaLit, CausticsOverlay, LightShaft).</summary>
    public static class Level05Atmosphere
    {
        public const string Kit = "Sea";
        private const string TextureFolder = ArtRoot + "/Textures";
        private const string CausticsPath = TextureFolder + "/T_L05_Caustics.png";
        private const string ParticleFolder = PrefabRoot + "/Sea";

        public const float CausticsScale = 7.5f;

        private static Texture2D _caustics;

        // ------------------------------------------------------------------ caustics texture

        /// <summary>256 px tileable caustics web: bright thin lines along the edges of a wrapped jittered Voronoi
        /// (F2 - F1), slightly blurred by mips. R channel only is read.</summary>
        public static Texture2D Caustics()
        {
            if (_caustics != null)
            {
                return _caustics;
            }

            EnsureFolder(TextureFolder);
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(CausticsPath);
            var importer = AssetImporter.GetAtPath(CausticsPath) as TextureImporter;
            const string Signature = "L05Caustics v1";
            if (existing != null && importer != null && importer.userData == Signature)
            {
                return _caustics = existing;
            }

            const int size = 256, cells = 7;
            var random = new System.Random(5150);
            var points = new Vector2[cells, cells];
            for (int y = 0; y < cells; y++)
            {
                for (int x = 0; x < cells; x++)
                {
                    points[x, y] = new Vector2(x + 0.15f + (float)random.NextDouble() * 0.7f, y + 0.15f + (float)random.NextDouble() * 0.7f);
                }
            }

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            for (int py = 0; py < size; py++)
            {
                for (int px = 0; px < size; px++)
                {
                    var p = new Vector2((px + 0.5f) / size * cells, (py + 0.5f) / size * cells);
                    int cx = Mathf.FloorToInt(p.x), cy = Mathf.FloorToInt(p.y);
                    float f1 = float.MaxValue, f2 = float.MaxValue;
                    for (int oy = -1; oy <= 1; oy++)
                    {
                        for (int ox = -1; ox <= 1; ox++)
                        {
                            int gx = cx + ox, gy = cy + oy;
                            int wx = ((gx % cells) + cells) % cells, wy = ((gy % cells) + cells) % cells;
                            Vector2 q = points[wx, wy] + new Vector2(gx - wx, gy - wy);
                            float d = Vector2.Distance(p, q);
                            if (d < f1)
                            {
                                f2 = f1;
                                f1 = d;
                            }
                            else if (d < f2)
                            {
                                f2 = d;
                            }
                        }
                    }

                    float edge = f2 - f1;
                    float v = Mathf.Pow(Mathf.Clamp01(1f - edge * 3.2f), 2.6f) + 0.06f * Mathf.Clamp01(1f - f1);
                    byte b = (byte)Mathf.RoundToInt(Mathf.Clamp01(v) * 255f);
                    pixels[py * size + px] = new Color32(b, b, b, 255);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();
            File.WriteAllBytes(CausticsPath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(CausticsPath);
            importer = (TextureImporter)AssetImporter.GetAtPath(CausticsPath);
            importer.textureType = TextureImporterType.SingleChannel;
            importer.textureShape = TextureImporterShape.Texture2D;
            importer.sRGBTexture = false;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.maxTextureSize = 256;
            importer.textureCompression = TextureImporterCompression.Compressed;
            importer.userData = Signature;
            importer.SaveAndReimport();
            return _caustics = AssetDatabase.LoadAssetAtPath<Texture2D>(CausticsPath);
        }

        public static void ResetCache()
        {
            _caustics = null;
        }

        // ------------------------------------------------------------------ materials

        /// <summary>Switches a campaign material (already filled by CampaignAssets.Mat / Glow) to SeaLit, keeping its
        /// colour, smoothness and emission. causticsStrength 0 = none (glows), sway in metres at 6 m height.</summary>
        public static Material ToSeaLit(Material material, float sway = 0f, float causticsStrength = 0.7f)
        {
            if (material == null || IsLocked(material))
            {
                return material;
            }

            Shader shader = Shader.Find("AlienDefense/Level05/SeaLit");
            if (shader == null)
            {
                Debug.LogWarning("[Level05] SeaLit shader missing - " + material.name + " stays URP Lit.");
                return material;
            }

            Color baseColor = material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : Color.white;
            Color emission = material.IsKeywordEnabled("_EMISSION") && material.HasProperty("_EmissionColor") ? material.GetColor("_EmissionColor") : Color.black;
            float smoothness = material.HasProperty("_Smoothness") ? material.GetFloat("_Smoothness") : 0.3f;
            if (material.shader != shader)
            {
                material.shader = shader;
            }

            material.SetColor("_BaseColor", baseColor);
            material.SetColor("_EmissionColor", emission);
            material.SetFloat("_Smoothness", smoothness);
            material.SetTexture("_CausticsMap", Caustics());
            material.SetColor("_CausticsColor", new Color(0.55f, 1f, 0.92f));
            material.SetFloat("_CausticsStrength", emission.maxColorComponent > 1.2f ? 0f : causticsStrength);
            material.SetFloat("_CausticsScale", CausticsScale);
            material.SetFloat("_CausticsSpeed", 0.045f);
            material.SetFloat("_Sway", sway);
            material.SetFloat("_SwayBaseY", 2f);
            material.SetFloat("_SwaySpeed", 0.85f);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Mat(...) then SeaLit in one call.</summary>
        public static Material Sea(string name, Color color, float smoothness = 0.3f, float metallic = 0f, Color emission = default, float sway = 0f)
        {
            return ToSeaLit(Mat(Kit, name, color, smoothness, metallic, emission), sway);
        }

        public static Material SeaGlow(string name, Color color, float intensity)
        {
            return ToSeaLit(Glow(Kit, name, color, intensity));
        }

        private static Material ShaderMaterial(string name, string shaderName)
        {
            string folder = ArtRoot + "/Materials/" + Kit;
            EnsureFolder(folder);
            string path = folder + "/MAT_" + Kit + "_" + name + ".mat";
            Shader shader = Shader.Find(shaderName);
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            else if (shader != null && material.shader != shader)
            {
                material.shader = shader;
            }

            return material;
        }

        public static Material CausticsOverlay()
        {
            Material m = ShaderMaterial("CausticsFloor", "AlienDefense/Level05/CausticsOverlay");
            m.SetTexture("_CausticsMap", Caustics());
            m.SetColor("_CausticsColor", new Color(0.42f, 0.95f, 0.85f));
            m.SetFloat("_CausticsStrength", 0.9f);
            m.SetFloat("_CausticsScale", CausticsScale);
            m.SetFloat("_CausticsSpeed", 0.045f);
            EditorUtility.SetDirty(m);
            return m;
        }

        public static Material LightShaft(string name, Color color)
        {
            Material m = ShaderMaterial("Shaft_" + name, "AlienDefense/Level05/LightShaft");
            m.SetColor("_Color", color);
            m.SetFloat("_StreakSpeed", 0.12f);
            m.SetFloat("_Pulse", 0.35f);
            m.SetFloat("_NearFade", 9f);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Unit shaft quad (x -0.5..0.5, y 0..1) with generous bounds (the shader turns it to the camera).</summary>
        public static Mesh ShaftMesh()
        {
            var mesh = new Mesh { name = "SM_L05_Shaft" };
            mesh.SetVertices(new[] { new Vector3(-0.5f, 0f, 0f), new Vector3(0.5f, 0f, 0f), new Vector3(0.5f, 1f, 0f), new Vector3(-0.5f, 1f, 0f) });
            mesh.SetUVs(0, new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) });
            mesh.SetNormals(new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back });
            mesh.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
            Mesh saved = SaveMesh(Kit, "L05_Shaft", mesh);
            saved.bounds = new Bounds(new Vector3(0f, 0.5f, 0f), new Vector3(1.2f, 1.2f, 1.2f));
            EditorUtility.SetDirty(saved);
            return saved;
        }

        // ------------------------------------------------------------------ particles

        public enum Bubbles
        {
            /// <summary>Slow column of mixed bubbles (vents, reef, oxygen stations).</summary>
            Column,

            /// <summary>Thin fast stream leaning with the current (pipes, chimneys, subs).</summary>
            Stream,

            /// <summary>Burst of big wobbling bubbles every few seconds (rifts, reactor, hangars).</summary>
            Burst,
        }

        public static GameObject BubblePrefab(Bubbles kind)
        {
            string path = ParticleFolder + "/PF_Sea_Bubble" + kind + ".prefab";
            EnsureFolder(ParticleFolder);
            var go = new GameObject("PF_Sea_Bubble" + kind);
            try
            {
                var ps = go.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                ParticleSystem.MainModule main = ps.main;
                main.loop = true;
                main.playOnAwake = true;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.startColor = new Color(0.78f, 0.97f, 1f, 0.8f);
                ParticleSystem.EmissionModule emission = ps.emission;
                ParticleSystem.ShapeModule shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.rotation = new Vector3(-90f, 0f, 0f);
                ParticleSystem.VelocityOverLifetimeModule velocity = ps.velocityOverLifetime;
                velocity.enabled = true;
                velocity.space = ParticleSystemSimulationSpace.World;
                switch (kind)
                {
                    case Bubbles.Column:
                        main.duration = 5f;
                        main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 5.5f);
                        main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.5f);
                        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.3f);
                        main.maxParticles = 22;
                        emission.rateOverTime = 4.5f;
                        shape.angle = 8f;
                        shape.radius = 0.35f;
                        velocity.x = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);
                        velocity.z = new ParticleSystem.MinMaxCurve(0.15f, 0.3f);
                        break;
                    case Bubbles.Stream:
                        main.duration = 3f;
                        main.startLifetime = new ParticleSystem.MinMaxCurve(2f, 3f);
                        main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 2.8f);
                        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
                        main.maxParticles = 20;
                        emission.rateOverTime = 8f;
                        shape.angle = 4f;
                        shape.radius = 0.08f;
                        velocity.x = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
                        velocity.z = new ParticleSystem.MinMaxCurve(0.35f, 0.55f);
                        break;
                    default:
                        main.duration = 4f;
                        main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 6f);
                        main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
                        main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.6f);
                        main.maxParticles = 16;
                        emission.rateOverTime = 0f;
                        emission.SetBursts(new[] { new ParticleSystem.Burst(0.2f, 5, 8, 1, 4f) });
                        shape.angle = 18f;
                        shape.radius = 0.6f;
                        velocity.x = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
                        velocity.z = new ParticleSystem.MinMaxCurve(0.1f, 0.35f);
                        break;
                }

                velocity.y = new ParticleSystem.MinMaxCurve(0f, 0f);
                ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.35f));
                ParticleSystem.ColorOverLifetimeModule colour = ps.colorOverLifetime;
                colour.enabled = true;
                colour.color = Fade(0.12f, 0.8f);
                Finish(go, AdditiveGlow(Kit, "Bubble", new Color(0.7f, 0.95f, 1f, 0.9f)));
                return PrefabUtility.SaveAsPrefabAsset(go, path);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        /// <summary>A box of slowly drifting plankton / marine snow / bioluminescent motes (additive soft dots). One
        /// system covers a big zone; it simulates only while its bounds are on screen.</summary>
        public static GameObject PlanktonPrefab()
        {
            string path = ParticleFolder + "/PF_Sea_PlanktonZone.prefab";
            EnsureFolder(ParticleFolder);
            var go = new GameObject("PF_Sea_PlanktonZone");
            try
            {
                var ps = go.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                ParticleSystem.MainModule main = ps.main;
                main.duration = 10f;
                main.loop = true;
                main.prewarm = true;
                main.playOnAwake = true;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.startLifetime = new ParticleSystem.MinMaxCurve(9f, 14f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.12f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.17f);
                var colours = new Gradient();
                colours.SetKeys(
                    new[]
                    {
                        new GradientColorKey(new Color(0.85f, 0.97f, 1f), 0f), new GradientColorKey(new Color(0.27f, 0.96f, 0.83f), 0.35f),
                        new GradientColorKey(new Color(0.52f, 0.81f, 1f), 0.6f), new GradientColorKey(new Color(0.88f, 0.37f, 1f), 0.82f),
                        new GradientColorKey(new Color(1f, 0.84f, 0.48f), 1f),
                    },
                    new[] { new GradientAlphaKey(0.75f, 0f), new GradientAlphaKey(0.75f, 1f) });
                main.startColor = new ParticleSystem.MinMaxGradient(colours) { mode = ParticleSystemGradientMode.RandomColor };
                main.maxParticles = 150;
                ParticleSystem.EmissionModule emission = ps.emission;
                emission.rateOverTime = 13f;
                ParticleSystem.ShapeModule shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(64f, 9f, 64f);
                shape.position = new Vector3(0f, 5.5f, 0f);
                ParticleSystem.VelocityOverLifetimeModule velocity = ps.velocityOverLifetime;
                velocity.enabled = true;
                velocity.space = ParticleSystemSimulationSpace.World;
                velocity.x = new ParticleSystem.MinMaxCurve(-0.12f, 0.05f);
                velocity.y = new ParticleSystem.MinMaxCurve(-0.04f, 0.06f);
                velocity.z = new ParticleSystem.MinMaxCurve(0.18f, 0.38f); // the city's current flows towards +Z
                ParticleSystem.ColorOverLifetimeModule colour = ps.colorOverLifetime;
                colour.enabled = true;
                colour.color = Fade(0.15f, 0.8f);
                Finish(go, AdditiveGlow(Kit, "Plankton", new Color(1f, 1f, 1f, 0.85f)));
                return PrefabUtility.SaveAsPrefabAsset(go, path);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        /// <summary>Long faint streaks drifting with the current at mid-water (stretched billboards): the "the water
        /// moves" cue over open ground.</summary>
        public static GameObject CurrentStreakPrefab()
        {
            string path = ParticleFolder + "/PF_Sea_CurrentStreaks.prefab";
            EnsureFolder(ParticleFolder);
            var go = new GameObject("PF_Sea_CurrentStreaks");
            try
            {
                var ps = go.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                ParticleSystem.MainModule main = ps.main;
                main.duration = 8f;
                main.loop = true;
                main.prewarm = true;
                main.playOnAwake = true;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 7f);
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.3f);
                main.startColor = new Color(0.6f, 1f, 0.95f, 0.35f);
                main.maxParticles = 14;
                ParticleSystem.EmissionModule emission = ps.emission;
                emission.rateOverTime = 2.4f;
                ParticleSystem.ShapeModule shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(60f, 4f, 60f);
                shape.position = new Vector3(0f, 7f, 0f);
                ParticleSystem.VelocityOverLifetimeModule velocity = ps.velocityOverLifetime;
                velocity.enabled = true;
                velocity.space = ParticleSystemSimulationSpace.World;
                velocity.x = new ParticleSystem.MinMaxCurve(-0.4f, -0.2f);
                velocity.y = new ParticleSystem.MinMaxCurve(0f, 0f);
                velocity.z = new ParticleSystem.MinMaxCurve(1.6f, 2.4f);
                ParticleSystem.ColorOverLifetimeModule colour = ps.colorOverLifetime;
                colour.enabled = true;
                colour.color = Fade(0.3f, 0.6f);
                Finish(go, AdditiveGlow(Kit, "Streak", new Color(0.6f, 1f, 0.95f, 0.55f)));
                var renderer = go.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.velocityScale = 1.6f;
                renderer.lengthScale = 2f;
                return PrefabUtility.SaveAsPrefabAsset(go, path);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        private static Gradient Fade(float inEnd, float outStart)
        {
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, inEnd), new GradientAlphaKey(0.85f, outStart), new GradientAlphaKey(0f, 1f) });
            return gradient;
        }

        private static void Finish(GameObject go, Material material)
        {
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }
    }
}
