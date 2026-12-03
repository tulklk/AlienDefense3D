using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AlienDefense.EditorTools.Galactic;
using AlienDefense.Missions;
using AlienDefense.UI.Missions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace AlienDefense.Tests.EditMode
{
    /// <summary>Official Galactic Missions artwork: icon / badge / chest / status mapping by stable ids and the authoritative
    /// state, secret protection, pooled view reset, owner PNG + GUID protection. Read-only on assets.</summary>
    public class GalacticMissionsArtworkTests
    {
        private readonly List<Object> _destroy = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in _destroy) if (o != null) Object.DestroyImmediate(o);
            _destroy.Clear();
        }

        private static MissionArtworkCatalog Art() => AssetDatabase.LoadAssetAtPath<MissionArtworkCatalog>(GalacticMissionsArtwork.CatalogPath);
        private static MissionCatalog Missions() => GalacticMissionsArtwork.RealMissions();
        private static string PathOf(Object o) => o != null ? AssetDatabase.GetAssetPath(o) : null;
        private static string File(Object o) => o != null ? Path.GetFileNameWithoutExtension(PathOf(o)) : null;
        private static MissionDefinition Def(string id) => Missions().Missions.First(d => d != null && d.Id == id);

        [Test]
        public void EveryNonHonorMission_GetsOfficialArt_NeverTheGenericFallback()
        {
            MissionArtworkCatalog art = Art();
            Assert.IsNotNull(art, "run UI > Galactic Missions > Rebind Official Artwork");
            foreach (MissionDefinition d in Missions().Missions.Where(d => d != null && d.Category != MissionCategory.Achievement))
            {
                Sprite s = art.ResolveMissionIcon(d, out MissionArtworkCatalog.IconRule rule);
                Assert.IsNotNull(s, d.Id);
                StringAssert.StartsWith(GalacticMissionsArtwork.Root + "/MissionIcons/", PathOf(s), d.Id + " official icon");
                Assert.AreNotEqual(MissionArtworkCatalog.IconRule.Fallback, rule, d.Id + " has a semantic mapping");
            }
        }

        [Test]
        public void ExactIdBeatsObjective_ObjectiveBeatsIconType_UnknownGetsFallback()
        {
            MissionArtworkCatalog art = Art();
            Assert.AreEqual("T_Mission_ZombieHunter", File(art.ResolveMissionIcon(Def("d_zombie_hunter"), out var r1)));
            Assert.AreEqual(MissionArtworkCatalog.IconRule.MissionId, r1);
            Assert.AreEqual("T_Mission_ZombieExtermination", File(art.ResolveMissionIcon(Def("w_zombie_extermination"))), "same objective, weekly art by id");
            Assert.AreEqual("T_Mission_PerfectClear", File(art.ResolveMissionIcon(Def("c_l3_perfect"))), "perfect clear found from catalog data (LevelCleared, Param 100)");
            Assert.AreEqual("T_Mission_FirstContact", File(art.ResolveMissionIcon(Def("c_l3_clear"), out var r2)), "level clear by objective");
            Assert.AreEqual(MissionArtworkCatalog.IconRule.Objective, r2);
            Assert.AreEqual("T_Mission_BossDefeated", File(art.ResolveMissionIcon(Def("c_l2_boss"))));
            Assert.AreEqual("T_Mission_TowerStrategy", File(art.ResolveMissionIcon(Def("c_l5_strategy"))));

            var unknownObjective = new MissionDefinition { Id = "qa_unknown", Objective = (MissionObjective)999, Icon = MissionIcon.Trophy };
            Assert.AreEqual("T_Mission_Ranking", File(art.ResolveMissionIcon(unknownObjective, out var r3)), "falls back to the icon type");
            Assert.AreEqual(MissionArtworkCatalog.IconRule.LegacyIcon, r3);
            var nothing = new MissionDefinition { Id = "qa_none", Objective = (MissionObjective)999, Icon = (MissionIcon)99 };
            Assert.AreEqual("T_Mission_MissionChecklist", File(art.ResolveMissionIcon(nothing, out var r4)), "generic approved fallback, never null");
            Assert.AreEqual(MissionArtworkCatalog.IconRule.Fallback, r4);
        }

        [Test]
        public void EveryHonorGroup_HasCompleteBadgesForEverySupportedTier_SecretStaysHidden()
        {
            MissionArtworkCatalog art = Art();
            var groups = Missions().Missions.Where(d => d != null && d.Category == MissionCategory.Achievement)
                .Select(d => string.IsNullOrEmpty(d.Group) ? d.Id : d.Group).Distinct().ToList();
            Assert.AreEqual(15, groups.Count);
            foreach (string g in groups)
            {
                bool secret = Missions().Missions.Any(d => d != null && (d.Group == g || d.Id == g) && d.Secret);
                if (secret)
                {
                    Assert.AreEqual("T_Honor_SecretHonor_Locked", File(art.ResolveBadge(g, MissionTier.None, true)), "hidden secret never reveals its art");
                    Assert.AreEqual("T_Honor_SecretHonor_Locked", File(art.ResolveBadge(g, MissionTier.Legendary, true)));
                    continue;
                }

                string name = GalacticMissionsArtwork.HonorGroups[g];
                Assert.AreEqual($"T_Honor_{name}_Locked", File(art.ResolveBadge(g, MissionTier.None, false)), g + " not earned");
                Assert.AreEqual($"T_Honor_{name}_Bronze", File(art.ResolveBadge(g, MissionTier.Bronze, false)), g);
                Assert.AreEqual($"T_Honor_{name}_Silver", File(art.ResolveBadge(g, MissionTier.Silver, false)), g);
                Assert.AreEqual($"T_Honor_{name}_Gold", File(art.ResolveBadge(g, MissionTier.Gold, false)), g);
                Assert.AreEqual($"T_Honor_{name}_Legendary", File(art.ResolveBadge(g, MissionTier.Legendary, false)), g);
                Assert.AreEqual($"T_HonorEmblem_{name}", File(art.ResolveEmblem(g)), g + " emblem (toasts)");
            }

            CollectionAssert.DoesNotContain(Enum.GetNames(typeof(MissionTier)), "Epic", "the game has no Epic tier: Epic art stays unused");
        }

        [Test]
        public void NoBadgeSpriteIsBoundTwice()
        {
            var seen = new HashSet<string>();
            foreach (MissionArtworkCatalog.HonorBadgeSet s in Art().Honors)
            {
                foreach (Sprite b in new[] { s.Locked, s.Bronze, s.Silver, s.Gold, s.Legendary })
                    Assert.IsTrue(seen.Add(PathOf(b)), "duplicate badge binding " + PathOf(b));
            }

            Assert.AreEqual(14 * 5, seen.Count);
        }

        [Test]
        public void RewardChests_FollowTheMilestoneState()
        {
            MissionArtworkCatalog art = Art();
            Assert.AreEqual("T_MissionChest_Locked", File(art.ResolveChest(false, false)));
            Assert.AreEqual("T_MissionChest_Claimable", File(art.ResolveChest(true, false)));
            Assert.AreEqual("T_MissionChest_Claimed", File(art.ResolveChest(false, true)), "only a committed claim shows the checked chest");
            Assert.AreEqual("T_MissionChest_Claimed", File(art.ResolveChest(true, true)), "claimed wins");

            // the scene track uses the same art per state (no pending state exists: milestone claims commit synchronously)
            var already = UnityEngine.SceneManagement.SceneManager.GetSceneByPath("Assets/_Game/Scenes/Menu/MainMenu.unity");
            bool weOpened = !already.isLoaded;
            var mainMenu = weOpened ? UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Game/Scenes/Menu/MainMenu.unity", UnityEditor.SceneManagement.OpenSceneMode.Additive) : already;
            try
            {
                MilestoneBarView track = Object.FindObjectsByType<MissionsPanelView>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                    .First(v => v.gameObject.scene == mainMenu).Milestones;
                var so = new SerializedObject(track);
                Assert.AreEqual("T_MissionChest_Locked", File(so.FindProperty("_chestClosed").objectReferenceValue));
                Assert.AreEqual("T_MissionChest_Claimable", File(so.FindProperty("_chestReady").objectReferenceValue));
                Assert.AreEqual("T_MissionChest_Claimed", File(so.FindProperty("_chestOpen").objectReferenceValue));
                Assert.AreEqual(Color.white, so.FindProperty("_lockedChestTint").colorValue, "designed Locked art is not darkened again");
                var presenter = Object.FindObjectsByType<MissionsPresenter>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(p => p.gameObject.scene == mainMenu);
                Assert.AreSame(Art(), new SerializedObject(presenter).FindProperty("_artwork").objectReferenceValue, "the real presenter uses the catalog");
            }
            finally
            {
                if (weOpened) UnityEditor.SceneManagement.EditorSceneManager.CloseScene(mainMenu, true); // never close a scene the user has open
            }
        }

        [Test]
        public void PooledHonorTile_CompleteBadgeHidesTheEmblem_AndALegacyBindShowsItAgain()
        {
            var go = new GameObject("Tile", typeof(RectTransform));
            _destroy.Add(go);
            Image frame = new GameObject("Frame", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            Image emblem = new GameObject("Emblem", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            frame.transform.SetParent(go.transform);
            emblem.transform.SetParent(go.transform);
            var view = go.AddComponent<AchievementBadgeView>();
            var so = new SerializedObject(view);
            so.FindProperty("_frame").objectReferenceValue = frame;
            so.FindProperty("_emblem").objectReferenceValue = emblem;
            so.ApplyModifiedPropertiesWithoutUndo();
            Sprite badge = Art().ResolveBadge("zombie_exterminator", MissionTier.Gold, false);
            view.Bind("zombie_exterminator", "Zombie Exterminator", "GOLD", badge, null, true, 3, 4, 0.5f, "1/2", false, Color.yellow);
            Assert.AreSame(badge, frame.sprite);
            Assert.IsFalse(emblem.enabled, "no emblem drawn over a complete badge");
            Sprite legacyFrame = Art().ResolveFrame(MissionTier.Bronze), legacyEmblem = Art().ResolveEmblem("master_builder");
            view.Bind("x", "X", "BRONZE", legacyFrame, legacyEmblem, true, 1, 4, 0.1f, "1/9", false, Color.white);
            Assert.IsTrue(emblem.enabled, "a reused tile composes again when needed");
            Assert.AreSame(legacyEmblem, emblem.sprite);
        }

        [Serializable]
        private sealed class HashRow
        {
            public string file, sha256, guid;
        }

        [Serializable]
        private sealed class HashFile
        {
            public List<HashRow> rows = new List<HashRow>();
        }

        [Test]
        public void OfficialPngs_ContentAndGuid_Unchanged_ImportSettingsApproved()
        {
            HashFile f = JsonUtility.FromJson<HashFile>(System.IO.File.ReadAllText("Docs/Missions/MissionOfficialArtworkHashes.json"));
            Assert.AreEqual(154, f.rows.Count);
            foreach (HashRow r in f.rows)
            {
                Assert.AreEqual(r.sha256, GalacticMissionsArtwork.Sha256(r.file), r.file + " pixels unchanged");
                Assert.AreEqual(r.guid, AssetDatabase.AssetPathToGUID(r.file), r.file + " GUID unchanged");
                var imp = (TextureImporter)AssetImporter.GetAtPath(r.file);
                CollectionAssert.IsEmpty(GalacticMissionsArtwork.ImportChanges(imp), r.file);
            }
        }

        [Test]
        public void Validation_HasNoErrors()
        {
            GalacticMissionsArtwork.Report r = GalacticMissionsArtwork.Validate();
            CollectionAssert.IsEmpty(r.Errors, string.Join(" | ", r.Errors));
            Assert.AreEqual(154, r.Pngs);
        }

        [Test]
        public void RuntimeArtworkCode_HasNoEditorOrPathLookup()
        {
            foreach (string file in Directory.GetFiles("Assets/_Game/Scripts/Runtime/UI/Missions", "*.cs"))
            {
                string code = System.IO.File.ReadAllText(file);
                StringAssert.DoesNotContain("AssetDatabase", code, file);
                StringAssert.DoesNotContain("Resources.Load", code, file);
                StringAssert.DoesNotContain("Art/GalacticMissions", code, file);
            }
        }
    }
}
