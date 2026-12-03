using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using AlienDefense.Mail;
using AlienDefense.Save;
using AlienDefense.UI.MainMenu;
using AlienDefense.UI.Mail;
using AlienDefense.UI.Shop;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace AlienDefense.Tests.PlayMode
{
    /// <summary>Galactic Mail Center in Play mode (real frames, real presenter): shortcut badge, open / close, filters,
    /// pagination ("Show more"), detail + previous / next, claim (mock economy) + summary, a second tap paying nothing,
    /// Delete All Read keeping unclaimed rewards, empty state. The view is built in code with the same fields the builder
    /// wires; no scene, no network, no real save (temporary folder).</summary>
    public class GalacticMailPlayModeTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _dir;

        [SetUp]
        public void SetUp() => _dir = Path.Combine(Application.temporaryCachePath, "MailPlay_" + Guid.NewGuid().ToString("N"));

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _spawned) if (go != null) UnityEngine.Object.Destroy(go);
            _spawned.Clear();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

        private GameObject Go(string name, Transform parent = null)
        {
            var go = new GameObject(name, typeof(RectTransform));
            if (parent != null) go.transform.SetParent(parent, false);
            else _spawned.Add(go);
            return go;
        }

        private TMP_Text Text(string name, Transform parent) => Go(name, parent).AddComponent<TextMeshProUGUI>();

        private Button Btn(string name, Transform parent, out TMP_Text label)
        {
            GameObject go = Go(name, parent);
            go.AddComponent<Image>();
            var b = go.AddComponent<Button>();
            label = Text("Label", go.transform);
            return b;
        }

        private sealed class ListSource : IMailSource
        {
            public readonly List<MailMessage> Mails = new List<MailMessage>();
            public void Collect(DateTime utcNow, List<MailMessage> into) => into.AddRange(Mails);
        }

        private static MailMessage Sample(string id, int hoursAgo, params MailAttachment[] att) => new MailMessage
        {
            MailId = id, Origin = MailOrigin.DevSample, Category = MailCategory.EventRewards, Subject = "S " + id, Body = "Body of " + id,
            CreatedAtUtcTicks = DateTime.UtcNow.AddHours(-hoursAgo).Ticks, DeliverAtUtcTicks = DateTime.UtcNow.AddHours(-hoursAgo).Ticks,
            ExpiresAtUtcTicks = att.Length > 0 ? DateTime.UtcNow.AddDays(7).Ticks : 0, Attachments = new List<MailAttachment>(att),
        };

        private sealed class Rig
        {
            public MailCenterPresenter Presenter;
            public MailCenterView View;
            public MailShortcutView Shortcut;
            public NotificationBadgeView Badge;
            public TMP_Text BadgeCount;
            public MailService Mail;
            public MockMailRewardSink Mock;
            public ListSource Source;
        }

        private Rig Build(int samples)
        {
            var save = new SaveService(new SaveFileRepository(_dir));
            var profile = new PlayerProfileService(save, save.LoadOrCreateDefault(null, "L1"));
            var src = new ListSource();
            for (int i = 0; i < samples; i++)
            {
                src.Mails.Add(i < 2 ? Sample("gift" + i, i + 1, new MailAttachment(MailAttachmentType.Gems, 100 + i)) : Sample("note" + i, i + 1));
            }

            var catalog = ScriptableObject.CreateInstance<MailCatalog>();
            var mock = new MockMailRewardSink();
            var mail = new MailService(profile, catalog, null, () => DateTime.UtcNow, new IMailSource[] { src }, new ProfileMailRewardSink(profile), mock);

            GameObject root = Go("MailCenterPanel");
            root.SetActive(false);
            var view = root.AddComponent<MailCenterView>();
            view.RootGroup = root.AddComponent<CanvasGroup>();
            view.Window = (RectTransform)Go("Window", root.transform).transform;
            view.UnreadCounter = Text("Unread", root.transform);
            view.InboxPanel = Go("Inbox", view.Window);
            view.DetailPanel = Go("Detail", view.Window);
            view.TabButtons = new Button[3];
            view.TabImages = new Image[3];
            view.TabLabels = new TMP_Text[3];
            for (int i = 0; i < 3; i++)
            {
                view.TabButtons[i] = Btn("Tab" + i, view.InboxPanel.transform, out view.TabLabels[i]);
                view.TabImages[i] = view.TabButtons[i].GetComponent<Image>();
            }

            view.ListContent = (RectTransform)Go("Content", view.InboxPanel.transform).transform;
            GameObject cardGo = Go("Card", view.ListContent);
            var card = cardGo.AddComponent<MailCardView>();
            cardGo.AddComponent<Image>();
            Set(card, "_button", cardGo.AddComponent<Button>());
            Set(card, "_subject", Text("Subject", cardGo.transform));
            view.CardTemplate = card;
            view.ShowMoreButton = Btn("ShowMore", view.ListContent, out _);
            view.EmptyState = Go("Empty", view.InboxPanel.transform);
            view.EmptyTitle = Text("EmptyTitle", view.EmptyState.transform);
            view.ClaimAllButton = Btn("ClaimAll", view.InboxPanel.transform, out view.ClaimAllLabel);
            view.DeleteAllReadButton = Btn("DeleteAllRead", view.InboxPanel.transform, out _);
            view.BackButton = Btn("Back", view.InboxPanel.transform, out _);
            view.DetailSubject = Text("Subject", view.DetailPanel.transform);
            view.Body = Text("Body", view.DetailPanel.transform);
            view.RewardsSection = Go("Rewards", view.DetailPanel.transform);
            view.RewardGrid = (RectTransform)Go("Grid", view.RewardsSection.transform).transform;
            view.RewardTemplate = Go("Tile", root.transform).AddComponent<ShopRewardIconView>();
            view.ClaimButton = Btn("Claim", view.DetailPanel.transform, out view.ClaimLabel);
            view.PrevButton = Btn("Prev", view.DetailPanel.transform, out _);
            view.NextButton = Btn("Next", view.DetailPanel.transform, out _);
            view.DetailBackButton = Btn("DetailBack", view.DetailPanel.transform, out _);
            view.DeleteButton = Btn("Delete", view.DetailPanel.transform, out _);
            view.ConfirmDialog = Go("Confirm", root.transform);
            view.ConfirmOk = Btn("Ok", view.ConfirmDialog.transform, out view.ConfirmOkLabel);
            view.ConfirmCancel = Btn("Cancel", view.ConfirmDialog.transform, out _);
            view.ConfirmTitle = Text("Title", view.ConfirmDialog.transform);
            view.ConfirmMessage = Text("Message", view.ConfirmDialog.transform);
            view.SummaryDialog = Go("Summary", root.transform);
            view.SummaryGrid = (RectTransform)Go("Grid", view.SummaryDialog.transform).transform;
            view.SummaryOk = Btn("Ok", view.SummaryDialog.transform, out _);
            view.SummaryTitle = Text("Title", view.SummaryDialog.transform);
            view.Toast = Go("Toast", root.transform);
            view.Toast.AddComponent<CanvasGroup>();
            view.ToastText = Text("Text", view.Toast.transform);

            GameObject shortcutGo = Go("MailShortcut");
            var shortcut = shortcutGo.AddComponent<MailShortcutView>();
            shortcutGo.AddComponent<Image>();
            GameObject badgeGo = Go("Badge", shortcutGo.transform);
            var badge = badgeGo.AddComponent<NotificationBadgeView>();
            TMP_Text count = Text("Count", badgeGo.transform);
            Set(badge, "_root", badgeGo);
            Set(badge, "_countText", count);
            Set(shortcut, "_button", shortcutGo.AddComponent<Button>());
            Set(shortcut, "_icon", (RectTransform)Go("Icon", shortcutGo.transform).transform);
            Set(shortcut, "_badge", badge);

            GameObject presenterGo = Go("Presenter");
            var presenter = presenterGo.AddComponent<MailCenterPresenter>();
            Set(presenter, "_view", view);
            Set(presenter, "_shortcut", shortcut);
            Set(presenter, "_pageSize", 5);
            presenter.Initialize(mail, null);
            return new Rig { Presenter = presenter, View = view, Shortcut = shortcut, Badge = badge, BadgeCount = count, Mail = mail, Mock = mock, Source = src };
        }

        private static int ActiveCards(MailCenterView v)
        {
            int n = 0;
            foreach (MailCardView c in v.ListContent.GetComponentsInChildren<MailCardView>(false)) if (c != v.CardTemplate) n++;
            return n;
        }

        private static MailCardView Card(MailCenterView v, string id)
        {
            foreach (MailCardView c in v.ListContent.GetComponentsInChildren<MailCardView>(false)) if (c.MailId == id) return c;
            return null;
        }

        [UnityTest]
        public IEnumerator Shortcut_Inbox_Filters_Pagination()
        {
            Rig r = Build(8);
            yield return null;
            Assert.AreEqual("8", r.BadgeCount.text, "badge = unread count");
            r.Shortcut.GetComponent<Button>().onClick.Invoke();
            yield return null;
            Assert.IsTrue(r.Presenter.IsOpen);
            Assert.AreEqual(5, ActiveCards(r.View), "first page");
            Assert.IsTrue(r.View.ShowMoreButton.gameObject.activeSelf);
            r.View.ShowMoreButton.onClick.Invoke();
            yield return null;
            Assert.AreEqual(8, ActiveCards(r.View), "second page");
            Assert.IsFalse(r.View.ShowMoreButton.gameObject.activeSelf);
            r.View.TabButtons[(int)MailFilter.Rewards].onClick.Invoke();
            yield return null;
            Assert.AreEqual(2, ActiveCards(r.View), "Rewards filter");
            Assert.IsTrue(r.Presenter.TryHandleBack(), "Android back closes the mailbox");
            Assert.IsFalse(r.Presenter.IsOpen);
            Assert.IsTrue(r.Badge.gameObject.activeSelf, "opening alone never clears the badge");
        }

        [UnityTest]
        public IEnumerator Detail_Claim_Summary_SecondTapPaysNothing_PrevNext()
        {
            Rig r = Build(3);
            r.Presenter.Open();
            yield return null;
            Card(r.View, "gift0").Button.onClick.Invoke();
            yield return null;
            Assert.IsTrue(r.View.DetailPanel.activeSelf);
            Assert.AreEqual("S gift0", r.View.DetailSubject.text);
            Assert.AreEqual("Claim", r.View.ClaimLabel.text);
            r.View.ClaimButton.onClick.Invoke();
            yield return null;
            Assert.AreEqual("Claimed", r.View.ClaimLabel.text);
            Assert.IsFalse(r.View.ClaimButton.interactable);
            Assert.IsTrue(r.View.SummaryDialog.activeSelf, "summary only after a confirmed claim");
            Assert.AreEqual(1, r.Mock.Paid.Count);
            r.View.SummaryOk.onClick.Invoke();
            r.View.ClaimButton.onClick.Invoke();
            yield return null;
            Assert.AreEqual(1, r.Mock.Paid.Count, "a second tap pays nothing");
            Assert.IsTrue(r.View.NextButton.gameObject.activeSelf);
            r.View.NextButton.onClick.Invoke();
            yield return null;
            Assert.AreEqual("S gift1", r.View.DetailSubject.text, "next mail, never claimed by navigating");
            Assert.AreEqual(1, r.Mock.Paid.Count);
            r.View.PrevButton.onClick.Invoke();
            yield return null;
            Assert.AreEqual("S gift0", r.View.DetailSubject.text);
        }

        [UnityTest]
        public IEnumerator DeleteOne_ReturnsToInbox_AndNeverMarksAnotherMailRead()
        {
            Rig r = Build(3);
            r.Presenter.Open();
            yield return null;
            Card(r.View, "note2").Button.onClick.Invoke();
            Assert.IsTrue(r.View.DetailPanel.activeSelf);
            r.View.DeleteButton.onClick.Invoke();
            Assert.IsTrue(r.View.ConfirmDialog.activeSelf, "confirmation first");
            r.View.ConfirmOk.onClick.Invoke();
            yield return null;
            Assert.IsNull(r.Mail.Find("note2"), "deleted");
            Assert.IsFalse(r.View.DetailPanel.activeSelf, "back to the inbox");
            Assert.IsTrue(r.View.InboxPanel.activeSelf);
            Assert.IsFalse(r.Mail.Find("gift0").IsRead, "no other mail was opened or marked read");
            Assert.IsFalse(r.Mail.Find("gift1").IsRead);
        }

        [UnityTest]
        public IEnumerator DeleteAllRead_KeepsUnclaimed_ThenEmptyState()
        {
            Rig r = Build(3);
            r.Presenter.Open();
            yield return null;
            Card(r.View, "note2").Button.onClick.Invoke(); // read the note
            r.View.DetailBackButton.onClick.Invoke();
            Card(r.View, "gift0").Button.onClick.Invoke(); // read a gift without claiming
            r.View.DetailBackButton.onClick.Invoke();
            yield return null;
            r.View.DeleteAllReadButton.onClick.Invoke();
            Assert.IsTrue(r.View.ConfirmDialog.activeSelf, "confirmation first");
            StringAssert.Contains("unclaimed rewards will be kept", r.View.ConfirmMessage.text);
            r.View.ConfirmOk.onClick.Invoke();
            yield return null;
            Assert.IsNull(r.Mail.Find("note2"), "read note deleted");
            Assert.IsNotNull(r.Mail.Find("gift0"), "unclaimed reward kept");
            Assert.IsNotNull(r.Mail.Find("gift1"), "unread kept");

            r.Source.Mails.Clear();
            r.Mail.Rebuild();
            yield return null;
            Assert.IsTrue(r.View.EmptyState.activeSelf);
            Assert.AreEqual("Your inbox is empty.", r.View.EmptyTitle.text);
        }
    }
}
