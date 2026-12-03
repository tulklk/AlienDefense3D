using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using AlienDefense.EditorTools.Mail;
using AlienDefense.Mail;
using AlienDefense.Meta;
using AlienDefense.Save;
using AlienDefense.UI;
using AlienDefense.UI.Mail;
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
    /// <summary>Galactic Mail UI V2 regressions: the inbox text column never collapses (the bug: subjects cut to "Daily..."),
    /// fixed font sizes, recycled rows, the separate mail navigation, reward-panel visibility and the footers / shortcut on
    /// four phone aspects. The real built screen is copied from MainMenu into a preview scene (world-space canvas with a fixed
    /// size, so layout is deterministic); fixture mail lives in a temporary profile. Nothing is saved.</summary>
    public class GalacticMailUiV2Tests
    {
        private const string ScenePath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        private static readonly DateTime Now = new DateTime(2026, 12, 2, 9, 0, 0, DateTimeKind.Utc);
        private Scene _opened;
        private Scene _preview;
        private GameObject _canvasSource;
        private string _dir;
        private readonly List<Object> _destroy = new List<Object>();

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            _canvasSource = FindCanvas();
            if (_canvasSource == null)
            {
                _opened = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                _canvasSource = FindCanvas();
            }

            Assert.IsNotNull(_canvasSource, "MainMenu Canvas with the Mail screen");
        }

        [OneTimeTearDown]
        public void OneTimeTearDown()
        {
            if (_opened.IsValid()) EditorSceneManager.CloseScene(_opened, true); // opened read-only: never saved
        }

        [SetUp]
        public void SetUp()
        {
            _preview = EditorSceneManager.NewPreviewScene();
            _dir = Path.Combine(Application.temporaryCachePath, "MailUiV2Tests_" + Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in _destroy) if (o != null) Object.DestroyImmediate(o);
            _destroy.Clear();
            EditorSceneManager.ClosePreviewScene(_preview);
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private static GameObject FindCanvas()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene s = SceneManager.GetSceneAt(i);
                if (!s.isLoaded) continue;
                foreach (GameObject r in s.GetRootGameObjects())
                    if (r.name == "Canvas" && r.GetComponentInChildren<MailCenterView>(true) != null) return r;
            }

            return null;
        }

        // ------------------------------------------------------------------ harness

        private sealed class ListSource : IMailSource
        {
            public readonly List<MailMessage> Mails = new List<MailMessage>();
            public void Collect(DateTime utcNow, List<MailMessage> into) => into.AddRange(Mails);
        }

        private static MailMessage M(string id, MailCategory c, string subject, int hoursAgo, params MailAttachment[] att) => new MailMessage
        {
            MailId = id, Origin = MailOrigin.Catalog, Category = c, Subject = subject, PreviewText = "Preview of " + subject, Body = "Body", SenderDisplayName = "Galactic Command",
            CreatedAtUtcTicks = Now.AddHours(-hoursAgo).Ticks, DeliverAtUtcTicks = Now.AddHours(-hoursAgo).Ticks, Attachments = new List<MailAttachment>(att),
        };

        private (MailCenterView view, MailCenterPresenter presenter, RectTransform root) Screen(float width, params MailMessage[] mails) =>
            Screen(width, null, mails);

        private (MailCenterView view, MailCenterPresenter presenter, RectTransform root) Screen(float width, Action<PlayerProfileService> states, params MailMessage[] mails)
        {
            var holder = new GameObject("Holder");
            SceneManager.MoveGameObjectToScene(holder, _preview);
            _destroy.Add(holder);
            GameObject panel = _canvasSource.GetComponentInChildren<MailCenterView>(true).gameObject;
            GameObject copy = Object.Instantiate(panel, holder.transform);
            copy.SetActive(true);
            var canvas = copy.GetComponent<Canvas>();
            if (canvas == null) canvas = copy.AddComponent<Canvas>();
            canvas.overrideSorting = false;
            canvas.renderMode = RenderMode.WorldSpace; // the rect size below IS the canvas size (deterministic)
            var root = (RectTransform)copy.transform;
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
            root.sizeDelta = new Vector2(width, 2280f);
            foreach (SafeAreaFitter f in copy.GetComponentsInChildren<SafeAreaFitter>(true)) f.enabled = false;

            var save = new SaveService(new SaveFileRepository(_dir + "/" + Guid.NewGuid().ToString("N")));
            var profile = new PlayerProfileService(save, save.LoadOrCreateDefault(null, "L1"));
            states?.Invoke(profile); // fixture claim states in the temporary profile only (no grant)
            var src = new ListSource();
            src.Mails.AddRange(mails);
            var items = AssetDatabase.LoadAssetAtPath<MetaItemCatalog>("Assets/_Game/Data/Meta/MetaItemCatalog.asset");
            var catalog = AssetDatabase.LoadAssetAtPath<MailCatalog>("Assets/_Game/Data/Mail/MailCatalog.asset");
            var mail = new MailService(profile, catalog, items, () => Now, new IMailSource[] { src }, new MockMailRewardSink(), new MockMailRewardSink());
            var view = copy.GetComponent<MailCenterView>();
            var presenter = copy.AddComponent<MailCenterPresenter>();
            var so = new SerializedObject(presenter);
            so.FindProperty("_view").objectReferenceValue = view;
            so.ApplyModifiedPropertiesWithoutUndo();
            presenter.Initialize(mail, items);
            presenter.Open();
            Layout(root);
            return (view, presenter, root);
        }

        private static void Layout(RectTransform root)
        {
            for (int i = 0; i < 2; i++)
            {
                Canvas.ForceUpdateCanvases();
                foreach (RectTransform r in root.GetComponentsInChildren<RectTransform>(false)) LayoutRebuilder.ForceRebuildLayoutImmediate(r);
            }

            MailUiCapture.SettleTweens(); // tests assembly has no DOTween reference
            Canvas.ForceUpdateCanvases();
        }

        private static void Call(object target, string method, object arg) =>
            target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Invoke(target, new[] { arg });

        private static Rect RectIn(RectTransform root, RectTransform r)
        {
            var c = new Vector3[4];
            r.GetWorldCorners(c);
            Vector3 a = root.InverseTransformPoint(c[0]), b = root.InverseTransformPoint(c[2]);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        private static TMP_Text Subject(MailCardView card) => card.GetComponentsInChildren<TMP_Text>(true).First(t => t.name == "Subject");

        private static MailMessage[] Mixed() => new[]
        {
            M("a", MailCategory.DailyLogin, "Daily Login Rewards", 1, new MailAttachment(MailAttachmentType.Coins, 100)),
            M("b", MailCategory.Maintenance, "Scheduled Maintenance", 2),
            M("c", MailCategory.EventRewards, "Zombie Invasion Completed", 3, new MailAttachment(MailAttachmentType.Gems, 5)),
            M("d", MailCategory.Compensation, "Operation Nebula Shield: Extended Deep-Space Recon Debrief and Bonus Rewards", 4, new MailAttachment(MailAttachmentType.Gems, 1)),
        };

        // ------------------------------------------------------------------ inbox text (the reported bug)

        [TestCase(1026f)] // 1080x2400 / 720x1600 / 1440x3200 (20:9) on the 1080x2280 match-height canvas
        [TestCase(1283f)] // 1080x1920 (16:9)
        public void Inbox_RewardIndicator_NeverCollapsesTheSubject_AndFontSizeIsFixed(float width)
        {
            (MailCenterView v, _, RectTransform root) = Screen(width, Mixed());
            MailCardView[] cards = v.ListContent.GetComponentsInChildren<MailCardView>(false);
            Assert.AreEqual(4, cards.Length);
            float[] widths = cards.Select(c => RectIn(root, Subject(c).rectTransform).width).ToArray();
            foreach (MailCardView c in cards)
            {
                TMP_Text s = Subject(c);
                Assert.IsFalse(s.enableAutoSizing, "subject never auto-shrinks");
                Assert.AreEqual(38f, s.fontSize, 0.01f, "same subject size on every row");
                Assert.AreEqual(TextOverflowModes.Ellipsis, s.overflowMode);
            }

            Assert.Greater(widths.Min(), 500f, "text column keeps its width with a reward / state indicator");
            Assert.Less(widths.Max() - widths.Min(), 0.5f, "reward and plain mails get the same text width");
            foreach (MailCardView c in cards)
            {
                Rect text = RectIn(root, Subject(c).rectTransform);
                foreach (Transform ind in c.GetComponentsInChildren<Transform>(false).Where(t => t.name == "Gift" || t.name == "Claimed" || t.name == "Expired" || t.name == "Pending"))
                    Assert.IsFalse(text.Overlaps(RectIn(root, (RectTransform)ind)), "indicator overlaps the text column: " + Subject(c).text);
            }

            TMP_Text shortSubject = Subject(cards.First(c => Subject(c).text == "Zombie Invasion Completed"));
            shortSubject.ForceMeshUpdate();
            Assert.IsFalse(shortSubject.isTextTruncated, "a subject that fits is not cut");
            TMP_Text longSubject = Subject(cards.First(c => Subject(c).text.StartsWith("Operation")));
            longSubject.ForceMeshUpdate();
            Assert.IsTrue(longSubject.isTextTruncated, "only a really long subject ends with an ellipsis");
        }

        [Test]
        public void Inbox_RecycledRows_KeepGeometryAcrossFilters()
        {
            (MailCenterView v, MailCenterPresenter p, RectTransform root) = Screen(1026f, Mixed());
            Rect before = RectIn(root, Subject(v.ListContent.GetComponentsInChildren<MailCardView>(false)[0]).rectTransform);
            Call(p, "SelectFilter", MailFilter.Rewards);
            Layout(root);
            Call(p, "SelectFilter", MailFilter.All);
            Layout(root);
            MailCardView[] cards = v.ListContent.GetComponentsInChildren<MailCardView>(false);
            Assert.AreEqual(4, cards.Length);
            Rect after = RectIn(root, Subject(cards[0]).rectTransform);
            Assert.AreEqual(before.width, after.width, 0.5f, "re-bound rows keep the text column");
            CollectionAssert.AreEquivalent(Mixed().Select(m => m.Subject), cards.Select(c => Subject(c).text), "rows show the current entries");
        }

        // ------------------------------------------------------------------ detail

        [Test]
        public void Detail_Navigation_ShowsPosition_DisablesEnds_AndStaysOutOfTheRewards()
        {
            (MailCenterView v, MailCenterPresenter p, RectTransform root) = Screen(1026f, Mixed());
            Call(p, "OpenDetail", "a");
            Layout(root);
            Assert.AreEqual("1 / 4", v.NavPosition.text);
            Assert.IsFalse(v.PrevButton.interactable, "first mail: Previous disabled (still visible)");
            Assert.IsTrue(v.PrevButton.gameObject.activeInHierarchy);
            Assert.IsTrue(v.NextButton.interactable);
            Assert.IsFalse(RectIn(root, (RectTransform)v.PrevButton.transform).Overlaps(RectIn(root, (RectTransform)v.RewardsSection.transform)));

            Call(p, "Step", 1);
            Layout(root);
            Assert.AreEqual("2 / 4", v.NavPosition.text);
            Call(p, "Step", 1);
            Call(p, "Step", 1);
            Layout(root);
            Assert.AreEqual("4 / 4", v.NavPosition.text);
            Assert.IsFalse(v.NextButton.interactable, "last mail: Next disabled");
            Call(p, "Step", 1);
            Assert.AreEqual("4 / 4", v.NavPosition.text, "never steps past the end");

            Call(p, "SelectFilter", MailFilter.Rewards); // filter context: navigation walks the 3 reward mails only
            Call(p, "OpenDetail", "c");
            Layout(root);
            Assert.AreEqual("2 / 3", v.NavPosition.text);
        }

        [Test]
        public void Detail_RewardPanel_OnlyForMailWithAttachments()
        {
            (MailCenterView v, MailCenterPresenter p, RectTransform root) = Screen(1026f, Mixed());
            Call(p, "OpenDetail", "b");
            Layout(root);
            Assert.IsFalse(v.RewardsSection.activeInHierarchy, "informational mail: no empty reward panel");
            Assert.IsFalse(v.ClaimButton.gameObject.activeInHierarchy);
            Call(p, "OpenDetail", "a");
            Layout(root);
            Assert.IsTrue(v.RewardsSection.activeInHierarchy);
            Assert.AreEqual(1, v.RewardGrid.Cast<Transform>().Count(t => t.gameObject.activeSelf));
        }

        // ------------------------------------------------------------------ responsive

        [TestCase(1026f)]
        [TestCase(1283f)]
        [TestCase(977f)] // 21:9 (1080x2520) - the narrowest common portrait canvas
        public void Layout_ButtonsAndTabs_InsideTheScreen_WithTouchTargets(float width)
        {
            (MailCenterView v, MailCenterPresenter p, RectTransform root) = Screen(width, Mixed());
            Rect screen = root.rect;
            void Check(Button b)
            {
                if (b == null || !b.gameObject.activeInHierarchy) return;
                Rect r = RectIn(root, (RectTransform)b.transform);
                Assert.GreaterOrEqual(r.xMin, screen.xMin - 1f, b.name + " left");
                Assert.LessOrEqual(r.xMax, screen.xMax + 1f, b.name + " right");
                Assert.GreaterOrEqual(Mathf.Min(r.width, r.height), 88f, b.name + " touch target");
            }

            foreach (Button b in new[] { v.CloseButton, v.BackButton, v.DeleteAllReadButton, v.ClaimAllButton }.Concat(v.TabButtons)) Check(b);
            Call(p, "OpenDetail", "c");
            Layout(root);
            foreach (Button b in new[] { v.PrevButton, v.NextButton, v.ClaimButton, v.DetailBackButton, v.DeleteButton }) Check(b);
        }

        [Test]
        public void Shortcut_SitsBesideStart_InsideTheScreen()
        {
            Transform shortcut = _canvasSource.GetComponentInChildren<MailShortcutView>(true).transform;
            Transform play = shortcut.parent.Find("PlayButton");
            Assert.IsNotNull(play, "the shortcut is a sibling of the Start button (follows it on every aspect)");
            Assert.AreEqual(play.GetSiblingIndex() + 1, shortcut.GetSiblingIndex());
            Assert.IsNotNull(shortcut.Find("RailLabel"), "labelled like the other rail shortcuts");
            var root = (RectTransform)_canvasSource.transform;
            Rect a = RectIn(root, (RectTransform)play), b = RectIn(root, (RectTransform)shortcut);
            Assert.IsFalse(a.Overlaps(b), "does not cover Start");
            Assert.GreaterOrEqual(Mathf.Min(b.width, b.height), 88f);
        }

        // ------------------------------------------------------------------ V3.1 polish

        [Test]
        public void Detail_ActionArea_IsStickyAndSizedToWhatIsShown()
        {
            (MailCenterView v, MailCenterPresenter p, RectTransform root) = Screen(1026f, Mixed());
            Call(p, "OpenDetail", "b"); // informational: no Claim, no expiry
            Layout(root);
            Assert.IsFalse(v.ActionArea.gameObject.activeSelf, "no empty action area");
            Assert.AreEqual(v.DetailScrollBottom, v.DetailScrollArea.offsetMin.y, 0.01f, "short mail: the scroll reaches the navigation row");

            Call(p, "OpenDetail", "a"); // reward mail: Claim sits just above the navigation row
            Layout(root);
            Assert.IsTrue(v.ActionArea.gameObject.activeSelf);
            Assert.AreEqual(v.DetailScrollBottom + v.ClaimAreaHeight + 14f, v.DetailScrollArea.offsetMin.y, 0.01f);
            Rect claim = RectIn(root, (RectTransform)v.ClaimButton.transform);
            Rect scroll = RectIn(root, v.DetailScrollArea);
            Assert.GreaterOrEqual(scroll.yMin, claim.yMax - 0.5f, "the scroll never runs under the Claim button");
            Assert.IsFalse(claim.Overlaps(RectIn(root, (RectTransform)v.PrevButton.transform)), "Claim vs Previous");
            Assert.IsFalse(claim.Overlaps(RectIn(root, (RectTransform)v.DeleteButton.transform)), "Claim vs footer");
        }

        [Test]
        public void Detail_LongBody_ScrollsToTheLastLine_WithAVisibleScrollbar()
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < 14; i++) sb.Append("<color=#FF9B4A><b>Section ").Append(i).Append(":</b></color> long paragraph to force scrolling on a phone screen.\n\n");
            sb.Append("LAST LINE");
            MailMessage longMail = M("long", MailCategory.DeveloperUpdate, "Long", 1);
            longMail.Body = sb.ToString();
            (MailCenterView v, MailCenterPresenter p, RectTransform root) = Screen(1026f, longMail);
            Call(p, "OpenDetail", "long");
            Layout(root);
            Assert.Greater(v.DetailScroll.content.rect.height, v.DetailScroll.viewport.rect.height, "the fixture really scrolls");
            Assert.IsNotNull(v.DetailScroll.verticalScrollbar, "scroll cue");
            v.DetailScroll.verticalNormalizedPosition = 0f;
            Canvas.ForceUpdateCanvases();
            Rect viewport = RectIn(root, v.DetailScroll.viewport), body = RectIn(root, v.Body.rectTransform);
            Assert.GreaterOrEqual(body.yMin, viewport.yMin - 2f, "after scrolling to the end the last line is inside the viewport");
            StringAssert.DoesNotContain("<color=#FF9B4A>", v.Body.text, "low-contrast colour darkened on screen");
            StringAssert.Contains("<b>", v.Body.text, "bold kept");
        }

        [Test]
        public void Inbox_EveryState_ShowsExactlyOneIndicator_WithItsText()
        {
            MailMessage reward = M("r", MailCategory.EventRewards, "Reward", 1, new MailAttachment(MailAttachmentType.Gems, 5));
            MailMessage claimed = M("c", MailCategory.SeasonRewards, "Claimed", 2, new MailAttachment(MailAttachmentType.Gems, 5));
            MailMessage pending = M("p", MailCategory.ClanRewards, "Pending", 3, new MailAttachment(MailAttachmentType.Gems, 5));
            MailMessage expired = M("e", MailCategory.RankingRewards, "Expired", 4, new MailAttachment(MailAttachmentType.Gems, 5));
            expired.ExpiresAtUtcTicks = Now.AddDays(-1).Ticks;
            MailMessage info = M("i", MailCategory.Maintenance, "Info", 5);
            (MailCenterView v, _, RectTransform root) = Screen(1026f, prof =>
            {
                prof.SetMailClaimState("c", (int)MailClaimState.Claimed, "qa", Now);
                prof.SetMailClaimState("p", (int)MailClaimState.Pending, "qa", Now);
            }, reward, claimed, pending, expired, info);
            var expected = new Dictionary<string, (string state, string text)>
            {
                { "Reward", ("Gift", "Reward") }, { "Claimed", ("Claimed", "Claimed") }, { "Pending", ("Pending", "Processing") },
                { "Expired", ("Expired", "Expired") }, { "Info", (null, null) },
            };
            string[] states = { "Gift", "Claimed", "Pending", "Expired" };
            foreach (MailCardView card in v.ListContent.GetComponentsInChildren<MailCardView>(false))
            {
                string subject = Subject(card).text;
                Transform zone = card.transform.Find("IndicatorZone");
                string[] on = states.Where(n => zone.Find(n).gameObject.activeSelf).ToArray();
                (string state, string text) want = expected[subject];
                if (want.state == null) CollectionAssert.IsEmpty(on, subject);
                else
                {
                    CollectionAssert.AreEqual(new[] { want.state }, on, subject);
                    Assert.AreEqual(want.text, zone.Find(want.state + "/Chip/Text").GetComponent<TMP_Text>().text, "state text kept next to the icon");
                }

                Transform dot = card.transform.Find("UnreadDot");
                if (dot.gameObject.activeSelf)
                {
                    Rect c = RectIn(root, (RectTransform)card.transform), d = RectIn(root, (RectTransform)dot);
                    Assert.IsTrue(c.Contains(d.min) && c.Contains(d.max), "unread dot inside the card border");
                }
            }
        }

        [Test]
        public void RewardPopup_ShowsEveryAttachment_WithALargeOkButton()
        {
            (MailCenterView v, MailCenterPresenter p, RectTransform root) = Screen(1026f, Mixed());
            var granted = new List<MailAttachment> { new MailAttachment(MailAttachmentType.Coins, 100), new MailAttachment(MailAttachmentType.Gems, 5), new MailAttachment(MailAttachmentType.PlayerXp, 30) };
            p.GetType().GetMethod("ShowSummary", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(p, new object[] { "Rewards Claimed!", null, granted });
            Layout(root);
            Assert.IsTrue(v.SummaryDialog.activeSelf);
            Assert.AreEqual(3, v.SummaryGrid.Cast<Transform>().Count(t => t.gameObject.activeSelf));
            Rect ok = RectIn(root, (RectTransform)v.SummaryOk.transform);
            Assert.GreaterOrEqual(Mathf.Min(ok.width, ok.height), 120f);
        }

        [Test]
        public void Banners_EveryCategoryHasItsOwnComposition_FromExistingArt()
        {
            var heroes = new HashSet<string>();
            foreach (MailCategory c in (MailCategory[])Enum.GetValues(typeof(MailCategory)))
            {
                IReadOnlyList<MailBannerComposer.Layer> layers = MailBannerComposer.Recipe(c);
                Assert.GreaterOrEqual(layers.Count, 2, c.ToString());
                foreach (MailBannerComposer.Layer l in layers) Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Texture2D>(l.Path), c + ": " + l.Path);
                heroes.Add(string.Join("|", layers.Select(l => l.Path)));
                foreach (MailBannerComposer.Layer l in layers) Assert.IsFalse(l.X + l.Height * 0.25f > 0.68f && l.Bottom + l.Height > 0.75f, c + ": the top-right date area stays calm");
            }

            Assert.AreEqual(15, heroes.Count, "no two categories share the same banner composition");
        }

        [Test]
        public void RichTextContrast_DarkensLowContrastColours_KeepsEverythingElse()
        {
            var panel = new Color(0.62f, 0.84f, 0.98f);
            string src = "<b>Hi</b> <color=#FF9B4A>orange</color> <color=#7CF0FF>cyan</color> <color=#0B1F4D>navy</color> <color=#FFF>w</color> <color=#7CF0FF80>a</color> &lt;sprite=0&gt;";
            string outText = MailRichTextContrast.Adjust(src, panel);
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(outText, "<color=#([0-9A-Fa-f]{6})"))
            {
                Assert.True(ColorUtility.TryParseHtmlString("#" + m.Groups[1].Value, out Color c));
                Assert.GreaterOrEqual(MailRichTextContrast.Contrast(c, panel), MailRichTextContrast.TargetRatio - 0.01f, m.Value);
            }

            StringAssert.Contains("<color=#0B1F4D>", outText, "a colour that already reads is unchanged");
            StringAssert.Contains("<b>Hi</b>", outText);
            StringAssert.Contains("&lt;sprite=0&gt;", outText, "escaped (sanitised) tags stay escaped");
            StringAssert.IsMatch("<color=#[0-9A-F]{6}80>a", outText, "alpha kept");
            Color orange = new Color(1f, 0.608f, 0.29f), dark = MailRichTextContrast.Readable(orange, panel);
            Assert.AreEqual(orange.r / orange.g, dark.r / dark.g, 0.01f, "hue kept (darkened, not recoloured)");
            Assert.AreEqual("<color=#FF9B4A>x", MailRichTextContrast.Adjust("<color=#FF9B4A>x", new Color(0.05f, 0.08f, 0.2f)), "dark panels keep the author's colours");
        }

        // ------------------------------------------------------------------ V3.2 footer actions / empty inbox

        private static MailMessage Origin(MailMessage m, MailOrigin o)
        {
            m.Origin = o;
            return m;
        }

        private static void ReadAll(PlayerProfileService p, params MailMessage[] mails)
        {
            foreach (MailMessage m in mails) p.MarkMailRead(m.MailId, Now);
        }

        [Test]
        public void ClaimableNow_CountsOnlyMailAClaimWouldReallyPay()
        {
            var catalog = ScriptableObject.CreateInstance<MailCatalog>();
            _destroy.Add(catalog);
            var so = new SerializedObject(catalog);
            so.FindProperty("_localRewardsApproved").boolValue = true; // isolate the other conditions
            so.ApplyModifiedPropertiesWithoutUndo();
            MailMessage ok = M("ok", MailCategory.EventRewards, "Claimable", 1, new MailAttachment(MailAttachmentType.Gems, 5));
            MailMessage expired = M("x", MailCategory.RankingRewards, "Expired", 2, new MailAttachment(MailAttachmentType.Gems, 5));
            expired.ExpiresAtUtcTicks = Now.AddDays(-1).Ticks;
            MailMessage invalid = M("v", MailCategory.EventRewards, "Invalid", 3, new MailAttachment(MailAttachmentType.Item, 1, "no_such_item_qa"));
            MailMessage pending = M("p", MailCategory.ClanRewards, "Pending", 4, new MailAttachment(MailAttachmentType.Gems, 5));
            MailMessage claimed = M("c", MailCategory.SeasonRewards, "Claimed", 5, new MailAttachment(MailAttachmentType.Gems, 5));
            MailMessage announce = Origin(M("a", MailCategory.Maintenance, "Announcement", 6, new MailAttachment(MailAttachmentType.Gems, 5)), MailOrigin.LiveOpsAnnouncement);
            var save = new SaveService(new SaveFileRepository(_dir + "/svc"));
            var profile = new PlayerProfileService(save, save.LoadOrCreateDefault(null, "L1"));
            profile.SetMailClaimState("p", (int)MailClaimState.Pending, "qa", Now);
            profile.SetMailClaimState("c", (int)MailClaimState.Claimed, "qa", Now);
            var src = new ListSource();
            src.Mails.AddRange(new[] { ok, expired, invalid, pending, claimed, announce });
            var items = AssetDatabase.LoadAssetAtPath<MetaItemCatalog>("Assets/_Game/Data/Meta/MetaItemCatalog.asset");
            var mail = new MailService(profile, catalog, items, () => Now, new IMailSource[] { src }, new MockMailRewardSink(), new MockMailRewardSink());
            Assert.AreEqual(1, mail.CountClaimableNow(), "only the valid, unexpired, unclaimed, not-pending catalog reward");
            Assert.GreaterOrEqual(mail.ClaimableCount, 2, "the older count also includes mail a claim would refuse (why the button looked enabled)");
        }

        [Test]
        public void Footer_ClaimAll_DisabledWhenNothingToReadOrClaim_AndDimmedAsAWhole()
        {
            MailMessage expired = M("x", MailCategory.RankingRewards, "Expired", 1, new MailAttachment(MailAttachmentType.Gems, 5));
            expired.ExpiresAtUtcTicks = Now.AddDays(-1).Ticks;
            MailMessage claimed = M("c", MailCategory.SeasonRewards, "Claimed", 2, new MailAttachment(MailAttachmentType.Gems, 5));
            MailMessage unapproved = M("u", MailCategory.Compensation, "Local reward not approved", 3, new MailAttachment(MailAttachmentType.Gems, 5));
            var all = new[] { expired, claimed, unapproved };
            var catalog = AssetDatabase.LoadAssetAtPath<MailCatalog>("Assets/_Game/Data/Mail/MailCatalog.asset");
            Assume.That(catalog.LocalRewardsApproved, Is.False, "fixture relies on the owner gate being OFF");
            (MailCenterView v, _, _) = Screen(1026f, prof =>
            {
                ReadAll(prof, all);
                prof.SetMailClaimState("c", (int)MailClaimState.Claimed, "qa", Now);
            }, all);
            Assert.IsFalse(v.ClaimAllButton.interactable, "all read; expired / claimed / unapproved: a claim would pay nothing");
            Assert.Less(v.ClaimAllButton.GetComponent<CanvasGroup>().alpha, 0.6f, "icon + label dimmed, not only the background");
            Assert.IsTrue(v.DeleteAllReadButton.interactable, "expired and claimed read mail can be deleted");
        }

        [Test]
        public void Footer_ClaimAll_EnabledForUnreadOrClaimableMail_DeleteDisabledWithoutDeletableMail()
        {
            MailMessage reward = M("r", MailCategory.EventRewards, "Reward", 1, new MailAttachment(MailAttachmentType.Gems, 5));
            (MailCenterView v, _, _) = Screen(1026f, prof => ReadAll(prof, reward), reward);
            Assert.IsFalse(v.DeleteAllReadButton.interactable, "the only read mail still holds an unclaimed reward: nothing to delete");

            MailMessage info = M("i", MailCategory.Maintenance, "Info", 2);
            (MailCenterView v2, _, _) = Screen(1026f, info);
            Assert.IsTrue(v2.ClaimAllButton.interactable, "unread mail can still be marked read");
            Assert.IsFalse(v2.DeleteAllReadButton.interactable, "unread mail is never bulk-deleted");
        }

        [Test]
        public void Footer_ScopeNote_ShownOnFilteredTabsOnly()
        {
            (MailCenterView v, MailCenterPresenter p, _) = Screen(1026f, Mixed());
            Assert.IsFalse(v.InboxScopeNote.gameObject.activeSelf, "All tab: the footer obviously acts on everything");
            Call(p, "SelectFilter", MailFilter.Unread);
            Assert.IsTrue(v.InboxScopeNote.gameObject.activeSelf, "Unread tab: says the actions are inbox-wide");
            StringAssert.Contains("whole inbox", v.InboxScopeNote.text);
            Call(p, "SelectFilter", MailFilter.All);
            Assert.IsFalse(v.InboxScopeNote.gameObject.activeSelf);
        }

        [Test]
        public void EmptyInbox_LargerHologram_WithPedestalLight()
        {
            (MailCenterView v, _, RectTransform root) = Screen(1026f);
            Assert.IsTrue(v.EmptyState.activeSelf);
            Assert.GreaterOrEqual(v.EmptyIcon.rect.width, 400f);
            Assert.IsNotNull(v.EmptyGlow);
            Assert.Less(v.EmptyGlow.GetSiblingIndex(), v.EmptyIcon.GetSiblingIndex(), "light under (behind) the hologram");
            Assert.AreEqual("Your inbox is empty.", v.EmptyTitle.text);
        }

        [Test]
        public void SecondaryInfo_IsVisible_NotTruncated_AndLargeEnough()
        {
            (MailCenterView v, MailCenterPresenter p, RectTransform root) = Screen(1026f, Mixed());
            Call(p, "OpenDetail", "a");
            Layout(root);
            void Visible(TMP_Text t, float minSize, string what)
            {
                t.ForceMeshUpdate();
                Assert.Greater(t.textInfo.characterCount, 0, what + " has text");
                Assert.Greater(t.textInfo.lineCount, 0, what + " renders a line (a box shorter than one line renders nothing)");
                Assert.IsFalse(t.isTextTruncated, what + " not truncated");
                Assert.GreaterOrEqual(t.fontSize, minSize, what + " size");
            }

            Visible(v.DetailSender, 32f, "sender");
            Visible(v.BannerDate, 30f, "banner date");
            Visible(v.NavPosition, 40f, "Previous / Next position");
            Visible(v.UnreadCounter, 36f, "unread counter");
        }

        // ------------------------------------------------------------------ final official banners (Mail Detail)

        private const string BannerDir = "Assets/_Game/Art/Banners/";

        private static string BannerPath(MailCenterView v) => v.Banner.sprite != null ? AssetDatabase.GetAssetPath(v.Banner.sprite) : null;

        private static void Invoke(object target, string method) =>
            target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Invoke(target, null);

        [Test]
        public void Detail_ShowsTheOfficialBannerOfTheCategory_WholeAt4To1_NeutralColour()
        {
            foreach (float width in new[] { 1026f, 1283f })
            {
                MailMessage sorry = M("sorry", MailCategory.Compensation, "Sorry for the Trouble (event connection issue)", 1, new MailAttachment(MailAttachmentType.Gems, 50));
                (MailCenterView v, MailCenterPresenter p, RectTransform root) = Screen(width, sorry);
                Call(p, "OpenDetail", "sorry");
                Layout(root);
                Assert.AreEqual(BannerDir + "T_MailBanner_Compensation.png", BannerPath(v), "category Compensation wins over words like 'event' in the subject");
                Assert.AreEqual(Color.white, v.Banner.color, "official art is never tinted");
                Assert.AreSame(v.Banner.defaultMaterial, v.Banner.material, "no per-banner material");
                var mask = (RectTransform)v.Banner.transform.parent;
                Rect m = RectIn(root, mask), b = RectIn(root, v.Banner.rectTransform);
                Assert.AreEqual(4f, m.width / m.height, 0.02f, $"banner area keeps 4:1 at width {width}");
                Assert.LessOrEqual(b.height - m.height, 1f, "not cropped vertically");
                Assert.LessOrEqual(b.width - m.width, 1f, "not cropped horizontally");
                Assert.AreEqual(4f, b.width / b.height, 0.02f, "not stretched");
                Assert.IsNotNull(mask.parent.GetComponent<MailBannerFrame>(), "frame height follows its width");
            }
        }

        [Test]
        public void Detail_PrevNext_SwitchBannerDateAndIconWithTheMail()
        {
            MailMessage welcome = M("w", MailCategory.Welcome, "Welcome, Commander!", 1);
            MailMessage clan = M("c", MailCategory.ClanRewards, "Clan War Rewards", 30, new MailAttachment(MailAttachmentType.Gems, 15)); // fallback category
            MailMessage season = M("s", MailCategory.SeasonRewards, "Galactic Season Results", 60, new MailAttachment(MailAttachmentType.Coins, 200));
            (MailCenterView v, MailCenterPresenter p, RectTransform root) = Screen(1026f, welcome, clan, season);
            var catalog = AssetDatabase.LoadAssetAtPath<MailCatalog>("Assets/_Game/Data/Mail/MailCatalog.asset");
            Call(p, "OpenDetail", "w");
            Layout(root);
            Assert.AreEqual(BannerDir + "T_MailBanner_Welcome.png", BannerPath(v));
            string firstDate = v.BannerDate.text;

            Call(p, "Step", 1);
            Layout(root);
            Assert.AreEqual(BannerDir + "T_MailBanner_EventRewards.png", BannerPath(v), "ClanRewards -> EventRewards visual fallback (no old placeholder)");
            Assert.AreSame(catalog.GetIcon(clan), v.DetailIcon.sprite, "category icon follows the mail");
            Assert.AreEqual("Clan War Rewards", v.DetailSubject.text);
            Assert.AreNotEqual(firstDate, v.BannerDate.text, "date follows the mail");
            Assert.AreEqual(clan.SentAtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture), v.BannerDate.text);

            Call(p, "Step", 1);
            Layout(root);
            Assert.AreEqual(BannerDir + "T_MailBanner_SeasonRewards.png", BannerPath(v));
            Call(p, "Step", -1);
            Call(p, "Step", -1);
            Layout(root);
            Assert.AreEqual(BannerDir + "T_MailBanner_Welcome.png", BannerPath(v), "back to the first mail: its own banner again");
        }

        [Test]
        public void Detail_ClaimedExpiredAndPendingMail_KeepTheirCategoryBanner_AlsoAfterRefresh()
        {
            MailMessage ev = M("e", MailCategory.EventRewards, "Zombie Invasion Completed", 1, new MailAttachment(MailAttachmentType.Gems, 25));
            MailMessage old = M("x", MailCategory.DailyLogin, "Expired Transmission", 90, new MailAttachment(MailAttachmentType.Coins, 100));
            old.ExpiresAtUtcTicks = Now.AddDays(-1).Ticks;
            MailMessage pend = M("p", MailCategory.RankingRewards, "Weekly Ranking Rewards", 5, new MailAttachment(MailAttachmentType.Gems, 5));
            (MailCenterView v, MailCenterPresenter p, RectTransform root) = Screen(1026f, prof =>
            {
                prof.SetMailClaimState("e", (int)MailClaimState.Claimed, "qa", Now);
                prof.SetMailClaimState("p", (int)MailClaimState.Pending, "qa", Now);
            }, ev, old, pend);
            foreach ((string id, string file) in new[] { ("e", "EventRewards"), ("x", "DailyLogin"), ("p", "RankingRewards") })
            {
                Call(p, "OpenDetail", id);
                Layout(root);
                Assert.AreEqual(BannerDir + "T_MailBanner_" + file + ".png", BannerPath(v), id + ": state never changes the banner");
                Invoke(p, "HandleChanged"); // what a refresh / save change triggers while the detail is open
                Layout(root);
                Assert.AreEqual(BannerDir + "T_MailBanner_" + file + ".png", BannerPath(v), id + ": same banner after refresh");
            }

            Call(p, "SelectFilter", MailFilter.Rewards);
            Call(p, "OpenDetail", "p");
            Layout(root);
            Assert.AreEqual(BannerDir + "T_MailBanner_RankingRewards.png", BannerPath(v), "opened from the Rewards tab");
        }

        [Test]
        public void Detail_NothingDrawsOverTheBannerExceptTheDateCapsule()
        {
            MailMessage daily = M("d", MailCategory.DailyLogin, "Daily Login Rewards", 1, new MailAttachment(MailAttachmentType.Coins, 100));
            (MailCenterView v, MailCenterPresenter p, RectTransform root) = Screen(1026f, daily);
            Call(p, "OpenDetail", "d");
            Layout(root);
            var mask = (RectTransform)v.Banner.transform.parent;
            Transform frame = mask.parent;
            var inFrame = frame.GetComponentsInChildren<Graphic>(true).Where(g => g.transform != frame && g.transform != mask).Select(g => g.name).OrderBy(n => n).ToArray();
            CollectionAssert.AreEquivalent(new[] { "Banner", "DateCapsule", "Date" }, inFrame, "no icon / particle / placeholder overlay on the official art");
            Assert.AreEqual(1, mask.childCount, "one banner image only");
            v.BannerDate.ForceMeshUpdate();
            Assert.IsFalse(v.BannerDate.isTextOverflowing);
            Assert.AreEqual(1, v.BannerDate.textInfo.lineCount, "the date stays on one line");
        }
    }
}
