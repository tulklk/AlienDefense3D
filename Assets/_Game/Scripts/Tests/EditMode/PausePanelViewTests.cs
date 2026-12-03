using System.IO;
using AlienDefense.Combat;
using AlienDefense.Progression;
using AlienDefense.Save;
using AlienDefense.Settings;
using AlienDefense.UI;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.Tests.EditMode
{
    /// <summary>The pause panel's own behaviour: the three setting toggles flip the real settings (and flip back),
    /// and the damage leaders fill from CombatStatsService, biggest first.</summary>
    public class PausePanelViewTests
    {
        private string _testDirectory;
        private readonly System.Collections.Generic.List<GameObject> _objects = new System.Collections.Generic.List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            _testDirectory = Path.Combine(Application.temporaryCachePath, "PausePanelViewTests_" + System.Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _objects)
            {
                if (go != null)
                {
                    Object.DestroyImmediate(go);
                }
            }

            _objects.Clear();

            if (Directory.Exists(_testDirectory))
            {
                Directory.Delete(_testDirectory, recursive: true);
            }
        }

        [Test]
        public void SfxToggle_MutesAndRestoresSfxVolume()
        {
            SettingsService settings = CreateSettings();
            settings.SetSfxVolume(0.8f);
            (PausePanelView view, PanelParts parts) = CreateView();
            view.Bind(settings, null, null);

            parts.SfxButton.onClick.Invoke();
            Assert.AreEqual(0f, settings.Current.SfxVolume, "First tap mutes SFX.");

            parts.SfxButton.onClick.Invoke();
            Assert.Greater(settings.Current.SfxVolume, 0f, "Second tap brings SFX back.");
        }

        [Test]
        public void MusicToggle_MutesMusic_AndVibrationToggle_FlipsHaptics()
        {
            SettingsService settings = CreateSettings();
            settings.SetMusicVolume(0.6f);
            settings.SetHapticsEnabled(true);
            (PausePanelView view, PanelParts parts) = CreateView();
            view.Bind(settings, null, null);

            parts.MusicButton.onClick.Invoke();
            Assert.AreEqual(0f, settings.Current.MusicVolume);

            parts.VibrationButton.onClick.Invoke();
            Assert.IsFalse(settings.Current.HapticsEnabled);

            parts.VibrationButton.onClick.Invoke();
            Assert.IsTrue(settings.Current.HapticsEnabled);
        }

        [Test]
        public void DamageLeaders_PutTheBiggestOnGold_AndHideTheEmptyLabel()
        {
            var stats = new CombatStatsService();
            (PausePanelView view, PanelParts parts) = CreateView();

            try
            {
                var weak = new GameObject("WeakSource");
                var strong = new GameObject("StrongSource");
                _objects.Add(weak);
                _objects.Add(strong);

                Report(weak, 10f);
                Report(strong, 90f);

                view.Bind(null, null, new BattleDamageReport(stats));
                view.Refresh();

                Assert.AreEqual("90", parts.Slots[0].Value.text, "First place stands on the gold pedestal.");
                Assert.AreEqual("10", parts.Slots[1].Value.text);
                Assert.IsTrue(parts.Slots[0].Root.gameObject.activeSelf);
                Assert.IsTrue(parts.Slots[1].Root.gameObject.activeSelf);
                Assert.IsFalse(parts.Slots[2].Root.gameObject.activeSelf, "Only two sources: no bronze.");
                Assert.Greater(parts.Slots[0].Root.anchoredPosition.x, parts.Slots[1].Root.anchoredPosition.x,
                    "With two sources the pair is centred: second left, first right.");
                Assert.IsFalse(parts.EmptyLabel.activeSelf, "The empty label hides once something dealt damage.");
            }
            finally
            {
                stats.Dispose();
            }
        }

        [Test]
        public void DamageLeaders_WithoutDamage_ShowTheEmptyLabel()
        {
            var stats = new CombatStatsService();
            (PausePanelView view, PanelParts parts) = CreateView();

            try
            {
                view.Bind(null, null, new BattleDamageReport(stats));
                view.Refresh();

                Assert.IsTrue(parts.EmptyLabel.activeSelf);
                Assert.IsFalse(parts.Slots[0].Root.gameObject.activeSelf);
            }
            finally
            {
                stats.Dispose();
            }
        }

        [Test]
        public void StatisticsButton_OpensThePopup_WithEveryLiveSource()
        {
            var stats = new CombatStatsService();
            (PausePanelView view, PanelParts parts) = CreateView();

            try
            {
                var source = new GameObject("Blaster");
                _objects.Add(source);
                Report(source, 40f);

                view.Bind(null, null, new BattleDamageReport(stats));
                parts.StatisticsButton.onClick.Invoke();

                Assert.IsTrue(parts.Popup.IsOpen, "The chart button opens the shared popup over the pause panel.");
                Assert.AreEqual("All Damage: 40", parts.PopupTotal.text);
                Assert.AreEqual("100%", parts.PopupRowPercent.text);

                parts.Popup.HideImmediate();
                Assert.IsFalse(parts.Popup.IsOpen);
                Assert.IsTrue(view.gameObject.activeSelf, "Closing the popup leaves the pause panel open.");
            }
            finally
            {
                stats.Dispose();
            }
        }

        /// <summary>CombatStatsService listens to EnemyHealth's static damage event; raising it through a real
        /// EnemyHealth keeps the test honest about the path the game uses.</summary>
        private void Report(GameObject source, float amount)
        {
            var enemyObject = new GameObject("Enemy");
            _objects.Add(enemyObject);
            var health = enemyObject.AddComponent<AlienDefense.Enemies.EnemyHealth>();
            health.Initialize(10000f);
            health.TryApplyDamage(new DamageInfo(amount, source, Vector3.zero));
        }

        private SettingsService CreateSettings()
        {
            var repository = new SaveFileRepository(_testDirectory);
            var saveService = new SaveService(repository);
            PlayerProfileSaveData data = saveService.LoadOrCreateDefault(null, "level_01");
            return new SettingsService(new PlayerProfileService(saveService, data));
        }

        private struct SlotParts
        {
            public RectTransform Root;
            public TMP_Text Value;
        }

        private struct PanelParts
        {
            public Button SfxButton;
            public Button MusicButton;
            public Button VibrationButton;
            public GameObject EmptyLabel;
            public SlotParts[] Slots;
            public Button StatisticsButton;
            public DamageStatisticsPopupView Popup;
            public TMP_Text PopupTotal;
            public TMP_Text PopupRowPercent;
        }

        private (PausePanelView, PanelParts) CreateView()
        {
            var root = new GameObject("PausePanel");
            _objects.Add(root);
            var view = root.AddComponent<PausePanelView>();
            var so = new UnityEditor.SerializedObject(view);

            var parts = new PanelParts { Slots = new SlotParts[3] };
            parts.SfxButton = CreateToggle(root, so, "_sfxToggle", "Sfx");
            parts.MusicButton = CreateToggle(root, so, "_musicToggle", "Music");
            parts.VibrationButton = CreateToggle(root, so, "_vibrationToggle", "Vibration");

            // ---- podium
            var podium = new GameObject("Podium");
            podium.transform.SetParent(root.transform);
            var leaders = podium.AddComponent<DamageLeadersView>();
            var leadersSo = new UnityEditor.SerializedObject(leaders);
            var empty = new GameObject("Empty");
            empty.transform.SetParent(podium.transform);
            parts.EmptyLabel = empty;
            leadersSo.FindProperty("_emptyLabel").objectReferenceValue = empty;
            UnityEditor.SerializedProperty slots = leadersSo.FindProperty("_slots");
            slots.arraySize = parts.Slots.Length;
            for (int i = 0; i < parts.Slots.Length; i++)
            {
                var slotObject = new GameObject("Slot" + i, typeof(RectTransform));
                slotObject.transform.SetParent(podium.transform);
                var valueText = new GameObject("Value").AddComponent<TextMeshProUGUI>();
                valueText.transform.SetParent(slotObject.transform);

                UnityEditor.SerializedProperty slot = slots.GetArrayElementAtIndex(i);
                slot.FindPropertyRelative("Root").objectReferenceValue = slotObject.GetComponent<RectTransform>();
                slot.FindPropertyRelative("ValueText").objectReferenceValue = valueText;
                parts.Slots[i] = new SlotParts { Root = slotObject.GetComponent<RectTransform>(), Value = valueText };
            }

            leadersSo.ApplyModifiedPropertiesWithoutUndo();
            so.FindProperty("_leaders").objectReferenceValue = leaders;

            // ---- statistics button + popup (one row)
            var statsButton = new GameObject("StatsButton").AddComponent<Button>();
            statsButton.transform.SetParent(root.transform);
            parts.StatisticsButton = statsButton;
            so.FindProperty("_statisticsButton").objectReferenceValue = statsButton;

            var popupObject = new GameObject("Popup");
            _objects.Add(popupObject);
            var popup = popupObject.AddComponent<DamageStatisticsPopupView>();
            var popupSo = new UnityEditor.SerializedObject(popup);
            var total = new GameObject("Total").AddComponent<TextMeshProUGUI>();
            total.transform.SetParent(popupObject.transform);
            var row = new GameObject("Row");
            row.transform.SetParent(popupObject.transform);
            var percent = new GameObject("Percent").AddComponent<TextMeshProUGUI>();
            percent.transform.SetParent(row.transform);
            popupSo.FindProperty("_totalText").objectReferenceValue = total;
            UnityEditor.SerializedProperty rows = popupSo.FindProperty("_rows");
            rows.arraySize = 1;
            rows.GetArrayElementAtIndex(0).FindPropertyRelative("Root").objectReferenceValue = row;
            rows.GetArrayElementAtIndex(0).FindPropertyRelative("PercentText").objectReferenceValue = percent;
            popupSo.ApplyModifiedPropertiesWithoutUndo();
            popupObject.SetActive(false);
            parts.Popup = popup;
            parts.PopupTotal = total;
            parts.PopupRowPercent = percent;
            so.FindProperty("_statisticsPopup").objectReferenceValue = popup;

            so.ApplyModifiedPropertiesWithoutUndo();
            return (view, parts);
        }

        private static Button CreateToggle(GameObject root, UnityEditor.SerializedObject so, string property, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform);
            var image = go.AddComponent<Image>();
            var button = go.AddComponent<Button>();
            UnityEditor.SerializedProperty toggle = so.FindProperty(property);
            toggle.FindPropertyRelative("Button").objectReferenceValue = button;
            toggle.FindPropertyRelative("Icon").objectReferenceValue = image;
            return button;
        }
    }
}
