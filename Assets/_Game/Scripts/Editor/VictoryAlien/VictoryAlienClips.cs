using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace AlienDefense.EditorTools.VictoryAlien
{
    /// <summary>The victory alien's four clips (60 samples, every bone keyed on its own) and AC_VictoryAlien. Poses are authored as
    /// body language - arm lift, forearm lean, shrug, squash... - relative to the rig's rest pose, with each bone starting a few frames
    /// after the one that drives it (follow-through) and the right arm slightly behind the left. Re-running the builder rewrites the
    /// clips in place (same GUIDs); curves hand-tuned in the Animation window are lost then.</summary>
    internal static class VictoryAlienClips
    {
        public const string Dir = "Assets/_Game/Animations/UI/VictoryAlien";
        public const string ControllerPath = Dir + "/AC_VictoryAlien.controller";

        /// <summary>Degrees unless noted. Lift: upper arm up. Lean: forearm away from the head. Curl: fist outward. Shrug: shoulder up.
        /// Y / Sway / Stretch: layout pixels (the chest moves along the spine, so the suit stretches and the head does not).</summary>
        private struct Key
        {
            public float T, Y, Sway, Spine, Chest, Stretch, Neck, Head, Shrug, Lift, Lean, Curl;
            public float LiftR, LeanR; // extra on the right arm: breaks the mirror symmetry
        }

        // seconds each bone trails the body
        private const float LagHead = 0.035f, LagArm = 0.02f, LagFore = 0.05f, LagHand = 0.085f, LagRight = 0.035f;

        // ------------------------------------------------------------------ poses

        private static Key[] Enter() => new[]
        {
            new Key { T = 0f, Y = -460f, Stretch = -5f, Lift = -14f, Lean = -12f, Curl = -10f, Head = 5f, Shrug = -3f },
            new Key { T = 0.15f, Y = -165f, Stretch = 4f, Lift = -18f, Lean = -14f, Curl = -12f, Head = 4f, Spine = 1.5f },             // the head pops up...
            new Key { T = 0.23f, Y = -195f, Stretch = -8f, Lift = -22f, Lean = -10f, Curl = -4f, Head = 2f, Spine = 1f, Shrug = -4f }, // ...ducks (anticipation)...
            new Key { T = 0.40f, Y = 20f, Stretch = 9f, Lift = 20f, Lean = 3f, Curl = 8f, Head = -3f, Shrug = 5f },                     // ...springs out, overshoots
            new Key { T = 0.5f },
        };

        private static Key[] Celebration() => new[]
        {
            new Key { T = 0f },
            new Key { T = 0.14f, Y = -12f, Stretch = -8f, Lift = -14f, Lean = -6f, Curl = -12f, Shrug = -3f, Head = 2f, Neck = 1f },
            new Key { T = 0.36f, Y = 16f, Stretch = 9f, Lift = 70f, Lean = -4f, Curl = 8f, Shrug = 9f, Head = -5f, Spine = 1.5f, LiftR = -4f, LeanR = 14f },
            new Key { T = 0.60f, Y = -8f, Stretch = -6f, Lift = 4f, Lean = -4f, Curl = -10f, Shrug = -2f, Head = 1f, Sway = 1f, LeanR = 2f },
            new Key { T = 0.84f, Y = 13f, Stretch = 7f, Lift = 60f, Lean = 2f, Curl = 8f, Shrug = 8f, Head = 5f, Spine = -2f, Sway = 3f, LiftR = 6f, LeanR = -4f },
            new Key { T = 1.06f, Y = -7f, Stretch = -5f, Lift = 4f, Lean = -3f, Curl = -9f, Shrug = -2f, Head = 1f, Sway = -1f },
            new Key { T = 1.30f, Y = 18f, Stretch = 9f, Lift = 74f, Lean = -2f, Curl = 9f, Shrug = 10f, Head = -2f, Spine = 0.5f, LiftR = -3f, LeanR = 8f },
            new Key { T = 1.56f, Y = -4f, Stretch = -3f, Lift = -5f, Lean = -2f, Curl = -6f, Shrug = -1f, Head = 1.5f },
            IdleAt(0f, 1.8f),
        };

        private static Key[] SpecialCheer() => new[]
        {
            IdleAt(0f, 0f),
            new Key { T = 0.18f, Y = -13f, Stretch = -8f, Lift = -16f, Lean = -7f, Curl = -12f, Shrug = -3f, Head = 3f, LiftR = -3f },
            new Key { T = 0.42f, Y = 18f, Stretch = 9f, Lift = 74f, Lean = -3f, Curl = 9f, Shrug = 10f, Head = -6f, Spine = 1.5f, LiftR = -8f, LeanR = 15f },
            new Key { T = 0.62f, Y = 9f, Stretch = 5f, Lift = 50f, Lean = 0f, Curl = -4f, Shrug = 6f, Head = -2f, LiftR = 8f },
            new Key { T = 0.82f, Y = 15f, Stretch = 7f, Lift = 70f, Lean = 2f, Curl = 9f, Shrug = 9f, Head = 5f, Spine = -1f, LeanR = -4f },
            new Key { T = 1.10f, Y = -5f, Stretch = -4f, Lift = -6f, Lean = -2f, Curl = -7f, Shrug = -1f, Head = 2f },
            IdleAt(0f, 1.4f),
        };

        private const float IdleLength = 4f;

        /// <summary>Happy idle: everything is a whole number of cycles in 4 s, so the loop has no seam. Two breaths, one slow head tilt; arms,
        /// forearms and fists trail the breath.</summary>
        private static Key IdleAt(float t, float keyTime)
        {
            float Cycle(float perLoop, float phase) => Mathf.Sin((t / IdleLength * perLoop - phase) * 2f * Mathf.PI);
            return new Key
            {
                T = keyTime,
                Y = 2.2f * Cycle(2f, 0.02f), Sway = 2.2f * Cycle(1f, 0.1f), Stretch = 2.6f * Cycle(2f, 0f),
                Spine = 0.9f * Cycle(1f, 0.05f), Chest = 0.8f * Cycle(1f, 0.12f), Neck = 0.8f * Cycle(1f, 0.16f),
                Head = 2.6f * Cycle(1f, 0.2f) + 0.5f * Cycle(2f, 0.3f),
                Shrug = 1.8f * Cycle(2f, 0.06f), Lift = 6f * Cycle(2f, 0.12f), Lean = 2.4f * Cycle(1f, 0.3f) + 1.4f * Cycle(2f, 0.22f), Curl = 4.5f * Cycle(2f, 0.28f),
                LiftR = 2f * Cycle(2f, 0.36f), LeanR = 1.8f * Cycle(1f, 0.62f),
            };
        }

        // ------------------------------------------------------------------ pose -> bone channels

        private static float RestAngle(string bone) => Mathf.Repeat(VictoryAlienRigBuilder.Local(VictoryAlienRigBuilder.B(bone)).A + 180f, 360f) - 180f;
        private static Vector2 RestPosition(string bone) => VictoryAlienRigBuilder.Local(VictoryAlienRigBuilder.B(bone)).P;

        /// <summary>Bone, channel, trailing time and value for every animated bone.</summary>
        private static IEnumerable<(string bone, string property, float lag, Func<Key, float> value)> Channels()
        {
            yield return ("Root", "x", 0f, k => VictoryAlienRigBuilder.ToUnits(RestPosition("Root").x + k.Sway));
            yield return ("Root", "y", 0f, k => VictoryAlienRigBuilder.ToUnits(RestPosition("Root").y + k.Y));
            yield return ("Spine", "z", 0f, k => RestAngle("Spine") + k.Spine);
            yield return ("Chest", "x", 0.01f, k => VictoryAlienRigBuilder.ToUnits(RestPosition("Chest").x + k.Stretch)); // along the spine
            yield return ("Chest", "z", 0.01f, k => RestAngle("Chest") + k.Chest);
            yield return ("Neck", "z", 0.02f, k => RestAngle("Neck") + k.Neck);
            yield return ("Head", "z", LagHead, k => RestAngle("Head") + k.Head);
            foreach (bool left in new[] { true, false })
            {
                string s = left ? "_L" : "_R";
                float sign = left ? -1f : 1f, late = left ? 0f : LagRight;
                float Lift(Key k) => k.Lift + (left ? 0f : k.LiftR);
                float Lean(Key k) => k.Lean + (left ? 0f : k.LeanR);
                yield return ("Shoulder" + s, "z", late, k => RestAngle("Shoulder" + s) + sign * k.Shrug);
                yield return ("UpperArm" + s, "z", late + LagArm, k => RestAngle("UpperArm" + s) + sign * (Lift(k) - k.Shrug));
                // the forearm keeps pointing up while the upper arm swings under it
                yield return ("Forearm" + s, "z", late + LagFore, k => RestAngle("Forearm" + s) - sign * (Lift(k) + Lean(k)));
                yield return ("Hand" + s, "z", late + LagHand, k => RestAngle("Hand" + s) - sign * (k.Curl - 12f)); // the fists sit upright on the leaning forearms, as in the mascot picture
            }
        }

        // ------------------------------------------------------------------ clips

        private static AnimationCurve LoopCurve(Func<Key, float> value)
        {
            const int n = 32;
            const float e = 0.001f;
            var curve = new AnimationCurve();
            for (int i = 0; i <= n; i++)
            {
                float t = IdleLength * i / n;
                float slope = (value(IdleAt(t + e, 0f)) - value(IdleAt(t - e, 0f))) / (2f * e); // exact tangents: first and last key match
                curve.AddKey(new Keyframe(t, value(IdleAt(t, 0f)), slope, slope));
            }

            return curve;
        }

        private static AnimationCurve PoseCurve(Key[] keys, float length, float lag, Func<Key, float> value)
        {
            var curve = new AnimationCurve();
            for (int i = 0; i < keys.Length; i++)
            {
                bool end = i == 0 || i == keys.Length - 1; // the ends are shared with the next state and never shift
                float t = end ? keys[i].T : Mathf.Min(keys[i].T + lag, length - 0.02f);
                curve.AddKey(new Keyframe(Mathf.Round(t * 60f) / 60f, value(keys[i])));
            }

            for (int i = 0; i < curve.length; i++)
            {
                AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
                AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
            }

            return curve;
        }

        /// <summary>keys null = the idle loop.</summary>
        private static AnimationClip Clip(string name, Key[] keys, float length, params AnimationEvent[] events)
        {
            string path = Dir + "/" + name + ".anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null)
            {
                clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, path);
            }

            clip.ClearCurves();
            clip.frameRate = 60f;
            var animated = new HashSet<string>();
            void Set(string bone, string target, AnimationCurve curve)
            {
                animated.Add(bone + target);
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(VictoryAlienRigBuilder.PathOf(bone), typeof(Transform), target), curve);
            }

            var channels = Channels().ToList();
            foreach ((string bone, string property, float lag, Func<Key, float> value) in channels)
            {
                Set(bone, property == "z" ? "localEulerAnglesRaw.z" : "m_LocalPosition." + property, keys == null ? LoopCurve(value) : PoseCurve(keys, length, lag, value));
            }

            // the untouched axes are keyed at rest, so a clip never inherits a half-written transform
            foreach ((string bone, string property, _, _) in channels)
            {
                Vector2 at = RestPosition(bone);
                string group = property == "z" ? "localEulerAnglesRaw." : "m_LocalPosition.";
                foreach (string axis in new[] { "x", "y", "z" })
                {
                    if (animated.Contains(bone + group + axis)) continue;
                    float rest = property == "z" || axis == "z" ? 0f : VictoryAlienRigBuilder.ToUnits(axis == "x" ? at.x : at.y);
                    Set(bone, group + axis, AnimationCurve.Constant(0f, length, rest));
                }
            }

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = keys == null;
            settings.stopTime = length;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            AnimationUtility.SetAnimationEvents(clip, events);
            EditorUtility.SetDirty(clip);
            return clip;
        }

        private static AnimationEvent Peak(float time, int index) =>
            new AnimationEvent { time = time, functionName = "OnCheerPeak", intParameter = index, messageOptions = SendMessageOptions.DontRequireReceiver };

        private static AnimationEvent HappyEyes(float time, float seconds) =>
            new AnimationEvent { time = time, functionName = "OnHappyEyes", floatParameter = seconds, messageOptions = SendMessageOptions.DontRequireReceiver };

        // ------------------------------------------------------------------ controller

        public static AnimatorController Build()
        {
            Directory.CreateDirectory(Dir);
            AssetDatabase.Refresh();
            AnimationClip enter = Clip("Victory_Enter", Enter(), 0.5f);
            AnimationClip celebrate = Clip("Victory_Celebration", Celebration(), 1.8f,
                HappyEyes(0.30f, 0.26f), Peak(0.40f, 0), Peak(0.88f, 1), HappyEyes(1.22f, 0.36f), Peak(1.34f, 2));
            AnimationClip idle = Clip("Victory_HappyIdle", null, IdleLength);
            AnimationClip special = Clip("Victory_SpecialCheer", SpecialCheer(), 1.4f, HappyEyes(0.36f, 0.6f), Peak(0.46f, 10), Peak(0.86f, 11));

            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            foreach (ChildAnimatorState s in machine.states.ToArray()) machine.RemoveState(s.state);
            while (controller.parameters.Length > 0) controller.RemoveParameter(0);
            controller.AddParameter("SpecialCheer", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Celebrate", AnimatorControllerParameterType.Trigger);

            AnimatorState sEnter = State(machine, enter, 0), sCelebrate = State(machine, celebrate, 1), sIdle = State(machine, idle, 2), sSpecial = State(machine, special, 3);
            machine.defaultState = sEnter;
            Link(sEnter, sCelebrate); // the clips share the pose at every joint, so no blend is needed
            Link(sCelebrate, sIdle);
            Link(sSpecial, sIdle);
            Cheer(sIdle, sSpecial, "SpecialCheer"); // the party goes on: the rig alternates the two cheers
            Cheer(sIdle, sCelebrate, "Celebrate");
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        private static AnimatorState State(AnimatorStateMachine machine, AnimationClip clip, int column)
        {
            AnimatorState state = machine.AddState(clip.name, new Vector3(260f + 240f * column, 110f + (column == 3 ? 90f : 0f), 0f));
            state.motion = clip;
            state.writeDefaultValues = false;
            return state;
        }

        private static void Cheer(AnimatorState idle, AnimatorState cheer, string trigger)
        {
            AnimatorStateTransition t = idle.AddTransition(cheer);
            t.hasExitTime = false;
            t.hasFixedDuration = true;
            t.duration = 0.18f; // from anywhere in the idle loop
            t.AddCondition(AnimatorConditionMode.If, 0f, trigger);
        }

        private static void Link(AnimatorState from, AnimatorState to)
        {
            AnimatorStateTransition t = from.AddTransition(to);
            t.hasExitTime = true;
            t.exitTime = 1f;
            t.hasFixedDuration = true;
            t.duration = 0f;
        }
    }
}
