using System.Collections.Generic;
using AlienDefense.EditorTools.TowerModels;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;
using static AlienDefense.EditorTools.Level02Farm.FarmKit;

namespace AlienDefense.EditorTools.Level02Farm
{
    /// <summary>Ambient zombie farm workers for the Level 02 farm world. Each worker is ONLY the skinned model of an
    /// existing zombie enemy (low-poly Model under VisualRoot) - every gameplay component (EnemyController, health,
    /// colliders, rigidbody, health bars) is left behind, the layer is Default, so towers, waves, minimap and the UFO
    /// beam never see them. Their work loops are generated from the zombie's own walk clip: a stance taken from the
    /// walk, then root-space bone offsets (the boss idle technique) for hoeing, pouring feed, picking crops,
    /// wrenching an engine, carrying hay and patrolling. One AnimatorController per (model, activity), Animator
    /// culling = CullCompletely, so nothing animates off screen.</summary>
    public static class FarmWorkers
    {
        public enum Activity { Hoe, Feed, Harvest, Repair, CarryWalk, PatrolWalk, Scatter, Inspect, FeedFish }

        public const string FarmerPrefab = "Assets/_Game/Prefabs/Enemies/Enemy_Shield.prefab";   // straw hat + overalls
        public const string MechanicPrefab = "Assets/_Game/Prefabs/Enemies/Enemy_Armored.prefab"; // hard hat worker
        public const string DenimPrefab = "Assets/_Game/Prefabs/Enemies/Enemy_Runner.prefab";     // denim jacket

        private const string AnimFolder = ArtRoot + "/Animations";

        public static readonly List<string> Report = new List<string>();

        public sealed class Worker
        {
            public GameObject Root;
            public Animator Animator;
            public Renderer Renderer;
        }

        public static bool IsWalking(Activity a) => a == Activity.CarryWalk || a == Activity.PatrolWalk;

        public static Worker Create(Transform parent, string name, string enemyPrefab, Activity activity)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(enemyPrefab);
            if (asset == null)
            {
                Report.Add("worker " + name + ": prefab missing " + enemyPrefab);
                return null;
            }

            var clone = (GameObject)Object.Instantiate(asset);
            Transform model = clone.transform.Find("VisualRoot/Model");
            if (model == null)
            {
                Object.DestroyImmediate(clone);
                Report.Add("worker " + name + ": VisualRoot/Model not found");
                return null;
            }

            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            model.SetParent(root.transform, false);
            model.name = "Model";
            Object.DestroyImmediate(clone); // gameplay components, colliders, health bars all go with it

            foreach (Transform t in model.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 0;
            foreach (Collider c in model.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.updateWhenOffscreen = false;
                r.lightProbeUsage = LightProbeUsage.BlendProbes;
            }

            var animator = model.GetComponent<Animator>();
            AnimationClip walk = FirstClip(animator.runtimeAnimatorController);
            if (walk == null)
            {
                Report.Add("worker " + name + ": no walk clip");
                return null;
            }

            string variant = System.IO.Path.GetFileNameWithoutExtension(enemyPrefab).Replace("Enemy_", "");
            string key = "Farm_Zombie_" + variant + "_" + activity;
            AnimationClip clip = BuildClip(root.transform, animator, walk, activity, key, out float referenceTime);
            animator.runtimeAnimatorController = Controller(key, clip, IsWalking(activity) ? "Walking" : "Work");
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullCompletely;

            AttachProps(root.transform, animator, clip, activity, referenceTime);
            clip.SampleAnimation(animator.gameObject, 0f);
            return new Worker { Root = root, Animator = animator, Renderer = model.GetComponentInChildren<SkinnedMeshRenderer>() };
        }

        private static AnimationClip FirstClip(RuntimeAnimatorController controller)
        {
            if (controller == null) return null;
            foreach (AnimationClip c in controller.animationClips)
            {
                if (c != null && c.name.ToLowerInvariant().Contains("walk")) return c;
            }

            return controller.animationClips.Length > 0 ? controller.animationClips[0] : null;
        }

        // ------------------------------------------------------------------ clip generation

