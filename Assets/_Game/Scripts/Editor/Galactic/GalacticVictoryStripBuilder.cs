using AlienDefense.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static AlienDefense.EditorTools.MenuUi.MenuUiFactory;

namespace AlienDefense.EditorTools.Galactic
{
    /// <summary>Adds the compact "Mission complete: ... Claim in Missions!" strip to the victory panel (between the
    /// result card and the Next button) and wires it into VictoryPanelView. Called by VictoryPanelBuilder for every
    /// rebuilt victory panel, and by the menu below for the existing Level 1-5 scenes. Idempotent.</summary>
    public static class GalacticVictoryStripBuilder
    {
        private const string StripName = "MissionStrip";
        private static readonly string[] LevelScenes =
        {
            "Assets/_Game/Scenes/Levels/Level_01.unity",
            "Assets/_Game/Scenes/Levels/Level_02.unity",
            "Assets/_Game/Scenes/Levels/Level_03.unity",
            "Assets/_Game/Scenes/Levels/Level_04.unity",
            "Assets/_Game/Scenes/Levels/Level_05.unity",
        };

        [MenuItem("AlienDefense/Galactic/4. Add Mission Strip To Victory Panels (Levels 1-5)")]
        public static void AddToLevelsMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Debug.Log(AddToLevels());
        }

        public static string AddToLevels()
        {
            string original = EditorSceneManager.GetActiveScene().path;
            var report = new System.Text.StringBuilder("[GalacticVictoryStrip]");
            foreach (string path in LevelScenes)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null)
                {
                    report.Append(' ').Append(System.IO.Path.GetFileNameWithoutExtension(path)).Append(": missing;");
                    continue;
                }

                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var controller = Object.FindFirstObjectByType<GameStateUIController>(FindObjectsInactive.Include);
                VictoryPanelView view = controller != null
                    ? new SerializedObject(controller).FindProperty("_victoryPanelView").objectReferenceValue as VictoryPanelView
                    : null;
                if (view == null)
                {
                    report.Append(' ').Append(scene.name).Append(": no victory panel;");
                    continue;
                }

                AddTo(view);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                report.Append(' ').Append(scene.name).Append(": ok;");
            }

            if (!string.IsNullOrEmpty(original) && EditorSceneManager.GetActiveScene().path != original)
            {
                EditorSceneManager.OpenScene(original, OpenSceneMode.Single);
            }

            return report.ToString();
        }

        /// <summary>Builds the strip under the victory panel root (anchored above the Next button) and wires it.</summary>
        public static void AddTo(VictoryPanelView view)
        {
            if (view == null) return;
            Transform root = view.transform;
            Transform old = root.Find(StripName);
            if (old != null) Object.DestroyImmediate(old.gameObject);

            RectTransform stripRoot = GalacticBuildNode(root);
            Image panel = Image(stripRoot, "Panel", AssetDatabase.LoadAssetAtPath<Sprite>(GalacticUiArt.Folder + "/Gal2_Card_Ready.png"), null, true, true);
            // Bottom edge at y 328: a clear gap above the Next button (top ~300) and below the reward grid (~530).
            Place(panel.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 390f), new Vector2(920f, 124f));
            var group = panel.gameObject.AddComponent<CanvasGroup>();
            Image glow = Image(panel.transform, "Glow", Kit("Kit_GlowGold"), new Color(1f, 0.85f, 0.35f, 0f), false);
            glow.preserveAspect = false;
            Center(glow.rectTransform, Vector2.zero, new Vector2(980f, 220f));
            Image icon = Image(panel.transform, "Icon", AssetDatabase.LoadAssetAtPath<Sprite>(GalacticUiArt.Folder + "/Ic_MissionHolo.png"), null, false);
            Center(icon.rectTransform, new Vector2(-392f, 2f), new Vector2(96f, 96f));
            TextMeshProUGUI headline = Text(panel.transform, "Headline", "3 GALACTIC OBJECTIVES COMPLETED!", 30f, new Color(1f, 0.83f, 0.36f, 1f), TextAlignmentOptions.Left, "Fredoka_Title");
            Center(headline.rectTransform, new Vector2(-40f, 22f), new Vector2(600f, 42f));
            TextMeshProUGUI detail = Text(panel.transform, "Detail", "Honor unlocked: Zombie Exterminator", 23f, White, TextAlignmentOptions.Left, "Fredoka_SmallLabel");
            Center(detail.rectTransform, new Vector2(-40f, -22f), new Vector2(600f, 36f));
            detail.richText = true;
            Button missions = Button(panel.transform, "MissionsButton", "Kit_Button_Green", "MISSIONS", 28f, new Vector2(190f, 80f), out TextMeshProUGUI label);
            Center((RectTransform)missions.transform, new Vector2(350f, 0f), new Vector2(190f, 80f));

            var strip = stripRoot.gameObject.AddComponent<VictoryMissionStripView>();
            var sso = new SerializedObject(strip);
            sso.FindProperty("_panel").objectReferenceValue = panel.rectTransform;
            sso.FindProperty("_group").objectReferenceValue = group;
            sso.FindProperty("_headline").objectReferenceValue = headline;
            sso.FindProperty("_detail").objectReferenceValue = detail;
            sso.FindProperty("_missionsButton").objectReferenceValue = missions;
            sso.FindProperty("_missionsLabel").objectReferenceValue = label;
            sso.FindProperty("_glow").objectReferenceValue = glow;
            sso.ApplyModifiedPropertiesWithoutUndo();

            var so = new SerializedObject(view);
            so.FindProperty("_missionStrip").objectReferenceValue = stripRoot.gameObject;
            so.FindProperty("_missionStripText").objectReferenceValue = null;
            so.FindProperty("_missionStripView").objectReferenceValue = strip;
            so.ApplyModifiedPropertiesWithoutUndo();
            stripRoot.gameObject.SetActive(false);
            EditorUtility.SetDirty(view);
        }

        private static RectTransform GalacticBuildNode(Transform root)
        {
            RectTransform rt = Stretch(Node(root, StripName));
            return rt;
        }
    }
}
