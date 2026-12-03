using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using AlienDefense.Towers;
using AlienDefense.Vfx;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace AlienDefense.EditorTools.TowerModels
{
    /// <summary>Builds the 3 in-level visual phases of every tower and bakes them into the gameplay prefabs.
    ///
    /// Per tower (Prefabs/Towers/Phases/&lt;Name&gt;/):
    ///   &lt;Name&gt;_P1.prefab - variant of the tower's source model (TD Sci-Fi turret / showcase PF_Tower_*) + TowerVisualAnchors.
    ///   &lt;Name&gt;_P2.prefab - variant of P1: armour plates, side modules, light strip, cables + a weapon upgrade.
    ///   &lt;Name&gt;_P3.prefab - variant of P2: wide armoured plinth, floating energy ring, antennas, energy core + the elite weapon.
    /// Every added part is built from the showcase towers' own kit (ProcMesh + the shared M_Tower_* materials) or is
    /// a clone of the model's own parts, so the phases stay in the same art style; the source model files are never
    /// touched. Replace a phase later by assigning another model in TowerDefinition > Visual Phases (it needs a
    /// TowerVisualAnchors on its root) - the runtime uses the definition, re-running this menu only re-bakes.
    ///
    /// Gameplay prefab: the old "Model_*" child is replaced by VisualRoot/Model_P1..P3 (P2/P3 inactive) and a
    /// TowerPhaseVisualController; TowerDefinition gets the 3 models + layout (P2 x1.06, P3 x1.12 of P1's size).
    /// Re-runnable; asset GUIDs are kept.</summary>
    public static partial class TowerPhaseVisualBuilder
    {
        private const string PhaseFolder = "Assets/_Game/Prefabs/Towers/Phases";
        private const string MaterialFolder = "Assets/_Game/Models/Towers/Materials";
        private const string TowerDataFolder = "Assets/_Game/Data/Towers";
        private const string ReportPath = "Assets/_Game/EditorReports/TowerPhases/TowerPhaseValidation.md";
        private const string BurstPath = "Assets/_Game/Data/Vfx/Collection/VfxDefinition_ElectricHit.asset";
        private const string FontPath = "Assets/_Game/Font/Fredoka-Bold SDF.asset";
        private const string LabelMaterialPath = "Assets/_Game/Font/Materials/Fredoka_Title.mat";
        private const string TurretSourcePrefix = "Assets/TD_Sci-Fi_Turret1_Example/";
        private const float Phase2Growth = 1.06f;
        private const float Phase3Growth = 1.12f;
        private const float TurretUnit = 2.33f; // TD Sci-Fi turret base radius, in its own units

        // ------------------------------------------------------------------ materials

        private static Material _darkSteel, _gunmetal, _lightSteel, _white, _gold, _copper, _black, _purpleMetal, _navy,
            _orange, _iceGlass, _glass, _glowViolet, _glowGreen, _glowCyan, _glowMagenta, _glowOrange, _glowWhite,
            _glowYellow, _glowRed, _glowToxic;

        private static bool LoadMaterials(StringBuilder report)
        {
            Material M(string name)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialFolder}/M_Tower_{name}.mat");
                if (m == null)
                {
                    report.AppendLine("Missing material M_Tower_" + name + " - run AlienDefense/Setup/37 first.");
                }

                return m;
            }

            _darkSteel = M("DarkSteel"); _gunmetal = M("Gunmetal"); _lightSteel = M("LightSteel"); _white = M("White");
            _gold = M("Gold"); _copper = M("Copper"); _black = M("Black"); _purpleMetal = M("PurpleMetal"); _navy = M("NavyMetal");
            _orange = M("OrangePaint"); _iceGlass = M("IceCrystal"); _glass = M("Glass"); _glowViolet = M("GlowViolet");
            _glowGreen = M("GlowGreen"); _glowCyan = M("GlowCyan"); _glowMagenta = M("GlowMagenta"); _glowOrange = M("GlowOrange");
            _glowWhite = M("GlowWhite"); _glowYellow = M("GlowYellow"); _glowRed = M("GlowRed"); _glowToxic = M("GlowToxic");
            return _gunmetal != null && _glowCyan != null;
        }

        // ------------------------------------------------------------------ build context

        /// <summary>One phase model being dressed. Base parts go under Kit (showcase units: base radius ~1, front = -Z,
        /// Dir(0) = front; the classic turrets get a scaled, turned Kit so the same numbers fit them).</summary>
        private sealed class Ctx
        {
            public string Name;
            public string Tag;
            public Transform Root;
            public Transform Kit;
            public List<Mesh> Meshes;
            public string MeshPath;
            public readonly List<TowerIdleAnimator.Spin> Spins = new List<TowerIdleAnimator.Spin>();
            public readonly List<TowerIdleAnimator.Bob> Bobs = new List<TowerIdleAnimator.Bob>();
            public readonly List<TowerIdleAnimator.Pulse> Pulses = new List<TowerIdleAnimator.Pulse>();
            public Spec Spec;

            public Transform this[string path] => Root.Find(path);
        }

        private sealed class Spec
        {
            public string Id;
            public string Name;
            public bool Classic;
            public float Radius = 1.05f;   // platform radius (kit units)
            public float Deck = 0.3f;      // platform top height
            public float HaloY = 0.9f;     // floating ring height
            public float HaloR = 0.75f;
            public bool Halo = true;
            public Material Accent;        // main glow
            public Material Accent2;       // secondary glow
            public Material Metal;         // armour
            public Material Trim;          // rings / bands
            public string ModuleStyle = "cell"; // cell | tank | crate
            public Action<Ctx> Weapon2;
            public Action<Ctx> Weapon3;
        }

        // ------------------------------------------------------------------ menu

        [MenuItem("AlienDefense/Setup/40. Build Tower Visual Phases")]
        public static void Run()
        {
            Run(classicOnly: false);
        }

        /// <summary>Only the three classic turrets (Blaster, Mortar, Frost) - e.g. after a change to their barrels or
        /// muzzles; the collection towers are left exactly as they are.</summary>
        [MenuItem("AlienDefense/Setup/40b. Rebuild Classic Tower Phases (Blaster, Mortar, Frost)")]
        public static void RunClassic()
        {
            Run(classicOnly: true);
        }

        private static void Run(bool classicOnly)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[TowerPhaseVisualBuilder] Leave Play mode first.");
                return;
            }

            var report = new StringBuilder("[TowerPhaseVisualBuilder]\n");
            if (!LoadMaterials(report))
            {
                Debug.LogError(report.ToString());
                return;
            }

            Dictionary<string, Spec> specs = Specs();
            foreach (string guid in AssetDatabase.FindAssets("t:TowerDefinition", new[] { TowerDataFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var definition = AssetDatabase.LoadAssetAtPath<TowerDefinition>(path);
                if (definition == null || definition.Prefab == null)
                {
                    continue;
                }

                if (!specs.TryGetValue(definition.Id, out Spec spec))
                {
                    report.AppendLine(definition.Id + ": no phase recipe - skipped (keeps its single model).");
                    continue;
                }

                if (classicOnly && !spec.Classic)
                {
                    continue;
                }

                try
                {
                    BuildTower(path, spec, report);
                }
                catch (Exception e)
                {
                    report.AppendLine(definition.Id + ": FAILED " + e.Message);
                    Debug.LogException(e);
                }
            }

            AssetDatabase.SaveAssets();
            // Build-reveal materials for every phase's materials (the setup scans the whole VisualRoot).
            EditorApplication.ExecuteMenuItem("AlienDefense/Setup/Towers/Setup Construction VFX");
            report.AppendLine(Validate(false));
            Debug.Log(report.ToString());
            // Re-apply the combat VFX pass (menu 45): TowerFireMotion + phase muzzles on the rebuilt prefabs.
            TowerVfx.TowerCombatVfxBuilder.Run();
        }

        // ------------------------------------------------------------------ per tower

        private struct MuzzleSpec
        {
            public string Parent;
            public string Name;
            public Vector3 Position;
            public Quaternion Rotation;
        }

        private static void BuildTower(string definitionPath, Spec spec, StringBuilder report)
        {
            var definition = AssetDatabase.LoadAssetAtPath<TowerDefinition>(definitionPath);
            string gameplayPath = AssetDatabase.GetAssetPath(definition.Prefab);
            GameObject gameplay = definition.Prefab.gameObject;
            string folder = $"{PhaseFolder}/{spec.Name}";
            EnsureFolder(folder);

            // What the current prefab knows: the model's source prefab, size, muzzles and turret pivot.
            ReadCurrentModel(gameplay, folder, spec, out GameObject source, out float baseScale, out List<MuzzleSpec> muzzles,
                out string pivotPath, out Vector3 forward);
            if (source == null)
            {
                report.AppendLine(spec.Id + ": source model not found - skipped.");
                return;
            }

            var meshes = new List<Mesh>();
            string meshPath = BeginMeshes(folder, spec.Name);
            string p1Path = $"{folder}/{spec.Name}_P1.prefab";
            string p2Path = $"{folder}/{spec.Name}_P2.prefab";
            string p3Path = $"{folder}/{spec.Name}_P3.prefab";

            // ---- P1: the source model, anchored (classic turrets lose a barrel and their armour: the basic tier)
            var p1 = (GameObject)PrefabUtility.InstantiatePrefab(source);
            try
            {
                var c = NewCtx(spec, p1, "P1", meshes, meshPath);
                if (spec.Classic)
                {
                    ClassicP1(c);
                }
                else
                {
                    foreach (MuzzleSpec m in muzzles)
                    {
                        EnsureMuzzle(p1.transform, m);
                    }

                    Anchor(c, string.IsNullOrEmpty(pivotPath) ? null : p1.transform.Find(pivotPath), forward,
                        MuzzlesOf(p1.transform, muzzles), p1.transform.Find("VFXRoot"));
                }

                FinishCtx(c);
                PrefabUtility.SaveAsPrefabAsset(p1, p1Path);
            }
            finally
            {
                Object.DestroyImmediate(p1);
            }

            // ---- P2: armour, modules, light strip, cables + weapon upgrade
            var p2 = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(p1Path));
            try
            {
                var c = NewCtx(spec, p2, "P2", meshes, meshPath);
                if (spec.Classic)
                {
                    ClassicP2(c);
                }

                ArmourPlates(c);
                SideModules(c);
                LightStrip(c, "LightStrip", spec.Deck + 0.015f, spec.Radius * 0.9f, spec.Accent);
                spec.Weapon2?.Invoke(c);
                FinishCtx(c);
                PrefabUtility.SaveAsPrefabAsset(p2, p2Path);
            }
            finally
            {
                Object.DestroyImmediate(p2);
            }

            // ---- P3: elite - plinth, floating ring, antennas, core + elite weapon
            var p3 = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(p2Path));
            try
            {
                var c = NewCtx(spec, p3, "P3", meshes, meshPath);
                if (spec.Classic)
                {
                    ClassicP3(c);
                }

                Plinth(c);
                if (spec.Halo)
                {
                    HaloRing(c);
                }

                Antennas(c);
                spec.Weapon3?.Invoke(c);
                FinishCtx(c);
                PrefabUtility.SaveAsPrefabAsset(p3, p3Path);
            }
            finally
            {
                Object.DestroyImmediate(p3);
            }



            var models = new[]
            {
                AssetDatabase.LoadAssetAtPath<GameObject>(p1Path),
                AssetDatabase.LoadAssetAtPath<GameObject>(p2Path),
                AssetDatabase.LoadAssetAtPath<GameObject>(p3Path),
            };

            WriteDefinition(definitionPath, models, baseScale);
            BakeIntoGameplayPrefab(gameplayPath, AssetDatabase.LoadAssetAtPath<TowerDefinition>(definitionPath), models);
            report.AppendLine($"{spec.Id}: P1/P2/P3 built in {folder} ({meshes.Count} new parts), baked into {Path.GetFileName(gameplayPath)}");
        }

        /// <summary>Source model + its scale, muzzles and pivot: from the gameplay prefab's "Model_*" child the first
        /// time, from the previously built P1 after that (the gameplay prefab no longer has that child).</summary>
        private static void ReadCurrentModel(GameObject gameplay, string folder, Spec spec, out GameObject source, out float baseScale,
            out List<MuzzleSpec> muzzles, out string pivotPath, out Vector3 forward)
        {
            source = null;
            baseScale = 1f;
            muzzles = new List<MuzzleSpec>();
            pivotPath = null;
            var visual = gameplay.GetComponent<TowerVisual>();
            forward = visual != null ? new SerializedObject(visual).FindProperty("_forwardAxis").vector3Value : Vector3.forward;

            Transform model = null;
            foreach (Transform child in gameplay.transform)
            {
                if (child.name.StartsWith("Model_") && child.GetComponentInChildren<MeshRenderer>(true) != null)
                {
                    model = child;
                    break;
                }
            }

            if (model != null)
            {
                source = PrefabUtility.GetCorrespondingObjectFromSource(model.gameObject);
                baseScale = model.localScale.x;
                var attack = gameplay.GetComponent<TowerAttackController>();
                var so = new SerializedObject(attack);
                AddMuzzle(model, so.FindProperty("_firePoint").objectReferenceValue as Transform, muzzles);
                SerializedProperty extras = so.FindProperty("_extraFirePoints");
                for (int i = 0; i < extras.arraySize; i++)
                {
                    AddMuzzle(model, extras.GetArrayElementAtIndex(i).objectReferenceValue as Transform, muzzles);
                }

                var pivot = visual != null ? new SerializedObject(visual).FindProperty("_turretPivot").objectReferenceValue as Transform : null;
                pivotPath = pivot != null && pivot.IsChildOf(model) ? AnimationUtility.CalculateTransformPath(pivot, model) : null;
                return;
            }

            // Re-run: everything is on the previous P1.
            var p1 = AssetDatabase.LoadAssetAtPath<GameObject>($"{folder}/{spec.Name}_P1.prefab");
            if (p1 == null)
            {
                return;
            }

            source = PrefabUtility.GetCorrespondingObjectFromSource(p1);
            var definitionScale = 1f;
            foreach (string guid in AssetDatabase.FindAssets("t:TowerDefinition", new[] { TowerDataFolder }))
            {
                var d = AssetDatabase.LoadAssetAtPath<TowerDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (d != null && d.Id == spec.Id && d.GetPhaseVisual(1) != null && d.GetPhaseVisual(1).Model != null)
                {
                    definitionScale = d.GetPhaseVisual(1).Scale;
                }
            }

            baseScale = definitionScale;
            var anchors = p1.GetComponent<TowerVisualAnchors>();
            if (anchors != null)
            {
                foreach (Transform m in anchors.Muzzles)
                {
                    AddMuzzle(p1.transform, m, muzzles);
                }

                pivotPath = anchors.TurretPivot != null ? AnimationUtility.CalculateTransformPath(anchors.TurretPivot, p1.transform) : null;
                forward = anchors.ForwardAxis;
            }
        }

        private static void AddMuzzle(Transform model, Transform muzzle, List<MuzzleSpec> list)
        {
            if (muzzle == null || !muzzle.IsChildOf(model))
            {
                return;
            }

            list.Add(new MuzzleSpec
            {
                Parent = muzzle.parent == model ? "" : AnimationUtility.CalculateTransformPath(muzzle.parent, model),
                Name = muzzle.name,
                Position = muzzle.localPosition,
                Rotation = muzzle.localRotation,
            });
        }

        private static Transform EnsureMuzzle(Transform root, MuzzleSpec m)
        {
            Transform parent = string.IsNullOrEmpty(m.Parent) ? root : root.Find(m.Parent);
            if (parent == null)
            {
                parent = root;
            }

            Transform existing = parent.Find(m.Name);
            Transform t = existing != null ? existing : new GameObject(m.Name).transform;
            t.SetParent(parent, false);
            t.localPosition = m.Position;
            t.localRotation = m.Rotation;
            return t;
        }

        private static Transform[] MuzzlesOf(Transform root, List<MuzzleSpec> muzzles)
        {
            var list = new List<Transform>();
            foreach (MuzzleSpec m in muzzles)
            {
                Transform parent = string.IsNullOrEmpty(m.Parent) ? root : root.Find(m.Parent);
                Transform t = parent != null ? parent.Find(m.Name) : null;
                if (t != null)
                {
                    list.Add(t);
                }
            }

            return list.ToArray();
        }

        private static Ctx NewCtx(Spec spec, GameObject root, string tag, List<Mesh> meshes, string meshPath)
        {
            var kit = new GameObject("Upgrades_" + tag).transform;
            kit.SetParent(root.transform, false);
            if (spec.Classic)
            {
                kit.localScale = Vector3.one * TurretUnit;
                kit.localRotation = Quaternion.Euler(0f, 180f, 0f); // the turrets face +Z; the kit's front is -Z
            }

            foreach (Collider collider in root.GetComponentsInChildren<Collider>(true))
            {
                Object.DestroyImmediate(collider);
            }

            return new Ctx { Name = spec.Name, Tag = tag, Root = root.transform, Kit = kit, Meshes = meshes, MeshPath = meshPath, Spec = spec };
        }

        /// <summary>Idle motion of the parts added in this phase lives on their own animator (on the phase's kit), so
        /// the source model's animator is never edited.</summary>
        private static void FinishCtx(Ctx c)
        {
            if (c.Kit.childCount == 0 && c.Spins.Count == 0 && c.Bobs.Count == 0 && c.Pulses.Count == 0)
            {
                Object.DestroyImmediate(c.Kit.gameObject);
                return;
            }

            if (c.Spins.Count + c.Bobs.Count + c.Pulses.Count > 0)
            {
                var animator = c.Kit.gameObject.AddComponent<TowerIdleAnimator>();
                animator.EditorSetup(c.Spins.ToArray(), c.Bobs.ToArray(), c.Pulses.ToArray());
            }
        }

        private static void Anchor(Ctx c, Transform pivot, Vector3 forward, Transform[] muzzles, Transform effect)
        {
            var anchors = c.Root.GetComponent<TowerVisualAnchors>();
            if (anchors == null)
            {
                anchors = c.Root.gameObject.AddComponent<TowerVisualAnchors>();
            }

            anchors.EditorSetup(pivot, forward, muzzles, effect);
            EditorUtility.SetDirty(anchors);
        }

        private static void AppendMuzzles(Ctx c, params Transform[] extra)
        {
            var anchors = c.Root.GetComponent<TowerVisualAnchors>();
            var list = new List<Transform>(anchors.Muzzles);
            list.AddRange(extra);
            anchors.EditorSetup(anchors.TurretPivot, anchors.ForwardAxis, list.ToArray(), anchors.EffectPoint);
            EditorUtility.SetDirty(anchors);
        }

        // ------------------------------------------------------------------ classic turrets (TD Sci-Fi)

        private const string Head = "turret_mount1/turret_head1";

        // Every classic barrel mesh is a twin gun: two tubes one above the other. Each tube gets its own muzzle, so
        // P1 (1 barrel) fires 2 shots, P2 (2 barrels) 4 and P3 (4 barrels) 8 - TowerLevelData.ActiveMuzzles of the
        // Blaster / Mortar / Frost levels matches (2 / 4 / 8) and the attack's damage is shared between them.

        /// <summary>Basic tier: one centred (twin-tube) barrel, no side armour.</summary>
        private static void ClassicP1(Ctx c)
        {
            c[Head + "/turret_head1_armor_plate_l"].gameObject.SetActive(false);
            c[Head + "/turret_head_1_armor_plate_r"].gameObject.SetActive(false);
            c[Head + "/turret_head1_barrel_r"].gameObject.SetActive(false);
            Transform barrel = c[Head + "/turret_head1_barrel_l"];
            barrel.localPosition = new Vector3(0f, barrel.localPosition.y, barrel.localPosition.z);
            Anchor(c, c["turret_mount1"], Vector3.forward, TwinMuzzles(barrel, "Muzzle_01", "Muzzle_02"), c[Head]);
        }

        /// <summary>Advanced tier: both barrels and the side armour back, plus vents on the head.</summary>
        private static void ClassicP2(Ctx c)
        {
            c[Head + "/turret_head1_armor_plate_l"].gameObject.SetActive(true);
            c[Head + "/turret_head_1_armor_plate_r"].gameObject.SetActive(true);
            Transform right = c[Head + "/turret_head1_barrel_r"];
            right.gameObject.SetActive(true);
            Transform left = c[Head + "/turret_head1_barrel_l"];
            left.localPosition = new Vector3(-right.localPosition.x, left.localPosition.y, left.localPosition.z);
            AppendMuzzles(c, TwinMuzzles(right, "Muzzle_03", "Muzzle_04"));

            // Glowing vents on top of the head (turns with the turret).
            Part(c, "HeadVents", c[Head], new Vector3(0f, 1.32f, -0.9f), pm =>
            {
                for (int i = -1; i <= 1; i += 2)
                {
                    using (pm.At(new Vector3(i * 0.55f, 0f, 0f)))
                    {
                        pm.Box(c.Spec.Metal, new Vector3(0.5f, 0.12f, 1.5f));
                        using (pm.At(new Vector3(0f, 0.07f, 0f)))
                        {
                            pm.Box(c.Spec.Accent, new Vector3(0.28f, 0.03f, 1.2f));
                        }
                    }
                }
            });
        }

        /// <summary>Elite tier: a second pair of barrels (quad cannon) and an energy core riding on the head.</summary>
        private static void ClassicP3(Ctx c)
        {
            Transform head = c[Head];
            Transform left = c[Head + "/turret_head1_barrel_l"];
            Transform right = c[Head + "/turret_head1_barrel_r"];
            Transform left2 = CloneBarrel(left, "turret_head1_barrel_l2", 0.98f);
            Transform right2 = CloneBarrel(right, "turret_head1_barrel_r2", 0.98f);
            var elite = new List<Transform>(TwinMuzzles(left2, "Muzzle_05", "Muzzle_06"));
            elite.AddRange(TwinMuzzles(right2, "Muzzle_07", "Muzzle_08"));
            AppendMuzzles(c, elite.ToArray());

            Transform core = Part(c, "EliteCore", head, new Vector3(0f, 1.95f, -1.55f), pm =>
            {
                pm.Sphere(c.Spec.Accent, 0.48f, 20, 12);
            });
            c.Pulses.Add(new TowerIdleAnimator.Pulse { Target = core, Amount = 0.12f, Period = 1.2f });
            Transform cage = Part(c, "EliteCoreCage", head, new Vector3(0f, 1.95f, -1.55f), pm =>
            {
                using (pm.At(Vector3.zero, new Vector3(90f, 0f, 0f)))
                {
                    pm.Torus(c.Spec.Trim, 0.66f, 0.06f, 28, 8);
                }

                using (pm.At(Vector3.zero, new Vector3(90f, 90f, 0f)))
                {
                    pm.Torus(c.Spec.Trim, 0.66f, 0.06f, 28, 8);
                }

                using (pm.At(new Vector3(0f, -0.62f, 0f)))
                {
                    pm.Cylinder(c.Spec.Metal, 0.42f, 0.3f, 0.22f, 12);
                }
            });
            c.Spins.Add(new TowerIdleAnimator.Spin { Target = cage, Axis = Vector3.up, DegreesPerSecond = 40f });
        }

        private static Transform CloneBarrel(Transform barrel, string name, float raise)
        {
            Transform clone = Object.Instantiate(barrel.gameObject, barrel.parent).transform;
            clone.name = name;
            clone.localPosition = barrel.localPosition + new Vector3(0f, raise, 0f);
            for (int i = clone.childCount - 1; i >= 0; i--)
            {
                Object.DestroyImmediate(clone.GetChild(i).gameObject); // its muzzle is added fresh
            }

            return clone;
        }

        /// <summary>One muzzle at the tip of each of the barrel's two tubes (its mesh runs along +Z from the barrel
        /// origin; the tubes sit at +-y). Upper tube first.</summary>
        private static Transform[] TwinMuzzles(Transform barrel, string upperName, string lowerName)
        {
            var filter = barrel.GetComponent<MeshFilter>();
            Mesh mesh = filter != null ? filter.sharedMesh : null;
            float tip = mesh != null ? mesh.bounds.max.z : 3.4f;
            float tube = TubeOffset(mesh);
            return new[]
            {
                BarrelMuzzle(barrel, upperName, new Vector3(0f, tube, tip - 0.05f)),
                BarrelMuzzle(barrel, lowerName, new Vector3(0f, -tube, tip - 0.05f)),
            };
        }

        /// <summary>Height of the tubes off the barrel's centre line, measured on the mesh's front end (0.38 on the
        /// TD Sci-Fi turret barrel).</summary>
        private static float TubeOffset(Mesh mesh)
        {
            const float fallback = 0.38f;
            Vector3[] vertices = mesh != null ? mesh.vertices : null;
            if (vertices == null || vertices.Length == 0)
            {
                return fallback;
            }

            float front = mesh.bounds.max.z - 0.3f, sum = 0f;
            int count = 0;
            foreach (Vector3 v in vertices)
            {
                if (v.z >= front)
                {
                    sum += Mathf.Abs(v.y);
                    count++;
                }
            }

            return count > 0 ? sum / count : fallback;
        }

        private static Transform BarrelMuzzle(Transform barrel, string name, Vector3 localPosition)
        {
            Transform existing = barrel.Find(name);
            Transform muzzle = existing != null ? existing : new GameObject(name).transform;
            muzzle.SetParent(barrel, false);
            muzzle.localPosition = localPosition;
            muzzle.localRotation = Quaternion.identity;
            return muzzle;
        }

        // ------------------------------------------------------------------ shared kit (kit units, front = Dir(0))

        /// <summary>P2: eight armour plates around the platform, leaning out, each with a glowing slit.</summary>
        private static void ArmourPlates(Ctx c)
        {
            Spec s = c.Spec;
            float h = Mathf.Max(0.18f, s.Deck * 0.9f);
            Part(c, "ArmourPlates", c.Kit, Vector3.zero, pm =>
            {
                for (int i = 0; i < 8; i++)
                {
                    float a = 22.5f + i * 45f;
                    using (pm.At(Dir(a) * (s.Radius + 0.05f) + Vector3.up * (h * 0.5f), new Vector3(-9f, -a, 0f)))
                    {
                        pm.Box(s.Metal, new Vector3(0.42f, h, 0.07f));
                        using (pm.At(new Vector3(0f, h * 0.18f, -0.04f)))
                        {
                            pm.Box(s.Accent, new Vector3(0.24f, 0.035f, 0.02f));
                        }

                        using (pm.At(new Vector3(0f, h * 0.5f, 0f)))
                        {
                            pm.Box(s.Trim, new Vector3(0.44f, 0.03f, 0.09f));
                        }
                    }
                }
            });
        }

        /// <summary>P2: two modules at the back corners (energy cells, coolant tanks or ammo crates) with cables.</summary>
        private static void SideModules(Ctx c)
        {
            Spec s = c.Spec;
            float r = s.Radius * 0.74f;
            Part(c, "SideModules", c.Kit, Vector3.zero, pm =>
            {
                foreach (float a in new[] { 128f, 232f })
                {
                    Vector3 p = Dir(a) * r + Vector3.up * s.Deck;
                    using (pm.At(p, new Vector3(0f, -a, 0f)))
                    {
                        switch (s.ModuleStyle)
                        {
                            case "tank":
                                pm.Cylinder(s.Metal, 0.17f, 0.17f, 0.06f, 16);
                                using (pm.At(new Vector3(0f, 0.06f, 0f)))
                                {
                                    pm.Cylinder(_glass, 0.14f, 0.14f, 0.38f, 16, true, false, false);
                                    pm.Cylinder(s.Accent, 0.07f, 0.07f, 0.38f, 12);
                                }

                                using (pm.At(new Vector3(0f, 0.44f, 0f)))
                                {
                                    pm.Cylinder(s.Metal, 0.17f, 0.12f, 0.08f, 16);
                                }

                                break;
                            case "crate":
                                for (int k = 0; k < 2; k++)
                                {
                                    using (pm.At(new Vector3(0f, 0.1f + k * 0.2f, 0f), new Vector3(0f, k * 18f, 0f)))
                                    {
                                        pm.Box(s.Metal, new Vector3(0.3f, 0.18f, 0.24f));
                                        using (pm.At(new Vector3(0f, 0f, -0.125f)))
                                        {
                                            pm.Box(s.Accent, new Vector3(0.22f, 0.04f, 0.01f));
                                        }
                                    }
                                }

                                break;
                            default:
                                pm.Cylinder(s.Metal, 0.15f, 0.15f, 0.42f, 14);
                                using (pm.At(new Vector3(0f, 0.18f, 0f)))
                                {
                                    pm.Torus(s.Accent, 0.155f, 0.03f, 20, 6);
                                }

                                using (pm.At(new Vector3(0f, 0.32f, 0f)))
                                {
                                    pm.Torus(s.Accent, 0.155f, 0.03f, 20, 6);
                                }

                                using (pm.At(new Vector3(0f, 0.42f, 0f)))
                                {
                                    pm.Cylinder(s.Trim, 0.12f, 0.06f, 0.08f, 14);
                                    using (pm.At(new Vector3(0f, 0.1f, 0f)))
                                    {
                                        pm.Sphere(s.Accent2 ?? s.Accent, 0.05f, 10, 6);
                                    }
                                }

                                break;
                        }
                    }

                    // Cable from the module into the body.
                    Vector3 top = p + Vector3.up * 0.4f;
                    Vector3 end = new Vector3(0f, s.Deck + 0.25f, 0f) + Dir(a) * 0.32f;
                    pm.Tube(_black, ProcMesh.Bezier(top, top + Vector3.up * 0.15f, end + Dir(a) * 0.15f + Vector3.up * 0.1f, end, 10), 0.025f, 6);
                }
            });
        }

        private static Transform LightStrip(Ctx c, string name, float y, float radius, Material glow)
        {
            return Part(c, name, c.Kit, new Vector3(0f, y, 0f), pm =>
            {
                pm.Torus(glow, radius, 0.022f, 48, 6);
            });
        }

        /// <summary>P3: a wide armoured plinth at ground level (stronger silhouette) with fins and a glow ring.</summary>
        private static void Plinth(Ctx c)
        {
            Spec s = c.Spec;
            float r0 = s.Radius + 0.06f;
            float r1 = s.Radius + 0.22f;
            Part(c, "ElitePlinth", c.Kit, Vector3.zero, pm =>
            {
                pm.Lathe(s.Metal, P(r0, 0f, r1, 0f, r1, 0.06f, r1 - 0.04f, 0.11f, r0, 0.12f), 8, null, false);
                for (int i = 0; i < 8; i++)
                {
                    float a = i * 45f;
                    using (pm.At(Dir(a) * (r1 - 0.02f) + Vector3.up * 0.11f, new Vector3(0f, -a, 0f)))
                    {
                        pm.Box(s.Trim, new Vector3(0.08f, 0.2f, 0.16f));
                        using (pm.At(new Vector3(0f, 0.04f, -0.085f)))
                        {
                            pm.Box(s.Accent, new Vector3(0.04f, 0.1f, 0.01f));
                        }
                    }
                }
            });
            LightStrip(c, "PlinthGlow", 0.125f, (r0 + r1) * 0.5f, s.Accent);
        }

        /// <summary>P3: a floating, slowly turning energy ring with three nodes.</summary>
        private static void HaloRing(Ctx c)
        {
            Spec s = c.Spec;
            Transform ring = Part(c, "EliteHalo", c.Kit, new Vector3(0f, s.HaloY, 0f), pm =>
            {
                pm.Torus(s.Trim, s.HaloR, 0.04f, 48, 8);
                pm.Torus(s.Accent, s.HaloR, 0.018f, 48, 6);
                for (int i = 0; i < 3; i++)
                {
                    using (pm.At(Dir(i * 120f) * s.HaloR))
                    {
                        pm.Sphere(s.Accent2 ?? s.Accent, 0.06f, 12, 8);
                    }
                }
            });
            c.Spins.Add(new TowerIdleAnimator.Spin { Target = ring, Axis = Vector3.up, DegreesPerSecond = 35f });
            c.Bobs.Add(new TowerIdleAnimator.Bob { Target = ring, Amplitude = 0.03f, Period = 2.4f });
        }

        /// <summary>P3: two antennas at the back with pulsing tips.</summary>
        private static void Antennas(Ctx c)
        {
            Spec s = c.Spec;
            Part(c, "Antennas", c.Kit, Vector3.zero, pm =>
            {
                foreach (float a in new[] { 160f, 200f })
                {
                    Vector3 p = Dir(a) * (s.Radius * 0.86f) + Vector3.up * s.Deck;
                    using (pm.At(p))
                    {
                        pm.Cylinder(s.Metal, 0.05f, 0.04f, 0.12f, 8);
                        pm.Cylinder(s.Trim, 0.018f, 0.012f, 0.62f, 6);
                        using (pm.At(new Vector3(0f, 0.64f, 0f)))
                        {
                            pm.Sphere(s.Accent, 0.045f, 10, 6);
                        }
                    }
                }
            });
        }

        // ------------------------------------------------------------------ helpers

        private static Transform Part(Ctx c, string name, Transform parent, Vector3 position, Action<ProcMesh> build)
        {
            Transform existing = parent.Find(name);
            if (existing != null)
            {
                Object.DestroyImmediate(existing.gameObject);
            }

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            if (build == null)
            {
                return go.transform;
            }

            var pm = new ProcMesh();
            build(pm);
            Mesh mesh = pm.ToMesh($"{c.Name}_{c.Tag}_{name}");
            c.Meshes.Add(mesh);
            AssetDatabase.AddObjectToAsset(mesh, c.MeshPath); // persisted before the prefab that uses it is saved
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = pm.Materials;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go.transform;
        }

        /// <summary>A copy of one of the model's own parts (same mesh and materials) - keeps the tower recognisable.</summary>
        private static Transform Clone(Ctx c, string path, string name, Transform parent, Vector3 position, Vector3 euler, float scale)
        {
            Transform source = c[path];
            if (source == null)
            {
                Debug.LogWarning($"[TowerPhaseVisualBuilder] {c.Name}: part '{path}' not found.");
                return null;
            }

            Transform clone = Object.Instantiate(source.gameObject, parent).transform;
            clone.name = name;
            clone.localPosition = position;
            clone.localRotation = Quaternion.Euler(euler);
            clone.localScale = source.localScale * scale;
            return clone;
        }

        private static Transform NewMuzzle(Transform parent, string name, Vector3 position)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = position;
            return t;
        }

        /// <summary>Same convention as the showcase builder: Dir(0) = front (-Z).</summary>
        private static Vector3 Dir(float degrees)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a), 0f, -Mathf.Cos(a));
        }

        private static Vector2[] P(params float[] xy)
        {
            var points = new Vector2[xy.Length / 2];
            for (int i = 0; i < points.Length; i++)
            {
                points[i] = new Vector2(xy[i * 2], xy[i * 2 + 1]);
            }

            return points;
        }

        /// <summary>Fresh container for this tower's added part meshes (sub-assets of one file).</summary>
        private static string BeginMeshes(string folder, string name)
        {
            string path = $"{folder}/{name}_PhaseParts.asset";
            if (AssetDatabase.LoadMainAssetAtPath(path) != null)
            {
                AssetDatabase.DeleteAsset(path);
            }

            var main = new Mesh { name = name + "_PhaseParts" };
            AssetDatabase.CreateAsset(main, path);
            return path;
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

        // ------------------------------------------------------------------ data + gameplay prefab

        private static void WriteDefinition(string path, GameObject[] models, float baseScale)
        {
            var definition = AssetDatabase.LoadAssetAtPath<TowerDefinition>(path);
            var so = new SerializedObject(definition);
            SerializedProperty phases = so.FindProperty("_phaseVisuals");
            phases.arraySize = TowerDefinition.PhaseCount;
            float[] growth = { 1f, Phase2Growth, Phase3Growth };
            for (int i = 0; i < TowerDefinition.PhaseCount; i++)
            {
                SerializedProperty p = phases.GetArrayElementAtIndex(i);
                p.FindPropertyRelative("Model").objectReferenceValue = models[i];
                p.FindPropertyRelative("Position").vector3Value = Vector3.zero;
                p.FindPropertyRelative("Rotation").vector3Value = Vector3.zero;
                p.FindPropertyRelative("Scale").floatValue = baseScale * growth[i];
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(definition);
        }

        /// <summary>Old "Model_*" child (and the root idle animator that drove it) out, VisualRoot/Model_P1..P3 in.</summary>
        private static void BakeIntoGameplayPrefab(string path, TowerDefinition definition, GameObject[] models)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                for (int i = root.transform.childCount - 1; i >= 0; i--)
                {
                    Transform child = root.transform.GetChild(i);
                    if (child.name.StartsWith("Model_") || child.name == "VisualRoot")
                    {
                        Object.DestroyImmediate(child.gameObject);
                    }
                }

                var rootAnimator = root.GetComponent<TowerIdleAnimator>();
                if (rootAnimator != null)
                {
                    Object.DestroyImmediate(rootAnimator);
                }

                var visualRoot = new GameObject("VisualRoot").transform;
                visualRoot.SetParent(root.transform, false);
                visualRoot.SetSiblingIndex(1);

                var baked = new TowerVisualAnchors[TowerDefinition.PhaseCount];
                for (int i = 0; i < baked.Length; i++)
                {
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(models[i], visualRoot);
                    instance.name = "Model_P" + (i + 1);
                    TowerPhaseVisual layout = definition.GetPhaseVisual(i + 1);
                    instance.transform.localPosition = layout.Position;
                    instance.transform.localRotation = Quaternion.Euler(layout.Rotation);
                    instance.transform.localScale = Vector3.one * layout.Scale;
                    instance.SetActive(i == 0);
                    baked[i] = instance.GetComponent<TowerVisualAnchors>();
                }

                var visual = root.GetComponent<TowerVisual>();
                var attack = root.GetComponent<TowerAttackController>();
                var construction = root.GetComponent<TowerConstructionVFX>();
                TowerVisualAnchors p1 = baked[0];

                var visualSo = new SerializedObject(visual);
                visualSo.FindProperty("_turretPivot").objectReferenceValue = p1.TurretPivot;
                visualSo.FindProperty("_forwardAxis").vector3Value = p1.ForwardAxis;
                visualSo.ApplyModifiedPropertiesWithoutUndo();

                var attackSo = new SerializedObject(attack);
                attackSo.FindProperty("_firePoint").objectReferenceValue = p1.PrimaryMuzzle;
                SerializedProperty extras = attackSo.FindProperty("_extraFirePoints");
                Transform[] muzzles = p1.Muzzles;
                extras.arraySize = Mathf.Max(0, muzzles.Length - 1);
                for (int i = 1; i < muzzles.Length; i++)
                {
                    extras.GetArrayElementAtIndex(i - 1).objectReferenceValue = muzzles[i];
                }

                attackSo.ApplyModifiedPropertiesWithoutUndo();

                if (construction != null)
                {
                    var cs = new SerializedObject(construction);
                    cs.FindProperty("_visualRoot").objectReferenceValue = p1.transform;
                    cs.ApplyModifiedPropertiesWithoutUndo();
                }

                var controller = root.GetComponent<TowerPhaseVisualController>();
                if (controller == null)
                {
                    controller = root.AddComponent<TowerPhaseVisualController>();
                }

                controller.EditorSetup(visualRoot, baked, (GameObject[])models.Clone(), visual, attack, construction,
                    AssetDatabase.LoadAssetAtPath<VfxDefinition>(BurstPath), AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath),
                    AssetDatabase.LoadAssetAtPath<Material>(LabelMaterialPath));

                var tower = root.GetComponent<TowerController>();
                var towerSo = new SerializedObject(tower);
                towerSo.FindProperty("_phaseVisuals").objectReferenceValue = controller;
                towerSo.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // ------------------------------------------------------------------ validation

        [MenuItem("AlienDefense/Towers/Validate Visual Phases")]
        private static void ValidateMenu()
        {
            Debug.Log(Validate(true));
        }

        /// <summary>Per tower: P1/P2/P3 assigned, anchored (muzzle present), baked into the gameplay prefab.</summary>
        public static string Validate(bool writeFile)
        {
            var md = new StringBuilder("# Tower Visual Phase Validation\n\n| Tower | P1 | P2 | P3 | Notes |\n|---|---|---|---|---|\n");
            var log = new StringBuilder("Tower Visual Phase Validation\n");
            foreach (string guid in AssetDatabase.FindAssets("t:TowerDefinition", new[] { TowerDataFolder }))
            {
                var d = AssetDatabase.LoadAssetAtPath<TowerDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (d == null)
                {
                    continue;
                }

                var notes = new List<string>();
                var marks = new string[3];
                for (int p = 1; p <= 3; p++)
                {
                    GameObject model = d.GetPhaseVisual(p)?.Model;
                    if (model == null)
                    {
                        marks[p - 1] = "✕";
                        notes.Add($"Phase{p} missing (shows Phase{d.ResolvePhaseWithModel(p)})");
                        continue;
                    }

                    var anchors = model.GetComponent<TowerVisualAnchors>();
                    bool ok = anchors != null && anchors.PrimaryMuzzle != null;
                    marks[p - 1] = ok ? "✓" : "!";
                    if (anchors == null)
                    {
                        notes.Add($"Phase{p} has no TowerVisualAnchors");
                    }
                    else if (anchors.PrimaryMuzzle == null)
                    {
                        notes.Add($"Missing Muzzle anchor: Phase{p}");
                    }
                }

                var controller = d.Prefab != null ? d.Prefab.GetComponent<TowerPhaseVisualController>() : null;
                if (controller == null)
                {
                    notes.Add("gameplay prefab has no TowerPhaseVisualController");
                }

                md.AppendLine($"| {d.Id} | {marks[0]} | {marks[1]} | {marks[2]} | {string.Join("; ", notes)} |");
                log.AppendLine($"{d.Id}  P1 {marks[0]}  P2 {marks[1]}  P3 {marks[2]}  {string.Join("; ", notes)}");
            }

            if (writeFile)
            {
                EnsureFolder(Path.GetDirectoryName(ReportPath).Replace('\\', '/'));
                File.WriteAllText(ReportPath, md.ToString());
                AssetDatabase.ImportAsset(ReportPath);
                log.AppendLine("Written: " + ReportPath);
            }

            return log.ToString();
        }

        // ------------------------------------------------------------------ play-mode debug

        [MenuItem("AlienDefense/Debug/Towers/Show Phase 1 On All Towers")]
        private static void DebugPhase1() => DebugAll(1);

        [MenuItem("AlienDefense/Debug/Towers/Show Phase 2 On All Towers")]
        private static void DebugPhase2() => DebugAll(2);

        [MenuItem("AlienDefense/Debug/Towers/Show Phase 3 On All Towers")]
        private static void DebugPhase3() => DebugAll(3);

        /// <summary>Visual only (stats unchanged) - for checking looks. Use Upgrade All Towers to test the real path.</summary>
        private static void DebugAll(int phase)
        {
            foreach (var c in Object.FindObjectsByType<TowerPhaseVisualController>(FindObjectsSortMode.None))
            {
                c.DebugPreview(phase);
            }
        }

        [MenuItem("AlienDefense/Debug/Towers/Upgrade All Towers (+1 level, free)")]
        private static void DebugUpgradeAll()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[TowerPhaseVisualBuilder] Play Mode only.");
                return;
            }

            foreach (var t in Object.FindObjectsByType<TowerController>(FindObjectsSortMode.None))
            {
                t.TryApplyNextLevel();
            }
        }
    }
}
