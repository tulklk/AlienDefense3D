using System.IO;
using System.Linq;
using System.Text;
using AlienDefense.Base.Ambient;
using AlienDefense.Base.Headquarters;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;
using UnityMeshSimplifier;

namespace AlienDefense.EditorTools.BaseHeadquarters
{
    /// <summary>The alien crew inside the dome. Re-uses the project's rigged Alien1-6 residents (Prefabs/Base/
    /// AmbientNpc) - their model branch only, the BaseWorld NPC scripts are dropped - on one shared Animator
    /// Controller (Idle = alien4 Breathing Idle, Work = alien3 Working, Walk = alien1 Walking; all Mixamo Generic rigs
    /// with identical bone paths, rotation curves only, so the clips play on every model). Each crew mesh is re-baked
    /// to ~3.5k triangles: the crew is ~1.1 m tall on screen behind glass, the 10k BaseWorld bake is not needed.</summary>
    public static partial class BaseHeadquartersBuilder
    {
        private const string AlienPrefabFolder = "Assets/_Game/Prefabs/Base/AmbientNpc";
        private const string CrewMeshFolder = "Assets/_Game/Models/Alien/LowPoly";
        private const string CrewControllerPath = AnimationFolder + "/AC_BaseHQ_Crew.controller";
        private const int CrewTriangles = 3500;
        private const float CrewHeight = 1.3f;

        private struct CrewSpec
        {
            public string Role;
            public int Alien;
            public string State;
            public BaseHeadquartersWorker.Routine Routine;
            public float Speed;
            public float Offset;
            public Vector3 Position;
            public float Yaw;
            public Vector3 PositionB;
            public float YawB;
        }

        private static void BuildCrew(Model m, Transform crew, StringBuilder report)
        {
            AnimatorController controller = BuildCrewController(report);
            if (controller == null)
            {
                return;
            }

            Vector3 core = Polar(180f, 2.15f);
            Vector3 operatorPos = Polar(200f, 1.45f);
            Vector3 toCore = core - operatorPos;
            CrewSpec[] specs =
            {
                new CrewSpec { Role = "Commander", Alien = 4, State = "Idle", Routine = BaseHeadquartersWorker.Routine.LookAround, Speed = 1f, Offset = 0.2f, Position = new Vector3(0f, 0f, -0.62f), Yaw = 0f },
                new CrewSpec { Role = "Scientist", Alien = 3, State = "Work", Routine = BaseHeadquartersWorker.Routine.Work, Speed = 1f, Offset = 0f, Position = Polar(120f, 1.55f), Yaw = 120f },
                new CrewSpec { Role = "Technician", Alien = 1, State = "Work", Routine = BaseHeadquartersWorker.Routine.Work, Speed = 0.92f, Offset = 0.45f, Position = Polar(240f, 1.55f), Yaw = 240f },
                new CrewSpec { Role = "EnergyOperator", Alien = 2, State = "Work", Routine = BaseHeadquartersWorker.Routine.Work, Speed = 1.08f, Offset = 0.7f, Position = operatorPos, Yaw = Mathf.Atan2(toCore.x, toCore.z) * Mathf.Rad2Deg },
                new CrewSpec { Role = "Assistant", Alien = 6, State = "Work", Routine = BaseHeadquartersWorker.Routine.Shuttle, Speed = 1f, Offset = 0.3f, Position = Polar(300f, 1.95f), Yaw = 300f, PositionB = Polar(60f, 1.95f), YawB = 60f },
            };

            foreach (CrewSpec spec in specs)
            {
                GameObject worker = BuildCrewMember(m, crew, spec, controller, report);
                if (worker != null && spec.Routine == BaseHeadquartersWorker.Routine.Shuttle)
                {
                    m.LowQuality.Add(worker);
                }
            }
        }

