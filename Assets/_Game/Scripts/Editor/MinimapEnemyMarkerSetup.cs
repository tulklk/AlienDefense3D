using AlienDefense.UI.Minimap;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AlienDefense.EditorTools
{
    /// <summary>Minimap enemy markers for every level (user request 2026-11-15): no orange "active route" road, just
    /// one orange dot per enemy actually on the map, and the boss-health-bar skull icon for mini bosses and bosses.
    /// Scene-serialized on each level's MinimapController; Level02Builder.ConfigureMinimap calls Apply too, so a
    /// Level 02 rebuild keeps it.</summary>
    public static class MinimapEnemyMarkerSetup
    {
        private const string SkullIconPath = "Assets/_Game/Art/Sprite/Play/HUD/bossicon.png";
        private static readonly string[] LevelScenes =
        {
            "Assets/_Game/Scenes/Levels/Level_01.unity",
            "Assets/_Game/Scenes/Levels/Level_02.unity",
            "Assets/_Game/Scenes/Levels/Level_03.unity",
            "Assets/_Game/Scenes/Levels/Level_04.unity",
        };

        public static readonly Color EnemyDotColor = new Color(1f, 0.53f, 0.12f); // #FF871F
        public const float EnemyDotSize = 10f;
        public const float BossIconSize = 24f;

        [MenuItem("AlienDefense/Setup/HUD/Minimap/Apply Enemy Markers (Levels 1-4)")]
        public static void ApplyToAllLevels()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("[MinimapEnemyMarkerSetup] Leave Play mode first.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            string previous = SceneManager.GetActiveScene().path;
            var report = new System.Text.StringBuilder("[MinimapEnemyMarkerSetup]\n");
            foreach (string path in LevelScenes)
            {
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                int count = 0;
                foreach (MinimapController controller in Object.FindObjectsByType<MinimapController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    Apply(controller);
                    count++;
                }

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                report.AppendLine(scene.name + ": " + count + " minimap(s)");
            }

            if (!string.IsNullOrEmpty(previous))
            {
                EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
            }

            Debug.Log(report.ToString());
        }

        /// <summary>Applies the marker style to one controller (no scene save).</summary>
        public static void Apply(MinimapController controller)
        {
            var skull = AssetDatabase.LoadAssetAtPath<Sprite>(SkullIconPath);
            if (skull == null)
            {
                Debug.LogWarning("[MinimapEnemyMarkerSetup] Skull icon not found at " + SkullIconPath + "; bosses keep a dot.");
            }

            var so = new SerializedObject(controller);
            so.FindProperty("_showActiveRoute").boolValue = false;
            so.FindProperty("_enemyMarkerColor").colorValue = EnemyDotColor;
            so.FindProperty("_enemyMarkerSize").floatValue = EnemyDotSize;
            so.FindProperty("_highlightBossEnemies").boolValue = true;
            so.FindProperty("_bossEnemyMarkerColor").colorValue = EnemyDotColor;
            so.FindProperty("_bossEnemyMarkerSize").floatValue = BossIconSize;
            so.FindProperty("_bossEnemyMarkerSprite").objectReferenceValue = skull;
            so.FindProperty("_bossIconTint").colorValue = Color.white;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