        private static float Length(Activity a, AnimationClip walk)
        {
            switch (a)
            {
                case Activity.Hoe: return 1.7f;
                case Activity.Feed: return 2.6f;
                case Activity.Harvest: return 2.0f;
                case Activity.Repair: return 2.2f;
                case Activity.Scatter: return 2.2f;
                case Activity.Inspect: return 4.0f;
                case Activity.FeedFish: return 2.4f;
                default: return walk.length;
            }
        }

        private static AnimationClip BuildClip(Transform root, Animator animator, AnimationClip walk, Activity act, string key, out float referenceTime)
        {
            bool walking = IsWalking(act);
            float length = Length(act, walk);
            float stance = walking ? 0f : FindStance(root, animator, walk);
            AnimationClip clip = BuildPoseClip(root, animator, walk, key, length, walking, stance, (bone, u) => Offset(act, bone, u), u => HipsDrop(act, u));
            referenceTime = ReferenceU(act) * length;
            return clip;
        }

        /// <summary>Generic "pose from a base clip + root-space bone offsets" clip (used by the zombie workers and
        /// by the farm animals' graze / walk clips). followBase = play the base clip along (walks), otherwise hold the
        /// base pose sampled at <paramref name="stance"/>. Offsets are degrees in model-root space per bone name.</summary>
        public static AnimationClip BuildPoseClip(Transform root, Animator animator, AnimationClip walk, string key, float length, bool walking, float stance,
            System.Func<string, float, Vector3> offset, System.Func<float, float> hipsDrop)
        {
            int keys = Mathf.Max(8, Mathf.RoundToInt(length * 24f)) + 1;
            Transform[] all = animator.GetComponentsInChildren<Transform>(true);
            var snapPos = new Vector3[all.Length];
            var snapRot = new Quaternion[all.Length];
            for (int i = 0; i < all.Length; i++)
            {
                snapPos[i] = all[i].localPosition;
                snapRot[i] = all[i].localRotation;
            }

            walk.SampleAnimation(animator.gameObject, stance);
            var worldRot = new Dictionary<string, Quaternion>();
            foreach (Transform t in all) worldRot[Bone(t.name)] = Quaternion.Inverse(root.rotation) * t.rotation;
            for (int i = 0; i < all.Length; i++)
            {
                all[i].localPosition = snapPos[i];
                all[i].localRotation = snapRot[i];
            }

            var clip = new AnimationClip { name = key, frameRate = 30f };
            var rotationPaths = new HashSet<string>();
            foreach (EditorCurveBinding b in AnimationUtility.GetCurveBindings(walk))
            {
                if (b.propertyName.StartsWith("m_LocalRotation"))
                {
                    rotationPaths.Add(b.path);
                    continue;
                }

                AnimationCurve source = AnimationUtility.GetEditorCurve(walk, b);
                bool hips = Bone(b.path).EndsWith("Hips") && b.path.IndexOf('/') < 0;
                var curve = new AnimationCurve();
                for (int k = 0; k < keys; k++)
                {
                    float t = k * length / (keys - 1);
                    float u = t / length;
                    float v;
                    if (hips && (b.propertyName == "m_LocalPosition.z" || b.propertyName == "m_LocalPosition.x"))
                    {
                        // in place: the farm scripts own the position (walk travel in the hips would make the body
                        // stride ahead of its root and snap back each cycle)
                        v = walking && b.propertyName == "m_LocalPosition.x" ? source.Evaluate(Mathf.Repeat(t, walk.length)) : source.Evaluate(0f);
                    }
                    else
                    {
                        v = source.Evaluate(walking ? Mathf.Repeat(t, walk.length) : stance);
                    }

                    if (hips && b.propertyName == "m_LocalPosition.y")
                    {
                        v += Mathf.Abs(v) * hipsDrop(u);
                    }

                    curve.AddKey(t, v);
                }

                AnimationUtility.SetEditorCurve(clip, b, curve);
            }

            foreach (string path in rotationPaths)
            {
                string bone = Bone(path);
                Quaternion w = worldRot.TryGetValue(bone, out Quaternion found) ? found : Quaternion.identity;
                AnimationCurve sx = Curve(walk, path, "x"), sy = Curve(walk, path, "y"), sz = Curve(walk, path, "z"), sw = Curve(walk, path, "w");
                var cx = new AnimationCurve();
                var cy = new AnimationCurve();
                var cz = new AnimationCurve();
                var cw = new AnimationCurve();
                Quaternion previous = Quaternion.identity;
                for (int k = 0; k < keys; k++)
                {
                    float t = k * length / (keys - 1);
                    float tw = walking ? Mathf.Repeat(t, walk.length) : stance;
                    var q0 = new Quaternion(Ev(sx, tw, 0f), Ev(sy, tw, 0f), Ev(sz, tw, 0f), Ev(sw, tw, 1f));
                    q0 = Normalize(q0);
                    Quaternion local = Quaternion.Inverse(w) * Quaternion.Euler(offset(bone, t / length)) * w;
                    Quaternion q = q0 * local;
                    if (k > 0 && Quaternion.Dot(previous, q) < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                    previous = q;
                    cx.AddKey(t, q.x);
                    cy.AddKey(t, q.y);
                    cz.AddKey(t, q.z);
                    cw.AddKey(t, q.w);
                }

                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalRotation.x"), cx);
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalRotation.y"), cy);
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalRotation.z"), cz);
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalRotation.w"), cw);
            }

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            EnsureFolder(AnimFolder);
            string clipPath = AnimFolder + "/" + key + ".anim";
            var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(clip, clipPath);
                existing = clip;
            }
            else
            {
                EditorUtility.CopySerialized(clip, existing);
                Object.DestroyImmediate(clip);
            }

            Report.Add("clip " + key + ": " + length.ToString("0.0") + " s, " + rotationPaths.Count + " bones, stance t=" + stance.ToString("0.00"));
            return existing;
        }

