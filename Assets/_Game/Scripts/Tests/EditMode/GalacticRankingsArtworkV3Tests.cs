using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using AlienDefense.EditorTools.Galactic;
using AlienDefense.Leaderboards;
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
    /// <summary>Galactic Rankings V3.0 official artwork: badge per stable rank id, medal / podium per real place, state
    /// icons, protected owner PNGs, idempotent builder, no runtime AssetDatabase. Opens MainMenu additively and never saves
    /// it (changes made by the view calls below stay in memory only).</summary>
    public class GalacticRankingsArtworkV3Tests
    {
        private const string ScenePath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        private static readonly string Root = GalacticRankingsPremium.ArtRoot;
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

        private static Sprite Art(string file) => AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/" + file);

        private static T Field<T>(Object o, string name) where T : Object => new SerializedObject(o).FindProperty(name).objectReferenceValue as T;

        private static SeasonTierCardModel[] Models(SeasonRankTier current, bool standing)
        {
            var m = new SeasonTierCardModel[7];
            for (int i = 0; i < 7; i++)
            {
                var tier = (SeasonRankTier)(i + 1);
                m[i] = new SeasonTierCardModel
                {
                    Tier = tier, ShortName = tier.ToString().ToUpperInvariant(), FullName = tier + " (test)", Requirement = "fixture",
                    Reached = standing && tier <= current, Current = standing && tier == current,
                };
            }

            return m;
        }

        // ------------------------------------------------------------------ rank badges (tests 1-9)

        [Test]
        public void RankBadges_EveryStableRankId_ResolvesItsOwnOfficialBadge_Everywhere()
        {
            var view = Find<LeaderboardPanelView>();
            SeasonTierGalleryView gallery = view.SeasonGallery;
            SerializedProperty promo = new SerializedObject(view.Promotion).FindProperty("_tierEmblems");
            foreach (SeasonRankTier tier in new[] { SeasonRankTier.Bronze, SeasonRankTier.Silver, SeasonRankTier.Gold, SeasonRankTier.Platinum, SeasonRankTier.Diamond, SeasonRankTier.GalacticElite, SeasonRankTier.CosmicLegend })
            {
                string expected = Root + "/RankBadges/T_Ranking_" + tier + ".png"; // by the stable enum id, never by file order / colour
                Assert.AreEqual(expected, AssetDatabase.GetAssetPath(gallery.IconFor(tier)), tier + ": carousel + detail");
                Assert.AreEqual(expected, AssetDatabase.GetAssetPath(promo.GetArrayElementAtIndex((int)tier).objectReferenceValue), tier + ": promotion popup");
            }

            Assert.AreEqual(7, Enumerable.Range(1, 7).Select(i => gallery.IconFor((SeasonRankTier)i)).Distinct().Count(), "seven different badges");
        }

        [Test]
        public void RankBadges_UnknownTier_SafeFallback_NoBlankOrWrongBadge()
        {
            SeasonTierGalleryView gallery = Find<LeaderboardPanelView>().SeasonGallery;
            Assert.IsNull(gallery.IconFor((SeasonRankTier)99));
            Assert.IsNull(gallery.IconFor(SeasonRankTier.Unranked), "Unranked never borrows a rank badge");
            var unknown = new[] { new SeasonTierCardModel { Tier = (SeasonRankTier)99, ShortName = "?", FullName = "?", Requirement = "?" } };
            gallery.SetTiers(unknown, false);
            var icon = Field<Image>(gallery, "_detailIcon");
            Assert.IsFalse(icon.enabled, "no white square and no other rank's badge");
            gallery.SetTiers(Models(SeasonRankTier.Unranked, false), false);
            Assert.IsTrue(icon.enabled);
        }

        // ------------------------------------------------------------------ detail (tests 10, 11)

        [Test]
        public void RankDetail_FollowsTheSelectedCard_StateIconsFromRealStanding_PreviewChangesNothing()
        {
            SeasonTierGalleryView gallery = Find<LeaderboardPanelView>().SeasonGallery;
            SeasonTierCardModel[] models = Models(SeasonRankTier.Gold, true);
            SeasonTierCardModel[] before = (SeasonTierCardModel[])models.Clone();
            gallery.SetTiers(models, false);
            Assert.AreEqual(2, gallery.Selected, "opens on the player's current tier (Gold)");
            var icon = Field<Image>(gallery, "_detailIcon");
            var stateIcon = Field<Image>(gallery, "_detailStateIcon");
            for (int i = 0; i < 7; i++)
            {
                gallery.Select(i, false);
                Assert.AreEqual(gallery.IconFor(models[i].Tier), icon.sprite, "detail badge = selected card " + i);
                Assert.AreEqual(Color.white, icon.color, "official art is not tinted");
                string expected = i <= 2 ? "T_Ranking_Completed" : "T_Ranking_Locked";
                Assert.AreEqual(expected, stateIcon.sprite.name, "state icon for card " + i);
            }

            CollectionAssert.AreEqual(before, models, "previewing ranks never changes the standing data");
            gallery.SetTiers(Models(SeasonRankTier.Unranked, false), false);
            Assert.AreEqual("T_Ranking_NotEarned", stateIcon.sprite.name, "no season standing: not earned yet (no lock, no check)");
        }

        // ------------------------------------------------------------------ medals / podium (tests 12-17, 26)

        [Test]
        public void RowMedals_TopThreeOnly_RecycledRowKeepsNoStaleMedal()
        {
            LeaderboardRecycledList list = Find<LeaderboardPanelView>().GlobalList;
            var template = Field<LeaderboardRowView>(list, "_template");
            LeaderboardRowView row = Object.Instantiate(template, template.transform.parent);
            try
            {
                var medal = Field<Image>(row, "_medal");
                var rank = Field<TMP_Text>(row, "_rankText");
                string[] files = { "Medals/T_Ranking_Medal_Gold.png", "Medals/T_Ranking_Medal_Silver.png", "Medals/T_Ranking_Medal_Bronze.png" };
                for (int place = 1; place <= 3; place++)
                {
                    row.Bind(0, new LeaderboardEntry { Rank = place, Score = 1000 }, null, "Fixture", string.Empty, null, true);
                    Assert.IsTrue(medal.gameObject.activeSelf);
                    Assert.AreEqual(Art(files[place - 1]), medal.sprite, "place " + place);
                    Assert.IsFalse(rank.gameObject.activeSelf, "the medal carries the numeral - no TMP number on it");
                }

                row.Bind(0, new LeaderboardEntry { Rank = 7, Score = 10 }, null, "Fixture", string.Empty, null, true); // the same row reused
                Assert.IsFalse(medal.gameObject.activeSelf, "rank 4+ never shows a top-three medal");
                Assert.IsTrue(rank.gameObject.activeSelf);
                Assert.AreEqual("7", rank.text);
            }
            finally
            {
                Object.DestroyImmediate(row.gameObject);
            }
        }

        [Test]
        public void StickyBar_MedalOnlyForARealTopThreePlace()
        {
            var view = Find<LeaderboardPanelView>();
            var medal = Field<Image>(view, "_stickyMedal");
            var rank = Field<TMP_Text>(view, "_stickyRank");
            view.SetSticky("#2", null, "Me", "", "1,000", 2);
            Assert.IsTrue(medal.gameObject.activeSelf);
            Assert.AreEqual(Art("Medals/T_Ranking_Medal_Silver.png"), medal.sprite);
            Assert.IsFalse(rank.gameObject.activeSelf);
            view.SetSticky("#57", null, "Me", "", "10", 57);
            Assert.IsFalse(medal.gameObject.activeSelf);
            Assert.AreEqual("#57", rank.text);
            view.SetSticky("-", null, "Me", "UNRANKED", "-");
            Assert.IsFalse(medal.gameObject.activeSelf, "unranked: no medal");
            Assert.IsTrue(rank.gameObject.activeSelf);
        }

        [Test]
        public void Podium_PlaceDecidesTheArt_EmptySlotsShowNoFakePlayer()
        {
            string[] art = { "Gold", "Silver", "Bronze" };
            foreach (LeaderboardPodiumView podium in Object.FindObjectsByType<LeaderboardPodiumView>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(p => p.gameObject.scene == _scene))
            {
                for (int place = 0; place < 3; place++)
                {
                    Transform col = podium.transform.Find("Place_" + (place + 1));
                    Assert.AreEqual(Art("Podiums/T_Ranking_Podium_" + art[place] + ".png"), col.Find("Pedestal").GetComponent<Image>().sprite, "real place " + (place + 1));
                    podium.SetEmpty(place);
                    Assert.IsFalse(col.Find("Filled").gameObject.activeSelf, "no name / score / avatar for a place nobody holds");
                    Assert.IsTrue(col.Find("Empty").gameObject.activeSelf);
                    Assert.IsFalse(col.GetComponentsInChildren<Image>(false).Any(i => i.sprite != null && i.sprite.name.StartsWith("T_Ranking_Medal")), "no medal for an empty place");
                    Sprite avatar = Art("Season/T_Ranking_EmptyUFO.png");
                    podium.SetSlot(place, avatar, "Fixture", "1", string.Empty);
                    var slotAvatar = new SerializedObject(podium).FindProperty("_slots").GetArrayElementAtIndex(place).FindPropertyRelative("Avatar").objectReferenceValue as Image;
                    Assert.AreEqual(avatar, slotAvatar.sprite, "the given portrait / level art is shown as is (no frame or badge replaces it)");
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
        public void NetworkCard_RowsStack_RetryNeverCoversTheMessage()
        {
            Transform net = Find<LeaderboardPanelView>().transform.Find("SafeFrame/Window/GlobalPage/NetworkCard");
            (float min, float max) card = YRange(net), icon = YRange(net.Find("Offline")), title = YRange(net.Find("Title")), msg = YRange(net.Find("Message")), retry = YRange(net.Find("Retry"));
            const float eps = 0.01f;
            Assert.GreaterOrEqual(icon.min, title.max - eps, "icon above the title");
            Assert.GreaterOrEqual(title.min, msg.max - eps, "title above the message");
            Assert.GreaterOrEqual(msg.min, retry.max - eps, "message above the RETRY button (was covered before V3)");
            Assert.GreaterOrEqual(retry.min, card.min - eps, "button inside the card");
        }

        // ------------------------------------------------------------------ season state art (test 20)

        [Test]
        public void SeasonHero_ArtFollowsTheRealState()
        {
            SeasonTierGalleryView gallery = Find<LeaderboardPanelView>().SeasonGallery;
            var emblem = Field<Image>(gallery, "_heroEmblem");
            var status = Field<Image>(gallery, "_heroStatusIcon");
            var dot = Field<Image>(gallery, "_heroStatusDot");
            gallery.SetHero(new SeasonHeroModel { State = SeasonScreenState.ComingSoon, Title = "T", Status = "S", Message = "M" });
            Assert.AreEqual(Art("Season/T_Ranking_SeasonEmblem.png"), emblem.sprite);
            Assert.IsFalse(status.gameObject.activeSelf, "coming soon: no countdown icon (no countdown runs)");
            Assert.IsTrue(dot.enabled);
            gallery.SetHero(new SeasonHeroModel { State = SeasonScreenState.Upcoming, Title = "T", Status = "S", Message = "M" });
            Assert.AreEqual(Art("Season/T_Ranking_ComingSoonCalendar.png"), emblem.sprite);
            Assert.AreEqual(Art("StatusIcons/T_Ranking_Countdown.png"), status.sprite);
            gallery.SetHero(new SeasonHeroModel { State = SeasonScreenState.Offline, Title = "T", Status = "S", Message = "M", Warning = true });
            Assert.AreEqual(Art("StatusIcons/T_Ranking_Alert.png"), status.sprite);
            Assert.AreEqual(Art("Season/T_Ranking_SeasonEmblem.png"), emblem.sprite, "offline keeps the emblem - never a rank badge");
            gallery.SetHero(new SeasonHeroModel { State = SeasonScreenState.Active, Title = "T", Status = "S", Message = "M", Live = true });
            Assert.IsFalse(status.gameObject.activeSelf);
        }

        // ------------------------------------------------------------------ bindings / builder / protection (tests 21-25)

        [Test]
        public void OfficialArt_EveryBoundEntryIsReferenced_NoUnusedAlternativeIsBound()
        {
            string result = RankingsArtworkCatalog.Validate(false);
            StringAssert.Contains("bound 30/30", result); // V4 binds Players / SeasonCalendar / Star / Information
            StringAssert.Contains("problems 0", result);
            var view = Find<LeaderboardPanelView>();
            Assert.AreEqual(Art("StatusIcons/T_Ranking_Help.png"), view.transform.Find("SafeFrame/Window/HelpButton").GetComponent<Image>().sprite);
            Assert.AreEqual(Art("StatusIcons/T_Ranking_Alert.png"), view.transform.Find("SafeFrame/Window/GlobalPage/NetworkCard/Offline").GetComponent<Image>().sprite);
            Assert.AreEqual(Art("CommonIcons/T_Ranking_PerfectClear.png"), Field<Sprite>(Find<LeaderboardPresenter>(), "_perfectBadge"));
        }

        [Test]
        public void Builder_SecondRun_KeepsEveryOfficialBinding()
        {
            var view = Find<LeaderboardPanelView>();
            GalacticRankingsPremium.Apply(view);
            GalacticRankingsPremium.Apply(view);
            for (int t = 1; t <= 7; t++) StringAssert.StartsWith(Root + "/RankBadges/", AssetDatabase.GetAssetPath(view.SeasonGallery.IconFor((SeasonRankTier)t)));
            Assert.AreEqual(Art("Medals/T_Ranking_Medal_Gold.png"), Field<Sprite>(view, "_medalGold"));
            Assert.AreEqual(Art("StatusIcons/T_Ranking_Help.png"), view.transform.Find("SafeFrame/Window/HelpButton").GetComponent<Image>().sprite);
            Assert.AreEqual(1, view.transform.Find("SafeFrame/Window/GlobalPage/StickyPlayer").Cast<Transform>().Count(c => c.name == "Medal"), "no duplicate holders");
            Assert.AreEqual(1, view.transform.Find("SafeFrame/Window/GlobalPage/NetworkCard").Cast<Transform>().Count(c => c.name == "EmptyIcon"));
        }

        [Test]
        public void OwnerArt_PngBytesAndGuidsUnchanged()
        {
            var baseline = RankingsArtworkCatalog.Baseline();
            Assert.AreEqual(39, baseline.Count, "baseline lists the 39 imported PNGs");
            foreach (var kv in baseline)
            {
                Assert.IsTrue(File.Exists(kv.Key), kv.Key);
                Assert.AreEqual(kv.Value.hash, RankingsArtworkCatalog.Sha256(kv.Key), "PNG bytes: " + kv.Key);
                Assert.AreEqual(kv.Value.guid, AssetDatabase.AssetPathToGUID(kv.Key), "GUID: " + kv.Key);
            }
        }

        [Test]
        public void RankingsRuntime_NoAssetDatabase_NoCosmeticOrSaveWrites()
        {
            foreach (string file in Directory.GetFiles("Assets/_Game/Scripts/Runtime/UI/Leaderboard", "*.cs"))
            {
                string code = File.ReadAllText(file);
                Assert.IsFalse(code.Contains("AssetDatabase"), Path.GetFileName(file) + ": no AssetDatabase on device");
                Assert.IsFalse(Regex.IsMatch(code, @"\.(Equip\w*|SetEquipped\w*)\s*\("), Path.GetFileName(file) + ": rankings never change an equipped cosmetic");
            }
        }
    }
}
