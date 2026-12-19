using System.Collections.Generic;
using System.Linq;
using AlienDefense.Towers;
using AlienDefense.UI.Defense;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AlienDefense.Tests.EditMode
{
    /// <summary>Galactic Defense V2 (menu AlienDefense/Setup/Defense UI 1): official stat icons bound by stat meaning, the
    /// built popup / collection layout and the presentation helpers. Stats, costs and the upgrade flow are not touched.</summary>
    public sealed class DefensePremiumUiTests
    {
        private const string ScenePath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        private const string IconDir = "Assets/_Game/Art/StatIconsPack/StatIcons/";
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

        private static Sprite Pack(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(IconDir + "T_DefenseStat_" + name + ".png");

        private static Object Field(Object o, string name) => new SerializedObject(o).FindProperty(name)?.objectReferenceValue;

        private DefenseStatIcons Icons()
        {
            var presenter = InScene<DefenseScreenPresenter>();
            var so = new SerializedObject(presenter);
            SerializedProperty p = so.FindProperty("_statIcons");
            var icons = new DefenseStatIcons();
            foreach (System.Reflection.FieldInfo f in typeof(DefenseStatIcons).GetFields())
            {
                if (f.FieldType == typeof(Sprite)) f.SetValue(icons, p.FindPropertyRelative(f.Name)?.objectReferenceValue as Sprite);
            }

            return icons;
        }

        private static TowerDefinition Tower(string id)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:TowerDefinition", new[] { "Assets/_Game/Data/Towers" }))
            {
                var t = AssetDatabase.LoadAssetAtPath<TowerDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (t != null && t.Id == id) return t;
            }

            Assert.Fail(id + " not found");
            return null;
        }

        private List<DefenseStat> Stats(string towerId)
        {
            var entry = new DefenseEntry { IsUnlocked = true };
            var config = AssetDatabase.LoadAssetAtPath<DefenseMetaConfig>("Assets/_Game/Data/Towers/DefenseMetaConfig.asset");
            DefenseStatBuilder.BuildTower(entry, Tower(towerId), 0, config, 1.5f, Icons());
            return entry.Core.Concat(entry.Full).ToList();
        }

        private static Sprite IconOf(List<DefenseStat> stats, string label)
        {
            DefenseStat s = stats.FirstOrDefault(x => x.Label == label);
            Assert.IsNotNull(s.Label, "stat '" + label + "' exists");
            return s.Icon;
        }

        [Test]
        public void EveryIconSlot_IsBoundToAnOfficialPackSprite()
        {
            var so = new SerializedObject(InScene<DefenseScreenPresenter>());
            SerializedProperty icons = so.FindProperty("_statIcons");
            foreach (var (field, icon) in AlienDefense.EditorTools.DefenseUi.DefensePremiumUi.IconMap)
            {
                Sprite expected = Pack(icon);
                Assert.IsNotNull(expected, icon + " sprite exists");
                Assert.AreEqual(expected, icons.FindPropertyRelative(field).objectReferenceValue, field + " -> " + icon);
            }
        }

        [Test]
        public void Singularity_UsesGravity_NotFreeze_AndRadiusRing()
        {
            List<DefenseStat> s = Stats("tower_singularity");
            Assert.AreEqual(Pack("SlowingGravity"), IconOf(s, DefenseStrings.SlowingGravity));
            Assert.AreNotEqual(Pack("FreezeChance"), IconOf(s, DefenseStrings.SlowingGravity));
            Assert.AreEqual(Pack("Radius"), IconOf(s, DefenseStrings.Radius));
            Assert.AreEqual(Pack("FieldDuration"), IconOf(s, DefenseStrings.FieldDuration));
            StringAssert.StartsWith("-", s.First(x => x.Label == DefenseStrings.SlowingGravity).Value, "the minus sign stays");
        }

        [Test]
        public void SpecialTowers_UseTheirOwnMotifs()
        {
            List<DefenseStat> tesla = Stats("tower_arc_tesla");
            Assert.AreEqual(Pack("ShotDamage"), IconOf(tesla, DefenseStrings.ShotDamage));
            Assert.AreEqual(Pack("ChainDamage"), IconOf(tesla, DefenseStrings.ChainDamage));
            Assert.AreEqual(Pack("AttackInterval"), IconOf(tesla, DefenseStrings.AttackInterval));
            Assert.AreEqual(Pack("ChainTargets"), IconOf(Stats("tower_storm_coil"), DefenseStrings.ChainTargets));
            List<DefenseStat> quantum = Stats("tower_quantum_missile");
            Assert.AreEqual(Pack("MissileDamage"), IconOf(quantum, DefenseStrings.MissileDamage));
            Assert.AreEqual(Pack("SplashDamage"), IconOf(quantum, DefenseStrings.SplashDamage));
            List<DefenseStat> cryo = Stats("tower_cryo");
            Assert.AreEqual(Pack("FreezeChance"), IconOf(cryo, DefenseStrings.FreezeChance));
            Assert.AreEqual(Pack("FreezeDuration"), IconOf(cryo, DefenseStrings.FreezeDurationLabel));
            List<DefenseStat> reactor = Stats("tower_plasma_reactor");
            Assert.AreEqual(Pack("PulseInterval"), IconOf(reactor, DefenseStrings.PulseInterval));
            Assert.AreEqual(Pack("Radius"), IconOf(reactor, DefenseStrings.Radius));
            Assert.AreEqual(Pack("DOTDamage"), IconOf(Stats("tower_bloom"), DefenseStrings.DotDamage));
            Assert.AreEqual(Pack("CriticalDamage"), IconOf(tesla, DefenseStrings.CritDamageShort));
        }

        [Test]
        public void MissingSpecificIcon_FallsBackToTheSharedSlot()
        {
            var shared = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), Vector2.zero);
            Assert.AreEqual(shared, DefenseStatIcons.Or(null, shared));
            Assert.IsNull(DefenseStatIcons.Or(null, null), "no crash when both are missing");
            Object.DestroyImmediate(shared);
        }

        [Test]
        public void BlockReason_FollowsTheRealUpgradeCheck()
        {
            var e = new DefenseEntry { IsUnlocked = true, UpgradeCheck = MetaUpgradeResult.InsufficientCards };
            Assert.AreEqual(DefenseStrings.NotEnoughCards, TowerDetailPopupView.BlockReason(e, true, false));
            Assert.AreEqual(DefenseStrings.NotEnoughBoth, TowerDetailPopupView.BlockReason(e, false, false));
            e.UpgradeCheck = MetaUpgradeResult.InsufficientCoins;
            Assert.AreEqual(DefenseStrings.NotEnoughCoins, TowerDetailPopupView.BlockReason(e, false, true));
            e.UpgradeCheck = MetaUpgradeResult.Success;
            Assert.IsNull(TowerDetailPopupView.BlockReason(e, true, true));
            e.UpgradeCheck = MetaUpgradeResult.Locked;
            Assert.AreEqual(DefenseStrings.NotOwned, TowerDetailPopupView.BlockReason(e, true, true));
            e.UpgradeCheck = MetaUpgradeResult.Invalid;
            Assert.AreEqual(DefenseStrings.UpgradeUnavailable, TowerDetailPopupView.BlockReason(e, true, true));
            var locked = new DefenseEntry { IsUnlocked = false };
            Assert.AreEqual(DefenseStrings.NotEnoughCoins, TowerDetailPopupView.BlockReason(locked, false, true));
        }

        [Test]
        public void Formatting_KeepsSmallDecimalsAndThePercentSign()
        {
            Assert.AreEqual("0.15s", DefenseStatBuilder.Seconds(0.15f));
            Assert.AreEqual("2.2s", DefenseStatBuilder.Seconds(2.2f));
            Assert.AreEqual("35%", DefenseStatBuilder.Percent(0.35f));
        }

        [Test]
        public void Popup_IsBuiltInTheSharedKit()
        {
            var view = InScene<TowerDetailPopupView>();
            var panel = (RectTransform)Field(view, "_panel");
            Assert.AreEqual("Kit_Panel", panel.Find("Frame").GetComponent<Image>().sprite.name);
            Assert.AreEqual("Kit_Header_Blue", panel.Find("TitleBar").GetComponent<Image>().sprite.name);
            Assert.AreEqual("Kit_Close", ((Button)Field(view, "_closeButton")).GetComponent<Image>().sprite.name);
            Assert.AreEqual("Kit_Button_Green", ((Sprite)Field(view, "_tabSelected")).name);
            Assert.AreEqual("Kit_Button_Blue", ((Sprite)Field(view, "_tabNormal")).name);
            Assert.AreEqual("Kit_Button_Green", ((Sprite)Field(view, "_levelUpReadySprite")).name);
            Assert.AreEqual("Kit_Button_Gray", ((Sprite)Field(view, "_levelUpBlockedSprite")).name);
            Assert.IsNotNull(Field(view, "_coinBar"));
            Assert.IsNotNull(Field(view, "_cardBar"));
            Assert.IsNotNull(Field(view, "_reasonText"));
            Assert.IsNotNull(Field(view, "_aboutTraitsRoot"), "About shows Combat Characteristics");
            Assert.AreEqual(3, new SerializedObject(view).FindProperty("_tabButtons").arraySize, "CORE / FULL / ABOUT only");
            SerializedProperty arrows = new SerializedObject(view).FindProperty("_arrowYByPage");
            Assert.AreEqual(3, arrows.arraySize, "arrow height per page");
            Assert.Greater(arrows.GetArrayElementAtIndex(1).floatValue, -300f, "Full Stats: arrows beside the heading, above the stat grid");
            Assert.IsNotNull(Field(view, "_bonusPlate"), "the bonus plate hides with the bonus line (UFO Base has none)");
        }

        [Test]
        public void Collection_GetCardScrollsAboveTheBottomNavigation()
        {
            var view = InScene<DefenseScreenView>();
            Transform content = view.transform.Find("DefenseRoot/Scroll/Viewport/Content");
            Assert.GreaterOrEqual(content.GetComponent<VerticalLayoutGroup>().padding.bottom, 300, "bottom padding clears the nav bar");
            Assert.AreEqual("Kit_Header_Blue", content.Find("Title/Bar").GetComponent<Image>().sprite.name);
            Assert.AreEqual("Kit_Button_Green", content.Find("GetCards/Button").GetComponent<Image>().sprite.name);
            Assert.AreEqual(Pack("CriticalDamage"), content.Find("CritPanel/Row/Icon").GetComponent<Image>().sprite);
        }

        [Test]
        public void StatIcons_ImportAsSmallClampedSprites()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { IconDir.TrimEnd('/') }))
            {
                var ti = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid));
                Assert.AreEqual(TextureImporterType.Sprite, ti.textureType, ti.assetPath);
                Assert.AreEqual(256, ti.maxTextureSize, ti.assetPath);
                Assert.IsFalse(ti.mipmapEnabled, ti.assetPath);
            }
        }
    }
}
