using System.Collections.Generic;
using AlienDefense.UI.Leaderboard;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AlienDefense.Tests.EditMode
{
    /// <summary>Galactic Rankings V5 polish (menu Galactic/3j, also run by Social/UI 2): built layout + the view's shift logic.
    /// No ranking data, scoring or tie-break rule is touched.</summary>
    public sealed class GalacticRankingsV5Tests
    {
        private const string ScenePath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        private Scene _scene;
        private bool _openedHere;
        private readonly List<Object> _temp = new List<Object>();

        [OneTimeSetUp]
        public void Open()
        {
            _scene = SceneManager.GetSceneByPath(ScenePath);
            if (_scene.isLoaded) return;
            _scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            _openedHere = true;
        }

        [OneTimeTearDown]
        public void Close()
        {
            if (_openedHere && _scene.isLoaded) EditorSceneManager.CloseScene(_scene, true);
        }

        [TearDown]
        public void Clean()
        {
            foreach (Object o in _temp) if (o != null) Object.DestroyImmediate(o);
            _temp.Clear();
        }

        private Transform Window()
        {
            foreach (GameObject root in _scene.GetRootGameObjects())
            {
                var v = root.GetComponentInChildren<LeaderboardPanelView>(true);
                if (v != null) return v.transform.Find("SafeFrame/Window");
            }

            Assert.Fail("Rankings popup not found");
            return null;
        }

        private static Object Field(Object o, string name) => new SerializedObject(o).FindProperty(name)?.objectReferenceValue;

        [Test]
        public void Filters_AreTwoLabelledRows_TypeAbovePeriod_WithASeasonChip()
        {
            Transform w = Window();
            Transform bar = w.Find("GlobalPage/RankSelector");
            Assert.AreEqual("RANKING TYPE", bar.Find("TypeLabel").GetComponent<TMP_Text>().text);
            Assert.AreEqual("TIME PERIOD", bar.Find("PeriodLabel").GetComponent<TMP_Text>().text);
            float typeY = ((RectTransform)bar.Find("Cat_CAMPAIGN")).anchoredPosition.y;
            foreach (string p in new[] { "Period_WEEK", "Period_MONTH", "Period_ALL-TIME" })
                Assert.Less(((RectTransform)bar.Find(p)).anchoredPosition.y, typeY, p + " is on the second row");
            Assert.AreEqual(typeY, ((RectTransform)bar.Find("Cat_ZOMBIES")).anchoredPosition.y, "the three types share one row");
            var view = w.GetComponentInParent<LeaderboardPanelView>(true);
            Assert.AreEqual(bar.Find("Period_SEASON").GetComponent<Button>(), Field(view, "_rankSeasonChip"));
            Assert.IsFalse(bar.Find("Period_SEASON").gameObject.activeSelf, "only the presenter shows it (Friends campaign, live season)");
            Assert.AreEqual(144f, new SerializedObject(view).FindProperty("_rankShiftAmount").floatValue);
        }

        [Test]
        public void Filters_V51_OnePlate_IdleCapsules_GreenSelected()
        {
            Transform w = Window();
            Transform bar = w.Find("GlobalPage/RankSelector");
            Transform plate = bar.Find("Backplate");
            Assert.IsNotNull(plate, "both rows sit on one plate");
            Assert.AreEqual(0, plate.GetSiblingIndex(), "behind the chips and labels");
            var view = w.GetComponentInParent<LeaderboardPanelView>(true);
            Assert.AreEqual("Kit_Capsule", ((Sprite)Field(view, "_chipIdle")).name);
            Assert.AreEqual("Kit_Button_Green", ((Sprite)Field(view, "_chipActive")).name);
            var last = (RectTransform)bar.Find("Cat_ZOMBIES");
            float right = last.anchoredPosition.x + last.sizeDelta.x * 0.5f;
            Assert.Less(right, ((RectTransform)bar).sizeDelta.x * 0.5f - 8f, "chips keep a margin inside the plate");
            var alliance = (RectTransform)w.Find("AllianceButton");
            Assert.AreEqual(right, alliance.anchoredPosition.x + alliance.sizeDelta.x * 0.5f, 0.5f, "ALLIANCE lines up with the chips");
        }

        [Test]
        public void SeasonSheets_UseTheSharedGameKit()
        {
            Transform root = Window().GetComponentInParent<LeaderboardPanelView>(true).transform;
            foreach (string node in new[] { "GalacticSeasonRewards", "GalacticLegacyArchive", "CommanderDossier" })
            {
                Transform w = root.Find(node + "/SafeFrame/Window");
                Assert.IsNotNull(w, node);
                Assert.AreEqual("Kit_Panel", w.GetComponent<Image>().sprite.name, node + " window");
                Assert.AreEqual("Kit_Header_Blue", w.Find("Header").GetComponent<Image>().sprite.name, node + " header");
                Assert.IsNotNull(w.Find("Header/HeaderIcon").GetComponent<Image>().sprite, node + " header icon");
                var close = (RectTransform)w.Find("CloseButton");
                Assert.Greater(close.GetSiblingIndex(), w.Find("Header").GetSiblingIndex(), "close drawn over the header");
                Assert.AreEqual(w.childCount - 1, w.Find("Confirm").GetSiblingIndex(), "confirm dialog on top");
                Transform well = w.Find("ListWell");
                Assert.IsNotNull(well, node + " list well");
                Assert.Less(well.GetSiblingIndex(), w.Find("Viewport").GetSiblingIndex(), "well behind the rows");
                Assert.AreEqual("Kit_Panel", w.Find("Viewport/Content/RowTemplate").GetComponent<Image>().sprite.name, node + " row card");
            }
        }

        [Test]
        public void SeasonActions_AreOneGroupUnderTheTabs()
        {
            Transform w = Window();
            Transform panel = w.Find("SeasonActions");
            Assert.IsNotNull(panel);
            foreach (string b in new[] { "SeasonHistoryButton", "SeasonRanksButton", "SeasonRewardsButton" })
                Assert.AreEqual(panel, w.Find("SeasonActions/" + b)?.parent, b + " inside the season panel");
            var tabs = (RectTransform)w.Find("Tabs");
            var prt = (RectTransform)panel;
            Assert.Less(prt.anchoredPosition.y + prt.sizeDelta.y * 0.5f, tabs.anchoredPosition.y - tabs.sizeDelta.y * 0.5f, "below the tab row, not glued to it");
            var view = w.GetComponentInParent<LeaderboardPanelView>(true);
            Assert.AreEqual(panel.gameObject, Field(view, "_seasonActions"));
            Assert.GreaterOrEqual(new SerializedObject(view).FindProperty("_seasonShift").arraySize, 5);
        }

        [Test]
        public void PodiumPlates_NavyWithRim_WhiteNames_GoldScores_SilhouetteForOpenSlots()
        {
            Transform w = Window();
            foreach (string podium in new[] { "GlobalPage/Online/GlobalPodium", "PersonalPage/PersonalPodium" })
            {
                foreach (string place in new[] { "Place_1", "Place_2", "Place_3" })
                {
                    Transform p = w.Find(podium + "/" + place);
                    Assert.AreEqual("Kit_Panel", p.Find("Platform").GetComponent<Image>().sprite.name, place);
                    Assert.IsNotNull(p.Find("Platform/PlateRim"), "rank-coloured rim");
                    Assert.AreEqual(Color.white, p.Find("Filled/Name").GetComponent<TMP_Text>().color);
                    Assert.Greater(p.Find("Filled/Score").GetComponent<TMP_Text>().color.r, 0.9f, "gold score");
                    Assert.AreEqual("Avatar", p.Find("Empty/Ring").GetComponent<Image>().sprite.name, "alien silhouette, not a grey box");
                }
            }
        }

        [Test]
        public void Shifts_AreAbsolute_NeverAccumulated()
        {
            var go = new GameObject("RankView", typeof(RectTransform));
            _temp.Add(go);
            var view = go.AddComponent<LeaderboardPanelView>();
            var a = new GameObject("A", typeof(RectTransform)).GetComponent<RectTransform>();
            var b = new GameObject("B", typeof(RectTransform)).GetComponent<RectTransform>();
            a.SetParent(go.transform, false);
            b.SetParent(go.transform, false);
            a.anchoredPosition = new Vector2(0f, -100f);
            b.anchoredPosition = new Vector2(0f, -40f);
            var selector = new GameObject("Selector");
            selector.transform.SetParent(go.transform, false);
            var so = new SerializedObject(view);
            so.FindProperty("_rankSelector").objectReferenceValue = selector;
            so.FindProperty("_rankShiftAmount").floatValue = 100f;
            so.FindProperty("_seasonShiftAmount").floatValue = 30f;
            SerializedProperty rs = so.FindProperty("_rankShift");
            rs.arraySize = 1;
            rs.GetArrayElementAtIndex(0).objectReferenceValue = a;
            SerializedProperty ss = so.FindProperty("_seasonShift");
            ss.arraySize = 2;
            ss.GetArrayElementAtIndex(0).objectReferenceValue = a;
            ss.GetArrayElementAtIndex(1).objectReferenceValue = b;
            so.ApplyModifiedPropertiesWithoutUndo();

            view.SetRankSelector(true, 0, 2, null);
            view.SetRankSelector(true, 0, 2, null);
            Assert.AreEqual(-200f, a.anchoredPosition.y, 0.01f, "selector shift once");
            view.SetRankSelector(false, 0, 2, null);
            view.SetSeasonButtonsVisible(true);
            Assert.AreEqual(-130f, a.anchoredPosition.y, 0.01f, "season shift only");
            Assert.AreEqual(-70f, b.anchoredPosition.y, 0.01f);
            view.SetSeasonButtonsVisible(false);
            view.SetSeasonButtonsVisible(false);
            Assert.AreEqual(-100f, a.anchoredPosition.y, 0.01f, "back to the built layout");
            Assert.AreEqual(-40f, b.anchoredPosition.y, 0.01f);
        }
    }
}
