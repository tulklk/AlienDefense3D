using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using AlienDefense.EditorTools.Mail;
using AlienDefense.Mail;
using AlienDefense.UI.Mail;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AlienDefense.Tests.EditMode
{
    /// <summary>Final Galactic Mail banner integration: the 10 official banners (Assets/_Game/Art/Banners) are bound in the
    /// real MailCatalog, the 5 missing categories use the approved visual fallback, the resolution order (explicit id ->
    /// SourceType -> category -> fallback -> default) is safe, and the owner PNGs / GUIDs never change. Read-only.</summary>
    public class GalacticMailBannerTests
    {
        private const string CatalogPath = "Assets/_Game/Data/Mail/MailCatalog.asset";
        private const string BannerDir = "Assets/_Game/Art/Banners";

        private static readonly MailCategory[] OfficialCats =
        {
            MailCategory.Welcome, MailCategory.DeveloperUpdate, MailCategory.Maintenance, MailCategory.EventRewards, MailCategory.DailyLogin,
            MailCategory.Compensation, MailCategory.CampaignRewards, MailCategory.RankingRewards, MailCategory.SeasonRewards, MailCategory.System,
        };

        private static readonly Dictionary<MailCategory, MailCategory> ApprovedFallback = new Dictionary<MailCategory, MailCategory>
        {
            { MailCategory.PatchNotes, MailCategory.DeveloperUpdate }, { MailCategory.SystemGift, MailCategory.System },
            { MailCategory.ClanRewards, MailCategory.EventRewards }, { MailCategory.SocialGift, MailCategory.Compensation },
            { MailCategory.Receipt, MailCategory.System },
        };

        private readonly List<Object> _destroy = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in _destroy) if (o != null) Object.DestroyImmediate(o);
            _destroy.Clear();
        }

        private static MailCatalog Real() => AssetDatabase.LoadAssetAtPath<MailCatalog>(CatalogPath);
        private static string PathOf(Sprite s) => s != null ? AssetDatabase.GetAssetPath(s) : null;
        private static string Official(MailCategory c) => BannerDir + "/T_MailBanner_" + c + ".png";

        // ------------------------------------------------------------------ real catalog

        [Test]
        public void RealCatalog_BindsAllTenOfficialBanners_ToTheirOwnCategory()
        {
            MailCatalog c = Real();
            Assert.IsNotNull(c);
            foreach (MailCategory cat in OfficialCats)
            {
                Assert.IsTrue(File.Exists(Official(cat)), cat + " official PNG");
                Assert.AreEqual(Official(cat), PathOf(c.OwnBanner(cat)), cat + " own banner = the official file");
                Assert.AreSame(c.OwnBanner(cat), c.GetBanner(new MailMessage { Category = cat }));
            }

            Assert.AreEqual(Official(MailCategory.System), PathOf(c.DefaultBanner), "System is the default / final fallback");
        }

        [Test]
        public void RealCatalog_FiveMissingCategories_UseTheApprovedVisualFallback()
        {
            MailCatalog c = Real();
            foreach (KeyValuePair<MailCategory, MailCategory> kv in ApprovedFallback)
            {
                Assert.IsNull(c.OwnBanner(kv.Key), kv.Key + ": no own art yet (no old placeholder bound)");
                Sprite s = c.GetCategoryBanner(kv.Key, out MailCatalog.BannerSource src);
                Assert.AreEqual(Official(kv.Value), PathOf(s), kv.Key + " -> " + kv.Value);
                Assert.AreEqual(MailCatalog.BannerSource.Fallback, src);
            }

            Assert.AreNotEqual(Official(MailCategory.Compensation), PathOf(c.GetBanner(new MailMessage { Category = MailCategory.Receipt })),
                "a purchase receipt must never look like a compensation");
        }

        [Test]
        public void RealCatalog_NoCategoryShowsAProceduralPlaceholder_OrNothing()
        {
            MailCatalog c = Real();
            foreach (MailCategory cat in Enum.GetValues(typeof(MailCategory)))
            {
                string p = PathOf(c.GetBanner(new MailMessage { Category = cat }));
                Assert.IsNotNull(p, cat + ": never an empty banner");
                StringAssert.StartsWith(BannerDir + "/", p, cat + ": official artwork only");
            }

            Assert.AreEqual(Official(MailCategory.System), PathOf(c.GetBanner(new MailMessage { Category = (MailCategory)99 })), "unknown category -> System");
            Assert.AreEqual(Official(MailCategory.System), PathOf(c.GetBanner(null)));
        }

        [Test]
        public void RealCatalog_ExistingQaMails_MapByCategory()
        {
            MailCatalog c = Real();
            string Banner(string defPath) => PathOf(c.GetBanner(AssetDatabase.LoadAssetAtPath<MailDefinition>(defPath).ToMessage()));
            const string D = "Assets/_Game/Data/Mail/Definitions/";
            Assert.AreEqual(Official(MailCategory.Welcome), Banner(D + "Mail_mail_welcome_commander.asset"));
            Assert.AreEqual(Official(MailCategory.DailyLogin), Banner(D + "Mail_dev_sample_daily_login.asset"));
            Assert.AreEqual(Official(MailCategory.EventRewards), Banner(D + "Mail_dev_sample_event_completed.asset"));
            Assert.AreEqual(Official(MailCategory.SeasonRewards), Banner(D + "Mail_dev_sample_season_results.asset"));
            Assert.AreEqual(Official(MailCategory.Maintenance), Banner(D + "Mail_dev_sample_maintenance.asset"));
            Assert.AreEqual(Official(MailCategory.Compensation), Banner(D + "Mail_dev_sample_compensation.asset"));
            Assert.AreEqual(Official(MailCategory.DeveloperUpdate), Banner(D + "Mail_dev_sample_long.asset"));
            Assert.AreEqual(Official(MailCategory.System), Banner(D + "Mail_dev_sample_invalid.asset"));
            Assert.AreEqual(Official(MailCategory.EventRewards), Banner(D + "Mail_dev_sample_expired.asset"), "expired keeps its original category banner");
            Assert.AreEqual(Official(MailCategory.DeveloperUpdate), Banner(D + "Mail_mail_update_2026_11.asset"), "PatchNotes mail -> DeveloperUpdate fallback");
            // "Galactic Reward Delivery Test" is a server mail of category Compensation (no local definition): same category rule
            Assert.AreEqual(Official(MailCategory.Compensation), PathOf(c.GetBanner(new MailMessage
            {
                Origin = MailOrigin.Server, Category = MailCategory.Compensation, Subject = "Galactic Reward Delivery Test", SourceType = "admin",
                Attachments = new List<MailAttachment> { new MailAttachment(MailAttachmentType.Gems, 9999) },
            })), "never chosen by Gem amount or subject");
        }

        [Test]
        public void RealCatalog_NoDuplicateBannerReferences_NoDuplicateArtwork()
        {
            MailCatalog c = Real();
            List<string> own = Enum.GetValues(typeof(MailCategory)).Cast<MailCategory>().Select(x => PathOf(c.OwnBanner(x))).Where(p => p != null).ToList();
            Assert.AreEqual(10, own.Count, "10 own banners");
            Assert.AreEqual(own.Count, own.Distinct().Count(), "each official sprite bound to exactly one category");
            var hashes = OfficialCats.Select(x => Sha256(Official(x))).ToList();
            Assert.AreEqual(10, hashes.Distinct().Count(), "10 distinct PNGs (no copy of one banner under another name)");
            Assert.IsFalse(AssetDatabase.FindAssets("T_MailBanner_ t:Texture2D", new[] { BannerDir }).Select(AssetDatabase.GUIDToAssetPath)
                .Any(p => !OfficialCats.Any(x => Official(x) == p)), "no extra / duplicate banner file in the official folder");
        }

        // ------------------------------------------------------------------ artwork protection

        [Serializable]
        private sealed class HashRow
        {
            public string file, sha256, guid;
        }

        [Serializable]
        private sealed class HashFile
        {
            public List<HashRow> rows = new List<HashRow>();
        }

        private static string Sha256(string path)
        {
            using (SHA256 sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-", string.Empty).ToLowerInvariant();
        }

        [Test]
        public void OfficialPngs_ContentAndGuid_Unchanged_AndNeverBuilderOutput()
        {
            HashFile f = JsonUtility.FromJson<HashFile>(File.ReadAllText("Docs/Mail/MailOfficialBannerHashes.json"));
            Assert.AreEqual(10, f.rows.Count);
            foreach (HashRow r in f.rows)
            {
                string path = BannerDir + "/" + r.file;
                Assert.AreEqual(r.sha256, Sha256(path), r.file + " pixels unchanged");
                Assert.AreEqual(r.guid, AssetDatabase.AssetPathToGUID(path), r.file + " GUID unchanged");
                Assert.IsTrue(MailArtBuilder.IsOwnerFile(path), r.file + ": no procedural marker -> GenAt never writes it");
                Assert.IsTrue(MailArtwork.TryReadPngSize(File.ReadAllBytes(path), out int w, out int h));
                Assert.AreEqual(new Vector2Int(2048, 512), new Vector2Int(w, h), r.file + " source size kept");
            }

            Assert.AreNotEqual(MailArtBuilder.Dir, MailArtBuilder.BannerDir, "the placeholder builder never writes into the official folder");
            Assert.AreEqual(BannerDir, MailArtBuilder.BannerDir);
        }

        [Test]
        public void OfficialPngs_FollowTheApprovedImportSettings()
        {
            foreach (MailCategory cat in OfficialCats)
            {
                MailArtworkEntry e = MailArtwork.Find("T_MailBanner_" + cat + ".png");
                Assert.AreEqual(Official(cat), e.AssetPath, cat + " manifest points at the official folder");
                var imp = (TextureImporter)AssetImporter.GetAtPath(e.AssetPath);
                CollectionAssert.IsEmpty(MailArtwork.ImportChanges(e, imp), cat + " import settings");
                TextureImporterPlatformSettings a = imp.GetPlatformTextureSettings("Android");
                Assert.AreEqual(2048, a.maxTextureSize);
                Assert.AreEqual(TextureImporterFormat.ASTC_6x6, a.format);
                Assert.IsFalse(imp.isReadable);
                Assert.IsFalse(imp.mipmapEnabled);
            }
        }

        [Test]
        public void Manifest_MissingBanners_DeclareTheApprovedFallback()
        {
            foreach (KeyValuePair<MailCategory, MailCategory> kv in ApprovedFallback)
            {
                MailArtworkEntry e = MailArtwork.Find("T_MailBanner_" + kv.Key + ".png");
                Assert.AreEqual(kv.Value.ToString(), e.fallback, kv.Key.ToString());
                Assert.AreEqual(Official(kv.Key), e.AssetPath, "a future delivery lands in the official folder and wins over the fallback");
            }
        }

        // ------------------------------------------------------------------ resolution order (synthetic catalog)

        private Sprite S(string name)
        {
            var t = new Texture2D(8, 2);
            _destroy.Add(t);
            Sprite s = Sprite.Create(t, new Rect(0, 0, 8, 2), Vector2.one * 0.5f);
            s.name = name;
            _destroy.Add(s);
            return s;
        }

        private MailCatalog Synthetic(Sprite def, (MailCategory c, Sprite b)[] own, (MailCategory c, MailCategory use)[] fallbacks,
            (string id, Sprite b)[] ids = null, (string src, MailCategory c)[] sources = null)
        {
            MailCatalog cat = ScriptableObject.CreateInstance<MailCatalog>();
            _destroy.Add(cat);
            var so = new SerializedObject(cat);
            so.FindProperty("_defaultBanner").objectReferenceValue = def;
            SerializedProperty cats = so.FindProperty("_categories");
            cats.arraySize = own.Length;
            for (int i = 0; i < own.Length; i++)
            {
                cats.GetArrayElementAtIndex(i).FindPropertyRelative("Category").intValue = (int)own[i].c;
                cats.GetArrayElementAtIndex(i).FindPropertyRelative("Banner").objectReferenceValue = own[i].b;
            }

            SerializedProperty fb = so.FindProperty("_bannerFallbacks");
            fb.arraySize = fallbacks.Length;
            for (int i = 0; i < fallbacks.Length; i++)
            {
                fb.GetArrayElementAtIndex(i).FindPropertyRelative("Category").intValue = (int)fallbacks[i].c;
                fb.GetArrayElementAtIndex(i).FindPropertyRelative("UseBannerOf").intValue = (int)fallbacks[i].use;
            }

            ids = ids ?? new (string, Sprite)[0];
            SerializedProperty bl = so.FindProperty("_banners");
            bl.arraySize = ids.Length;
            for (int i = 0; i < ids.Length; i++)
            {
                bl.GetArrayElementAtIndex(i).FindPropertyRelative("BannerId").stringValue = ids[i].id;
                bl.GetArrayElementAtIndex(i).FindPropertyRelative("Banner").objectReferenceValue = ids[i].b;
            }

            sources = sources ?? new (string, MailCategory)[0];
            SerializedProperty sl = so.FindProperty("_sourceBanners");
            sl.arraySize = sources.Length;
            for (int i = 0; i < sources.Length; i++)
            {
                sl.GetArrayElementAtIndex(i).FindPropertyRelative("SourceType").stringValue = sources[i].src;
                sl.GetArrayElementAtIndex(i).FindPropertyRelative("BannerCategory").intValue = (int)sources[i].c;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            return cat;
        }

        [Test]
        public void Resolve_Order_ExplicitId_ThenSourceType_ThenCategory_ThenFallback_ThenDefault()
        {
            Sprite def = S("system"), comp = S("comp"), ev = S("event"), dev = S("dev"), special = S("special");
            MailCatalog c = Synthetic(def,
                new[] { (MailCategory.Compensation, comp), (MailCategory.EventRewards, ev), (MailCategory.DeveloperUpdate, dev) },
                new[] { (MailCategory.PatchNotes, MailCategory.DeveloperUpdate), (MailCategory.ClanRewards, MailCategory.EventRewards) },
                new[] { ("winter_special", special) }, new[] { ("arena_season", MailCategory.EventRewards) });

            MailMessage Msg(MailCategory cat, string bannerId = null, string src = null) => new MailMessage { Category = cat, BannerId = bannerId, SourceType = src };
            MailCatalog.BannerSource how;
            Assert.AreSame(special, c.ResolveBanner(Msg(MailCategory.Compensation, "winter_special", "arena_season"), out how));
            Assert.AreEqual(MailCatalog.BannerSource.ExplicitBannerId, how);
            Assert.AreSame(ev, c.ResolveBanner(Msg(MailCategory.Compensation, "EventRewards"), out how), "Mail Admin 'Banner' = a category name");
            Assert.AreEqual(MailCatalog.BannerSource.ExplicitCategoryId, how);
            Assert.AreSame(ev, c.ResolveBanner(Msg(MailCategory.Compensation, null, "arena_season"), out how));
            Assert.AreEqual(MailCatalog.BannerSource.SourceType, how);
            Assert.AreSame(comp, c.ResolveBanner(Msg(MailCategory.Compensation, null, "unknown_source"), out how), "unknown SourceType -> category");
            Assert.AreEqual(MailCatalog.BannerSource.Category, how);
            Assert.AreSame(dev, c.ResolveBanner(Msg(MailCategory.PatchNotes), out how));
            Assert.AreEqual(MailCatalog.BannerSource.Fallback, how);
            Assert.AreSame(def, c.ResolveBanner(Msg(MailCategory.Receipt), out how), "no own art, no fallback row -> default");
            Assert.AreEqual(MailCatalog.BannerSource.Default, how);
        }

        [Test]
        public void Resolve_RejectsUnsafeOrUnknownIds_AndNeverLoops()
        {
            Sprite def = S("system"), comp = S("comp");
            MailCatalog c = Synthetic(def, new[] { (MailCategory.Compensation, comp) },
                new[] { (MailCategory.ClanRewards, MailCategory.SocialGift), (MailCategory.SocialGift, MailCategory.ClanRewards) }); // a loop
            foreach (string bad in new[] { "Assets/_Game/Art/Banners/T_MailBanner_Welcome.png", "../../secret", "7", "-1", "compensation", "Compensation,Welcome", "C:\\x.png", " Welcome", "NoSuchCategory" })
            {
                Assert.AreSame(comp, c.GetBanner(new MailMessage { Category = MailCategory.Compensation, BannerId = bad }), "ignored id: " + bad);
            }

            Assert.IsFalse(MailCatalog.TryParseCategoryId("7", out _));
            Assert.IsTrue(MailCatalog.TryParseCategoryId("SeasonRewards", out MailCategory parsed));
            Assert.AreEqual(MailCategory.SeasonRewards, parsed);
            Assert.AreSame(def, c.GetBanner(new MailMessage { Category = MailCategory.ClanRewards }), "fallback loop ends at the default banner");
        }

        [Test]
        public void Resolve_OwnArtAlwaysWinsOverItsFallback_SoAFutureDeliveryNeedsNoUiChange()
        {
            Sprite def = S("system"), dev = S("dev"), patch = S("patch");
            MailCatalog before = Synthetic(def, new[] { (MailCategory.DeveloperUpdate, dev) }, new[] { (MailCategory.PatchNotes, MailCategory.DeveloperUpdate) });
            Assert.AreSame(dev, before.GetBanner(new MailMessage { Category = MailCategory.PatchNotes }));
            MailCatalog after = Synthetic(def, new[] { (MailCategory.DeveloperUpdate, dev), (MailCategory.PatchNotes, patch) }, new[] { (MailCategory.PatchNotes, MailCategory.DeveloperUpdate) });
            Assert.AreSame(patch, after.GetBanner(new MailMessage { Category = MailCategory.PatchNotes }), "T_MailBanner_PatchNotes.png + Rebind = done");
        }

        // ------------------------------------------------------------------ layout + runtime safety

        [Test]
        public void BannerFrame_HeightKeeps4To1InsideTheBorder()
        {
            var go = new GameObject("Frame", typeof(RectTransform));
            _destroy.Add(go);
            var f = go.AddComponent<MailBannerFrame>();
            f.Aspect = 4f;
            f.Inset = 12f;
            Assert.AreEqual(914f / 4f + 24f, f.HeightFor(938f), 0.001f, "20:9 phone");
            Assert.AreEqual(1159f / 4f + 24f, f.HeightFor(1183f), 0.001f, "16:9 phone");
            Assert.AreEqual(2, f.layoutPriority, "wins over a plain LayoutElement");
        }

        [Test]
        public void RuntimeMailCode_HasNoEditorOrFileSystemArtLookup()
        {
            foreach (string dir in new[] { "Assets/_Game/Scripts/Runtime/Mail", "Assets/_Game/Scripts/Runtime/UI/Mail" })
            foreach (string file in Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories))
            {
                string code = File.ReadAllText(file);
                StringAssert.DoesNotContain("AssetDatabase", code, file);
                StringAssert.DoesNotContain("UnityEditor", code, file);
                StringAssert.DoesNotContain("Art/Banners", code, file + ": sprites come from MailCatalog references, never a path");
                StringAssert.DoesNotContain("Resources.Load", code, file);
            }
        }
    }
}
