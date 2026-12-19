using System.IO;
using AlienDefense.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.EditorTools.VictoryAlien
{
    /// <summary>Puts the rigged alien behind the victory header of every level, in place (nothing else in the panel changes), and is
    /// called by VictoryPanelBuilder so a full battle-UI rebuild keeps it.</summary>
    internal static class VictoryAlienPanelSetup
    {
        private const string DisplayName = "VictoryAlienDisplay";
        private const string MaterialPath = VictoryAlienRigBuilder.ArtDir + "/M_UI_PremultipliedRT.mat";

        [MenuItem("AlienDefense/Setup/HUD/Battle UI/Victory Alien 1. Build Rig, Clips and Prefab")]
        internal static void BuildRig()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            VictoryAlienRigBuilder.Build();
            Debug.Log("[VictoryAlien] rig, clips, controller and prefab written: " + VictoryAlienRigBuilder.PrefabPath);
        }

        [MenuItem("AlienDefense/Setup/HUD/Battle UI/Victory Alien 2. Apply to the Victory Panels (all levels)")]
        internal static void ApplyToLevels()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string current = EditorSceneManager.GetActiveScene().path;
            var report = new System.Text.StringBuilder("[VictoryAlien] ");
            for (int n = 1; n <= 20; n++)
            {
                string path = "Assets/_Game/Scenes/Levels/Level_" + n.ToString("00") + ".unity";
                if (!File.Exists(path)) continue;
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var controller = Object.FindAnyObjectByType<GameStateUIController>(FindObjectsInactive.Include);
                var view = controller != null ? new SerializedObject(controller).FindProperty("_victoryPanelView").objectReferenceValue as VictoryPanelView : null;
                bool ok = view != null && AddTo(view);
                if (ok) EditorSceneManager.SaveScene(scene);
                report.Append("L" + n + (ok ? " ok; " : " NO PANEL; "));
            }

            if (!string.IsNullOrEmpty(current)) EditorSceneManager.OpenScene(current, OpenSceneMode.Single);
            Debug.Log(report.ToString());
        }

        internal static bool AddTo(VictoryPanelView view)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<VictoryAlienRig>(VictoryAlienRigBuilder.PrefabPath);
            Transform root = view.transform;
            var main = root.Find("MainPanel") as RectTransform;
            if (prefab == null || main == null) return false;

            Transform old = root.Find(DisplayName);
            GameObject go = old != null ? old.gameObject : new GameObject(DisplayName, typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            go.layer = root.gameObject.layer;
            go.transform.SetParent(root, false);
            go.transform.SetAsLastSibling();
            go.transform.SetSiblingIndex(main.GetSiblingIndex()); // after the rays, right behind the panel art that carries the header

            var image = go.GetComponent<RawImage>();
            image.raycastTarget = false;
            image.maskable = false;
            image.material = RtMaterial();
            image.enabled = false;
            image.rectTransform.anchorMin = image.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);

            // the head and raised fists: the panel's twinkles stay out of it
            var clear = go.transform.Find("KeepClear") as RectTransform;
            if (clear == null)
            {
                clear = (RectTransform)new GameObject("KeepClear", typeof(RectTransform)).transform;
                clear.SetParent(go.transform, false);
            }

            const float w = VictoryAlienDisplay.ViewWidth, h = VictoryAlienDisplay.ViewTop - VictoryAlienDisplay.ViewBottom;
            clear.gameObject.layer = go.layer;
            clear.anchorMin = new Vector2(0.5f - 1.6f / w, (VictoryAlienDisplay.HeaderLine - VictoryAlienDisplay.ViewBottom) / h);
            clear.anchorMax = new Vector2(0.5f + 1.6f / w, 1f);
            clear.offsetMin = clear.offsetMax = Vector2.zero;

            var celebration = root.GetComponent<VictoryCelebrationView>();
            if (celebration != null)
            {
                celebration.EditorSetKeepClear(clear);
                EditorUtility.SetDirty(celebration);
            }

            var display = go.GetComponent<VictoryAlienDisplay>();
            if (display == null) display = go.AddComponent<VictoryAlienDisplay>();
            display.EditorSetup(image, prefab, celebration, main);
            var displaySo = new SerializedObject(display);
            displaySo.FindProperty("_height").vector2Value = new Vector2(120f, 360f);
            displaySo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(display);
            var so = new SerializedObject(view);
            so.FindProperty("_alien").objectReferenceValue = display;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(view);
            EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
            return true;
        }

        private static Material RtMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material != null) return material;
            material = new Material(Shader.Find("AlienDefense/UI/Premultiplied"));
            AssetDatabase.CreateAsset(material, MaterialPath);
            return material;
        }
    }
}
