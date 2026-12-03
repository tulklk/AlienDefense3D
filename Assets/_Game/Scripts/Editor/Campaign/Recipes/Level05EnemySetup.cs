using System.Collections.Generic;
using AlienDefense.Enemies;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.EditorTools.Campaign
{
    /// <summary>Level 05 "Abyssal Nexus" characters. No new 3D models exist for Level 05, so every character is a
    /// VISUAL VARIANT of an existing rigged Tripo/Mixamo model (Level 3 beach / Level 4 city), built by the shared
    /// pipeline (Level04EnemySetup.Build): own prefab, own material with a deep-sea tint (some bioluminescent), own
    /// in-place clip, own low-poly skin, own definition. The source FBX import settings are not touched
    /// (SkipImportRemap). Stats are COPIES of existing definitions - no new balance numbers:
    ///   Drowned Zombie      = Normal   (Level 3 zombie 2 model, ocean blue)
    ///   Deep Sea Runner     = Runner   (Level 3 zombie 1 model - the snorkel diver, cyan)
    ///   Coral Armored       = Armored  (Level 3 zombie 3 model, coral pink, armour)
    ///   Bioluminescent      = Shield   (Level 4 grunt model, teal glow, shield)
    ///   Deep Pressure Tank  = Tank     (Level 4 heavy model, steel blue)
    ///   Abyssal Specter     = Runner   (Level 4 runner model, violet glow)
    ///   Mini bosses (Normal stats, HP = layers x 100 in the invasion): Coral Titan (Level 3 mini boss 1 - coral crown),
    ///   Abyssal Research Mutant (Level 4 City Breaker, purple glow), Deep Sea Guardian (Level 4 Breacher, abyss blue).
    ///   Final boss Abyssal Leviathan: the Level 3 shark warlord model, deep violet with a cyan glow, 7 m (placeholder
    ///   art - no Leviathan model exists).</summary>
    public static class Level05EnemySetup
    {
        private const string L3 = "Assets/_Game/Models/Zombie/Prefabs/Level3/";
        private const string L4 = "Assets/_Game/Models/Zombie/Prefabs/Level4/";
        private const string Enemies = "Assets/_Game/Prefabs/Enemies/";
        private const string Data = "Assets/_Game/Data/Enemies/";
        public const string BossBehaviorPath = Data + "BossBehaviorDefinition_Level05.asset";
        private const string SourceBossBehavior = Data + "BossBehaviorDefinition_Enemy_Boss.asset";

        public const float MiniBoss1Speed = 0.6f;  // x Normal 1.8 => 1.08 m/s (slow, tanky)
        public const float MiniBoss2Speed = 0.7f;  // 1.26 m/s (balanced)
        public const float MiniBoss3Speed = 0.65f; // 1.17 m/s

        private static Level04EnemySetup.Spec Regular(string key, string folder, string anim, string template, string definition,
            string id, string displayName, string role, float height, float speed, Color tint, Color emission, float templateHeight = 0f)
        {
            return new Level04EnemySetup.Spec
            {
                Prefix = "L5", Key = key, Folder = folder, AnimFbx = anim, Role = role,
                TemplatePrefab = Enemies + template + ".prefab", TemplateDefinition = Data + definition + ".asset",
                DefinitionPath = Data + "EnemyDefinition_Enemy_L5_" + key + ".asset", Id = id, DisplayName = displayName,
                Height = height, Triangles = 7000, TextureSize = 1024, MoveSpeed = speed, TemplateHeight = templateHeight,
                Tint = tint, Emission = emission, SkipImportRemap = true, Smoothness = 0.3f,
            };
        }

        private static Level04EnemySetup.Spec Mini(string key, string folder, string anim, string id, string displayName, string role,
            float height, float speedMultiplier, Color tint, Color emission)
        {
            return new Level04EnemySetup.Spec
            {
                Prefix = "L5", Key = key, Folder = folder, AnimFbx = anim, Role = role,
                TemplatePrefab = Enemies + "Enemy_Tank.prefab", TemplateDefinition = Data + "EnemyDefinition_Enemy_Normal.asset",
                DefinitionPath = Data + "EnemyDefinition_Enemy_L5_" + key + ".asset", Id = id, DisplayName = displayName,
                Height = height, Triangles = 10000, TextureSize = 2048, MoveSpeed = 1.8f * speedMultiplier, MiniBoss = true,
                MiniBossPoolMax = 3, Tint = tint, Emission = emission, SkipImportRemap = true, Smoothness = 0.3f,
            };
        }

        public static readonly Level04EnemySetup.Spec Drowned = Regular("Drowned", L3 + "2", "Walking (9).fbx", "Enemy_Normal",
            "EnemyDefinition_Enemy_Normal", "enemy_l5_drowned", "Abyssal Drowned Zombie", "basic (Normal stats)", 1.85f, 1.8f,
            new Color(0.62f, 0.82f, 1f), Color.black);

        public static readonly Level04EnemySetup.Spec Runner = Regular("DeepRunner", L3 + "1", "Dwarf Walk.fbx", "Enemy_Runner",
            "EnemyDefinition_Enemy_Runner", "enemy_l5_deep_runner", "Deep Sea Runner", "fast, low HP (Runner stats)", 1.6f, 3f,
            new Color(0.6f, 0.95f, 1f), new Color(0f, 0.16f, 0.2f), 1.4f);

        public static readonly Level04EnemySetup.Spec Coral = Regular("CoralArmored", L3 + "3", "Walking (9).fbx", "Enemy_Armored",
            "EnemyDefinition_Enemy_Armored", "enemy_l5_coral_armored", "Coral Armored Zombie", "armoured (Armored stats)", 2.05f, 1.3f,
            new Color(1f, 0.78f, 0.88f), Color.black, 2.1f);

        public static readonly Level04EnemySetup.Spec Mutant = Regular("Bioluminescent", L4 + "1/4.1", "Injured Walk.fbx", "Enemy_Shield",
            "EnemyDefinition_Enemy_Shield", "enemy_l5_bioluminescent", "Bioluminescent Mutant", "tougher, shield (Shield stats)", 1.95f, 1.6f,
            new Color(0.55f, 1f, 0.92f), new Color(0f, 0.28f, 0.26f));

        public static readonly Level04EnemySetup.Spec Tank = Regular("PressureTank", L4 + "6/4.6", "Injured Walk.fbx", "Enemy_Tank",
            "EnemyDefinition_Enemy_Tank", "enemy_l5_pressure_tank", "Deep Pressure Tank", "giant, high HP, slow (Tank stats)", 2.5f, 1.1f,
            new Color(0.55f, 0.68f, 0.9f), Color.black);

        public static readonly Level04EnemySetup.Spec Specter = Regular("Specter", L4 + "5/4.5", "Slow Run.fbx", "Enemy_Runner",
            "EnemyDefinition_Enemy_Runner", "enemy_l5_specter", "Abyssal Specter", "fast abyss mutant (Runner stats)", 1.8f, 3f,
            new Color(0.78f, 0.62f, 1f), new Color(0.2f, 0.06f, 0.3f), 1.4f);

        public static readonly Level04EnemySetup.Spec CoralTitan = Mini("MiniBoss_CoralTitan", L3 + "MiniBoss1/MiniBoss1", "Walking (11).fbx",
            "enemy_l5_coral_titan", "Coral Titan", "Mini Boss 1 - tanky, slow", 3.6f, MiniBoss1Speed, new Color(1f, 0.82f, 0.95f), new Color(0.18f, 0.05f, 0.22f));

        public static readonly Level04EnemySetup.Spec ResearchMutant = Mini("MiniBoss_ResearchMutant", L4 + "miniboss3/4.3", "Walking.fbx",
            "enemy_l5_research_mutant", "Abyssal Research Mutant", "Mini Boss 2 - balanced, escorted", 3.7f, MiniBoss2Speed,
            new Color(0.82f, 0.65f, 1f), new Color(0.22f, 0.05f, 0.35f));

        public static readonly Level04EnemySetup.Spec Guardian = Mini("MiniBoss_DeepGuardian", L4 + "miniboss2/4.2", "Injured Walk.fbx",
            "enemy_l5_deep_guardian", "Deep Sea Guardian", "Mini Boss 3 - strongest before the boss", 4.1f, MiniBoss3Speed,
            new Color(0.55f, 0.75f, 1f), new Color(0f, 0.2f, 0.28f));

        public static readonly Level04EnemySetup.Spec Boss = new Level04EnemySetup.Spec
        {
            Prefix = "L5", Key = "Boss", Folder = L3 + "BossLevel3", AnimFbx = "Walking.fbx", Role = "Final Boss - Abyssal Leviathan",
            TemplatePrefab = Enemies + "Enemy_Boss_Level3.prefab", TemplateDefinition = null,
            DefinitionPath = Data + "EnemyDefinition_Enemy_Boss_Level05.asset", Id = "enemy_boss_level5", DisplayName = "Abyssal Leviathan",
            Height = 7.0f, Triangles = 12000, TextureSize = 2048, MoveSpeed = 1f, Boss = true,
            Tint = new Color(0.72f, 0.66f, 1f), Emission = new Color(0f, 0.12f, 0.18f), SkipImportRemap = true, BossBehavior = BossBehaviorPath,
            Smoothness = 0.35f,
        };

        public static readonly Level04EnemySetup.Spec[] Regulars = { Drowned, Runner, Coral, Mutant, Tank, Specter };
        public static readonly Level04EnemySetup.Spec[] MiniBosses = { CoralTitan, ResearchMutant, Guardian };
        public static readonly Level04EnemySetup.Spec[] All = { Drowned, Runner, Coral, Mutant, Tank, Specter, CoralTitan, ResearchMutant, Guardian, Boss };

        static Level05EnemySetup()
        {
            Runner.MaxLegSpeed = 2.8f; // short-stride clip at Runner speed (same as Level 3's beach runner)
        }

        public static EnemyDefinition Definition(Level04EnemySetup.Spec spec) => Level04EnemySetup.Definition(spec);

        public static EnemyController Prefab(Level04EnemySetup.Spec spec) => Level04EnemySetup.Prefab(spec);

        [MenuItem("AlienDefense/Campaign/Level 05/Setup Enemies (6 + 3 mini bosses + boss)")]
        private static void SetupFromMenu()
        {
            var report = new List<string>();
            EnsureAll(report);
            Debug.Log("[Level05EnemySetup]\n" + string.Join("\n", report));
        }

        public static void EnsureAll(List<string> report)
        {
            CampaignAssets.EnsureFolder("Assets/_Game/Models/Zombie/LowPoly");
            foreach (Level04EnemySetup.Spec spec in All)
            {
                if (spec.TemplateDefinition != null && AssetDatabase.LoadMainAssetAtPath(spec.DefinitionPath) == null)
                {
                    AssetDatabase.CopyAsset(spec.TemplateDefinition, spec.DefinitionPath);
                }
            }

            if (AssetDatabase.LoadMainAssetAtPath(BossBehaviorPath) == null)
            {
                AssetDatabase.CopyAsset(SourceBossBehavior, BossBehaviorPath);
            }

            AssetDatabase.Refresh();
            var behaviour = new SerializedObject(AssetDatabase.LoadMainAssetAtPath(BossBehaviorPath));
            behaviour.FindProperty("_minionDefinition").objectReferenceValue = Definition(Drowned);
            behaviour.ApplyModifiedPropertiesWithoutUndo();
            report.Add("Boss behaviour " + BossBehaviorPath + ": copy of the shared boss behaviour, minion = Abyssal Drowned Zombie; phase 2 at "
                + (behaviour.FindProperty("_phaseTwoHealthThreshold").floatValue * 100f).ToString("0") + "% HP.");

            foreach (Level04EnemySetup.Spec spec in All)
            {
                Level04EnemySetup.Build(spec, report);
            }

            AssetDatabase.SaveAssets();
        }
    }
}
