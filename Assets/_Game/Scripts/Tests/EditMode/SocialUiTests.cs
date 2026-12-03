using System.Collections.Generic;
using System.IO;
using AlienDefense.Online.Identity;
using AlienDefense.Online.Social;
using AlienDefense.UI;
using AlienDefense.UI.Localization;
using AlienDefense.UI.MainMenu;
using AlienDefense.UI.Missions;
using AlienDefense.UI.Profile;
using AlienDefense.UI.Social;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AlienDefense.Tests.EditMode
{
    /// <summary>Social Phase 2: row models, sorting, wording, and the BUILT MainMenu scene + prefabs (menu Social/UI 2).</summary>
    public sealed class SocialUiTests
    {
        private const string ScenePath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        private readonly SocialText _text = new SocialText(null);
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

        private T One<T>() where T : Component
        {
            var all = new List<T>();
            foreach (GameObject root in _scene.GetRootGameObjects()) all.AddRange(root.GetComponentsInChildren<T>(true));
            Assert.AreEqual(1, all.Count, "exactly one " + typeof(T).Name + " (the builder is idempotent)");
            return all[0];
        }

        private static Transform Find(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name) return t;
            }

            return null;
        }

        private static SocialPerson Person(string id, string name, SocialPresence presence = SocialPresence.Unknown, int? level = null, int? power = null) => new SocialPerson
        {
            MemberId = id, Name = name, Tag = "12345", HasName = true, State = RelationshipState.Friends, Presence = presence,
            Profile = level.HasValue || power.HasValue ? new PublicProfile { DisplayName = name, HasDetails = true, Level = level, Power = power, FriendCode = "ALN-2222-222" + id } : null
        };

        // ------------------------------------------------------------------ logic

        [Test]
        public void Friends_OnlineFirst_ThenAlphabetical_AccentsFolded()
        {
            var list = new List<SocialPerson> { Person("1", "Zed"), Person("2", "Đào", SocialPresence.Offline), Person("3", "Yara", SocialPresence.InBattle), Person("4", "Bob", SocialPresence.InMenu), Person("5", "Elf") };
            List<SocialPerson> r = SocialRows.SortFriends(list, FriendSort.Name, null);
            CollectionAssert.AreEqual(new[] { "4", "3", "2", "5", "1" }, r.ConvertAll(p => p.MemberId));
        }

        [Test]
        public void Friends_SortByLevelOrPower_UnknownLast_AndFilter()
        {
            var list = new List<SocialPerson> { Person("1", "A", level: 5, power: 10), Person("2", "B"), Person("3", "Cat", level: 9, power: 2) };
            Assert.AreEqual("3", SocialRows.SortFriends(list, FriendSort.Level, null)[0].MemberId);
            Assert.AreEqual("1", SocialRows.SortFriends(list, FriendSort.Power, null)[0].MemberId);
            Assert.AreEqual("2", SocialRows.SortFriends(list, FriendSort.Level, null)[2].MemberId);
            Assert.AreEqual(1, SocialRows.SortFriends(list, FriendSort.Name, "CÁT").Count);
            Assert.AreEqual(1, SocialRows.SortFriends(list, FriendSort.Name, "2222 2221").Count, "by code");
        }

        [Test]
        public void Row_EqualModelsAreEqual_APresenceChangeIsNot()
        {
            SocialRowModel a = SocialRows.Friend(Person("1", "Zed", SocialPresence.Offline, 5, 100), _text, false);
            SocialRowModel b = SocialRows.Friend(Person("1", "Zed", SocialPresence.Offline, 5, 100), _text, false);
            Assert.AreEqual(a, b);
            Assert.AreNotEqual(a, SocialRows.Friend(Person("1", "Zed", SocialPresence.Online, 5, 100), _text, false));
            Assert.AreNotEqual(a, SocialRows.Friend(Person("1", "Zed", SocialPresence.Offline, 5, 100), _text, true));
        }

        [Test]
        public void Row_Locked_IsADifferentModel_SoItRedraws()
        {
            SocialRowModel a = SocialRows.Friend(Person("1", "Zed"), _text, false), b = SocialRows.Friend(Person("1", "Zed"), _text, false);
            b.Locked = true;
            Assert.AreNotEqual(a, b);
        }

        [Test]
        public void Row_WithoutACard_ShowsNoNumbers()
        {
            SocialRowModel m = SocialRows.Friend(Person("1", "Zed"), _text, false);
            Assert.AreEqual(string.Empty, m.Level);
            Assert.AreEqual(string.Empty, m.Power);
            Assert.AreEqual("Status unknown", m.Status);
        }

        [TestCase(RelationshipState.None, SocialRowButton.AddFriend)]
        [TestCase(RelationshipState.OutgoingPending, SocialRowButton.RequestSent)]
        [TestCase(RelationshipState.IncomingPending, SocialRowButton.Accept)]
        [TestCase(RelationshipState.Friends, SocialRowButton.Friends)]
        [TestCase(RelationshipState.Self, SocialRowButton.Unavailable)]
        [TestCase(RelationshipState.Unknown, SocialRowButton.Unavailable)]
        public void SearchButton_MatchesTheRelationship(RelationshipState state, SocialRowButton expected) => Assert.AreEqual(expected, SocialRows.ActionFor(state));

        [Test]
        public void SearchRow_PrivateProfile_SaysSo_AndShowsNoStats()
        {
            SocialRowModel m = SocialRows.SearchResult(new PublicProfile { FriendCode = "ALN-2222-2222", DisplayName = "Nova", Handle = "Nova#12345", HasDetails = false }, RelationshipState.None, _text, false);
            Assert.AreEqual("Private profile", m.Status);
            Assert.AreEqual(string.Empty, m.Level);
            Assert.AreEqual("12345", m.Tag);
        }

        [Test]
        public void EveryErrorHasAPlayerMessage_WithoutCodeNames()
        {
            foreach (SocialErrorCode e in System.Enum.GetValues(typeof(SocialErrorCode)))
            {
                string s = _text.ErrorFor(e);
                if (e == SocialErrorCode.None || e == SocialErrorCode.OperationCancelled) Assert.AreEqual(string.Empty, s);
                else
                {
                    Assert.IsNotEmpty(s, e.ToString());
                    StringAssert.DoesNotContain(e.ToString(), s);
                }
            }

            StringAssert.DoesNotContain("block", _text.ErrorFor(SocialErrorCode.PlayerNotFound).ToLowerInvariant(), "a block is never revealed");
        }

        [Test]
        public void Numbers_UnavailableIsAWord_NotZero()
        {
            Assert.AreEqual("Unavailable", _text.Number(null));
            Assert.AreEqual("12,580", _text.Number(12580));
            Assert.AreEqual(string.Empty, SocialText.Compact(null));
        }

        [Test]
        public void PublicHandle_OnlyForNamesTheGameShows()
        {
            Assert.AreEqual("Nova#12345", CommanderNamePolicy.PublicHandle("Nova#12345"));
            Assert.IsNull(CommanderNamePolicy.PublicHandle("Admin#12345"));
            Assert.IsNull(CommanderNamePolicy.PublicHandle("Nova"));
            Assert.IsNull(CommanderNamePolicy.PublicHandle(null));
        }

        [Test]
        public void SocialBanner_HasItsOwnKind_AndPriority()
        {
            var q = new NotificationQueue(4);
            Assert.IsTrue(q.Enqueue(new GalacticNotification(NotificationKind.Social, null, "a", "b", null, NotificationQueue.DefaultPriority(NotificationKind.Social))));
            Assert.IsTrue(q.Enqueue(new GalacticNotification(NotificationKind.Social, null, "a", "b", null, NotificationQueue.DefaultPriority(NotificationKind.Social))), "two requests are two banners");
        }

        // ------------------------------------------------------------------ built scene

        [Test]
        public void Scene_HasEachSocialScreenOnce_FullyWired()
        {
            foreach (MonoBehaviour m in new MonoBehaviour[] { One<FriendsCenterView>(), One<PublicProfileView>(), One<SocialPrivacyView>(), One<SocialDialogView>(), One<ProfileSocialView>(), One<SocialMenuPresenter>(), One<SocialRecycledList>() })
            {
                SerializedProperty p = new SerializedObject(m).GetIterator();
                while (p.NextVisible(true))
                {
                    if (p.propertyType == SerializedPropertyType.ObjectReference && p.name != "m_Script") Assert.IsNotNull(p.objectReferenceValue, m.GetType().Name + "." + p.propertyPath);
                }
            }

            var menu = One<MainMenuPresenter>();
            Assert.IsNotNull(new SerializedObject(menu).FindProperty("_socialPresenter").objectReferenceValue);
        }

        [Test]
        public void Scene_HasNoMissingScripts_InTheSocialScreens()
        {
            foreach (Component root in new Component[] { One<FriendsCenterView>(), One<PublicProfileView>(), One<SocialPrivacyView>(), One<SocialDialogView>() })
            {
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) Assert.AreEqual(0, GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject), t.name);
            }
        }

        [TestCase("FriendsCenterPanel")]
        [TestCase("PublicPlayerProfilePanel")]
        [TestCase("SocialPrivacyPanel")]
        [TestCase("SocialDialog")]
        [TestCase("SocialRow")]
        public void Prefab_Exists(string name) => Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/UI/Social/" + name + ".prefab"));

        [Test]
        public void FriendsButton_BelowRanks_OtherRailButtonsKept()
        {
            Transform rail = One<SocialMenuPresenter>().transform.root != null ? Find(One<FriendsCenterView>().transform.root, "RightFeatureRail") : null;
            Assert.IsNotNull(rail);
            string[] order = { "DailyButton", "FreeRewardButton", "LeaderboardButton", "FriendsButton" };
            float last = float.MaxValue;
            foreach (string n in order)
            {
                Transform b = rail.Find(n);
                Assert.IsNotNull(b, n);
                float y = ((RectTransform)b).anchoredPosition.y;
                Assert.Less(y, last - 131f, n + " must not overlap the one above");
                last = y;
            }

            Assert.AreEqual("Friends", rail.Find("FriendsButton/RailLabel").GetComponent<TMP_Text>().text);
            Transform left = Find(rail.root, "LeftFeatureRail");
            foreach (string n in new[] { "FeatureButton_01", "FeatureButton_02", "MissionsButton" }) Assert.IsNotNull(left.Find(n), n);
        }

        [Test]
        public void OverlayOrder_DialogAbovePrivacyAboveProfileAboveTheMenuPopups_BelowTheBanner()
        {
            int center = One<FriendsCenterView>().GetComponent<Canvas>().sortingOrder, profile = One<PublicProfileView>().GetComponent<Canvas>().sortingOrder,
                privacy = One<SocialPrivacyView>().GetComponent<Canvas>().sortingOrder, dialog = One<SocialDialogView>().GetComponent<Canvas>().sortingOrder, toast = One<MissionToastView>().GetComponent<Canvas>().sortingOrder;
            Assert.Greater(profile, center);
            Assert.Greater(privacy, profile);
            Assert.Greater(dialog, privacy);
            Assert.Greater(toast, dialog);
            foreach (Component c in new Component[] { One<PublicProfileView>(), One<SocialPrivacyView>(), One<SocialDialogView>(), One<FriendsCenterView>() })
            {
                Assert.IsNotNull(c.GetComponent<GraphicRaycaster>());
                Assert.IsTrue(c.transform.Find("Dim").GetComponent<Image>().raycastTarget, c.name + " blocks clicks behind it");
                Assert.IsNotNull(c.GetComponentInChildren<SafeAreaFitter>(true), c.name + " respects the safe area");
            }
        }

        [Test]
        public void TouchTargets_AreComfortable_AndNamesAreNeverRichText()
        {
            foreach (Component c in new Component[] { One<FriendsCenterView>(), One<PublicProfileView>(), One<SocialPrivacyView>(), One<SocialDialogView>(), AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/UI/Social/SocialRow.prefab").transform })
            {
                foreach (Button b in c.GetComponentsInChildren<Button>(true))
                {
                    var rt = (RectTransform)b.transform;
                    LayoutElement le = b.GetComponent<LayoutElement>();
                    float h = le != null && le.preferredHeight > 0 ? le.preferredHeight : rt.rect.height;
                    if (b.name != "Dim") Assert.GreaterOrEqual(h, 64f, c.name + "/" + b.name);
                }

                foreach (TMP_Text t in c.GetComponentsInChildren<TMP_Text>(true))
                {
                    if (t.name == "Name" || t.name == "Tag" || t.name == "Code") Assert.IsFalse(t.richText, c.name + "/" + t.name);
                }
            }
        }

        [Test]
        public void EveryWindow_FitsThe16x9Canvas()
        {
            // CanvasScaler 1080 x 2280 Expand: the canvas is never smaller than that
            foreach (Component c in new Component[] { One<FriendsCenterView>(), One<PublicProfileView>(), One<SocialPrivacyView>() })
            {
                var window = (RectTransform)c.transform.Find("SafeFrame/Window");
                Assert.LessOrEqual(window.sizeDelta.x, 1040f, c.name);
                Assert.LessOrEqual(window.sizeDelta.y, 2080f, c.name + " must leave room for a notch");
            }
        }

        [Test]
        public void ProfileScreen_KeepsItsControls_AndGainsFriends()
        {
            Transform root = One<ProfileView>().transform;
            while (root.name != "ProfileRoot" && root.parent != null) root = root.parent;
            foreach (string n in new[] { "BackButton", "ProfileButton", "SettingsButton", "EditButton", "PlayerIdRow", "GalacticIdentityEntry", "FriendsTile", "FriendCodePill" }) Assert.IsNotNull(Find(root, n), n);
        }

        [Test]
        public void WithoutSocial_ProductionToday_EveryEntryPointIsHidden_AndTheRailPlateShrinks()
        {
            var presenter = One<SocialMenuPresenter>();
            Transform rail = Find(presenter.transform.root, "RightFeatureRail");
            if (rail == null) rail = Find(One<FriendsCenterView>().transform.root, "RightFeatureRail");
            var plate = (RectTransform)rail.Find("RailBackground");
            Vector2 size = plate.sizeDelta, pos = plate.anchoredPosition;
            GameObject button = rail.Find("FriendsButton").gameObject;
            Transform profile = One<ProfileView>().transform;
            while (profile.name != "ProfileRoot" && profile.parent != null) profile = profile.parent;
            GameObject tile = Find(profile, "FriendsTile").gameObject, pill = Find(profile, "FriendCodePill").gameObject;
            try
            {
                presenter.Initialize(null, null);
                Assert.IsFalse(presenter.IsAvailable);
                Assert.IsFalse(presenter.TryHandleBack());
                Assert.IsFalse(presenter.OpenProfile("Nova#12345", "Nova"));
                Assert.IsFalse(button.activeSelf);
                Assert.IsFalse(tile.activeSelf);
                Assert.IsFalse(pill.activeSelf);
                Assert.AreEqual(SocialMenuPresenter.RailShortHeight, plate.sizeDelta.y);
            }
            finally
            {
                button.SetActive(true);
                tile.SetActive(true);
                pill.SetActive(true);
                plate.sizeDelta = size;
                plate.anchoredPosition = pos;
            }
        }

        [Test]
        public void EveryLabelKey_ExistsInTheTextTable()
        {
            var table = AssetDatabase.LoadAssetAtPath<LocalizationTable>("Assets/_Game/Data/Meta/Localization/GalacticText.asset");
            foreach (Component c in new Component[] { One<FriendsCenterView>(), One<PublicProfileView>(), One<SocialPrivacyView>(), One<SocialDialogView>() })
            {
                foreach (LocalizedLabel l in c.GetComponentsInChildren<LocalizedLabel>(true)) Assert.IsTrue(table.TryGet(l.Key, "en", out _), l.Key);
            }

            string dir = Path.Combine(Application.dataPath, "_Game/Scripts/Runtime/UI/Social");
            foreach (string file in Directory.GetFiles(dir, "*.cs"))
            {
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(file), "\\b[TF]\\(\"(social\\.[a-z0-9.]+)\""))
                {
                    Assert.IsTrue(table.TryGet(m.Groups[1].Value, "en", out _), m.Groups[1].Value + " (" + Path.GetFileName(file) + ")");
                }
            }
        }
    }
}
