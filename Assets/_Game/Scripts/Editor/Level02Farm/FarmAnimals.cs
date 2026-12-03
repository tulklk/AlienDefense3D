using System.Collections.Generic;
using AlienDefense.Environment;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

namespace AlienDefense.EditorTools.Level02Farm
{
    /// <summary>Farm-life versions of the Level 02 cow and sheep: the original prefabs (models untouched) with a new
    /// AnimatorController each - Idle, Walk and a generated Graze state (head down to the grass, chewing nod, tail
    /// swish). The sheep pack has no walk, so its Walk is generated from its Idle (diagonal leg pairs swinging, a
    /// small body roll), and its Idle gets a slow head turn. Clips use the same root-space bone-offset technique
    /// as the zombie workers (FarmWorkers.BuildPoseClip). AnimalWanderer drives Speed + Graze; culling is
    /// CullCompletely and the instances carry no collider / absorbable component (pure scenery).</summary>
    public static class FarmAnimals
    {
        public const string CowPrefab = "Assets/_Game/Prefabs/Level02/Animals/PF_Cow.prefab";
        public const string SheepPrefab = "Assets/_Game/Prefabs/Level02/Animals/PF_Sheep.prefab";
        private const string AnimFolder = FarmKit.ArtRoot + "/Animations";

        private static readonly Dictionary<string, RuntimeAnimatorController> Controllers = new Dictionary<string, RuntimeAnimatorController>();

        public static void ClearCaches() => Controllers.Clear();

        public static GameObject Spawn(Transform parent, string prefabPath, string name, Vector3 position, float yaw, float scale, float wanderRadius, float walkSpeed)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (asset == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = name;
            foreach (MonoBehaviour mb in go.GetComponentsInChildren<MonoBehaviour>(true))
            {
                string n = mb.GetType().Name;
                if (n.Contains("Absorbable") || n.Contains("Capture") || n.Contains("Immune")) Object.DestroyImmediate(mb);
            }

            foreach (Rigidbody rb in go.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(rb);
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f) * asset.transform.rotation);
            go.transform.localScale = asset.transform.localScale * scale;

            var animator = go.GetComponentInChildren<Animator>(true);
            if (animator != null)
            {
                animator.runtimeAnimatorController = Controller(prefabPath == SheepPrefab, go.transform, animator);
                animator.cullingMode = AnimatorCullingMode.CullCompletely;
                animator.applyRootMotion = false;
            }

            foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
            }

