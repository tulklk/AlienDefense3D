using System.IO;
using System.Linq;
using AlienDefense.EditorTools.Galactic;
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
    /// <summary>Galactic Rankings premium UI V2.0: shared kit chrome, official trophy, readable OPEN SLOT podium places,
    /// release-safe "PROPOSED" notes, rank badge fallback. Reads the saved MainMenu scene only (never saved).</summary>
    public class GalacticRankingsPremiumUiTests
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

        private T Find<T>() where T : Object => Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .First(o => (o as Component).gameObject.scene == _scene);

        [Test]
        public void Chrome_UsesTheSharedKit_AndTheOfficialTrophy()
        {
            var view = Find<LeaderboardPanelView>();
            Transform w = view.transform.Find("SafeFrame/Window");
            Assert.AreEqual("Kit_Panel", w.GetComponent<Image>().sprite.name);
            Assert.AreEqual("Kit_Header_Blue", w.Find("Header").GetComponent<Image>().sprite.name);
            Assert.IsNotNull(w.Find("Header/CloseButton"), "red close inside the header bar");
            Assert.IsFalse(w.Find("Scanlines").gameObject.activeSelf, "no scanlines");
            string trophy = AssetDatabase.GetAssetPath(w.Find("Header/HeaderIcon").GetComponent<Image>().sprite);
            Assert.AreEqual(AssetDatabase.GetAssetPath(GalacticRankingsPremium.Trophy()), trophy);
            StringAssert.DoesNotContain("Gal_Trophy", trophy, "official transparent trophy, not the old tile");
            var so = new SerializedObject(view);
            Assert.AreEqual("Kit_Tab_Active", ((Sprite)so.FindProperty("_tabActive").objectReferenceValue).name);
            Assert.AreEqual("Kit_Tab_Idle", ((Sprite)so.FindProperty("_tabIdle").objectReferenceValue).name);
            Transform rail = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .First(t => t.name == "LeaderboardButton" && t.gameObject.scene == _scene);
            Assert.AreEqual(trophy, AssetDatabase.GetAssetPath(rail.Find("Icon").GetComponent<Image>().sprite), "MainMenu Ranks icon = same trophy");
        }

        [Test]
        public void Podium_EmptyPlaces_ReadOpenSlot_NotTinyAwaitingText()
        {
            foreach (LeaderboardPodiumView podium in Object.FindObjectsByType<LeaderboardPodiumView>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(p => p.gameObject.scene == _scene))
            {
                for (int i = 1; i <= 3; i++)
                {
                    var t = podium.transform.Find("Place_" + i + "/Empty/Text").GetComponent<TextMeshProUGUI>();
                    Assert.AreEqual("OPEN SLOT", t.text);
                    Assert.GreaterOrEqual(t.fontSize, 22f);
                    Assert.IsNull(t.GetComponent<AlienDefense.UI.Localization.LocalizedLabel>(), "the runtime table never puts the tiny text back");
                }
            }
        }

        private static (float min, float max) YRange(Transform t)
        {
            var c = new Vector3[4];
            ((RectTransform)t).GetWorldCorners(c);
            return (c[0].y, c[1].y);
        }

        [Test]
        public void Podium_OfficialArt_TextRowsInsideTheCard_NoDuplicateMedalOrCrown()
        {
            string[] art = { "Gold", "Silver", "Bronze" };
            foreach (LeaderboardPodiumView podium in Object.FindObjectsByType<LeaderboardPodiumView>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(p => p.gameObject.scene == _scene))
            {
                Assert.IsNull(new SerializedObject(podium).FindProperty("_crown").objectReferenceValue, "the gold podium art carries the crown");
                float[] x = new float[3];
                for (int i = 0; i < 3; i++)
                {
                    var col = (RectTransform)podium.transform.Find("Place_" + (i + 1));
                    x[i] = col.anchoredPosition.x;
                    string official = GalacticRankingsPremium.ArtRoot + "/Podiums/T_Ranking_Podium_" + art[i] + ".png";
                    if (File.Exists(official)) Assert.AreEqual(official, AssetDatabase.GetAssetPath(col.Find("Pedestal").GetComponent<Image>().sprite));
                    foreach (string dup in new[] { "Medal", "Crown" })
                    {
                        if (col.Find(dup) is Transform d) Assert.IsFalse(d.gameObject.activeSelf, $"{podium.name} place {i + 1}: {dup} off (numeral / crown are in the art)");
                    }

                    (float min, float max) card = YRange(col.Find("Platform")), name = YRange(col.Find("Filled/Name")), score = YRange(col.Find("Filled/Score"));
                    const float eps = 0.01f;
                    Assert.GreaterOrEqual(name.min, score.max - eps, $"{podium.name} place {i + 1}: name above the score, no overlap");
                    Assert.GreaterOrEqual(score.min, card.min - eps, "score inside the card");
                    Assert.LessOrEqual(name.max, card.max + eps, "name inside the card");
                    Transform detail = col.Find("Filled/Detail");
                    if (detail.gameObject.activeSelf)
                    {
                        (float min, float max) you = YRange(detail);
                        Assert.GreaterOrEqual(name.min, you.max - eps, "YOU line below the name");
                        Assert.GreaterOrEqual(you.min, score.max - eps, "YOU line above the score");
                    }
                }

                Assert.IsTrue(x[1] < x[0] && x[0] < x[2], "order 2 - 1 - 3");
                Assert.Greater(((RectTransform)podium.transform.Find("Place_1/Platform")).sizeDelta.y, ((RectTransform)podium.transform.Find("Place_2/Platform")).sizeDelta.y, "first place stands taller");
            }
        }

        [Test]
        public void SeasonCarousel_PackedToTheEdges_ScrollClampedAtBothEnds()
        {
            var gallery = Find<LeaderboardPanelView>().SeasonGallery;
            var so = new SerializedObject(gallery);
            Assert.IsTrue(so.FindProperty("_clampToEdges").boolValue);
            var content = (RectTransform)so.FindProperty("_content").objectReferenceValue;
            SerializedProperty cards = so.FindProperty("_cards");
            var first = (RectTransform)cards.GetArrayElementAtIndex(0).FindPropertyRelative("Root").objectReferenceValue;
            var last = (RectTransform)cards.GetArrayElementAtIndex(cards.arraySize - 1).FindPropertyRelative("Root").objectReferenceValue;
            float left = first.anchoredPosition.x - first.rect.width * first.pivot.x;
            float right = content.rect.width - (last.anchoredPosition.x + last.rect.width * (1f - last.pivot.x));
            Assert.AreEqual(18f, left, 1f, "no half-viewport gap before Bronze");
            Assert.AreEqual(18f, right, 1f, "no half-viewport gap after Cosmic Legend");

            var contentX = typeof(SeasonTierGalleryView).GetMethod("ContentXFor", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var viewport = ((ScrollRect)so.FindProperty("_scroll").objectReferenceValue).viewport;
            float min = Mathf.Min(0f, viewport.rect.width - content.rect.width);
            for (int i = 0; i < cards.arraySize; i++)
            {
                float x = (float)contentX.Invoke(gallery, new object[] { i });
                Assert.That(x, Is.InRange(min - 0.01f, 0.01f), $"card {i}: the strip never scrolls past its ends");
                var root = (RectTransform)cards.GetArrayElementAtIndex(i).FindPropertyRelative("Root").objectReferenceValue;
                float l = root.anchoredPosition.x - root.rect.width * root.pivot.x + x, r = l + root.rect.width;
                Assert.That(l >= -0.01f && r <= viewport.rect.width + 0.01f, $"card {i}: the selected rank stays fully visible");
            }

            Assert.AreEqual(0f, (float)contentX.Invoke(gallery, new object[] { 0 }), 0.01f, "Bronze: strip starts at the left edge");
            Assert.AreEqual(min, (float)contentX.Invoke(gallery, new object[] { cards.arraySize - 1 }), 0.01f, "Cosmic Legend: strip ends at the right edge");
        }

        [Test]
        public void ProposedNotes_OffUnlessQaOptsIn_NeverInRelease()
        {
            var presenter = Find<LeaderboardPresenter>();
            Assert.IsFalse(presenter.ShowProposedTags, "no 'PROPOSED' in player-facing UI unless the QA flag is ticked");
        }

        [Test]
        public void RankBadges_OfficialArtWhenDelivered_ElseTheExistingBadge()
        {
            var gallery = Find<LeaderboardPanelView>().SeasonGallery;
            SerializedProperty icons = new SerializedObject(gallery).FindProperty("_tierIcons");
            Assert.AreEqual(8, icons.arraySize, "indexed by SeasonRankTier: Unranked + seven ranks");
            for (int i = 0; i < GalacticRankingsPremium.BadgeNames.Length; i++)
            {
                var s = icons.GetArrayElementAtIndex(i + 1).objectReferenceValue as Sprite; // Bronze = SeasonRankTier 1
                Assert.IsNotNull(s, GalacticRankingsPremium.BadgeNames[i] + " has a badge");
                string official = GalacticRankingsPremium.BadgeDir + "/T_Ranking_" + GalacticRankingsPremium.BadgeNames[i] + ".png";
                if (File.Exists(official)) Assert.AreEqual(official, AssetDatabase.GetAssetPath(s));
            }
        }
    }
}
