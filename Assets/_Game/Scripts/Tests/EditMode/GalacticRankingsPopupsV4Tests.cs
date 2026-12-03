using System.IO;
using System.Linq;
using AlienDefense.EditorTools.Galactic;
using AlienDefense.Leaderboards;
using AlienDefense.Missions;
using AlienDefense.UI.Leaderboard;
using AlienDefense.UI.Missions;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AlienDefense.Tests.EditMode
{
    /// <summary>Galactic Rankings V4.0: Commander Profile / Level Record / How Ranking Works on the shared kit, real data
    /// rules (global rank source, honor badges, sync states, legacy runs, scoring example) and protected owner art. Opens
    /// MainMenu additively and never saves it.</summary>
    public class GalacticRankingsPopupsV4Tests
    {
        private const string ScenePath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        private Scene _scene;
        private bool _opened;

        [OneTimeSetUp]
        public void Open()
        {
            _scene = SceneManager.GetSceneByPath(ScenePath);
            _opened = !_scene.isLoaded;
            if (_opened) _scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        }

        [OneTimeTearDown]
        public void Close()
        {
            if (_opened) EditorSceneManager.CloseScene(_scene, true);
        }

        private T Find<T>() where T : Component => Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(o => o.gameObject.scene == _scene);

        private static T Field<T>(Object o, string name) where T : Object => new SerializedObject(o).FindProperty(name).objectReferenceValue as T;

        private static Sprite RankArt(string file) => AssetDatabase.LoadAssetAtPath<Sprite>(GalacticRankingsPremium.ArtRoot + "/" + file);

        private Transform HelpRoot() => Field<GameObject>(Find<LeaderboardPanelView>(), "_helpRoot").transform;

        // ------------------------------------------------------------------ shared chrome

        [Test]
        public void ThreePopups_UseTheSharedKit_NoOldHudFrames()
        {
            var view = Find<LeaderboardPanelView>();
            Transform[] popups = { view.ProfilePopup.transform, view.HistoryPopup.transform, HelpRoot() };
            string[] old = { "Gal2_Window", "Gal2_HeaderPlate", "Gal2_Card", "Gal2_Pill", "Gal2_Plate", "Gal_Scanlines" };
            foreach (Transform p in popups)
            {
                foreach (Image i in p.GetComponentsInChildren<Image>(true))
                {
                    Assert.IsFalse(i.sprite != null && old.Contains(i.sprite.name), p.name + "/" + i.name + " still uses " + (i.sprite != null ? i.sprite.name : ""));
                }

                Transform header = p.GetComponentsInChildren<Transform>(true).First(t => t.name == "Header");
                Assert.AreEqual("Kit_Header_Blue", header.GetComponent<Image>().sprite.name, p.name + ": glossy blue header");
                Assert.IsNotNull(header.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == "CloseButton"), p.name + ": red close inside the header");
                Assert.IsNotNull(p.GetComponentsInChildren<ScrollRect>(true).FirstOrDefault(s => s.vertical && !s.horizontal), p.name + ": vertical scroll body");
                Image dim = p.Find("Dim").GetComponent<Image>();
                Assert.IsTrue(dim.raycastTarget, p.name + ": the backdrop blocks clicks to the Rankings panel");
            }
        }

        // ------------------------------------------------------------------ A. Commander Profile

        [Test]
        public void ProfileRank_ComesFromTheOnlineEntry_NeverThePersonalList()
        {
            var me = new LeaderboardEntry { Rank = 1, Kind = LeaderboardEntryKind.Player, IsCurrentPlayer = true, Score = 1750 };
            Assert.AreEqual(1, LeaderboardPresenter.ResolveProfileRank(true, null, true, me), "opened from Personal: the remembered online entry (was UNRANKED)");
            Assert.AreEqual(7, LeaderboardPresenter.ResolveProfileRank(true, new LeaderboardEntry { Rank = 7, Kind = LeaderboardEntryKind.Player, IsCurrentPlayer = true }, true, me), "opened from the Global board");
            Assert.AreEqual(LeaderboardPresenter.ProfileRankUnranked, LeaderboardPresenter.ResolveProfileRank(true, null, true, null), "a real empty answer = UNRANKED");
            Assert.AreEqual(LeaderboardPresenter.ProfileRankNotLoaded, LeaderboardPresenter.ResolveProfileRank(true, null, false, null), "no answer yet: never a guess");
            Assert.AreEqual(LeaderboardPresenter.ProfileRankNotConnected, LeaderboardPresenter.ResolveProfileRank(false, null, true, me));
            Assert.AreEqual(1, LeaderboardPresenter.ResolveProfileRank(true, new LeaderboardEntry { Rank = 3, IsCurrentPlayer = false, Kind = LeaderboardEntryKind.Player }, true, me), "another player's row never sets my rank");
        }

        [Test]
        public void Profile_StatsIconsHonorsRecords_AreBound()
        {
            var pv = Find<LeaderboardPanelView>().ProfilePopup;
            var so = new SerializedObject(pv);
            Assert.AreEqual(6, so.FindProperty("_stats").arraySize);
            Assert.AreEqual(6, so.FindProperty("_statIcons").arraySize);
            Assert.AreEqual(RankArt("CommonIcons/T_Ranking_PerfectClear.png"), pv.StatIcon(3));
            Assert.AreEqual(RankArt("CommonIcons/T_Ranking_SeasonCalendar.png"), Field<Sprite>(pv, "_seasonNeutralIcon"), "no season: neutral icon, never a fake rank badge");
            Assert.AreEqual(15, pv.HonorSlots);
            Assert.AreEqual(5, pv.RecordRowCount);
            Assert.IsNull(Field<TMP_Text>(pv, "_records"), "records are cards now, not one text block");
            Assert.IsNotNull(Field<ScrollRect>(pv, "_scroll"));
        }

        [Test]
        public void Profile_SeasonStat_BadgeOrNeutral()
        {
            var pv = Find<LeaderboardPanelView>().ProfilePopup;
            var gallery = Find<LeaderboardPanelView>().SeasonGallery;
            pv.SetSeasonStat("Season Rank", "Gold Commander", gallery.IconFor(SeasonRankTier.Gold));
            Assert.AreEqual(gallery.IconFor(SeasonRankTier.Gold), pv.StatIcon(5));
            pv.SetSeasonStat("Season Rank", "Not started", null);
            Assert.AreEqual(RankArt("CommonIcons/T_Ranking_SeasonCalendar.png"), pv.StatIcon(5));
        }

        [Test]
        public void Profile_Visibility_ChosenOptionHasACheck_SyncIconFollowsTheRealState()
        {
            var pv = Find<LeaderboardPanelView>().ProfilePopup;
            var pubCheck = Field<GameObject>(pv, "_publicCheck");
            var privCheck = Field<GameObject>(pv, "_privateCheck");
            var sync = Field<Image>(pv, "_syncIcon");
            pv.SetVisibility(true, "s", "e", LeaderboardProfilePopupView.SyncState.Pending);
            Assert.IsTrue(pubCheck.activeSelf);
            Assert.IsFalse(privCheck.activeSelf, "not colour alone: the chosen option carries a check");
            Assert.AreEqual(Field<Sprite>(pv, "_optionOn"), Field<Image>(pv, "_publicBackground").sprite);
            Assert.AreEqual(RankArt("StatusIcons/T_Ranking_Countdown.png"), sync.sprite, "pending = hourglass, never a check");
            pv.SetVisibility(false, "s", "e", LeaderboardProfilePopupView.SyncState.Synced);
            Assert.IsTrue(privCheck.activeSelf);
            Assert.AreEqual(RankArt("StatusIcons/T_Ranking_Completed.png"), sync.sprite, "check only for a server-confirmed sync");
            pv.SetVisibility(true, "s", "e", LeaderboardProfilePopupView.SyncState.Info);
            Assert.AreEqual(RankArt("StatusIcons/T_Ranking_Information.png"), sync.sprite);
        }

        [Test]
        public void Profile_NameHint_StatesAndTheRealPolicyMessage()
        {
            var pv = Find<LeaderboardPanelView>().ProfilePopup;
            var hint = Field<TMP_Text>(pv, "_nameHint");
            AlienDefense.Online.Identity.CommanderNameIssue issue = AlienDefense.Online.Identity.CommanderNamePolicy.Validate("Void Pilot!", out _);
            Assert.AreNotEqual(AlienDefense.Online.Identity.CommanderNameIssue.None, issue, "spaces / ! are not allowed (3-16 letters, numbers, _)");
            Assert.AreEqual(AlienDefense.Online.Identity.CommanderNameIssue.None, AlienDefense.Online.Identity.CommanderNamePolicy.Validate("VoidPilot", out _));
            pv.SetNameHint("bad", LeaderboardProfilePopupView.HintState.Error);
            Color error = hint.color;
            pv.SetNameHint("ok", LeaderboardProfilePopupView.HintState.Valid);
            Assert.AreNotEqual(error, hint.color);
            Assert.AreEqual("ok", pv.NameHintText);
        }

        [Test]
        public void Profile_Records_MedalsOnlyForTheTopThree_HiddenWhenMissing()
        {
            var pv = Find<LeaderboardPanelView>().ProfilePopup;
            SerializedProperty rows = new SerializedObject(pv).FindProperty("_recordRows");
            pv.SetRecord(0, null, "Level 4 - City Protector", "50% HP best", "2,875", false);
            pv.SetRecord(3, null, "Level 1 - First Contact", "Perfect Clear", "1,750", true);
            pv.SetRecord(4, null, null, null, null, false);
            var medal0 = (Image)rows.GetArrayElementAtIndex(0).FindPropertyRelative("Medal").objectReferenceValue;
            var medal3 = (Image)rows.GetArrayElementAtIndex(3).FindPropertyRelative("Medal").objectReferenceValue;
            Assert.IsTrue(medal0.gameObject.activeSelf);
            Assert.AreEqual(RankArt("Medals/T_Ranking_Medal_Gold.png"), medal0.sprite);
            Assert.IsFalse(medal3.gameObject.activeSelf, "4th record: number, no medal");
            Assert.IsTrue(((GameObject)rows.GetArrayElementAtIndex(3).FindPropertyRelative("Perfect").objectReferenceValue).activeSelf);
            Assert.IsFalse(((GameObject)rows.GetArrayElementAtIndex(4).FindPropertyRelative("Root").objectReferenceValue).activeSelf, "no record = no card (never a fake one)");
        }

        [Test]
        public void Honors_SameArtCatalogAsGalacticMissions_BadgeByHighestUnlockedTier()
        {
            var catalog = Field<MissionArtworkCatalog>(Find<LeaderboardPresenter>(), "_honorArt");
            Assert.IsNotNull(catalog);
            Assert.AreEqual(Field<MissionArtworkCatalog>(Find<MissionsPresenter>(), "_artwork"), catalog, "one mapping for Missions and the profile");
            Assert.Greater(catalog.Honors.Count, 0);
            string group = catalog.Honors[0].Group;
            Assert.AreEqual(catalog.Honors[0].Gold, catalog.ResolveBadge(group, MissionTier.Gold, false));
            Assert.AreNotEqual(catalog.ResolveBadge(group, MissionTier.Legendary, false), catalog.ResolveBadge(group, MissionTier.Bronze, false), "a lower tier never shows the higher badge");
        }

        // ------------------------------------------------------------------ B. Level Record

        [Test]
        public void LevelRecord_StatsProvenanceRuns_AndCompactWindow()
        {
            var hv = Find<LeaderboardPanelView>().HistoryPopup;
            var so = new SerializedObject(hv);
            Assert.AreEqual(4, so.FindProperty("_statValues").arraySize);
            Assert.AreEqual(10, hv.RowCount);
            hv.SetStats("2,875", "50%", "1", "0");
            Assert.AreEqual("2,875", ((TMP_Text)so.FindProperty("_statValues").GetArrayElementAtIndex(0).objectReferenceValue).text);
            hv.SetProvenance(null);
            Assert.IsFalse(Field<GameObject>(hv, "_provenanceRoot").activeSelf);
            hv.SetProvenance("Recorded from earlier campaign progress");
            Assert.IsTrue(Field<GameObject>(hv, "_provenanceRoot").activeSelf);

            // layout only runs on active objects: activate the popup and its parents in memory (scene never saved)
            var inactive = new System.Collections.Generic.List<GameObject>();
            for (Transform t = hv.transform; t != null; t = t.parent)
            {
                if (!t.gameObject.activeSelf) inactive.Add(t.gameObject);
            }

            foreach (GameObject g in inactive) g.SetActive(true);
            float one, ten;
            var window = Field<RectTransform>(hv, "_window");
            try
            {
                hv.SetRun(0, 1, "Earlier victory (before records)", "50% base HP", "2,875", false);
                for (int i = 1; i < hv.RowCount; i++) hv.SetRun(i, 0, null, null, null, false);
                hv.FitToContent();
                one = window.sizeDelta.y;
                for (int i = 1; i < hv.RowCount; i++) hv.SetRun(i, i + 1, "01 Dec 2026  10:00", "90% base HP", "1,000", false);
                hv.FitToContent();
                ten = window.sizeDelta.y;
            }
            finally
            {
                foreach (GameObject g in inactive) g.SetActive(false);
            }

            Assert.Less(one, ten, "one run: compact window; many runs: taller");
            Assert.LessOrEqual(ten, 1780.01f, "long histories scroll instead of growing past the screen");

            SerializedProperty rows = so.FindProperty("_runRows");
            var medal4 = (Image)rows.GetArrayElementAtIndex(3).FindPropertyRelative("Medal").objectReferenceValue;
            var rank4 = (TMP_Text)rows.GetArrayElementAtIndex(3).FindPropertyRelative("Rank").objectReferenceValue;
            Assert.IsFalse(medal4.gameObject.activeSelf, "run #4: number, no medal");
            Assert.AreEqual("#4", rank4.text);
        }

        [Test]
        public void LevelRecord_BestRunsTitle_NeverOverlapsTheRows()
        {
            var hv = Find<LeaderboardPanelView>().HistoryPopup;
            var content = Field<RectTransform>(hv, "_content");
            Assert.IsNotNull(content.GetComponent<VerticalLayoutGroup>(), "rows are stacked by a layout group, not placed at fixed heights");
            Assert.IsNotNull(content.Find("RunsTitle"));
            Assert.Less(content.Find("RunsTitle").GetSiblingIndex(), content.Find("Run_0").GetSiblingIndex());
            Assert.Less(content.Find("Provenance").GetSiblingIndex(), content.Find("RunsTitle").GetSiblingIndex());
        }

        // ------------------------------------------------------------------ C. How Ranking Works

        [Test]
        public void Help_ScoringExample_MatchesTheRealFormula()
        {
            var config = AssetDatabase.LoadAssetAtPath<LeaderboardConfig>("Assets/_Game/Data/Meta/Leaderboard/LeaderboardConfig.asset");
            Assert.IsNotNull(config);
            Assert.AreEqual("level_03", config.Levels[2].LevelId, "the example label says Level 3");
            int score = LeaderboardScoring.RunScore(config, config.Levels[2].LevelId, 82);
            if (config.FormulaVersion == 2) Assert.AreEqual(1800 + 1800 * 82 / 200, score, "v2: base + base x HP / 200, floor");
            Assert.AreEqual(2538, score, "the value shown in the help example");
        }

        [Test]
        public void Help_SectionedView_Bound_GotItInTheFixedFooter()
        {
            var view = Find<LeaderboardPanelView>();
            RankingsHelpView help = view.Help;
            Assert.IsNotNull(help);
            Assert.AreEqual(6, help.SectionCount);
            Assert.IsNotNull(Field<Button>(view, "_helpHeaderClose"));
            var gotIt = Field<Button>(view, "_helpClose");
            ScrollRect scroll = help.GetComponentInChildren<ScrollRect>(true);
            Assert.IsFalse(gotIt.transform.IsChildOf(scroll.transform), "GOT IT stays outside the scrolled content");
            help.SetSection(2, "TIES", "Equal scores: ...");
            Assert.AreEqual("TIES", help.SectionTitle(2));
            help.SetSection(5, null, null);
            Assert.IsFalse(new SerializedObject(help).FindProperty("_sections").GetArrayElementAtIndex(5).FindPropertyRelative("Root").objectReferenceValue is GameObject g && g.activeSelf);
        }

        // ------------------------------------------------------------------ protection

        [Test]
        public void OwnerArt_MissionsPngBytesAndGuidsUnchanged()
        {
            string[] lines = File.ReadAllLines("Docs/Rankings/RankingsMissionsArtworkHashes.txt").Where(l => !l.StartsWith("#") && l.Length > 0).ToArray();
            Assert.AreEqual(154, lines.Length);
            foreach (string l in lines)
            {
                string[] p = l.Split(' ');
                Assert.AreEqual(p[0], RankingsArtworkCatalog.Sha256(p[2]), "PNG bytes: " + p[2]);
                Assert.AreEqual(p[1], AssetDatabase.AssetPathToGUID(p[2]), "GUID: " + p[2]);
            }
        }

        [Test]
        public void Builder_SecondRun_KeepsTheV4Layout()
        {
            var view = Find<LeaderboardPanelView>();
            GalacticRankingsPopupsV4.Apply(view);
            Assert.AreEqual(1, view.ProfilePopup.GetComponentsInChildren<TMP_InputField>(true).Length, "the nickname input is kept, never duplicated");
            Assert.AreEqual(2, view.ProfilePopup.GetComponentsInChildren<Transform>(true).Count(t => t.name == "Check"));
            Assert.AreEqual(1, view.HistoryPopup.GetComponentsInChildren<Button>(true).Count(b => b.name == "CloseButton"));
            Assert.IsNotNull(Field<Button>(view.HistoryPopup, "_closeButton"));
        }
    }
}
