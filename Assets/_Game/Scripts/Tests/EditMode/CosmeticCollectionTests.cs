using System.Collections.Generic;
using System.IO;
using AlienDefense.Online.Social;
using AlienDefense.Save;
using AlienDefense.UI.Social;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AlienDefense.Tests.EditMode
{
    /// <summary>Galactic Commanders Collection v2 (owner-supplied art + shop): catalog shape and exact prices, slot -> file mapping, legacy
    /// frame ids, frame alpha, unique premium animation profiles, the atomic device-wallet purchase and the popup wiring.</summary>
    public class CosmeticCollectionTests
    {
        private const string LibraryPath = "Assets/_Game/Data/Social/CosmeticArt.asset";
        private const string FxPath = "Assets/_Game/Data/Social/CosmeticFx.asset";
        private const string AvatarDir = "Assets/_Game/Art/Avatar";
        private const string FrameDir = "Assets/_Game/Art/Frames";
        private const string ScenePath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        private static readonly string[] LegacyFrames = { "f_basic", "f_bronze", "f_silver", "f_alliance", "f_gold", "f_giver", "f_champion", "f_nebula" };
        private static readonly int[] AvatarPrices = { 0, 0, 0, 0, 0, 500, 900, 1500, 2300, 3500, 60, 90, 130, 180, 250, 340, 460, 620, 820, 1100 };
        private static readonly int[] FramePrices = { 0, 0, 0, 0, 0, 400, 750, 1200, 1800, 2800, 50, 75, 110, 150, 210, 290, 390, 530, 700, 950 };
        private string _dir;

        [SetUp]
        public void SetUp() => _dir = Path.Combine(Application.temporaryCachePath, "CosmeticShopTests_" + System.Guid.NewGuid().ToString("N"));

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private static List<CosmeticDefinition> Of(CosmeticKind kind)
        {
            var list = new List<CosmeticDefinition>();
            CosmeticCatalog.Of(kind, list);
            return list;
        }

        [Test]
        public void Catalog_Has20And20_InSlotOrder_WithExactCurrencyAndPrices()
        {
            foreach (CosmeticKind kind in new[] { CosmeticKind.Avatar, CosmeticKind.Frame })
            {
                List<CosmeticDefinition> list = Of(kind);
                Assert.AreEqual(20, list.Count, kind.ToString());
                int[] prices = kind == CosmeticKind.Avatar ? AvatarPrices : FramePrices;
                var counts = new int[5];
                for (int i = 0; i < 20; i++)
                {
                    CosmeticDefinition d = list[i];
                    Assert.AreEqual(i + 1, d.Slot, d.Id);
                    Assert.AreEqual(prices[i], d.Price, d.Id + " price");
                    CosmeticCurrency expected = i < 5 ? CosmeticCurrency.Free : i < 10 ? CosmeticCurrency.Coin : CosmeticCurrency.Diamond;
                    Assert.AreEqual(expected, d.Currency, d.Id + " currency");
                    Assert.AreEqual(i < 5, d.IsDefault, d.Id + " free = owned by everyone");
                    Assert.AreEqual(i >= 10, d.IsAnimated, d.Id + " animated");
                    Assert.IsFalse(string.IsNullOrEmpty(d.Lore), d.Id + " description");
                    counts[(int)d.Rarity]++;
                }

                CollectionAssert.AreEqual(new[] { 5, 5, 5, 3, 2 }, counts, kind + " rarity");
            }

            foreach (string legacy in LegacyFrames) Assert.IsNotNull(CosmeticCatalog.Find(legacy), legacy + " keeps its id");
            Assert.AreEqual(2, CosmeticCatalog.Find(CosmeticCatalog.DefaultFrame).Slot, "default frame = Platinum");
            Assert.AreEqual(1, CosmeticCatalog.Find(CosmeticCatalog.DefaultAvatar).Slot, "default avatar = Green Alien");
        }

        [Test]
        public void AvatarIds_MapToTheLegacyInteger()
        {
            for (int i = 0; i < 20; i++) Assert.AreEqual(i, CosmeticCatalog.AvatarIndex(CosmeticCatalog.AvatarIdOf(i)));
            Assert.AreEqual(CosmeticCatalog.DefaultAvatar, CosmeticCatalog.AvatarIdOf(15000));
        }

        [Test]
        public void ArtLibrary_UsesTheSuppliedFileOfEachSlot()
        {
            var lib = AssetDatabase.LoadAssetAtPath<CosmeticArtLibrary>(LibraryPath);
            Assert.IsNotNull(lib);
            Assert.AreEqual(3, lib.FrameGeometry);
            foreach (CosmeticDefinition d in Of(CosmeticKind.Avatar))
            {
                Assert.AreEqual(AvatarDir + "/" + d.Slot.ToString("00") + ".png", AssetDatabase.GetAssetPath(lib.Avatar(d.Id)), d.Id);
            }

            foreach (CosmeticDefinition d in Of(CosmeticKind.Frame))
            {
                string path = AssetDatabase.GetAssetPath(lib.Frame(d.Id));
                StringAssert.StartsWith(FrameDir + "/" + d.Slot.ToString("00") + "_", path, d.Id);
            }
        }

        [Test]
        public void EverySuppliedFrame_IsTransparentInsideAndOutside_AndOpaqueOnTheRing()
        {
            string[] files = Directory.GetFiles(FrameDir, "*.png");
            Assert.AreEqual(20, files.Length);
            foreach (string file in files)
            {
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                t.LoadImage(File.ReadAllBytes(file));
                string n = Path.GetFileName(file);
                Assert.AreEqual(t.width, t.height, n);
                foreach (Vector2 uv in new[] { new Vector2(0.5f, 0.5f), new Vector2(0.3f, 0.5f), new Vector2(0.7f, 0.5f), new Vector2(0.5f, 0.3f), new Vector2(0.5f, 0.62f) })
                {
                    Assert.Less(t.GetPixelBilinear(uv.x, uv.y).a, 0.05f, n + " opening " + uv);
                }

                Assert.Less(t.GetPixel(1, 1).a, 0.05f, n + " outside corner");
                Assert.Greater(t.GetPixelBilinear(0.5f, 0.11f).a, 0.9f, n + " bottom ring");
                Object.DestroyImmediate(t);
            }
        }

        [Test]
        public void EveryPremiumSlot_HasItsOwnUniqueAnimationProfile()
        {
            var fx = AssetDatabase.LoadAssetAtPath<CosmeticFxLibrary>(FxPath);
            Assert.IsNotNull(fx);
            var signatures = new HashSet<string>();
            foreach (CosmeticKind kind in new[] { CosmeticKind.Avatar, CosmeticKind.Frame })
            {
                foreach (CosmeticDefinition d in Of(kind))
                {
                    CosmeticFxProfile p = fx.Find(d.Id);
                    if (!d.IsAnimated)
                    {
                        Assert.IsNull(p, d.Id + " slots 1-10 are static");
                        continue;
                    }

                    Assert.IsNotNull(p, d.Id);
                    Assert.GreaterOrEqual(p.Layers.Count, d.Rarity == CosmeticRarity.Mythic ? 6 : d.Rarity == CosmeticRarity.Legendary ? 4 : 3, d.Id + " layers for its rarity");
                    var sig = new System.Text.StringBuilder();
                    foreach (CosmeticFxLayer l in p.Layers) sig.Append(l.Kind).Append(l.Sprite).Append(ColorUtility.ToHtmlStringRGB(l.ColorA)).Append('|');
                    Assert.IsTrue(signatures.Add(sig.ToString()), d.Id + " must not reuse another item's animation");
                }
            }

            foreach (string r in new[] { "reveal_rare", "reveal_epic", "reveal_legendary", "reveal_mythic" }) Assert.IsNotNull(fx.Find(r), r);
        }

        [Test]
        public void FxPlayer_PlaysPremiumOnly_AndReducedMotionOrStaticTierShowsStaticArt()
        {
            var fx = AssetDatabase.LoadAssetAtPath<CosmeticFxLibrary>(FxPath);
            var go = new GameObject("FxTest", typeof(RectTransform));
            try
            {
                var root = (RectTransform)go.transform;
                var portrait = new GameObject("P", typeof(RectTransform)).AddComponent<UnityEngine.UI.Image>();
                var frame = new GameObject("F", typeof(RectTransform)).AddComponent<UnityEngine.UI.Image>();
                portrait.transform.SetParent(root, false);
                frame.transform.SetParent(root, false);
                var player = go.AddComponent<CosmeticFxPlayer>();
                player.Configure(fx, root, portrait, frame, CosmeticFxPlayer.Tier.Full);
                player.Play("a_006", "f_frost");
                Assert.IsFalse(player.IsPlaying, "slots 1-10 are static");
                player.Play("a_020", "f_celestial");
                Assert.IsTrue(player.IsPlaying, "mythic pair animates");
                player.SetReducedMotion(true);
                Assert.IsFalse(player.IsPlaying, "Settings > Reduced Motion = static");
                player.SetReducedMotion(false);
                Assert.IsTrue(player.IsPlaying);
                player.SetTier(CosmeticFxPlayer.Tier.Static);
                Assert.IsFalse(player.IsPlaying, "static tier (dense lists) never animates");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        private PlayerProfileService NewProfile(out SaveService save)
        {
            save = new SaveService(new SaveFileRepository(_dir));
            return new PlayerProfileService(save, save.LoadOrCreateDefault(null, "level_01"));
        }

        [Test]
        public void DeviceWalletPurchase_IsAtomic_NeverChargesTwice_AndRejectsShortFunds()
        {
            PlayerProfileService p = NewProfile(out SaveService save);
            p.AddMetaCurrency(1000);
            p.AddGems(100);
            int coins = p.MetaCurrency, gems = p.Gems;
            Assert.AreEqual(PlayerProfileService.CosmeticPurchaseOutcome.Purchased, p.TryPurchaseCosmetic("a_006", false, 500));
            Assert.AreEqual(coins - 500, p.MetaCurrency, "exact coin debit");
            Assert.IsTrue(p.OwnsCosmetic("a_006"));
            Assert.AreEqual(PlayerProfileService.CosmeticPurchaseOutcome.AlreadyOwned, p.TryPurchaseCosmetic("a_006", false, 500));
            Assert.AreEqual(coins - 500, p.MetaCurrency, "never charged again");
            Assert.AreEqual(PlayerProfileService.CosmeticPurchaseOutcome.InsufficientFunds, p.TryPurchaseCosmetic("a_020", true, gems + 1));
            Assert.AreEqual(gems, p.Gems, "no debit when short");
            Assert.IsFalse(p.OwnsCosmetic("a_020"));
            Assert.AreEqual(PlayerProfileService.CosmeticPurchaseOutcome.Invalid, p.TryPurchaseCosmetic("a_011", true, 0));
            Assert.AreEqual(PlayerProfileService.CosmeticPurchaseOutcome.Purchased, p.TryPurchaseCosmetic("f_phantom", true, 50));
            Assert.AreEqual(gems - 50, p.Gems, "exact diamond debit");

            // debit + ownership were persisted together: a fresh load sees both
            var reloaded = new PlayerProfileService(save, save.LoadOrCreateDefault(null, "level_01"));
            Assert.IsTrue(reloaded.OwnsCosmetic("a_006") && reloaded.OwnsCosmetic("f_phantom"));
            Assert.AreEqual(coins - 500, reloaded.MetaCurrency);
            Assert.AreEqual(gems - 50, reloaded.Gems);
        }

        [Test]
        public void EditProfilePopup_IsWiredInMainMenu()
        {
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = false;
            if (!scene.isLoaded)
            {
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                opened = true;
            }

            try
            {
                EditProfileView view = null;
                SocialMenuPresenter social = null;
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    view = view != null ? view : root.GetComponentInChildren<EditProfileView>(true);
                    social = social != null ? social : root.GetComponentInChildren<SocialMenuPresenter>(true);
                }

                Assert.IsNotNull(view);
                Assert.IsNotNull(social);
                Assert.AreSame(view, new SerializedObject(social).FindProperty("_editProfile").objectReferenceValue);
                var v = new SerializedObject(view);
                foreach (string field in new[] { "_root", "_close", "_preview", "_name", "_rarity", "_requirement", "_counter", "_scroll", "_content", "_tileTemplate", "_action",
                             "_actionLabel", "_actionIcon", "_coinIcon", "_gemIcon", "_confirmRoot", "_confirmOk", "_confirmCancel", "_confirmPrice", "_revealRoot", "_revealFx" })
                {
                    Assert.IsNotNull(v.FindProperty(field).objectReferenceValue, field);
                }

                // grid chrome (user reference 2026-11-27): rounded portraits via shader, corner-bracket selection, padlock, squarer price bar
                var template = (CosmeticTileView)v.FindProperty("_tileTemplate").objectReferenceValue;
                var portraitImg = template.transform.Find("Display/Portrait").GetComponent<UnityEngine.UI.Image>();
                Assert.AreEqual("AlienDefense/UI/RoundedImage", portraitImg.material.shader.name, "rounded portrait corners (art untouched)");
                // Profile V2.1 (user mockup 2026-12-03): selection is a full cyan ring, equipped a gold ring (was corner brackets)
                StringAssert.EndsWith("T_Prof_TileRing.png", AssetDatabase.GetAssetPath(template.transform.Find("Selected").GetComponent<UnityEngine.UI.Image>().sprite));
                StringAssert.EndsWith("T_Cos_Lock.png", AssetDatabase.GetAssetPath(template.transform.Find("Locked/LockIcon").GetComponent<UnityEngine.UI.Image>().sprite));
                Assert.GreaterOrEqual(new SerializedObject(template.transform.Find("Display").GetComponent<CosmeticAvatarView>()).FindProperty("_soloPortraitFraction").floatValue,
                    0.9f, "Avatar-tab portraits almost fill the tile");
                Assert.IsNull(template.transform.Find("Animated"), "no ANIMATED badge on the tiles (user request)");
                StringAssert.EndsWith("T_Cos_PriceBar.png", AssetDatabase.GetAssetPath(template.transform.Find("Price").GetComponent<UnityEngine.UI.Image>().sprite));

                var preview = v.FindProperty("_preview").objectReferenceValue as CosmeticAvatarView;
                Assert.IsNotNull(new SerializedObject(preview).FindProperty("_fx").objectReferenceValue, "the preview animates");

                // main-menu HUD avatar: animated like the profile card and kept inside the old 104 px slot (no overlap with the level plate)
                var hud = new SerializedObject(social).FindProperty("_menuCosmetic").objectReferenceValue as CosmeticAvatarView;
                Assert.IsNotNull(hud, "HUD avatar wired");
                Assert.IsNotNull(new SerializedObject(hud).FindProperty("_fx").objectReferenceValue, "the HUD avatar animates");
                var hudRect = (RectTransform)hud.transform;
                var levelPlate = (RectTransform)hud.transform.parent.Find("LevelPlate");
                Assert.LessOrEqual(hudRect.anchoredPosition.x + hudRect.sizeDelta.x * 0.5f, levelPlate.anchoredPosition.x - 2f, "HUD frame stays left of the level plate");
                Assert.GreaterOrEqual(hudRect.anchoredPosition.x - hudRect.sizeDelta.x * 0.5f, -3f, "HUD frame stays (almost) inside the safe area");
                Assert.GreaterOrEqual(hudRect.sizeDelta.x, 130f, "HUD avatar enlarged (user request)");
                Transform dot = hud.transform.parent.Find("AvatarImage/AuthStatusDot");
                Assert.IsTrue(dot == null || !dot.gameObject.activeSelf, "no blue sign-in dot on the HUD avatar");

                // profile card: the frame fits inside its avatar box instead of spilling over the panel behind it
                AlienDefense.UI.Profile.ProfilePresenter profile = null;
                foreach (GameObject root in scene.GetRootGameObjects()) profile = profile != null ? profile : root.GetComponentInChildren<AlienDefense.UI.Profile.ProfilePresenter>(true);
                var card = new SerializedObject(profile).FindProperty("_cardCosmetic").objectReferenceValue as CosmeticAvatarView;
                Assert.IsNotNull(card);
                var box = (RectTransform)card.transform.parent;
                float overflow = (((RectTransform)card.transform).sizeDelta.x - box.rect.width) * 0.5f;
                Assert.Less(overflow, 20f, "profile frame may grow a little past its box but stays inside the card panel (column inset 28 px)");
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
