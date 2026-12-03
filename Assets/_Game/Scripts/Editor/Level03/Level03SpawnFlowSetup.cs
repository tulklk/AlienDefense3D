using System.Collections.Generic;
using AlienDefense.Core;
using AlienDefense.Enemies;
using AlienDefense.UI;
using AlienDefense.Waves;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AlienDefense.EditorTools
{
    /// <summary>Level 3's gameplay spawn flow and the "Base under attack!" warning, all as data + scene wiring:
    ///
    /// Level03_Invasion (ContinuousInvasionDefinition, 287 s = 4:47 of combat):
    ///   lanes   Left 0-60 s, Right 60-272 s, Left 160-284 s (left pauses 3 s before the boss so its entry reads)
    ///   regulars     4 beach zombies (Level03EnemySetup) ~85 % + the 6 older Level 3 types ~15 % (2026-11-19)
    ///   mini bosses  40 s Left Ocean Zombie x1, 90 s Right Reef Crusher x5 (3 s apart), 200 s Left Tidal Warlord x4
    ///   final boss   Level03_BossEncounter at 287 s, on the LEFT route (WaveController Boss Path)
    /// No enemy stat is edited: the beach characters copy existing definitions. Level_03_Definition gets the
    /// invasion, no separate waves, and Level 2's Max Alive Enemies (30).
    ///
    /// The warning: WarningLayer under the HUD canvas (first child, so every HUD control draws over it) with a
    /// full-screen vignette Image and the TMP text, BaseThreatWarningView + BaseThreatWarningPresenter on it, and
    /// LevelCompositionRoot._baseThreatWarningPresenter pointing at it. Safe to run again.</summary>
    public static class Level03SpawnFlowSetup
    {
        private const string ScenePath = "Assets/_Game/Scenes/Levels/Level_03.unity";
        private const string InvasionPath = "Assets/_Game/Data/Waves/Level03/Level03_Invasion.asset";
        private const string Level2InvasionPath = "Assets/_Game/Data/Waves/Level02/Level02_Invasion.asset";
        private const string LevelDefinitionPath = "Assets/_Game/Data/Levels/Level_03_Definition.asset";
        private const string MiniBossPath = "Assets/_Game/Data/Enemies/EnemyDefinition_Enemy_Armored.asset";
        private const string NormalPath = "Assets/_Game/Data/Enemies/EnemyDefinition_Enemy_Normal.asset";
        private const string TankPath = "Assets/_Game/Data/Enemies/EnemyDefinition_Enemy_Tank.asset";
        private const string RunnerPath = "Assets/_Game/Data/Enemies/EnemyDefinition_Enemy_Runner.asset";
        private const string ShieldPath = "Assets/_Game/Data/Enemies/EnemyDefinition_Enemy_Shield.asset";
        private const string ShaderName = "AlienDefense/UI/BaseWarningVignette";
        private const string MaterialPath = "Assets/_Game/Materials/UI/MAT_BaseWarningVignette.mat";
        private const string FontPath = "Assets/_Game/Font/Fredoka-Bold SDF.asset";
        private const string FontMaterialPath = "Assets/_Game/Font/Materials/Fredoka_HUD.mat";

        public const float BossTime = 287f;          // 4:47
        public const float RightStop = BossTime - 15f; // 4:32
        public const float LeftPause = BossTime - 3f;  // left lane goes quiet 3 s before the boss
        public const int MaxAlivePerLane = 40;           // regular enemies per route (both routes open: up to 80) - user asked for dense crowds, 2026-10-08

        [MenuItem("Tools/Tower Defense/Level 03/Setup Spawn Flow + Base Warning")]
        public static void SetupFromMenu()
        {
            Debug.Log(Setup());
        }

        public static string Setup()
        {
            if (EditorApplication.isPlaying)
            {
                return "[Level03SpawnFlowSetup] Stop Play mode first.";
            }

            var report = new List<string>();
            Level03EnemySetup.EnsureAll(report); // the beach zombies + mini bosses the invasion names
            var invasion = EnsureInvasion(report);
            WireLevelDefinition(invasion, report);
            WireScene(report);
            AssetDatabase.SaveAssets();
            return "[Level03SpawnFlowSetup] Done.\n" + string.Join("\n", report);
        }

        private static ContinuousInvasionDefinition EnsureInvasion(List<string> report)
        {
            if (!AssetDatabase.IsValidFolder("Assets/_Game/Data/Waves/Level03"))
            {
                AssetDatabase.CreateFolder("Assets/_Game/Data/Waves", "Level03");
            }

            var invasion = AssetDatabase.LoadAssetAtPath<ContinuousInvasionDefinition>(InvasionPath);
            if (invasion == null)
            {
                AssetDatabase.CopyAsset(Level2InvasionPath, InvasionPath); // Level 2's regular mix, unchanged
                invasion = AssetDatabase.LoadAssetAtPath<ContinuousInvasionDefinition>(InvasionPath);
            }

            var so = new SerializedObject(invasion);
            so.FindProperty("_bossCountdown").floatValue = BossTime;
            so.FindProperty("_spawnIntervalStart").floatValue = 0.9f;
            so.FindProperty("_spawnIntervalEnd").floatValue = 0.7f;
            so.FindProperty("_maxAlivePerLane").intValue = MaxAlivePerLane;
            so.FindProperty("_packSizeMin").intValue = 2;   // crowds, as in the reference: 2-3 side by side per tick
            so.FindProperty("_packSizeMax").intValue = 3;
            so.FindProperty("_packStagger").floatValue = 0.8f;

            // Regular mix (user, 2026-11-19): the four beach zombies are the main force (target over the whole run
            // 25 / 20 / 20 / 20 %), the six older Level 3 types only ~15 % together (MaxConsecutive 1, so they stay
            // scattered). Weights are relative and interpolated 0 s -> 287 s. Tuned on the MEASURED spawn rate (play
            // test 2026-11-19: ~1.2 regular spawns/s while uncapped in 0-60 s, ~0.74/s afterwards because the
            // per-route alive caps bind), which over-weights the opening; expected 24.5 / 19.9 / 19.9 / 20.2 / 15.6 %.
            // Phases: 0-57 s mostly 01 + 02 with 03 from 12 s; 04 from 57 s (20 %) and rising; 03 + 04 lead the end.
            // Average regular HP ~137 (old mix ~134) - the stats come from the old types, so difficulty is unchanged.
            var mix = new List<Mix>
            {
                new Mix(Level03EnemySetup.Definition(Level03EnemySetup.Zombie1), 30f, 18f, 0f, 3, 1),
                new Mix(Level03EnemySetup.Definition(Level03EnemySetup.Zombie2), 24f, 15f, 0f, 3, 1),
                new Mix(Level03EnemySetup.Definition(Level03EnemySetup.Zombie3), 19f, 27f, 12f, 3, 2),
                new Mix(Level03EnemySetup.Definition(Level03EnemySetup.Zombie4), 20f, 42f, 57f, 2, 2),
                new Mix(Load(NormalPath), 4f, 3f, 0f, 1, 1),
                new Mix(Load(Zombie2EnemySetup.DefinitionPath), 4f, 3f, 0f, 1, 1),
                new Mix(Load(RunnerPath), 3f, 3f, 0f, 1, 1),
                new Mix(Load(ShieldPath), 1f, 5f, 30f, 1, 2),
                new Mix(Load(MiniBossPath), 0f, 5f, 50f, 1, 2), // Armored, as a regular
                new Mix(Load(TankPath), 0f, 4f, 50f, 1, 2),
            };
            mix.RemoveAll(m => m.Enemy == null);
            SerializedProperty enemies = so.FindProperty("_enemies");
            enemies.arraySize = mix.Count;
            for (int i = 0; i < mix.Count; i++)
            {
                SetEnemy(enemies.GetArrayElementAtIndex(i), mix[i]);
            }

            SerializedProperty lanes = so.FindProperty("_lanes");
            lanes.arraySize = 3;
            SetLane(lanes.GetArrayElementAtIndex(0), "Left", 0, 0f, 60f);
            SetLane(lanes.GetArrayElementAtIndex(1), "Right", 1, 60f, RightStop);
            SetLane(lanes.GetArrayElementAtIndex(2), "Left (re-assault)", 0, 160f, LeftPause);

            // The three beach mini bosses replace the Armored convoys (same total mini boss health: 76 Normal-zombie
            // layers vs 75 before, same 3 base damage each, about the old 1.17 m/s, never held back by the alive caps).
            // Left, right, left.
            SerializedProperty bosses = so.FindProperty("_miniBosses");
            bosses.arraySize = 3;
            SetMiniBoss(bosses.GetArrayElementAtIndex(0), 40f, Level03EnemySetup.MiniBoss1, 0, 1, 5, Level03EnemySetup.MiniBoss1Speed, 2f);
            SetMiniBoss(bosses.GetArrayElementAtIndex(1), 90f, Level03EnemySetup.MiniBoss2, 1, 5, 7, Level03EnemySetup.MiniBoss2Speed, 3f);
            SetMiniBoss(bosses.GetArrayElementAtIndex(2), 200f, Level03EnemySetup.MiniBoss3, 0, 4, 9, Level03EnemySetup.MiniBoss3Speed, 3f);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(invasion);
            report.Add("Invasion: " + InvasionPath + " - 287 s; lanes Left 0-60, Right 60-" + RightStop + ", Left 160-" + LeftPause
                + "; packs of 2-3 every 0.9-0.7 s; max " + MaxAlivePerLane + " regular alive per route; " + mix.Count + " regular types (4 beach + "
                + (mix.Count - 4) + " old); mini bosses 40 s L x1 (5 layers), 90 s R x5 (7 layers), 200 s L x4 (9 layers), 1.17 / 1.08 / 1.17 m/s.");
            return invasion;
        }

        private readonly struct Mix
        {
            public readonly EnemyDefinition Enemy;
            public readonly float Start;
            public readonly float End;
            public readonly float Unlock;
            public readonly int MaxConsecutive;
            public readonly int BaseDamage;

            public Mix(EnemyDefinition enemy, float start, float end, float unlock, int maxConsecutive, int baseDamage)
            {
                Enemy = enemy;
                Start = start;
                End = end;
                Unlock = unlock;
                MaxConsecutive = maxConsecutive;
                BaseDamage = baseDamage;
            }
        }

        private static EnemyDefinition Load(string path) => AssetDatabase.LoadAssetAtPath<EnemyDefinition>(path);

        private static void SetEnemy(SerializedProperty entry, Mix mix)
        {
            entry.FindPropertyRelative("Enemy").objectReferenceValue = mix.Enemy;
            entry.FindPropertyRelative("StartWeight").floatValue = mix.Start;
            entry.FindPropertyRelative("EndWeight").floatValue = mix.End;
            entry.FindPropertyRelative("UnlockTime").floatValue = mix.Unlock;
            entry.FindPropertyRelative("MaxConsecutive").intValue = mix.MaxConsecutive;
            entry.FindPropertyRelative("BaseDamage").intValue = mix.BaseDamage;
        }

        private static void SetLane(SerializedProperty lane, string label, int path, float start, float end)
        {
            lane.FindPropertyRelative("Label").stringValue = label;
            lane.FindPropertyRelative("PathIndex").intValue = path;
            lane.FindPropertyRelative("StartTime").floatValue = start;
            lane.FindPropertyRelative("EndTime").floatValue = end;
        }

        /// <summary>A beach mini boss: its prefab is already full size (Level03EnemySetup fits the model height), so
        /// Scale 1; health = layers x a Normal zombie, shown as an "xN" layered bar (user, 2026-10-09 rule).</summary>
        private static void SetMiniBoss(SerializedProperty entry, float time, Campaign.Level04EnemySetup.Spec spec, int path, int count,
            int layers, float speed, float spacing)
        {
            EnemyDefinition enemy = Level03EnemySetup.Definition(spec);
            entry.FindPropertyRelative("Time").floatValue = time;
            entry.FindPropertyRelative("Enemy").objectReferenceValue = enemy;
            entry.FindPropertyRelative("Scale").floatValue = 1f;
            var normal = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(NormalPath);
            float normalHealth = normal != null ? normal.MaxHealth : 100f;
            entry.FindPropertyRelative("HealthMultiplier").floatValue = enemy != null ? layers * normalHealth / enemy.MaxHealth : 1f;
            entry.FindPropertyRelative("HealthLayers").intValue = layers;
            entry.FindPropertyRelative("SpeedMultiplier").floatValue = speed;
            entry.FindPropertyRelative("BaseDamage").intValue = 3;
            entry.FindPropertyRelative("PathIndex").intValue = path;
            entry.FindPropertyRelative("Count").intValue = count;
            entry.FindPropertyRelative("Spacing").floatValue = spacing;
        }

        private static void WireLevelDefinition(ContinuousInvasionDefinition invasion, List<string> report)
        {
            Object level = AssetDatabase.LoadMainAssetAtPath(LevelDefinitionPath);
            var so = new SerializedObject(level);
            so.FindProperty("_continuousInvasion").objectReferenceValue = invasion;
            so.FindProperty("_waves").arraySize = 0;
            so.FindProperty("_maxAliveEnemies").intValue = 30;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(level);
            report.Add("Level_03_Definition: Continuous Invasion = Level03_Invasion, waves cleared (as Level 2), Max Alive Enemies 30 (Level 2's value), Boss Encounter kept.");
        }

        private static void WireScene(List<string> report)
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            // Final boss on the LEFT route.
            var waves = Object.FindFirstObjectByType<WaveController>(FindObjectsInactive.Include);
            var wavesSo = new SerializedObject(waves);
            Object left = wavesSo.FindProperty("_path").objectReferenceValue;
            wavesSo.FindProperty("_bossPath").objectReferenceValue = left;
            wavesSo.ApplyModifiedPropertiesWithoutUndo();
            report.Add("WaveController: Path (0) = " + (left != null ? left.name : "none") + ", Additional Path (1) = right route, Boss Path = " + (left != null ? left.name : "none") + ".");

            // HUD warning layer.
            Canvas canvas = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == "Canvas")
                {
                    canvas = root.GetComponent<Canvas>();
                }
            }

            if (canvas == null)
            {
                report.Add("WARNING: no root 'Canvas' in Level_03 - warning UI not created.");
                EditorSceneManager.SaveScene(scene);
                return;
            }

            Transform layer = canvas.transform.Find("WarningLayer");
            if (layer == null)
            {
                layer = new GameObject("WarningLayer", typeof(RectTransform)).transform;
                layer.SetParent(canvas.transform, false);
            }

            layer.SetSiblingIndex(0); // every HUD control draws on top of it
            Stretch((RectTransform)layer);

            Image vignette = GetOrAdd<Image>(EnsureChild(layer, "BaseWarningVignette").gameObject);
            Stretch(vignette.rectTransform);
            vignette.material = EnsureMaterial();
            vignette.raycastTarget = false;
            vignette.color = new Color(1f, 1f, 1f, 0f);
            vignette.transform.SetSiblingIndex(0);

            RectTransform textRect = EnsureChild(layer, "BaseUnderAttackText");
            TextMeshProUGUI text = GetOrAdd<TextMeshProUGUI>(textRect.gameObject);
            textRect.anchorMin = textRect.anchorMax = new Vector2(0.5f, 0.77f);
            textRect.pivot = new Vector2(0.5f, 0.5f);
            textRect.anchoredPosition = Vector2.zero;
            textRect.sizeDelta = new Vector2(900f, 140f);
            text.text = "Base under attack!";
            text.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            var fontMaterial = AssetDatabase.LoadAssetAtPath<Material>(FontMaterialPath);
            if (fontMaterial != null)
            {
                text.fontSharedMaterial = fontMaterial; // white face, dark outline (the HUD's own preset)
            }

            text.fontSize = 72f;
            text.fontStyle = FontStyles.Bold;
            text.color = Color.white;
            text.alignment = TextAlignmentOptions.Center;
            text.enableWordWrapping = false;
            text.raycastTarget = false;

            var view = GetOrAdd<BaseThreatWarningView>(layer.gameObject);
            var viewSo = new SerializedObject(view);
            viewSo.FindProperty("_text").objectReferenceValue = text;
            viewSo.FindProperty("_vignette").objectReferenceValue = vignette;
            viewSo.ApplyModifiedPropertiesWithoutUndo();

            var presenter = GetOrAdd<BaseThreatWarningPresenter>(layer.gameObject);
            var presenterSo = new SerializedObject(presenter);
            presenterSo.FindProperty("_view").objectReferenceValue = view;
            presenterSo.ApplyModifiedPropertiesWithoutUndo();

            var compositionRoot = Object.FindFirstObjectByType<LevelCompositionRoot>(FindObjectsInactive.Include);
            var rootSo = new SerializedObject(compositionRoot);
            rootSo.FindProperty("_baseThreatWarningPresenter").objectReferenceValue = presenter;
            rootSo.ApplyModifiedPropertiesWithoutUndo();

            text.gameObject.SetActive(false);
            vignette.gameObject.SetActive(false);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            report.Add("HUD: Canvas/WarningLayer (first child) with BaseWarningVignette + BaseUnderAttackText, view + presenter, wired to LevelCompositionRoot.");
        }

        private static Material EnsureMaterial()
        {
            if (!AssetDatabase.IsValidFolder("Assets/_Game/Materials/UI"))
            {
                AssetDatabase.CreateFolder("Assets/_Game/Materials", "UI");
            }

            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                material = new Material(Shader.Find(ShaderName));
                AssetDatabase.CreateAsset(material, MaterialPath);
            }

            return material;
        }

        // Not "??": a missing component can come back as Unity's fake null in the editor.
        private static T GetOrAdd<T>(GameObject go) where T : Component
        {
            T component = go.GetComponent<T>();
            return component != null ? component : go.AddComponent<T>();
        }

        private static RectTransform EnsureChild(Transform parent, string name)
        {
            Transform child = parent.Find(name);
            if (child == null)
            {
                child = new GameObject(name, typeof(RectTransform)).transform;
                child.SetParent(parent, false);
            }

            return (RectTransform)child;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.localScale = Vector3.one;
        }
    }
}
