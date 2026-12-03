using System;
using System.Collections.Generic;
using System.IO;
using AlienDefense.Core;
using AlienDefense.EditorTools.Galactic;
using AlienDefense.Meta;
using AlienDefense.Missions;
using AlienDefense.Save;
using AlienDefense.UI;
using AlienDefense.UI.Localization;
using AlienDefense.UI.Missions;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace AlienDefense.Tests.EditMode
{
    /// <summary>Galactic Missions premium UI (2026-12-02): shared kit sprites, EVENT empty state per real availability,
    /// reward-track chest states, and layout checks (tabs whole and >= 26, card text not clipped, touch targets, rewards
    /// never over the text) on a 20:9 and a 16:9 canvas. The built popup is copied from MainMenu into a preview scene
    /// (world-space canvas, fixed size); fixture progress lives in a temporary profile. Nothing is saved.</summary>
    public class GalacticMissionsPremiumUiTests
    {
        private const string ScenePath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        private static readonly DateTime Now = new DateTime(2026, 12, 2, 9, 0, 0, DateTimeKind.Utc);
        private Scene _opened, _preview;
        private GameObject _canvas;
        private string _dir;
        private readonly List<Object> _destroy = new List<Object>();

        private sealed class Clock : IMissionClock
        {
            public DateTime UtcNow => Now;
        }

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            _canvas = FindCanvas();
            if (_canvas == null)
            {
                _opened = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                _canvas = FindCanvas();
            }

            Assert.IsNotNull(_canvas, "MainMenu Canvas with the Missions popup");
        }

        [OneTimeTearDown]
        public void OneTimeTearDown()
        {
            if (_opened.IsValid()) EditorSceneManager.CloseScene(_opened, true); // read-only: never saved
        }

        [SetUp]
        public void SetUp()
        {
            _preview = EditorSceneManager.NewPreviewScene();
            _dir = Path.Combine(Application.temporaryCachePath, "MissionsPremiumTests_" + Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in _destroy) if (o != null) Object.DestroyImmediate(o);
            _destroy.Clear();
            EditorSceneManager.ClosePreviewScene(_preview);
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private static GameObject FindCanvas()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene s = SceneManager.GetSceneAt(i);
                if (!s.isLoaded) continue;
                foreach (GameObject r in s.GetRootGameObjects())
                    if (r.name == "Canvas" && r.GetComponentInChildren<MissionsPanelView>(true) != null) return r;
            }

            return null;
        }

        private MissionsPanelView Source => _canvas.GetComponentInChildren<MissionsPanelView>(true);

        private (MissionsPanelView view, MissionsPresenter presenter, GameObject root) Screen(float width, MissionCategory tab,
            EventMissionsAvailability evt = EventMissionsAvailability.Unknown, bool canOpenEvents = true)
        {
            var holder = new GameObject("Holder");
            SceneManager.MoveGameObjectToScene(holder, _preview);
            _destroy.Add(holder);
            GameObject copy = Object.Instantiate(Source.gameObject, holder.transform);
            copy.SetActive(true);
            var canvas = copy.GetComponent<Canvas>();
            if (canvas == null) canvas = copy.AddComponent<Canvas>();
            canvas.overrideSorting = false;
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)copy.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(width, 2280f);
            foreach (SafeAreaFitter f in copy.GetComponentsInChildren<SafeAreaFitter>(true))
            {
                f.enabled = false;
                var r = (RectTransform)f.transform;
                r.anchorMin = Vector2.zero;
                r.anchorMax = Vector2.one;
                r.offsetMin = r.offsetMax = Vector2.zero;
            }

            var content = AssetDatabase.LoadAssetAtPath<MetaContentCatalog>("Assets/_Game/Data/Meta/MetaContentCatalog.asset");
            var levels = AssetDatabase.LoadAssetAtPath<LevelCatalog>("Assets/_Game/Data/Levels/LevelCatalog.asset");
            var items = AssetDatabase.LoadAssetAtPath<MetaItemCatalog>("Assets/_Game/Data/Meta/MetaItemCatalog.asset");
            var save = new SaveService(new SaveFileRepository(_dir + "/" + Guid.NewGuid().ToString("N")));
            var profile = new PlayerProfileService(save, save.LoadOrCreateDefault(null, "L1"));
            profile.SetLevelCompleted(new LevelCompletedResult("level_01", 3, 100, 100));
            var missions = new MissionService(profile, content.Missions, levels, items, new Clock());
            missions.EnsureCurrent();
            missions.ApplyVictory(new BattleMissionReport("level_01", "qa_test_run", true, 100, 160, 2, 1, 420, 9, 7, 420));

            var view = copy.GetComponent<MissionsPanelView>();
            var presenter = copy.AddComponent<MissionsPresenter>();
            var so = new SerializedObject(presenter);
            so.FindProperty("_view").objectReferenceValue = view;
            so.ApplyModifiedPropertiesWithoutUndo();
            if (evt != EventMissionsAvailability.Unknown) presenter.EventAvailability = () => evt;
            if (canOpenEvents) presenter.OpenEventCenter = () => { };
            var loc = new TextLocalizer(content.GalacticText, () => "en");
            presenter.Initialize(missions, loc, levels);
            MissionsUiCapture.OpenForPreview(presenter, view, loc, tab);
            MissionsUiCapture.Settle(copy);
            return (view, presenter, copy);
        }

        private static T Field<T>(Object o, string name) where T : Object => new SerializedObject(o).FindProperty(name).objectReferenceValue as T;

        // ------------------------------------------------------------------ shared kit

        [Test]
        public void Panel_UsesTheSharedGameUiKit_NotTheOldHudPlates()
        {
            MissionsPanelView v = Source;
            Transform window = v.transform.Find("SafeFrame/Window");
            Assert.AreEqual("Kit_Panel", window.GetComponent<Image>().sprite.name);
            Assert.AreEqual("Kit_Header_Blue", window.Find("Header").GetComponent<Image>().sprite.name, "glossy header like Galactic Mail");
            Assert.IsNotNull(window.Find("Header/CloseButton"), "red close inside the header bar");
            Assert.IsFalse(window.Find("Scanlines").gameObject.activeSelf, "no scanline overlay");
            Assert.AreEqual("Kit_Tab_Active", Field<Sprite>(v, "_tabActive").name);
            Assert.AreEqual("Kit_Tab_Idle", Field<Sprite>(v, "_tabIdle").name);
            MissionCardView card = Field<MissionCardView>(v, "_cardTemplate");
            Assert.AreEqual("Kit_Panel", Field<Sprite>(card, "_cardNormal").name);
            Assert.AreEqual("Kit_Button_Green", card.transform.Find("Body/ClaimButton").GetComponent<Image>().sprite.name, "lime-green primary action");
            Assert.IsFalse(card.transform.Find("Body/Accent").gameObject.activeSelf, "no nested cyan line");
            MilestoneBarView track = v.Milestones;
            Assert.AreEqual("T_MissionChest_Locked", Field<Sprite>(track, "_chestClosed").name, "official reward chest art on the track");
            Assert.AreEqual("T_MissionChest_Claimable", Field<Sprite>(track, "_chestReady").name);
            Assert.AreEqual("T_MissionChest_Claimed", Field<Sprite>(track, "_chestOpen").name);
            Assert.IsNotNull(Field<GameObject>(v, "_eventEmpty"), "EVENT empty state built");
        }

        // ------------------------------------------------------------------ EVENT empty state

        [Test]
        public void EventEmpty_SaysWhy_AndOffersTheEventCenterOnlyWhenItHelps()
        {
            var cases = new (EventMissionsAvailability evt, string title, bool button)[]
            {
                (EventMissionsAvailability.Ready, "Ready for a Mission?", true),
                (EventMissionsAvailability.Loading, "Contacting Event Center...", false),
                (EventMissionsAvailability.Offline, "Event Center Offline", true),
                (EventMissionsAvailability.Locked, "Event Center Locked", true),
                (EventMissionsAvailability.Unavailable, "No Events Yet", false),
                (EventMissionsAvailability.NoActiveEvent, "No Active Event", true),
            };
            foreach (var c in cases)
            {
                (MissionsPanelView v, _, _) = Screen(1026f, MissionCategory.Event, c.evt);
                GameObject block = Field<GameObject>(v, "_eventEmpty");
                Assert.IsTrue(block.activeSelf, c.evt + ": empty state shown");
                Assert.AreEqual(c.title, Field<TMP_Text>(v, "_eventEmptyTitle").text, c.evt.ToString());
                Assert.AreEqual(c.button, Field<Button>(v, "_eventEmptyButton").gameObject.activeSelf, c.evt + ": button");
                Assert.IsFalse(Field<TMP_Text>(v, "_emptyText").gameObject.activeSelf, "no second empty line");
            }

            (MissionsPanelView noNav, _, _) = Screen(1026f, MissionCategory.Event, EventMissionsAvailability.Ready, false);
            Assert.IsFalse(Field<Button>(noNav, "_eventEmptyButton").gameObject.activeSelf, "no Event Center in the scene -> no dead button");
        }

        [Test]
        public void EventEmpty_HiddenOnEveryOtherTab()
        {
            (MissionsPanelView v, MissionsPresenter p, GameObject root) = Screen(1026f, MissionCategory.Event, EventMissionsAvailability.Ready);
            Assert.IsTrue(Field<GameObject>(v, "_eventEmpty").activeSelf);
            MissionsUiCapture.OpenForPreview(p, v, null, MissionCategory.Daily);
            Assert.IsFalse(Field<GameObject>(v, "_eventEmpty").activeSelf);
        }

        // ------------------------------------------------------------------ reward track states

        [Test]
        public void RewardTrack_LockedClaimableClaimed_EachHasItsOwnOfficialChest()
        {
            MilestoneBarView track = Object.Instantiate(Source.Milestones);
            SceneManager.MoveGameObjectToScene(track.gameObject, _preview); // never into an open scene
            _destroy.Add(track.gameObject);
            var nodes = new SerializedObject(track).FindProperty("_nodes");
            var chest = nodes.GetArrayElementAtIndex(0).FindPropertyRelative("Chest").objectReferenceValue as Image;
            Color locked = new SerializedObject(track).FindProperty("_lockedChestTint").colorValue;
            track.SetNode(0, "m", 40, 160, false, false);
            Assert.AreEqual("T_MissionChest_Locked", chest.sprite.name, "points not reached: the official locked chest (padlock)");
            Assert.AreEqual(locked, chest.color);
            Assert.AreEqual(Color.white, locked, "the locked art is designed muted - no extra darkening");
            track.SetNode(0, "m", 40, 160, true, false);
            Assert.AreEqual("T_MissionChest_Claimable", chest.sprite.name, "claimable = a different, brighter chest");
            Assert.AreEqual(Color.white, chest.color);
            track.SetNode(0, "m", 40, 160, false, true);
            Assert.AreEqual("T_MissionChest_Claimed", chest.sprite.name, "claimed = the checked chest");
        }

        // ------------------------------------------------------------------ layout on phones

        [Test]
        public void Layout_TabsCardsTouchTargets_NoIssuesOn20By9And16By9([Values(1026f, 1283f)] float width,
            [Values(MissionCategory.Daily, MissionCategory.Weekly, MissionCategory.Campaign, MissionCategory.Event)] MissionCategory tab)
        {
            (_, _, GameObject root) = Screen(width, tab, EventMissionsAvailability.Ready);
            var shot = new MissionsUiCapture.Shot { Name = tab.ToString(), Resolution = new Vector2Int((int)width, 2280) };
            MissionsUiCapture.Measure(root, shot);
            CollectionAssert.IsEmpty(shot.Issues, string.Join(" | ", shot.Issues));
        }

        [Test]
        public void CampaignTitles_DropTheRepeatedChapterPrefix_DisplayOnly()
        {
            Assert.AreEqual("Boss Defeated", MissionsPresenter.StripChapterPrefix("First Contact: Boss Defeated", "First Contact"));
            Assert.AreEqual("Tower Strategy", MissionsPresenter.StripChapterPrefix("First Contact - Tower Strategy", "First Contact"));
            Assert.AreEqual("Perfect Clear", MissionsPresenter.StripChapterPrefix("FIRST CONTACT:Perfect Clear", "First Contact"));
            Assert.AreEqual("First Contact", MissionsPresenter.StripChapterPrefix("First Contact", "First Contact"), "a title that is only the chapter stays");
            Assert.AreEqual("First Contacts Matter", MissionsPresenter.StripChapterPrefix("First Contacts Matter", "First Contact"), "no separator, no change");
            Assert.AreEqual("Zombie Hunter", MissionsPresenter.StripChapterPrefix("Zombie Hunter", null));

            (MissionsPanelView v, _, GameObject root) = Screen(1026f, MissionCategory.Campaign);
            foreach (MissionCardView card in root.GetComponentsInChildren<MissionCardView>(false))
            {
                TMP_Text title = card.transform.Find("Body/Title").GetComponent<TMP_Text>();
                StringAssert.DoesNotStartWith("First Contact:", title.text);
                title.ForceMeshUpdate();
                Assert.IsFalse(title.isTextOverflowing, "campaign title whole: " + title.text);
            }
        }

        [Test]
        public void EventEmpty_WithoutAnEventCenter_NeverSuggestsOne()
        {
            (MissionsPanelView v, _, _) = Screen(1026f, MissionCategory.Event, EventMissionsAvailability.Unknown, false);
            Assert.AreEqual("No Events Yet", Field<TMP_Text>(v, "_eventEmptyTitle").text);
            Assert.IsFalse(Field<Button>(v, "_eventEmptyButton").gameObject.activeSelf);
        }

        [Test]
        public void BalanceTag_IsADevelopmentAnnotationOnly()
        {
            (MissionsPanelView v, MissionsPresenter p, _) = Screen(1026f, MissionCategory.Daily);
            Assert.IsFalse(p.ShowBalanceTag, "off unless QA opts in, and never in a release build");
            Assert.IsFalse(Field<TMP_Text>(v, "_balanceTag").gameObject.activeSelf, "no Proposed balance under the tabs");
        }
    }
}
