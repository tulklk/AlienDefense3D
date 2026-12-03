using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using AlienDefense.Base.Headquarters;
using AlienDefense.Building;
using AlienDefense.Core;
using AlienDefense.Enemies;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Theme = AlienDefense.EditorTools.BaseHeadquarters.BaseHeadquartersBuilder.BaseTheme;

namespace AlienDefense.EditorTools.BaseHeadquarters
{
    /// <summary>"AlienDefense/Setup/47. Apply UFO Base HQ To Levels" - puts the headquarters into every gameplay level
    /// scene (Scenes/Levels/Level_NN.unity). Idempotent, and called automatically by menu 46 and by the campaign level
    /// builder, so no setup menu can leave a level on the old base.
    ///
    /// Per level: the "PlayerBase" object (visual only - nothing references it, it has no collider) is replaced by the
    /// level's theme variant with the same name, parent and sibling index, centred where the old base was, standing on
    /// the ground the enemy road ends on, door turned towards UFOLanding. Gameplay objects are never moved: BaseTarget,
    /// enemy paths, BuildNodes, spawns and UFOLanding keep their transforms (LaunchPoint / TakeoffVFXAnchor only move
    /// onto the pad centre, see CentreLaunchOnPad).
    /// Fence pieces and outskirts props that would stand on an enemy road (1.4 m clearance) or next to a BuildNode
    /// (2.0 m, the node ring is 1.7 m) are switched off in that level. UFOLanding's Tripo medallion is switched off (kept
    /// for rollback) and the new landing pad goes under it; a walkway joins the back gate to the pad. Finally
    /// LevelCompositionRoot._baseHeadquarters is assigned so the base lights react to damage.</summary>
    public static partial class BaseHeadquartersLevelIntegrator
    {
        private const string LevelsFolder = "Assets/_Game/Scenes/Levels";
        /// <summary>Distance from the base target to the HQ centre along the screen-down axis (the old base sat 4.8 m
        /// behind the target in every level; the front gate ends just behind the point where the enemy road stops).</summary>
        public const float CoreSetback = 4.8f;
        private const float PathClearance = 1.4f;
        private const float NodeClearance = 2.0f;
        private const float BaseTargetClearance = 0.9f;
        private const string PadName = "LandingPadVisual";
        private const string WalkwayName = "LandingWalkway";

        /// <summary>Environment theme per level scene. Levels not listed use NeonCity (the campaign's later chapters are
        /// city maps); add a line here when a new level wants another look.</summary>
        private static readonly Dictionary<string, Theme> Themes = new Dictionary<string, Theme>
        {
            { "Level_01", Theme.Forest },
            { "Level_02", Theme.Farm },
            { "Level_03", Theme.Coastal },
            { "Level_04", Theme.NeonCity },
        };

        public static Theme ThemeFor(string sceneName) => Themes.TryGetValue(sceneName, out Theme theme) ? theme : Theme.NeonCity;

        [MenuItem("AlienDefense/Setup/47. Apply UFO Base HQ To Levels", priority = 148)]
        private static void ApplyMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[BaseHQ] Stop Play mode first.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            var report = new StringBuilder();
            BaseHeadquartersBuilder.EnsureMasterPrefab(report);
            ApplyToAllLevels(report);
            Debug.Log(report.ToString());
        }

        public static IEnumerable<string> LevelScenePaths()
        {
            var pattern = new Regex(@"^Level_\d+\.unity$");
            return Directory.GetFiles(LevelsFolder, "*.unity")
                .Select(p => p.Replace('\\', '/'))
                .Where(p => pattern.IsMatch(Path.GetFileName(p)))
                .OrderBy(p => p);
        }

