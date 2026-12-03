using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using AlienDefense.EditorTools.Social;
using AlienDefense.Missions;
using AlienDefense.Online.Social;
using AlienDefense.UI.Missions;
using AlienDefense.UI.Social;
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
    /// <summary>Friends Premium V2.0 (menu Social/UI 5): presentation logic (presence privacy, stat line, gift rows, honor tiers)
    /// and the restyled MainMenu panels / row prefab. Nothing here touches the save, the server, rewards or limits.</summary>
    public sealed class SocialPremiumV2Tests
    {
        private const string ScenePath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        private const string PrefabFolder = "Assets/_Game/Prefabs/UI/Social/";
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
            Assert.AreEqual(1, all.Count, "exactly one " + typeof(T).Name);
            return all[0];
        }

        private static Object Field(Object o, string name) => new SerializedObject(o).FindProperty(name)?.objectReferenceValue;

        private static SocialPerson Friend(SocialPresence presence, bool sharesPresence, RelationshipState cardState = RelationshipState.Friends) => new SocialPerson
        {
            MemberId = "m1", Name = "Nova", Tag = "12345", HasName = true, State = RelationshipState.Friends, Presence = presence,
            Profile = new PublicProfile { MemberId = "m1", DisplayName = "Nova", HasDetails = true, Level = 35, Power = 15200, AvatarId = 3, Frame = "f_holo",
                Relationship = cardState, SharesPresence = sharesPresence, FriendCode = "ALN-2222-2222" }
        };

        // ------------------------------------------------------------------ presence

        [Test]
        public void FriendWhoHidesPresence_IsStatusUnknown_NeverOffline()
        {
            SocialRowModel m = SocialRows.Friend(Friend(SocialPresence.Offline, false), _text, false);
            Assert.AreEqual(SocialPresence.Unknown, m.Presence);
            Assert.AreEqual("Status unknown", m.Status);
        }

        [Test]
        public void FriendWhoSharesPresence_KeepsTheRealState()
        {
            Assert.AreEqual(SocialPresence.InBattle, SocialRows.Friend(Friend(SocialPresence.InBattle, true), _text, false).Presence);
            Assert.AreEqual(SocialPresence.Offline, SocialRows.Friend(Friend(SocialPresence.Offline, true), _text, false).Presence);
            // a card fetched before the friendship (incoming / outgoing) says nothing about presence sharing
            Assert.AreEqual(SocialPresence.InMenu, SocialRows.Friend(Friend(SocialPresence.InMenu, false, RelationshipState.IncomingPending), _text, false).Presence);
        }

        [Test]
        public void PresenceWording_FiveDistinctStates()
        {
            Assert.AreEqual("Online", _text.Presence(SocialPresence.Online));
            Assert.AreEqual("In Menu", _text.Presence(SocialPresence.InMenu));
            Assert.AreEqual("In Battle", _text.Presence(SocialPresence.InBattle));
            Assert.AreEqual("Offline", _text.Presence(SocialPresence.Offline));
            Assert.AreEqual("Status unknown", _text.Presence(SocialPresence.Unknown));
            Assert.AreNotEqual(SocialText.PresenceColor(SocialPresence.Offline), SocialText.PresenceColor(SocialPresence.Unknown));
        }

        // ------------------------------------------------------------------ rows

        [Test]
        public void StatLine_LevelDotPower()
        {
            Assert.AreEqual("Lv. 35  ·  Power 15.2K", SocialRowView.StatLine("Lv. 35", "15.2K", _text));
            Assert.AreEqual("Lv. 35", SocialRowView.StatLine("Lv. 35", string.Empty, _text));
            Assert.AreEqual(string.Empty, SocialRowView.StatLine(null, null, _text));
        }

        private static EnergyGift Gift(GiftStatus status) => new EnergyGift
        {
            Id = "g1", SenderMemberId = "m1", SenderName = "Nova", SenderAvatarId = 0, SenderFrame = string.Empty, Amount = 2, Status = status,
            CreatedUtc = new DateTime(2026, 12, 3), ExpiresUtc = new DateTime(2026, 12, 6)
        };

        [Test]
        public void ReceivedGift_ShowsTheSendersCurrentAvatar_AndTheEnergyReward()
        {
            SocialRowModel live = SocialRows.GiftReceived(Gift(GiftStatus.Pending), Friend(SocialPresence.Online, true), new DateTime(2026, 12, 3), _text, false);
            Assert.AreEqual(3, live.AvatarId, "the friend's current avatar, not the snapshot from the moment it was sent");
            Assert.AreEqual("f_holo", live.Frame);
            Assert.AreEqual(2, live.Reward);
            Assert.AreEqual(string.Empty, live.Level, "the reward is the icon + amount, not a '+2 Energy' text line");
            Assert.AreEqual(SocialRowButton.Claim, live.Primary);

            SocialRowModel snapshot = SocialRows.GiftReceived(Gift(GiftStatus.Pending), null, new DateTime(2026, 12, 3), _text, false);
            Assert.AreEqual(0, snapshot.AvatarId, "no longer a friend: the gift's own snapshot");
            Assert.AreEqual(0, SocialRows.GiftReceived(Gift(GiftStatus.Claimed), null, new DateTime(2026, 12, 3), _text, false).Reward);
        }

        [Test]
        public void DailyLimit_DisablesTheAction_WithTheReason_AmountsUnchanged()
        {
            SocialRowModel m = SocialRows.GiftReceived(Gift(GiftStatus.Pending), null, new DateTime(2026, 12, 3), _text, false);
            SocialRows.MarkDailyLimit(m, _text);
            Assert.AreEqual(SocialRowButton.LimitReached, m.Primary);
            Assert.AreEqual("Daily limit reached", m.Status);
            Assert.AreEqual(2, m.Reward);
            SocialRowModel send = SocialRows.GiftFriend(Friend(SocialPresence.Online, true), false, 2, _text, false);
            Assert.AreEqual(2, send.Reward);
            SocialRows.MarkDailyLimit(send, _text);
            Assert.AreEqual(SocialRowButton.LimitReached, send.Primary);
        }

        // ------------------------------------------------------------------ honors

        [Test]
        public void ShowcaseTier_FromTheVerifiedBadgeId()
        {
            Assert.AreEqual(MissionTier.Gold, PublicProfilePresenter.TierOf("a_zombie_exterminator_3"));
            Assert.AreEqual(MissionTier.Legendary, PublicProfilePresenter.TierOf("a_zombie_exterminator_4"));
            Assert.AreEqual(MissionTier.Bronze, PublicProfilePresenter.TierOf("a_first_victory"));
            Assert.AreEqual("zombie_exterminator", PublicProfilePresenter.GroupOf("a_zombie_exterminator_3"));
        }

        [Test]
        public void HonorArtwork_IsTheGalacticMissionsCatalog()
        {
            var catalog = Field(One<SocialMenuPresenter>(), "_honorArtwork") as MissionArtworkCatalog;
            Assert.IsNotNull(catalog, "Hall of Honor and the profile showcase use the official HonorBadges");
            Assert.AreEqual("Assets/_Game/Data/Meta/Missions/MissionArtworkCatalog.asset", AssetDatabase.GetAssetPath(catalog));
        }

        // ------------------------------------------------------------------ built panels

        [Test]
        public void RowPrefab_HasStatLine_AndOfficialEnergyReward()
        {
            var row = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFolder + "SocialRow.prefab").GetComponent<SocialRowView>();
            Assert.IsNotNull(Field(row, "_statLine"));
            var reward = Field(row, "_rewardRoot") as GameObject;
            Assert.IsNotNull(reward);
            Assert.IsNotNull(Field(row, "_rewardText"));
            Assert.AreEqual("Assets/_Game/Art/Sprite/MainMenu/Avatar/lightningicon.png", AssetDatabase.GetAssetPath(reward.transform.Find("Icon").GetComponent<Image>().sprite));
            Assert.GreaterOrEqual(row.transform.Find("Avatar").GetComponent<LayoutElement>().preferredWidth, 140f, "larger avatar");
        }

        [Test]
        public void FriendsCenter_KitChrome_FiveTabs_FriendsIcon()
        {
            FriendsCenterView v = One<FriendsCenterView>();
            var close = (Button)Field(v, "_close");
            Assert.AreEqual("Header", close.transform.parent.name, "red close inside the glossy header");
            Assert.AreEqual("Kit_Header_Blue", close.transform.parent.GetComponent<Image>().sprite.name);
            Assert.AreEqual("friend", close.transform.parent.Find("HeaderIcon").GetComponent<Image>().sprite.name, "official two-alien icon kept");
            Assert.AreEqual("Kit_Button_Green", ((Sprite)Field(v, "_tabActive")).name);
            Assert.AreEqual("Kit_Button_Blue", ((Sprite)Field(v, "_tabIdle")).name);
            Assert.AreEqual(5, new SerializedObject(v).FindProperty("_tabs").arraySize, "Friends / Add / Requests / Blocked / Gifts");
            Assert.AreEqual(Color.white, new SerializedObject(v).FindProperty("_idleLabel").colorValue);
            Assert.IsNotNull(Field(v, "_headerBar"), "daily gift progress bar");
            Assert.AreEqual("friend", ((Sprite)Field(v, "_friendsStateIcon")).name, "empty states use the Alien Friends icon");
        }

        [Test]
        public void ProfilePrivacyHonor_ShareTheChrome()
        {
            foreach (Component view in new Component[] { One<PublicProfileView>(), One<SocialPrivacyView>(), One<AchievementCenterView>() })
            {
                var close = (Button)Field(view, "_close");
                Assert.AreEqual("Header", close.transform.parent.name, view.GetType().Name);
                Assert.AreEqual("Kit_Header_Blue", close.transform.parent.GetComponent<Image>().sprite.name, view.GetType().Name);
            }

            Assert.AreEqual("Kit_Button_Green", ((Sprite)Field(One<SocialPrivacyView>(), "_selected")).name, "Everyone / Friends / Private like the Commander Profile");
            Assert.AreEqual("Kit_Button_Blue", ((Sprite)Field(One<SocialPrivacyView>(), "_idle")).name);
            Assert.AreEqual("Kit_Button_Green", ((Sprite)Field(One<AchievementCenterView>(), "_tabActive")).name);
        }

        // ------------------------------------------------------------------ V2.1 polish

        [Test]
        public void V21_SendGiftRow_NoDuplicateEnergyText()
        {
            SocialRowModel m = SocialRows.GiftFriend(Friend(SocialPresence.Online, true), false, 2, _text, false);
            Assert.AreEqual(2, m.Reward, "the Energy icon + \"+2\" says it");
            Assert.AreEqual(string.Empty, m.Status, "no \"Send +2 energy\" line");
            Assert.AreEqual("Gift sent today", SocialRows.GiftFriend(Friend(SocialPresence.Online, true), true, 2, _text, false).Status);
        }

        [Test]
        public void V21_HonorCard_RewardRowWithOfficialIcons_TallerCard()
        {
            var honor = One<AchievementCenterView>();
            var card = (AchievementCardView)Field(honor, "_template");
            Assert.AreEqual(244f, card.GetComponent<LayoutElement>().preferredHeight, "room under the reward");
            var coin = (GameObject)Field(card, "_coinRoot");
            var gem = (GameObject)Field(card, "_gemRoot");
            Assert.IsNotNull(Field(card, "_rewardRow"));
            Assert.AreEqual("Assets/_Game/Art/Sprite/MainMenu/Avatar/coinicon.png", AssetDatabase.GetAssetPath(coin.transform.Find("Icon").GetComponent<Image>().sprite));
            Assert.AreEqual("Assets/_Game/Art/Sprite/MainMenu/Avatar/diamondicon.png", AssetDatabase.GetAssetPath(gem.transform.Find("Icon").GetComponent<Image>().sprite));
            Assert.AreEqual(62f, new SerializedObject(honor).FindProperty("_chipsHeight").floatValue, "Titles / Frames: no empty band where the chips were");
            Assert.IsNotNull(Field(honor, "_body"));
        }

        [Test]
        public void V21_Lists_MoreAir_SofterSecondaryButtons_OneFriendsIcon()
        {
            FriendsCenterView v = One<FriendsCenterView>();
            var list = v.GetComponentInChildren<SocialRecycledList>(true);
            Assert.AreEqual(18f, new SerializedObject(list).FindProperty("_spacing").floatValue);
            Assert.AreEqual(176f, new SerializedObject(list).FindProperty("_rowHeight").floatValue);
            var row = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFolder + "SocialRow.prefab").transform;
            Assert.Less(row.Find("Secondary").GetComponent<Image>().color.r, 1f, "secondary buttons a little less glossy than the primary action");
            Assert.AreEqual(Color.white, row.Find("Primary").GetComponent<Image>().color);
            Assert.AreEqual("friend", ((Sprite)Field(One<SocialMenuPresenter>(), "_friendsIcon")).name, "banners use the same Friends sprite as the rail, tile and header");
        }

        [Test]
        public void V21_HonorRewardsSay_Coins_LikeTheShop()
        {
            string src = File.ReadAllText("Assets/_Game/Scripts/Runtime/UI/Social/AchievementCenterPresenter.cs");
            StringAssert.Contains("\"{0} Coins\"", src);
            StringAssert.DoesNotContain("\"{0} Gold\"", src);
        }

        [Test]
        public void Pass_IsIdempotent_OnThePrefabs()
        {
            string[] files = { "SocialRow", "FriendsCenterPanel", "PublicPlayerProfilePanel", "SocialPrivacyPanel", "AchievementCenterPanel" };
            string Hash(string f)
            {
                using (var sha = SHA256.Create()) return Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(PrefabFolder + f + ".prefab")));
            }

            var before = new List<string>();
            foreach (string f in files) before.Add(Hash(f));
            SocialPremiumV2.Apply(_scene);
            AssetDatabase.SaveAssets();
            for (int i = 0; i < files.Length; i++) Assert.AreEqual(before[i], Hash(files[i]), files[i] + " changed on a second run");
        }
    }
}