        private static string Bone(string pathOrName)
        {
            string n = pathOrName.Substring(pathOrName.LastIndexOf('/') + 1);
            int colon = n.LastIndexOf(':');
            return colon >= 0 ? n.Substring(colon + 1) : n;
        }

        private static AnimationCurve Curve(AnimationClip clip, string path, string axis) =>
            AnimationUtility.GetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalRotation." + axis));

        private static float Ev(AnimationCurve c, float t, float fallback) => c != null ? c.Evaluate(t) : fallback;

        private static Quaternion Normalize(Quaternion q)
        {
            float m = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
            return m > 1e-6f ? new Quaternion(q.x / m, q.y / m, q.z / m, q.w / m) : Quaternion.identity;
        }

        /// <summary>Walk time with both feet nearest the ground (double support) and not too far apart: a planted
        /// working stance.</summary>
        private static float FindStance(Transform root, Animator animator, AnimationClip walk)
        {
            Transform lf = null, rf = null;
            foreach (Transform t in animator.GetComponentsInChildren<Transform>(true))
            {
                if (Bone(t.name) == "LeftFoot") lf = t;
                else if (Bone(t.name) == "RightFoot") rf = t;
            }

            if (lf == null || rf == null) return 0f;
            float best = 0f, bestCost = float.MaxValue;
            for (int i = 0; i < 32; i++)
            {
                float t = walk.length * i / 32f;
                walk.SampleAnimation(animator.gameObject, t);
                Vector3 l = root.InverseTransformPoint(lf.position), r = root.InverseTransformPoint(rf.position);
                float cost = Mathf.Max(l.y, r.y) * 3f + Mathf.Abs(l.z - r.z) * 0.6f;
                if (cost < bestCost)
                {
                    bestCost = cost;
                    best = t;
                }
            }

            return best;
        }

