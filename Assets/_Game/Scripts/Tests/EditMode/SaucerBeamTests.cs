using System.Collections.Generic;
using System.Linq;
using AlienDefense.Meta.Saucers;
using AlienDefense.Player;
using AlienDefense.Player.Saucers;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.Tests.EditMode
{
    /// <summary>Saucer tractor beams (menu 54): one profile per saucer, Galactic Scout keeps the authored green beam,
    /// rarity layers (Epic theme particles, Legendary seal, Mythic double seal), theme particles bounded for mobile,
    /// ApplyProfile visual only (capture radius + shared materials untouched, layers removed on reset), Hangar preview
    /// mounted hidden on the menu UFO and cleaned up on Hide.</summary>
    public class SaucerBeamTests
    {
        private const string CatalogPath = "Assets/_Game/Data/Meta/Saucers/SaucerCatalog.asset";
        private const string PlayerPrefab = "Assets/_Game/Prefabs/Player/UFO_Player.prefab";
        private const string ProfilePrefab = "Assets/_Game/Prefabs/UI/Profile/UFO_ProfilePreview.prefab";
        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in _created) if (o != null) Object.DestroyImmediate(o);
            _created.Clear();
        }

        private static SaucerDefinition[] Saucers()
        {
            var c = AssetDatabase.LoadAssetAtPath<SaucerCatalog>(CatalogPath);
            Assert.IsNotNull(c, CatalogPath);
            return c.Saucers.ToArray();
        }

        [Test]
        public void DefaultSaucer_KeepsAuthoredGreenBeam_OthersHaveOwnProfiles()
        {
            SaucerDefinition[] all = Saucers();
            Assert.AreEqual(15, all.Length);
            foreach (SaucerDefinition s in all)
            {
                Assert.IsNotNull(s.Beam, s.Id);
                if (s.IsDefault)
                {
                    Assert.IsFalse(s.Beam.Enabled, "Galactic Scout must keep the authored green beam");
                    Color d = s.Beam.DisplayColor;
                    Assert.Greater(d.g, d.r + 0.3f, "default display colour is green");
                }
                else
                {
                    Assert.IsTrue(s.Beam.Enabled, s.Id + " has its own beam");
                }
            }
        }

        [Test]
        public void BeamColours_AreDistinctBetweenSaucers()
        {
            SaucerDefinition[] all = Saucers();
            for (int i = 0; i < all.Length; i++)
            for (int j = i + 1; j < all.Length; j++)
            {
                Color a = all[i].Beam.DisplayColor, b = all[j].Beam.DisplayColor;
                float diff = Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b);
                bool layersDiffer = all[i].Beam.ThemeFx != all[j].Beam.ThemeFx || all[i].Beam.Seal != all[j].Beam.Seal;
                Assert.IsTrue(diff > 0.12f || layersDiffer, all[i].Id + " vs " + all[j].Id + " beams look the same");
            }
        }

        [Test]
        public void RarityLayers_AreTiered()
        {
            foreach (SaucerDefinition s in Saucers())
            {
                if (!s.Beam.Enabled) continue;
                if (s.Rarity >= SaucerRarity.Epic) Assert.IsNotNull(s.Beam.ThemeFx, s.Id + " (Epic+) theme particles");
                if (s.Rarity >= SaucerRarity.Legendary) Assert.IsNotNull(s.Beam.Seal, s.Id + " (Legendary+) ground seal");
                if (s.Rarity == SaucerRarity.Mythic) Assert.IsNotNull(s.Beam.SealInner, s.Id + " (Mythic) second seal");
                if (s.Rarity < SaucerRarity.Legendary) Assert.IsNull(s.Beam.Seal, s.Id + " seal is Legendary+ only");
            }
        }

        [Test]
        public void ThemeFx_IsBoundedForMobile()
        {
            foreach (SaucerDefinition s in Saucers())
            {
                if (s.Beam.ThemeFx == null) continue;
                Assert.IsEmpty(s.Beam.ThemeFx.GetComponentsInChildren<Light>(true), s.Id + " no lights");
                Assert.IsEmpty(s.Beam.ThemeFx.GetComponentsInChildren<Collider>(true), s.Id + " no colliders");
                int total = 0;
                foreach (ParticleSystem ps in s.Beam.ThemeFx.GetComponentsInChildren<ParticleSystem>(true))
                {
                    total += ps.main.maxParticles;
                    Assert.IsFalse(ps.collision.enabled, s.Id + " no particle collision");
                    Assert.AreEqual(ParticleSystemSimulationSpace.Local, ps.main.simulationSpace, s.Id + " local space");
                }

                Assert.LessOrEqual(total, 48, s.Id + " theme particle budget");
            }
        }

        [Test]
        public void ApplyProfile_IsVisualOnly_AndResetRemovesLayers()
        {
            var player = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab));
            _created.Add(player);
            var visual = player.GetComponentInChildren<UFOTractorBeamVisual>(true);
            var controller = player.GetComponentInChildren<UFOTractorBeamController>(true);
            Assert.IsNotNull(visual);
            Assert.IsNotNull(controller);

            SaucerDefinition mythic = Saucers().First(s => s.Rarity == SaucerRarity.Mythic);
            float radius = controller.AttractionRadius;
            var shared = visual.GetComponentsInChildren<Renderer>(true).Where(r => r.sharedMaterial != null)
                .ToDictionary(r => r, r => r.sharedMaterial.HasProperty("_BeamColor") ? r.sharedMaterial.GetColor("_BeamColor") : Color.clear);

            visual.ApplyProfile(mythic.Beam);
            Assert.AreEqual(radius, controller.AttractionRadius, "capture radius untouched");
            foreach (KeyValuePair<Renderer, Color> kv in shared)
            {
                if (kv.Key.sharedMaterial.HasProperty("_BeamColor"))
                    Assert.AreEqual(kv.Value, kv.Key.sharedMaterial.GetColor("_BeamColor"), "shared beam material untouched");
            }

            Assert.IsNotNull(FindDeep(visual.transform, "BeamThemeFx"), "theme fx instantiated");
            Assert.IsNotNull(FindDeep(player.transform, "BeamSeal"), "seal created");
            Assert.IsNotNull(FindDeep(player.transform, "BeamSealInner"), "inner seal created");

            visual.ApplyProfile(null);
            Assert.IsNull(FindDeep(player.transform, "BeamThemeFx"), "theme fx removed");
            Assert.IsNull(FindDeep(player.transform, "BeamSeal"), "seal removed");
            Assert.AreEqual(radius, controller.AttractionRadius);
        }

        [Test]
        public void HangarPreview_IsMountedHidden_AndHideCleansUp()
        {
            var preview = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ProfilePrefab));
            _created.Add(preview);
            var beam = preview.GetComponentInChildren<SaucerBeamPreview>(true);
            Assert.IsNotNull(beam, "menu 54 mounts SaucerBeamPreview on UFO_ProfilePreview");
            Assert.IsFalse(beam.IsShown, "hidden by default");

            SaucerDefinition mythic = Saucers().First(s => s.Rarity == SaucerRarity.Mythic);
            beam.Show(mythic.Beam);
            Assert.IsTrue(beam.IsShown);
            Assert.IsNotNull(beam.ThemeFxInstance);
            Assert.AreEqual(4, beam.GroundLayers.Count, "Mythic: aura + rim + two seals on the preview ring");
            Assert.IsNotNull(beam.RingFxInstance, "Mythic ring-edge particles");

            beam.Show(Saucers().First(s => s.IsDefault).Beam);
            Assert.IsTrue(beam.IsShown);
            Assert.IsNull(beam.ThemeFxInstance, "default beam has no extra layers");
            Assert.AreEqual(0, beam.GroundLayers.Count);
            Assert.IsNull(beam.RingFxInstance);

            beam.Hide();
            Assert.IsFalse(beam.IsShown);
            Assert.IsNull(beam.ThemeFxInstance);
        }

        [Test]
        public void GroundRing_EachSaucerOwnColour_ScoutKeepsGreen()
        {
            SaucerDefinition[] all = Saucers().Where(s => s.Beam.Enabled).ToArray();
            var scoutGreen = new Color(0.45f, 1f, 0.55f);
            foreach (SaucerDefinition s in all)
            {
                Color c = s.Beam.Ring;
                float fromGreen = Mathf.Abs(c.r - scoutGreen.r) + Mathf.Abs(c.g - scoutGreen.g) + Mathf.Abs(c.b - scoutGreen.b);
                Assert.Greater(fromGreen, 0.3f, s.Id + " ring must not reuse the Galactic Scout identity green");
                Assert.Greater(c.a, 0.5f, s.Id + " ring visible");
            }

            for (int i = 0; i < all.Length; i++)
            for (int j = i + 1; j < all.Length; j++)
            {
                Color a = all[i].Beam.Ring, b = all[j].Beam.Ring;
                float diff = Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b)
                    + Mathf.Abs(all[i].Beam.Ripple.r - all[j].Beam.Ripple.r) + Mathf.Abs(all[i].Beam.Ripple.g - all[j].Beam.Ripple.g)
                    + Mathf.Abs(all[i].Beam.Ripple.b - all[j].Beam.Ripple.b);
                bool tierDiffers = all[i].Rarity != all[j].Rarity;
                Assert.IsTrue(diff > 0.12f || tierDiffers, all[i].Id + " vs " + all[j].Id + " rings look the same");
            }
        }

        [Test]
        public void GroundRingLayers_EscalateWithRarity()
        {
            float lastSpeed = 0f;
            foreach (SaucerDefinition s in Saucers().Where(s => s.Beam.Enabled).OrderBy(s => s.Rarity))
            {
                SaucerBeamProfile b = s.Beam;
                Assert.AreEqual(s.Rarity >= SaucerRarity.Rare, b.Rim != null, s.Id + " rim is Rare+");
                Assert.AreEqual(s.Rarity >= SaucerRarity.Epic, b.Aura != null, s.Id + " aura is Epic+");
                Assert.AreEqual(s.Rarity >= SaucerRarity.Legendary, b.RingFx != null, s.Id + " ring particles are Legendary+");
                Assert.GreaterOrEqual(b.RippleSpeed, lastSpeed, s.Id + " ripple never slower than a lower tier");
                lastSpeed = b.RippleSpeed;
                if (b.RingFx == null) continue;

                ParticleSystem[] systems = b.RingFx.GetComponentsInChildren<ParticleSystem>(true);
                Assert.AreEqual(s.Rarity == SaucerRarity.Mythic ? 2 : 1, systems.Length, s.Id + " ring particle layers");
                Assert.IsEmpty(b.RingFx.GetComponentsInChildren<Light>(true), s.Id + " no lights");
                Assert.IsEmpty(b.RingFx.GetComponentsInChildren<Collider>(true), s.Id + " no colliders");
                Assert.LessOrEqual(systems.Sum(ps => ps.main.maxParticles), 24, s.Id + " ring particle budget");
                foreach (ParticleSystem ps in systems)
                {
                    Assert.AreEqual(ParticleSystemSimulationSpace.Local, ps.main.simulationSpace);
                    Assert.AreEqual(0f, ps.shape.radiusThickness, s.Id + " emits on the ring edge");
                }
            }
        }

        /// <summary>Level scenes use BeamGroundRing (empty root) / RingDisc + RingRipple, not the prefab's ground
        /// glow. Before this check the ring stayed identity-green for every saucer and the seals never appeared.</summary>
        [Test]
        public void LevelSceneRing_IsTintedAndLayered_ThenReset()
        {
            UnityEngine.SceneManagement.Scene scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(
                "Assets/_Game/Scenes/Levels/Level_03.unity", UnityEditor.SceneManagement.OpenSceneMode.Additive);
            try
            {
                UFOTractorBeamVisual visual = scene.GetRootGameObjects()
                    .SelectMany(g => g.GetComponentsInChildren<UFOTractorBeamVisual>(true)).FirstOrDefault();
                Assert.IsNotNull(visual, "Level_03 tractor beam");
                Renderer disc = visual.GroundRingDisc;
                Assert.IsNotNull(disc, "ring disc found");
                Color authored = disc.sharedMaterial.GetColor("_BaseColor");

                SaucerDefinition scout = Saucers().First(s => s.IsDefault);
                visual.ApplyProfile(scout.Beam);
                Assert.IsFalse(disc.HasPropertyBlock(), "Galactic Scout keeps the authored green ring");
                Assert.AreEqual(0, visual.GroundLayers.Count);

                SaucerDefinition mythic = Saucers().First(s => s.Rarity == SaucerRarity.Mythic);
                visual.ApplyProfile(mythic.Beam);
                var block = new MaterialPropertyBlock();
                disc.GetPropertyBlock(block);
                Assert.AreEqual(mythic.Beam.Ring, block.GetColor("_BaseColor"), "ring tinted with the saucer colour");
                Assert.AreEqual(authored, disc.sharedMaterial.GetColor("_BaseColor"), "shared ring material untouched");
                foreach (string layer in new[] { "BeamRingAura", "BeamRingRim", "BeamSeal", "BeamSealInner" })
                {
                    Transform t = FindDeep(disc.transform, layer);
                    Assert.IsNotNull(t, layer + " lies on the ring disc");
                    Assert.IsNotNull(t.GetComponent<BeamGroundLayer>());
                }

                Assert.IsNotNull(visual.RingFxInstance, "ring-edge particles");

                visual.ApplyProfile(null);
                Assert.IsFalse(disc.HasPropertyBlock(), "reset restores the authored ring");
                Assert.AreEqual(0, visual.GroundLayers.Count);
                Assert.IsNull(FindDeep(disc.transform, "BeamSeal"));
                Assert.IsNull(visual.RingFxInstance);
            }
            finally
            {
                UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true); // never saved
            }
        }

        private static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++)
            {
                Transform f = FindDeep(t.GetChild(i), name);
                if (f != null) return f;
            }

            return null;
        }
    }
}
