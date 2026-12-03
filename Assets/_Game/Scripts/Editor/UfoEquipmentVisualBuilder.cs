using System.Collections.Generic;
using System.IO;
using System.Text;
using AlienDefense.Meta;
using AlienDefense.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace AlienDefense.EditorTools
{
    /// <summary>Equipment on the UFO (menu "AlienDefense/Setup/43. Build UFO Equipment Visuals", re-runnable):
    ///  1. EquipmentSockets (one child per EquipmentSlotType) under the UFO model root of UFO_Player ("ufo") and of the
    ///     menu preview copy (MainMenu UFO_ProfilePreview), plus UfoEquipmentVisual wired to them. Both UFOs are the
    ///     same ufo.fbx with the same inner hierarchy, so the socket positions (model-root space, measured on the hull:
    ///     radius 0.34, cockpit well floor y -0.16 with its lip at -0.112, rim y -0.225, underside -0.27, +Z = front)
    ///     are shared.
    ///  2. A visual-only part prefab per EquipmentDefinition (Prefabs/Player/Equipment/EQV_id.prefab): the project
    ///     has no 3D models for these pieces, so they are built here, low poly, in the UFO's own colours
    ///     (Art/Equipment/Materials/MAT_EQ_Ufo*: hull, rim, seam, green light - sampled from ufo.fbx), one mesh per part
    ///     with a sub-mesh per material (+ a spinning child where the part turns). The UFO's materials are never touched.
    ///  3. Each definition's Visual Prefab - only where it is empty, so a real model assigned later is kept.
    ///
    /// "AlienDefense/Inventory/Validate Equipment Visuals" checks every definition (ids, slot, prefab, renderers, scale,
    /// sockets on both UFOs) and writes EditorReports/Equipment/EquipmentVisualValidation.md.</summary>
    public static class UfoEquipmentVisualBuilder
    {
        private const string PlayerPrefabPath = "Assets/_Game/Prefabs/Player/UFO_Player.prefab";
        private const string MenuScenePath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        private const string PreviewName = "UFO_ProfilePreview";
        private const string EquipmentFolder = "Assets/_Game/Data/Meta/Equipment";
        private const string PrefabFolder = "Assets/_Game/Prefabs/Player/Equipment";
        private const string MeshFolder = "Assets/_Game/Art/Equipment/Meshes";
        private const string Materials = "Assets/_Game/Models/Towers/Materials/";
        private const string ReportPath = "Assets/_Game/EditorReports/Equipment/EquipmentVisualValidation.md";
        public const string SocketsName = "EquipmentSockets";

        // Socket pose per slot in the UFO model root's space (see the summary for the hull numbers).
        private static readonly (EquipmentSlotType Slot, string Name, Vector3 Position)[] SocketLayout =
        {
            (EquipmentSlotType.Controls, "ControlsSocket", new Vector3(0.0133f, -0.144f, 0.0605f)), // cockpit deck, in front of the pilot (menu 50 cockpit, hull centre)
            (EquipmentSlotType.Seat, "SeatSocket", new Vector3(0.0133f, -0.144f, -0.0335f)),     // cockpit deck under the pilot (menu 50 cockpit, hull centre)
            (EquipmentSlotType.Core, "CoreSocket", new Vector3(0f, -0.178f, -0.2f)),             // upper deck behind the cockpit
            (EquipmentSlotType.CargoBay, "CargoBaySocket", new Vector3(0f, -0.225f, -0.02f)),    // rim height; pods hang on both sides
            (EquipmentSlotType.AntiGravity, "AntiGravitySocket", new Vector3(0f, -0.31f, 0f)),   // under the hull, round the belly dome
            (EquipmentSlotType.Engine, "EngineSocket", new Vector3(0f, -0.232f, -0.3f)),          // rear rim, nozzles backwards
        };

        // ------------------------------------------------------------------ menus

        [MenuItem("AlienDefense/Setup/43. Build UFO Equipment Visuals")]
        private static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[EquipmentVisual] Leave Play mode first.");
                return;
            }

            var report = new StringBuilder("[EquipmentVisual] Build\n");
            EditorFolderUtility.EnsureFolder(PrefabFolder);
            EditorFolderUtility.EnsureFolder(MeshFolder);

            foreach (EquipmentDefinition definition in LoadDefinitions())
            {
                GameObject prefab = BuildPart(definition, report);
                if (prefab == null)
                {
                    continue;
                }

                var so = new SerializedObject(definition);
                SerializedProperty visual = so.FindProperty("_visualPrefab");
                if (visual.objectReferenceValue == null)
                {
                    visual.objectReferenceValue = prefab;
                    SerializedProperty scale = so.FindProperty("_visualScale");
                    if (scale.vector3Value == Vector3.zero)
                    {
                        scale.vector3Value = Vector3.one;
                    }

                    so.ApplyModifiedPropertiesWithoutUndo();
                    report.AppendLine($"  {definition.Id}: Visual Prefab = {prefab.name}");
                }
                else
                {
                    report.AppendLine($"  {definition.Id}: keeps its own Visual Prefab {visual.objectReferenceValue.name}");
                }
            }

            AssetDatabase.SaveAssets();
            report.AppendLine(SetupPlayerPrefab());
            report.AppendLine(SetupMenuPreview()); // validates while MainMenu is open, so both UFOs are checked
            Debug.Log(report.ToString());
        }

        [MenuItem("AlienDefense/Inventory/Validate Equipment Visuals")]
        public static void Validate()
        {
            var lines = new List<string>();
            List<EquipmentDefinition> definitions = LoadDefinitions();
            var ids = new HashSet<string>();
            int valid = 0;
            var missing = new List<string>();

            UfoEquipmentVisual player = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath)?.GetComponent<UfoEquipmentVisual>();
            UfoEquipmentVisual preview = FindPreviewVisual();

            foreach (EquipmentDefinition d in definitions)
            {
                var problems = new List<string>();
                if (string.IsNullOrEmpty(d.Id)) problems.Add("no id");
                else if (!ids.Add(d.Id)) problems.Add("duplicate id");
                if (!System.Enum.IsDefined(typeof(EquipmentSlotType), d.Slot)) problems.Add("invalid slot");

                GameObject prefab = d.VisualPrefab;
                if (prefab == null)
                {
                    problems.Add("MISSING visual prefab");
                    missing.Add($"{d.Id} ({d.Slot})");
                }
                else
                {
                    if (prefab.GetComponentInChildren<Renderer>(true) == null) problems.Add("prefab has no Renderer");
                    if (prefab.GetComponentInChildren<RectTransform>(true) != null || prefab.GetComponentInChildren<Canvas>(true) != null) problems.Add("prefab is UI (RectTransform/Canvas) - needs a 3D part");
                    if (prefab.GetComponentInChildren<Collider>(true) != null) problems.Add("prefab has colliders (stripped at runtime)");
                }

                Vector3 s = d.VisualScale;
                if (s.x <= 0f || s.y <= 0f || s.z <= 0f || s.magnitude > 20f) problems.Add("visual scale out of range " + s);
                if (player == null || player.GetSocket(d.Slot) == null) problems.Add("UFO_Player has no " + d.Slot + " socket");
                if (preview != null && preview.GetSocket(d.Slot) == null) problems.Add("menu preview UFO has no " + d.Slot + " socket");

                if (problems.Count == 0)
                {
                    valid++;
                    lines.Add($"- ✓ {d.Id} ({d.Slot}) -> {prefab.name}");
                }
                else
                {
                    lines.Add($"- ✗ {d.Id} ({d.Slot}): {string.Join("; ", problems)}");
                }
            }

            var report = new StringBuilder();
            report.AppendLine("[Equipment Validation]");
            report.AppendLine($"{definitions.Count} items checked. {valid} valid.");
            if (missing.Count > 0)
            {
                report.AppendLine($"{missing.Count} missing visual prefabs:");
                foreach (string m in missing) report.AppendLine("- " + m);
            }

            report.AppendLine(preview == null ? "(MainMenu not open: menu preview sockets not checked)" : "Menu preview UFO checked.");
            foreach (string line in lines) report.AppendLine(line);

            EditorFolderUtility.EnsureFolder(Path.GetDirectoryName(ReportPath).Replace('\\', '/'));
            File.WriteAllText(ReportPath, "# Equipment visual validation\n\n" + report);
            AssetDatabase.ImportAsset(ReportPath);
            if (valid == definitions.Count) Debug.Log(report.ToString()); else Debug.LogWarning(report.ToString());
        }

        // ------------------------------------------------------------------ sockets

        private static string SetupPlayerPrefab()
        {
            GameObject contents = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                Transform model = contents.transform.Find("ufo");
                if (model == null)
                {
                    return "UFO_Player: model 'ufo' not found";
                }

                UfoEquipmentVisual visual = contents.GetComponent<UfoEquipmentVisual>();
                if (visual == null) visual = contents.AddComponent<UfoEquipmentVisual>();
                Wire(visual, model, false);
                PrefabUtility.SaveAsPrefabAsset(contents, PlayerPrefabPath);
                return "UFO_Player: sockets under ufo/" + SocketsName + ", UfoEquipmentVisual on the root";
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static string SetupMenuPreview()
        {
            Scene scene = SceneManager.GetSceneByPath(MenuScenePath);
            bool openedHere = !scene.isLoaded;
            if (openedHere)
            {
                scene = EditorSceneManager.OpenScene(MenuScenePath, OpenSceneMode.Additive);
            }

            try
            {
                Transform preview = null;
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                    {
                        if (t.name == PreviewName) preview = t;
                    }
                }

                if (preview == null)
                {
                    return "MainMenu: " + PreviewName + " not found";
                }

                UfoEquipmentVisual visual = preview.GetComponent<UfoEquipmentVisual>();
                if (visual == null) visual = preview.gameObject.AddComponent<UfoEquipmentVisual>();
                Wire(visual, preview, true);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Validate();
                return "MainMenu: sockets under " + PreviewName + "/" + SocketsName + ", UfoEquipmentVisual (animated) on it";
            }
            finally
            {
                if (openedHere)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        /// <summary>(Re)creates the six sockets under the model root, keeping any socket the designer already moved.</summary>
        private static void Wire(UfoEquipmentVisual visual, Transform modelRoot, bool animate)
        {
            Transform sockets = modelRoot.Find(SocketsName);
            if (sockets == null)
            {
                sockets = new GameObject(SocketsName).transform;
                sockets.SetParent(modelRoot, false);
            }

            sockets.gameObject.layer = modelRoot.gameObject.layer;
            var list = new UfoEquipmentVisual.Socket[SocketLayout.Length];
            for (int i = 0; i < SocketLayout.Length; i++)
            {
                Transform socket = sockets.Find(SocketLayout[i].Name);
                if (socket == null)
                {
                    socket = new GameObject(SocketLayout[i].Name).transform;
                    socket.SetParent(sockets, false);
                    socket.localPosition = SocketLayout[i].Position;
                    socket.localRotation = Quaternion.identity;
                }

                socket.gameObject.layer = modelRoot.gameObject.layer;
                list[i] = new UfoEquipmentVisual.Socket { Slot = SocketLayout[i].Slot, Transform = socket };
            }

            var so = new SerializedObject(visual);
            SerializedProperty array = so.FindProperty("_sockets");
            array.arraySize = list.Length;
            for (int i = 0; i < list.Length; i++)
            {
                SerializedProperty element = array.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("Slot").enumValueIndex = (int)list[i].Slot;
                element.FindPropertyRelative("Transform").objectReferenceValue = list[i].Transform;
            }

            so.FindProperty("_animateChanges").boolValue = animate;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static UfoEquipmentVisual FindPreviewVisual()
        {
            Scene scene = SceneManager.GetSceneByPath(MenuScenePath);
            if (!scene.isLoaded)
            {
                return null;
            }

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (UfoEquipmentVisual v in root.GetComponentsInChildren<UfoEquipmentVisual>(true))
                {
                    return v;
                }
            }

            return null;
        }

        private static List<EquipmentDefinition> LoadDefinitions()
        {
            var list = new List<EquipmentDefinition>();
            foreach (string guid in AssetDatabase.FindAssets("t:EquipmentDefinition"))
            {
                var d = AssetDatabase.LoadAssetAtPath<EquipmentDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (d != null) list.Add(d);
            }

            list.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            return list;
        }

        // ------------------------------------------------------------------ parts

        private sealed class Piece
        {
            public Mesh Mesh;
            public Material Material;
            public Matrix4x4 Matrix;
        }

        private sealed class Design
        {
            public readonly List<Piece> Body = new List<Piece>();
            public readonly List<Piece> Spin = new List<Piece>();
            public Vector3 SpinAxis = Vector3.up;
            public float SpinSpeed = 40f;
        }

        private static Mesh _cube, _cylinder, _sphere, _capsule;
        private static readonly Dictionary<string, Mesh> Tori = new Dictionary<string, Mesh>();

        // The parts wear the UFO's own palette (sampled from ufo.fbx's textures: matte blue-grey hull, lighter rim
        // steel, near-black seams, the hull's green lights), so they read as part of the saucer. The design code below
        // still names tower materials for shape contrast; each name maps onto one of these four.
        private const string PaletteFolder = "Assets/_Game/Art/Equipment/Materials";
        private static readonly Dictionary<string, Material> Palette = new Dictionary<string, Material>();

        private static Material M(string name)
        {
            switch (name)
            {
                case "DarkSteel":
                case "Gold":
                    return UfoMaterial("MAT_EQ_UfoSeam", new Color(0.11f, 0.12f, 0.13f), false);
                case "LightSteel":
                case "White":
                case "Glass":
                    return UfoMaterial("MAT_EQ_UfoRim", new Color(0.44f, 0.49f, 0.56f), false);
                case "GlowGreen":
                case "GlowCyan":
                case "GlowViolet":
                    return UfoMaterial("MAT_EQ_UfoLight", new Color(0.06f, 0.8f, 0.24f), true);
                default: // Gunmetal, NavyMetal, PurpleMetal
                    return UfoMaterial("MAT_EQ_UfoHull", new Color(0.36f, 0.4f, 0.43f), false);
            }
        }

        private static Material UfoMaterial(string name, Color colour, bool light)
        {
            if (Palette.TryGetValue(name, out Material cached) && cached != null)
            {
                return cached;
            }

            EditorFolderUtility.EnsureFolder(PaletteFolder);
            string path = PaletteFolder + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { enableInstancing = true };
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_BaseColor", colour);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", light ? 0.35f : 0.12f); // the hull is matte
            if (light)
            {
                // The UFO's lights are painted bright green in its texture: emission keeps them that bright in any light.
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", colour * 0.9f);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            else
            {
                material.DisableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", Color.black);
            }

            EditorUtility.SetDirty(material);
            Palette[name] = material;
            return material;
        }

        private static void Add(List<Piece> list, Mesh mesh, string material, Vector3 position, Vector3 euler, Vector3 scale)
        {
            list.Add(new Piece { Mesh = mesh, Material = M(material), Matrix = Matrix4x4.TRS(position, Quaternion.Euler(euler), scale) });
        }

        // Unity primitives: cube 1, cylinder radius 0.5 / height 2, sphere radius 0.5, capsule radius 0.5 / height 2.
        private static void Box(List<Piece> l, string m, Vector3 p, Vector3 size, Vector3 euler = default) => Add(l, _cube, m, p, euler, size);
        private static void Cyl(List<Piece> l, string m, Vector3 p, float radius, float height, Vector3 euler = default) => Add(l, _cylinder, m, p, euler, new Vector3(radius * 2f, height * 0.5f, radius * 2f));
        private static void Ball(List<Piece> l, string m, Vector3 p, Vector3 size) => Add(l, _sphere, m, p, Vector3.zero, size);
        private static void Pill(List<Piece> l, string m, Vector3 p, float radius, float length, Vector3 euler) => Add(l, _capsule, m, p, euler, new Vector3(radius * 2f, length * 0.5f, radius * 2f));
        private static void Ring(List<Piece> l, string m, Vector3 p, float radius, float tube, Vector3 euler = default) => Add(l, Torus(radius, tube), m, p, euler, Vector3.one);

        private static Design DesignFor(EquipmentDefinition d)
        {
            var x = new Design();
            List<Piece> b = x.Body, s = x.Spin;
            switch (d.Id)
            {
                // ---------------- Seat (cockpit well floor; the back pokes above the lip)
                case "eq_chair_mk1":
                    Cyl(b, "Gunmetal", new Vector3(0f, 0.01f, 0f), 0.012f, 0.02f);
                    Box(b, "White", new Vector3(0f, 0.027f, 0.002f), new Vector3(0.062f, 0.014f, 0.056f));
                    Box(b, "White", new Vector3(0f, 0.064f, -0.027f), new Vector3(0.06f, 0.066f, 0.012f), new Vector3(-10f, 0f, 0f));
                    Box(b, "Gunmetal", new Vector3(0f, 0.062f, -0.035f), new Vector3(0.068f, 0.074f, 0.006f), new Vector3(-10f, 0f, 0f));
                    Box(b, "Gunmetal", new Vector3(0.035f, 0.042f, 0.004f), new Vector3(0.008f, 0.01f, 0.048f));
                    Box(b, "Gunmetal", new Vector3(-0.035f, 0.042f, 0.004f), new Vector3(0.008f, 0.01f, 0.048f));
                    Box(b, "GlowGreen", new Vector3(0f, 0.094f, -0.032f), new Vector3(0.044f, 0.006f, 0.005f), new Vector3(-10f, 0f, 0f));
                    break;
                case "eq_chair_mk2":
                    Cyl(b, "PurpleMetal", new Vector3(0f, 0.011f, 0f), 0.02f, 0.022f);
                    Box(b, "White", new Vector3(0f, 0.029f, 0.002f), new Vector3(0.068f, 0.016f, 0.058f));
                    Box(b, "White", new Vector3(0f, 0.078f, -0.028f), new Vector3(0.064f, 0.09f, 0.013f), new Vector3(-8f, 0f, 0f));
                    Box(b, "PurpleMetal", new Vector3(0f, 0.076f, -0.037f), new Vector3(0.074f, 0.1f, 0.007f), new Vector3(-8f, 0f, 0f));
                    Box(b, "PurpleMetal", new Vector3(0.043f, 0.08f, -0.03f), new Vector3(0.012f, 0.085f, 0.02f), new Vector3(-8f, -18f, 0f)); // throne wings
                    Box(b, "PurpleMetal", new Vector3(-0.043f, 0.08f, -0.03f), new Vector3(0.012f, 0.085f, 0.02f), new Vector3(-8f, 18f, 0f));
                    Box(b, "Gold", new Vector3(0.038f, 0.045f, 0.004f), new Vector3(0.01f, 0.012f, 0.05f));
                    Box(b, "Gold", new Vector3(-0.038f, 0.045f, 0.004f), new Vector3(0.01f, 0.012f, 0.05f));
                    Ball(b, "GlowViolet", new Vector3(0f, 0.122f, -0.034f), new Vector3(0.018f, 0.018f, 0.01f));
                    Box(b, "Gold", new Vector3(0f, 0.112f, -0.033f), new Vector3(0.05f, 0.006f, 0.006f), new Vector3(-8f, 0f, 0f));
                    break;

                // ---------------- Controls (in front of the seat)
                case "eq_stick_mk1":
                    Cyl(b, "Gunmetal", new Vector3(0f, 0.006f, 0f), 0.014f, 0.012f);
                    Cyl(b, "LightSteel", new Vector3(0f, 0.034f, -0.004f), 0.004f, 0.052f, new Vector3(-12f, 0f, 0f));
                    Pill(b, "Gunmetal", new Vector3(0f, 0.064f, -0.01f), 0.008f, 0.026f, new Vector3(-12f, 0f, 0f));
                    Ball(b, "GlowGreen", new Vector3(0f, 0.079f, -0.012f), new Vector3(0.009f, 0.009f, 0.009f));
                    Box(b, "Gunmetal", new Vector3(0f, 0.03f, 0.03f), new Vector3(0.07f, 0.008f, 0.028f), new Vector3(-30f, 0f, 0f)); // console
                    Box(b, "GlowCyan", new Vector3(0f, 0.034f, 0.029f), new Vector3(0.05f, 0.003f, 0.018f), new Vector3(-30f, 0f, 0f));
                    break;
                case "eq_stick_mk2":
                    foreach (float side in new[] { -0.022f, 0.022f })
                    {
                        Cyl(b, "PurpleMetal", new Vector3(side, 0.006f, 0f), 0.011f, 0.012f);
                        Cyl(b, "LightSteel", new Vector3(side, 0.032f, -0.004f), 0.0035f, 0.048f, new Vector3(-12f, 0f, 0f));
                        Pill(b, "Gold", new Vector3(side, 0.06f, -0.01f), 0.0075f, 0.024f, new Vector3(-12f, 0f, 0f));
                        Ball(b, "GlowViolet", new Vector3(side, 0.074f, -0.012f), new Vector3(0.008f, 0.008f, 0.008f));
                    }

                    Box(b, "PurpleMetal", new Vector3(0f, 0.032f, 0.032f), new Vector3(0.09f, 0.009f, 0.03f), new Vector3(-30f, 0f, 0f));
                    Box(b, "GlowCyan", new Vector3(0f, 0.037f, 0.031f), new Vector3(0.07f, 0.003f, 0.02f), new Vector3(-30f, 0f, 0f));
                    Box(b, "Gold", new Vector3(0f, 0.03f, 0.047f), new Vector3(0.092f, 0.004f, 0.004f), new Vector3(-30f, 0f, 0f));
                    break;

                // ---------------- Core (upper deck, behind the cockpit)
                case "eq_reactor_mk1":
                    Cyl(b, "Gunmetal", new Vector3(0f, 0.006f, 0f), 0.042f, 0.014f);
                    Cyl(b, "Gunmetal", new Vector3(0f, 0.086f, 0f), 0.036f, 0.012f);
                    for (int i = 0; i < 4; i++)
                    {
                        float a = (45f + i * 90f) * Mathf.Deg2Rad;
                        Box(b, "LightSteel", new Vector3(Mathf.Cos(a) * 0.032f, 0.046f, Mathf.Sin(a) * 0.032f), new Vector3(0.007f, 0.072f, 0.007f));
                    }

                    Cyl(s, "GlowGreen", new Vector3(0f, 0.046f, 0f), 0.02f, 0.066f);
                    Ring(s, "LightSteel", new Vector3(0f, 0.046f, 0f), 0.024f, 0.004f);
                    x.SpinSpeed = 60f;
                    break;
                case "eq_reactor_mk2":
                    Cyl(b, "PurpleMetal", new Vector3(0f, 0.007f, 0f), 0.046f, 0.016f);
                    Cyl(b, "Gold", new Vector3(0f, 0.016f, 0f), 0.034f, 0.006f);
                    Ball(b, "GlowViolet", new Vector3(0f, 0.058f, 0f), new Vector3(0.05f, 0.05f, 0.05f));
                    Ring(s, "Gold", new Vector3(0f, 0.058f, 0f), 0.04f, 0.004f, new Vector3(70f, 0f, 0f));
                    Ring(s, "Gold", new Vector3(0f, 0.058f, 0f), 0.04f, 0.004f, new Vector3(-70f, 60f, 0f));
                    x.SpinSpeed = 70f;
                    break;

                // ---------------- Cargo bay (a pod each side of the rim)
                case "eq_cargo_mk1":
                case "eq_cargo_mk2":
                {
                    bool mk2 = d.Id == "eq_cargo_mk2";
                    float r = mk2 ? 0.03f : 0.025f;
                    foreach (float side in new[] { -1f, 1f })
                    {
                        float px = side * (mk2 ? 0.355f : 0.348f);
                        Pill(b, mk2 ? "NavyMetal" : "White", new Vector3(px, 0f, 0f), r, mk2 ? 0.13f : 0.11f, new Vector3(90f, 0f, 0f));
                        Cyl(b, mk2 ? "Gold" : "Gunmetal", new Vector3(px, 0f, 0.028f), r * 1.1f, 0.007f, new Vector3(90f, 0f, 0f));
                        Cyl(b, mk2 ? "Gold" : "Gunmetal", new Vector3(px, 0f, -0.028f), r * 1.1f, 0.007f, new Vector3(90f, 0f, 0f));
                        Box(b, "Gunmetal", new Vector3(side * 0.318f, 0f, 0f), new Vector3(0.04f, 0.012f, 0.034f)); // pylon into the rim
                        Box(b, mk2 ? "GlowCyan" : "GlowGreen", new Vector3(px + side * r * 0.85f, 0.004f, 0f), new Vector3(0.004f, 0.01f, 0.05f));
                    }

                    break;
                }

                // ---------------- Anti-gravity (under the hull, round the belly dome)
                case "eq_antigravity_mk1":
                    for (int i = 0; i < 3; i++)
                    {
                        float a = (90f + i * 120f) * Mathf.Deg2Rad;
                        Box(b, "Gunmetal", new Vector3(Mathf.Cos(a) * 0.2f, 0.02f, Mathf.Sin(a) * 0.2f), new Vector3(0.012f, 0.045f, 0.012f));
                    }

                    Ring(s, "GlowCyan", Vector3.zero, 0.2f, 0.013f);
                    Ring(s, "Gunmetal", new Vector3(0f, 0.006f, 0f), 0.2f, 0.016f);
                    x.SpinSpeed = 30f;
                    break;
                case "eq_antigravity_mk2":
                    for (int i = 0; i < 4; i++)
                    {
                        float a = (45f + i * 90f) * Mathf.Deg2Rad;
                        Box(b, "PurpleMetal", new Vector3(Mathf.Cos(a) * 0.21f, 0.02f, Mathf.Sin(a) * 0.21f), new Vector3(0.014f, 0.045f, 0.014f));
                    }

                    Ball(b, "Glass", new Vector3(0f, -0.075f, 0f), new Vector3(0.12f, 0.03f, 0.12f)); // lens under the belly
                    Ball(b, "GlowViolet", new Vector3(0f, -0.078f, 0f), new Vector3(0.06f, 0.016f, 0.06f));
                    Ring(s, "GlowViolet", Vector3.zero, 0.21f, 0.014f);
                    Ring(s, "Gold", new Vector3(0f, -0.03f, 0f), 0.14f, 0.008f);
                    x.SpinSpeed = -35f;
                    break;

                // ---------------- Engine (rear rim, nozzles pointing back = -Z)
                case "eq_engine_mk1":
                case "eq_engine_mk2":
                {
                    bool mk2 = d.Id == "eq_engine_mk2";
                    float[] sides = mk2 ? new[] { -0.15f, 0f, 0.15f } : new[] { -0.12f, 0.12f };
                    foreach (float px in sides)
                    {
                        float r = mk2 && Mathf.Approximately(px, 0f) ? 0.028f : 0.023f;
                        Box(b, "Gunmetal", new Vector3(px, 0.004f, 0.02f), new Vector3(0.022f, 0.014f, 0.06f)); // pylon
                        Cyl(b, mk2 ? "PurpleMetal" : "Gunmetal", new Vector3(px, 0f, -0.03f), r, 0.11f, new Vector3(90f, 0f, 0f));
                        Cyl(b, "DarkSteel", new Vector3(px, 0f, -0.09f), r * 1.18f, 0.016f, new Vector3(90f, 0f, 0f)); // nozzle
                        Cyl(b, mk2 ? "GlowViolet" : "GlowCyan", new Vector3(px, 0f, -0.099f), r * 0.85f, 0.004f, new Vector3(90f, 0f, 0f));
                        Cyl(b, mk2 ? "Gold" : "LightSteel", new Vector3(px, 0f, 0.01f), r * 1.05f, 0.008f, new Vector3(90f, 0f, 0f));
                    }

                    break;
                }

                default:
                    return null; // unknown piece: no generated part (the validator reports it)
            }

            return x;
        }

        private static GameObject BuildPart(EquipmentDefinition definition, StringBuilder report)
        {
            _cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            _cylinder = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
            _sphere = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            _capsule = Resources.GetBuiltinResource<Mesh>("Capsule.fbx");
            Design design = DesignFor(definition);
            if (design == null)
            {
                report.AppendLine($"  {definition.Id}: no generated design (assign a Visual Prefab by hand)");
                return null;
            }

            string prefabPath = $"{PrefabFolder}/EQV_{definition.Id}.prefab";
            var root = new GameObject("EQV_" + definition.Id);
            try
            {
                AddMeshChild(root.transform, "Body", design.Body, $"M_EQV_{definition.Id}_Body");
                if (design.Spin.Count > 0)
                {
                    GameObject spin = AddMeshChild(root.transform, "Spin", design.Spin, $"M_EQV_{definition.Id}_Spin");
                    spin.AddComponent<UfoEquipmentSpin>().Configure(design.SpinAxis, design.SpinSpeed);
                }

                return PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>One mesh for the pieces, a sub-mesh per material (one draw per material, not per primitive).</summary>
        private static GameObject AddMeshChild(Transform parent, string name, List<Piece> pieces, string meshName)
        {
            var byMaterial = new List<(Material Material, List<CombineInstance> Parts)>();
            foreach (Piece piece in pieces)
            {
                int index = byMaterial.FindIndex(e => e.Material == piece.Material);
                if (index < 0)
                {
                    byMaterial.Add((piece.Material, new List<CombineInstance>()));
                    index = byMaterial.Count - 1;
                }

                byMaterial[index].Parts.Add(new CombineInstance { mesh = piece.Mesh, transform = piece.Matrix });
            }

            var subMeshes = new CombineInstance[byMaterial.Count];
            var materials = new Material[byMaterial.Count];
            for (int i = 0; i < byMaterial.Count; i++)
            {
                var merged = new Mesh();
                merged.CombineMeshes(byMaterial[i].Parts.ToArray(), true, true);
                subMeshes[i] = new CombineInstance { mesh = merged, transform = Matrix4x4.identity };
                materials[i] = byMaterial[i].Material;
            }

            var mesh = new Mesh { name = meshName };
            mesh.CombineMeshes(subMeshes, false, false);
            mesh.RecalculateBounds();
            foreach (CombineInstance c in subMeshes) Object.DestroyImmediate(c.mesh);
            mesh = SaveMesh(mesh, meshName);

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.lightProbeUsage = LightProbeUsage.BlendProbes;
            return go;
        }

        private static Mesh SaveMesh(Mesh mesh, string name)
        {
            string path = MeshFolder + "/" + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }

            // Rewrite through the Mesh API (not CopySerialized): that also refreshes the GPU copy, so a part whose
            // sub-mesh layout changed does not keep drawing the old layout until the editor restarts. Same GUID.
            existing.Clear();
            existing.indexFormat = mesh.indexFormat;
            existing.SetVertices(mesh.vertices);
            existing.SetNormals(mesh.normals);
            existing.SetUVs(0, mesh.uv);
            existing.subMeshCount = mesh.subMeshCount;
            for (int i = 0; i < mesh.subMeshCount; i++)
            {
                existing.SetTriangles(mesh.GetTriangles(i), i);
            }

            existing.RecalculateBounds();
            existing.name = name;
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(mesh);
            return existing;
        }

        private static Mesh Torus(float radius, float tube)
        {
            string key = radius.ToString("F3") + "_" + tube.ToString("F3");
            if (Tori.TryGetValue(key, out Mesh cached) && cached != null)
            {
                return cached;
            }

            const int ring = 40, side = 8;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            for (int i = 0; i <= ring; i++)
            {
                float u = i * Mathf.PI * 2f / ring;
                Vector3 centre = new Vector3(Mathf.Cos(u) * radius, 0f, Mathf.Sin(u) * radius);
                Vector3 outward = new Vector3(Mathf.Cos(u), 0f, Mathf.Sin(u));
                for (int j = 0; j <= side; j++)
                {
                    float v = j * Mathf.PI * 2f / side;
                    Vector3 n = outward * Mathf.Cos(v) + Vector3.up * Mathf.Sin(v);
                    vertices.Add(centre + n * tube);
                    normals.Add(n);
                    uvs.Add(new Vector2(i / (float)ring, j / (float)side)); // same channels as the primitives it is merged with
                }
            }

            for (int i = 0; i < ring; i++)
            {
                for (int j = 0; j < side; j++)
                {
                    int a = i * (side + 1) + j, b = a + side + 1;
                    triangles.Add(a); triangles.Add(a + 1); triangles.Add(b);
                    triangles.Add(b); triangles.Add(a + 1); triangles.Add(b + 1);
                }
            }

            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            // Face winding check: outward normals must match the triangles (flip if they do not).
            Vector3 face = Vector3.Cross(vertices[triangles[1]] - vertices[triangles[0]], vertices[triangles[2]] - vertices[triangles[0]]);
            if (Vector3.Dot(face, normals[triangles[0]]) < 0f)
            {
                for (int t = 0; t < triangles.Count; t += 3)
                {
                    (triangles[t + 1], triangles[t + 2]) = (triangles[t + 2], triangles[t + 1]);
                }

                mesh.SetTriangles(triangles, 0);
            }

            mesh.RecalculateBounds();
            Tori[key] = mesh;
            return mesh;
        }
    }
}
