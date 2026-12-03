using System.Collections.Generic;
using System.IO;
using System.Linq;
using AlienDefense.Player.Cockpit;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace AlienDefense.EditorTools.UfoCockpit
{
    /// <summary>Editor review captures of the upgraded UFO (Docs/UFO/Review/After): the real UFO_Player and
    /// UFO_ProfilePreview prefabs in a temporary additive scene (never saved), the pilot posed by sampling the real clips.
    /// AlienDefense/Setup/50b. Capture UFO Cockpit Review Images.</summary>
    public static class UfoCockpitCapture
    {
        public const string OutDir = "Docs/UFO/Review/After";

        [MenuItem("AlienDefense/Setup/50b. Capture UFO Cockpit Review Images")]
        private static void Menu() => Debug.Log(CaptureAll());

        public static string CaptureAll(int size = 900)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "ABORT: exit Play mode first";
            Directory.CreateDirectory(OutDir);
            var log = new List<string>();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                Light sun = Sun(scene);
                // ---- gameplay UFO (Lite)
                GameObject player = Spawn(scene, UfoCockpitBuilder.PlayerPrefabPath);
                Transform ufo = player.transform.Find("ufo");
                Prepare(player, UfoCockpitVisual.Detail.Lite, "Piloting", 2.0f);
                Vector3 c = ufo.position + Vector3.up * 0.0f;
                log.Add(Shot(scene, "UFO_front", c, Quaternion.Euler(12f, 180f, 0f), 3.6f, 35f, size));
                log.Add(Shot(scene, "UFO_threequarter", c, Quaternion.Euler(22f, 215f, 0f), 3.6f, 35f, size));
                log.Add(Shot(scene, "UFO_side", c, Quaternion.Euler(8f, 270f, 0f), 3.6f, 35f, size));
                log.Add(Shot(scene, "UFO_rear", c, Quaternion.Euler(14f, 0f, 0f), 3.6f, 35f, size));
                log.Add(Shot(scene, "UFO_underside", c, Quaternion.Euler(-28f, 200f, 0f), 3.6f, 35f, size));
                log.Add(Shot(scene, "UFO_top", c, Quaternion.Euler(89f, 0f, 0f), 3.8f, 35f, size));
                log.Add(Shot(scene, "UFO_gameplay", c, Quaternion.Euler(52f, 0f, 0f), 9f, 40f, size));
                log.Add(Shot(scene, "UFO_cockpit_closeup", c - Vector3.up * 0.12f, Quaternion.Euler(18f, 200f, 0f), 1.5f, 35f, size));
                Prepare(player, UfoCockpitVisual.Detail.Lite, "PilotFlipsSwitches", 1.75f);
                FlipPanel(player, true);
                log.Add(Shot(scene, "UFO_flipswitches_closeup", c - Vector3.up * 0.12f, Quaternion.Euler(20f, 230f, 0f), 1.5f, 35f, size));
                FlipPanel(player, false);

                // equipped Seat + Controls (what UfoEquipmentVisual spawns at the sockets): the defaults hide
                Transform sockets = ufo.Find("EquipmentSockets");
                var chair = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Player/Equipment/EQV_eq_chair_mk2.prefab"), sockets.Find("SeatSocket"));
                var stick = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Player/Equipment/EQV_eq_stick_mk2.prefab"), sockets.Find("ControlsSocket"));
                var visual = player.GetComponentInChildren<UfoCockpitVisual>(true);
                var vso = new SerializedObject(visual);
                ((GameObject)vso.FindProperty("_defaultSeat").objectReferenceValue).SetActive(false);
                ((GameObject)vso.FindProperty("_defaultStick").objectReferenceValue).SetActive(false);
                Prepare(player, UfoCockpitVisual.Detail.Lite, "Piloting", 2.0f);
                log.Add(Shot(scene, "UFO_equipped_seat_stick_mk2", c - Vector3.up * 0.12f, Quaternion.Euler(18f, 215f, 0f), 1.5f, 35f, size));
                player.SetActive(false);

                // ---- profile showcase UFO (Full), same angle family as the Profile hangar camera
                GameObject profile = Spawn(scene, UfoCockpitBuilder.ProfilePrefabPath);
                var pivot = new GameObject("ModelPivot");
                SceneManager.MoveGameObjectToScene(pivot, scene);
                pivot.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                profile.transform.SetParent(pivot.transform, false);
                profile.transform.localRotation = Quaternion.identity; // the MainMenu instance overrides the asset root rotation
                pivot.transform.localScale = Vector3.one * 2.55f;
                Prepare(profile, UfoCockpitVisual.Detail.Full, "Piloting", 4.0f);
                Bounds b = BoundsOf(profile);
                log.Add(Shot(scene, "Profile_front", b.center, Quaternion.Euler(15f, 0f, 0f), b.extents.magnitude * 2.6f, 35f, size));
                log.Add(Shot(scene, "Profile_threequarter", b.center, Quaternion.Euler(20f, 35f, 0f), b.extents.magnitude * 2.6f, 35f, size));
                Prepare(profile, UfoCockpitVisual.Detail.Full, "PilotFlipsSwitches", 1.75f);
                FlipPanel(profile, true);
                log.Add(Shot(scene, "Profile_flipswitches", b.center, Quaternion.Euler(18f, 20f, 0f), b.extents.magnitude * 2.1f, 35f, size));
                Object.DestroyImmediate(sun.gameObject);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }

            return "[UfoCockpitCapture] " + string.Join(", ", log);
        }

        private static Light Sun(Scene scene)
        {
            var go = new GameObject("CaptureSun");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            var l = go.AddComponent<Light>();
            l.type = LightType.Directional;
            l.intensity = 1.25f;
            l.color = new Color(1f, 0.97f, 0.92f);
            l.shadows = LightShadows.None;
            return l;
        }

        private static GameObject Spawn(Scene scene, string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            return go;
        }

        /// <summary>Runtime detail + the pilot posed from the real clip at <paramref name="time"/> seconds.</summary>
        private static void Prepare(GameObject root, UfoCockpitVisual.Detail detail, string clipName, float time)
        {
            var visual = root.GetComponentInChildren<UfoCockpitVisual>(true);
            visual.ApplyDetail(detail);
            Animator animator = visual.Pilot.Animator;
            var ctrl = animator.runtimeAnimatorController;
            AnimationClip clip = ctrl.animationClips.First(c => c.name == clipName);
            clip.SampleAnimation(animator.gameObject, time);
        }

        /// <summary>Shows the switch panel in its flipped state (what UfoPilotAnimationController does at runtime).</summary>
        private static void FlipPanel(GameObject root, bool on)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.StartsWith("SwitchLever_")) t.localEulerAngles = new Vector3(on ? 32f : -32f, 0f, 0f);
                if (t.name.StartsWith("SwitchLight_")) t.gameObject.SetActive(on);
            }
        }

        private static Bounds BoundsOf(GameObject go)
        {
            Renderer[] rs = go.GetComponentsInChildren<Renderer>().Where(r => r.enabled && !(r is ParticleSystemRenderer)).ToArray();
            Bounds b = rs[0].bounds;
            foreach (Renderer r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        private static string Shot(Scene scene, string name, Vector3 target, Quaternion rot, float distance, float fov, int size)
        {
            var go = new GameObject("CaptureCam");
            SceneManager.MoveGameObjectToScene(go, scene);
            var cam = go.AddComponent<Camera>();
            cam.scene = scene;
            cam.fieldOfView = fov;
            cam.nearClipPlane = 0.02f;
            cam.farClipPlane = 200f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.13f, 0.16f, 0.21f);
            cam.cullingMask = ~0;
            go.transform.rotation = rot;
            go.transform.position = target - rot * Vector3.forward * distance;
            var rt = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(size, size, TextureFormat.RGB24, false);
            tex.ReadPixels(new UnityEngine.Rect(0, 0, size, size), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            string path = OutDir + "/" + name + ".png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            cam.targetTexture = null;
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(go);
            return name;
        }
    }
}