        public static void ApplyToAllLevels(StringBuilder report)
        {
            report.AppendLine("[BaseHQ] Apply to levels");
            foreach (string path in LevelScenePaths())
            {
                Scene scene = SceneManager.GetSceneByPath(path);
                bool opened = !scene.isLoaded;
                if (opened)
                {
                    scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                }

                report.AppendLine("  " + ApplyToScene(scene, ThemeFor(scene.name)));
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                if (opened && SceneManager.sceneCount > 1)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        /// <summary>Applies the headquarters to one open level scene (does not save it). Returns a one-line report.</summary>
        public static string ApplyToScene(Scene scene, Theme theme)
        {
            Transform oldBase = Find(scene, "PlayerBase");
            if (oldBase == null)
            {
                return scene.name + ": no PlayerBase - skipped.";
            }

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BaseHeadquartersBuilder.ThemePrefabPath(theme));
            var padPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BaseHeadquartersBuilder.LandingPadPrefabPath);
            var walkwayPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BaseHeadquartersBuilder.WalkwayPrefabPath);
            if (prefab == null || padPrefab == null || walkwayPrefab == null)
            {
                return scene.name + ": headquarters prefabs missing - run 46. Build UFO Base Headquarters.";
            }

            Transform landing = Find(scene, "UFOLanding");
            Transform baseTarget = Find(scene, "BaseTarget");
            EnemyPath3D[] paths = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<EnemyPath3D>(true)).ToArray();
            BuildNode[] nodes = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BuildNode>(true)).ToArray();

            // Alignment (2026-11-18): the complex is laid out on the gameplay camera's axes, not towards UFOLanding.
            // UFOLanding sat 2.25 m off the camera axis in every level, so aiming the door at it turned the whole base
            // 14.5 degrees on screen. Now: door / gate / walkway / pad run straight down the screen, the HQ centre is
            // CoreSetback behind the base target on that axis, and UFOLanding (the intro take-off spot, with its
            // LaunchPoint and VFX) is slid sideways onto the axis, keeping its distance. BaseTarget is never moved.
            LevelLayout layout = LayoutFor(scene.name);
            Vector3 down = ScreenDown(scene, baseTarget, oldBase.position);
            Vector3 right = Vector3.Cross(Vector3.up, -down).normalized;
            float yaw = Mathf.Atan2(down.x, down.z) * Mathf.Rad2Deg;
            Vector3 center = baseTarget != null ? baseTarget.position + down * CoreSetback : oldBase.position;
            float groundY = GroundHeight(paths, baseTarget, center.y);
            Transform forecourt = !string.IsNullOrEmpty(layout.Forecourt) ? Find(scene, layout.Forecourt) : null;
            if (forecourt != null && forecourt.GetComponent<Renderer>() != null)
            {
                groundY = Mathf.Max(groundY, forecourt.GetComponent<Renderer>().bounds.max.y);
            }

            string landingNote = "";
            if (landing != null)
            {
                float along = Vector3.Dot(landing.position - center, down);
                Vector3 onAxis = new Vector3(center.x, 0f, center.z) + down * along;
                onAxis.y = landing.position.y;
                float shift = Vector3.Distance(onAxis, landing.position);
                if (shift > 0.02f)
                {
                    landing.position = onAxis;
                    landingNote = $" UFOLanding slid {shift:0.00} m onto the axis.";
                }
            }

            // Replace (or refresh) the base.
            GameObject instance;
            var source = PrefabUtility.GetCorrespondingObjectFromSource(oldBase.gameObject);
            if (source != null && AssetDatabase.GetAssetPath(source) == AssetDatabase.GetAssetPath(prefab) && PrefabUtility.IsOutermostPrefabInstanceRoot(oldBase.gameObject))
            {
                instance = oldBase.gameObject;
            }
            else
            {
                instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                instance.transform.SetParent(oldBase.parent, false);
                instance.transform.SetSiblingIndex(oldBase.GetSiblingIndex());
                instance.name = "PlayerBase";
                instance.SetActive(oldBase.gameObject.activeSelf);
                Object.DestroyImmediate(oldBase.gameObject);
            }

            Transform hq = instance.transform;
            hq.SetPositionAndRotation(new Vector3(center.x, groundY, center.z), Quaternion.Euler(0f, yaw, 0f));
            hq.localScale = Vector3.one * layout.Scale;

            // Clip fence / outskirts pieces against roads, build nodes and the base target, then merge the pieces that
            // stay into one per-level mesh (one renderer instead of ~30). The pieces themselves are kept, switched
            // off, as the source for the next run.
            int hidden = 0, kept = 0;
            var paths2D = paths.Where(p => p != null && p.Count > 1)
                .Select(p => Enumerable.Range(0, p.Count).Select(i => XZ(p.GetPoint(i))).ToArray()).ToArray();
            var keptPieces = new List<MeshFilter>();
            foreach (string group in new[] { BaseHeadquartersBuilder.FenceGroupName, BaseHeadquartersBuilder.OutskirtsGroupName })
            {
                Transform parent = hq.Find(group);
                if (parent == null)
                {
                    continue;
                }

                foreach (Transform piece in parent)
                {
                    var filter = piece.GetComponent<MeshFilter>();
                    if (filter == null || filter.sharedMesh == null)
                    {
                        continue;
                    }

                    // Mesh bounds (not renderer bounds): valid while the piece is switched off.
                    Bounds local = filter.sharedMesh.bounds;
                    Vector2 c = XZ(piece.TransformPoint(local.center));
                    Vector3 lossy = piece.lossyScale;
                    float radius = Mathf.Max(local.extents.x * lossy.x, local.extents.z * lossy.z, local.extents.x * lossy.z, local.extents.z * lossy.x);
                    bool blocked = paths2D.Any(line => DistanceToPolyline(c, line) < radius + PathClearance)
                        || nodes.Any(n => n != null && Vector2.Distance(c, XZ(n.BuildPoint.position)) < radius + NodeClearance)
                        || (baseTarget != null && Vector2.Distance(c, XZ(baseTarget.position)) < radius + BaseTargetClearance);
                    if (blocked)
                    {
                        hidden++;
                    }
                    else
                    {
                        kept++;
                        keptPieces.Add(filter);
                    }

                    if (piece.gameObject.activeSelf)
                    {
                        piece.gameObject.SetActive(false);
                    }
                }
            }

            float nearestNode = nodes.Length == 0 ? float.MaxValue : nodes.Min(n => Vector2.Distance(XZ(center), XZ(n.BuildPoint.position)));
            string nodeNote = nearestNode < BaseHeadquartersBuilder.DeckRadius + 1.7f
                ? $" WARNING: a BuildNode ring overlaps the deck ({nearestNode:0.0} m)."
                : $" nearest BuildNode {nearestNode:0.0} m.";

            string padNote = PlaceLandingPad(hq, landing, padPrefab, walkwayPrefab, scene);

            // The walkway and the level's theme props share the fence's materials: draw them in the same merged mesh.
            // Their own renderers are switched off (renderer only - the theme group stays the variant's object).
            Transform walkRoot = hq.Find(WalkwayName);
            foreach (MeshRenderer extra in hq.GetComponentsInChildren<MeshRenderer>(true))
            {
                bool walkway = walkRoot != null && extra.transform.IsChildOf(walkRoot);
                bool themed = extra.transform.parent != null && extra.transform.parent.parent == hq
                    && extra.transform.parent.name.StartsWith(BaseHeadquartersBuilder.ThemeGroupPrefix) && extra.gameObject.activeInHierarchy;
                var filter = extra.GetComponent<MeshFilter>();
                if ((walkway || themed) && filter != null && filter.sharedMesh != null)
                {
                    keptPieces.Add(filter);
                    extra.enabled = false;
                }
            }

            // Military complex (modules, tactical ring, connectors) - merged into the same per-level mesh.
            var extras = new List<GameObject>();
            var temporary = new List<GameObject>();
            var casters = new List<MeshFilter>();
            string complex = BuildExpansion(scene, hq, layout, landing, baseTarget, paths2D, nodes, down, right, keptPieces, casters, extras, temporary);

            // Outpost buildings and craft cast shadows from their opaque metal only: those sub-meshes go into one more
            // merged mesh with shadows on; their lights / energy / glass join the shadow-free mesh (none on other levels).
            var casterSet = new HashSet<MeshFilter>(casters);
            var all = keptPieces.Concat(casters).ToList();
            MergeInto(hq, all, "BaseHQ_Fence_" + scene.name, FenceMergedName, false, (f, m) => !casterSet.Contains(f) || !CastsShadow(m));
            MergeInto(hq, casters, "BaseHQ_Casters_" + scene.name, CastersName, true, (f, m) => CastsShadow(m));
            foreach (GameObject temp in temporary)
            {
                Object.DestroyImmediate(temp.GetComponent<MeshFilter>().sharedMesh);
                Object.DestroyImmediate(temp);
            }

            var view = instance.GetComponent<BaseHeadquartersView>();
            if (view != null)
            {
                view.EditorSetLevelExtras(extras.ToArray());
                EditorUtility.SetDirty(view);
            }

            string wired = WireCompositionRoot(scene, view);
            // the rebuilt HQ gets its damage VFX (fire / smoke / sparks below 30 % health) and HUD warning back
            wired += " " + AlienDefense.EditorTools.BaseDamage.BaseDamageVfxBuilder.IntegrateScene(scene);
            return $"{scene.name}: {theme} HQ (scale {layout.Scale:0.0}{(layout.Flagship ? ", flagship" : "")}) at {hq.position} yaw {yaw:0};{landingNote} " +
                $"fence/outskirts {kept} kept, {hidden} hidden;{nodeNote} {padNote} {complex}. {wired}";
        }

        private const string FenceMeshFolder = "Assets/_Game/Art/Base/Headquarters/Meshes/Levels";
        private const string FenceMergedName = "Fence_Merged";

        /// <summary>One renderer for this level's fence + outskirts pieces, stored as a per-level mesh asset (updated in
        /// place on re-runs so the scene reference stays valid).</summary>
        /// <summary>Opaque URP/Lit material (palette metal, panel atlas, deck plates): worth a shadow.</summary>
        private static bool CastsShadow(Material m) =>
            m != null && m.shader != null && m.shader.name == "Universal Render Pipeline/Lit" && m.renderQueue < (int)UnityEngine.Rendering.RenderQueue.AlphaTest;

        /// <summary>One renderer (child of the HQ) for the given pieces (sub-meshes the filter accepts), its mesh stored
        /// as a per-level asset updated in place. Nothing to draw = the object is removed.</summary>
        private static void MergeInto(Transform hq, List<MeshFilter> pieces, string assetName, string objectName, bool castShadows,
            System.Func<MeshFilter, Material, bool> include = null)
        {
            Transform old = hq.Find(objectName);
            bool any = pieces.Any(f => f != null && f.sharedMesh != null && f.GetComponent<MeshRenderer>().sharedMaterials.Any(m => include == null || include(f, m)));
            if (!any)
            {
                if (old != null)
                {
                    Object.DestroyImmediate(old.gameObject);
                }

                return;
            }

            Mesh merged = BaseHeadquartersBuilder.CombineParts(pieces, hq.worldToLocalMatrix, assetName, out Material[] materials, include);
            EditorFolderUtility.EnsureFolder(FenceMeshFolder);
            string path = $"{FenceMeshFolder}/{assetName}.asset";
            var stored = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (stored == null)
            {
                AssetDatabase.CreateAsset(merged, path);
                stored = merged;
            }
            else
            {
                stored.Clear();
                stored.indexFormat = merged.indexFormat;
                stored.SetVertices(merged.vertices);
                stored.SetNormals(merged.normals);
                stored.SetUVs(0, merged.uv);
                stored.subMeshCount = merged.subMeshCount;
                for (int i = 0; i < merged.subMeshCount; i++)
                {
                    stored.SetTriangles(merged.GetTriangles(i), i);
                }

                stored.RecalculateBounds();
                EditorUtility.SetDirty(stored);
                Object.DestroyImmediate(merged);
            }

            GameObject go = old != null ? old.gameObject : new GameObject(objectName);
            go.transform.SetParent(hq, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            // Explicit checks: GetComponent can return Unity's "fake null" in the Editor, which ?? does not catch.
            var filter = go.GetComponent<MeshFilter>();
            if (filter == null)
            {
                filter = go.AddComponent<MeshFilter>();
            }

            filter.sharedMesh = stored;
            var renderer = go.GetComponent<MeshRenderer>();
            if (renderer == null)
            {
                renderer = go.AddComponent<MeshRenderer>();
            }

            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = castShadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            AssetDatabase.SaveAssets();
        }

        private static string PlaceLandingPad(Transform hq, Transform landing, GameObject padPrefab, GameObject walkwayPrefab, Scene scene)
        {
            Transform oldWalk = hq.Find(WalkwayName);
            if (oldWalk != null)
            {
                Object.DestroyImmediate(oldWalk.gameObject);
            }

            if (landing == null)
            {
                return "No UFOLanding - pad skipped.";
            }

            // Old visuals (the Tripo medallion) off, kept for rollback. VFX anchors and LaunchPoint stay as they are.
            int hiddenOld = 0;
            foreach (Transform child in landing)
            {
                if (child.name == PadName || child.GetComponent<MeshRenderer>() == null)
                {
                    continue;
                }

                if (child.gameObject.activeSelf)
                {
                    child.gameObject.SetActive(false);
                }

                hiddenOld++;
            }

            Transform pad = landing.Find(PadName);
            if (pad != null && AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(pad.gameObject)) != BaseHeadquartersBuilder.LandingPadPrefabPath)
            {
                Object.DestroyImmediate(pad.gameObject);
                pad = null;
            }

            if (pad == null)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(padPrefab, scene);
                go.name = PadName;
                pad = go.transform;
                pad.SetParent(landing, false);
            }

            Vector3 away = landing.position - hq.position;
            away.y = 0f;
            pad.localPosition = Vector3.zero;
            pad.rotation = Quaternion.LookRotation(away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward);
            Vector3 lossy = landing.lossyScale;
            pad.localScale = new Vector3(1f / Mathf.Max(lossy.x, 1e-4f), 1f / Mathf.Max(lossy.y, 1e-4f), 1f / Mathf.Max(lossy.z, 1e-4f));

            // Walkway: from the back gate on the deck to the pad rim.
            Vector3 start = hq.TransformPoint(new Vector3(0f, BaseHeadquartersBuilder.DeckTop, BaseHeadquartersBuilder.DeckRadius * Mathf.Cos(Mathf.PI / 8f) - 0.05f));
            Vector3 end = landing.position - away.normalized * (BaseHeadquartersBuilder.PadRadius - 0.12f);
            end.y = landing.position.y + BaseHeadquartersBuilder.PadTop;
            Vector3 span = end - start;
            float length = span.magnitude;
            string walkNote;
            if (length > 0.2f && length < 12f)
            {
                var walk = (GameObject)PrefabUtility.InstantiatePrefab(walkwayPrefab, scene);
                walk.name = WalkwayName;
                walk.transform.SetParent(hq, false);
                walk.transform.SetPositionAndRotation(start, Quaternion.LookRotation(span));
                walk.transform.localScale = new Vector3(1f, 1f, length / Mathf.Max(hq.lossyScale.z, 1e-4f));
                walkNote = $"walkway {length:0.0} m";
            }
            else
            {
                walkNote = $"no walkway (pad {length:0.0} m away)";
            }

            return $"Landing pad placed ({hiddenOld} old visual(s) off, {walkNote}). " + CentreLaunchOnPad(landing);
        }

        /// <summary>The UFO parks on and takes off from the CENTRE of the landing pad (user, 2026-11-19). LaunchPoint
        /// (UFOFlightIntro puts the UFO there) and TakeoffVFXAnchor (the take-off glow) were left at the old Tripo
        /// medallion's centre, ~2.4 m off the new pad in every level: their X/Z go to UFOLanding's centre (where the pad
        /// is), their heights (the pad top) and rotations stay.</summary>
        public static string CentreLaunchOnPad(Transform landing)
        {
            if (landing == null)
            {
                return "No UFOLanding.";
            }

            var notes = new List<string>();
            foreach (string name in new[] { "LaunchPoint", "TakeoffVFXAnchor" })
            {
                Transform anchor = landing.Find(name);
                if (anchor == null)
                {
                    notes.Add(name + " missing");
                    continue;
                }

                Vector3 local = anchor.localPosition;
                float offset = Vector2.Distance(new Vector2(anchor.position.x, anchor.position.z), new Vector2(landing.position.x, landing.position.z));
                if (offset > 0.01f)
                {
                    anchor.localPosition = new Vector3(0f, local.y, 0f);
                    EditorUtility.SetDirty(anchor);
                    notes.Add($"{name} centred ({offset:0.00} m)");
                }
                else
                {
                    notes.Add($"{name} already centred");
                }
            }

            return string.Join(", ", notes) + ".";
        }

        [MenuItem("AlienDefense/Setup/47b. Centre UFO Launch On Landing Pad (all levels)", priority = 149)]
        private static void CentreLaunchMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            Debug.Log(CentreLaunchInAllLevels());
        }

        /// <summary>Only the launch / take-off anchors, in every Level_NN scene (no base rebuild).</summary>
        public static string CentreLaunchInAllLevels()
        {
            var report = new StringBuilder("[BaseHQ] Centre UFO launch on the landing pad\n");
            foreach (string path in LevelScenePaths())
            {
                Scene scene = SceneManager.GetSceneByPath(path);
                bool opened = !scene.isLoaded;
                if (opened)
                {
                    scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                }

                report.AppendLine("  " + scene.name + ": " + CentreLaunchOnPad(Find(scene, "UFOLanding")));
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                if (opened && SceneManager.sceneCount > 1)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }

            return report.ToString();
        }

        private static string WireCompositionRoot(Scene scene, BaseHeadquartersView view)
        {
            LevelCompositionRoot root = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<LevelCompositionRoot>(true)).FirstOrDefault();
            if (root == null)
            {
                return "No LevelCompositionRoot - damage lights not wired.";
            }

            var so = new SerializedObject(root);
            SerializedProperty property = so.FindProperty("_baseHeadquarters");
            if (property == null)
            {
                return "LevelCompositionRoot has no _baseHeadquarters field.";
            }

            property.objectReferenceValue = view;
            so.ApplyModifiedPropertiesWithoutUndo();
            return "Damage lights wired.";
        }

        /// <summary>The ground the enemy road ends on (last waypoint), else just under the base target.</summary>
        /// <summary>Screen-down direction on the ground (the gameplay camera's horizontal forward, reversed). Falls back to
        /// "from the base target towards the old base" when the scene has no camera.</summary>
        private static Vector3 ScreenDown(Scene scene, Transform baseTarget, Vector3 oldCenter)
        {
            Camera camera = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Camera>(true))
                .FirstOrDefault(c => c.CompareTag("MainCamera") || c.name == "Main Camera");
            Vector3 down = camera != null ? -camera.transform.forward : (baseTarget != null ? oldCenter - baseTarget.position : Vector3.forward);
            down.y = 0f;
            return down.sqrMagnitude > 1e-4f ? down.normalized : Vector3.forward;
        }

        private static float GroundHeight(EnemyPath3D[] paths, Transform baseTarget, float fallback)
        {
            foreach (EnemyPath3D path in paths)
            {
                if (path != null && path.Count > 0)
                {
                    return path.GetPoint(path.Count - 1).y;
                }
            }

            return baseTarget != null ? baseTarget.position.y - 0.2f : fallback;
        }

        private static Transform Find(Scene scene, string name)
        {
            Transform best = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name != name)
                    {
                        continue;
                    }

                    // Prefer the gameplay copy (Objectives / ZombieRoad) over any same-named decoration.
                    if (best == null || (t.parent != null && (t.parent.name == "Objectives" || t.parent.name == "ZombieRoad")))
                    {
                        best = t;
                    }
                }
            }

            return best;
        }

        private static Vector2 XZ(Vector3 p) => new Vector2(p.x, p.z);

        private static float DistanceToPolyline(Vector2 p, Vector2[] line)
        {
            float best = float.MaxValue;
            for (int i = 0; i < line.Length - 1; i++)
            {
                Vector2 a = line[i], b = line[i + 1];
                Vector2 ab = b - a;
                float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
                best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
            }

            return best;
        }
    }
}
