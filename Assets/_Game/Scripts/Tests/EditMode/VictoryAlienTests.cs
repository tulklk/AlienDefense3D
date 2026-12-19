using System.Linq;
using AlienDefense.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.Tests.EditMode
{
    /// <summary>Victory alien: upper-body rig with its own bones per limb, seamless clips, unscaled animator, and the same wiring behind
    /// the header of every level.</summary>
    public class VictoryAlienTests
    {
        private const string PrefabPath = "Assets/_Game/Prefabs/UI/Play/PF_VictoryAlien_UpperBody.prefab";
        private const string ClipDir = "Assets/_Game/Animations/UI/VictoryAlien/";

        private static AnimationClip Clip(string name) => AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipDir + name + ".anim");

        [Test]
        public void Prefab_IsUpperBodyRig_WithTheRequestedSkeleton()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(prefab);
            foreach (string path in new[] { "Root/Spine/Chest/Neck/Head", "Root/Spine/Chest/Shoulder_L/UpperArm_L/Forearm_L/Hand_L", "Root/Spine/Chest/Shoulder_R/UpperArm_R/Forearm_R/Hand_R" })
            {
                Assert.IsNotNull(prefab.transform.Find(path), path);
            }

            SpriteRenderer[] sprites = prefab.GetComponentsInChildren<SpriteRenderer>(true);
            Assert.IsFalse(sprites.Any(s => s.sprite == null), "missing sprite");
            Assert.IsFalse(sprites.Any(s => s.sprite.name.Contains("Thigh") || s.sprite.name.Contains("Shin")), "no legs");
            Transform head = prefab.transform.Find("Root/Spine/Chest/Neck/Head");
            Assert.IsNotNull(head.Find("Eyes"), "the eyes ride the Head bone");
            Assert.IsNotNull(head.Find("Mouth"), "the mouth rides the Head bone");
            Assert.AreEqual(AnimatorUpdateMode.UnscaledTime, prefab.GetComponent<Animator>().updateMode);
        }

        [Test]
        public void SkinnedSprites_HaveNormalisedWeights_AndMatchTheirBones()
        {
            foreach (Sprite s in AssetDatabase.LoadAllAssetsAtPath("Assets/_Game/Art/UI/VictoryAlien/T_VictoryAlien_Rig.png").OfType<Sprite>())
            {
                var weights = UnityEngine.U2D.SpriteDataAccessExtensions.GetVertexAttribute<BoneWeight>(s, UnityEngine.Rendering.VertexAttribute.BlendWeight);
                int bones = UnityEngine.U2D.SpriteDataAccessExtensions.GetBones(s).Length;
                bool skinned = s.name == "Body" || s.name.Contains("Arm") || s.name.Contains("Forearm");
                Assert.AreEqual(skinned, bones > 0, s.name);
                if (!skinned) continue;
                for (int i = 0; i < weights.Length; i++)
                {
                    BoneWeight w = weights[i];
                    Assert.AreEqual(1f, w.weight0 + w.weight1 + w.weight2 + w.weight3, 0.01f, s.name + " vertex " + i);
                    Assert.Less(Mathf.Max(w.boneIndex0, w.boneIndex1, w.boneIndex2, w.boneIndex3), bones, s.name);
                }
            }
        }

        [Test]
        public void Clips_JoinWithoutAJump()
        {
            AnimationClip enter = Clip("Victory_Enter"), celebrate = Clip("Victory_Celebration"), idle = Clip("Victory_HappyIdle"), special = Clip("Victory_SpecialCheer");
            Assert.IsTrue(idle.isLooping);
            Assert.IsFalse(enter.isLooping || celebrate.isLooping || special.isLooping);
            foreach (AnimationClip c in new[] { enter, celebrate, idle, special }) Assert.AreEqual(60f, c.frameRate);
            foreach (EditorCurveBinding b in AnimationUtility.GetCurveBindings(idle))
            {
                float At(AnimationClip c, float t) => AnimationUtility.GetEditorCurve(c, b).Evaluate(t);
                Assert.AreEqual(At(idle, 0f), At(idle, idle.length), 1e-3f, "idle seam " + b.path + " " + b.propertyName);
                Assert.AreEqual(At(enter, enter.length), At(celebrate, 0f), 1e-3f, "enter > celebration " + b.path);
                Assert.AreEqual(At(celebrate, celebrate.length), At(idle, 0f), 1e-3f, "celebration > idle " + b.path);
                Assert.AreEqual(At(special, special.length), At(idle, 0f), 1e-3f, "special > idle " + b.path);
            }
        }

        [Test]
        public void Controller_EntersOnce_ThenKeepsCheering()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ClipDir + "AC_VictoryAlien.controller");
            AnimatorStateMachine m = controller.layers[0].stateMachine;
            AnimatorState State(string n) => m.states.Single(s => s.state.name == n).state;
            Assert.AreEqual("Victory_Enter", m.defaultState.name);
            Assert.AreEqual("Victory_Celebration", State("Victory_Enter").transitions.Single().destinationState.name);
            Assert.AreEqual("Victory_HappyIdle", State("Victory_Celebration").transitions.Single().destinationState.name);
            Assert.AreEqual("Victory_HappyIdle", State("Victory_SpecialCheer").transitions.Single().destinationState.name);
            CollectionAssert.AreEquivalent(new[] { "Victory_SpecialCheer", "Victory_Celebration" }, State("Victory_HappyIdle").transitions.Select(t => t.destinationState.name));
        }

        [Test]
        public void EveryLevel_HasTheAlienRightBehindTheHeader_WithoutBlockingTouches()
        {
            for (int n = 1; n <= 5; n++)
            {
                var scene = EditorSceneManager.OpenPreviewScene("Assets/_Game/Scenes/Levels/Level_0" + n + ".unity");
                try
                {
                    VictoryAlienDisplay display = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<VictoryAlienDisplay>(true)).Single();
                    Transform panel = display.transform.parent;
                    Assert.AreEqual(panel.Find("MainPanel").GetSiblingIndex() - 1, display.transform.GetSiblingIndex(), "L" + n + " draw order");
                    Assert.Greater(display.transform.GetSiblingIndex(), panel.Find("VictoryVFX").GetSiblingIndex(), "L" + n);
                    Assert.IsFalse(display.GetComponent<RawImage>().raycastTarget, "L" + n);
                    Assert.AreSame(display, new SerializedObject(panel.GetComponent<VictoryPanelView>()).FindProperty("_alien").objectReferenceValue, "L" + n);
                }
                finally
                {
                    EditorSceneManager.ClosePreviewScene(scene);
                }
            }
        }

        [Test]
        public void Height_ShrinksToTheFreeSpace()
        {
            var range = new Vector2(120f, 330f);
            Assert.AreEqual(330f, VictoryAlienDisplay.FitHeight(384f, range));
            Assert.AreEqual(280f, VictoryAlienDisplay.FitHeight(280f, range));
            Assert.AreEqual(120f, VictoryAlienDisplay.FitHeight(60f, range));
        }
    }
}