        private static AnimatorController BuildCrewController(StringBuilder report)
        {
            AnimationClip idle = FirstClip("Assets/_Game/Models/Alien/4/alien4/Breathing Idle.fbx");
            AnimationClip work = FirstClip("Assets/_Game/Models/Alien/3/alien3/Working.fbx");
            AnimationClip walk = FirstClip("Assets/_Game/Models/Alien/1/alien1/Walking.fbx");
            if (idle == null || work == null || walk == null)
            {
                report.AppendLine("  Crew: alien clips missing - crew skipped.");
                return null;
            }

            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(CrewControllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(CrewControllerPath);
            }

            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            foreach (ChildAnimatorState child in machine.states.ToArray())
            {
                machine.RemoveState(child.state);
            }

            AnimatorState idleState = machine.AddState("Idle", new Vector3(300f, 0f, 0f));
            idleState.motion = idle;
            machine.AddState("Work", new Vector3(300f, 80f, 0f)).motion = work;
            machine.AddState("Walk", new Vector3(300f, 160f, 0f)).motion = walk;
            machine.defaultState = idleState;
            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static AnimationClip FirstClip(string fbx)
        {
            return AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview"));
        }

        private static GameObject BuildCrewMember(Model m, Transform crew, CrewSpec spec, AnimatorController controller, StringBuilder report)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>($"{AlienPrefabFolder}/Alien{spec.Alien}.prefab");
            if (source == null)
            {
                report.AppendLine($"  Crew {spec.Role}: Alien{spec.Alien}.prefab missing - skipped.");
                return null;
            }

            var npc = (GameObject)PrefabUtility.InstantiatePrefab(source);
            PrefabUtility.UnpackPrefabInstance(npc, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            Animator animator = npc.GetComponentInChildren<Animator>(true);
            if (animator == null)
            {
                Object.DestroyImmediate(npc);
                report.AppendLine($"  Crew {spec.Role}: no Animator on Alien{spec.Alien} - skipped.");
                return null;
            }

            var worker = new GameObject("Crew_" + spec.Role);
            worker.transform.SetParent(crew, false);
            worker.transform.localPosition = spec.Position;
            worker.transform.localRotation = Quaternion.Euler(0f, spec.Yaw, 0f);

            Transform model = animator.transform;
            model.SetParent(worker.transform, false);
            model.localPosition = Vector3.zero;
            model.localRotation = Quaternion.identity;
            Object.DestroyImmediate(npc);
            foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.layer = 0;
            }

            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullCompletely;
            animator.updateMode = AnimatorUpdateMode.Normal;

            SkinnedMeshRenderer skin = model.GetComponentInChildren<SkinnedMeshRenderer>(true);
            string meshNote = "";
            if (skin != null)
            {
                skin.sharedMesh = CrewMesh(skin.sharedMesh, spec.Alien, out meshNote);
                skin.shadowCastingMode = ShadowCastingMode.Off;
                skin.receiveShadows = true;
                skin.skinnedMotionVectors = false;
                skin.updateWhenOffscreen = false;
                skin.quality = SkinQuality.Bone2;
                skin.lightProbeUsage = LightProbeUsage.BlendProbes;
                skin.reflectionProbeUsage = ReflectionProbeUsage.Off;

                // Normalise the height (the residents are authored for BaseWorld's 2.3 m scale) and stand on y = 0.
                float height = skin.bounds.size.y;
                if (height > 0.01f)
                {
                    model.localScale *= CrewHeight / height;
                }

                float footY = skin.bounds.min.y - worker.transform.position.y;
                model.localPosition -= new Vector3(0f, footY / Mathf.Max(worker.transform.lossyScale.y, 1e-4f), 0f);
            }

            // Retarget check: how many of the Work clip's bone paths exist on this model.
            AnimationClip workClip = controller.animationClips.FirstOrDefault(c => c != null && AssetDatabase.GetAssetPath(c).Contains("Working"));
            string bindNote = "";
            if (workClip != null)
            {
                EditorCurveBinding[] bindings = AnimationUtility.GetCurveBindings(workClip);
                string[] paths = bindings.Select(b => b.path).Distinct().ToArray();
                int found = paths.Count(p => string.IsNullOrEmpty(p) || model.Find(p) != null);
                bindNote = $"work clip binds {found}/{paths.Length} bones";
            }

            var behaviour = worker.AddComponent<BaseHeadquartersWorker>();
            behaviour.EditorSetup(animator, spec.Routine, spec.State, "Walk", spec.Speed, spec.Offset, spec.Position, spec.Yaw,
                spec.PositionB, spec.YawB);

            int tris = skin != null && skin.sharedMesh != null ? skin.sharedMesh.triangles.Length / 3 : 0;
            m.Triangles += tris;
            report.AppendLine($"  Crew {spec.Role}: Alien{spec.Alien}, {spec.Routine}/{spec.State}, {tris} tris ({meshNote}), {bindNote}");
            return worker;
        }

        /// <summary>A ~3.5k triangle copy of the resident's mesh (bone weights kept), baked once and reused.</summary>
        private static Mesh CrewMesh(Mesh source, int alien, out string note)
        {
            string path = $"{CrewMeshFolder}/Alien{alien}_Crew.asset";
            var baked = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (baked != null && baked.triangles.Length / 3 <= CrewTriangles * 1.5f)
            {
                note = "cached bake";
                return baked;
            }

            if (baked != null)
            {
                AssetDatabase.DeleteAsset(path); // an earlier bake that missed the budget
            }

            if (source == null)
            {
                note = "no source mesh";
                return null;
            }

            int sourceTriangles = source.triangles.Length / 3;
            if (sourceTriangles <= CrewTriangles * 1.2f)
            {
                note = "source already light";
                return source;
            }

            // Seam-preserving first (cleaner texture borders); Tripo atlases have so many seams that this often
            // cannot get near the budget, then the seams are allowed to collapse too.
            baked = SimplifyCrew(source, sourceTriangles, true);
            if (baked.triangles.Length / 3 > CrewTriangles * 1.5f)
            {
                Object.DestroyImmediate(baked);
                baked = SimplifyCrew(source, sourceTriangles, false);
            }

            baked.name = Path.GetFileNameWithoutExtension(path);
            baked.bounds = source.bounds;
            MeshUtility.Optimize(baked);
            if (!AssetDatabase.IsValidFolder(CrewMeshFolder))
            {
                EditorFolderUtility.EnsureFolder(CrewMeshFolder);
            }

            AssetDatabase.CreateAsset(baked, path);
            note = $"baked {sourceTriangles} -> {baked.triangles.Length / 3}";
            return baked;
        }

        private static Mesh SimplifyCrew(Mesh source, int sourceTriangles, bool preserveSeams)
        {
            SimplificationOptions options = SimplificationOptions.Default;
            options.PreserveUVSeamEdges = preserveSeams;
            options.PreserveUVFoldoverEdges = preserveSeams;
            options.PreserveBorderEdges = false;
            options.EnableSmartLink = true;
            var simplifier = new MeshSimplifier { SimplificationOptions = options };
            simplifier.Initialize(source);
            simplifier.SimplifyMesh(Mathf.Clamp01(CrewTriangles / (float)sourceTriangles));
            return simplifier.ToMesh();
        }
    }
}
