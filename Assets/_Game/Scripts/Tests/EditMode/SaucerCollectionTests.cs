using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AlienDefense.Meta;
using AlienDefense.Meta.Saucers;
using AlienDefense.Player;
using AlienDefense.Player.Saucers;
using AlienDefense.Save;
using AlienDefense.UI.MainMenu;
using AlienDefense.UI.Saucers;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AlienDefense.Tests.EditMode
{
    /// <summary>Galactic Saucer Collection (menus 51 / 52): catalog (15 unique ids, rarities, icons, hulls, proposals
    /// off), hull prefabs visual-only, ownership / equip rules (default always owned, locked never equips, unlock spends
    /// nothing), SaucerVisual on the gameplay UFO (hides / restores the original hull, glass, canopy, gameplay effects
    /// halved), level + MainMenu wiring.</summary>
    public class SaucerCollectionTests
    {
        private const string CatalogPath = "Assets/_Game/Data/Meta/Saucers/SaucerCatalog.asset";
        private string _dir;
        private readonly List<UnityEngine.Object> _created = new List<UnityEngine.Object>();

        [SetUp]
        public void SetUp() => _dir = Path.Combine(Application.temporaryCachePath, "SaucerTests_" + Guid.NewGuid().ToString("N"));

        [TearDown]
        public void TearDown()
        {
            foreach (UnityEngine.Object o in _created) if (o != null) UnityEngine.Object.DestroyImmediate(o);
            _created.Clear();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private static SaucerCatalog Catalog()
        {
            var c = AssetDatabase.LoadAssetAtPath<SaucerCatalog>(CatalogPath);
            Assert.IsNotNull(c, CatalogPath);
            return c;
        }

        private PlayerProfileService Profile()
        {
            var save = new SaveService(new SaveFileRepository(_dir));
            return new PlayerProfileService(save, save.LoadOrCreateDefault(null, "L1"));
        }

        [Test]
        public void Catalog_Has15UniqueSaucers_WithIconsHullsAndRarities()
        {
            SaucerCatalog c = Catalog();
            Assert.AreEqual(15, c.Count);
            var ids = c.Saucers.Select(s => s.Id).ToArray();
            CollectionAssert.AllItemsAreUnique(ids);
            for (int i = 0; i < 15; i++) Assert.AreEqual("saucer_" + (i + 1).ToString("000"), ids[i]);
            SaucerRarity[] expected =
            {
                SaucerRarity.Common, SaucerRarity.Common, SaucerRarity.Rare, SaucerRarity.Rare, SaucerRarity.Epic, SaucerRarity.Epic, SaucerRarity.Epic,
                SaucerRarity.Epic, SaucerRarity.Legendary, SaucerRarity.Legendary, SaucerRarity.Legendary, SaucerRarity.Mythic, SaucerRarity.Mythic,
                SaucerRarity.Mythic, SaucerRarity.Mythic,
            };
            CollectionAssert.AreEqual(expected, c.Saucers.Select(s => s.Rarity).ToArray());
            foreach (SaucerDefinition s in c.Saucers)
            {
                Assert.IsNotNull(s.Icon, s.Id + " icon (rendered from the model)");
                Assert.IsNotNull(s.HullPrefab, s.Id + " hull prefab");
                Assert.IsFalse(s.AcquisitionApproved, s.Id + ": acquisition stays a proposal until approved");
            }

            Assert.AreEqual("saucer_001", c.Default.Id);
            Assert.IsTrue(c.Default.IsDefault && c.Default.KeepBaseHull, "the default saucer keeps (upgrades) the original UFO");
            Assert.AreEqual(14, c.Saucers.Count(s => !s.KeepBaseHull), "14 new hulls replace the original look");
            var meta = AssetDatabase.LoadAssetAtPath<MetaContentCatalog>("Assets/_Game/Data/Meta/MetaContentCatalog.asset");
            Assert.AreSame(c, meta.Saucers, "wired into MetaContentCatalog");
        }

        [Test]
        public void HullPrefabs_AreVisualOnly_AndDistinct()
        {
            var signatures = new HashSet<string>();
            foreach (SaucerDefinition s in Catalog().Saucers)
            {
                GameObject hull = s.HullPrefab;
                Assert.IsEmpty(hull.GetComponentsInChildren<Collider>(true), s.Id + " colliders");
                Assert.IsEmpty(hull.GetComponentsInChildren<Rigidbody>(true), s.Id + " rigidbodies");
                foreach (MonoBehaviour mb in hull.GetComponentsInChildren<MonoBehaviour>(true))
                    Assert.IsTrue(mb is SaucerPartAnimator, s.Id + " unexpected script " + (mb != null ? mb.GetType().Name : "MISSING"));
                int tris = 0;
                foreach (MeshFilter f in hull.GetComponentsInChildren<MeshFilter>(true))
                {
                    Assert.IsNotNull(f.sharedMesh, s.Id + "/" + f.name + " mesh");
                    tris += f.sharedMesh.triangles.Length / 3;
                }

                foreach (Renderer r in hull.GetComponentsInChildren<Renderer>(true))
                    foreach (Material m in r.sharedMaterials) Assert.IsNotNull(m, s.Id + "/" + r.name + " material");
                Assert.LessOrEqual(tris, 14000, s.Id + " triangle budget");
                foreach (ParticleSystem ps in hull.GetComponentsInChildren<ParticleSystem>(true))
                    Assert.LessOrEqual(ps.main.maxParticles, 24, s.Id + "/" + ps.name + " bounded particles");
                Assert.IsTrue(signatures.Add(tris + ":" + hull.GetComponentsInChildren<MeshFilter>(true).Length), s.Id + " geometry signature duplicates another saucer");
            }
        }

        [Test]
        public void Service_DefaultOwned_LockedNeverEquips_UnlockSpendsNothing()
        {
            PlayerProfileService profile = Profile();
            var service = new SaucerService(profile, Catalog());
            Assert.AreEqual("saucer_001", service.Equipped.Id);
            Assert.AreEqual(1, service.OwnedCount);
            int coins = profile.MetaCurrency, gems = profile.Gems;
            Assert.AreEqual(SaucerActionResult.NotOwned, service.Equip("saucer_015"));
            Assert.AreEqual("saucer_001", service.Equipped.Id, "preview / locked selection never changes the equipment");
            Assert.AreEqual(SaucerActionResult.AcquisitionNotAvailable, service.TryUnlock("saucer_002"));
            Assert.AreEqual(coins, profile.MetaCurrency);
            Assert.AreEqual(gems, profile.Gems);
            Assert.AreEqual(1, service.OwnedCount);
            Assert.AreEqual(SaucerActionResult.UnknownSaucer, service.Equip("saucer_999"));
        }

        [Test]
        public void Service_OwnedSaucer_EquipsAndPersists_UnknownSavedIdFallsBack()
        {
            PlayerProfileService profile = Profile();
            var service = new SaucerService(profile, Catalog());
            Assert.IsTrue(service.DebugGrant("saucer_013"));
            Assert.IsFalse(service.DebugGrant("saucer_013"), "idempotent grant");
            Assert.AreEqual(SaucerActionResult.Success, service.Equip("saucer_013"));
            Assert.AreEqual("saucer_013", profile.EquippedSaucerId);
            Assert.AreEqual(SaucerActionResult.AlreadyDone, service.Equip("saucer_013"));
            Assert.AreEqual(SaucerActionResult.Success, service.Equip("saucer_001"));
            Assert.AreEqual(string.Empty, profile.EquippedSaucerId, "default stored as empty");
            profile.SetEquippedSaucer("saucer_removed");
            Assert.AreEqual("saucer_001", service.Equipped.Id, "unknown id falls back to the default without rewriting the save");
            Assert.AreEqual("saucer_removed", profile.EquippedSaucerId);
        }

        [Test]
        public void GameplayUfo_SaucerVisual_SwapsLook_AndRestores()
        {
            var player = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Player/UFO_Player.prefab"));
            _created.Add(player);
            Transform ufo = player.transform.Find("ufo");
            var visual = ufo.GetComponent<SaucerVisual>();
            Assert.IsNotNull(visual);
            Renderer baseHull = ufo.Find("Low_poly_UFO.obj.cleaner.materialmerger.gles.001").GetComponentInChildren<Renderer>();
            Renderer glass = ufo.Find("UFO_Cockpit/Canopy/CockpitGlass").GetComponent<Renderer>();
            Material defaultGlass = glass.sharedMaterial;
            Vector3 controller = new Vector3(player.GetComponent<CharacterController>().radius, player.GetComponent<CharacterController>().height, 0f);

            SaucerDefinition predator = Catalog().Get("saucer_013");
            visual.Apply(predator, false);
            Assert.IsTrue(baseHull.forceRenderingOff, "original hull hidden (not destroyed)");
            Assert.IsNotNull(visual.HullInstance);
            Assert.AreEqual(SaucerVisual.HullName, visual.HullInstance.name);
            Assert.AreSame(predator.GlassMaterial, glass.sharedMaterial);
            Assert.AreEqual(predator.CanopyScale, ufo.Find("UFO_Cockpit/Canopy").localScale);
            Assert.AreEqual(ufo.gameObject.layer, visual.HullInstance.layer);
            foreach (ParticleSystem ps in visual.HullInstance.GetComponentsInChildren<ParticleSystem>(true))
            {
                ParticleSystem source = predator.HullPrefab.GetComponentsInChildren<ParticleSystem>(true).First(p => p.name == ps.name);
                Assert.LessOrEqual(ps.main.maxParticles, Mathf.Max(2, source.main.maxParticles / 2), "gameplay halves theme particles");
            }

            visual.Apply(Catalog().Default, false);
            Assert.IsFalse(baseHull.forceRenderingOff, "default saucer = original hull back");
            Assert.AreSame(defaultGlass, glass.sharedMaterial);
            Assert.AreEqual(Vector3.one, ufo.Find("UFO_Cockpit/Canopy").localScale);
            Assert.AreEqual(1, ufo.GetComponentsInChildren<SaucerPartAnimator>(true).Length, "only the current saucer's hull exists");
            Assert.AreEqual(controller, new Vector3(player.GetComponent<CharacterController>().radius, player.GetComponent<CharacterController>().height, 0f), "collision untouched");
            Assert.AreEqual(1, player.GetComponentsInChildren<PlayerController>(true).Length, "no duplicate player controller");
        }

        [Test]
        public void Levels_And_MainMenu_AreWired()
        {
            foreach (string level in new[] { "Level_01", "Level_02", "Level_03", "Level_04", "Level_05" })
            {
                string path = "Assets/_Game/Scenes/Levels/" + level + ".unity";
                Scene scene = SceneManager.GetSceneByPath(path);
                bool opened = !scene.isLoaded;
                if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                try
                {
                    PlayerController player = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PlayerController>(true)).Single();
                    Assert.IsNotNull(player.GetComponentInChildren<SaucerVisual>(true), level + " SaucerVisual");
                }
                finally
                {
                    if (opened) EditorSceneManager.CloseScene(scene, true);
                }
            }

            const string menu = "Assets/_Game/Scenes/Menu/MainMenu.unity";
            Scene main = SceneManager.GetSceneByPath(menu);
            bool openedMenu = !main.isLoaded;
            if (openedMenu) main = EditorSceneManager.OpenScene(menu, OpenSceneMode.Additive);
            try
            {
                MenuShellPresenter shell = main.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MenuShellPresenter>(true)).Single();
                var hangar = new SerializedObject(shell).FindProperty("_saucerHangar").objectReferenceValue as SaucerHangarPresenter;
                Assert.IsNotNull(hangar, "MenuShell knows the Hangar (Android back)");
                var so = new SerializedObject(hangar);
                Assert.IsNotNull(so.FindProperty("_view").objectReferenceValue);
                Assert.IsNotNull(so.FindProperty("_ufoPreview").objectReferenceValue, "shared preview (one camera)");
                Assert.IsNotNull(so.FindProperty("_opener").objectReferenceValue, "Inventory Saucers card opens it");
                Assert.IsNotNull(main.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<SaucerVisual>(true)).FirstOrDefault(), "Profile preview UFO has SaucerVisual");
            }
            finally
            {
                if (openedMenu) EditorSceneManager.CloseScene(main, true);
            }
        }
    }
}