        private static float Smooth(float a, float b, float u) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, u));

        /// <summary>Hoe stroke curve: arms raise slowly, chop down fast, pull back, settle.</summary>
        private static float HoeLift(float u)
        {
            if (u < 0.45f) return Mathf.Lerp(0f, 1f, Smooth(0f, 0.45f, u));
            if (u < 0.56f) return Mathf.Lerp(1f, -0.12f, Mathf.InverseLerp(0.45f, 0.56f, u));
            if (u < 0.8f) return Mathf.Lerp(-0.12f, -0.05f, Smooth(0.56f, 0.8f, u));
            return Mathf.Lerp(-0.05f, 0f, Smooth(0.8f, 1f, u));
        }

        private static float Bump(float a, float b, float u) => Mathf.Sin(Mathf.Clamp01(Mathf.InverseLerp(a, b, u)) * Mathf.PI);

        private static float HipsDrop(Activity act, float u)
        {
            switch (act)
            {
                case Activity.Hoe: return -0.025f * Bump(0.5f, 0.85f, u);
                case Activity.Harvest: return -0.03f + 0.008f * Mathf.Sin(u * Mathf.PI * 4f);
                case Activity.Feed: return -0.015f * Bump(0.25f, 0.8f, u);
                case Activity.Repair: return -0.02f;
                case Activity.Scatter: return -0.01f * Bump(0.3f, 0.7f, u);
                case Activity.FeedFish: return -0.015f * Bump(0.35f, 0.7f, u);
                default: return 0f;
            }
        }

        private static float ReferenceU(Activity act)
        {
            switch (act)
            {
                case Activity.Hoe: return 0.6f;  // blade in the soil
                default: return 0f;
            }
        }

        /// <summary>Per-bone offsets in MODEL-ROOT space (degrees): X = pitch (positive bows forward; on an arm,
        /// negative raises it forward), Y = yaw (on a raised right arm, negative swings it inward), Z = roll.
        /// Applied on top of the stance (or the walk for the walking activities).</summary>
        public static Vector3 Offset(Activity act, string bone, float u)
        {
            float ph = u * Mathf.PI * 2f;
            switch (act)
            {
                case Activity.Hoe:
                {
                    float lift = HoeLift(u); // 0 = hoe down in front, 1 = raised overhead
                    float bow = 16f - 22f * lift;
                    switch (bone)
                    {
                        case "Spine": return new Vector3(bow * 0.45f, 0f, 0f);
                        case "Spine1": return new Vector3(bow * 0.3f, 0f, 0f);
                        case "Spine2": return new Vector3(bow * 0.25f, 0f, 0f);
                        case "Neck": return new Vector3(-bow * 0.2f + 4f, 0f, 0f);
                        case "Head": return new Vector3(8f - 6f * lift, 0f, 0f);
                        case "RightArm": return new Vector3(-(48f + 92f * lift), -22f, 0f);
                        case "LeftArm": return new Vector3(-(52f + 92f * lift), 26f, 0f);
                        case "RightForeArm": return new Vector3(-18f - 20f * lift, 0f, 0f);
                        case "LeftForeArm": return new Vector3(-24f - 20f * lift, 0f, 0f);
                    }

                    break;
                }

                case Activity.Feed:
                {
                    float pour = Bump(0.28f, 0.78f, u);
                    float breath = Mathf.Sin(ph * 2f);
                    switch (bone)
                    {
                        case "Spine": return new Vector3(6f + 12f * pour + breath, 0f, 0f);
                        case "Spine1": return new Vector3(4f + 8f * pour, 0f, 0f);
                        case "Spine2": return new Vector3(2f + 6f * pour, 0f, 0f);
                        case "Head": return new Vector3(10f + 6f * pour, 4f * Mathf.Sin(ph), 0f);
                        case "RightArm": return new Vector3(-(38f + 40f * pour), -24f, 0f);
                        case "LeftArm": return new Vector3(-(44f + 38f * pour), 30f, 0f);
                        case "RightForeArm": return new Vector3(-28f + 10f * pour, 0f, 0f);
                        case "LeftForeArm": return new Vector3(-34f + 10f * pour, 0f, 0f);
                        case "RightHand": return new Vector3(35f * pour, 0f, 0f); // tip the bucket
                    }

                    break;
                }

                case Activity.Harvest:
                {
                    float l = Mathf.Max(0f, Mathf.Sin(ph * 2f)), r = Mathf.Max(0f, Mathf.Sin(ph * 2f + Mathf.PI));
                    switch (bone)
                    {
                        case "Spine": return new Vector3(26f + 2f * Mathf.Sin(ph * 2f), 0f, 0f);
                        case "Spine1": return new Vector3(14f, 0f, 0f);
                        case "Spine2": return new Vector3(8f, 4f * Mathf.Sin(ph * 2f), 0f);
                        case "Neck": return new Vector3(-12f, 0f, 0f);
                        case "Head": return new Vector3(-6f, 6f * Mathf.Sin(ph * 2f), 0f);
                        case "LeftArm": return new Vector3(-(22f + 40f * l), 14f, 0f);
                        case "RightArm": return new Vector3(-(22f + 40f * r), -14f, 0f);
                        case "LeftForeArm": return new Vector3(-10f - 25f * l, 0f, 0f);
                        case "RightForeArm": return new Vector3(-10f - 25f * r, 0f, 0f);
                    }

                    break;
                }

                case Activity.Repair:
                {
                    float crank = Mathf.Sin(ph * 4f);
                    switch (bone)
                    {
                        case "Spine": return new Vector3(18f, 0f, 0f);
                        case "Spine1": return new Vector3(10f, 0f, 0f);
                        case "Spine2": return new Vector3(6f, 0f, 0f);
                        case "Head": return new Vector3(10f + 4f * Mathf.Sin(ph), 5f * Mathf.Sin(ph * 0.5f), 0f);
                        case "LeftArm": return new Vector3(-62f, 22f, 0f);
                        case "LeftForeArm": return new Vector3(-20f, 0f, 0f);
                        case "RightArm": return new Vector3(-66f - 8f * crank, -18f, 0f);
                        case "RightForeArm": return new Vector3(-26f, 0f, 22f * crank);
                    }

                    break;
                }

                case Activity.CarryWalk:
                    switch (bone)
                    {
                        case "Spine": return new Vector3(-4f, 0f, 0f);
                        case "LeftArm": return new Vector3(-58f, 32f, 0f);
                        case "RightArm": return new Vector3(-58f, -32f, 0f);
                        case "LeftForeArm": return new Vector3(-40f, 0f, 0f);
                        case "RightForeArm": return new Vector3(-40f, 0f, 0f);
                    }

                    break;

                case Activity.PatrolWalk:
                    switch (bone)
                    {
                        case "RightArm": return new Vector3(-30f, -10f, 0f);
                        case "RightForeArm": return new Vector3(-75f, 0f, 0f);
                        case "Head": return new Vector3(0f, 14f * Mathf.Sin(ph * 0.5f), 0f); // looks around
                    }

                    break;

                case Activity.Scatter:
                case Activity.FeedFish:
                {
                    // left arm holds the bucket at the hip; the right hand dips in (u 0.1-0.3), then throws in a wide
                    // sideways arc (chickens) or forward and down (fish)
                    bool fish = act == Activity.FeedFish;
                    float scoop = Bump(0.08f, 0.32f, u);
                    float throwArc = Bump(0.36f, 0.62f, u);
                    float twist = Mathf.Sin(ph) * (fish ? 4f : 10f);
                    switch (bone)
                    {
                        case "Spine": return new Vector3(6f + 10f * scoop + (fish ? 8f : 4f) * throwArc, twist, 0f);
                        case "Spine1": return new Vector3(4f + 4f * scoop, twist * 0.6f, 0f);
                        case "Head": return new Vector3(8f + (fish ? 10f : 4f), -twist * 0.8f, 0f);
                        case "LeftArm": return new Vector3(-28f, 24f, 0f);
                        case "LeftForeArm": return new Vector3(-55f, 0f, 0f);
                        case "RightArm":
                            return fish
                                ? new Vector3(-(25f + 25f * scoop + 70f * throwArc), -30f + 10f * throwArc, 0f)
                                : new Vector3(-(25f + 25f * scoop + 45f * throwArc), -35f + 75f * throwArc, 0f);
                        case "RightForeArm": return new Vector3(-30f - 20f * scoop + 25f * throwArc, 0f, 0f);
                    }

                    break;
                }

                case Activity.Inspect:
                {
                    // leans on the fence rail, looks along the pen, now and then straightens up and scratches the head
                    float scratch = Bump(0.62f, 0.86f, u);
                    float look = Mathf.Sin(ph) * 28f;
                    switch (bone)
                    {
                        case "Spine": return new Vector3(14f - 10f * scratch, 0f, 0f);
                        case "Spine1": return new Vector3(6f, 0f, 0f);
                        case "Neck": return new Vector3(-4f, look * 0.3f, 0f);
                        case "Head": return new Vector3(6f, look * (1f - scratch), 0f);
                        case "LeftArm": return new Vector3(-42f, 20f, 0f);
                        case "LeftForeArm": return new Vector3(-25f, 0f, 0f);
                        case "RightArm": return new Vector3(-42f - 95f * scratch, -20f + 10f * scratch, 0f);
                        case "RightForeArm": return new Vector3(-25f - 70f * scratch, 0f, 0f);
                    }

                    break;
                }
            }

            return Vector3.zero;
        }

        private static AnimatorController Controller(string key, AnimationClip clip, string stateName)
        {
            string path = AnimFolder + "/" + key + ".controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            foreach (ChildAnimatorState s in sm.states)
            {
                if (s.state.name != stateName) sm.RemoveState(s.state);
            }

            AnimatorState state = null;
            foreach (ChildAnimatorState s in sm.states)
            {
                if (s.state.name == stateName) state = s.state;
            }

            if (state == null) state = sm.AddState(stateName);
            state.motion = clip;
            state.writeDefaultValues = true;
            sm.defaultState = state;
            EditorUtility.SetDirty(controller);
            return controller;
        }

        // ------------------------------------------------------------------ hand props

        private static Transform FindBone(Animator animator, string bone)
        {
            foreach (Transform t in animator.GetComponentsInChildren<Transform>(true))
            {
                if (Bone(t.name) == bone) return t;
            }

            return null;
        }

        /// <summary>Props are placed at the clip's reference pose (in root space), then parented to a bone keeping
        /// that world pose, so they follow the hands through the loop.</summary>
        private static void AttachProps(Transform root, Animator animator, AnimationClip clip, Activity act, float referenceTime)
        {
            clip.SampleAnimation(animator.gameObject, referenceTime);
            Transform rightHand = FindBone(animator, "RightHand");
            Transform leftHand = FindBone(animator, "LeftHand");
            Transform chest = FindBone(animator, "Spine2") ?? FindBone(animator, "Spine1") ?? FindBone(animator, "Spine");
            Vector3 grip = rightHand != null && leftHand != null ? (rightHand.position + leftHand.position) * 0.5f : root.position + root.up;
            switch (act)
            {
                case Activity.Hoe:
                {
                    Vector3 dir = root.TransformDirection(new Vector3(0f, -0.72f, 0.69f).normalized);
                    Prop("Hoe", HoeMesh(), rightHand, rightHand.position, Quaternion.LookRotation(dir, root.up));
                    break;
                }

                case Activity.Feed:
                    Prop("Bucket", BucketMesh(), rightHand, grip + root.forward * 0.05f, root.rotation);
                    break;
                case Activity.Scatter:
                case Activity.FeedFish:
                    if (leftHand != null) Prop("Bucket", BucketMesh(), leftHand, leftHand.position + root.forward * 0.04f, root.rotation);
                    break;
                case Activity.Repair:
                    Prop("Wrench", WrenchMesh(), rightHand, rightHand.position, Quaternion.LookRotation(root.forward, root.up));
                    break;
                case Activity.CarryWalk:
                    if (chest != null)
                    {
                        Vector3 front = root.position + root.up * (chest.position - root.position).y * 0.97f + root.forward * 0.42f;
                        Prop("HayBale", HayBaleMesh(), chest, front, root.rotation * Quaternion.Euler(0f, 90f, 0f));
                    }

                    break;
                case Activity.PatrolWalk:
                    if (chest != null)
                    {
                        // shouldered: leans back over the right shoulder, tines up behind the head
                        Vector3 at = chest.position + root.right * 0.3f + root.forward * 0.05f;
                        Prop("Pitchfork", PitchforkMesh(), chest, at, root.rotation * Quaternion.Euler(-38f, 0f, -14f));
                    }

                    break;
            }
        }

        private static void Prop(string name, Mesh mesh, Transform bone, Vector3 worldPos, Quaternion worldRot)
        {
            if (bone == null) return;
            GameObject go = Part(name, bone, mesh, Vector3.zero, Quaternion.identity);
            go.transform.SetPositionAndRotation(worldPos, worldRot);
            // the bone chain carries the model's 1.8 scale: keep the prop at real-world size
            Vector3 s = bone.lossyScale;
            go.transform.localScale = new Vector3(1f / Mathf.Max(0.001f, s.x), 1f / Mathf.Max(0.001f, s.y), 1f / Mathf.Max(0.001f, s.z));
        }

        private static Mesh HoeMesh() => FarmModels.MeshCache("Farm_Prop_Hoe", () =>
        {
            var pm = new ProcMesh();
            using (pm.At(new Vector3(0f, 0f, -0.45f), new Vector3(90f, 0f, 0f))) pm.Cylinder(C(Wood), 0.025f, 0.022f, 1.62f, 6);
            using (pm.At(new Vector3(0f, -0.1f, 1.14f), new Vector3(-15f, 0f, 0f))) pm.Box(C(Metal), new Vector3(0.26f, 0.22f, 0.025f));
            using (pm.At(new Vector3(0f, 0.0f, 1.14f))) pm.Box(C(Rust), new Vector3(0.06f, 0.08f, 0.06f));
            return pm;
        });

        private static Mesh BucketMesh() => FarmModels.MeshCache("Farm_Prop_Bucket", () =>
        {
            var pm = new ProcMesh();
            using (pm.At(new Vector3(0f, -0.42f, 0f))) pm.Cylinder(C(Metal), 0.15f, 0.19f, 0.3f, 10, true, true, false);
            using (pm.At(new Vector3(0f, -0.15f, 0f))) pm.Cylinder(C(Straw), 0.175f, 0.175f, 0.02f, 10);
            using (pm.At(new Vector3(0f, -0.12f, 0f), new Vector3(0f, 0f, 90f), new Vector3(1f, 1f, 1f))) pm.Torus(C(MetalDark), 0.19f, 0.012f, 12, 4);
            return pm;
        });

        private static Mesh WrenchMesh() => FarmModels.MeshCache("Farm_Prop_Wrench", () =>
        {
            var pm = new ProcMesh();
            using (pm.At(new Vector3(0f, 0f, 0.12f))) pm.Box(C(Metal), new Vector3(0.04f, 0.02f, 0.34f));
            using (pm.At(new Vector3(0f, 0f, 0.31f))) pm.Box(C(Metal), new Vector3(0.1f, 0.025f, 0.06f));
            using (pm.At(new Vector3(0f, 0f, -0.02f))) pm.Box(C(BarnRed), new Vector3(0.05f, 0.03f, 0.12f));
            return pm;
        });

        private static Mesh HayBaleMesh() => FarmModels.MeshCache("Farm_Prop_HayBaleCarry", () =>
        {
            var pm = new ProcMesh();
            using (pm.At(Vector3.zero, Vector3.zero, new Vector3(0.75f, 0.75f, 0.75f))) FarmModels.HayBale(pm, Vector3.zero, 0f);
            return pm;
        });

        private static Mesh PitchforkMesh() => FarmModels.MeshCache("Farm_Prop_Pitchfork", () =>
        {
            var pm = new ProcMesh();
            using (pm.At(new Vector3(0f, -0.9f, 0f))) pm.Cylinder(C(Wood), 0.025f, 0.022f, 1.75f, 6);
            using (pm.At(new Vector3(0f, 0.86f, 0f))) pm.Box(C(MetalDark), new Vector3(0.3f, 0.04f, 0.03f));
            for (int k = 0; k < 4; k++)
            {
                using (pm.At(new Vector3(-0.13f + k * 0.087f, 0.86f, 0f))) pm.Cylinder(C(Metal), 0.012f, 0.004f, 0.36f, 4);
            }

            return pm;
        });
    }
}
