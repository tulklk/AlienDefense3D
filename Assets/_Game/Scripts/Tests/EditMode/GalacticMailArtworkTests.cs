using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AlienDefense.EditorTools.Mail;
using AlienDefense.Mail;
using AlienDefense.UI.Mail;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace AlienDefense.Tests.EditMode
{
    /// <summary>Galactic Mail artwork: manifest, exact names, catalog fallbacks, binder fallbacks, validation rules and the
    /// owner-PNG protection of the placeholder builder. Temporary files live in Assets/__MailArtTest (deleted afterwards).</summary>
    public class GalacticMailArtworkTests
    {
        private const string TempDir = "Assets/__MailArtTest";
        private readonly List<Object> _destroy = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in _destroy)
            {
                if (o != null) Object.DestroyImmediate(o);
            }

            _destroy.Clear();
            if (AssetDatabase.IsValidFolder(TempDir)) AssetDatabase.DeleteAsset(TempDir); // only the test's own folder
            else if (Directory.Exists(TempDir))
            {
                Directory.Delete(TempDir, true);
                if (File.Exists(TempDir + ".meta")) File.Delete(TempDir + ".meta");
            }
        }

        private T Track<T>(T o) where T : Object
        {
            _destroy.Add(o);
            return o;
        }

        // ------------------------------------------------------------------ manifest

        private static readonly string[] Expected =
        {
            "T_MailBanner_Welcome.png", "T_MailBanner_DeveloperUpdate.png", "T_MailBanner_PatchNotes.png", "T_MailBanner_Maintenance.png",
            "T_MailBanner_EventRewards.png", "T_MailBanner_DailyLogin.png", "T_MailBanner_Compensation.png", "T_MailBanner_SystemGift.png",
            "T_MailBanner_CampaignRewards.png", "T_MailBanner_RankingRewards.png", "T_MailBanner_SeasonRewards.png", "T_MailBanner_ClanRewards.png",
            "T_MailBanner_SocialGift.png", "T_MailBanner_Receipt.png", "T_MailBanner_System.png",
            "T_Mail_HoloIcon.png", "T_Mail_Envelope.png", "T_Mail_EnvelopeOpen.png", "T_Mail_Receipt.png", "T_Mail_Trash.png", "T_Mail_Check.png",
            "T_Mail_Refresh.png", "T_Mail_ArrowRight.png", "T_Mail_Backdrop.png",
            "T_MailCat_System.png", "T_MailCat_Update.png", "T_MailCat_Event.png", "T_MailCat_Reward.png", "T_MailCat_Social.png",
            "T_MailCat_Compensation.png", "T_MailCat_Maintenance.png", "T_MailCat_Ranking.png", "T_MailCat_Clan.png", "T_MailCat_Transaction.png",
            "T_Mail_Pending.png", "T_Mail_Offline.png", "T_Mail_Expired.png", "T_Mail_ClaimedStamp.png",
            "T_Mail_Clock.png", "T_Mail_ArrowLeft.png", "T_Mail_EmptyInbox.png", "T_Mail_ClaimAll.png", "T_Mail_Announcement.png",
        };

        [Test]
        public void Manifest_Has43ExactFiles_UniqueIds_AndGroupCounts()
        {
            MailArtworkManifestData m = MailArtwork.Load(true);
            Assert.AreEqual(43, m.entries.Count);
            CollectionAssert.AreEquivalent(Expected, m.entries.Select(e => e.file).ToArray());
            Assert.AreEqual(m.entries.Count, m.entries.Select(e => e.id).Distinct().Count(), "ids unique");
            Assert.AreEqual(15, m.entries.Count(e => e.group == "Banner"));
            Assert.AreEqual(9, m.entries.Count(e => e.group == "Icon" || e.group == "Backdrop"));
            Assert.AreEqual(10, m.entries.Count(e => e.group == "Category"));
            Assert.AreEqual(4, m.entries.Count(e => e.group == "Status"));
            Assert.AreEqual(5, m.entries.Count(e => e.group == "Other"));
            Assert.AreEqual("Assets/_Game/Art/UI/Mail", m.folder);
        }

        [Test]
        public void Manifest_EveryEntryIsComplete_AndFollowsTheImportRules()
        {
            foreach (MailArtworkEntry e in MailArtwork.Load(true).entries)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(e.prompt), e.file + " prompt");
                Assert.IsFalse(string.IsNullOrWhiteSpace(e.negative), e.file + " negative");
                Assert.IsFalse(string.IsNullOrWhiteSpace(e.usage), e.file + " usage");
                Assert.IsFalse(string.IsNullOrWhiteSpace(e.padding), e.file + " padding");
                Assert.IsFalse(string.IsNullOrWhiteSpace(e.binding), e.file + " binding");
                StringAssert.EndsWith(".png", e.file);
                if (e.IsBanner)
                {
                    Assert.AreEqual(2048, e.width);
                    Assert.AreEqual(512, e.height);
                    Assert.AreEqual(2048, e.maxSize, e.file + " (official 2048x512 art: 1024 is visibly soft on 1440-wide phones)");
                    Assert.AreEqual("Assets/_Game/Art/Banners", e.folder, e.file + " official banner folder");
                    Assert.AreEqual("ASTC_6x6", e.androidFormat, e.file);
                    Assert.IsFalse(e.transparent);
                }
                else if (e.group != "Backdrop")
                {
                    Assert.AreEqual("ASTC_4x4", e.androidFormat, e.file);
                    Assert.IsTrue(e.transparent, e.file);
                }
            }
        }

        [Test]
        public void Manifest_CategoryIcons_CoverEveryCategoryExactlyOnce_AndStatusSlotsExist()
        {
            var covered = new List<MailCategory>();
            var slots = new HashSet<string>();
            foreach (MailArtworkEntry e in MailArtwork.Load(true).entries)
            {
                foreach (string part in e.binding.Split(';'))
                {
                    string[] kv = part.Split(':');
                    if (kv[0] == "catalog.custom-icon") covered.AddRange(kv[1].Split(',').Select(c => (MailCategory)Enum.Parse(typeof(MailCategory), c)));
                    if (kv[0] == "catalog.status") slots.Add(kv[1]);
                    if (kv[0] == "catalog.banner") Assert.IsTrue(Enum.IsDefined(typeof(MailCategory), kv[1]) || Enum.TryParse(kv[1], out MailCategory _), kv[1]);
                }
            }

            CollectionAssert.AreEquivalent(Enum.GetValues(typeof(MailCategory)).Cast<MailCategory>(), covered, "each category maps to exactly one T_MailCat_* file");
            foreach (string slot in slots) Assert.IsNotNull(typeof(MailStatusArt).GetField(slot), "StatusArt." + slot);
            Assert.AreEqual(9, slots.Count);
        }

        // ------------------------------------------------------------------ catalog fallbacks (no NRE, no blank)

        private MailCatalog CatalogWith(Sprite icon, Sprite custom)
        {
            MailCatalog c = Track(ScriptableObject.CreateInstance<MailCatalog>());
            var so = new SerializedObject(c);
            SerializedProperty cats = so.FindProperty("_categories");
            cats.arraySize = 1;
            SerializedProperty el = cats.GetArrayElementAtIndex(0);
            el.FindPropertyRelative("Category").intValue = (int)MailCategory.EventRewards;
            el.FindPropertyRelative("Icon").objectReferenceValue = icon;
            el.FindPropertyRelative("CustomIcon").objectReferenceValue = custom;
            so.ApplyModifiedPropertiesWithoutUndo();
            return c;
        }

        private Sprite NewSprite(string name)
        {
            Texture2D t = Track(new Texture2D(4, 4));
            Sprite s = Track(Sprite.Create(t, new Rect(0, 0, 4, 4), Vector2.one * 0.5f));
            s.name = name;
            return s;
        }

        [Test]
        public void Catalog_CustomIconWins_BuiltInIconIsTheFallback_AndUnknownCategoryGetsDefault()
        {
            Sprite icon = NewSprite("icon"), custom = NewSprite("custom");
            Assert.AreSame(icon, CatalogWith(icon, null).GetIcon(MailCategory.EventRewards), "missing owner file -> built-in icon");
            Assert.AreSame(custom, CatalogWith(icon, custom).GetIcon(MailCategory.EventRewards), "owner file wins");
            Assert.IsNull(CatalogWith(icon, null).GetIcon(MailCategory.Receipt), "no row, no default -> null (the card hides the image, no NRE)");
            Assert.IsNull(CatalogWith(icon, null).GetIcon((MailMessage)null));
            Assert.IsNull(CatalogWith(icon, null).GetBanner(null));
        }

        [Test]
        public void Catalog_Announcement_UsesItsArtOnlyWhenPresent()
        {
            Sprite icon = NewSprite("icon"), announce = NewSprite("announce");
            MailCatalog c = CatalogWith(icon, null);
            var msg = new MailMessage { Category = MailCategory.EventRewards, Origin = MailOrigin.LiveOpsAnnouncement };
            Assert.AreSame(icon, c.GetIcon(msg), "missing T_Mail_Announcement -> category icon");
            c.StatusArt.Announcement = announce;
            Assert.AreSame(announce, c.GetIcon(msg));
            msg.Origin = MailOrigin.Server;
            Assert.AreSame(icon, c.GetIcon(msg), "only LiveOps announcements use it");
        }

        // ------------------------------------------------------------------ binder (status icons, empty inbox)

        private static Image Img(Transform parent, string name, Sprite s = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var i = go.GetComponent<Image>();
            i.sprite = s;
            return i;
        }

        private MailCardView NewCard(out GameObject pending, out Image check)
        {
            var root = Track(new GameObject("Card", typeof(RectTransform)));
            check = Img(root.transform, "Claimed", NewSprite("check"));
            Image pend = Img(root.transform, "Pending");
            ((RectTransform)pend.transform).sizeDelta = new Vector2(190f, 54f);
            var label = new GameObject("Text", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            label.transform.SetParent(pend.transform, false);
            pending = pend.gameObject;
            var card = root.AddComponent<MailCardView>();
            var so = new SerializedObject(card);
            so.FindProperty("_claimedCheck").objectReferenceValue = check.gameObject;
            so.FindProperty("_pendingTag").objectReferenceValue = pending;
            so.ApplyModifiedPropertiesWithoutUndo();
            return card;
        }

        [Test]
        public void Binder_Card_MissingArtKeepsFallback_PresentArtAddsGlyphAndKeepsText()
        {
            MailCardView card = NewCard(out GameObject pending, out Image check);
            Sprite fallback = check.sprite;
            MailArtworkBinder.ApplyCard(card, new MailStatusArt());
            Assert.AreSame(fallback, check.sprite, "no ClaimedStamp -> T_Mail_Check stays");
            Assert.IsNull(pending.transform.Find(MailArtworkBinder.StatusGlyphName), "no Pending art -> no glyph, capsule unchanged");
            Assert.AreEqual(190f, ((RectTransform)pending.transform).sizeDelta.x);

            var art = new MailStatusArt { ClaimedStamp = NewSprite("stamp"), Pending = NewSprite("pending") };
            MailArtworkBinder.ApplyCard(card, art);
            MailArtworkBinder.ApplyCard(card, art); // idempotent: pooled cards may be bound again
            Assert.AreSame(art.ClaimedStamp, check.sprite);
            Transform glyph = pending.transform.Find(MailArtworkBinder.StatusGlyphName);
            Assert.IsNotNull(glyph);
            Assert.AreSame(art.Pending, glyph.GetComponent<Image>().sprite);
            Assert.AreEqual(1, pending.GetComponentsInChildren<Image>(true).Count(i => i.name == MailArtworkBinder.StatusGlyphName));
            Assert.AreEqual(234f, ((RectTransform)pending.transform).sizeDelta.x, "capsule widened once, text kept");
            Assert.IsNotNull(pending.transform.Find("Text"));
        }

        private MailCenterView NewView(out Image emptyIcon, out Image prev)
        {
            var root = Track(new GameObject("Mail", typeof(RectTransform)));
            var view = root.AddComponent<MailCenterView>();
            var empty = new GameObject("Empty", typeof(RectTransform));
            empty.transform.SetParent(root.transform, false);
            emptyIcon = Img(empty.transform, "Icon", NewSprite("holo"));
            view.EmptyState = empty;
            prev = Img(root.transform, "Prev", NewSprite("arrowRight"));
            prev.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            view.PrevButton = prev.gameObject.AddComponent<Button>();
            view.PrevButton.targetGraphic = prev;
            var status = new GameObject("StatusBar", typeof(RectTransform));
            status.transform.SetParent(root.transform, false);
            view.StatusBar = status;
            return view;
        }

        [Test]
        public void Binder_View_EmptyInboxAndArrowFallbacks()
        {
            MailCenterView v = NewView(out Image emptyIcon, out Image prev);
            Sprite holo = emptyIcon.sprite, right = prev.sprite;
            MailArtSlots slots = MailArtworkBinder.ApplyView(v, new MailStatusArt());
            Assert.AreSame(holo, emptyIcon.sprite, "missing T_Mail_EmptyInbox -> hologram icon stays");
            Assert.AreSame(right, prev.sprite);
            Assert.AreEqual(-1f, prev.rectTransform.localScale.x, "right arrow stays mirrored");
            MailArtworkBinder.SetStatusGlyph(slots, null, null);
            Assert.IsFalse(slots.StatusGlyph.gameObject.activeSelf, "no offline art -> no blank glyph");

            MailCenterView v2 = NewView(out Image emptyIcon2, out Image prev2);
            var art = new MailStatusArt { EmptyInbox = NewSprite("empty"), ArrowLeft = NewSprite("left"), Offline = NewSprite("offline") };
            MailArtSlots slots2 = MailArtworkBinder.ApplyView(v2, art);
            Assert.AreSame(art.EmptyInbox, emptyIcon2.sprite);
            Assert.AreSame(art.ArrowLeft, prev2.sprite);
            Assert.AreEqual(1f, prev2.rectTransform.localScale.x, "real left arrow is not mirrored");
            MailArtworkBinder.SetStatusGlyph(slots2, null, art.Offline);
            Assert.IsTrue(slots2.StatusGlyph.gameObject.activeSelf);
            Assert.AreSame(art.Offline, slots2.StatusGlyph.sprite);
            Assert.DoesNotThrow(() => MailArtworkBinder.ApplyView(null, null));
            Assert.DoesNotThrow(() => MailArtworkBinder.SetClaimedStamp(null, null, true));
        }

        [Test]
        public void Binder_ClaimedStamp_OnlyWhenClaimedAndArtExists()
        {
            var root = Track(new GameObject("Mail", typeof(RectTransform)));
            var v = root.AddComponent<MailCenterView>();
            var rewards = new GameObject("Rewards", typeof(RectTransform));
            rewards.transform.SetParent(root.transform, false);
            v.RewardsSection = rewards;
            MailArtSlots slots = MailArtworkBinder.ApplyView(v, new MailStatusArt());
            Sprite stamp = NewSprite("stamp");
            MailArtworkBinder.SetClaimedStamp(slots, stamp, false);
            Assert.IsFalse(slots.ClaimedStamp.gameObject.activeSelf, "unclaimed -> no stamp");
            MailArtworkBinder.SetClaimedStamp(slots, null, true);
            Assert.IsFalse(slots.ClaimedStamp.gameObject.activeSelf, "claimed without art -> button label 'Claimed' only");
            MailArtworkBinder.SetClaimedStamp(slots, stamp, true);
            Assert.IsTrue(slots.ClaimedStamp.gameObject.activeSelf);
        }

        // ------------------------------------------------------------------ validation rules

        private static MailArtworkEntry Banner() => MailArtwork.Find("T_MailBanner_Welcome.png");
        private static MailArtworkEntry Icon() => MailArtwork.Find("T_MailCat_Event.png");

        [Test]
        public void Validation_RejectsWrongAspect_AndTooSmall_AcceptsDeliveryAndMinimum()
        {
            var err = new List<string>();
            var warn = new List<string>();
            MailArtwork.CheckDimensions(Banner(), 2048, 1024, err, warn);
            Assert.AreEqual(1, err.Count, "2:1 banner rejected");
            StringAssert.Contains("aspect", err[0]);
            err.Clear();
            MailArtwork.CheckDimensions(Banner(), 512, 128, err, warn);
            Assert.AreEqual(1, err.Count, "512x128 below the 1024x256 minimum");
            err.Clear();
            MailArtwork.CheckDimensions(Banner(), 2048, 512, err, warn);
            MailArtwork.CheckDimensions(Banner(), 1024, 256, err, warn);
            MailArtwork.CheckDimensions(Icon(), 256, 256, err, warn);
            Assert.AreEqual(0, err.Count);
            MailArtwork.CheckDimensions(Icon(), 256, 200, err, warn);
            Assert.AreEqual(1, err.Count, "non-square category icon rejected");
        }

        [Test]
        public void Validation_Alpha_OpaqueIconRejected_PaddingWarned()
        {
            const int n = 64;
            var solid = Enumerable.Repeat(new Color32(255, 0, 0, 255), n * n).ToArray();
            var err = new List<string>();
            var warn = new List<string>();
            MailArtwork.CheckPixels(Icon(), solid, n, n, err, warn);
            Assert.IsTrue(err.Any(e => e.Contains("not transparent")), "icon without a transparent background");

            var padded = new Color32[n * n];
            for (int y = 8; y < n - 8; y++)
            for (int x = 8; x < n - 8; x++) padded[x + y * n] = new Color32(0, 255, 0, 255);
            err.Clear();
            warn.Clear();
            MailArtwork.CheckPixels(Icon(), padded, n, n, err, warn);
            Assert.AreEqual(0, err.Count);
            Assert.AreEqual(0, warn.Count, "12.5 % padding passes");

            var tight = new Color32[n * n];
            for (int y = 1; y < n - 1; y++)
            for (int x = 1; x < n - 1; x++) tight[x + y * n] = new Color32(0, 255, 0, 255);
            MailArtwork.CheckPixels(Icon(), tight, n, n, err, warn);
            Assert.IsTrue(warn.Any(w => w.Contains("padding")));

            err.Clear();
            warn.Clear();
            MailArtwork.CheckPixels(Banner(), solid, n, n, err, warn);
            Assert.AreEqual(0, err.Count + warn.Count, "opaque banner passes");
        }

        [Test]
        public void ImportSettings_DiffAndApply_FollowTheApprovedRules()
        {
            Directory.CreateDirectory(TempDir);
            AssetDatabase.Refresh();
            string path = TempDir + "/icon.png";
            WritePng(path, 32, 32, new Color32(0, 0, 0, 0));
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            MailArtworkEntry e = Icon();
            List<string> before = MailArtwork.ImportChanges(e, imp);
            Assert.IsTrue(before.Any(c => c.StartsWith("Android Format")), string.Join("\n", before));
            MailArtwork.ApplyImportSettings(e, imp);
            imp.SaveAndReimport();
            imp = (TextureImporter)AssetImporter.GetAtPath(path);
            CollectionAssert.IsEmpty(MailArtwork.ImportChanges(e, imp));
            Assert.AreEqual(TextureImporterFormat.ASTC_4x4, imp.GetPlatformTextureSettings("Android").format);
            Assert.AreEqual(TextureImporterFormat.ASTC_6x6, MailArtwork.AndroidFormat(Banner()));
        }

        [Test]
        public void PngHeader_SizeIsReadWithoutImporting()
        {
            string path = Path.Combine(Path.GetTempPath(), "MailArtHeader_" + Guid.NewGuid().ToString("N") + ".png");
            WritePng(path, 40, 10, new Color32(1, 2, 3, 255));
            Assert.IsTrue(MailArtwork.TryReadPngSize(File.ReadAllBytes(path), out int w, out int h));
            Assert.AreEqual(40, w);
            Assert.AreEqual(10, h);
            Assert.IsFalse(MailArtwork.TryReadPngSize(new byte[] { 1, 2, 3 }, out _, out _));
            File.Delete(path);
        }

        // ------------------------------------------------------------------ owner artwork protection

        [Test]
        public void Builder_RepeatedRuns_AreStable_AndNeverOverwriteOwnerPng_OrItsGuid()
        {
            Directory.CreateDirectory(TempDir);
            AssetDatabase.Refresh();
            Color Shape(float u, float v) => u * u + v * v < 0.5f ? Color.cyan : new Color(0f, 0f, 0f, 0f);
            MailArtBuilder.GenAt(TempDir, "T_Test_Icon", 32, 32, Shape, 64);
            string path = TempDir + "/T_Test_Icon.png";
            string hash1 = MailArtBuilder.FileHash(path), guid = AssetDatabase.AssetPathToGUID(path);
            Assert.IsTrue(MailArtwork.IsPlaceholder((TextureImporter)AssetImporter.GetAtPath(path), hash1), "placeholder carries the marker");

            MailArtBuilder.GenAt(TempDir, "T_Test_Icon", 32, 32, Shape, 64); // second builder run
            Assert.AreEqual(hash1, MailArtBuilder.FileHash(path), "deterministic placeholder");
            Assert.AreEqual(guid, AssetDatabase.AssetPathToGUID(path));

            WritePng(path, 32, 32, new Color32(200, 30, 200, 255)); // the owner replaces the PNG in place
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            string owner = MailArtBuilder.FileHash(path);
            Assert.AreNotEqual(hash1, owner);
            Assert.IsFalse(MailArtwork.IsPlaceholder((TextureImporter)AssetImporter.GetAtPath(path), owner), "custom artwork detected");

            MailArtBuilder.GenAt(TempDir, "T_Test_Icon", 32, 32, Shape, 64); // builder runs again
            MailArtBuilder.GenAt(TempDir, "T_Test_Icon", 32, 32, Shape, 64);
            Assert.AreEqual(owner, MailArtBuilder.FileHash(path), "owner PNG kept byte for byte");
            Assert.AreEqual(guid, AssetDatabase.AssetPathToGUID(path), ".meta / GUID kept");
            Assert.IsTrue(File.Exists(path + ".meta"));
        }

        [Test]
        public void ImportPlan_ExactNamesOnly_InvalidFilesSkipped()
        {
            string src = Path.Combine(Path.GetTempPath(), "MailArtPlan_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(src);
            try
            {
                WritePng(Path.Combine(src, "t_mailcat_event.png"), 256, 256, new Color32(0, 0, 0, 0)); // wrong case
                WritePng(Path.Combine(src, "T_MailBanner_Welcome.png"), 2048, 1024, new Color32(9, 9, 9, 255)); // wrong aspect
                WritePng(Path.Combine(src, "Random.png"), 16, 16, new Color32(0, 0, 0, 0));
                List<MailArtwork.ImportItem> plan = MailArtwork.PlanImport(src);
                Assert.AreEqual(MailArtwork.ImportAction.NotInManifest, plan.Single(p => p.File == "t_mailcat_event.png").Action);
                StringAssert.Contains("case", plan.Single(p => p.File == "t_mailcat_event.png").Notes[0]);
                Assert.AreEqual(MailArtwork.ImportAction.Invalid, plan.Single(p => p.File == "T_MailBanner_Welcome.png").Action);
                Assert.AreEqual(MailArtwork.ImportAction.NotInManifest, plan.Single(p => p.File == "Random.png").Action);
                Assert.IsFalse(plan.Any(p => p.Action == MailArtwork.ImportAction.New || p.Action == MailArtwork.ImportAction.ReplacePlaceholder ||
                                             p.Action == MailArtwork.ImportAction.ReplaceCustom));
            }
            finally
            {
                Directory.Delete(src, true);
            }
        }

        [Test]
        public void AstcMemory_BlockMath()
        {
            Assert.AreEqual(171L * 43 * 16, MailArtwork.AstcBytes(1024, 256, 1024, 6));
            Assert.AreEqual(171L * 43 * 16, MailArtwork.AstcBytes(2048, 512, 1024, 6), "2048 source imported at max 1024");
            Assert.AreEqual(342L * 86 * 16, MailArtwork.AstcBytes(2048, 512, 2048, 6));
            Assert.AreEqual(64L * 64 * 16, MailArtwork.AstcBytes(256, 256, 256, 4));
        }

        private static void WritePng(string path, int w, int h, Color32 fill)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.SetPixels32(Enumerable.Repeat(fill, w * h).ToArray());
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
        }
    }
}
