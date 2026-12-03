using System.Collections.Generic;
using AlienDefense.LiveOps;
using AlienDefense.Missions;
using AlienDefense.Towers;
using AlienDefense.UI.Localization;
using NUnit.Framework;
using UnityEditor;

namespace AlienDefense.Tests.EditMode
{
    /// <summary>Final QA content checks. BUG-015: a Phase 4 weekly mission reused the id "w_boss_hunter", so it was skipped at runtime and its
    /// localization overwrote the older mission's text. BUG-009: a Tower Challenge allowed tower ids that no longer exist.</summary>
    public class ContentIntegrityTests
    {
        private const string MissionsPath = "Assets/_Game/Data/Meta/Missions/MissionCatalog.asset";
        private const string TextPath = "Assets/_Game/Data/Meta/Localization/GalacticText.asset";
        private const string ModesPath = "Assets/_Game/Data/LiveOps/GameModeCatalog.asset";
        private const string TowersPath = "Assets/_Game/Data/Towers/TowerCatalog.asset";

        [Test]
        public void MissionIds_AreUnique()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<MissionCatalog>(MissionsPath);
            var seen = new HashSet<string>();
            var dupes = new List<string>();
            foreach (MissionDefinition m in catalog.Missions)
            {
                if (m != null && !seen.Add(m.Id)) dupes.Add(m.Id);
            }

            CollectionAssert.IsEmpty(dupes, "duplicate mission ids are skipped at runtime");
        }

        [Test]
        public void LocalizationKeys_AreUnique()
        {
            var table = AssetDatabase.LoadAssetAtPath<LocalizationTable>(TextPath);
            SerializedProperty entries = new SerializedObject(table).FindProperty("_entries");
            var seen = new HashSet<string>();
            var dupes = new List<string>();
            for (int i = 0; i < entries.arraySize; i++)
            {
                string key = entries.GetArrayElementAtIndex(i).FindPropertyRelative("Key").stringValue;
                if (!string.IsNullOrEmpty(key) && !seen.Add(key)) dupes.Add(key);
            }

            CollectionAssert.IsEmpty(dupes, "a later duplicate key silently overrides the earlier text");
        }

        [Test]
        public void TemporaryTestUnlockOfCollectionTowers_IsOff()
        {
            // RB-02 (final QA): while ON every level offered 10 collection towers nobody owns. Turn it on only locally for a test session.
            var towers = AssetDatabase.LoadAssetAtPath<TowerCatalog>(TowersPath);
            Assert.IsNotNull(towers.DefenseConfig);
            Assert.IsFalse(towers.DefenseConfig.TestUnlockAnnouncedTowers, "DefenseMetaConfig 'Test Unlock Announced Towers' must stay OFF in the repository");
        }

        [Test]
        public void ModeAllowedTowers_AllExist()
        {
            var towers = AssetDatabase.LoadAssetAtPath<TowerCatalog>(TowersPath);
            var known = new HashSet<string>();
            for (int i = 0; i < towers.Count; i++) if (towers.GetTower(i) != null) known.Add(towers.GetTower(i).Id);
            DefenseMetaConfig config = towers.DefenseConfig;
            for (int i = 0; config != null && i < config.ComingSoonCardCount; i++)
            {
                TowerDefinition t = config.GetComingSoonCard(i).Tower;
                if (t != null) known.Add(t.Id);
            }

            var modes = AssetDatabase.LoadAssetAtPath<GameModeCatalog>(ModesPath);
            var unknown = new List<string>();
            foreach (GameModeDefinition mode in modes.Modes)
            {
                if (mode == null) continue;
                foreach (string id in mode.AllowedTowerIds) if (!known.Contains(id)) unknown.Add(mode.ModeId + ":" + id);
            }

            CollectionAssert.IsEmpty(unknown, "a mode may only allow towers that exist");
        }
    }
}
