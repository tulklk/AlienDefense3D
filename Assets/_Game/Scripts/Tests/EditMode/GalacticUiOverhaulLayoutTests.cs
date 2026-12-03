using System.Collections.Generic;
using AlienDefense.Leaderboards;
using AlienDefense.UI.Account;
using AlienDefense.UI.Kit;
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
    /// <summary>GALACTIC UI 8.0 checks on the BUILT MainMenu scene (menus 3e + 48): Google button text centred on the
    /// button, branded logo kept, opaque identity backdrop that blocks input, no benefit cards, one rankings panel,
    /// podium order / sizes, 4:3 map thumbnails that keep the art's aspect, the seven tier badges, the gallery's
    /// Reduced Motion still state. The scene is opened additively and closed without saving.</summary>
    public sealed class GalacticUiOverhaulLayoutTests
    {
        private const string ScenePath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        private Scene _scene;
        private bool _openedHere;

        [OneTimeSetUp]
        public void Open()
        {
            _scene = SceneManager.GetSceneByPath(ScenePath);
            if (!_scene.isLoaded)
            {
                _scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                _openedHere = true;
            }
        }

        [OneTimeTearDown]
        public void Close()
        {
            if (_openedHere && _scene.isLoaded) EditorSceneManager.CloseScene(_scene, true);
        }

        private List<T> All<T>() where T : Component
        {
            var list = new List<T>();
            foreach (GameObject root in _scene.GetRootGameObjects()) list.AddRange(root.GetComponentsInChildren<T>(true));
            return list;
        }

        private T One<T>() where T : Component
        {
            List<T> all = All<T>();
            Assert.AreEqual(1, all.Count, "exactly one " + typeof(T).Name + " (builders are idempotent)");
            return all[0];
        }

        private static Transform Find(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        private static void AssertCentredOn(RectTransform label, RectTransform button, string what)
        {
            Assert.AreEqual(Vector2.zero, label.anchorMin, what + ": label stretches over the whole button");
            Assert.AreEqual(Vector2.one, label.anchorMax, what + ": label stretches over the whole button");
            Assert.AreEqual(label.offsetMin.x, -label.offsetMax.x, 0.01f, what + ": symmetric side insets (text not pushed by the logo)");
            Assert.AreEqual(label.offsetMin.y, -label.offsetMax.y, 0.01f, what + ": symmetric vertical insets");
            Rect l = label.rect, b = button.rect;
            Vector2 labelCentre = (Vector2)label.localPosition + l.center;
            Assert.AreEqual(b.center.x, labelCentre.x, 0.5f, what + ": label centre = button centre (x)");
            Assert.AreEqual(b.center.y, labelCentre.y, 0.5f, what + ": label centre = button centre (y)");
        }

        // ------------------------------------------------------------------ Galactic Identity

        [Test]
        public void RankingsHeader_IsEven_HasNoRefresh_AndReadableDescriptions()
        {
            Transform w = One<LeaderboardPanelView>().transform.Find("SafeFrame/Window");
            Assert.IsNull(w.Find("RefreshButton"), "REFRESH button removed (user request)");
            var pill = (RectTransform)w.Find("Connection");
            var help = (RectTransform)w.Find("HelpButton");
            var tabs = (RectTransform)w.Find("Tabs");
            Assert.AreEqual(pill.anchoredPosition.y, help.anchoredPosition.y, 0.5f, "status pill and ? share one row");
            Assert.AreEqual(tabs.anchoredPosition.x - tabs.sizeDelta.x * 0.5f, pill.anchoredPosition.x - pill.sizeDelta.x * 0.5f, 1f, "row starts with the tabs");
            Assert.AreEqual(tabs.anchoredPosition.x + tabs.sizeDelta.x * 0.5f, help.anchoredPosition.x + help.sizeDelta.x * 0.5f, 1f, "row ends with the tabs");
            // Premium V2.0 (2026-12-02, replaces the UI 8.0 ring + plate): the trophy sits inside the glossy header bar, on its
            // left, vertically centred; the bar ends above the status row.
            var header = (RectTransform)w.Find("Header");
            var trophy = (RectTransform)header.Find("HeaderIcon");
            Assert.IsNotNull(trophy, "trophy inside the header bar");
            Assert.AreEqual(0f, trophy.anchorMin.x, 0.001f, "trophy anchored at the bar's left end");
            Assert.AreEqual(0.5f, trophy.anchorMin.y, 0.001f, "trophy vertically centred on the bar");
            float headerBottom = header.offsetMin.y;
            Assert.Greater(headerBottom, pill.anchoredPosition.y + pill.sizeDelta.y * 0.5f, "header bar stays above the status row");
            var note = w.Find("SeasonPage/Note").GetComponent<TextMeshProUGUI>();
            Assert.GreaterOrEqual(note.fontSizeMax, 26f, "descriptions a little larger");
            Assert.IsTrue(note.enableAutoSizing && note.fontSizeMin <= 22f, "auto-size keeps long lines inside their box");
        }

        [Test]
        public void GoogleButton_TextIsCentredOnTheButton_LogoKeepsItsAspect()
        {
            AccountCenterView view = One<AccountCenterView>();
            Transform button = Find(view.transform, "ContinueWithGoogle");
            Assert.IsNotNull(button);
            var label = (RectTransform)button.Find("Label");
            var text = label.GetComponent<TextMeshProUGUI>();
            Assert.AreEqual(HorizontalAlignmentOptions.Center, text.horizontalAlignment);
            Assert.AreEqual(VerticalAlignmentOptions.Middle, text.verticalAlignment);
            Assert.AreEqual("Continue with Google", text.text);
            AssertCentredOn(label, (RectTransform)button, "Galactic Identity button");
            var logo = button.Find("GoogleLogo").GetComponent<Image>();
            Assert.IsTrue(logo.preserveAspect, "the G mark is never stretched");
            StringAssert.Contains("Identity/Google/T_Google_G_Logo", AssetDatabase.GetAssetPath(logo.sprite));
            Assert.AreEqual(new Vector2(0f, 0.5f), ((RectTransform)logo.transform).anchorMin, "logo anchored to the left edge, vertically centred");
            Assert.IsNull(button.GetComponent<HorizontalLayoutGroup>(), "no icon+label layout group shifting the text");
        }

        [Test]
        public void ProfileGoogleEntry_IsCentred_AndReadable()
        {
            Transform entry = null;
            foreach (Transform t in All<Transform>()) if (t.name == "GalacticIdentityEntry") entry = t;
            Assert.IsNotNull(entry, "Profile card Google entry");
            Transform button = entry.Find("ContinueWithGoogle");
            var rt = (RectTransform)button;
            Assert.GreaterOrEqual(rt.rect.width, 320f, "full column width");
            Assert.GreaterOrEqual(rt.rect.height, 72f, "comfortable touch target (compact one-line button since 2026-11-27)");
            var label = (RectTransform)button.Find("Label");
            AssertCentredOn(label, rt, "Profile button");
            var text = label.GetComponent<TextMeshProUGUI>();
            Assert.GreaterOrEqual(text.fontSizeMin, 21f, "no tiny text");
            Assert.AreEqual(TextWrappingModes.NoWrap, text.textWrappingMode, "one line");
            Assert.IsFalse(text.text.Contains("\n"), "one line");
            var logo = (RectTransform)button.Find("GoogleLogo");
            Assert.LessOrEqual(logo.anchoredPosition.x + logo.sizeDelta.x * 0.5f, label.offsetMin.x, "the G mark never overlaps the label");
            Assert.Less(text.GetPreferredValues("Connected with Google").x * text.fontSizeMin / text.fontSize, label.rect.width + 0.5f,
                "the longest label fits on one line at the minimum size");

            // Energy bar: squarer, bolt inside the bar, fill not stretched
            Transform energy = entry.parent.Find("Energy");
            Assert.IsNotNull(energy);
            var bar = (RectTransform)energy;
            var bolt = (RectTransform)energy.Find("Icon");
            Assert.GreaterOrEqual(bolt.anchoredPosition.x - bolt.sizeDelta.x * 0.5f, 0f, "bolt inside the bar (left)");
            Assert.LessOrEqual(bolt.sizeDelta.y, bar.rect.height, "bolt inside the bar (height)");
            var fill = energy.Find("Fill").GetComponent<Image>();
            Assert.AreEqual(fill.rectTransform.rect.width, fill.sprite.rect.width, 1f, "fill drawn at its exact size: corners never stretch");
            Assert.Greater(energy.Find("Track").GetComponent<Image>().pixelsPerUnitMultiplier, 1.5f, "small track corners");
        }

        [Test]
        public void IdentityPage_IsOpaque_BlocksInput_AndIsMinimal()
        {
            AccountCenterView view = One<AccountCenterView>();
            Transform root = view.transform;
            Image solid = root.GetChild(0).GetComponent<Image>();
            Assert.AreEqual("OpaqueBase", solid.name, "an opaque base is the first layer");
            Assert.AreEqual(1f, solid.color.a, 0.001f, "fully opaque (no Profile bleed-through)");
            Assert.IsTrue(solid.raycastTarget, "blocks taps on the screen below");
            var rt = (RectTransform)solid.transform;
            Assert.AreEqual(Vector2.zero, rt.anchorMin);
            Assert.AreEqual(Vector2.one, rt.anchorMax);
            Assert.IsNotNull(root.GetComponent<Canvas>(), "own overlay canvas (sorted above the menu)");
            Assert.IsNotNull(root.GetComponent<GraphicRaycaster>());
            Assert.IsNull(Find(root, "BenefitsSlot"), "benefit cards removed (text lives in ACCOUNT HELP)");
            Assert.IsNull(Find(root, "DeviceNote"));
            Assert.IsNotNull(Find(root, "PrivacyButton"), "privacy policy stays reachable");
            Assert.IsNotNull(Find(root, "HelpButton"));
            Assert.IsNotNull(Find(root, "SignInButton"), "returning-player sign-in stays (secondary)");
        }

        [Test]
        public void IdentityPage_Phase2_HasNameEditor_SignOut_AndConsent_WiredToTheView()
        {
            AccountCenterView view = One<AccountCenterView>();
            var so = new SerializedObject(view);
            foreach (string field in new[] { "_actionsRow", "_editNameButton", "_signOutButton", "_editNamePopup", "_consentPanel",
                         "_consentBody", "_consentUseGoogleButton", "_consentKeepButton", "_consentEditButton" })
                Assert.IsNotNull(so.FindProperty(field).objectReferenceValue, field + " wired");

            var popup = view.EditNamePopup;
            var pso = new SerializedObject(popup);
            foreach (string field in new[] { "_input", "_saveButton", "_cancelButton", "_errorText", "_counterText", "_noteText", "_alternateButton" })
                Assert.IsNotNull(pso.FindProperty(field).objectReferenceValue, "name editor " + field);
            var input = (TMP_InputField)pso.FindProperty("_input").objectReferenceValue;
            Assert.AreEqual(AlienDefense.Online.Identity.CommanderNameText.PrivateMaxLength, input.characterLimit);
            StringAssert.Contains("Leaderboard", ((TMP_Text)pso.FindProperty("_noteText").objectReferenceValue).text);
            Assert.IsFalse(popup.gameObject.activeSelf, "closed until asked");

            // every overlay draws above the page content and is closed in the scene
            Transform window = Find(view.transform, "Window");
            foreach (string name in new[] { "EditNamePanel", "PublicNamePanel", "ConfirmPanel" })
            {
                Transform panel = window.Find(name);
                Assert.IsNotNull(panel, name);
                Assert.IsFalse(panel.gameObject.activeSelf, name + " closed");
                Assert.Greater(panel.GetSiblingIndex(), window.Find("Scroll").GetSiblingIndex(), name + " above the content");
            }

            // the name editor sits in the upper half: SAVE / CANCEL stay above the Android keyboard (device QA finding)
            var editCard = (RectTransform)window.Find("EditNamePanel/Card");
            var saveRt = (RectTransform)((Button)pso.FindProperty("_saveButton").objectReferenceValue).transform;
            Assert.Greater(editCard.anchoredPosition.y + saveRt.anchoredPosition.y - saveRt.rect.height * 0.5f, 0f,
                "SAVE bottom edge above the screen centre");

            // the action buttons are real touch targets
            var edit = (RectTransform)((Button)so.FindProperty("_editNameButton").objectReferenceValue).transform;
            Assert.GreaterOrEqual(edit.rect.height, 96f);
            Assert.GreaterOrEqual(edit.rect.width, 400f);
        }

        [TestCase("EditNamePanel")]
        [TestCase("PublicNamePanel")]
        [TestCase("ConfirmPanel")]
        [TestCase("ConflictPanel")]
        [TestCase("InfoPanel")]
        public void IdentityOverlay_DimCoversThePage_AndBlocksInput(string panelName)
        {
            Transform panel = Find(One<AccountCenterView>().transform, "Window").Find(panelName);
            Assert.IsNotNull(panel, panelName);
            var dim = panel.Find("Dim").GetComponent<Image>();
            Assert.IsTrue(dim.raycastTarget, "no click-through");
            Assert.Greater(dim.color.a, 0.8f, "no bleed-through");
            Assert.AreEqual(Vector2.zero, dim.rectTransform.anchorMin);
            Assert.AreEqual(Vector2.one, dim.rectTransform.anchorMax);
        }

        // Canvas = Expand 1080 x 2280: the canvas height is never below 2280 units, the width never below 1080.
        [TestCase(1080, 1920)]
        [TestCase(1080, 2280)]
        [TestCase(1080, 2340)]
        [TestCase(1080, 2400)]
        [TestCase(1080, 2520)]
        public void IdentityPage_BlocksFitTheViewport_OnEveryPortraitRatio(int width, int height)
        {
            AccountCenterView view = One<AccountCenterView>();
            var scaler = view.transform.parent.GetComponentInParent<CanvasScaler>(true); // rootCanvas of an inactive nested canvas is itself
            Assert.AreEqual(CanvasScaler.ScreenMatchMode.Expand, scaler.screenMatchMode);
            float scale = Mathf.Min(width / scaler.referenceResolution.x, height / scaler.referenceResolution.y);
            float canvasHeight = height / scale;
            Transform window = Find(view.transform, "Window");
            var scroll = (RectTransform)window.Find("Scroll");
            float viewport = canvasHeight - 110f - 60f - scroll.offsetMin.y + scroll.offsetMax.y; // cutout + gesture bar
            var layout = Find(scroll, "Content").GetComponent<VerticalLayoutGroup>();
            float used = layout.padding.vertical + layout.spacing * (layout.transform.childCount - 1);
            foreach (Transform slot in layout.transform)
            {
                used += slot.GetComponent<LayoutElement>().preferredHeight;
                Assert.LessOrEqual(((RectTransform)slot).sizeDelta.x, width / scale, slot.name + " width");
            }

            Assert.LessOrEqual(used, viewport, "all blocks (with Edit Name + Sign Out) fit without clipping at " + width + "x" + height);
        }

        [Test]
        public void VietnameseNames_NeverFallBackToTheThinDefaultFont()
        {
            var fredoka = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Game/Font/Fredoka-Bold SDF.asset");
            var vietnamese = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Game/Font/Nunito-Black Vietnamese SDF.asset");
            Assert.IsNotNull(vietnamese, "menu 49");
            Assert.AreEqual(AtlasPopulationMode.Static, vietnamese.atlasPopulationMode, "nothing rasterized on the device");
            Assert.AreSame(vietnamese, fredoka.fallbackFontAssetTable[0], "first fallback");
            Assert.AreEqual(1, fredoka.fallbackFontAssetTable.FindAll(x => x == vietnamese).Count, "listed once");
            const string letters = "ăđơưĂĐƠƯấầậắặếễệốộớợứữựỳỹỵẠẢỄỲ";
            foreach (char c in letters) Assert.IsTrue(vietnamese.HasCharacter(c), "U+" + ((int)c).ToString("X4"));
        }

        [Test]
        public void RankingRow_WithoutADetailLine_CentresTheName_AndRestoresItWhenRecycled()
        {
            LeaderboardRowView row = null;
            foreach (LeaderboardRowView r in All<LeaderboardRowView>()) if (r.name == "RowTemplate") row = r;
            Assert.IsNotNull(row);
            LeaderboardRowView copy = Object.Instantiate(row);
            try
            {
                var name = (TMP_Text)new SerializedObject(copy).FindProperty("_name").objectReferenceValue;
                float rest = name.rectTransform.anchoredPosition.y;
                copy.Bind(0, new LeaderboardEntry { Rank = 4, Score = 10 }, null, "Name", string.Empty, null, false);
                Assert.AreEqual(0f, name.rectTransform.anchoredPosition.y, 0.01f);
                copy.Bind(1, new LeaderboardEntry { Rank = 5, Score = 10 }, null, "Name", "detail", null, false);
                Assert.AreEqual(rest, name.rectTransform.anchoredPosition.y, 0.01f);
            }
            finally
            {
                Object.DestroyImmediate(copy.gameObject);
            }
        }

        [Test]
        public void ProfileEditName_UsesTheGalacticIdentityEditor_AndLongNamesEllipsize()
        {
            var profile = One<AlienDefense.UI.Profile.ProfilePresenter>();
            Assert.IsNotNull(new SerializedObject(profile).FindProperty("_accountCenter").objectReferenceValue);
            var profileView = One<AlienDefense.UI.Profile.ProfileView>();
            var name = (TMP_Text)new SerializedObject(profileView).FindProperty("_nameText").objectReferenceValue;
            Assert.AreEqual(TextOverflowModes.Ellipsis, name.overflowMode);
            Assert.AreEqual(TextWrappingModes.NoWrap, name.textWrappingMode);
        }

        // ------------------------------------------------------------------ Rankings

        [Test]
        public void Rankings_OnePanel_PodiumIsTwoOneThree_WithCompactThumbnails()
        {
            LeaderboardPanelView view = One<LeaderboardPanelView>();
            Transform podium = Find(view.transform, "PersonalPodium");
            Assert.IsNotNull(podium);
            var first = (RectTransform)podium.Find("Place_1");
            var second = (RectTransform)podium.Find("Place_2");
            var third = (RectTransform)podium.Find("Place_3");
            Assert.AreEqual(0f, first.anchoredPosition.x, 0.01f, "winner in the middle");
            Assert.Less(second.anchoredPosition.x, 0f, "second on the left");
            Assert.Greater(third.anchoredPosition.x, 0f, "third on the right");
            float H(RectTransform place) => ((RectTransform)place.Find("Platform")).rect.height;
            Assert.Greater(H(first), H(second), "first place stands tallest");
            Assert.Greater(H(second), H(third), "second stands above third (three podium steps)");
            foreach (RectTransform place in new[] { first, second, third })
            {
                var frame = (RectTransform)place.Find("Filled/Frame");
                Assert.IsNotNull(frame);
                Assert.LessOrEqual(frame.rect.width, 190f, "podium thumbnail stays compact");
                Assert.AreEqual(4f / 3f, frame.rect.width / frame.rect.height, 0.02f, "one 4:3 map frame");
            }
        }

        [Test]
        public void MapThumbnails_KeepTheArtAspect_InsideARoundedMask()
        {
            LeaderboardPanelView view = One<LeaderboardPanelView>();
            int maps = 0;
            foreach (SpriteAspectEnvelope env in view.GetComponentsInChildren<SpriteAspectEnvelope>(true))
            {
                maps++;
                var fitter = env.GetComponent<AspectRatioFitter>();
                Assert.IsNotNull(fitter);
                Assert.IsNotNull(env.transform.parent.GetComponent<Mask>(), "rounded stencil mask trims the overflow");
                Assert.AreEqual(1f, env.transform.localScale.x, 0.0001f, "never scaled by Transform");
            }

            Assert.GreaterOrEqual(maps, 4, "3 podium thumbnails + the record row template");
            Transform row = Find(Find(view.transform, "PersonalPage"), "RowTemplate");
            var thumb = (RectTransform)row.Find("Thumb");
            Assert.AreEqual(120f, thumb.rect.width, 0.5f);
            Assert.AreEqual(90f, thumb.rect.height, 0.5f);
            Assert.LessOrEqual(((RectTransform)row).rect.height, 130f, "compact record card");
        }

        [Test]
        public void RecordRows_TextShrinksThenEllipsizes()
        {
            LeaderboardPanelView view = One<LeaderboardPanelView>();
            Transform row = Find(Find(view.transform, "PersonalPage"), "RowTemplate");
            foreach (string n in new[] { "Name", "Detail", "Score" })
            {
                var t = row.Find(n).GetComponent<TextMeshProUGUI>();
                Assert.IsTrue(t.enableAutoSizing, n);
                Assert.AreEqual(TextOverflowModes.Ellipsis, t.overflowMode, n);
                Assert.GreaterOrEqual(t.fontSizeMin, 17f, n + " never tiny");
            }
        }

        [Test]
        public void SeasonGallery_HasTheSevenNewBadges_AndAHorizontalSnapCarousel()
        {
            SeasonTierGalleryView gallery = One<SeasonTierGalleryView>();
            Assert.AreEqual(7, gallery.CardCount);
            var scroll = gallery.GetComponent<ScrollRect>();
            Assert.IsTrue(scroll.horizontal);
            Assert.IsFalse(scroll.vertical, "no gesture conflict with vertical scrolling");
            var sprites = new HashSet<Sprite>();
            for (int i = 1; i <= 7; i++)
            {
                Sprite s = gallery.IconFor((SeasonRankTier)i);
                Assert.IsNotNull(s, "tier " + i);
                // the owner's official badge when delivered, else the generated Tier_N fallback
                string official = AlienDefense.EditorTools.Galactic.GalacticRankingsPremium.BadgeDir + "/T_Ranking_" + AlienDefense.EditorTools.Galactic.GalacticRankingsPremium.BadgeNames[i - 1] + ".png";
                if (System.IO.File.Exists(official)) Assert.AreEqual(official, AssetDatabase.GetAssetPath(s), "tier " + i);
                else StringAssert.EndsWith("Tier_" + i + ".png", AssetDatabase.GetAssetPath(s));
                sprites.Add(s);
            }

            Assert.AreEqual(7, sprites.Count, "every tier has its own badge");
        }

        [Test]
        public void LiveSeason_BoardByDefault_RanksToggleShowsTheGallery_SyncRowFreed()
        {
            LeaderboardPanelView view = One<LeaderboardPanelView>();
            GameObject seasonPage = Find(view.transform, "SeasonPage").gameObject;
            GameObject globalPage = Find(view.transform, "GlobalPage").gameObject;
            Transform ranksButton = Find(view.transform, "SeasonRanksButton");
            GameObject sync = Find(view.transform, "SyncLine").gameObject;
            Assert.IsNotNull(ranksButton);
            view.SetSync("LIVE  -  SYNCED 12:00  -  TOP 100", Color.green);

            view.SeasonLive = false;
            view.SetSelectedTab(LeaderboardCategory.Seasonal);
            Assert.IsTrue(seasonPage.activeSelf, "not live: the season page (hero + ranks)");
            Assert.IsFalse(globalPage.activeSelf);

            view.SeasonLive = true;
            view.SetSeasonButtonsVisible(true);
            view.SetSelectedTab(LeaderboardCategory.Seasonal);
            Assert.IsFalse(seasonPage.activeSelf, "live: the season board by default");
            Assert.IsTrue(globalPage.activeSelf);
            Assert.IsTrue(ranksButton.gameObject.activeSelf);
            Assert.IsFalse(sync.activeSelf, "the live Season row holds LEGACY / RANKS / REWARDS");

            view.SetSeasonTiersShown(true);
            Assert.IsTrue(seasonPage.activeSelf, "RANKS shows the gallery");
            Assert.IsFalse(globalPage.activeSelf);
            Assert.AreEqual("BOARD", ranksButton.GetComponentInChildren<TextMeshProUGUI>(true).text);

            view.SetSeasonTiersShown(false);
            view.SeasonLive = false;
            view.SetSeasonButtonsVisible(false);
            view.SetSelectedTab(LeaderboardCategory.Global);
            Assert.IsTrue(sync.activeSelf, "Global keeps its sync line");
        }

        [Test]
        public void SeasonGallery_ReducedMotion_ShowsTheFinalStateAtOnce()
        {
            SeasonTierGalleryView gallery = One<SeasonTierGalleryView>();
            bool was = gallery.ReducedMotion;
            try
            {
                gallery.ReducedMotion = true;
                SeasonStanding st = SeasonRules.Resolve(4800, 37, new[] { 1000, 2500, 4500, 7000, 9500 }, 6000, 9500, false);
                gallery.SetTiers(SeasonScreenModel.Tiers(new[] { 1000, 2500, 4500, 7000, 9500 }, 6000, 9500, st), true);
                Assert.AreEqual(2, gallery.Selected, "the player's tier (Gold) is selected first");
                Transform gold = Find(gallery.transform, "Tier_3");
                Transform bronze = Find(gallery.transform, "Tier_1");
                Assert.AreEqual(1.08f, gold.localScale.x, 0.001f, "selected card at its final scale");
                Assert.AreEqual(0.94f, bronze.localScale.x, 0.001f);
                Assert.IsFalse(Find(gallery.transform, "SelectSweep").gameObject.activeSelf, "no light sweep");
                Assert.IsTrue(gold.Find("YouTag").gameObject.activeSelf, "YOU tag on the real tier");
            }
            finally
            {
                gallery.ReducedMotion = was;
            }
        }
    }
}
