using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AlienDefense.EditorTools.Mail;
using AlienDefense.Leaderboards;
using AlienDefense.UI.Leaderboard;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace AlienDefense.EditorTools.Galactic
{
    /// <summary>Galactic Rankings visual QA in PLAY MODE with the real game data: backs up the save files, enters Play from
    /// Bootstrap, opens the real Rankings panel through the real presenter, clicks the real tabs / season rank cards, and
    /// renders a COPY of the populated panel (preview scene, never the live canvas). Read-only on the leaderboard (opening a
    /// tab only fetches). Fixture states (V3 mode) are applied to the COPY only and every such image is labelled
    /// "SIMULATION ONLY". On exit it compares the save files and restores the backup if Play changed them, and resets
    /// playModeStartScene. Output: Docs/Rankings/Review/PremiumUIV2/&lt;tag&gt; or, for V3, Docs/Rankings/Review/OfficialArtworkV3.</summary>
    [InitializeOnLoad]
    public static class RankingsPlayCapture
    {
        public const string Root = "Docs/Rankings/Review/PremiumUIV2";
        public const string V3Tag = "OfficialArtworkV3";
        public const string V3Root = "Docs/Rankings/Review/OfficialArtworkV3";
        public const string V4Tag = "CommanderProfileAndPopupV4";
        public const string V4Root = "Docs/Rankings/Review/CommanderProfileAndPopupV4";
        private const string PrefActive = "AD.RankCapture.Active";
        private const string PrefTag = "AD.RankCapture.Tag";
        private const string PrefBackup = "AD.RankCapture.Backup";
        private static readonly string SaveDir = Path.Combine(Application.persistentDataPath);
        private static readonly string[] SaveFiles = { "profile.json", "profile.backup.json" };
        private static readonly Vector2Int Phone = new Vector2Int(1080, 2400);

        private static int _step;
        private static double _next;
        private static Scene _preview;
        private static readonly List<string> Log = new List<string>();

        private sealed class Step
        {
            public string Name;
            public Action Act;
            public double Wait;
            public bool Responsive;
            public Action<GameObject> Fixture;                          // applied to the COPY only (SIMULATION ONLY)
            public (string file, string[] targets)[] Crops = Array.Empty<(string, string[])>();
            public string[] AlsoAs = Array.Empty<string>();             // same image under another review name
            public bool WholeCanvas;                                     // render the whole MainMenu canvas (profile screens)
        }

        static RankingsPlayCapture()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (EditorPrefs.GetBool(PrefActive, false) && EditorApplication.isPlaying) EditorApplication.update += Tick;
        }

        [MenuItem("AlienDefense/Galactic/Rankings Play Capture (real data, read-only)", false, 81)]
        private static void Menu() => Start("after");

        [MenuItem("AlienDefense/UI/Galactic Rankings/Capture Official Artwork V3 (Play mode, real data + labelled fixtures)", false, 41)]
        private static void MenuV3() => Start(V3Tag);

        [MenuItem("AlienDefense/UI/Galactic Rankings/Capture Popups V4 (Play mode, real data + labelled fixtures)", false, 42)]
        private static void MenuV4() => Start(V4Tag);

        public const string ProfileBefore = "ProfileV2_before", ProfileAfter = "ProfileV2_after", ProfileV21 = "ProfileV21";

        [MenuItem("AlienDefense/UI/Player Profile/Capture Final Polish V2.1 (Play mode, real data)", false, 44)]
        private static void MenuProfileV21() => Start(ProfileV21);
        public const string ProfileRoot = "Docs/Profile/Review/PremiumUIV2";

        [MenuItem("AlienDefense/UI/Player Profile/Capture Premium V2 (Play mode, real data + labelled fixtures)", false, 43)]
        private static void MenuProfile() => Start(ProfileAfter);

        public const string SocialV2 = "SocialV2";
        public const string RankingsV5 = "RankingsV5";

        [MenuItem("AlienDefense/UI/Galactic Rankings/Capture Rankings V5 polish (Play mode, real data)", false, 45)]
        private static void MenuRankingsV5() => Start(RankingsV5);

        [MenuItem("AlienDefense/Social/UI 6. Capture Friends Premium V2 (Play mode, real data)", false, 206)]
        private static void MenuSocialV2() => Start(SocialV2);

        public const string BaseV2 = "BaseV2";
        public const string DefenseV2 = "DefenseV2";
        public const string TileFx = "CosmeticTileFx";
        public const string AvatarAnim = "AvatarAnimV2";

        [MenuItem("AlienDefense/UI/Player Profile/Capture Avatar Animation V2 (Play mode, real data, 20 avatars)", false, 47)]
        private static void MenuAvatarAnim() => Start(AvatarAnim);

        [MenuItem("AlienDefense/UI/Player Profile/Capture Edit Profile tile animations (Play mode, real data)", false, 46)]
        private static void MenuTileFx() => Start(TileFx);

        [MenuItem("AlienDefense/Setup/Defense UI 2. Capture Defense Premium V2 (Play mode, real data + labelled fixtures)", false, 402)]
        private static void MenuDefenseV2() => Start(DefenseV2);

        [MenuItem("AlienDefense/Base/UI 2. Capture Premium Base UI V2 (Play mode, real data + labelled fixtures)", false, 302)]
        private static void MenuBaseV2() => Start(BaseV2);

        private static bool IsProfileTag(string tag) => tag == ProfileBefore || tag == ProfileAfter || tag == ProfileV21 || tag == SocialV2 || tag == RankingsV5 || tag == BaseV2 || tag == DefenseV2 || tag == TileFx || tag == AvatarAnim;

        private static string Dir(string tag) => tag == V3Tag ? V3Root : tag == V4Tag ? V4Root
            : tag == ProfileBefore ? ProfileRoot + "/before" : tag == ProfileAfter ? ProfileRoot + "/after"
            : tag == ProfileV21 ? "Docs/Profile/Review/FinalPolishV21" : tag == SocialV2 ? "Docs/Social/Review/FriendsPremiumV2" : tag == RankingsV5 ? "Docs/Galactic/Review/RankingsV5/" + EditorPrefs.GetString(PrefTag + ".sub", "after")
            : tag == BaseV2 ? "Docs/Base/Review/PremiumUIV2"
            : tag == TileFx ? "Docs/Profile/Review/TileFx"
            : tag == AvatarAnim ? "Docs/Profile/Review/AvatarAnimV2/play"
            : tag == DefenseV2 ? "Docs/Defense/Review/PremiumUIV2/" + EditorPrefs.GetString(PrefTag + ".sub", "after") : Path.Combine(Root, tag);

        private static string Tag => EditorPrefs.GetString(PrefTag, "after");

        public static void Start(string tag)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            string backup = Path.Combine("Backups/RankingsPremiumUI", "play_" + tag + "_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"));
            Directory.CreateDirectory(backup);
            foreach (string f in SaveFiles)
            {
                string src = Path.Combine(SaveDir, f);
                if (File.Exists(src)) File.Copy(src, Path.Combine(backup, f), true);
            }

            EditorPrefs.SetBool(PrefActive, true);
            EditorPrefs.SetString(PrefTag, tag);
            EditorPrefs.SetString(PrefBackup, backup);
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/_Game/Scenes/Bootstrap/Bootstrap.unity");
            EditorApplication.isPlaying = true;
        }

        private static void OnPlayMode(PlayModeStateChange s)
        {
            if (s == PlayModeStateChange.EnteredPlayMode && EditorPrefs.GetBool(PrefActive, false))
            {
                _step = 0;
                _next = EditorApplication.timeSinceStartup + 6.0; // Bootstrap -> MainMenu + services
                EditorApplication.update -= Tick;
                EditorApplication.update += Tick;
            }

            if (s == PlayModeStateChange.EnteredEditMode && EditorPrefs.GetBool(PrefActive, false))
            {
                EditorPrefs.SetBool(PrefActive, false);
                EditorSceneManager.playModeStartScene = null;
                string backup = EditorPrefs.GetString(PrefBackup, null);
                var notes = new List<string>();
                foreach (string f in SaveFiles)
                {
                    string live = Path.Combine(SaveDir, f), saved = string.IsNullOrEmpty(backup) ? null : Path.Combine(backup, f);
                    if (saved == null || !File.Exists(saved) || !File.Exists(live)) continue;
                    bool same = File.ReadAllBytes(live).SequenceEqual(File.ReadAllBytes(saved));
                    if (!same) File.Copy(saved, live, true); // Play only re-saved timestamps; the pre-capture bytes are restored
                    notes.Add(f + (same ? " unchanged" : " changed by Play -> restored from " + backup));
                }

                Debug.Log("[RankCapture] save check: " + string.Join("; ", notes));
                File.AppendAllText(Path.Combine(Dir(Tag), "README.md"), "\n\nSave check after Play: " + string.Join("; ", notes) + "\n");
            }
        }

        // ------------------------------------------------------------------ steps

        private static Step S(string name, Action act, double wait, bool responsive = false) => new Step { Name = name, Act = act, Wait = wait, Responsive = responsive };

        private static readonly Step[] StepsV2 =
        {
            S("open", () => Presenter()?.Open(), 2.5),
            S("01_Personal_Overview", () => Click("Tab_PERSONAL"), 1.5, true),
            S("04_Global_Leaderboard", () => Click("Tab_GLOBAL"), 4.0, true),
            S("09_Season_ComingSoon", () => Click("Tab_SEASON"), 2.5, true),
            S("11_Bronze", () => Tier(0), 1.0),
            S("12_Silver", () => Tier(1), 1.0),
            S("13_Gold", () => Tier(2), 1.0),
            S("14_Platinum", () => Tier(3), 1.0),
            S("15_Diamond", () => Tier(4), 1.0),
            S("16_GalacticElite", () => Tier(5), 1.0),
            S("17_CosmicLegend", () => Tier(6), 1.0),
            S("help", () => Click("HelpButton"), 1.0),
            S("18_MainMenu_RankShortcut", () => Presenter()?.Close(), 1.5),
        };

        private const string W = "SafeFrame/Window/";

        private static readonly Step[] StepsV3 =
        {
            S("open", () => Presenter()?.Open(), 2.5),
            new Step
            {
                Name = "02_Personal_Overview", Act = () => Click("Tab_PERSONAL"), Wait = 1.5, Responsive = true,
                Crops = new[]
                {
                    ("03_Personal_Top3", new[] { W + "PersonalPage/PodiumTitle", W + "PersonalPage/PersonalPodium" }),
                    ("04_Personal_LevelRecords", new[] { W + "PersonalPage/ListTitle", W + "PersonalPage/ListWell" }),
                    ("21_AvatarFrames_Preview_CommanderCard", new[] { W + "PersonalPage/CommanderCard" }),
                },
            },
            new Step
            {
                Name = "05_Global_Overview", Act = () => Click("Tab_GLOBAL"), Wait = 4.0, Responsive = true, AlsoAs = new[] { "07_Global_OnePlayer" },
                Crops = new[]
                {
                    ("06_Global_Top3", new[] { W + "GlobalPage/Online/SyncLine", W + "GlobalPage/Online/GlobalPodium" }),
                    ("09_Global_YourRank", new[] { W + "GlobalPage/StickyPlayer" }),
                    ("21_AvatarFrames_Preview_YourRank", new[] { W + "GlobalPage/StickyPlayer" }),
                },
            },
            new Step { Name = "08_Global_MultiplePlayers_Fixture", Act = () => { }, Wait = 0.3, Fixture = FixtureManyPlayers },
            new Step { Name = "10_Global_Offline_Fixture", Act = () => { }, Wait = 0.3, Fixture = FixtureOffline },
            new Step { Name = "10b_Global_EmptyBoard_Fixture", Act = () => { }, Wait = 0.3, Fixture = FixtureEmptyBoard },
            S("11_Season_Overview", () => Click("Tab_SEASON"), 2.5, true),
            new Step { Name = "12_Season_Bronze", Act = () => Tier(0), Wait = 1.0, Crops = new[] { ("19_Carousel_FirstBoundary", new[] { W + "SeasonPage/TierCarousel", W + "SeasonPage/TierDetail" }) } },
            S("13_Season_Silver", () => Tier(1), 1.0),
            S("14_Season_Gold", () => Tier(2), 1.0),
            S("15_Season_Platinum", () => Tier(3), 1.0),
            S("16_Season_Diamond", () => Tier(4), 1.0),
            S("17_Season_GalacticElite", () => Tier(5), 1.0),
            new Step { Name = "18_Season_CosmicLegend", Act = () => Tier(6), Wait = 1.0, Crops = new[] { ("20_Carousel_LastBoundary", new[] { W + "SeasonPage/TierCarousel", W + "SeasonPage/TierDetail" }) } },
            new Step { Name = "11b_Season_Upcoming_WithStanding_Fixture", Act = () => { }, Wait = 0.3, Fixture = FixtureUpcomingSeason },
            S("22_HelpPopup", () => Click("HelpButton"), 1.0),
            S("01_MainMenu_RankShortcut", () => Presenter()?.Close(), 1.5),
        };

        private const string PW = "CommanderProfile/SafeFrame/Window/";
        private const string PC = PW + "Scroll/Content/";

        private static readonly Step[] StepsV4 =
        {
            S("open", () => Presenter()?.Open(), 2.5),
            S("17_Personal_Rankings", () => Click("Tab_PERSONAL"), 1.5),
            new Step
            {
                // opened exactly like the player does from the Personal tab (commander card): the case that showed UNRANKED
                Name = "01_CommanderProfile_Overview", Act = () => InvokePresenter("ShowProfile", new object[] { null }), Wait = 1.2, Responsive = true,
                Crops = new[]
                {
                    ("02_CommanderProfile_Statistics", new[] { PC + "StatsTitle", PC + "Stats" }),
                    ("03_CommanderProfile_Honors", new[] { PC + "Honors" }),
                },
            },
            new Step { Name = "04_CommanderProfile_Public", Act = () => ScrollLive(Panel()?.ProfilePopup, 0.42f), Wait = 0.6, Crops = new[] { ("04b_CommanderProfile_Visibility_Crop", new[] { PC + "Visibility" }) } },
            new Step { Name = "05_CommanderProfile_Private_Fixture", Act = () => { }, Wait = 0.3, Fixture = FixturePrivate },
            new Step { Name = "06_CommanderProfile_SyncPending_Fixture", Act = () => { }, Wait = 0.3, Fixture = FixturePending },
            S("07_CommanderProfile_BestRecords", () => ScrollLive(Panel()?.ProfilePopup, 0f), 0.6),
            new Step { Name = "08_CommanderProfile_NicknameValidation_Fixture", Act = () => ScrollLive(Panel()?.ProfilePopup, 1f), Wait = 0.6, Fixture = FixtureBadName },
            S("09_LevelRecord_Row0", () => { Panel()?.ProfilePopup?.Hide(); InvokePresenter("HandlePersonalRow", new object[] { 0 }); }, 1.0),
            S("09_LevelRecord_Row1", () => InvokePresenter("HandlePersonalRow", new object[] { 1 }), 1.0),
            S("09_LevelRecord_Row2", () => InvokePresenter("HandlePersonalRow", new object[] { 2 }), 1.0),
            S("09_LevelRecord_Row3", () => InvokePresenter("HandlePersonalRow", new object[] { 3 }), 1.0),
            S("09_LevelRecord_Row3_ScrolledToEnd", () => ScrollLive(Panel()?.HistoryPopup, 0f), 0.6),
            S("13_HowRankingWorks_Overview", () => { Panel()?.HistoryPopup?.Hide(); Click("HelpButton"); }, 1.0, true),
            S("14_HowRankingWorks_Scoring", () => ScrollLive(Panel()?.Help, 0.62f), 0.6),
            S("15_HowRankingWorks_Rules", () => ScrollLive(Panel()?.Help, 0.3f), 0.6),
            S("16_HowRankingWorks_Bottom", () => ScrollLive(Panel()?.Help, 0f), 0.6),
            S("18_Global_Rankings", () => { Panel()?.SetHelpVisible(false); Click("Tab_GLOBAL"); }, 4.0),
            S("19_Season_Rankings", () => Click("Tab_SEASON"), 2.5),
        };

        private static void InvokePresenter(string method, object[] args)
        {
            LeaderboardPresenter p = Presenter();
            var m = typeof(LeaderboardPresenter).GetMethod(method, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (p == null || m == null) Log.Add("presenter method " + method + " not found");
            else m.Invoke(p, args);
        }

        private static void ScrollLive(Component root, float y)
        {
            ScrollRect sr = root != null ? root.GetComponentInChildren<ScrollRect>(true) : null;
            if (sr == null) return;
            Canvas.ForceUpdateCanvases();
            sr.StopMovement();
            sr.verticalNormalizedPosition = y;
        }

        private static void FixturePrivate(GameObject copy)
        {
            var pv = copy.GetComponentInChildren<LeaderboardProfilePopupView>(true);
            // the presenter's real PRIVATE texts; the player's actual setting is not changed
            pv?.SetVisibility(false, "Saved on this device.  (SIMULATION ONLY)", "PRIVATE: you will not appear in public rankings (and cannot earn public rank rewards). Personal Records keep working.",
                LeaderboardProfilePopupView.SyncState.Info);
        }

        private static void FixturePending(GameObject copy)
        {
            var pv = copy.GetComponentInChildren<LeaderboardProfilePopupView>(true);
            pv?.SetVisibility(true, "Saved on this device - waiting for the leaderboard server to confirm.  (SIMULATION ONLY)",
                "PUBLIC: when online rankings launch, your nickname, avatar and campaign score can appear in public rankings and you can earn season rank rewards.",
                LeaderboardProfilePopupView.SyncState.Pending);
        }

        private static void FixtureBadName(GameObject copy)
        {
            var pv = copy.GetComponentInChildren<LeaderboardProfilePopupView>(true);
            if (pv == null) return;
            TMP_InputField input = pv.GetComponentInChildren<TMP_InputField>(true);
            if (input != null) input.SetTextWithoutNotify("Void Pilot!");
            // the real policy message for this input (CommanderNamePolicy); nothing is saved
            AlienDefense.Online.Identity.CommanderNameIssue issue = AlienDefense.Online.Identity.CommanderNamePolicy.Validate("Void Pilot!", out _);
            pv.SetNameHint(AlienDefense.Online.Identity.CommanderNamePolicy.Describe(issue) + "  (SIMULATION ONLY)", LeaderboardProfilePopupView.HintState.Error);
        }

        private static Step C(string name, Action act, double wait, bool responsive = false, Action<GameObject> fixture = null) =>
            new Step { Name = name, Act = act, Wait = wait, Responsive = responsive, Fixture = fixture, WholeCanvas = true };

        // Player Profile: the real presenters only; tiles are SELECTED (preview) by a tap, never bought or equipped.
        private static readonly Step[] StepsProfile =
        {
            S("open", () => { }, 1.0),
            C("02_PlayerProfile", () => ProfileP()?.Open(), 3.0, true),
            C("07_EditProfile_Avatar", () => SocialP()?.OpenEditProfile(false), 2.0),
            C("10_Avatar_Selected", () => TapTile(owned: true, equipped: false), 1.2),
            C("12_Avatar_Locked", () => TapTile(owned: false, equipped: false), 1.2),
            C("14_Avatar_CollectionBottom", () => ScrollEdit(0f), 0.8),
            C("15_EditProfile_Frame", () => { ScrollEdit(1f); TapEditTab(1); }, 1.5),
            C("18_Frame_Selected", () => TapTile(owned: true, equipped: false), 1.2),
            C("20_Frame_Locked", () => TapTile(owned: false, equipped: false), 1.2),
            C("21_Frame_CollectionBottom", () => ScrollEdit(0f), 0.8),
            C("25_PurchaseConfirmation_Fixture", () => { }, 0.3, false, FixtureConfirm),
            C("26_InsufficientResources_Fixture", () => { }, 0.3, false, FixtureInsufficient),
            C("27_UnlockSuccess_Fixture", () => { }, 0.3, false, FixtureReveal),
            C("11_Avatar_Equipped", () => { ScrollEdit(1f); TapEditTab(0); TapTile(owned: true, equipped: true); }, 1.5),
            C("13_Avatar_MythicAnimated", () => TapTile(owned: true, equipped: true), 1.5),
            C("02b_PlayerProfile_Settings", () => { TapEditClose(); ProfileSettings(); }, 1.5),
        };

        private static AlienDefense.UI.Profile.ProfilePresenter ProfileP() => Object.FindFirstObjectByType<AlienDefense.UI.Profile.ProfilePresenter>(FindObjectsInactive.Include);

        private static AlienDefense.UI.Social.SocialMenuPresenter SocialP() => Object.FindFirstObjectByType<AlienDefense.UI.Social.SocialMenuPresenter>(FindObjectsInactive.Include);

        private static AlienDefense.UI.Social.EditProfileView EditV() => Object.FindFirstObjectByType<AlienDefense.UI.Social.EditProfileView>(FindObjectsInactive.Include);

        private static void TapEditClose()
        {
            AlienDefense.UI.Social.EditProfileView v = EditV();
            if (v != null && new SerializedObject(v).FindProperty("_close").objectReferenceValue is Button b) b.onClick.Invoke();
        }

        private static void ProfileSettings()
        {
            AlienDefense.UI.Profile.ProfileView pv = Object.FindFirstObjectByType<AlienDefense.UI.Profile.ProfileView>(FindObjectsInactive.Include);
            Transform b = pv != null ? pv.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "SettingsButton") : null;
            if (b != null && b.GetComponent<Button>() is Button btn) btn.onClick.Invoke();
        }

        private static void TapEditTab(int index)
        {
            AlienDefense.UI.Social.EditProfileView v = EditV();
            if (v == null) return;
            SerializedProperty tabs = new SerializedObject(v).FindProperty("_tabs");
            if (tabs != null && index < tabs.arraySize && tabs.GetArrayElementAtIndex(index).objectReferenceValue is Button b) b.onClick.Invoke();
        }

        private static void ScrollEdit(float y)
        {
            AlienDefense.UI.Social.EditProfileView v = EditV();
            ScrollRect sr = v != null ? new SerializedObject(v).FindProperty("_scroll").objectReferenceValue as ScrollRect : null;
            if (sr == null) return;
            Canvas.ForceUpdateCanvases();
            sr.StopMovement();
            sr.verticalNormalizedPosition = y;
        }

        /// <summary>A tap on the first visible tile with the given state = a PREVIEW selection (EditProfilePresenter never buys
        /// or equips on a tile tap).</summary>
        private static void TapTile(bool owned, bool equipped)
        {
            AlienDefense.UI.Social.EditProfileView v = EditV();
            if (v == null) return;
            foreach (AlienDefense.UI.Social.CosmeticTileView t in v.GetComponentsInChildren<AlienDefense.UI.Social.CosmeticTileView>(false))
            {
                var so = new SerializedObject(t);
                bool isLocked = so.FindProperty("_locked").objectReferenceValue is GameObject l && l.activeSelf;
                bool isEquipped = so.FindProperty("_equipped").objectReferenceValue is GameObject e && e.activeSelf;
                if (isLocked == owned || isEquipped != equipped) continue;
                if (so.FindProperty("_button").objectReferenceValue is Button b) b.onClick.Invoke();
                return;
            }

            Log.Add("no tile owned=" + owned + " equipped=" + equipped);
        }

        private static (Sprite portrait, Sprite frame, string name, string rarity, Color rarityColor) LivePreview()
        {
            AlienDefense.UI.Social.EditProfileView v = EditV();
            var so = new SerializedObject(v);
            var preview = so.FindProperty("_preview").objectReferenceValue as Component;
            Sprite portrait = preview != null && preview.transform.Find("Portrait") is Transform p ? p.GetComponent<Image>().sprite : null;
            Sprite frame = preview != null && preview.transform.Find("Frame") is Transform fr ? fr.GetComponent<Image>().sprite : null;
            var name = so.FindProperty("_name").objectReferenceValue as TMP_Text;
            var rarity = so.FindProperty("_rarity").objectReferenceValue as TMP_Text;
            return (portrait, frame, name != null ? name.text : "", rarity != null ? rarity.text : "", rarity != null ? rarity.color : Color.white);
        }

        private static void FixtureConfirm(GameObject copy)
        {
            var cv = copy.GetComponentInChildren<AlienDefense.UI.Social.EditProfileView>(true);
            var lp = LivePreview();
            // the selected locked item's real name / rarity / catalog price (from its tile); nothing is bought
            AlienDefense.UI.Social.CosmeticTileView tile = EditV().GetComponentsInChildren<AlienDefense.UI.Social.CosmeticTileView>(false)
                .FirstOrDefault(t => new SerializedObject(t).FindProperty("_selected").objectReferenceValue is GameObject g && g.activeSelf);
            var ts = tile != null ? new SerializedObject(tile) : null;
            Sprite cur = ts != null ? (ts.FindProperty("_priceIcon").objectReferenceValue as Image)?.sprite : null;
            string price = ts != null ? (ts.FindProperty("_priceText").objectReferenceValue as TMP_Text)?.text : "";
            cv?.ShowConfirm(lp.portrait, lp.frame, null, null, lp.name, lp.rarity, lp.rarityColor, cur, price, "SIMULATION ONLY - nothing is bought");
        }

        private static void FixtureInsufficient(GameObject copy)
        {
            var cv = copy.GetComponentInChildren<AlienDefense.UI.Social.EditProfileView>(true);
            cv?.HideConfirm();
            cv?.SetAction("NOT ENOUGH DIAMOND", false, false, cv.GemIcon);
        }

        private static void FixtureReveal(GameObject copy)
        {
            var cv = copy.GetComponentInChildren<AlienDefense.UI.Social.EditProfileView>(true);
            var lp = LivePreview();
            cv?.HideConfirm();
            cv?.ShowReveal(lp.portrait, lp.frame, null, null, "UNLOCKED!", lp.name + "  (SIMULATION ONLY)", null, 0f);
        }

        private const string PR = "SafeArea/ProfileRoot/", EW = "EditProfilePanel/SafeFrame/Window/";

        // Player Profile V2.1: real presenters only. A tile tap SELECTS (preview); nothing is bought, equipped or unlocked.
        private static readonly Step[] StepsProfileV21 =
        {
            S("open", () => { }, 1.0),
            new Step
            {
                Name = "01_PlayerProfile", Act = () => ProfileP()?.Open(), Wait = 3.0, Responsive = true, WholeCanvas = true,
                Crops = new[] { ("02_Header_Crop", new[] { PR + "Header" }), ("03_PlayerInformation_Crop", new[] { PR + "ProfilePage/PlayerInfoCard" }), ("04_FriendsNavigation_Crop", new[] { PR + "BottomBar" }) }
            },
            new Step { Name = "05_AvatarCollection", Act = () => SocialP()?.OpenEditProfile(false), Wait = 2.0, Responsive = true, WholeCanvas = true, AlsoAs = new[] { "06_Avatar_Equipped" } },
            C("07_Avatar_OwnedSelected_Preview", () => TapTile(owned: true, equipped: false), 1.2),
            C("08_Avatar_Common", () => TapRarity(AlienDefense.Online.Social.CosmeticRarity.Common, owned: false), 1.2),
            new Step
            {
                Name = "09_Avatar_LockedPreview", Act = () => TapTile(owned: false, equipped: false), Wait = 1.2, Responsive = true, WholeCanvas = true,
                Crops = new[] { ("10_PurchaseUnavailable_Crop", new[] { EW + "Requirement", EW + "Action" }) }
            },
            C("11_Avatar_MythicAnimated", () => { ScrollEdit(0f); TapId("a_020"); }, 1.5),
            C("12_Avatar_CollectionBottom", () => ScrollEdit(0f), 0.8),
            new Step { Name = "13_FrameCollection", Act = () => { ScrollEdit(1f); TapEditTab(1); }, Wait = 1.5, WholeCanvas = true, AlsoAs = new[] { "14_Frame_Equipped" } },
            C("15_Frame_LegendaryAnimated", () => { ScrollEdit(0f); TapId("f_silver"); }, 1.5),
            C("16_Frame_MythicAnimated", () => TapId("f_celestial"), 1.5),
            C("17_Frame_CollectionBottom", () => ScrollEdit(0f), 0.8),
            C("18_Modal_BlocksBottomNav", () => ProbeBottomNavUnderModal(), 0.5),
            C("19_Profile_AfterClose", () => { TapEditClose(); LogEditState("after close"); }, 1.2),
            C("20_Reopen_StartsFromEquipped", () => { SocialP()?.OpenEditProfile(false); LogEditState("after reopen"); }, 1.5),
            C("21_Settings_Navigation", () => { TapEditClose(); ProfileSettings(); }, 1.5),
        };

        private static void TapId(string id)
        {
            AlienDefense.UI.Social.EditProfileView v = EditV();
            AlienDefense.Online.Social.CosmeticDefinition d = AlienDefense.Online.Social.CosmeticCatalog.Find(id);
            if (v == null || d == null) { Log.Add("TapId: " + id + " not found"); return; }
            var items = new List<AlienDefense.Online.Social.CosmeticDefinition>();
            AlienDefense.Online.Social.CosmeticCatalog.Of(d.Kind, items);
            int index = items.FindIndex(x => x.Id == id);
            AlienDefense.UI.Social.CosmeticTileView[] tiles = v.GetComponentsInChildren<AlienDefense.UI.Social.CosmeticTileView>(false);
            if (index < 0 || index >= tiles.Length) { Log.Add("TapId: no tile for " + id); return; }
            if (new SerializedObject(tiles[index]).FindProperty("_button").objectReferenceValue is Button b) b.onClick.Invoke();
            Log.Add("selected (preview only) " + id + " = " + d.Name + " (" + d.Rarity + (d.IsAnimated ? ", animated" : "") + ")");
        }

        private static void TapRarity(AlienDefense.Online.Social.CosmeticRarity rarity, bool owned)
        {
            var items = new List<AlienDefense.Online.Social.CosmeticDefinition>();
            AlienDefense.Online.Social.CosmeticCatalog.Of(AlienDefense.Online.Social.CosmeticKind.Avatar, items);
            AlienDefense.UI.Social.EditProfileView v = EditV();
            AlienDefense.UI.Social.CosmeticTileView[] tiles = v != null ? v.GetComponentsInChildren<AlienDefense.UI.Social.CosmeticTileView>(false) : Array.Empty<AlienDefense.UI.Social.CosmeticTileView>();
            for (int i = 0; i < items.Count && i < tiles.Length; i++)
            {
                bool isLocked = new SerializedObject(tiles[i]).FindProperty("_locked").objectReferenceValue is GameObject l && l.activeSelf;
                if (items[i].Rarity != rarity || isLocked == owned) continue;
                TapId(items[i].Id);
                return;
            }

            int any = items.FindIndex(x => x.Rarity == rarity); // every item of that rarity is in the other state: show one anyway
            if (any >= 0) { Log.Add("no " + rarity + " avatar with owned=" + owned + ", showing " + items[any].Id); TapId(items[any].Id); }
            else Log.Add("no " + rarity + " avatar");
        }

        /// <summary>Modal check on the LIVE screen: what a tap on the bottom-bar Settings tile would hit while Edit Profile is open.</summary>
        private static void ProbeBottomNavUnderModal()
        {
            AlienDefense.UI.Profile.ProfileView pv = Object.FindFirstObjectByType<AlienDefense.UI.Profile.ProfileView>(FindObjectsInactive.Include);
            var es = UnityEngine.EventSystems.EventSystem.current;
            Transform tile = pv != null ? pv.transform.Find("BottomBar/SettingsButton") : null;
            if (es == null || tile == null) { Log.Add("modal probe: no EventSystem / tile"); return; }
            Canvas canvas = tile.GetComponentInParent<Canvas>().rootCanvas;
            Camera cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            var rt = (RectTransform)tile;
            Vector2 point = RectTransformUtility.WorldToScreenPoint(cam, rt.TransformPoint(rt.rect.center));
            var hits = new List<UnityEngine.EventSystems.RaycastResult>();
            es.RaycastAll(new UnityEngine.EventSystems.PointerEventData(es) { position = point }, hits);
            string top = hits.Count > 0 ? AnimationUtility.CalculateTransformPath(hits[0].gameObject.transform, null) : "nothing";
            bool blocked = hits.Count > 0 && !hits[0].gameObject.transform.IsChildOf(tile);
            Log.Add("modal probe (Edit Profile open, tap on the Settings tile): top hit = " + top + " -> " + (blocked ? "BLOCKED by the modal" : "REACHES the bottom bar"));
        }

        private static void LogEditState(string when)
        {
            AlienDefense.UI.Social.EditProfileView v = EditV();
            if (v == null) return;
            var so = new SerializedObject(v);
            var root = so.FindProperty("_root").objectReferenceValue as GameObject;
            var action = so.FindProperty("_actionLabel").objectReferenceValue as TMP_Text;
            var name = so.FindProperty("_name").objectReferenceValue as TMP_Text;
            int fx = v.GetComponentsInChildren<AlienDefense.UI.Social.CosmeticFxPlayer>(false).Count(p => p.isActiveAndEnabled);
            Log.Add(when + ": popup open=" + (root != null && root.activeInHierarchy) + ", preview=" + (name != null ? name.text : "?") + ", action=" + (action != null ? action.text : "?") + ", active fx players=" + fx);
        }

        private static Step[] Steps => Tag == V3Tag ? StepsV3 : Tag == V4Tag ? StepsV4 : Tag == ProfileV21 ? StepsProfileV21 : Tag == SocialV2 ? StepsSocialV2 : Tag == RankingsV5 ? StepsRankingsV5 : Tag == BaseV2 ? StepsBaseV2 : Tag == DefenseV2 ? StepsDefenseV2 : Tag == TileFx ? StepsTileFx : Tag == AvatarAnim ? StepsAvatarAnim : IsProfileTag(Tag) ? StepsProfile : StepsV2;

        // Rankings V5 polish: the real Rankings popup (whole canvas), every main tab + a second filter; nothing is submitted
        private static readonly Step[] StepsRankingsV5 =
        {
            S("open", () => Presenter()?.Open(), 3.0),
            C("01_Personal", () => Click("Tab_PERSONAL"), 2.0, true),
            C("02_Global_Campaign_AllTime", () => Click("Tab_GLOBAL"), 4.5, true),
            C("03_Global_Power_Week", () => { Click("Cat_POWER"); Click("Period_WEEK"); }, 4.0),
            C("04_Global_ScrolledToEnd", () => { Click("Cat_CAMPAIGN"); Click("Period_ALL-TIME"); ScrollLive(Panel()?.transform.Find("SafeFrame/Window/GlobalPage"), 0f); }, 4.0),
            C("05_Season", () => Click("Tab_SEASON"), 3.0, true),
            C("06_Friends", () => Click("Tab_FRIENDS"), 4.5, true),
            // V5.1: the season sheets (read-only: open / close, nothing claimed)
            C("07_Season_Legacy", () => { Click("Tab_SEASON"); ClickNamed("SeasonHistoryButton"); }, 3.5, true),
            C("08_Season_Rewards", () => { CloseSheet(); ClickNamed("SeasonRewardsButton"); }, 4.5, true),
        };

        private static void CloseSheet()
        {
            foreach (AlienDefense.UI.Leaderboard.GalacticSheetView v in Object.FindObjectsByType<AlienDefense.UI.Leaderboard.GalacticSheetView>(FindObjectsSortMode.None))
            {
                if (v.IsOpen && new SerializedObject(v).FindProperty("_closeButton").objectReferenceValue is Button b) b.onClick.Invoke();
            }
        }

        // Premium Base UI V2: the real Base tab + building popups on the real save (open / close only - nothing is built,
        // finished or spent); the other button states are SIMULATION ONLY fixtures applied to the canvas COPY.
        private static readonly Step[] StepsBaseV2 =
        {
            S("open", () => Object.FindFirstObjectByType<AlienDefense.UI.MainMenu.MenuShellPresenter>()?.SwitchTab(AlienDefense.UI.MainMenu.MenuTab.Base), 4.0),
            C("01_Base_Objective", () => { }, 1.0, true),
            C("02_CentralBuilding", () => OpenBuilding("central_building"), 1.5, true),
            C("03_WeaponWorkshop", () => OpenBuilding("weapon_workshop"), 1.5),
            C("04_GeneticsResearchCenter", () => OpenBuilding("research_center"), 1.5, true),
            C("05_PatrolPost", () => OpenBuilding("patrol_post"), 1.5),
            C("06_Sawmill", () => OpenBuilding("sawmill"), 1.5),
            // (requirements not met = real data: 04_GeneticsResearchCenter)
            C("07_UnderConstruction_Fixture", () => OpenBuilding("central_building"), 1.5, false, copy => BaseFixture(copy, 1)),
            C("08_MaxLevel_Fixture", () => { }, 0.5, false, copy => BaseFixture(copy, 2)),
            S("close", () => BasePresenterCall("ClosePopup"), 0.5),
        };

        // Galactic Defense Premium V2: the real Defense tab on the real save (open / switch / scroll only - nothing is bought,
        // unlocked or levelled); every entry of the catalog gets its Core Stats shot, special towers Full Stats + About.
        // Edit Profile collection: animated tiles (two frames of the Avatar tab, then the Frame tab) - opening / tabs only
        private static readonly Step[] StepsTileFx =
        {
            S("open", () => ProfileP()?.Open(), 3.0),
            new Step { Name = "01_AvatarTiles_A", Act = () => SocialP()?.OpenEditProfile(false), Wait = 2.0, WholeCanvas = true },
            new Step { Name = "02_AvatarTiles_B", Act = () => { }, Wait = 0.45, WholeCanvas = true },
            new Step { Name = "03_FrameTiles_A", Act = () => TapEditTab(1), Wait = 1.5, WholeCanvas = true },
            new Step { Name = "04_FrameTiles_B", Act = () => { }, Wait = 0.45, WholeCanvas = true },
            new Step { Name = "05_FrameTiles_Bottom", Act = () => ScrollEdit(0f), Wait = 1.0, WholeCanvas = true },
            new Step { Name = "06_AvatarTiles_Bottom_A", Act = () => { TapEditTab(0); ScrollEdit(0f); }, Wait = 1.2, WholeCanvas = true },
            new Step { Name = "07_AvatarTiles_Bottom_B", Act = () => { }, Wait = 1.7, WholeCanvas = true },
        };

        // Premium Avatar Animation V2: every avatar 01-20 selected (preview only - nothing bought / equipped) in the real Edit Profile
        // at 1080x2400. Animated ones get two extra frozen QA poses (blink, signature mid) so the stills show the per-part motion.
        private static Step[] _stepsAvatarAnim;

        private static Step[] StepsAvatarAnim
        {
            get
            {
                if (_stepsAvatarAnim != null) return _stepsAvatarAnim;
                var list = new List<Step>
                {
                    new Step { Name = "00_CommanderProfile_Card", Act = () => { ProfileP()?.Open(); }, Wait = 3.0, WholeCanvas = true },
                    S("log_profile", () => LogAnimators("profile open"), 0.2),
                    new Step { Name = "00b_EditProfile_Open", Act = () => SocialP()?.OpenEditProfile(false), Wait = 2.0, WholeCanvas = true },
                };
                for (int n = 1; n <= 20; n++)
                {
                    string id = "a_" + n.ToString("000"), tag = n.ToString("00");
                    float scroll = n <= 9 ? 1f : n <= 15 ? 0.5f : 0f;
                    list.Add(new Step
                    {
                        Name = tag + "_" + id + "_live", Act = () => { PreviewAnim()?.QaHold(false); ScrollEdit(scroll); TapId(id); }, Wait = 1.3, WholeCanvas = true,
                        Crops = new[] { (tag + "_" + id + "_live_crop", new[] { EW + "Preview" }) }
                    });
                    list.Add(S("log_" + id, () => LogAnimators(id), 0.1));
                    if (n <= 10) continue;
                    list.Add(new Step
                    {
                        Name = tag + "_" + id + "_blink", Act = () => { var a = PreviewAnim(); a?.QaHold(true); a?.QaPose(1f, true, -1f); }, Wait = 0.3, WholeCanvas = true,
                        Crops = new[] { (tag + "_" + id + "_blink_crop", new[] { EW + "Preview" }) }
                    });
                    list.Add(new Step
                    {
                        Name = tag + "_" + id + "_signature", Act = () => { var a = PreviewAnim(); a?.QaHold(true); a?.QaPose(1f, false, 0.4f); }, Wait = 0.3, WholeCanvas = true,
                        Crops = new[] { (tag + "_" + id + "_signature_crop", new[] { EW + "Preview" }) }
                    });
                }

                list.Add(new Step { Name = "21_Grid_Premium_Tiles", Act = () => { PreviewAnim()?.QaHold(false); ScrollEdit(0f); }, Wait = 1.5, WholeCanvas = true });
                list.Add(S("log_grid", () => LogAnimators("grid bottom"), 0.1));
                list.Add(new Step { Name = "22_FrameTab_NoCharacter", Act = () => TapEditTab(1), Wait = 1.2, WholeCanvas = true });
                list.Add(S("log_frames", () => LogAnimators("frame tab"), 0.1));
                return _stepsAvatarAnim = list.ToArray();
            }
        }

        private static AlienDefense.UI.Social.AvatarCharacterAnimator PreviewAnim()
        {
            AlienDefense.UI.Social.EditProfileView v = EditV();
            var prev = v != null ? new SerializedObject(v).FindProperty("_preview").objectReferenceValue as AlienDefense.UI.Social.CosmeticAvatarView : null;
            return prev != null ? prev.Character : null;
        }

        /// <summary>Real runtime state of every character animator in the scene (what is animating, quality, grid size).</summary>
        private static void LogAnimators(string when)
        {
            var all = Object.FindObjectsByType<AlienDefense.UI.Social.AvatarCharacterAnimator>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            var parts = new List<string>();
            foreach (var a in all)
            {
                if (a.Profile == null) continue;
                string path = a.transform.parent != null ? a.transform.parent.name + "/" + a.name : a.name;
                parts.Add(a.Profile.Id + "@" + path + " " + a.CurrentQuality + (a.IsAnimating ? " animating" : " idle") + " verts=" + a.VertexCount);
            }

            Log.Add("[anim " + when + "] " + all.Length + " animators, " + parts.Count + " with a profile: " + string.Join(" | ", parts));
        }

        private static Step[] _stepsDefense;

        private static Step[] StepsDefenseV2
        {
            get
            {
                if (_stepsDefense != null) return _stepsDefense;
                var list = new List<Step>
                {
                    S("open", () => Object.FindFirstObjectByType<AlienDefense.UI.MainMenu.MenuShellPresenter>()?.SwitchTab(AlienDefense.UI.MainMenu.MenuTab.Defense), 3.5),
                    C("01_Collection", () => DefScroll(1f), 1.0, true),
                    C("02_Collection_Bottom_GetCard", () => DefScroll(0f), 1.0, true),
                    C("03_CritDamage_Info", () => { DefScroll(1f); DefViewButton("_critInfoButton"); }, 1.0),
                    S("crit_close", () => DefViewButton("_critTooltipDismiss"), 0.5),
                };
                for (int i = 0; i < 14; i++)
                {
                    int index = i;
                    list.Add(C("1" + (i < 10 ? "0" : "") + i + "_Core_Entry" + i, () => DefOpen(index), 1.6, i == 4));
                }

                string[] full = { "tower_singularity", "tower_arc_tesla", "tower_cryo", "tower_quantum_missile", "tower_storm_coil", "tower_omega" };
                foreach (string id in full)
                {
                    string t = id;
                    list.Add(C("30_Full_" + t.Replace("tower_", ""), () => { DefOpenId(t); DefTab(1); }, 1.4));
                }

                list.Add(C("31_Full_Singularity_Tooltip", () => { DefOpenId("tower_singularity"); DefTab(1); DefHelp(); }, 1.2));
                foreach (string id in new[] { "tower_singularity", "tower_arc_tesla", "tower_omega" })
                {
                    string t = id;
                    list.Add(C("40_About_" + t.Replace("tower_", ""), () => { DefOpenId(t); DefTab(2); }, 1.6, t == "tower_singularity"));
                }

                // SIMULATION ONLY (the canvas copy): states the real save cannot show without spending resources
                list.Add(C("50_Upgrade_Ready_Fixture", () => { DefOpenId("tower_arc_tesla"); }, 1.4, false, copy => DefUpgradeFixture(copy, false)));
                list.Add(C("51_MaxLevel_Fixture", () => { }, 0.5, false, copy => DefUpgradeFixture(copy, true)));
                list.Add(S("close", () => DefPopupButton("_closeButton"), 0.5));
                return _stepsDefense = list.ToArray();
            }
        }

        private static AlienDefense.UI.Defense.DefenseScreenPresenter DefPresenter() =>
            Object.FindFirstObjectByType<AlienDefense.UI.Defense.DefenseScreenPresenter>(FindObjectsInactive.Include);

        private static System.Collections.IList DefEntries()
        {
            var p = DefPresenter();
            return p?.GetType().GetField("_entries", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.GetValue(p) as System.Collections.IList;
        }

        private static void DefOpen(int index)
        {
            var p = DefPresenter();
            System.Collections.IList entries = DefEntries();
            if (p == null || entries == null || index >= entries.Count) { Log.Add("defense: entry " + index + " not found"); return; }
            var e = (AlienDefense.UI.Defense.DefenseEntry)entries[index];
            Log.Add("Entry" + index + " = " + e.Id + " (" + e.Title + ")");
            p.GetType().GetMethod("OpenPopup", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.Invoke(p, new object[] { index });
            DefTab(0);
        }

        private static void DefOpenId(string id)
        {
            System.Collections.IList entries = DefEntries();
            for (int i = 0; entries != null && i < entries.Count; i++)
            {
                if (((AlienDefense.UI.Defense.DefenseEntry)entries[i]).Id == id) { DefOpen(i); return; }
            }

            Log.Add("defense: " + id + " not found");
        }

        private static void DefUpgradeFixture(GameObject copy, bool max)
        {
            var view = copy.GetComponentInChildren<AlienDefense.UI.Defense.TowerDetailPopupView>(true);
            Transform up = view != null ? view.transform.Find("Panel/Frame/Content/CorePage/UpgradePanel") : null;
            if (up == null) { Log.Add("fixture: upgrade panel not found"); return; }
            Transform reason = up.Find("Reason");
            if (reason != null) reason.gameObject.SetActive(false);
            if (max)
            {
                up.Find("CostRow")?.gameObject.SetActive(false);
                up.Find("LevelUpButton")?.gameObject.SetActive(false);
                up.Find("MaxLabel")?.gameObject.SetActive(true);
                if (view.transform.Find("Panel/Frame/Content/CorePage/LevelPlate/Level")?.GetComponent<TMP_Text>() is TMP_Text lv) lv.text = "Level 10";
                return;
            }

            void Line(string group, string text)
            {
                if (up.Find("CostRow/" + group + "/Text")?.GetComponent<TMP_Text>() is TMP_Text t) t.text = text;
                if (up.Find("CostRow/" + group + "/Body/Bar/Fill")?.GetComponent<Image>() is Image fill)
                {
                    fill.fillAmount = 1f;
                    fill.color = new Color(0.45f, 0.95f, 0.3f, 1f);
                }
            }

            Line("Coins", "800/270");
            Line("Cards", "40/34");
            if (up.Find("LevelUpButton")?.GetComponent<Image>() is Image b) b.sprite = AlienDefense.EditorTools.MenuUi.MenuUiFactory.Kit("Kit_Button_Green");
        }

        private static AlienDefense.UI.Defense.TowerDetailPopupView DefPopup() =>
            Object.FindFirstObjectByType<AlienDefense.UI.Defense.TowerDetailPopupView>(FindObjectsInactive.Include);

        private static void DefTab(int i)
        {
            var popup = DefPopup();
            if (popup == null) return;
            SerializedProperty tabs = new SerializedObject(popup).FindProperty("_tabButtons");
            if (tabs != null && i < tabs.arraySize && tabs.GetArrayElementAtIndex(i).objectReferenceValue is Button b) b.onClick.Invoke();
        }

        private static void DefPopupButton(string field)
        {
            var popup = DefPopup();
            if (popup != null && new SerializedObject(popup).FindProperty(field)?.objectReferenceValue is Button b) b.onClick.Invoke();
        }

        private static void DefViewButton(string field)
        {
            var view = Object.FindFirstObjectByType<AlienDefense.UI.Defense.DefenseScreenView>(FindObjectsInactive.Include);
            if (view != null && new SerializedObject(view).FindProperty(field)?.objectReferenceValue is Button b) b.onClick.Invoke();
            else Log.Add("defense: " + field + " not found");
        }

        private static void DefHelp()
        {
            var popup = DefPopup();
            if (popup == null) return;
            foreach (Button b in popup.GetComponentsInChildren<Button>(false))
            {
                if (b.name == "HelpButton" && b.isActiveAndEnabled) { b.onClick.Invoke(); return; }
            }

            Log.Add("defense: no help button visible");
        }

        private static void DefScroll(float normalized)
        {
            var view = Object.FindFirstObjectByType<AlienDefense.UI.Defense.DefenseScreenView>(FindObjectsInactive.Include);
            ScrollRect sr = view != null ? view.transform.Find("DefenseRoot/Scroll")?.GetComponent<ScrollRect>() : null; // not the parked legacy list
            if (sr == null) { Log.Add("defense: scroll not found"); return; }
            Canvas.ForceUpdateCanvases();
            sr.verticalNormalizedPosition = normalized;
        }

        private static void BasePresenterCall(string method, params object[] args)
        {
            var p = Object.FindFirstObjectByType<AlienDefense.UI.BaseBuilding.BaseWorldPresenter>(FindObjectsInactive.Include);
            System.Reflection.MethodInfo m = p != null ? p.GetType().GetMethod(method, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic) : null;
            if (m != null) m.Invoke(p, args);
            else Log.Add("base: " + method + " not found");
        }

        private static void OpenBuilding(string id)
        {
            BasePresenterCall("ClosePopup");
            foreach (AlienDefense.Base.BaseBuildingView v in Object.FindObjectsByType<AlienDefense.Base.BaseBuildingView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (v.Definition != null && v.Definition.Id == id)
                {
                    BasePresenterCall("OpenBuildingPopup", v);
                    return;
                }
            }

            Log.Add("base: building " + id + " not found");
        }

        /// <summary>SIMULATION ONLY (the copy): 0 requirements not met, 1 under construction, 2 max level.</summary>
        private static void BaseFixture(GameObject copy, int state)
        {
            var view = copy.GetComponentInChildren<AlienDefense.UI.BaseBuilding.BaseBuildingPopupView>(true);
            if (view == null) return;
            var icon = new SerializedObject(view).FindProperty("_heroIcon").objectReferenceValue as Image;
            Sprite art = icon != null ? icon.sprite : null;
            // rows copied from the live popup are not in the copy view pool: hide them so only the fixture rows show
            if (new SerializedObject(view).FindProperty("_requirementRows").objectReferenceValue is Transform rows)
            {
                foreach (Transform r in rows) r.gameObject.SetActive(false);
            }

            view.BeginRequirements();
            if (state == 0)
            {
                view.AddRequirement(art, "Central Building", "Requires Level 2", null, -1f, false, () => { });
                view.AddRequirement(null, "Building Materials", null, "0 / 10", 0f, false, null);
            }

            view.EndRequirements();
            view.SetConstructionTime(state == 0 ? "5s" : null);
            view.SetProgress(state == 1 ? 0.6f : -1f, "2s remaining");
            if (state == 2) view.SetHero(art, "Lv. 3", null);
            view.SetStart(state == 0, false, "START · 5s");
            view.SetFinish(state != 2, state == 1, state == 1 ? "FINISH NOW  1" : "FINISH 1");
            view.SetMaxLevel(state == 2);
        }

        // Friends Premium V2: the real social presenters on DEVELOPMENT data; taps only open screens / tabs / a search (nothing is sent).
        private static readonly Step[] StepsSocialV2 =
        {
            S("open", () => { }, 2.0),
            C("01_Friends", () => { ClickNamed("FriendsButton"); }, 4.0, true),
            C("02_Add_Search", () => { FcTab("Tab_ADD"); FcSearch("Star"); }, 4.0),
            C("03_Requests_Received", () => { FcTab("Tab_REQUESTS"); FcClick("RequestTools/Received"); }, 3.0),
            C("04_Requests_Sent", () => FcClick("RequestTools/Sent"), 3.0),
            C("05_Blocked", () => FcTab("Tab_BLOCKED"), 3.0),
            C("06_Gifts_Receive", () => { FcTab("Tab_GIFTS"); FcClick("GiftTools/Receive"); }, 3.5),
            C("07_Gifts_Send", () => FcClick("GiftTools/Send"), 3.0),
            C("08_FriendProfile", () => { FcTab("Tab_FRIENDS"); OpenRow("CosmicRanger"); }, 4.0, true),
            C("08c_MyProfile", () => { CloseView<AlienDefense.UI.Social.PublicProfileView>(); FcClick("IdentityCard"); }, 3.5),
            C("09_Privacy", () => { CloseView<AlienDefense.UI.Social.PublicProfileView>(); FcClick("Privacy"); }, 3.0),
            // OFF / restricted state on the COPY only (labelled SIMULATION ONLY): nothing is saved, the account keeps its settings
            new Step
            {
                Name = "09b_Privacy_Off_Fixture", Act = () => { }, Wait = 0.5, WholeCanvas = true,
                Fixture = copy =>
                {
                    AlienDefense.UI.Social.SocialPrivacyView pv = copy.GetComponentInChildren<AlienDefense.UI.Social.SocialPrivacyView>(true);
                    pv?.SetValues(new AlienDefense.Online.Social.SocialPrivacy(AlienDefense.Online.Social.RequestPolicy.Nobody, false, false, AlienDefense.Online.Social.ProfileVisibility.Private), "ON", "OFF");
                }
            },
            C("10_Honor_Achievements", () => { CloseView<AlienDefense.UI.Social.SocialPrivacyView>(); FcClick("Honors"); }, 3.5),
            C("11_Honor_Titles", () => HonorTab("Tab_TITLES"), 2.5),
            C("12_Honor_Frames", () => HonorTab("Tab_FRAMES"), 2.5),
            C("13_Honor_Frames_Collection", () => HonorScroll(0.55f), 1.5),
        };

        private static Transform Fc() => GameObject.Find("FriendsCenterPanel")?.transform.Find("SafeFrame/Window");

        private static void ClickNamed(string name)
        {
            Button b = Object.FindObjectsByType<Button>(FindObjectsSortMode.None).FirstOrDefault(x => x.name == name && x.isActiveAndEnabled);
            if (b != null) b.onClick.Invoke();
            else Log.Add("click: " + name + " not found");
        }

        private static void FcClick(string path)
        {
            Button b = Fc()?.Find(path)?.GetComponent<Button>();
            if (b != null) b.onClick.Invoke();
            else Log.Add("click: " + path + " not found");
        }

        private static void FcTab(string tab) => FcClick(tab);

        private static void FcSearch(string query)
        {
            TMP_InputField input = Fc()?.Find("AddTools/Search")?.GetComponent<TMP_InputField>();
            if (input == null) { Log.Add("search field not found"); return; }
            input.text = query;
            FcClick("AddTools/SearchButton");
            Log.Add("searched \"" + query + "\" (read-only directory query)");
        }

        private static void OpenRow(string name)
        {
            foreach (AlienDefense.UI.Social.SocialRowView row in Fc() != null ? Fc().GetComponentsInChildren<AlienDefense.UI.Social.SocialRowView>(false) : Array.Empty<AlienDefense.UI.Social.SocialRowView>())
            {
                if (row.Model == null || row.Model.Name != name) continue;
                if (new SerializedObject(row).FindProperty("_rowButton").objectReferenceValue is Button b) b.onClick.Invoke();
                Log.Add("opened the public profile of " + name);
                return;
            }

            Log.Add("row " + name + " not found");
        }

        private static void CloseView<T>() where T : Component
        {
            T v = Object.FindFirstObjectByType<T>(FindObjectsInactive.Include);
            if (v != null && new SerializedObject(v).FindProperty("_close").objectReferenceValue is Button b) b.onClick.Invoke();
        }

        private static void HonorScroll(float normalized)
        {
            AlienDefense.UI.Social.AchievementCenterView v = Object.FindFirstObjectByType<AlienDefense.UI.Social.AchievementCenterView>(FindObjectsInactive.Include);
            if (v != null && new SerializedObject(v).FindProperty("_scroll").objectReferenceValue is ScrollRect sr)
            {
                sr.StopMovement();
                sr.verticalNormalizedPosition = normalized;
                Log.Add("honor list scrolled to " + normalized.ToString("0.00"));
            }
        }

        private static void HonorTab(string tab)
        {
            AlienDefense.UI.Social.AchievementCenterView v = Object.FindFirstObjectByType<AlienDefense.UI.Social.AchievementCenterView>(FindObjectsInactive.Include);
            Transform t = v != null ? v.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == tab) : null;
            if (t != null && t.GetComponent<Button>() is Button b) b.onClick.Invoke();
            else Log.Add("honor tab " + tab + " not found");
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying || !EditorPrefs.GetBool(PrefActive, false) || EditorApplication.timeSinceStartup < _next) return;
            try
            {
                if (_step > 0)
                {
                    Step prev = Steps[_step - 1];
                    if (prev.Name != "open" && !prev.Name.StartsWith("log_", StringComparison.Ordinal)) Capture(prev); // log_ steps only record runtime state
                }

                if (_step >= Steps.Length)
                {
                    Finish();
                    return;
                }

                Steps[_step].Act();
                _next = EditorApplication.timeSinceStartup + Steps[_step].Wait;
                _step++;
            }
            catch (Exception e)
            {
                Log.Add("ERROR at step " + _step + ": " + e.Message);
                Finish();
            }
        }

        private static void Finish()
        {
            EditorApplication.update -= Tick;
            string dir = Dir(Tag);
            Directory.CreateDirectory(dir);
            string intro = IsProfileTag(Tag)
                ? "# Player Profile V2 - Play-mode captures (" + Tag + ")\n\nReal game data in Play mode (Bootstrap -> MainMenu, real ProfilePresenter / EditProfilePresenter, real save and wallet read). " +
                  "Each image is a render of a COPY of the whole MainMenu canvas at the given resolution (the live game is not touched). A tile tap only SELECTS (preview); nothing is bought or equipped. Not device captures.\n\n" +
                  "Images whose name ends in `_Fixture` are **SIMULATION ONLY**: a local fixture applied to the copy (labelled in the image); nothing was bought, spent, unlocked or written to the save or the cloud.\n\n"
                : null;
            File.WriteAllText(Path.Combine(dir, "README.md"), intro != null ? intro + string.Join("\n", Log.Select(l => "- " + l)) + "\n" :
                "# Galactic Rankings - Play-mode captures (" + Tag + ")\n\nReal game data in Play mode (Bootstrap -> MainMenu, real LeaderboardPresenter, real online read). Each image is a render of a COPY of the populated panel at the given resolution (the copy is re-laid out; the live game is not touched). Not device captures.\n\n" +
                "Images whose name ends in `_Fixture` are **SIMULATION ONLY**: a local fixture applied to the copy (labelled in the image); nothing was written to the leaderboard, the save or the cloud. Crops (`03`, `04`, `06`, `09`, `19`, `20`, `21_*`) are cut from the real-data image of the same step.\n\n" +
                string.Join("\n", Log.Select(l => "- " + l)) + "\n");
            Log.Clear();
            if (_preview.IsValid()) EditorSceneManager.ClosePreviewScene(_preview);
            EditorApplication.isPlaying = false;
        }

        private static LeaderboardPresenter Presenter() => Object.FindFirstObjectByType<LeaderboardPresenter>(FindObjectsInactive.Include);

        private static LeaderboardPanelView Panel() => Object.FindFirstObjectByType<LeaderboardPanelView>(FindObjectsInactive.Include);

        private static void Click(string name)
        {
            LeaderboardPanelView panel = Panel();
            Transform t = panel != null ? panel.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == name) : null;
            Button b = t != null ? t.GetComponent<Button>() : null;
            if (b != null && b.gameObject.activeInHierarchy) b.onClick.Invoke();
            else Log.Add("button " + name + " not available");
        }

        private static void Tier(int index)
        {
            // a real tap on the card (Select(i, true) -> clamped snap, finished during the step wait)
            SeasonTierGalleryView g = Panel()?.SeasonGallery;
            if (g == null) return;
            var cards = typeof(SeasonTierGalleryView).GetField("_cards", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.GetValue(g) as SeasonTierGalleryView.Card[];
            Button button = cards != null && index < cards.Length ? cards[index].Button : null;
            if (button != null && button.gameObject.activeInHierarchy) button.onClick.Invoke();
            else
            {
                Log.Add("tier card " + index + " button not found - selected without snap");
                g.Select(index, false);
            }
        }

        // ------------------------------------------------------------------ fixtures (COPY only, SIMULATION ONLY)

        private static Sprite FixtureAvatar(int id)
        {
            LeaderboardPresenter p = Presenter();
            var m = typeof(LeaderboardPresenter).GetMethod("Avatar", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            return p != null && m != null ? m.Invoke(p, new object[] { id }) as Sprite : null;
        }

        private static readonly Color FixtureColor = new Color(1f, 0.85f, 0.2f, 1f);

        private static void FixtureManyPlayers(GameObject copy)
        {
            var v = copy.GetComponent<LeaderboardPanelView>();
            string[] names =
            {
                "NovaStriker", "Commander Zyx-Prime of the Andromeda Fleet", "QuasarQueen", "Orbitron", "VoidPilot", "LunaRaider",
                "StarForge", "CometKid", "NebulaNine", "AstroAce", "PulsarPete", "GammaGirl",
            };
            int[] scores = { 2458900, 1987450, 1503220, 1312000, 1250300, 998750, 874020, 702310, 655000, 512480, 401200, 299990 };
            var entries = new LeaderboardEntry[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                entries[i] = new LeaderboardEntry { Rank = i + 1, Kind = LeaderboardEntryKind.Player, DisplayName = names[i], AvatarId = i % 6, Score = scores[i], IsCurrentPlayer = i == 4 };
            }

            v.SetGlobalState(null, null, false, false, true);
            v.SetConnection("SIMULATION ONLY  -  LOCAL FIXTURE", FixtureColor);
            v.SetSync("SIMULATION ONLY  -  NOT ONLINE DATA", FixtureColor);
            for (int place = 0; place < 3; place++) v.GlobalPodium.SetSlot(place, FixtureAvatar(entries[place].AvatarId), names[place], scores[place].ToString("N0"), string.Empty);
            v.GlobalList.ReducedMotion = true;
            v.GlobalList.SetData(entries.Length, (row, i) =>
            {
                row.Bind(i, entries[i], FixtureAvatar(entries[i].AvatarId), names[i] + (entries[i].IsCurrentPlayer ? "  (YOU)" : string.Empty), string.Empty, null, true);
                row.SetExtra(null, false);
                row.SetFrame(null);
            }, true);
            v.SetStickyVisible(true);
            v.SetSticky("#5", FixtureAvatar(4), "VoidPilot", "You  -  SIMULATION ONLY", scores[4].ToString("N0"), 5);
        }

        private static void FixtureOffline(GameObject copy)
        {
            var v = copy.GetComponent<LeaderboardPanelView>();
            v.SetConnection("OFFLINE RECORDS  (SIMULATION ONLY)", new Color(1f, 0.62f, 0.3f, 1f));
            v.SetSync(null, FixtureColor);
            // the presenter's real offline texts (LeaderboardPresenter, NotSignedIn branch)
            v.SetGlobalState("OFFLINE RECORDS", "You are offline, so live rankings cannot load. Your Personal Records keep working and nothing is lost.", false, true, false);
        }

        private static void FixtureEmptyBoard(GameObject copy)
        {
            var v = copy.GetComponent<LeaderboardPanelView>();
            v.SetConnection("ONLINE  -  GLOBAL RANKINGS  (SIMULATION ONLY)", FixtureColor);
            v.SetGlobalState("NO RANKINGS YET",
                "No commander has a verified score on this board yet. You: UNRANKED.\nWin any level while online to post your first verified score - every victory also counts in Personal Records.", false, false, false);
            v.SetNetworkStyle(false, new Color(0.72f, 0.84f, 0.91f, 1f));
            v.SetStickyVisible(true);
            v.SetSticky("-", FixtureAvatar(0), "VoidPilot", "UNRANKED  -  no verified online score yet", "-");
        }

        private static void FixtureUpcomingSeason(GameObject copy)
        {
            var v = copy.GetComponent<LeaderboardPanelView>();
            SeasonTierGalleryView g = v.SeasonGallery;
            var live = typeof(SeasonTierGalleryView).GetField("_models", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.GetValue(Panel().SeasonGallery) as SeasonTierCardModel[];
            if (live == null) return;
            SeasonTierCardModel[] models = (SeasonTierCardModel[])live.Clone(); // real names + requirements; only the standing is a fixture
            for (int i = 0; i < models.Length; i++)
            {
                models[i].Reached = models[i].Tier <= SeasonRankTier.Gold;
                models[i].Current = models[i].Tier == SeasonRankTier.Gold;
            }

            g.SetHero(new SeasonHeroModel
            {
                State = SeasonScreenState.Upcoming, Title = "GALACTIC SEASON 1", Status = "STARTS IN 2D 6H  -  SIMULATION ONLY",
                Message = "Local fixture: an upcoming season with a known start time and a Gold standing. Not online data.",
            });
            v.SetConnection("GALACTIC SEASON 1  -  UPCOMING  (SIMULATION ONLY)", FixtureColor);
            g.ReducedMotion = true;
            g.SetTiers(models, false);
            g.Select(3, false); // Platinum: above the fixture standing -> lock icon
            ScrollRect sr = g.GetComponent<ScrollRect>();
            var contentX = typeof(SeasonTierGalleryView).GetMethod("ContentXFor", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (sr != null && sr.content != null && contentX != null) sr.content.anchoredPosition = new Vector2((float)contentX.Invoke(g, new object[] { 3 }), sr.content.anchoredPosition.y);
        }

        // ------------------------------------------------------------------ capture

        private static void Capture(Step step)
        {
            if (!_preview.IsValid()) _preview = EditorSceneManager.NewPreviewScene();
            string dir = Dir(Tag);
            Directory.CreateDirectory(dir);
            bool v3 = Tag == V3Tag || Tag == V4Tag || IsProfileTag(Tag);
            bool menu = step.Name.StartsWith(v3 ? "01_MainMenu" : "18_", StringComparison.Ordinal);
            GameObject source = menu ? MainCanvas() : step.WholeCanvas ? (Tag == BaseV2 ? BaseCanvas() : Tag == DefenseV2 ? DefenseCanvas() : ProfileCanvas()) : Panel()?.gameObject;
            if (source == null)
            {
                Log.Add(step.Name + ": source not found");
                return;
            }

            bool fixture = step.Fixture != null;
            var sizes = new List<Vector2Int> { Phone };
            if (step.Responsive) sizes.AddRange(MailUiCapture.Resolutions.Where(r => r != Phone).Concat(new[] { new Vector2Int(720, 1280) }));
            foreach (Vector2Int res in sizes)
            {
                bool main = res == Phone;
                string file = v3
                    ? (main ? $"{dir}/{step.Name}.png" : $"{dir}/responsive/{step.Name}_{res.x}x{res.y}.png")
                    : $"{dir}/{step.Name}_{res.x}x{res.y}.png";
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                var shot = new MailUiCapture.Shot { Name = step.Name, Resolution = res, File = file };
                var crops = new List<(string file, Rect rect)>();
                string label = fixture
                    ? $"SIMULATION ONLY - local fixture on a copy, not online data - {res.x}x{res.y} - {step.Name}"
                    : $"PLAY MODE (real data) - copy rendered at {res.x}x{res.y} - {step.Name}";
                MailUiCapture.Render(source, _preview, res, shot, copy =>
                {
                    // the copy's MenuModal restarted its pop-in (window at 0.86): show the settled window, stop the pop
                    foreach (AlienDefense.UI.Kit.MenuModal m in copy.GetComponentsInChildren<AlienDefense.UI.Kit.MenuModal>(true))
                    {
                        var f = typeof(AlienDefense.UI.Kit.MenuModal).GetField("_window", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                        if (f?.GetValue(m) is RectTransform w && w != null) w.localScale = Vector3.one;
                        typeof(AlienDefense.UI.Kit.MenuModal).GetField("_popTime", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.SetValue(m, -1f);
                    }

                    // keep the live carousel scroll position (the selected rank's clamped snap) in the copy
                    ScrollRect[] liveScrolls = source.GetComponentsInChildren<ScrollRect>(true), copyScrolls = copy.GetComponentsInChildren<ScrollRect>(true);
                    for (int i = 0; i < liveScrolls.Length && i < copyScrolls.Length; i++)
                    {
                        if (liveScrolls[i].content != null && copyScrolls[i].content != null && liveScrolls[i].name == copyScrolls[i].name)
                        {
                            copyScrolls[i].StopMovement();
                            copyScrolls[i].content.anchoredPosition = liveScrolls[i].content.anchoredPosition;
                        }
                    }

                    if (menu)
                    {
                        foreach (LeaderboardPanelView p in copy.GetComponentsInChildren<LeaderboardPanelView>(true)) p.gameObject.SetActive(false);
                    }

                    step.Fixture?.Invoke(copy);

                    // orientation marker: a magenta square at the copy's TOP-LEFT corner (read back below, then painted over)
                    var marker = new GameObject("OrientationMarker", typeof(RectTransform), typeof(Image));
                    var mrt = (RectTransform)marker.transform;
                    mrt.SetParent(copy.transform, false);
                    mrt.anchorMin = mrt.anchorMax = mrt.pivot = new Vector2(0f, 1f);
                    mrt.anchoredPosition = Vector2.zero;
                    mrt.sizeDelta = new Vector2(10f, 10f);
                    marker.GetComponent<Image>().color = new Color(1f, 0f, 1f, 1f);
                    var markerCanvas = marker.AddComponent<Canvas>(); // above every nested popup canvas (Edit Profile sorts at 432)
                    markerCanvas.overrideSorting = true;
                    markerCanvas.sortingOrder = 32000;
                    marker.transform.SetAsLastSibling();

                    if (main && step.Crops.Length > 0)
                    {
                        Canvas.ForceUpdateCanvases();
                        Camera cam = copy.GetComponent<Canvas>()?.worldCamera;
                        foreach (var c in step.Crops)
                        {
                            RectTransform[] targets = c.targets.Select(t => copy.transform.Find(t) as RectTransform).Where(t => t != null).ToArray();
                            if (cam != null && targets.Length > 0) crops.Add(($"{dir}/{c.file}.png", ScreenRect(cam, targets)));
                            else Log.Add(c.file + ": crop target not found");
                        }
                    }

                    return null;
                }, label);
                if (EditorApplication.isPlaying) OrientByMarker(file); // Play-mode RT readback orientation varies: the magenta marker must end up top-left
                Log.Add($"`{file.Substring(dir.Length + 1)}`" + (fixture ? " (SIMULATION ONLY)" : " (real data)") + (shot.Issues.Count > 0 ? " issues: " + string.Join(" / ", shot.Issues) : string.Empty));
                foreach (var c in crops)
                {
                    Crop(file, c.rect, c.file);
                    Log.Add($"`{Path.GetFileName(c.file)}` crop of `{Path.GetFileName(file)}` (real data)");
                }

                if (main)
                {
                    foreach (string alias in step.AlsoAs)
                    {
                        File.Copy(file, $"{dir}/{alias}.png", true);
                        Log.Add($"`{alias}.png` = `{Path.GetFileName(file)}` " + (IsProfileTag(Tag) ? "(same screen state)" : "(the real board currently holds one player)"));
                    }
                }
            }
        }

        private static Rect ScreenRect(Camera cam, RectTransform[] targets)
        {
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            var corners = new Vector3[4];
            foreach (RectTransform t in targets)
            {
                t.GetWorldCorners(corners);
                foreach (Vector3 c in corners)
                {
                    Vector2 p = RectTransformUtility.WorldToScreenPoint(cam, c);
                    minX = Mathf.Min(minX, p.x);
                    minY = Mathf.Min(minY, p.y);
                    maxX = Mathf.Max(maxX, p.x);
                    maxY = Mathf.Max(maxY, p.y);
                }
            }

            return Rect.MinMaxRect(minX, minY, maxX, maxY);
        }

        private static void Crop(string file, Rect r, string outFile)
        {
            if (!File.Exists(file)) return;
            var tex = new Texture2D(2, 2, TextureFormat.RGB24, false);
            tex.LoadImage(File.ReadAllBytes(file));
            const int pad = 18;
            int x0 = Mathf.Clamp(Mathf.FloorToInt(r.xMin) - pad, 0, tex.width - 1), y0 = Mathf.Clamp(Mathf.FloorToInt(r.yMin) - pad, 0, tex.height - 1);
            int x1 = Mathf.Clamp(Mathf.CeilToInt(r.xMax) + pad, x0 + 1, tex.width), y1 = Mathf.Clamp(Mathf.CeilToInt(r.yMax) + pad, y0 + 1, tex.height);
            var outTex = new Texture2D(x1 - x0, y1 - y0, TextureFormat.RGB24, false);
            outTex.SetPixels(tex.GetPixels(x0, y0, x1 - x0, y1 - y0));
            outTex.Apply();
            File.WriteAllBytes(outFile, outTex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(outTex);
        }

        private static bool IsMarker(Color32 c) => c.r > 220 && c.g < 40 && c.b > 220;

        private static void OrientByMarker(string file)
        {
            if (!File.Exists(file)) return;
            var tex = new Texture2D(2, 2, TextureFormat.RGB24, false);
            tex.LoadImage(File.ReadAllBytes(file));
            int w = tex.width, h = tex.height;
            Color32[] px = tex.GetPixels32();
            bool top = IsMarker(px[2 + (h - 3) * w]), bottom = IsMarker(px[2 + 2 * w]);
            if (!top && !bottom)
            {
                Object.DestroyImmediate(tex);
                FlipVertical(file); // marker not found: fall back to the label band
                return;
            }

            if (bottom && !top)
            {
                var flipped = new Color32[px.Length];
                for (int y = 0; y < h; y++) Array.Copy(px, y * w, flipped, (h - 1 - y) * w, w);
                px = flipped;
            }

            // paint the marker over with its neighbour colour
            int s = Mathf.Max(8, Mathf.CeilToInt(10f * h / 2280f) + 2);
            for (int y = h - s; y < h; y++)
            for (int x = 0; x < s; x++)
                px[x + y * w] = px[(s + 1) + y * w];
            tex.SetPixels32(px);
            tex.Apply();
            File.WriteAllBytes(file, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        private static void FlipVertical(string file)
        {
            if (!File.Exists(file)) return;
            var tex = new Texture2D(2, 2, TextureFormat.RGB24, false);
            tex.LoadImage(File.ReadAllBytes(file));
            Color32[] px = tex.GetPixels32(), flipped = new Color32[px.Length];
            int w = tex.width, h = tex.height;
            // the yellow capture label is drawn at the BOTTOM of every render: flip only when it ended up at the top
            // (the read-back orientation is not the same for every render in Play mode)
            int band = Mathf.Max(8, h / 40), top = 0, bottom = 0;
            for (int y = 0; y < band; y++)
            for (int x = 0; x < w; x += 2)
            {
                Color32 b = px[x + y * w], t = px[x + (h - 1 - y) * w];
                if (b.r > 200 && b.g > 160 && b.b < 110) bottom++;
                if (t.r > 200 && t.g > 160 && t.b < 110) top++;
            }

            if (top <= bottom)
            {
                Object.DestroyImmediate(tex);
                return;
            }

            for (int y = 0; y < h; y++) Array.Copy(px, y * w, flipped, (h - 1 - y) * w, w);
            tex.SetPixels32(flipped);
            tex.Apply();
            File.WriteAllBytes(file, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        private static GameObject DefenseCanvas()
        {
            var v = Object.FindFirstObjectByType<AlienDefense.UI.Defense.DefenseScreenView>(FindObjectsInactive.Include);
            Canvas c = v != null ? v.GetComponentInParent<Canvas>(true) : null;
            return c != null ? c.rootCanvas.gameObject : null;
        }

        private static GameObject BaseCanvas()
        {
            var p = Object.FindFirstObjectByType<AlienDefense.UI.BaseBuilding.BaseWorldPresenter>(FindObjectsInactive.Include);
            return p != null ? p.transform.root.gameObject : null;
        }

        private static GameObject ProfileCanvas()
        {
            AlienDefense.UI.Profile.ProfileView pv = Object.FindFirstObjectByType<AlienDefense.UI.Profile.ProfileView>(FindObjectsInactive.Include);
            return pv != null ? pv.transform.root.gameObject : null;
        }

        private static GameObject MainCanvas()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene s = SceneManager.GetSceneAt(i);
                if (!s.isLoaded) continue;
                foreach (GameObject r in s.GetRootGameObjects())
                {
                    if (r.name == "Canvas" && r.GetComponentInChildren<LeaderboardPanelView>(true) != null) return r;
                }
            }

            return null;
        }
    }
}
