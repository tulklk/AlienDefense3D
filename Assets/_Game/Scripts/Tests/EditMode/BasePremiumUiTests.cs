using System.Collections.Generic;
using AlienDefense.Base;
using AlienDefense.UI.BaseBuilding;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AlienDefense.Tests.EditMode
{
    /// <summary>Premium Base UI V2 (menu AlienDefense/Base/UI 1 + UI 0): the built popup / tracker and the view logic it
    /// relies on (footer layout, detailed requirement rows, objective count). No building rule is involved.</summary>
    public sealed class BasePremiumUiTests
    {
        private const string ScenePath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        private readonly List<Object> _temp = new List<Object>();
        private Scene _scene;
        private bool _openedHere;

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

        private T InScene<T>() where T : Component
        {
            foreach (GameObject root in _scene.GetRootGameObjects())
            {
                var c = root.GetComponentInChildren<T>(true);
                if (c != null) return c;
            }

            Assert.Fail(typeof(T).Name + " not in MainMenu");
            return null;
        }

        private static Object Field(Object o, string name) => new SerializedObject(o).FindProperty(name)?.objectReferenceValue;

        private GameObject Go(string name, Transform parent = null)
        {
            var go = new GameObject(name, typeof(RectTransform));
            if (parent != null) go.transform.SetParent(parent, false);
            else _temp.Add(go);
            return go;
        }

        [Test]
        public void Popup_IsBuiltInTheSharedKit()
        {
            var view = InScene<BaseBuildingPopupView>();
            Assert.IsTrue(view.IsPremium);
            var panel = (RectTransform)Field(view, "_panel");
            Assert.AreEqual("Kit_Panel", panel.GetComponent<Image>().sprite.name);
            Assert.AreEqual("Kit_Header_Blue", panel.Find("Header").GetComponent<Image>().sprite.name);
            var close = (Button)Field(view, "_closeButton");
            Assert.AreEqual("Kit_Close", close.GetComponent<Image>().sprite.name);
            Assert.AreEqual(0, ((GameObject)Field(view, "_heroRoot")).transform.GetSiblingIndex(), "building artwork first");
            foreach (string b in new[] { "_startButton", "_finishButton" })
            {
                var button = (Button)Field(view, b);
                Assert.AreEqual(Selectable.Transition.SpriteSwap, button.transition, b);
                Assert.AreEqual("Kit_Button_Gray", button.spriteState.disabledSprite.name, b + " greys out when not available");
            }

            Assert.AreEqual("Kit_Button_Blue", ((Button)Field(view, "_startButton")).GetComponent<Image>().sprite.name);
            Assert.AreEqual("Kit_Button_Green", ((Button)Field(view, "_finishButton")).GetComponent<Image>().sprite.name);
            var max = (GameObject)Field(view, "_maxLevelLabel");
            Assert.AreEqual("Kit_Button_Gray", max.GetComponent<Image>().sprite.name, "MAX LEVEL is a grey plate");
            Assert.IsNotNull(Field(view, "_requirementsHint"));
            Assert.IsNotNull(Field(view, "_timeRow"));
            Assert.IsNotNull(Field(view, "_progressFill"));
        }

        [Test]
        public void Footer_TwoButtonsShare_OneIsCentredAndWide()
        {
            GameObject root = Go("Popup");
            var view = root.AddComponent<BaseBuildingPopupView>();
            Button start = Go("Start", root.transform).AddComponent<Button>();
            Button finish = Go("Finish", root.transform).AddComponent<Button>();
            var so = new SerializedObject(view);
            so.FindProperty("_startButton").objectReferenceValue = start;
            so.FindProperty("_finishButton").objectReferenceValue = finish;
            so.FindProperty("_footerPairWidth").floatValue = 410f;
            so.FindProperty("_footerHalfGap").floatValue = 218f;
            so.FindProperty("_footerSingleWidth").floatValue = 860f;
            so.ApplyModifiedPropertiesWithoutUndo();

            view.SetStart(true, true, "START");
            view.SetFinish(true, true, "FINISH 1");
            Assert.AreEqual(-218f, ((RectTransform)start.transform).anchoredPosition.x, 0.01f);
            Assert.AreEqual(218f, ((RectTransform)finish.transform).anchoredPosition.x, 0.01f);
            Assert.AreEqual(410f, ((RectTransform)start.transform).sizeDelta.x, 0.01f);

            view.SetStart(false, false, string.Empty); // under construction: FINISH NOW alone
            Assert.AreEqual(0f, ((RectTransform)finish.transform).anchoredPosition.x, 0.01f);
            Assert.AreEqual(860f, ((RectTransform)finish.transform).sizeDelta.x, 0.01f);
        }

        [Test]
        public void RequirementRow_Detailed_ShowsStateAmountBarAndGo()
        {
            var row = InScene<BaseBuildingPopupView>();
            var template = (BaseRequirementRowView)Field(row, "_requirementRowTemplate");
            BaseRequirementRowView copy = Object.Instantiate(template);
            _temp.Add(copy.gameObject);
            Transform t = copy.transform;

            copy.Bind(null, "Central Building", "Requires Level 2", null, -1f, false, () => { });
            Assert.AreEqual("Central Building", t.Find("Title").GetComponent<TMP_Text>().text);
            Assert.AreEqual("Requires Level 2", t.Find("Detail").GetComponent<TMP_Text>().text);
            Assert.IsFalse(t.Find("Amount").gameObject.activeSelf);
            Assert.IsFalse(t.Find("Track").gameObject.activeSelf);
            Assert.IsTrue(t.Find("Cross").gameObject.activeSelf);
            Assert.IsTrue(t.Find("GoButton").gameObject.activeSelf);
            Assert.IsFalse(t.Find("Label").gameObject.activeSelf, "the one-line label is not drawn twice");

            copy.Bind(null, "Wood", null, "0 / 10", 0f, false, null);
            Assert.AreEqual("0 / 10", t.Find("Amount").GetComponent<TMP_Text>().text);
            Assert.IsTrue(t.Find("Track").gameObject.activeSelf);
            Assert.AreEqual(0f, t.Find("Track/Fill").GetComponent<Image>().fillAmount, 0.001f);
            Assert.IsFalse(t.Find("GoButton").gameObject.activeSelf, "materials are fixed by playing, not by navigating");
            Assert.IsFalse(t.Find("IconTile").gameObject.activeSelf, "no icon - no empty tile");

            copy.Bind(null, "Wood", null, "10 / 10", 1f, true, null);
            Assert.IsTrue(t.Find("Check").gameObject.activeSelf);
            Assert.IsFalse(t.Find("Cross").gameObject.activeSelf);
        }

        [Test]
        public void RequirementRow_WithoutPremiumFields_FallsBackToOneLine()
        {
            GameObject go = Go("Row");
            var row = go.AddComponent<BaseRequirementRowView>();
            TMP_Text label = Go("Label", go.transform).AddComponent<TextMeshProUGUI>();
            var so = new SerializedObject(row);
            so.FindProperty("_label").objectReferenceValue = label;
            so.ApplyModifiedPropertiesWithoutUndo();
            row.Bind(null, "Wood", null, "3/10", 0.3f, false, null);
            Assert.AreEqual("3/10", label.text);
        }

        [Test]
        public void ObjectiveTracker_TitleCountBarAndArrow()
        {
            var view = InScene<BaseQuestTrackerView>();
            Transform body = ((GameObject)Field(view, "_root")).transform;
            Assert.AreEqual("BASE OBJECTIVE", body.Find("Header").GetComponent<TMP_Text>().text);
            Assert.AreEqual("Kit_Panel", body.GetComponent<Image>().sprite.name);

            BaseQuestTrackerView copy = Object.Instantiate(view);
            _temp.Add(copy.gameObject);
            copy.Bind("Build Central Building Lv. 1", 0, 1, () => { });
            Transform b = ((GameObject)Field(copy, "_root")).transform;
            Assert.AreEqual("0/1", ((TMP_Text)Field(copy, "_countText")).text);
            Assert.AreEqual("Build Central Building Lv. 1", ((TMP_Text)Field(copy, "_label")).text);
            Assert.IsTrue(((GameObject)Field(copy, "_chevron")).activeSelf);
            copy.Bind("Build Central Building Lv. 1", 1, 1, null);
            Assert.AreEqual(1f, ((Image)Field(copy, "_progressFill")).fillAmount, 0.001f);
            Assert.IsFalse(((GameObject)Field(copy, "_chevron")).activeSelf, "completed goal: nothing to focus");
            Assert.IsNotNull(b);
        }

        [Test]
        public void ObjectiveTracker_OldLayout_KeepsTheOneLineText()
        {
            GameObject go = Go("Tracker");
            var view = go.AddComponent<BaseQuestTrackerView>();
            TMP_Text label = Go("Label", go.transform).AddComponent<TextMeshProUGUI>();
            var so = new SerializedObject(view);
            so.FindProperty("_label").objectReferenceValue = label;
            so.ApplyModifiedPropertiesWithoutUndo();
            view.Bind("Build Patrol Post Lv. 1", 0, 1, null);
            Assert.AreEqual("Build Patrol Post Lv. 1 (0/1)", label.text);
        }

        [Test]
        public void EveryBuilding_HasArtworkFromItsOwnModel()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:BaseBuildingDefinition", new[] { "Assets/_Game/Data/Base" }))
            {
                var def = AssetDatabase.LoadAssetAtPath<BaseBuildingDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                Assert.IsNotNull(def.Icon, def.Id + " has popup artwork (menu Base/UI 0)");
                StringAssert.StartsWith("Assets/_Game/Art/Base/Icons/Buildings/", AssetDatabase.GetAssetPath(def.Icon), def.Id);
            }
        }
    }
}
