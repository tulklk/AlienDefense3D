using System.Collections.Generic;
using System.Linq;
using AlienDefense.Player;
using AlienDefense.Player.Cockpit;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace AlienDefense.Tests.EditMode
{
    /// <summary>UFO cockpit upgrade (menu "50. Build UFO Cockpit + AlienDrive Pilot"): the supplied AlienDrive clips and
    /// prefab wiring, the animator flow (Piloting loop -> FlipSwitches -> back), visual-only guarantees (no collider,
    /// rigidbody, root motion), glass transparency, Full / Lite detail on the Profile / gameplay UFOs, the level scenes.</summary>
    public class UfoCockpitTests
    {
        private const string Drive = "Assets/_Game/Models/Alien/AlienDrive/";
        private const string ControllerPath = "Assets/_Game/Art/UFO/Cockpit/AC_AlienDrive_Pilot.controller";
        private const string PilotPrefab = "Assets/_Game/Prefabs/Player/Cockpit/PF_AlienDrive_Pilot.prefab";
        private const string CockpitPrefab = "Assets/_Game/Prefabs/Player/Cockpit/PF_UFO_Cockpit.prefab";
        private const string PlayerPrefab = "Assets/_Game/Prefabs/Player/UFO_Player.prefab";
        private const string ProfilePrefab = "Assets/_Game/Prefabs/UI/Profile/UFO_ProfilePreview.prefab";
        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in _created) if (o != null) Object.DestroyImmediate(o);
            _created.Clear();
        }

        private static GameObject Load(string path)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsNotNull(go, path);
            return go;
        }

        [Test]
        public void SuppliedAssets_StillPresent_AndClipsNamed()
        {
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<GameObject>(Drive + "tripo_convert_22746f88-f2e1-4ece-97d4-4562f64b60a9.fbx"), "original static AlienDrive model kept");
            AnimationClip piloting = AssetDatabase.LoadAllAssetsAtPath(Drive + "Piloting.fbx").OfType<AnimationClip>().FirstOrDefault(c => c.name == "Piloting");
            AnimationClip flips = AssetDatabase.LoadAllAssetsAtPath(Drive + "Pilot Flips Switches.fbx").OfType<AnimationClip>().FirstOrDefault(c => c.name == "PilotFlipsSwitches");
            Assert.IsNotNull(piloting);
            Assert.IsNotNull(flips);
            Assert.IsTrue(piloting.isLooping, "Piloting loops");
            Assert.IsFalse(flips.isLooping, "Pilot Flips Switches is a one-shot");
            Assert.Greater(piloting.length, 5f);
            Assert.Greater(flips.length, 3f);
        }

        [Test]
        public void Controller_DefaultPiloting_TriggerToFlip_ExitTimeBack()
        {
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            Assert.IsNotNull(ctrl);
            Assert.IsTrue(ctrl.parameters.Any(p => p.name == "FlipSwitches" && p.type == AnimatorControllerParameterType.Trigger));
            AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
            Assert.AreEqual("Piloting", sm.defaultState.name);
            AnimatorState flip = sm.states.Select(s => s.state).Single(s => s.name == "PilotFlipsSwitches");
            AnimatorStateTransition to = sm.defaultState.transitions.Single(t => t.destinationState == flip);
            Assert.IsTrue(to.conditions.Any(c => c.parameter == "FlipSwitches" && c.mode == AnimatorConditionMode.If));
            Assert.IsFalse(to.hasExitTime, "switch reaction starts on the trigger");
            AnimatorStateTransition back = flip.transitions.Single(t => t.destinationState == sm.defaultState);
            Assert.IsTrue(back.hasExitTime, "returns to Piloting by itself");
            Assert.AreEqual(0, back.conditions.Length);
            Assert.LessOrEqual(back.duration, 0.4f, "smooth but short blend back");
        }

        [Test]
        public void Animator_PlaysPiloting_FlipsOnTrigger_ThenReturns()
        {
            var pilot = (GameObject)PrefabUtility.InstantiatePrefab(Load(PilotPrefab));
            _created.Add(pilot);
            Animator a = pilot.GetComponent<Animator>();
            Assert.IsFalse(a.applyRootMotion, "the pilot never moves the UFO");
            a.Rebind();
            a.Update(0f);
            Assert.IsTrue(a.GetCurrentAnimatorStateInfo(0).IsName("Piloting"));
            for (int i = 0; i < 30; i++) a.Update(0.1f); // 3 s of piloting: no trigger, stays
            Assert.IsTrue(a.GetCurrentAnimatorStateInfo(0).IsName("Piloting"), "no spontaneous switch inside the controller");
            a.SetTrigger("FlipSwitches");
            for (int i = 0; i < 5; i++) a.Update(0.1f);
            Assert.IsTrue(a.GetCurrentAnimatorStateInfo(0).IsName("PilotFlipsSwitches"));
            for (int i = 0; i < 60; i++) a.Update(0.1f); // the 5 s clip + blend
            Assert.IsTrue(a.GetCurrentAnimatorStateInfo(0).IsName("Piloting"), "back to the loop");
        }

        [Test]
        public void CockpitPrefab_IsVisualOnly()
        {
            GameObject root = Load(CockpitPrefab);
            Assert.IsEmpty(root.GetComponentsInChildren<Collider>(true), "no collision (glass included)");
            Assert.IsEmpty(root.GetComponentsInChildren<Rigidbody>(true), "no rigidbody on pilot or decor");
            Assert.IsEmpty(root.GetComponentsInChildren<CharacterController>(true));
            foreach (MonoBehaviour mb in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                Assert.IsTrue(mb is UfoCockpitVisual || mb is UfoPilotAnimationController, "unexpected script " + mb.GetType().Name);
            }

            Animator animator = root.GetComponentInChildren<Animator>(true);
            Assert.IsNotNull(animator);
            Assert.IsFalse(animator.applyRootMotion);
            Assert.IsNotNull(animator.runtimeAnimatorController);
        }

        [Test]
        public void Glass_IsTransparent_CustomShader_NoShadows()
        {
            Transform glass = Load(CockpitPrefab).transform.Find("Canopy/CockpitGlass");
            Assert.IsNotNull(glass);
            var r = glass.GetComponent<MeshRenderer>();
            Assert.AreEqual("AlienDefense/UFO Cockpit Glass", r.sharedMaterial.shader.name);
            Assert.GreaterOrEqual(r.sharedMaterial.renderQueue, (int)RenderQueue.Transparent, "the occlusion fade skips it (keeps its own blending)");
            Assert.AreEqual(ShadowCastingMode.Off, r.shadowCastingMode);
            Assert.IsFalse(ShaderUtil.ShaderHasError(r.sharedMaterial.shader));
        }

        [Test]
        public void CockpitEnergyMaterials_IgnoreTheBaseDamageFlicker()
        {
            foreach (Renderer r in Load(CockpitPrefab).GetComponentsInChildren<Renderer>(true))
            foreach (Material m in r.sharedMaterials)
            {
                if (m != null && m.HasProperty("_DamageResponse")) Assert.AreEqual(0f, m.GetFloat("_DamageResponse"), m.name);
            }
        }

        [Test]
        public void PilotMeshes_Optimised_KeepSkinning()
        {
            UfoCockpitVisual v = Load(CockpitPrefab).GetComponent<UfoCockpitVisual>();
            var so = new SerializedObject(v);
            var full = (Mesh)so.FindProperty("_pilotFullMesh").objectReferenceValue;
            var lite = (Mesh)so.FindProperty("_pilotLiteMesh").objectReferenceValue;
            Assert.IsNotNull(full);
            Assert.IsNotNull(lite);
            int fullTris = full.triangles.Length / 3, liteTris = lite.triangles.Length / 3;
            Assert.LessOrEqual(fullTris, 15000, "showcase pilot");
            Assert.LessOrEqual(liteTris, 4000, "gameplay pilot");
            Assert.Less(liteTris, fullTris);
            foreach (Mesh m in new[] { full, lite })
            {
                Assert.AreEqual(m.vertexCount, m.boneWeights.Length, m.name + " weights");
                Assert.AreEqual(v.PilotRenderer.bones.Length, m.bindposes.Length, m.name + " bind poses match the rig");
                Assert.Greater(m.uv.Length, 0, m.name + " UVs (supplied textures)");
            }
        }

        [Test]
        public void BothUfos_CarryTheCockpit_WithTheRightDetail()
        {
            Check(Load(PlayerPrefab).transform.Find("ufo"), UfoCockpitVisual.Detail.Lite, UfoPilotAnimationController.Context.Gameplay);
            Check(Load(ProfilePrefab).transform, UfoCockpitVisual.Detail.Full, UfoPilotAnimationController.Context.Profile);
        }

        private static void Check(Transform modelRoot, UfoCockpitVisual.Detail detail, UfoPilotAnimationController.Context context)
        {
            Assert.IsNotNull(modelRoot);
            Transform cockpit = modelRoot.Find("UFO_Cockpit");
            Assert.IsNotNull(cockpit, modelRoot.name + " has the cockpit");
            var v = cockpit.GetComponent<UfoCockpitVisual>();
            Assert.AreEqual(detail, v.CurrentDetail);
            Assert.AreEqual(context, cockpit.GetComponent<UfoPilotAnimationController>().CurrentContext);
            foreach (Transform t in cockpit.GetComponentsInChildren<Transform>(true))
            {
                Assert.AreEqual(modelRoot.gameObject.layer, t.gameObject.layer, t.name + " layer");
            }

            Assert.IsNotNull(v.PilotRenderer);
            Assert.IsTrue(v.PilotRenderer.sharedMaterial.GetTexture("_BaseMap") != null, "supplied AlienDrive texture, not placeholder art");
        }

        [Test]
        public void PlayerPrefab_GameplayComponents_Unchanged()
        {
            GameObject p = Load(PlayerPrefab);
            Assert.IsNotNull(p.GetComponent<CharacterController>());
            Assert.IsNotNull(p.GetComponent<PlayerMovement>());
            Assert.IsNotNull(p.GetComponent<PlayerController>());
            Assert.AreEqual(1, p.GetComponentsInChildren<CharacterController>(true).Length, "the only collider-like body stays the root's");
            Assert.IsNull(p.GetComponentInChildren<Rigidbody>(true));
            Transform sockets = p.transform.Find("ufo/EquipmentSockets");
            Vector3 centre = p.transform.Find("ufo/UFO_Cockpit").localPosition;
            Assert.Less(Vector3.Distance(centre + new Vector3(0f, -0.144f, -0.03f), sockets.Find("SeatSocket").localPosition), 1e-4f, "seat socket on the cockpit deck");
            Assert.Less(Vector3.Distance(centre + new Vector3(0f, -0.144f, 0.064f), sockets.Find("ControlsSocket").localPosition), 1e-4f, "controls socket in front of the pilot");
        }

        [Test]
        public void Cockpit_SitsOnTheHullCentre()
        {
            Transform ufo = Load(PlayerPrefab).transform.Find("ufo");
            Bounds b = default;
            bool has = false;
            foreach (MeshFilter f in ufo.Find("Low_poly_UFO.obj.cleaner.materialmerger.gles.001").GetComponentsInChildren<MeshFilter>())
            {
                Matrix4x4 m = ufo.worldToLocalMatrix * f.transform.localToWorldMatrix;
                foreach (Vector3 v in f.sharedMesh.vertices)
                {
                    Vector3 q = m.MultiplyPoint3x4(v);
                    if (!has) { b = new Bounds(q, Vector3.zero); has = true; }
                    else b.Encapsulate(q);
                }
            }

            Vector3 c = ufo.Find("UFO_Cockpit").localPosition;
            Assert.AreEqual(b.center.x, c.x, 1e-3f, "concentric with the collar (x)");
            Assert.AreEqual(b.center.z, c.z, 1e-3f, "concentric with the collar (z)");
            Assert.AreEqual(0f, c.y, 1e-4f);
        }

        [Test]
        public void Cockpit_CancelsTheHullSpin_KeepsTheTilt()
        {
            var player = (GameObject)PrefabUtility.InstantiatePrefab(Load(PlayerPrefab));
            _created.Add(player);
            Transform ufo = player.transform.Find("ufo");
            Transform cockpit = ufo.Find("UFO_Cockpit");
            var visual = cockpit.GetComponent<UfoCockpitVisual>();
            Transform seat = ufo.Find("EquipmentSockets/SeatSocket");
            Vector3 seatOffset = cockpit.InverseTransformPoint(seat.position);
            foreach (float spin in new[] { 0f, 37f, 140f, 275f })
            {
                ufo.localRotation = Quaternion.Euler(6f, spin, -4f); // what UFOHoverVisual writes (tilt + idle spin)
                visual.Stabilize(spin);
                Vector3 flat = Vector3.ProjectOnPlane(cockpit.forward, player.transform.up).normalized;
                Assert.Greater(Vector3.Dot(flat, player.transform.forward), 0.995f, "pilot keeps facing the flight direction at spin " + spin);
                Assert.Greater(Vector3.Dot(cockpit.up, ufo.up), 0.9999f, "cockpit tilts with the hull at spin " + spin);
                Assert.Less(Vector3.Distance(cockpit.TransformPoint(seatOffset), seat.position), 1e-4f, "seat socket follows the cockpit at spin " + spin);
            }
        }

        [Test]
        public void LevelScenes_UseTheUpgradedUfo()
        {
            foreach (string level in new[] { "Level_01", "Level_02", "Level_03", "Level_04", "Level_05" })
            {
                string path = "Assets/_Game/Scenes/Levels/" + level + ".unity";
                Scene scene = SceneManager.GetSceneByPath(path);
                bool opened = !scene.isLoaded;
                if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                try
                {
                    PlayerController[] players = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PlayerController>(true)).ToArray();
                    Assert.AreEqual(1, players.Length, level + " player UFO");
                    UfoCockpitVisual v = players[0].GetComponentInChildren<UfoCockpitVisual>(true);
                    Assert.IsNotNull(v, level + " cockpit");
                    Assert.IsTrue(v.gameObject.activeInHierarchy || !players[0].gameObject.activeInHierarchy, level + " cockpit active");
                    Assert.AreEqual(UfoCockpitVisual.Detail.Lite, v.CurrentDetail, level + " gameplay detail");
                }
                finally
                {
                    if (opened) EditorSceneManager.CloseScene(scene, true);
                }
            }
        }
    }
}
