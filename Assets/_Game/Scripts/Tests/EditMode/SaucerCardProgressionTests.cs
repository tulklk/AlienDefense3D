using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AlienDefense.Meta;
using AlienDefense.Meta.Saucers;
using AlienDefense.Save;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.Tests.EditMode
{
    /// <summary>Saucer Card collection (menu 53): 15 card items in the shared inventory, 45 abilities with their own
    /// icons, card art per saucer, approval gates OFF in the shipped assets, and the card transactions (unlock / star
    /// upgrade) on an in-memory approved copy: exact spend, all-or-nothing, no double spend, stars persist, no
    /// re-locking, save repair.</summary>
    public class SaucerCardProgressionTests
    {
        private const string CatalogPath = "Assets/_Game/Data/Meta/Saucers/SaucerCatalog.asset";
        private string _dir;
        private readonly List<UnityEngine.Object> _created = new List<UnityEngine.Object>();

        [SetUp]
        public void SetUp() => _dir = Path.Combine(Application.temporaryCachePath, "SaucerCards_" + Guid.NewGuid().ToString("N"));

        [TearDown]
        public void TearDown()
        {
            foreach (UnityEngine.Object o in _created) if (o != null) UnityEngine.Object.DestroyImmediate(o);
            _created.Clear();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private static SaucerCatalog Catalog() => AssetDatabase.LoadAssetAtPath<SaucerCatalog>(CatalogPath);

        private PlayerProfileService Profile()
        {
            var save = new SaveService(new SaveFileRepository(_dir));
            return new PlayerProfileService(save, save.LoadOrCreateDefault(null, "L1"));
        }

        /// <summary>The real catalog's saucers with an in-memory, APPROVED copy of the progression config.</summary>
        private SaucerCatalog ApprovedCatalog()
        {
            SaucerCatalog real = Catalog();
            SaucerCatalog copy = UnityEngine.Object.Instantiate(real);
            SaucerProgressionConfig config = UnityEngine.Object.Instantiate(real.Progression);
            config.DebugSetApproved(true, false);
            copy.EditorSetProgression(config);
            _created.Add(copy);
            _created.Add(config);
            return copy;
        }

        [Test]
        public void ShippedAssets_HaveCardsArtAbilities_AndGatesOff()
        {
            SaucerCatalog catalog = Catalog();
            Assert.IsNotNull(catalog.Progression, "progression config wired");
            Assert.IsFalse(catalog.Progression.EconomyApproved, "card economy stays a proposal until approved");
            Assert.IsFalse(catalog.Progression.AbilitiesApproved, "abilities stay concepts until approved");
            var itemCatalog = AssetDatabase.LoadAssetAtPath<MetaItemCatalog>("Assets/_Game/Data/Meta/MetaItemCatalog.asset");
            var abilityIds = new HashSet<string>();
            var icons = new HashSet<Sprite>();
            var arts = new HashSet<Sprite>();
            foreach (SaucerDefinition s in catalog.Saucers)
            {
                Assert.AreEqual("card_" + s.Id, s.CardItemId, s.Id + " card item id");
                Assert.IsTrue(itemCatalog.TryGet(s.CardItemId, out MetaItemDefinition item), s.Id + " card is in the shared MetaItemCatalog");
                Assert.AreEqual(MetaItemKind.Material, item.Kind);
                Assert.IsNotNull(s.CardArt, s.Id + " card art");
                Assert.IsTrue(arts.Add(s.CardArt), s.Id + " card art is its own");
                Assert.AreEqual(3, s.Abilities.Count, s.Id + " three abilities");
                CollectionAssert.AreEqual(new[] { 1, 3, 5 }, s.Abilities.Select(a => a.StarRequired).ToArray(), s.Id + " 1 / 3 / 5 stars");
                foreach (SaucerAbility a in s.Abilities)
                {
                    Assert.IsTrue(abilityIds.Add(a.Id), "unique ability id " + a.Id);
                    Assert.IsNotNull(a.Icon, a.Id + " icon");
                    Assert.IsTrue(icons.Add(a.Icon), a.Id + " icon is its own");
                    Assert.IsFalse(string.IsNullOrWhiteSpace(a.DisplayName) || string.IsNullOrWhiteSpace(a.Description), a.Id + " text");
                    Assert.IsFalse(string.IsNullOrWhiteSpace(a.ProposedValue), a.Id + " proposed value documented");
                }
            }

            Assert.AreEqual(45, abilityIds.Count);
            Assert.AreEqual(15, arts.Count);
        }

        [Test]
        public void CardArtworkV2_IsHighResCartoonArt_WithIllustrations()
        {
            foreach (SaucerDefinition s in Catalog().Saucers)
            {
                string path = AssetDatabase.GetAssetPath(s.CardArt);
                StringAssert.StartsWith("Assets/_Game/Art/UFO/Saucers/Cards/CardArt_", path, s.Id + " card art from the v2 pipeline");
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.AreEqual(1024, imp.maxTextureSize, s.Id + " 1024 master");
                TextureImporterPlatformSettings android = imp.GetPlatformTextureSettings("Android");
                Assert.IsTrue(android.overridden && android.maxTextureSize <= 512, s.Id + " Android capped at 512");
                imp.GetSourceTextureWidthAndHeight(out int srcW, out int srcH); // imported size follows the active (Android) target
                Assert.AreEqual(1024, srcW, s.Id + " source rendered at 1024");
                Assert.AreEqual(1024, srcH, s.Id + " source rendered at 1024");
                StringAssert.StartsWith("Assets/_Game/Art/UFO/Saucers/Illustrations/Ufo_", AssetDatabase.GetAssetPath(s.Icon), s.Id + " transparent illustration as icon");
            }

            Assert.IsNotNull(Shader.Find("Hidden/AlienDefense/SaucerCardToon"), "artwork-only toon shader present (Editor render)");
        }

        [Test]
        public void NotApproved_RefusesUnlockAndUpgrade_SpendsNothing()
        {
            PlayerProfileService profile = Profile();
            var service = new SaucerService(profile, Catalog());
            SaucerDefinition s = Catalog().Get("saucer_005");
            profile.AddItem(s.CardItemId, 500);
            Assert.AreEqual(SaucerActionResult.AcquisitionNotAvailable, service.TryUnlock(s.Id));
            Assert.AreEqual(SaucerActionResult.AcquisitionNotAvailable, service.TryUpgradeStar("saucer_001"));
            Assert.AreEqual(500, service.GetCardCount(s));
            Assert.IsFalse(service.IsOwned(s));
            Assert.IsFalse(service.CanUnlock(s));
        }

        [Test]
        public void Approved_Unlock_SpendsExactlyOnce_AndGrantsOneStar()
        {
            PlayerProfileService profile = Profile();
            SaucerCatalog catalog = ApprovedCatalog();
            var service = new SaucerService(profile, catalog);
            SaucerDefinition s = catalog.Get("saucer_005");
            int need = service.UnlockCardsRequired(s);
            Assert.Greater(need, 0);
            profile.AddItem(s.CardItemId, need - 1);
            Assert.AreEqual(SaucerActionResult.NotEnoughCards, service.TryUnlock(s.Id));
            Assert.AreEqual(need - 1, service.GetCardCount(s), "nothing spent when short");
            profile.AddItem(s.CardItemId, 6);
            Assert.IsTrue(service.CanUnlock(s));
            Assert.AreEqual(SaucerActionResult.Success, service.TryUnlock(s.Id));
            Assert.AreEqual(SaucerActionResult.AlreadyDone, service.TryUnlock(s.Id), "double tap / retry");
            Assert.AreEqual(5, service.GetCardCount(s), "spent exactly the requirement once");
            Assert.IsTrue(service.IsOwned(s));
            Assert.AreEqual(1, service.GetStars(s));
            Assert.AreEqual(SaucerActionResult.Success, service.Equip(s.Id));
        }

        [Test]
        public void Approved_StarUpgrade_ToFive_ThenMax()
        {
            PlayerProfileService profile = Profile();
            SaucerCatalog catalog = ApprovedCatalog();
            var service = new SaucerService(profile, catalog);
            SaucerDefinition scout = catalog.Default;
            Assert.AreEqual(1, service.GetStars(scout), "default saucer starts at 1 star");
            profile.AddItem(scout.CardItemId, 10000);
            int spent = 0;
            for (int star = 1; star < 5; star++)
            {
                int need = service.NextStarCardsRequired(scout);
                Assert.Greater(need, 0);
                Assert.AreEqual(SaucerActionResult.Success, service.TryUpgradeStar(scout.Id));
                spent += need;
                Assert.AreEqual(star + 1, service.GetStars(scout));
            }

            Assert.AreEqual(SaucerActionResult.MaxStars, service.TryUpgradeStar(scout.Id));
            Assert.AreEqual(10000 - spent, service.GetCardCount(scout));
            Assert.AreEqual(5, profile.GetSaucerStars(scout.Id), "persisted in the save record");
            Assert.AreEqual(SaucerActionResult.NotOwned, service.TryUpgradeStar("saucer_015"));
        }

        [Test]
        public void ExistingOwnership_IsKept_AndInvalidStarsAreRepaired()
        {
            var data = new PlayerProfileSaveData();
            data.Saucers = new SaucerSaveData { Owned = new List<string> { "saucer_013" }, EquippedId = "saucer_013", Stars = null };
            SaveValidator.ValidateAndRepair(data);
            Assert.IsNotNull(data.Saucers.Stars);
            data.Saucers.Stars.Add(new SaucerStarSaveData { Id = "saucer_013", Stars = 9 });
            data.Saucers.Stars.Add(new SaucerStarSaveData { Id = " ", Stars = 2 });
            SaveValidator.ValidateAndRepair(data);
            Assert.AreEqual(1, data.Saucers.Stars.Count, "blank ids dropped");
            Assert.AreEqual(5, data.Saucers.Stars[0].Stars, "clamped to 5");
            CollectionAssert.Contains(data.Saucers.Owned, "saucer_013", "owned saucers are never re-locked");
            Assert.AreEqual("saucer_013", data.Saucers.EquippedId);
        }
    }
}
