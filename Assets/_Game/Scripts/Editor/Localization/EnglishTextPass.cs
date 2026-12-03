using System.Collections.Generic;
using AlienDefense.Data;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AlienDefense.EditorTools.Localization
{
    /// <summary>The game ships English only (user decision 2026-11-20). These texts were created without a builder
    /// and still held Vietnamese: the five UFO skill definitions (name + rank descriptions on the level-up card) and
    /// the "tap a skill to learn" hint in Level_01-05. Rerunnable; it only rewrites those strings.</summary>
    internal static class EnglishTextPass
    {
        private const string SkillFolder = "Assets/_Game/Data/Skills";
        private const string HintObjectName = "HintText";
        private const string HintText = "Tap a skill to learn it";

        private static readonly string[] LevelScenes =
        {
            "Assets/_Game/Scenes/Levels/Level_01.unity",
            "Assets/_Game/Scenes/Levels/Level_02.unity",
            "Assets/_Game/Scenes/Levels/Level_03.unity",
            "Assets/_Game/Scenes/Levels/Level_04.unity",
            "Assets/_Game/Scenes/Levels/Level_05.unity",
        };

        private struct SkillText
        {
            public string Name;
            public string[] Ranks;
        }

        // Same meaning and numbers as the old Vietnamese texts; balance values live in the rank data, not here.
        private static readonly Dictionary<SkillType, SkillText> Skills = new Dictionary<SkillType, SkillText>
        {
            {
                SkillType.Radius, new SkillText
                {
                    Name = "Beam Radius",
                    Ranks = new[] { "Pull radius 100%", "Pull radius 125%", "Pull radius 150%", "Pull radius 175%", "Pull radius 200%" }
                }
            },
            {
                SkillType.Speed, new SkillText
                {
                    Name = "Speed",
                    Ranks = new[] { "Speed +10%", "Speed +15%", "Speed +20%", "Speed +25%", "Speed +30%" }
                }
            },
            {
                SkillType.Missile, new SkillText
                {
                    Name = "Missile",
                    Ranks = new[]
                    {
                        "Fires 1 missile at an enemy (10s cooldown)",
                        "Fires 2 missiles, splash damage around the target",
                        "Fires 3 missiles, wider splash",
                        "Fires 4 missiles, stronger splash",
                        "Fires 5 missiles, huge splash, longer range",
                    }
                }
            },
            {
                SkillType.Capacity, new SkillText
                {
                    Name = "Capacity",
                    Ranks = new[] { "Capacity 20", "Capacity 30", "Capacity 40", "Capacity 50", "Capacity 60" }
                }
            },
            {
                SkillType.Magnet, new SkillText
                {
                    Name = "Magnet",
                    Ranks = new[]
                    {
                        "Pulls in green energy blocks",
                        "Radius +10%, pull speed +20%",
                        "Radius +20%",
                        "Radius +10%, pull speed +50%",
                        "Radius +40%",
                    }
                }
            },
        };

        [MenuItem("AlienDefense/Localization/Apply English Texts (Skills + Level Skill Hint)")]
        public static void ApplyMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[EnglishTextPass] Stop Play mode first (the level scenes must be opened).");
                return;
            }

            Debug.Log(ApplySkills() + " " + ApplySettingsLanguages() + " " + ApplyLevelHints());
        }

        /// <summary>Settings > Language offers English only (the Vietnamese entry changed nothing on screen).</summary>
        public static string ApplySettingsLanguages()
        {
            var config = AssetDatabase.LoadAssetAtPath<AlienDefense.UI.Profile.ProfileSettingsConfig>("Assets/_Game/Data/UI/ProfileSettingsConfig.asset");
            if (config == null) return "Settings config not found.";
            var so = new SerializedObject(config);
            SerializedProperty languages = so.FindProperty("_languages");
            int removed = 0;
            for (int i = languages.arraySize - 1; i >= 0; i--)
            {
                if (languages.GetArrayElementAtIndex(i).FindPropertyRelative("Code").stringValue == "en") continue;
                languages.DeleteArrayElementAtIndex(i);
                removed++;
            }

            if (languages.arraySize == 0)
            {
                languages.arraySize = 1;
                languages.GetArrayElementAtIndex(0).FindPropertyRelative("Code").stringValue = "en";
                languages.GetArrayElementAtIndex(0).FindPropertyRelative("DisplayName").stringValue = "English";
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            return "Settings languages removed: " + removed + ".";
        }

        public static string ApplySkills()
        {
            int changed = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:SkillDefinition", new[] { SkillFolder }))
            {
                var def = AssetDatabase.LoadAssetAtPath<SkillDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (def == null) continue;
                var so = new SerializedObject(def);
                var type = (SkillType)so.FindProperty("_type").enumValueIndex;
                if (!Skills.TryGetValue(type, out SkillText text))
                {
                    Debug.LogWarning("[EnglishTextPass] No English text for skill " + type + " (" + def.name + ")");
                    continue;
                }

                so.FindProperty("_displayName").stringValue = text.Name;
                SerializedProperty ranks = so.FindProperty("_ranks");
                for (int i = 0; i < ranks.arraySize && i < text.Ranks.Length; i++)
                {
                    ranks.GetArrayElementAtIndex(i).FindPropertyRelative("Description").stringValue = text.Ranks[i];
                }

                if (so.ApplyModifiedPropertiesWithoutUndo()) changed++;
                EditorUtility.SetDirty(def);
            }

            AssetDatabase.SaveAssets();
            return "[EnglishTextPass] skills updated: " + changed + ".";
        }

        public static string ApplyLevelHints()
        {
            string previous = SceneManager.GetActiveScene().path;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return "Cancelled.";

            int labels = 0;
            foreach (string path in LevelScenes)
            {
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    foreach (TMP_Text t in root.GetComponentsInChildren<TMP_Text>(true))
                    {
                        if (t.gameObject.name != HintObjectName || t.text == HintText) continue;
                        t.text = HintText;
                        EditorUtility.SetDirty(t);
                        labels++;
                    }
                }

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }

            if (!string.IsNullOrEmpty(previous)) EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
            return "Level hint labels updated: " + labels + ".";
        }
    }
}
