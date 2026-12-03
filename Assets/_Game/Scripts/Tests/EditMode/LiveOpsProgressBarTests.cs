using System.Collections.Generic;
using AlienDefense.UI.LiveOps;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AlienDefense.Tests.EditMode
{
    /// <summary>Final QA BUG-007: progress bars driven by fillAmount must span the whole track, and hiding a bar must hide its track too
    /// (the Clan / Arena / Season Pass panels showed empty tracks; a full boss bar filled only half its width).</summary>
    public class LiveOpsProgressBarTests
    {
        private const string ScenePath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        private const string HudPath = "Assets/_Game/Prefabs/UI/LiveOps/ModeBattleHud.prefab";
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

        [Test]
        public void Phase5Bars_HideTheWholeTrack_AndFillTheFullWidth()
        {
            var views = new List<Component>();
            foreach (GameObject root in _scene.GetRootGameObjects())
            {
                views.AddRange(root.GetComponentsInChildren<Phase5PanelView>(true));
                views.AddRange(root.GetComponentsInChildren<Phase5RowView>(true));
            }

            Assert.AreEqual(6, views.Count, "Clan, Arena and Season Pass panels + their row templates");
            foreach (Component view in views)
            {
                var so = new SerializedObject(view);
                var root = so.FindProperty("_progressRoot").objectReferenceValue as GameObject;
                var fill = so.FindProperty("_progressFill").objectReferenceValue as Image;
                Assert.IsNotNull(root, view.name);
                Assert.IsNotNull(fill, view.name);
                Assert.AreNotSame(fill.gameObject, root, view.name + ": the progress root must be the track, not the fill");
                Assert.IsTrue(fill.transform.IsChildOf(root.transform), view.name);
                AssertFullWidth(fill, view.name);
            }
        }

        [Test]
        public void ModeBattleHud_BossBar_FillsTheFullWidth()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HudPath);
            var hud = prefab.GetComponentInChildren<ModeBattleHudView>(true);
            var fill = new SerializedObject(hud).FindProperty("_bossFill").objectReferenceValue as Image;
            Assert.IsNotNull(fill);
            AssertFullWidth(fill, "boss bar");
        }

        private static void AssertFullWidth(Image fill, string name)
        {
            Assert.AreEqual(Image.Type.Filled, fill.type, name);
            Assert.AreEqual(Image.FillMethod.Horizontal, fill.fillMethod, name);
            Assert.AreEqual(Vector2.zero, fill.rectTransform.anchorMin, name);
            Assert.AreEqual(Vector2.one, fill.rectTransform.anchorMax, name + ": a fillAmount bar anchored to half the track tops out at 50%");
        }
    }
}