            var wander = go.GetComponent<AnimalWanderer>() ?? go.AddComponent<AnimalWanderer>();
            wander.Configure(wanderRadius, walkSpeed);
            return go;
        }

        private static AnimationClip FindClip(RuntimeAnimatorController controller, string contains)
        {
            foreach (AnimationClip c in controller.animationClips)
            {
                if (c != null && c.name.Contains(contains)) return c;
            }

            return null;
        }

        private static RuntimeAnimatorController Controller(bool sheep, Transform root, Animator animator)
        {
            string key = sheep ? "Farm_Sheep" : "Farm_Cow";
            if (Controllers.TryGetValue(key, out RuntimeAnimatorController cached) && cached != null) return cached;

            RuntimeAnimatorController source = animator.runtimeAnimatorController;
            AnimationClip idle = FindClip(source, "Idle");
            AnimationClip walk = sheep ? null : FindClip(source, "Walk");
            float idleLength = idle != null ? idle.length : 2f;

            AnimationClip graze = FarmWorkers.BuildPoseClip(root, animator, idle, key + "_Graze", 3.2f, false, 0f, (bone, u) => Graze(bone, u, sheep), u => 0f);
            AnimationClip idleClip = idle;
            if (sheep)
            {
                walk = FarmWorkers.BuildPoseClip(root, animator, idle, key + "_Walk", 0.9f, false, 0f, SheepWalk, u => 0f);
                idleClip = FarmWorkers.BuildPoseClip(root, animator, idle, key + "_IdleLook", Mathf.Max(3.6f, idleLength), true, 0f, SheepLook, u => 0f);
            }

            string path = AnimFolder + "/" + key + ".controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller != null) AssetDatabase.DeleteAsset(path);
            controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Graze", AnimatorControllerParameterType.Bool);
            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            AnimatorState sIdle = sm.AddState("Idle");
            sIdle.motion = idleClip;
            AnimatorState sWalk = sm.AddState("Walk");
            sWalk.motion = walk;
            AnimatorState sGraze = sm.AddState("Graze");
            sGraze.motion = graze;
            sm.defaultState = sIdle;

            void Link(AnimatorState from, AnimatorState to, AnimatorConditionMode mode, float threshold, string parameter)
            {
                AnimatorStateTransition tr = from.AddTransition(to);
                tr.hasExitTime = false;
                tr.duration = 0.3f;
                tr.AddCondition(mode, threshold, parameter);
            }

            Link(sIdle, sWalk, AnimatorConditionMode.Greater, 0.5f, "Speed");
            Link(sGraze, sWalk, AnimatorConditionMode.Greater, 0.5f, "Speed");
            Link(sWalk, sIdle, AnimatorConditionMode.Less, 0.5f, "Speed");
            Link(sIdle, sGraze, AnimatorConditionMode.If, 0f, "Graze");
            Link(sGraze, sIdle, AnimatorConditionMode.IfNot, 0f, "Graze");
            EditorUtility.SetDirty(controller);
            Controllers[key] = controller;
            return controller;
        }

        /// <summary>Head down to the grass with a chewing nod; the tail swishes. Root space: +X pitches forward/down.</summary>
        private static Vector3 Graze(string bone, float u, bool sheep)
        {
            float ph = u * Mathf.PI * 2f;
            float chew = Mathf.Sin(ph * 6f) * 3f;
            float step = Mathf.Max(0f, Mathf.Sin(ph)) * 4f; // shuffles forward a little
            switch (bone)
            {
                case "Shoulders": return new Vector3(4f, 0f, 0f);
                case "Neck": return new Vector3((sheep ? 44f : 38f) + chew * 0.3f, 6f * Mathf.Sin(ph * 0.5f), 0f);
                case "Head": return new Vector3((sheep ? 18f : 22f) + chew, 0f, 0f);
                case "FrontUpLeg.L": return new Vector3(-step, 0f, 0f);
                case "Tail1": return new Vector3(0f, 18f * Mathf.Sin(ph * 2f), 0f);
                case "Tail2": return new Vector3(0f, 14f * Mathf.Sin(ph * 2f - 0.6f), 0f);
                case "Tail3": return new Vector3(0f, 10f * Mathf.Sin(ph * 2f - 1.2f), 0f);
            }

            return Vector3.zero;
        }

        /// <summary>Generated sheep walk: diagonal pairs swing together, lower legs fold on the forward swing.</summary>
        private static Vector3 SheepWalk(string bone, float u)
        {
            float s = Mathf.Sin(u * Mathf.PI * 2f);
            float fold = Mathf.Max(0f, Mathf.Sin(u * Mathf.PI * 2f + Mathf.PI * 0.5f));
            float foldB = Mathf.Max(0f, Mathf.Sin(u * Mathf.PI * 2f - Mathf.PI * 0.5f));
            switch (bone)
            {
                case "FrontUpLeg.L":
                case "BackUpLeg.R": return new Vector3(-20f * s, 0f, 0f);
                case "FrontUpLeg.R":
                case "BackUpLeg.L": return new Vector3(20f * s, 0f, 0f);
                case "FrontLowLeg.L":
                case "BackLowLeg.R": return new Vector3(18f * fold, 0f, 0f);
                case "FrontLowLeg.R":
                case "BackLowLeg.L": return new Vector3(18f * foldB, 0f, 0f);
                case "Torso": return new Vector3(0f, 0f, 3f * s);
                case "Head": return new Vector3(4f * Mathf.Sin(u * Mathf.PI * 4f), 0f, 0f);
            }

            return Vector3.zero;
        }

        private static Vector3 SheepLook(string bone, float u)
        {
            float turn = Mathf.Sin(u * Mathf.PI * 2f) * 30f;
            switch (bone)
            {
                case "Neck": return new Vector3(0f, turn * 0.6f, 0f);
                case "Head": return new Vector3(0f, turn * 0.5f, 0f);
            }

            return Vector3.zero;
        }
    }
}
