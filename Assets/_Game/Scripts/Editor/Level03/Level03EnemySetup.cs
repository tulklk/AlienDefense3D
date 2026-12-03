using System.Collections.Generic;
using AlienDefense.EditorTools.Campaign;
using AlienDefense.Enemies;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.EditorTools
{
    /// <summary>Level 03's seven new characters (Tripo models rigged in Mixamo, Models/Zombie/Prefabs/Level3/1-4 and
    /// MiniBoss1-3), built by the same pipeline as Level 04 (Level04EnemySetup.Build): the Mixamo FBX (skinned mesh +
    /// skeleton + one walk clip, Generic rig) becomes the model under a copy of an existing Enemy_* prefab, so health,
    /// movement, pooling, capture, status, armour and shield are the components the game already uses. Per character:
    /// own URP material from the .fbm textures, clip looped + made in-place, one-state controller, low-poly skin, feet
    /// on the ground, leg speed matched to the move speed, collider / target / bars fitted to the height.
    ///
    /// The models only have a walk clip each (no idle / hit / death clip exists for these rigs): death stays the
    /// project's defeat VFX + pool release and hits use EnemyHitFlash, as in Level 04.
    ///
    /// Stats are COPIED from existing definitions (no new balance numbers): 01 = Runner, 02 = Normal, 03 = Shield,
    /// 04 = Armored; the mini bosses copy Normal so the invasion's HealthMultiplier = health layers x 100.
    /// Called by Level03SpawnFlowSetup.Setup and from the menu. Safe to run again (the low-poly skins are baked once;
    /// delete Models/Zombie/LowPoly/L3_* to re-bake).</summary>
    public static class Level03EnemySetup
    {
        private const string ModelRoot = "Assets/_Game/Models/Zombie/Prefabs/Level3/";
        private const string Enemies = "Assets/_Game/Prefabs/Enemies/";
        private const string Data = "Assets/_Game/Data/Enemies/";

        // Mini boss speed multipliers (Level03SpawnFlowSetup uses the same numbers; the leg cycle is matched to them).
        // x Normal speed 1.8 => 1.17 / 1.08 / 1.17 m/s: the old Level 3 mini boss (Armored 1.3 x 0.9) walked at
        // 1.17 m/s; faster ones walked through the towers in the 2026-11-19 play test.
        public const float MiniBoss1Speed = 0.65f;
        public const float MiniBoss2Speed = 0.6f;
        public const float MiniBoss3Speed = 0.65f;

        // Game-ready colour grade of the Tripo base colours (user 2026-11-19: "màu rất xấu"): the raw textures are acid
        // lime + pastel cyan that burn out under the bright beach sun and bloom. Saturation x0.88, lime greens pulled
        // 18 deg towards green at x0.75 saturation / x0.68 value (a deeper zombie green), value x0.9, contrast 1.15,
        // gamma 1.1, highlights capped at 0.88. Clothing keeps most of its colour. Chosen from in-level renders.
        public static readonly float[] ZombieGrade = { 0.88f, 0.75f, 0.68f, 18f, 0.9f, 1.15f, 1.1f, 0.88f };
        public const float ZombieSmoothness = 0.2f; // less plastic sheen from the sky reflection (was 0.35)

        private static Level04EnemySetup.Spec Regular(string key, string folder, string anim, string template, string definition,
            string id, string displayName, string role, float height, float speed, float templateHeight = 0f)
        {
            return new Level04EnemySetup.Spec
            {
                Prefix = "L3", Key = key, Folder = ModelRoot + folder, AnimFbx = anim, Role = role,
                TemplatePrefab = Enemies + template + ".prefab", TemplateDefinition = Data + definition + ".asset",
                DefinitionPath = Data + "EnemyDefinition_Enemy_L3_" + key + ".asset", Id = id, DisplayName = displayName,
                Height = height, Triangles = 7000, TextureSize = 1024, MoveSpeed = speed, TemplateHeight = templateHeight,
                ColorGrade = ZombieGrade, Smoothness = ZombieSmoothness,
            };
        }

        private static Level04EnemySetup.Spec Mini(string key, string folder, string anim, string id, string displayName,
            string role, float height, float speedMultiplier)
        {
            return new Level04EnemySetup.Spec
            {
                Prefix = "L3", Key = key, Folder = ModelRoot + folder, AnimFbx = anim, Role = role,
                TemplatePrefab = Enemies + "Enemy_Tank.prefab", TemplateDefinition = Data + "EnemyDefinition_Enemy_Normal.asset",
                DefinitionPath = Data + "EnemyDefinition_Enemy_L3_" + key + ".asset", Id = id, DisplayName = displayName,
                Height = height, Triangles = 10000, TextureSize = 2048, MoveSpeed = 1.8f * speedMultiplier, MiniBoss = true,
                MiniBossPoolMax = 6, ColorGrade = ZombieGrade, Smoothness = ZombieSmoothness,
            };
        }

        // Runner template collider (0.7 m) was made for a ~1.4 m body, Armored's (1.05 m) for ~2.1 m.
        public static readonly Level04EnemySetup.Spec Zombie1 = Regular("BeachZombie_01", "1", "Dwarf Walk.fbx", "Enemy_Runner",
            "EnemyDefinition_Enemy_Runner", "enemy_l3_beach_01", "Beach Runner", "Zombie 1 - fast, low HP (Runner stats)", 1.6f, 3f, 1.4f);

        // Its Mixamo clip is a short-stride dwarf walk (0.9 m/s at 1.6 m): at Runner speed the legs are allowed
        // up to x2.8 (a fast scurry) instead of x2, so the feet slide ~16 % instead of ~40 %.
        static Level03EnemySetup() { Zombie1.MaxLegSpeed = 2.8f; }

        public static readonly Level04EnemySetup.Spec Zombie2 = Regular("BeachZombie_02", "2", "Walking (9).fbx", "Enemy_Normal",
            "EnemyDefinition_Enemy_Normal", "enemy_l3_beach_02", "Beach Walker", "Zombie 2 - standard (Normal stats)", 1.85f, 1.8f);

        public static readonly Level04EnemySetup.Spec Zombie3 = Regular("BeachZombie_03", "3", "Walking (9).fbx", "Enemy_Shield",
            "EnemyDefinition_Enemy_Shield", "enemy_l3_beach_03", "Beach Guard", "Zombie 3 - tougher (Shield stats + shield)", 1.95f, 1.6f);

        public static readonly Level04EnemySetup.Spec Zombie4 = Regular("BeachZombie_04", "4", "Walking (11).fbx", "Enemy_Armored",
            "EnemyDefinition_Enemy_Armored", "enemy_l3_beach_04", "Beach Brute", "Zombie 4 - dangerous (Armored stats + armour)", 2.4f, 1.3f, 2.1f);

        public static readonly Level04EnemySetup.Spec MiniBoss1 = Mini("MiniBoss_01", "MiniBoss1/MiniBoss1", "Walking (11).fbx",
            "enemy_l3_miniboss_01", "Ocean Zombie", "Mini Boss 1 - opener", 3.2f, MiniBoss1Speed);

        public static readonly Level04EnemySetup.Spec MiniBoss2 = Mini("MiniBoss_02", "MiniBoss2/MiniBoss2", "Walking (12).fbx",
            "enemy_l3_miniboss_02", "Reef Crusher", "Mini Boss 2 - damage sponge", 3.5f, MiniBoss2Speed);

        public static readonly Level04EnemySetup.Spec MiniBoss3 = Mini("MiniBoss_03", "MiniBoss3/MiniBoss3", "Walking (13).fbx",
            "enemy_l3_miniboss_03", "Tidal Warlord", "Mini Boss 3 - hardest before the boss", 3.8f, MiniBoss3Speed);

        public static readonly Level04EnemySetup.Spec[] Regulars = { Zombie1, Zombie2, Zombie3, Zombie4 };
        public static readonly Level04EnemySetup.Spec[] MiniBosses = { MiniBoss1, MiniBoss2, MiniBoss3 };
        public static readonly Level04EnemySetup.Spec[] All = { Zombie1, Zombie2, Zombie3, Zombie4, MiniBoss1, MiniBoss2, MiniBoss3 };

        [MenuItem("Tools/Tower Defense/Level 03/Setup Beach Enemies (4 zombies + 3 mini bosses)")]
        private static void SetupFromMenu()
        {
            var report = new List<string>();
            EnsureAll(report);
            Debug.Log("[Level03EnemySetup]\n" + string.Join("\n", report));
        }

        public static EnemyDefinition Definition(Level04EnemySetup.Spec spec) => Level04EnemySetup.Definition(spec);

        public static void EnsureAll(List<string> report)
        {
            CampaignAssets.EnsureFolder("Assets/_Game/Models/Zombie/LowPoly");
            foreach (Level04EnemySetup.Spec spec in All)
            {
                if (AssetDatabase.LoadMainAssetAtPath(spec.DefinitionPath) == null)
                {
                    AssetDatabase.CopyAsset(spec.TemplateDefinition, spec.DefinitionPath);
                }
            }

            AssetDatabase.Refresh();
            foreach (Level04EnemySetup.Spec spec in All)
            {
                Level04EnemySetup.Build(spec, report);
            }

            AssetDatabase.SaveAssets();
        }
    }
}
