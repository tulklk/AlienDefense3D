using System;
using System.Collections.Generic;
using System.IO;
using AlienDefense.Towers;
using AlienDefense.UI.Defense;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace AlienDefense.EditorTools.TowerModels
{
    /// <summary>Builds the 10 showcase towers of the Tower Collection's announced cards (event / locked / ultimate),
    /// each an independent design with its own silhouette, made from procedural meshes (ProcMesh) and one shared
    /// stylized URP material set:
    /// Pumpkin Soul Cannon, Graveyard Gatling, Bloom Plasma, Storm Coil, Cryo Crystal Obelisk, Singularity Generator,
    /// Arc Tesla Array, Plasma Reactor, Quantum Missile Pod, Omega Annihilator.
    /// Per tower: mesh asset + PF_Tower_*.prefab (TowerRoot / Base / Body / Rotator / Weapon / EnergyCore / Muzzle /
    /// VFXRoot / PreviewAnchor, TowerIdleAnimator), then a transparent 512 px thumbnail rendered with one camera /
    /// light rig and assigned to the matching card in DefenseMetaConfig (name + element + picture; rarity, unlock and
    /// event data untouched). Display only: no TowerDefinition, no gameplay. Re-runnable.</summary>
    public static class ShowcaseTowerBuilder
    {
        private const string ModelRoot = "Assets/_Game/Models/Towers";
        private const string MaterialFolder = ModelRoot + "/Materials";
        private const string ThumbFolder = "Assets/_Game/Art/Sprite/MainMenu/Defense/Towers";
        private const string MetaConfigPath = "Assets/_Game/Data/Towers/DefenseMetaConfig.asset";
        private const int ThumbSize = 512;
        private const int ThumbLayer = 31;

        // ------------------------------------------------------------------ materials

        private static Material _darkSteel, _gunmetal, _lightSteel, _white, _gold, _copper, _black, _purpleMetal, _stone,
            _pumpkin, _orange, _yellow, _red, _mint, _pink, _leaf, _navy, _cloud, _purpleCrystal, _iceGlass, _glass,
            _glowViolet, _glowLavender, _glowGreen, _glowCyan, _glowMagenta, _glowOrange, _glowWhite, _glowYellow,
            _glowRed, _glowToxic, _blackHole;

        private static void CreateMaterials()
        {
            EnsureFolder(MaterialFolder);
            _darkSteel = Lit("M_Tower_DarkSteel", C(0x2E3440), 0.65f, 0.55f);
            _gunmetal = Lit("M_Tower_Gunmetal", C(0x505866), 0.7f, 0.5f);
            _lightSteel = Lit("M_Tower_LightSteel", C(0xA7B2C2), 0.6f, 0.62f);
            _white = Lit("M_Tower_White", C(0xE6EAF2), 0.1f, 0.6f);
            _gold = Lit("M_Tower_Gold", C(0xF2B33D), 0.9f, 0.68f);
            _copper = Lit("M_Tower_Copper", C(0xD9773A), 0.85f, 0.58f);
            _black = Lit("M_Tower_Black", C(0x15161C), 0.5f, 0.6f);
            _purpleMetal = Lit("M_Tower_PurpleMetal", C(0x4A2A73), 0.6f, 0.58f);
            _stone = Lit("M_Tower_Stone", C(0x5A5068), 0f, 0.22f);
            _pumpkin = Lit("M_Tower_Pumpkin", C(0xFF7A1A), 0.15f, 0.55f);
            _orange = Lit("M_Tower_OrangePaint", C(0xF5841F), 0.3f, 0.5f);
            _yellow = Lit("M_Tower_Yellow", C(0xFFD12A), 0.2f, 0.5f);
            _red = Lit("M_Tower_Red", C(0xC9241C), 0.3f, 0.5f);
            _mint = Lit("M_Tower_Mint", C(0x6FE3B4), 0.15f, 0.6f);
            _pink = Lit("M_Tower_Pink", C(0xFF8FC0), 0.1f, 0.6f);
            _leaf = Lit("M_Tower_Leaf", C(0x3E9C3F), 0f, 0.4f);
            _navy = Lit("M_Tower_NavyMetal", C(0x1E3A66), 0.65f, 0.6f);
            _cloud = Lit("M_Tower_StormCloud", C(0x8E9BB3), 0.2f, 0.45f);
            _purpleCrystal = Lit("M_Tower_PurpleCrystal", C(0x9B5CFF), 0.1f, 0.85f, C(0x6A2BC2) * 1.2f);
            _iceGlass = Lit("M_Tower_IceCrystal", C(0x9FE6FF), 0.05f, 0.92f, C(0x3AA9D9) * 0.8f, 0.72f);
            _glass = Lit("M_Tower_Glass", C(0xC9F2FF), 0.05f, 0.95f, Color.black, 0.28f);
            _glowViolet = Glow("M_Tower_GlowViolet", C(0xB85CFF), 3.2f);
            _glowLavender = Glow("M_Tower_GlowLavender", C(0xD7A6FF), 2.4f);
            _glowGreen = Glow("M_Tower_GlowGreen", C(0x5CFFB0), 3f);
            _glowCyan = Glow("M_Tower_GlowCyan", C(0x4FE6FF), 3.2f);
            _glowMagenta = Glow("M_Tower_GlowMagenta", C(0xFF3FBF), 3.2f);
            _glowOrange = Glow("M_Tower_GlowOrange", C(0xFF8A2A), 3f);
            _glowWhite = Glow("M_Tower_GlowWhite", C(0xF2FBFF), 2.6f);
            _glowYellow = Glow("M_Tower_GlowYellow", C(0xFFE14A), 3f);
            _glowRed = Glow("M_Tower_GlowRed", C(0xFF3B2E), 3f);
            _glowToxic = Glow("M_Tower_GlowToxic", C(0x9CFF3A), 3f);
            _blackHole = Lit("M_Tower_BlackHole", C(0x050308), 0f, 0.95f);
        }

        private static Material Lit(string name, Color color, float metallic, float smoothness, Color emission = default, float alpha = 1f)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = shader;
            color.a = alpha;
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            bool emissive = emission.maxColorComponent > 0.001f;
            material.SetColor("_EmissionColor", emissive ? emission : Color.black);
            if (emissive)
            {
                material.EnableKeyword("_EMISSION");
            }
            else
            {
                material.DisableKeyword("_EMISSION");
            }

            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            bool transparent = alpha < 0.999f;
            material.SetFloat("_Surface", transparent ? 1f : 0f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", transparent ? (float)BlendMode.SrcAlpha : (float)BlendMode.One);
            material.SetFloat("_DstBlend", transparent ? (float)BlendMode.OneMinusSrcAlpha : (float)BlendMode.Zero);
            material.SetFloat("_ZWrite", transparent ? 0f : 1f);
            if (transparent)
            {
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.renderQueue = (int)RenderQueue.Transparent;
                material.SetOverrideTag("RenderType", "Transparent");
            }
            else
            {
                material.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.renderQueue = -1;
                material.SetOverrideTag("RenderType", "Opaque");
            }

            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material Glow(string name, Color color, float intensity)
        {
            return Lit(name, Color.Lerp(color, Color.white, 0.25f), 0f, 0.5f, color * intensity);
        }

        // ------------------------------------------------------------------ tower assembly

        private sealed class Tower
        {
            public string Name;
            public string Folder;
            public GameObject Root;
            public readonly List<Mesh> Meshes = new List<Mesh>();
            public readonly List<TowerIdleAnimator.Spin> Spins = new List<TowerIdleAnimator.Spin>();
            public readonly List<TowerIdleAnimator.Bob> Bobs = new List<TowerIdleAnimator.Bob>();
            public readonly List<TowerIdleAnimator.Pulse> Pulses = new List<TowerIdleAnimator.Pulse>();
            public int Triangles;
            public Color Rim;

            public Transform this[string name] => Find(Root.transform, name);
        }

        private static Tower Begin(string name, string group, Color rim)
        {
            var tower = new Tower { Name = name, Folder = $"{ModelRoot}/{group}/{name}", Rim = rim };
            tower.Root = new GameObject(name) { layer = 0 };
            return tower;
        }

        /// <summary>A mesh part (or an empty group when build is null) under parent.</summary>
        private static Transform Part(Tower tower, string name, Transform parent, Vector3 position, Action<ProcMesh> build = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent != null ? parent : tower.Root.transform, false);
            go.transform.localPosition = position;
            if (build != null)
            {
                var pm = new ProcMesh();
                build(pm);
                Mesh mesh = pm.ToMesh($"{tower.Name}_{name}");
                tower.Meshes.Add(mesh);
                tower.Triangles += pm.TriangleCount;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = pm.Materials;
                renderer.shadowCastingMode = ShadowCastingMode.On;
                renderer.receiveShadows = true;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }

            return go.transform;
        }

        private static void Spin(Tower tower, Transform target, Vector3 axis, float degreesPerSecond)
        {
            tower.Spins.Add(new TowerIdleAnimator.Spin { Target = target, Axis = axis, DegreesPerSecond = degreesPerSecond });
        }

        private static void Bob(Tower tower, Transform target, float amplitude, float period, float phase = 0f)
        {
            tower.Bobs.Add(new TowerIdleAnimator.Bob { Target = target, Amplitude = amplitude, Period = period, Phase = phase });
        }

        private static void Pulse(Tower tower, Transform target, float amount, float period, float phase = 0f)
        {
            tower.Pulses.Add(new TowerIdleAnimator.Pulse { Target = target, Amount = amount, Period = period, Phase = phase });
        }

        private static GameObject Finish(Tower tower, out string report)
        {
            var animator = tower.Root.AddComponent<TowerIdleAnimator>();
            animator.EditorSetup(tower.Spins.ToArray(), tower.Bobs.ToArray(), tower.Pulses.ToArray());

            EnsureFolder(tower.Folder);
            string meshPath = $"{tower.Folder}/{tower.Name}_Meshes.asset";
            if (AssetDatabase.LoadMainAssetAtPath(meshPath) != null)
            {
                AssetDatabase.DeleteAsset(meshPath);
            }

            AssetDatabase.CreateAsset(tower.Meshes[0], meshPath);
            for (int i = 1; i < tower.Meshes.Count; i++)
            {
                AssetDatabase.AddObjectToAsset(tower.Meshes[i], meshPath);
            }

            string prefabPath = $"{tower.Folder}/PF_{tower.Name}.prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(tower.Root, prefabPath);
            Object.DestroyImmediate(tower.Root);
            int renderers = prefab.GetComponentsInChildren<MeshRenderer>(true).Length;
            report = $"{tower.Name}: {tower.Triangles:N0} tris, {renderers} renderers";
            return prefab;
        }

        /// <summary>Standard root layout. Every tower gets these; parts are added under them.</summary>
        private static void Skeleton(Tower tower, float coreY, float muzzleY, Vector3 muzzle, bool weapon = true)
        {
            Part(tower, "Base", null, Vector3.zero);
            Part(tower, "Body", null, Vector3.zero);
            Transform rotator = Part(tower, "Rotator", null, Vector3.zero);
            if (weapon)
            {
                Part(tower, "Weapon", rotator, Vector3.zero); // towers that build their own Weapon part pass false
            }

            Part(tower, "EnergyCore", null, new Vector3(0f, coreY, 0f));
            Part(tower, "Muzzle", null, new Vector3(muzzle.x, muzzleY, muzzle.z));
            Part(tower, "VFXRoot", null, new Vector3(0f, coreY, 0f));
            Part(tower, "PreviewAnchor", null, new Vector3(0f, coreY * 0.5f, 0f));
        }

        // ------------------------------------------------------------------ menu

        [MenuItem("AlienDefense/Setup/37. Build Showcase Towers")]
        public static void Run()
        {
            if (Application.isPlaying)
            {
                Debug.LogWarning("[ShowcaseTowerBuilder] Exit Play mode first.");
                return;
            }

            CreateMaterials();
            var built = new List<(string card, string name, GameObject prefab, TowerElement element, Color rim)>();
            var report = new System.Text.StringBuilder("[ShowcaseTowerBuilder]\n");

            void Add(string displayName, TowerElement element, Func<Tower> build)
            {
                Tower tower = build();
                GameObject prefab = Finish(tower, out string line);
                built.Add((tower.Name, displayName, prefab, element, tower.Rim));
                report.AppendLine(line);
            }

            // Order = the announced cards in DefenseMetaConfig (6 event, Engineer House, Research, Level 8, Final Boss).
            Add("Pumpkin Soul Cannon", TowerElement.Void, BuildPumpkinSoul);
            Add("Graveyard Gatling", TowerElement.Poison, BuildGraveyardGatling);
            Add("Bloom Plasma", TowerElement.Poison, BuildBloomPlasma);
            Add("Storm Coil", TowerElement.Electric, BuildStormCoil);
            Add("Cryo Obelisk", TowerElement.Ice, BuildCryoObelisk);
            Add("Singularity", TowerElement.Void, BuildSingularity);
            Add("Arc Tesla", TowerElement.Electric, BuildArcTesla);
            Add("Plasma Reactor", TowerElement.Plasma, BuildPlasmaReactor);
            Add("Quantum Missile", TowerElement.Fire, BuildQuantumMissile);
            Add("Omega Annihilator", TowerElement.Electric, BuildOmega);
            AssetDatabase.SaveAssets();

            var sprites = new Sprite[built.Count];
            EditorSceneManager.SaveOpenScenes(); // the thumbnail studio replaces the open scenes for a moment
            string[] reopen = OpenScenePaths();
            try
            {
                for (int i = 0; i < built.Count; i++)
                {
                    sprites[i] = RenderThumbnail(built[i].prefab, built[i].card, built[i].rim);
                }
            }
            finally
            {
                Reopen(reopen);
            }

            report.AppendLine(AssignCards(built, sprites));
            AssetDatabase.SaveAssets();
            Debug.Log(report.ToString());
        }

        // ================================================================== towers

        // Conventions: Y up, the tower faces -Z (front), base radius ~1, total height ~2.

        private static Tower BuildPumpkinSoul()
        {
            Tower t = Begin("Tower_PumpkinSoul", "Event", C(0xB85CFF));
            Skeleton(t, 1.58f, 0.95f, new Vector3(0.83f, 0f, -0.76f));

            Part(t, "Platform", t["Base"], Vector3.zero, pm =>
            {
                pm.Lathe(_stone, P(0, 0, 1.0f, 0, 1.08f, 0.06f, 1.06f, 0.15f, 0.97f, 0.22f, 0.9f, 0.26f, 0, 0.26f), 9, null, false);
                using (pm.At(new Vector3(0, 0.07f, 0)))
                {
                    pm.Cylinder(_black, 1.09f, 1.09f, 0.05f, 9, false);
                }

                using (pm.At(new Vector3(0, 0.262f, 0)))
                {
                    pm.Torus(_glowViolet, 0.7f, 0.022f, 48, 6);
                }

                for (int i = 0; i < 8; i++)
                {
                    float a = i * 45f + 22.5f;
                    using (pm.At(Dir(a) * 0.8f + Vector3.up * 0.265f, new Vector3(0, -a, 0)))
                    {
                        pm.Box(_glowViolet, new Vector3(0.05f, 0.015f, 0.13f));
                    }
                }

                float[] angles = { 35, 80, 150, 200, 255, 320 };
                float[] heights = { 0.34f, 0.24f, 0.42f, 0.3f, 0.38f, 0.26f };
                for (int i = 0; i < angles.Length; i++)
                {
                    Vector3 d = Dir(angles[i]);
                    using (pm.At(d * 0.98f + Vector3.up * 0.18f, Quaternion.FromToRotation(Vector3.up, (d * 0.45f + Vector3.up).normalized), Vector3.one))
                    {
                        pm.Crystal(_purpleCrystal, 0.085f, heights[i], 0.06f, 5, i);
                    }
                }
            });

            Part(t, "Pedestal", t["Body"], new Vector3(0, 0.26f, 0), pm =>
            {
                pm.Cylinder(_darkSteel, 0.44f, 0.34f, 0.22f, 24);
                using (pm.At(new Vector3(0, 0.22f, 0)))
                {
                    pm.Torus(_gold, 0.34f, 0.035f, 32, 8);
                }

                for (int i = 0; i < 6; i++)
                {
                    using (pm.At(Dir(i * 60f) * 0.42f + Vector3.up * 0.08f, new Vector3(0, -i * 60f, 0)))
                    {
                        pm.Box(_gunmetal, new Vector3(0.12f, 0.12f, 0.06f));
                    }
                }
            });

            Transform rotator = t["Rotator"];
            rotator.localPosition = new Vector3(0, 0.48f, 0);
            rotator.localRotation = Quaternion.Euler(0, 22f, 0); // the carved face turns toward the 3/4 preview camera
            Transform weapon = t["Weapon"];
            weapon.localPosition = new Vector3(0, 0.46f, 0);
            weapon.localScale = Vector3.one * 1.24f; // the pumpkin is the hero shape
            Part(t, "Pumpkin", weapon, Vector3.zero, pm =>
            {
                pm.Lathe(_pumpkin, P(0, -0.36f, 0.3f, -0.35f, 0.5f, -0.27f, 0.6f, -0.12f, 0.63f, 0.02f, 0.6f, 0.16f, 0.5f, 0.28f, 0.3f, 0.36f, 0.12f, 0.34f, 0, 0.3f),
                    60, a => 0.9f + 0.1f * Mathf.Sqrt(Mathf.Abs(Mathf.Sin(a * 5f))));
                using (pm.At(new Vector3(0, -0.02f, 0)))
                {
                    pm.Torus(_gunmetal, 0.632f, 0.035f, 60, 8);
                }

                for (int i = 0; i < 8; i++)
                {
                    using (pm.At(Dir(i * 45f + 22.5f) * 0.66f + Vector3.down * 0.02f))
                    {
                        pm.Sphere(_gold, 0.03f, 8, 6);
                    }
                }

                using (pm.At(new Vector3(0.02f, 0.3f, 0), new Vector3(0, 0, -12)))
                {
                    pm.Cylinder(_leaf, 0.075f, 0.05f, 0.22f, 8);
                }

                // Face: triangle eyes and a jagged grin, glowing violet.
                foreach (float x in new[] { -0.21f, 0.21f })
                {
                    using (pm.At(new Vector3(x, 0.12f, -0.44f), Quaternion.Euler(-90, 0, 0) * Quaternion.Euler(0, -90, 0), Vector3.one))
                    {
                        pm.Cylinder(_glowViolet, 0.14f, 0.15f, 0.2f, 3, false);
                    }
                }

                using (pm.At(new Vector3(0, 0.0f, -0.52f), Quaternion.Euler(-90, 0, 0) * Quaternion.Euler(0, 90, 0), Vector3.one))
                {
                    pm.Cylinder(_glowViolet, 0.06f, 0.06f, 0.12f, 3, false);
                }

                for (int i = 0; i < 6; i++)
                {
                    float x = -0.3f + i * 0.12f;
                    float y = -0.14f + (i % 2 == 0 ? 0.03f : -0.03f);
                    float z = -Mathf.Sqrt(Mathf.Max(0.01f, 0.57f * 0.57f - x * x)) - 0.01f;
                    using (pm.At(new Vector3(x, y, z), new Vector3(0, -x * 60f, i % 2 == 0 ? 28 : -28)))
                    {
                        pm.Box(_glowViolet, new Vector3(0.15f, 0.065f, 0.14f));
                    }
                }

                // Twin soul cannons out of the sides, aimed forward.
                foreach (float side in new[] { -1f, 1f })
                {
                    using (pm.At(new Vector3(side * 0.6f, 0, 0)))
                    {
                        pm.Sphere(_gunmetal, 0.16f, 14, 10);
                    }

                    using (pm.At(new Vector3(side * 0.68f, 0, 0.12f), new Vector3(-90, 0, 0)))
                    {
                        pm.Cylinder(_darkSteel, 0.11f, 0.095f, 0.74f, 16);
                        for (int r = 0; r < 2; r++)
                        {
                            using (pm.At(new Vector3(0, 0.25f + r * 0.2f, 0)))
                            {
                                pm.Torus(_gold, 0.105f, 0.022f, 20, 6);
                            }
                        }

                        using (pm.At(new Vector3(0, 0.72f, 0)))
                        {
                            pm.Torus(_gunmetal, 0.11f, 0.03f, 20, 6);
                            pm.Cylinder(_glowViolet, 0.075f, 0.075f, 0.03f, 16);
                        }
                    }
                }
            });

            Transform core = t["EnergyCore"];
            Part(t, "Cradle", core, new Vector3(0, -0.12f, 0), pm =>
            {
                pm.Torus(_gold, 0.15f, 0.025f, 24, 6);
                for (int i = 0; i < 3; i++)
                {
                    Vector3 d = Dir(i * 120f + 60f);
                    pm.Tube(_gold, ProcMesh.Bezier(d * 0.16f, d * 0.2f + Vector3.up * 0.08f, d * 0.12f + Vector3.up * 0.2f, d * 0.05f + Vector3.up * 0.26f, 8), 0.018f, 6);
                }
            });
            Transform orb = Part(t, "SoulOrb", core, Vector3.zero, pm => pm.Sphere(_glowViolet, 0.13f, 18, 12));
            Transform flame = Part(t, "GhostFlame", core, new Vector3(0, 0.08f, 0), pm =>
            {
                pm.Lathe(_glowLavender, P(0, 0, 0.07f, 0.04f, 0.09f, 0.11f, 0.06f, 0.2f, 0.025f, 0.29f, 0, 0.34f), 14, a => 1f + 0.08f * Mathf.Sin(a * 3f));
            });
            Pulse(t, orb, 0.1f, 1.6f);
            Bob(t, flame, 0.025f, 1.9f);
            Pulse(t, flame, 0.08f, 1.3f, 0.3f);
            return t;
        }

        private static Tower BuildGraveyardGatling()
        {
            Tower t = Begin("Tower_GraveyardGatling", "Event", C(0x9CFF3A));
            Skeleton(t, 1.0f, 0.86f, new Vector3(0, 0, -0.95f));

            Part(t, "Platform", t["Base"], Vector3.zero, pm =>
            {
                pm.Cylinder(_gunmetal, 1.06f, 1.0f, 0.22f, 6, false);
                using (pm.At(new Vector3(0, 0.22f, 0)))
                {
                    pm.Cylinder(_darkSteel, 0.9f, 0.86f, 0.05f, 6, false);
                }

                using (pm.At(new Vector3(0, 0.1f, 0)))
                {
                    pm.Cylinder(_glowViolet, 1.07f, 1.07f, 0.03f, 6, false, false, false);
                }

                for (int i = 0; i < 6; i++)
                {
                    using (pm.At(Dir(i * 60f + 30f) * 0.93f + Vector3.up * 0.27f))
                    {
                        pm.Sphere(_gunmetal, 0.045f, 8, 6);
                    }
                }

                // Tombstones on the back half and a bit of crooked fence.
                (float angle, float h, float tilt)[] stones = { (130, 0.34f, 8), (195, 0.42f, -6), (250, 0.3f, 10) };
                foreach (var s in stones)
                {
                    Vector3 d = Dir(s.angle);
                    using (pm.At(d * 0.72f + Vector3.up * 0.27f, new Vector3(0, -s.angle, s.tilt)))
                    {
                        using (pm.At(new Vector3(0, s.h * 0.4f, 0)))
                        {
                            pm.Box(_stone, new Vector3(0.24f, s.h * 0.8f, 0.07f));
                        }

                        using (pm.At(new Vector3(0, s.h * 0.8f, 0), new Vector3(90, 0, 0)))
                        {
                            pm.Cylinder(_stone, 0.12f, 0.12f, 0.07f, 14, true);
                        }

                        using (pm.At(new Vector3(0, s.h * 0.62f, -0.04f)))
                        {
                            pm.Box(_glowToxic, new Vector3(0.12f, 0.02f, 0.01f));
                        }
                    }
                }

                for (int i = 0; i < 4; i++)
                {
                    float a = 290f + i * 14f;
                    using (pm.At(Dir(a) * 0.8f + Vector3.up * 0.27f, new Vector3(0, -a, i % 2 == 0 ? 7 : -5)))
                    {
                        pm.Box(_black, new Vector3(0.035f, 0.26f, 0.035f));
                        using (pm.At(new Vector3(0, 0.15f, 0)))
                        {
                            pm.Crystal(_black, 0.035f, 0.05f, 0.01f, 4);
                        }
                    }
                }
            });

            Part(t, "Swivel", t["Body"], new Vector3(0, 0.27f, 0), pm =>
            {
                pm.Cylinder(_darkSteel, 0.46f, 0.4f, 0.2f, 24);
                using (pm.At(new Vector3(0, 0.2f, 0)))
                {
                    pm.Torus(_glowViolet, 0.4f, 0.02f, 32, 6);
                }

                foreach (float side in new[] { -1f, 1f })
                {
                    using (pm.At(new Vector3(side * 0.34f, 0.4f, 0)))
                    {
                        pm.Box(_gunmetal, new Vector3(0.09f, 0.48f, 0.42f));
                    }
                }
            });

            Transform rotator = t["Rotator"];
            rotator.localPosition = new Vector3(0, 0.86f, -0.05f);
            Part(t, "Housing", rotator, Vector3.zero, pm =>
            {
                using (pm.At(new Vector3(0, 0, 0.3f), new Vector3(-90, 0, 0)))
                {
                    pm.Cylinder(_gunmetal, 0.3f, 0.3f, 0.5f, 20);
                    using (pm.At(new Vector3(0, 0.5f, 0)))
                    {
                        pm.Cylinder(_darkSteel, 0.27f, 0.22f, 0.08f, 20);
                    }
                }

                using (pm.At(new Vector3(0, 0.0f, 0.42f)))
                {
                    pm.Box(_darkSteel, new Vector3(0.44f, 0.34f, 0.26f));
                }

                using (pm.At(new Vector3(0, 0.33f, 0.2f)))
                {
                    pm.Box(_gunmetal, new Vector3(0.16f, 0.1f, 0.4f));
                }
            });

            Transform weapon = t["Weapon"];
            weapon.localPosition = new Vector3(0, 0, -0.22f);
            Part(t, "Barrels", weapon, Vector3.zero, pm =>
            {
                for (int i = 0; i < 6; i++)
                {
                    float a = i * 60f * Mathf.Deg2Rad;
                    Vector3 offset = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * 0.16f;
                    using (pm.At(offset, new Vector3(-90, 0, 0)))
                    {
                        pm.Cylinder(_black, 0.058f, 0.052f, 0.78f, 10);
                        using (pm.At(new Vector3(0, 0.76f, 0)))
                        {
                            pm.Cylinder(_glowToxic, 0.04f, 0.04f, 0.03f, 10);
                        }
                    }
                }

                foreach (float z in new[] { -0.2f, -0.68f })
                {
                    using (pm.At(new Vector3(0, 0, z), new Vector3(90, 0, 0)))
                    {
                        pm.Torus(_lightSteel, 0.17f, 0.04f, 24, 8);
                    }
                }

                using (pm.At(Vector3.zero, new Vector3(-90, 0, 0)))
                {
                    pm.Cylinder(_gunmetal, 0.07f, 0.07f, 0.74f, 10);
                }
            });

            Transform tank = Part(t, "GhostTank", t["Body"], new Vector3(0, 0.8f, 0.62f), pm =>
            {
                pm.Cylinder(_gunmetal, 0.28f, 0.28f, 0.09f, 20);
                using (pm.At(new Vector3(0, 0.09f, 0)))
                {
                    pm.Cylinder(_glass, 0.24f, 0.24f, 0.62f, 22, true, false, false);
                }

                using (pm.At(new Vector3(0, 0.71f, 0)))
                {
                    pm.Cylinder(_gunmetal, 0.28f, 0.2f, 0.1f, 20);
                    using (pm.At(new Vector3(0, 0.1f, 0)))
                    {
                        pm.Sphere(_glowToxic, 0.06f, 10, 8);
                    }
                }

                for (int i = 0; i < 3; i++)
                {
                    using (pm.At(Dir(i * 120f + 60f) * 0.25f + Vector3.up * 0.4f, new Vector3(0, -(i * 120f + 60f), 0)))
                    {
                        pm.Box(_gunmetal, new Vector3(0.05f, 0.64f, 0.04f));
                    }
                }
            });
            Transform ghost = Part(t, "Ghost", tank, new Vector3(0, 0.3f, 0), pm =>
            {
                pm.Lathe(_glowViolet, P(0, 0, 0.13f, 0.02f, 0.16f, 0.12f, 0.15f, 0.22f, 0.1f, 0.3f, 0, 0.33f), 16, a => 1f + 0.12f * Mathf.Sin(a * 6f));
            });
            Bob(t, ghost, 0.04f, 2.2f);
            Pulse(t, ghost, 0.06f, 1.4f);

            Part(t, "Cables", t["Body"], Vector3.zero, pm =>
            {
                Vector3[] from = { new Vector3(-0.18f, 1.05f, 0.42f), new Vector3(0.18f, 1.1f, 0.42f), new Vector3(0f, 1.28f, 0.48f) };
                Vector3[] to = { new Vector3(-0.2f, 0.95f, 0.36f), new Vector3(0.2f, 0.98f, 0.36f), new Vector3(0f, 1.18f, 0.32f) };
                for (int i = 0; i < 3; i++)
                {
                    Vector3 a = from[i] + new Vector3(0, 0, 0.1f);
                    Vector3 b = to[i];
                    pm.Tube(_glowToxic, ProcMesh.Bezier(new Vector3(a.x * 0.6f, a.y - 0.1f, 0.62f), a + new Vector3(0, 0.25f, 0), b + new Vector3(0, 0.2f, 0.1f), b, 14), 0.026f, 6);
                }
            });

            Spin(t, t["Weapon"], Vector3.forward, 24f);
            return t;
        }

        private static Tower BuildBloomPlasma()
        {
            Tower t = Begin("Tower_BloomPlasma", "Event", C(0x5CFFB0));
            Skeleton(t, 1.22f, 1.22f, new Vector3(0, 0, 0), false);

            Part(t, "Platform", t["Base"], Vector3.zero, pm =>
            {
                pm.Lathe(_white, P(0, 0, 1.0f, 0, 1.05f, 0.05f, 1.02f, 0.16f, 0.9f, 0.2f, 0.4f, 0.22f, 0, 0.22f), 40);
                using (pm.At(new Vector3(0, 0.1f, 0)))
                {
                    pm.Torus(_gold, 1.04f, 0.03f, 48, 6);
                }

                using (pm.At(new Vector3(0, 0.205f, 0)))
                {
                    pm.Cylinder(_mint, 0.78f, 0.74f, 0.04f, 40);
                    pm.Torus(_glowGreen, 0.62f, 0.016f, 40, 6);
                }

                // Vines winding around the rim with a few leaves.
                for (int v = 0; v < 2; v++)
                {
                    var path = new List<Vector3>();
                    for (int i = 0; i <= 40; i++)
                    {
                        float a = (i / 40f) * Mathf.PI * 1.6f + v * Mathf.PI;
                        float r = 0.92f + 0.05f * Mathf.Sin(i * 0.9f);
                        path.Add(new Vector3(Mathf.Cos(a) * r, 0.24f + 0.03f * Mathf.Sin(i * 0.7f), Mathf.Sin(a) * r));
                    }

                    pm.Tube(_leaf, path, 0.035f, 6);
                    for (int l = 0; l < 4; l++)
                    {
                        Vector3 p = path[5 + l * 9];
                        using (pm.At(p + Vector3.up * 0.04f, new Vector3(20, l * 70 + v * 40, 0), new Vector3(0.09f, 0.025f, 0.16f)))
                        {
                            pm.Sphere(_leaf, 1f, 10, 6);
                        }
                    }
                }
            });

            Part(t, "Stem", t["Body"], new Vector3(0, 0.22f, 0), pm =>
            {
                pm.Cylinder(_gold, 0.3f, 0.24f, 0.12f, 24);
                using (pm.At(new Vector3(0, 0.12f, 0)))
                {
                    pm.Cylinder(_lightSteel, 0.13f, 0.11f, 0.68f, 16);
                }

                for (int i = 0; i < 3; i++)
                {
                    using (pm.At(new Vector3(0, 0.28f + i * 0.18f, 0)))
                    {
                        pm.Torus(_gold, 0.12f, 0.025f, 18, 6);
                    }
                }

                // Two side leaves on the stem.
                foreach (float side in new[] { -1f, 1f })
                {
                    using (pm.At(new Vector3(side * 0.22f, 0.42f, 0), new Vector3(0, 0, side * -40), new Vector3(0.24f, 0.03f, 0.12f)))
                    {
                        pm.Sphere(_leaf, 1f, 12, 8);
                    }
                }

                var vine = ProcMesh.Helix(0.15f, 0.12f, 0.8f, 1.5f, 40);
                pm.Tube(_leaf, vine, 0.025f, 6);
            });

            Transform head = t["Rotator"];
            head.localPosition = new Vector3(0, 1.02f, 0);
            Part(t, "Receptacle", head, Vector3.zero, pm =>
            {
                pm.Lathe(_gold, P(0, -0.1f, 0.14f, -0.08f, 0.26f, 0.0f, 0.3f, 0.08f, 0.26f, 0.12f, 0, 0.12f), 28);
            });

            Transform petals = Part(t, "Weapon", head, Vector3.zero);
            for (int i = 0; i < 6; i++)
            {
                float a = i * 60f + 30f;
                Part(t, "Petal" + i, petals, Vector3.zero, pm =>
                {
                    using (pm.At(Vector3.zero, new Vector3(0, -a, 0)))
                    {
                        using (pm.At(new Vector3(0, 0.13f, -0.4f), new Vector3(34, 0, 0), new Vector3(0.28f, 0.055f, 0.5f)))
                        {
                            pm.Sphere(_mint, 1f, 18, 10);
                        }

                        using (pm.At(new Vector3(0, 0.115f, -0.41f), new Vector3(34, 0, 0), new Vector3(0.305f, 0.045f, 0.53f)))
                        {
                            pm.Sphere(_gold, 1f, 18, 8);
                        }

                        using (pm.At(new Vector3(0, 0.39f, -0.79f), new Vector3(34, 0, 0), new Vector3(0.15f, 0.05f, 0.15f)))
                        {
                            pm.Sphere(_pink, 1f, 12, 8);
                        }

                        using (pm.At(new Vector3(0, 0.17f, -0.4f), new Vector3(34, 0, 0)))
                        {
                            pm.Box(_glowGreen, new Vector3(0.022f, 0.014f, 0.72f));
                        }
                    }
                });
            }

            Transform core = t["EnergyCore"];
            core.localPosition = new Vector3(0, 1.24f, 0);
            Part(t, "Emitter", core, new Vector3(0, -0.06f, 0), pm =>
            {
                pm.Torus(_gold, 0.24f, 0.03f, 28, 8);
                for (int i = 0; i < 6; i++)
                {
                    using (pm.At(Dir(i * 60f) * 0.24f))
                    {
                        pm.Sphere(_glowCyan, 0.035f, 8, 6);
                    }
                }
            });
            Transform orb = Part(t, "PlasmaOrb", core, new Vector3(0, 0.06f, 0), pm =>
            {
                pm.Sphere(_glowGreen, 0.19f, 20, 14);
            });
            Transform halo = Part(t, "OrbHalo", core, new Vector3(0, 0.06f, 0), pm =>
            {
                using (pm.At(Vector3.zero, new Vector3(70, 0, 20)))
                {
                    pm.Torus(_glowCyan, 0.27f, 0.012f, 32, 4);
                }
            });
            Pulse(t, orb, 0.09f, 1.5f);
            Spin(t, halo, Vector3.up, 40f);
            Pulse(t, petals, 0.045f, 3.2f);
            return t;
        }

        private static Tower BuildStormCoil()
        {
            Tower t = Begin("Tower_StormCoil", "Event", C(0x4FE6FF));
            Skeleton(t, 1.62f, 1.62f, new Vector3(0, 0, 0));

            Part(t, "Drum", t["Base"], Vector3.zero, pm =>
            {
                pm.Cylinder(_navy, 0.95f, 0.9f, 0.3f, 32);
                for (int i = 0; i < 8; i++)
                {
                    using (pm.At(Dir(i * 45f) * 0.93f + Vector3.up * 0.15f, new Vector3(0, -i * 45f, 0)))
                    {
                        pm.Box(_lightSteel, new Vector3(0.32f, 0.16f, 0.04f));
                        using (pm.At(new Vector3(0, 0, -0.025f)))
                        {
                            pm.Box(_glowCyan, new Vector3(0.18f, 0.025f, 0.01f));
                        }
                    }
                }

                using (pm.At(new Vector3(0, 0.3f, 0)))
                {
                    pm.Lathe(_white, P(0, 0, 0.9f, 0, 0.94f, 0.04f, 0.85f, 0.1f, 0.6f, 0.13f, 0.3f, 0.14f, 0, 0.14f), 36, a => 1f + 0.04f * Mathf.Sin(a * 7f) + 0.02f * Mathf.Sin(a * 13f));
                }

                for (int i = 0; i < 14; i++)
                {
                    float a = i * (360f / 14f);
                    float len = 0.1f + 0.08f * Mathf.Abs(Mathf.Sin(i * 1.7f));
                    using (pm.At(Dir(a) * 0.9f + Vector3.up * 0.02f, new Vector3(180, 0, 0)))
                    {
                        pm.Cylinder(_iceGlass, 0.04f, 0f, len, 6, false, true, false);
                    }
                }
            });

            Part(t, "Coil", t["Body"], Vector3.zero, pm =>
            {
                using (pm.At(new Vector3(0, 0.42f, 0)))
                {
                    pm.Cylinder(_lightSteel, 0.42f, 0.38f, 0.09f, 28);
                }

                using (pm.At(new Vector3(0, 1.32f, 0)))
                {
                    pm.Cylinder(_lightSteel, 0.38f, 0.32f, 0.09f, 28);
                }

                pm.Tube(_copper, ProcMesh.Helix(0.33f, 0.52f, 1.32f, 5.5f, 220), 0.055f, 8);
                for (int i = 0; i < 4; i++)
                {
                    using (pm.At(Dir(i * 90f + 45f) * 0.3f + Vector3.up * 0.5f))
                    {
                        pm.Cylinder(_navy, 0.03f, 0.03f, 0.84f, 8);
                    }
                }
            });

            Transform core = Part(t, "CoilCore", t["Body"], new Vector3(0, 0.5f, 0), pm =>
            {
                pm.Cylinder(_glowCyan, 0.14f, 0.14f, 0.84f, 18);
            });
            Pulse(t, core, 0.08f, 1.1f);

            Transform cloud = t["EnergyCore"];
            Part(t, "Cloud", cloud, Vector3.zero, pm =>
            {
                (Vector3 p, float r)[] puffs =
                {
                    (new Vector3(0, 0.02f, 0), 0.32f), (new Vector3(-0.3f, -0.04f, 0.05f), 0.22f), (new Vector3(0.3f, -0.03f, -0.02f), 0.24f),
                    (new Vector3(0.08f, -0.05f, -0.28f), 0.21f), (new Vector3(-0.12f, -0.06f, 0.28f), 0.2f), (new Vector3(0.14f, 0.18f, 0.06f), 0.2f),
                };
                foreach (var puff in puffs)
                {
                    using (pm.At(puff.p, Vector3.zero, new Vector3(1f, 0.82f, 1f)))
                    {
                        pm.Sphere(_cloud, puff.r, 18, 12);
                    }
                }

                using (pm.At(new Vector3(0, -0.2f, 0), Vector3.zero, new Vector3(1, 0.3f, 1)))
                {
                    pm.Sphere(_glowCyan, 0.3f, 18, 8);
                }
            });

            Part(t, "Bolts", cloud, Vector3.zero, pm =>
            {
                Vector3[][] bolts =
                {
                    new[] { new Vector3(0.3f, 0.05f, -0.1f), new Vector3(0.5f, 0.12f, -0.15f), new Vector3(0.46f, 0.2f, -0.2f), new Vector3(0.64f, 0.3f, -0.26f) },
                    new[] { new Vector3(-0.3f, 0.05f, -0.05f), new Vector3(-0.48f, 0.16f, -0.12f), new Vector3(-0.42f, 0.24f, -0.14f), new Vector3(-0.6f, 0.38f, -0.2f) },
                    new[] { new Vector3(0.05f, 0.3f, 0.02f), new Vector3(0.12f, 0.46f, -0.04f), new Vector3(0.02f, 0.52f, -0.02f), new Vector3(0.1f, 0.7f, -0.08f) },
                };
                foreach (Vector3[] bolt in bolts)
                {
                    pm.Tube(_glowYellow, bolt, 0.035f, 5, true, 0.012f);
                }
            });
            Bob(t, cloud, 0.03f, 2.6f);
            return t;
        }

        private static Tower BuildCryoObelisk()
        {
            Tower t = Begin("Tower_CryoObelisk", "Event", C(0x9FE6FF));
            Skeleton(t, 1.1f, 1.9f, new Vector3(0, 0, 0), false);

            Part(t, "Platform", t["Base"], Vector3.zero, pm =>
            {
                pm.Cylinder(_navy, 1.06f, 1.0f, 0.28f, 6, false);
                using (pm.At(new Vector3(0, 0.28f, 0)))
                {
                    pm.Cylinder(_lightSteel, 0.9f, 0.84f, 0.06f, 6, false);
                    pm.Cylinder(_white, 1.0f, 0.95f, 0.025f, 6, false);
                }

                using (pm.At(new Vector3(0, 0.14f, 0)))
                {
                    pm.Cylinder(_glowCyan, 1.07f, 1.07f, 0.025f, 6, false, false, false);
                }

                for (int i = 0; i < 6; i++)
                {
                    Vector3 d = Dir(i * 60f);
                    using (pm.At(d * 0.86f + Vector3.up * 0.33f, Quaternion.FromToRotation(Vector3.up, (d * 0.5f + Vector3.up).normalized), Vector3.one))
                    {
                        pm.Crystal(_iceGlass, 0.09f, 0.22f + 0.08f * (i % 2), 0.05f, 5, i);
                    }
                }
            });

            Part(t, "Collar", t["Body"], new Vector3(0, 0.34f, 0), pm =>
            {
                pm.Cylinder(_navy, 0.42f, 0.32f, 0.28f, 6, false);
                using (pm.At(new Vector3(0, 0.14f, 0)))
                {
                    pm.Cylinder(_glowCyan, 0.385f, 0.385f, 0.03f, 6, false, false, false);
                }

                for (int i = 0; i < 3; i++)
                {
                    using (pm.At(Dir(i * 120f) * 0.3f + Vector3.up * 0.28f, new Vector3(0, -i * 120f, 0)))
                    {
                        pm.Box(_lightSteel, new Vector3(0.08f, 0.2f, 0.08f));
                    }
                }
            });

            Transform crystal = Part(t, "Weapon", t["Rotator"], new Vector3(0, 0.62f, 0), pm =>
            {
                pm.Crystal(_iceGlass, 0.33f, 1.5f, 0.18f, 6, 0.3f);
                using (pm.At(new Vector3(-0.22f, -0.05f, 0.08f), new Vector3(0, 0, 22)))
                {
                    pm.Crystal(_iceGlass, 0.12f, 0.45f, 0.06f, 5, 1f);
                }

                using (pm.At(new Vector3(0.2f, -0.05f, -0.1f), new Vector3(-14, 0, -18)))
                {
                    pm.Crystal(_iceGlass, 0.1f, 0.36f, 0.06f, 5, 2f);
                }
            });
            Part(t, "CrystalCore", crystal, Vector3.zero, pm => pm.Crystal(_glowWhite, 0.13f, 1.05f, 0.08f, 6, 0.3f));
            Bob(t, crystal, 0.03f, 3f);

            Transform pods = Part(t, "EmitterRing", t["EnergyCore"], Vector3.zero);
            for (int i = 0; i < 3; i++)
            {
                float a = i * 120f;
                Part(t, "CryoEmitter" + i, pods, Dir(a) * 0.72f, pm =>
                {
                    using (pm.At(Vector3.zero, Quaternion.LookRotation(-Dir(a)) * Quaternion.Euler(90, 0, 0), Vector3.one * 1.45f))
                    {
                        pm.Lathe(_navy, P(0, -0.16f, 0.07f, -0.14f, 0.1f, -0.06f, 0.1f, 0.06f, 0.08f, 0.12f, 0.06f, 0.14f, 0, 0.14f), 14);
                        using (pm.At(new Vector3(0, 0.14f, 0)))
                        {
                            pm.Sphere(_glowCyan, 0.065f, 12, 8);
                        }

                        using (pm.At(new Vector3(0, -0.04f, 0)))
                        {
                            pm.Torus(_lightSteel, 0.105f, 0.02f, 16, 6);
                        }

                        foreach (float side in new[] { -1f, 1f })
                        {
                            using (pm.At(new Vector3(side * 0.12f, -0.08f, 0)))
                            {
                                pm.Box(_lightSteel, new Vector3(0.06f, 0.14f, 0.02f));
                            }
                        }
                    }
                });
            }

            Spin(t, pods, Vector3.up, 22f);
            Bob(t, pods, 0.04f, 2.4f, 0.25f);
            return t;
        }

        private static Tower BuildSingularity()
        {
            Tower t = Begin("Tower_Singularity", "Event", C(0xFF3FBF));
            Skeleton(t, 1.45f, 1.45f, new Vector3(0, 0, 0));

            Part(t, "Platform", t["Base"], Vector3.zero, pm =>
            {
                pm.Lathe(_black, P(0, 0, 1.12f, 0, 1.16f, 0.06f, 1.12f, 0.16f, 0.98f, 0.2f, 0.9f, 0.28f, 0.6f, 0.3f, 0, 0.3f), 48);
                using (pm.At(new Vector3(0, 0.12f, 0)))
                {
                    pm.Torus(_glowMagenta, 1.15f, 0.018f, 64, 6);
                }

                using (pm.At(new Vector3(0, 0.21f, 0)))
                {
                    pm.Torus(_purpleMetal, 0.98f, 0.04f, 64, 8);
                }

                using (pm.At(new Vector3(0, 0.302f, 0)))
                {
                    pm.Torus(_glowCyan, 0.62f, 0.014f, 48, 4);
                    pm.Torus(_glowMagenta, 0.82f, 0.012f, 48, 4);
                }

                for (int i = 0; i < 12; i++)
                {
                    using (pm.At(Dir(i * 30f) * 0.72f + Vector3.up * 0.3f, new Vector3(0, -i * 30f, 0)))
                    {
                        pm.Box(i % 2 == 0 ? _glowCyan : _glowMagenta, new Vector3(0.02f, 0.01f, 0.14f));
                    }
                }
            });

            Part(t, "Emitter", t["Body"], new Vector3(0, 0.3f, 0), pm =>
            {
                pm.Cylinder(_purpleMetal, 0.36f, 0.26f, 0.3f, 24);
                using (pm.At(new Vector3(0, 0.3f, 0)))
                {
                    pm.Lathe(_black, P(0, 0, 0.26f, 0, 0.36f, 0.08f, 0.38f, 0.12f, 0, 0.06f), 28);
                    pm.Torus(_glowCyan, 0.33f, 0.018f, 28, 6);
                }
            });

            Part(t, "ClawArms", t["Body"], Vector3.zero, pm =>
            {
                for (int i = 0; i < 3; i++)
                {
                    Vector3 d = Dir(i * 120f + 60f);
                    Vector3[] arm = ProcMesh.Bezier(d * 0.95f + Vector3.up * 0.28f, d * 1.25f + Vector3.up * 0.9f, d * 0.75f + Vector3.up * 1.45f, d * 0.42f + Vector3.up * 1.42f, 20);
                    pm.Tube(_purpleMetal, arm, 0.075f, 8, true, 0.045f);
                    using (pm.At(d * 0.95f + Vector3.up * 0.3f))
                    {
                        pm.Sphere(_gunmetal, 0.12f, 12, 8);
                    }

                    using (pm.At(d * 1.18f + Vector3.up * 0.86f))
                    {
                        pm.Sphere(_gunmetal, 0.085f, 12, 8);
                    }

                    using (pm.At(d * 0.4f + Vector3.up * 1.42f, Quaternion.FromToRotation(Vector3.up, -d), Vector3.one))
                    {
                        pm.Cylinder(_glowMagenta, 0.05f, 0f, 0.12f, 8, true, true, false);
                    }
                }
            });

            Transform core = t["EnergyCore"];
            Part(t, "BlackHole", core, Vector3.zero, pm => pm.Sphere(_blackHole, 0.26f, 24, 16));
            Transform disk = Part(t, "AccretionDisk", core, Vector3.zero, pm =>
            {
                using (pm.At(Vector3.zero, new Vector3(14, 0, 8), new Vector3(1f, 0.3f, 1f)))
                {
                    pm.Torus(_glowMagenta, 0.42f, 0.09f, 40, 10);
                }

                using (pm.At(Vector3.zero, new Vector3(14, 0, 8)))
                {
                    pm.Torus(_glowViolet, 0.56f, 0.012f, 48, 4);
                }
            });
            Spin(t, disk, Vector3.up, 60f);
            Bob(t, core, 0.04f, 3f);

            Vector3[] tilts = { new Vector3(70, 0, 0), new Vector3(70, 60, 0), new Vector3(70, -60, 0) };
            for (int r = 0; r < 3; r++)
            {
                Transform holder = Part(t, $"Ring0{r + 1}", core, Vector3.zero);
                holder.localRotation = Quaternion.Euler(tilts[r]);
                float radius = 0.68f + r * 0.05f;
                Transform ring = Part(t, "Ring", holder, Vector3.zero, pm =>
                {
                    pm.Torus(_purpleMetal, radius, 0.032f, 56, 8);
                    for (int n = 0; n < 3; n++)
                    {
                        using (pm.At(Dir(n * 120f) * radius))
                        {
                            pm.Sphere(_glowCyan, 0.05f, 10, 8);
                        }
                    }
                });
                Spin(t, ring, Vector3.up, 30f + r * 18f * (r % 2 == 0 ? 1f : -1f));
            }

            return t;
        }

        private static Tower BuildArcTesla()
        {
            Tower t = Begin("Tower_ArcTesla", "Locked", C(0x4FE6FF));
            Skeleton(t, 1.78f, 1.78f, new Vector3(0, 0, 0), false);

            Part(t, "Platform", t["Base"], Vector3.zero, pm =>
            {
                pm.Cylinder(_gunmetal, 1.06f, 1.0f, 0.22f, 6, false);
                using (pm.At(new Vector3(0, 0.22f, 0)))
                {
                    pm.Cylinder(_darkSteel, 0.92f, 0.88f, 0.05f, 6, false);
                }

                for (int i = 0; i < 24; i++)
                {
                    float a = i * 15f;
                    using (pm.At(Dir(a) * 1.04f + Vector3.up * 0.11f, new Vector3(0, -a, 18)))
                    {
                        pm.Box(i % 2 == 0 ? _yellow : _black, new Vector3(0.24f, 0.07f, 0.02f));
                    }
                }

                for (int i = 0; i < 6; i++)
                {
                    using (pm.At(Dir(i * 60f + 30f) * 0.84f + Vector3.up * 0.27f))
                    {
                        pm.Cylinder(_lightSteel, 0.04f, 0.04f, 0.04f, 6, false);
                    }
                }

                foreach (float side in new[] { -1f, 1f })
                {
                    pm.Tube(_copper, ProcMesh.Bezier(new Vector3(side * 0.75f, 0.3f, 0.3f), new Vector3(side * 0.6f, 0.45f, 0.4f), new Vector3(side * 0.45f, 0.45f, 0.35f), new Vector3(side * 0.36f, 0.42f, 0.2f), 12), 0.04f, 6);
                }
            });

            Part(t, "Capacitor", t["Body"], new Vector3(0, 0.27f, 0), pm =>
            {
                pm.Cylinder(_darkSteel, 0.38f, 0.36f, 0.6f, 24);
                for (int i = 0; i < 4; i++)
                {
                    using (pm.At(new Vector3(0, 0.12f + i * 0.12f, 0)))
                    {
                        pm.Torus(_copper, 0.39f, 0.035f, 28, 8);
                    }
                }

                using (pm.At(new Vector3(0, 0.3f, -0.36f)))
                {
                    pm.Box(_yellow, new Vector3(0.2f, 0.18f, 0.03f));
                    using (pm.At(new Vector3(0, 0, -0.02f)))
                    {
                        pm.Crystal(_black, 0.05f, 0.05f, 0.05f, 3);
                    }
                }

                using (pm.At(new Vector3(0, 0.6f, 0)))
                {
                    pm.Cylinder(_orange, 0.44f, 0.4f, 0.08f, 24);
                    using (pm.At(new Vector3(0, 0.08f, 0)))
                    {
                        pm.Box(_gunmetal, new Vector3(0.5f, 0.12f, 0.24f));
                    }
                }
            });

            Transform prongs = Part(t, "Weapon", t["Rotator"], new Vector3(0, 0.96f, 0));
            foreach (float side in new[] { -1f, 1f })
            {
                Part(t, side < 0 ? "ProngL" : "ProngR", prongs, new Vector3(side * 0.18f, 0, 0), pm =>
                {
                    using (pm.At(Vector3.zero, new Vector3(0, 0, -side * 24f)))
                    {
                        pm.Cylinder(_gunmetal, 0.08f, 0.06f, 0.95f, 12);
                        for (int i = 0; i < 4; i++)
                        {
                            using (pm.At(new Vector3(0, 0.25f + i * 0.15f, 0)))
                            {
                                pm.Cylinder(_white, 0.13f - i * 0.012f, 0.1f - i * 0.012f, 0.06f, 14);
                            }
                        }

                        using (pm.At(new Vector3(0, 0.98f, 0)))
                        {
                            pm.Sphere(_glowCyan, 0.1f, 12, 8);
                            pm.Torus(_copper, 0.11f, 0.025f, 16, 6);
                        }
                    }
                });
            }

            Transform core = t["EnergyCore"];
            Transform orb = Part(t, "ElectricOrb", core, Vector3.zero, pm =>
            {
                pm.Sphere(_glowWhite, 0.12f, 16, 12);
                pm.Sphere(_glowCyan, 0.17f, 18, 12);
            });
            Part(t, "Arcs", core, Vector3.zero, pm =>
            {
                foreach (float side in new[] { -1f, 1f })
                {
                    Vector3 tip = new Vector3(side * 0.6f, 0.13f, 0);
                    var arc = new List<Vector3>();
                    for (int i = 0; i <= 6; i++)
                    {
                        float k = i / 6f;
                        Vector3 p = Vector3.Lerp(new Vector3(side * 0.12f, 0, 0), tip, k);
                        p.y += (i % 2 == 0 ? 0.05f : -0.05f) * Mathf.Sin(k * Mathf.PI);
                        p.z += (i % 3 == 0 ? 0.03f : -0.03f);
                        arc.Add(p);
                    }

                    pm.Tube(_glowWhite, arc, 0.016f, 4);
                }
            });
            Pulse(t, orb, 0.14f, 0.9f);
            Bob(t, core, 0.03f, 2f);
            return t;
        }

        private static Tower BuildPlasmaReactor()
        {
            Tower t = Begin("Tower_PlasmaReactor", "Locked", C(0xB85CFF));
            Skeleton(t, 0.82f, 1.6f, new Vector3(0, 0, -0.3f));

            Part(t, "Platform", t["Base"], Vector3.zero, pm =>
            {
                pm.Lathe(_white, P(0, 0, 1.0f, 0, 1.04f, 0.06f, 1.0f, 0.14f, 0.82f, 0.18f, 0.78f, 0.24f, 0, 0.24f), 48);
                using (pm.At(new Vector3(0, 0.12f, 0)))
                {
                    pm.Torus(_glowViolet, 1.035f, 0.016f, 56, 6);
                }

                using (pm.At(new Vector3(0, 0.24f, 0)))
                {
                    pm.Cylinder(_darkSteel, 0.7f, 0.66f, 0.04f, 40);
                    pm.Torus(_glowCyan, 0.58f, 0.012f, 40, 4);
                }

                for (int i = 0; i < 8; i++)
                {
                    using (pm.At(Dir(i * 45f) * 0.9f + Vector3.up * 0.2f, new Vector3(0, -i * 45f, 0)))
                    {
                        pm.Box(_darkSteel, new Vector3(0.18f, 0.05f, 0.1f));
                    }
                }
            });

            Part(t, "LowerCap", t["Body"], new Vector3(0, 0.28f, 0), pm =>
            {
                pm.Cylinder(_darkSteel, 0.46f, 0.42f, 0.2f, 32);
                using (pm.At(new Vector3(0, 0.2f, 0)))
                {
                    pm.Torus(_white, 0.42f, 0.03f, 32, 8);
                }
            });
            Part(t, "Chamber", t["Body"], new Vector3(0, 0.48f, 0), pm =>
            {
                pm.Cylinder(_glass, 0.36f, 0.36f, 0.72f, 32, true, false, false);
            });
            Part(t, "UpperCap", t["Body"], new Vector3(0, 1.2f, 0), pm =>
            {
                pm.Cylinder(_darkSteel, 0.42f, 0.44f, 0.16f, 32);
                using (pm.At(new Vector3(0, 0.16f, 0)))
                {
                    pm.Lathe(_white, P(0, 0, 0.42f, 0, 0.38f, 0.1f, 0.26f, 0.18f, 0.12f, 0.21f, 0, 0.21f), 32);
                }
            });

            Transform core = t["EnergyCore"];
            Transform plasma = Part(t, "PlasmaSphere", core, Vector3.zero, pm =>
            {
                pm.Sphere(_glowWhite, 0.12f, 16, 12);
                pm.Sphere(_glowCyan, 0.2f, 20, 14);
            });
            Transform halo = Part(t, "PlasmaHalo", core, Vector3.zero, pm =>
            {
                using (pm.At(Vector3.zero, new Vector3(60, 0, 0)))
                {
                    pm.Torus(_glowViolet, 0.27f, 0.014f, 32, 4);
                }

                using (pm.At(Vector3.zero, new Vector3(-60, 30, 0)))
                {
                    pm.Torus(_glowViolet, 0.29f, 0.012f, 32, 4);
                }
            });
            Pulse(t, plasma, 0.1f, 1.2f);
            Spin(t, halo, Vector3.up, 70f);

            Transform arms = Part(t, "ContainmentArms", t["Rotator"], Vector3.zero, pm =>
            {
                for (int i = 0; i < 3; i++)
                {
                    Vector3 d = Dir(i * 120f + 60f);
                    pm.Tube(_lightSteel, ProcMesh.Bezier(d * 0.44f + Vector3.up * 0.42f, d * 0.68f + Vector3.up * 0.55f, d * 0.68f + Vector3.up * 1.1f, d * 0.44f + Vector3.up * 1.26f, 18), 0.055f, 8);
                    using (pm.At(d * 0.62f + Vector3.up * 0.84f, Quaternion.LookRotation(d), Vector3.one))
                    {
                        pm.Box(_darkSteel, new Vector3(0.14f, 0.18f, 0.08f));
                        using (pm.At(new Vector3(0, 0, 0.045f)))
                        {
                            pm.Box(_glowViolet, new Vector3(0.06f, 0.1f, 0.01f));
                        }
                    }
                }

                using (pm.At(new Vector3(0, 0.84f, 0)))
                {
                    pm.Torus(_glowViolet, 0.39f, 0.014f, 40, 4);
                }
            });
            Spin(t, arms, Vector3.up, 10f);

            Part(t, "FocusEmitter", t["Weapon"], new Vector3(0, 1.5f, 0), pm =>
            {
                using (pm.At(Vector3.zero, new Vector3(-35, 0, 0)))
                {
                    pm.Cylinder(_darkSteel, 0.12f, 0.07f, 0.34f, 16);
                    using (pm.At(new Vector3(0, 0.12f, 0)))
                    {
                        pm.Torus(_glowCyan, 0.1f, 0.018f, 18, 6);
                    }

                    using (pm.At(new Vector3(0, 0.36f, 0)))
                    {
                        pm.Sphere(_glowWhite, 0.06f, 12, 8);
                    }
                }
            });
            return t;
        }

        private static Tower BuildQuantumMissile()
        {
            Tower t = Begin("Tower_QuantumMissile", "Ultimate", C(0xFF8A2A));
            Skeleton(t, 0.55f, 0.8f, new Vector3(0, 0, -0.6f), false);

            Part(t, "Platform", t["Base"], Vector3.zero, pm =>
            {
                pm.Cylinder(_darkSteel, 1.16f, 1.06f, 0.24f, 8, false);
                using (pm.At(new Vector3(0, 0.24f, 0)))
                {
                    pm.Cylinder(_gunmetal, 0.98f, 0.94f, 0.05f, 8, false);
                }

                using (pm.At(new Vector3(0, 0.12f, 0)))
                {
                    pm.Cylinder(_orange, 1.17f, 1.17f, 0.04f, 8, false, false, false);
                }

                for (int i = 0; i < 4; i++)
                {
                    float a = i * 90f + 45f;
                    using (pm.At(Dir(a) * 1.1f + Vector3.up * 0.06f, new Vector3(0, -a, 0)))
                    {
                        pm.Box(_gunmetal, new Vector3(0.3f, 0.12f, 0.42f));
                        using (pm.At(new Vector3(0, -0.04f, -0.2f)))
                        {
                            pm.Box(_orange, new Vector3(0.32f, 0.05f, 0.08f));
                        }
                    }
                }
            });

            Transform rotator = t["Rotator"];
            rotator.localPosition = new Vector3(0, 0.29f, 0);
            Part(t, "Turntable", rotator, Vector3.zero, pm =>
            {
                pm.Cylinder(_gunmetal, 0.66f, 0.6f, 0.16f, 32);
                using (pm.At(new Vector3(0, 0.16f, 0)))
                {
                    pm.Torus(_orange, 0.6f, 0.025f, 32, 6);
                }
            });

            // Weapon = the six launch rails; the rockets are separate parts ("Rocket_0".."Rocket_5", one shared mesh) so
            // the in-level TowerMissileMagazine can launch them one by one and reload the rack.
            Transform weapon = Part(t, "Weapon", rotator, Vector3.zero, pm =>
            {
                for (int i = 0; i < 6; i++)
                {
                    Vector3 d = Dir(i * 60f);
                    using (pm.At(d * 0.24f + Vector3.up * 0.16f, Quaternion.FromToRotation(Vector3.up, d), Vector3.one))
                    {
                        pm.Box(_darkSteel, new Vector3(0.12f, 0.3f, 0.1f));
                    }
                }
            });

            Transform first = null;
            for (int i = 0; i < 6; i++)
            {
                Vector3 d = Dir(i * 60f);
                Transform rocket = i == 0
                    ? Part(t, "Rocket_0", weapon, Vector3.zero, QuantumRocket)
                    : Object.Instantiate(first.gameObject, weapon).transform;
                if (i == 0) first = rocket;
                rocket.name = "Rocket_" + i;
                rocket.localPosition = d * 0.58f + Vector3.up * 0.38f;
                rocket.localRotation = Quaternion.FromToRotation(Vector3.up, (d * 0.95f + Vector3.up * 0.7f).normalized);
                rocket.localScale = Vector3.one * 1.45f;
            }

            if (first != null) t.Triangles += 5 * first.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3;

            Transform sensor = Part(t, "Sensor", rotator, new Vector3(0, 0.16f, 0), pm =>
            {
                pm.Lathe(_lightSteel, P(0, 0, 0.32f, 0, 0.31f, 0.1f, 0.25f, 0.22f, 0.14f, 0.3f, 0, 0.33f), 28);
                using (pm.At(new Vector3(0, 0.16f, -0.25f), new Vector3(-80, 0, 0)))
                {
                    pm.Cylinder(_darkSteel, 0.12f, 0.12f, 0.06f, 20);
                    using (pm.At(new Vector3(0, 0.06f, 0)))
                    {
                        pm.Sphere(_glowCyan, 0.09f, 14, 10);
                    }
                }

                using (pm.At(new Vector3(0.08f, 0.32f, 0.05f)))
                {
                    pm.Cylinder(_gunmetal, 0.012f, 0.012f, 0.22f, 6);
                    using (pm.At(new Vector3(0, 0.22f, 0)))
                    {
                        pm.Sphere(_glowOrange, 0.025f, 8, 6);
                    }
                }
            });
            Spin(t, sensor, Vector3.up, 30f);
            Spin(t, t["Weapon"], Vector3.up, 6f);
            return t;
        }

        /// <summary>One alien torpedo along +Y (tail ring at -0.45, nose at +0.465): tail cone, white body with two orange
        /// bands, rounded orange nose, glowing cyan strip, four fins. Shared by the six Rocket_i parts.</summary>
        private static void QuantumRocket(ProcMesh pm)
        {
            using (pm.At(new Vector3(0, -0.4f, 0)))
            {
                pm.Cylinder(_darkSteel, 0.045f, 0.075f, 0.1f, 14);
                pm.Torus(_glowCyan, 0.06f, 0.018f, 16, 6);
            }

            using (pm.At(new Vector3(0, -0.3f, 0)))
            {
                pm.Cylinder(_white, 0.08f, 0.08f, 0.52f, 16);
            }

            foreach (float band in new[] { -0.16f, 0.08f })
            {
                using (pm.At(new Vector3(0, band, 0)))
                {
                    pm.Cylinder(_orange, 0.084f, 0.084f, 0.05f, 16);
                }
            }

            using (pm.At(new Vector3(0, 0.22f, 0)))
            {
                pm.Lathe(_orange, P(0.08f, 0, 0.078f, 0.06f, 0.066f, 0.12f, 0.042f, 0.18f, 0.016f, 0.23f, 0, 0.245f), 16);
            }

            using (pm.At(new Vector3(0, 0.0f, -0.075f)))
            {
                pm.Box(_glowCyan, new Vector3(0.025f, 0.12f, 0.02f));
            }

            for (int f = 0; f < 4; f++)
            {
                using (pm.At(Vector3.up * -0.27f, new Vector3(0, f * 90f + 45f, 0)))
                {
                    using (pm.At(new Vector3(0.1f, 0, 0)))
                    {
                        pm.Box(_darkSteel, new Vector3(0.08f, 0.16f, 0.018f));
                    }
                }
            }
        }

        /// <summary>Rebuilds ONLY the Quantum Missile model (rockets as separate parts) - no thumbnails, no card changes.
        /// Then run menu 40 (phases + gameplay prefabs + combat VFX / missile magazine).</summary>
        [MenuItem("AlienDefense/Setup/37b. Rebuild Quantum Missile Model (rocket rack)")]
        public static void RebuildQuantumMissile()
        {
            if (Application.isPlaying)
            {
                Debug.LogWarning("[ShowcaseTowerBuilder] Exit Play mode first.");
                return;
            }

            CreateMaterials();
            Finish(BuildQuantumMissile(), out string line);
            AssetDatabase.SaveAssets();
            Debug.Log("[ShowcaseTowerBuilder] " + line);
        }

        private static Tower BuildOmega()
        {
            Tower t = Begin("Tower_OmegaAnnihilator", "Ultimate", C(0xFFB02E));
            Skeleton(t, 0.82f, 1.42f, new Vector3(0, 0, -1.05f), false);

            Part(t, "Legs", t["Base"], Vector3.zero, pm =>
            {
                for (int i = 0; i < 3; i++)
                {
                    float a = i * 120f + 60f;
                    Vector3 d = Dir(a);
                    using (pm.At(d * 0.72f + Vector3.up * 0.24f, Quaternion.LookRotation(d) * Quaternion.Euler(26, 0, 0), Vector3.one))
                    {
                        pm.Box(_black, new Vector3(0.24f, 0.16f, 0.62f));
                        using (pm.At(new Vector3(0, 0.085f, 0)))
                        {
                            pm.Box(_gold, new Vector3(0.1f, 0.02f, 0.5f));
                        }
                    }

                    using (pm.At(d * 1.04f))
                    {
                        pm.Cylinder(_darkSteel, 0.2f, 0.17f, 0.08f, 16);
                        using (pm.At(new Vector3(0, 0.08f, 0)))
                        {
                            pm.Torus(_gold, 0.16f, 0.02f, 16, 6);
                        }
                    }
                }
            });

            Part(t, "Platform", t["Base"], new Vector3(0, 0.2f, 0), pm =>
            {
                pm.Lathe(_black, P(0, 0, 0.78f, 0, 0.92f, 0.08f, 0.94f, 0.16f, 0.86f, 0.24f, 0.6f, 0.28f, 0, 0.28f), 40);
                using (pm.At(new Vector3(0, 0.12f, 0)))
                {
                    pm.Torus(_gold, 0.94f, 0.03f, 48, 8);
                }

                for (int i = 0; i < 12; i++)
                {
                    using (pm.At(Dir(i * 30f) * 0.9f + Vector3.up * 0.2f))
                    {
                        pm.Sphere(_glowRed, 0.03f, 8, 6);
                    }
                }
            });

            Part(t, "Reactor", t["Body"], new Vector3(0, 0.48f, 0), pm =>
            {
                pm.Lathe(_darkSteel, P(0, 0, 0.5f, 0, 0.56f, 0.12f, 0.54f, 0.3f, 0.42f, 0.44f, 0.22f, 0.5f, 0, 0.5f), 36);
                using (pm.At(new Vector3(0, 0.2f, 0)))
                {
                    pm.Torus(_glowCyan, 0.56f, 0.03f, 48, 6);
                }

                using (pm.At(new Vector3(0, 0.08f, 0)))
                {
                    pm.Torus(_gold, 0.53f, 0.03f, 48, 6);
                }

                using (pm.At(new Vector3(0, 0.25f, -0.5f), new Vector3(-90, 0, 0)))
                {
                    pm.Cylinder(_gold, 0.16f, 0.16f, 0.06f, 20);
                    using (pm.At(new Vector3(0, 0.06f, 0)))
                    {
                        pm.Cylinder(_glowCyan, 0.12f, 0.12f, 0.02f, 20);
                    }
                }

                foreach (float side in new[] { -1f, 1f })
                {
                    using (pm.At(new Vector3(side * 0.5f, 0.25f, -0.18f)))
                    {
                        pm.Sphere(_glowRed, 0.045f, 8, 6);
                    }
                }

                using (pm.At(new Vector3(0, 0.5f, 0)))
                {
                    pm.Cylinder(_glowCyan, 0.05f, 0.05f, 0.32f, 10);
                }
            });

            Transform cannon = t["Rotator"];
            cannon.localPosition = new Vector3(0, 1.42f, 0.08f);
            Part(t, "CannonBody", cannon, Vector3.zero, pm =>
            {
                using (pm.At(new Vector3(0, 0, 0.55f), new Vector3(-90, 0, 0)))
                {
                    pm.Cylinder(_darkSteel, 0.34f, 0.3f, 0.5f, 24);
                    using (pm.At(new Vector3(0, 0.25f, 0)))
                    {
                        pm.Torus(_gold, 0.33f, 0.03f, 28, 6);
                    }
                }

                using (pm.At(new Vector3(0, 0, 0.05f), new Vector3(-90, 0, 0)))
                {
                    pm.Cylinder(_black, 0.17f, 0.15f, 1.1f, 20);
                    for (int i = 0; i < 3; i++)
                    {
                        using (pm.At(new Vector3(0, 0.25f + i * 0.3f, 0)))
                        {
                            pm.Torus(_gold, 0.17f - i * 0.006f, 0.025f, 20, 6);
                        }
                    }

                    using (pm.At(new Vector3(0, 1.08f, 0)))
                    {
                        pm.Lathe(_gold, P(0.15f, 0, 0.22f, 0.06f, 0.24f, 0.14f, 0.2f, 0.16f, 0.15f, 0.12f), 24);
                    }
                }

                // Rear energy fins, crown-like.
                float[] finAngles = { -38, 0, 38 };
                foreach (float fa in finAngles)
                {
                    using (pm.At(new Vector3(0, 0.14f, 0.74f), new Vector3(-28, 0, fa), Vector3.one * 1.7f))
                    {
                        using (pm.At(new Vector3(0, 0.2f, 0), Vector3.zero, new Vector3(0.6f, 1f, 0.12f)))
                        {
                            pm.Crystal(_red, 0.22f, 0.42f, 0.12f, 4);
                        }

                        using (pm.At(new Vector3(0, 0.22f, -0.02f), Vector3.zero, new Vector3(0.35f, 0.85f, 0.1f)))
                        {
                            pm.Crystal(_glowOrange, 0.22f, 0.4f, 0.1f, 4);
                        }
                    }
                }
            });

            Transform rails = Part(t, "Weapon", cannon, Vector3.zero, pm =>
            {
                for (int i = 0; i < 3; i++)
                {
                    float a = (90f + i * 120f) * Mathf.Deg2Rad;
                    Vector3 offset = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * 0.3f;
                    using (pm.At(offset + new Vector3(0, 0, -0.36f)))
                    {
                        pm.Box(_gold, new Vector3(0.07f, 0.07f, 1.0f));
                        using (pm.At(-offset.normalized * 0.04f))
                        {
                            pm.Box(_glowCyan, new Vector3(0.03f, 0.03f, 0.96f));
                        }
                    }
                }

                foreach (float z in new[] { -0.75f, 0.0f })
                {
                    using (pm.At(new Vector3(0, 0, z), new Vector3(90, 0, 0)))
                    {
                        pm.Torus(_gold, 0.3f, 0.025f, 30, 6);
                    }
                }
            });
            Spin(t, rails, Vector3.forward, 14f);

            Transform muzzleCore = Part(t, "MuzzleCore", cannon, new Vector3(0, 0, -1.08f), pm =>
            {
                pm.Sphere(_glowCyan, 0.18f, 18, 12);
                pm.Sphere(_glowWhite, 0.1f, 12, 8);
            });
            Pulse(t, muzzleCore, 0.12f, 1.4f);
            Bob(t, cannon, 0.035f, 2.8f);

            Transform reactorCore = Part(t, "ReactorCore", t["EnergyCore"], new Vector3(0, 0, 0), pm =>
            {
                using (pm.At(new Vector3(0, -0.07f, 0)))
                {
                    pm.Torus(_glowCyan, 0.57f, 0.02f, 48, 4);
                }
            });
            Pulse(t, reactorCore, 0.03f, 1.4f, 0.5f);
            return t;
        }

        // ================================================================== thumbnails

        /// <summary>Renders one card thumbnail (same studio, camera and lights as the showcase towers) without losing
        /// the open scenes: they are saved first and reopened afterwards. <paramref name="yaw"/> turns the model.</summary>
        internal static Sprite RenderCardThumbnail(GameObject prefab, string name, Color rim, float yaw)
        {
            EditorSceneManager.SaveOpenScenes();
            string[] reopen = OpenScenePaths();
            try
            {
                return RenderThumbnail(prefab, name, rim, yaw);
            }
            finally
            {
                Reopen(reopen);
            }
        }

        private static Sprite RenderThumbnail(GameObject prefab, string name, Color rim, float yaw = 0f)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.68f, 0.8f);
            RenderSettings.ambientEquatorColor = new Color(0.45f, 0.46f, 0.52f);
            RenderSettings.ambientGroundColor = new Color(0.22f, 0.22f, 0.27f);
            RenderSettings.fog = false;

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            instance.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * instance.transform.rotation;
            foreach (Transform child in instance.GetComponentsInChildren<Transform>(true))
            {
                child.gameObject.layer = ThumbLayer;
            }

            Light key = MakeLight("Key", new Vector3(48f, 62f, 0f), new Color(1f, 0.96f, 0.9f), 1.35f, LightShadows.Soft);
            MakeLight("Fill", new Vector3(18f, -58f, 0f), new Color(0.62f, 0.75f, 1f), 0.5f, LightShadows.None);
            MakeLight("Rim", new Vector3(12f, 180f + 28f, 0f), Color.Lerp(rim, Color.white, 0.35f), 1.1f, LightShadows.None);
            key.shadowStrength = 0.75f;

            var cameraObject = new GameObject("ThumbCamera");
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
            camera.fieldOfView = 20f;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 100f;
            camera.cullingMask = 1 << ThumbLayer;
            camera.allowHDR = false;
            camera.allowMSAA = true;
            Quaternion view = Quaternion.Euler(26f, 32f, 0f);
            cameraObject.transform.rotation = view;
            camera.aspect = 1f; // square thumbnail: frame for it, not for the Game view

            List<Vector3> points = WorldVertices(instance);
            Frame(camera, points, 0.86f);

            var rt = new RenderTexture(ThumbSize, ThumbSize, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
            camera.targetTexture = rt;
            camera.Render();
            RenderTexture.active = rt;
            var texture = new Texture2D(ThumbSize, ThumbSize, TextureFormat.RGBA32, false);
            texture.ReadPixels(new Rect(0, 0, ThumbSize, ThumbSize), 0, 0);
            texture.Apply();
            RenderTexture.active = null;
            camera.targetTexture = null;
            rt.Release();

            EnsureFolder(ThumbFolder);
            string path = $"{ThumbFolder}/Thumb_{name}.png";
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.maxTextureSize = ThumbSize;
            TextureImporterPlatformSettings android = importer.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.format = TextureImporterFormat.ASTC_5x5;
            android.maxTextureSize = ThumbSize;
            android.compressionQuality = 100;
            importer.SetPlatformTextureSettings(android);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Light MakeLight(string name, Vector3 euler, Color color, float intensity, LightShadows shadows)
        {
            var go = new GameObject(name);
            go.transform.rotation = Quaternion.Euler(euler);
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = intensity;
            light.shadows = shadows;
            light.cullingMask = 1 << ThumbLayer;
            return light;
        }

        private static List<Vector3> WorldVertices(GameObject root)
        {
            var points = new List<Vector3>();
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null)
                {
                    continue;
                }

                Matrix4x4 m = filter.transform.localToWorldMatrix;
                Vector3[] vertices = filter.sharedMesh.vertices;
                for (int i = 0; i < vertices.Length; i += 2)
                {
                    points.Add(m.MultiplyPoint3x4(vertices[i]));
                }
            }

            return points;
        }

        /// <summary>Moves the camera (fixed rotation) so the model's projected silhouette is centred and fills
        /// <paramref name="fill"/> of the frame on its longer side.</summary>
        private static void Frame(Camera camera, List<Vector3> points, float fill)
        {
            Vector3 center = Vector3.zero;
            for (int i = 0; i < points.Count; i++)
            {
                center += points[i];
            }

            center /= Mathf.Max(1, points.Count);
            float distance = 8f;
            Transform tr = camera.transform;
            for (int iteration = 0; iteration < 12; iteration++)
            {
                tr.position = center - tr.forward * distance;
                float minX = 1f, minY = 1f, maxX = 0f, maxY = 0f;
                for (int i = 0; i < points.Count; i++)
                {
                    Vector3 v = camera.WorldToViewportPoint(points[i]);
                    minX = Mathf.Min(minX, v.x);
                    maxX = Mathf.Max(maxX, v.x);
                    minY = Mathf.Min(minY, v.y);
                    maxY = Mathf.Max(maxY, v.y);
                }

                float viewHeight = 2f * distance * Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
                center += tr.right * ((minX + maxX) * 0.5f - 0.5f) * viewHeight + tr.up * ((minY + maxY) * 0.5f - 0.5f) * viewHeight;
                float extent = Mathf.Max(maxX - minX, maxY - minY);
                distance *= Mathf.Clamp(extent / fill, 0.5f, 2f);
            }

            tr.position = center - tr.forward * distance;
        }

        private static string[] OpenScenePaths()
        {
            var paths = new List<string>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene s = SceneManager.GetSceneAt(i);
                if (!string.IsNullOrEmpty(s.path))
                {
                    paths.Add(s.path);
                }
            }

            return paths.ToArray();
        }

        private static void Reopen(string[] paths)
        {
            if (paths.Length == 0)
            {
                EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
                return;
            }

            EditorSceneManager.OpenScene(paths[0], OpenSceneMode.Single);
            for (int i = 1; i < paths.Length; i++)
            {
                EditorSceneManager.OpenScene(paths[i], OpenSceneMode.Additive);
            }
        }

        // ================================================================== cards

        private static string AssignCards(List<(string card, string name, GameObject prefab, TowerElement element, Color rim)> built, Sprite[] sprites)
        {
            var meta = AssetDatabase.LoadAssetAtPath<DefenseMetaConfig>(MetaConfigPath);
            var look = AssetDatabase.LoadAssetAtPath<TowerCardVisualConfig>("Assets/_Game/Data/UI/TowerCardVisualConfig.asset");
            if (meta == null)
            {
                return "DefenseMetaConfig missing - cards not updated";
            }

            var so = new SerializedObject(meta);
            SerializedProperty cards = so.FindProperty("_comingSoonCards");
            int count = Mathf.Min(cards.arraySize, built.Count);
            for (int i = 0; i < count; i++)
            {
                SerializedProperty card = cards.GetArrayElementAtIndex(i);
                card.FindPropertyRelative("Icon").objectReferenceValue = sprites[i];
                card.FindPropertyRelative("PreviewPrefab").objectReferenceValue = built[i].prefab; // the 3D review model
                card.FindPropertyRelative("DisplayName").stringValue = built[i].name;
                card.FindPropertyRelative("Element").intValue = (int)built[i].element;
                Sprite elementIcon = look != null ? look.GetElement(built[i].element).Icon : null;
                if (elementIcon != null)
                {
                    card.FindPropertyRelative("TypeIcon").objectReferenceValue = elementIcon;
                }
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(meta);
            return $"Cards: {count} announced cards got the new picture / name / element";
        }

        // ================================================================== helpers

        private static Vector2[] P(params float[] xy)
        {
            var points = new Vector2[xy.Length / 2];
            for (int i = 0; i < points.Length; i++)
            {
                points[i] = new Vector2(xy[i * 2], xy[i * 2 + 1]);
            }

            return points;
        }

        /// <summary>Horizontal direction; 0 degrees = front (-Z), clockwise seen from above.</summary>
        private static Vector3 Dir(float degrees)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a), 0f, -Mathf.Cos(a));
        }

        private static Color C(int rgb)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
        }

        private static Transform Find(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name)
                {
                    return t;
                }
            }

            return null;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
