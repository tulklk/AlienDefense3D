using System.Collections.Generic;
using System.Linq;
using AlienDefense.Meta.Saucers;
using AlienDefense.UI;
using AlienDefense.Vfx;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.Tests.EditMode
{
    /// <summary>Menu 56: per-saucer takeoff look + movement joystick skin. Galactic Scout keeps the authored green
    /// takeoff and joystick; the others get their own colours and rarity layers. Both are visual only: the takeoff
    /// recolour goes through MPBs / this scene's particle modules and resets cleanly, the joystick skin never adds a
    /// raycast target and keeps the knob on top.</summary>
    public class SaucerTakeoffJoystickTests
    {
        private const string CatalogPath = "Assets/_Game/Data/Meta/Saucers/SaucerCatalog.asset";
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
        public void DefaultSaucer_KeepsAuthoredTakeoffAndJoystick_OthersHaveOwn()
        {
            var bases = new HashSet<Sprite>();
            var handles = new HashSet<Sprite>();
            foreach (SaucerDefinition s in Saucers())
            {
                Assert.IsNotNull(s.Joystick, s.Id);
                if (s.IsDefault)
                {
                    Assert.IsFalse(s.Joystick.Enabled, "Galactic Scout keeps the authored joystick");
                    Assert.IsNull(s.Beam.TakeoffFx, "Galactic Scout keeps the authored takeoff");
                    continue;
                }

                Assert.IsTrue(s.Joystick.Enabled, s.Id);
                Assert.IsNotNull(s.Joystick.Base, s.Id + " base");
                Assert.IsNotNull(s.Joystick.Handle, s.Id + " knob");
                Assert.AreEqual(s.Icon, s.Joystick.Emblem, s.Id + " the knob shows the saucer's icon");
                Assert.IsTrue(bases.Add(s.Joystick.Base), s.Id + " own base sprite");
                Assert.IsTrue(handles.Add(s.Joystick.Handle), s.Id + " own knob sprite");
            }
        }

        [Test]
        public void JoystickLayers_EscalateWithRarity()
        {
            foreach (SaucerDefinition s in Saucers().Where(x => x.Joystick.Enabled))
            {
                SaucerJoystickSkin j = s.Joystick;
                Assert.AreEqual(s.Rarity >= SaucerRarity.Rare, j.Ring != null, s.Id + " ring is Rare+");
                Assert.AreEqual(s.Rarity >= SaucerRarity.Epic, j.Halo != null, s.Id + " halo is Epic+");
                Assert.AreEqual(s.Rarity >= SaucerRarity.Legendary, j.Runes != null, s.Id + " runes are Legendary+");
                Assert.AreEqual(s.Rarity == SaucerRarity.Mythic ? 3 : s.Rarity == SaucerRarity.Legendary ? 2 : 0, j.Orbiters, s.Id + " orbiting sparks");
                Assert.AreEqual(s.Rarity == SaucerRarity.Mythic, j.Sweep != null, s.Id + " knob sweep is Mythic");
            }
        }

        [Test]
        public void TakeoffFx_EscalatesWithRarity_AndIsBoundedForMobile()
        {
            int last = 0;
            foreach (SaucerDefinition s in Saucers().Where(x => x.Beam.Enabled).OrderBy(x => x.Rarity))
            {
                GameObject fx = s.Beam.TakeoffFx;
                if (s.Rarity == SaucerRarity.Common)
                {
                    Assert.IsNull(fx, s.Id + " Common = recolour only");
                    continue;
                }

                Assert.IsNotNull(fx, s.Id);
                ParticleSystem[] systems = fx.GetComponentsInChildren<ParticleSystem>(true);
                Assert.GreaterOrEqual(systems.Length, last, s.Id + " never fewer layers than a lower tier");
                last = systems.Length;
                Assert.IsEmpty(fx.GetComponentsInChildren<Light>(true), s.Id + " no lights");
                Assert.IsEmpty(fx.GetComponentsInChildren<Collider>(true), s.Id + " no colliders");
                Assert.LessOrEqual(systems.Sum(p => p.main.maxParticles), 80, s.Id + " takeoff particle budget");
                foreach (ParticleSystem p in systems)
                {
                    Assert.IsFalse(p.main.playOnAwake, s.Id + "/" + p.name + " waits for the intro");
                    Assert.IsFalse(p.main.loop, s.Id + "/" + p.name + " one-shot");
                }

                if (s.Rarity >= SaucerRarity.Legendary) Assert.IsTrue(systems.Any(p => p.name == "Startup_Seal"), s.Id + " pad seal");
                if (s.Rarity == SaucerRarity.Mythic) Assert.IsTrue(systems.Any(p => p.name == "LiftPillar"), s.Id + " light pillar");
            }
        }

        [Test]
        public void JoystickSkinView_AddsNoRaycastTargets_KeepsKnobOnTop_AndResets()
        {
            var canvasGo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            _created.Add(canvasGo);
            var joy = new GameObject("MovementJoystick", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            var joyRt = (RectTransform)joy.transform;
            joyRt.SetParent(canvasGo.transform, false);
            joyRt.sizeDelta = new Vector2(260f, 260f);
            var baseImage = joy.GetComponent<Image>();
            var authoredBase = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Game/Sprites/UI/Joystick/joystick-bg.png");
            baseImage.sprite = authoredBase;
            baseImage.color = new Color(1f, 1f, 1f, 0.35f);
            var handle = new GameObject("Handle", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            var handleRt = (RectTransform)handle.transform;
            handleRt.SetParent(joyRt, false);
            handleRt.sizeDelta = new Vector2(120f, 120f);
            var authoredHandle = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Game/Sprites/UI/Joystick/joystick-handle.png");
            handle.GetComponent<Image>().sprite = authoredHandle;

            SaucerJoystickSkinView view = SaucerJoystickSkinView.Attach(joyRt);
            SaucerDefinition mythic = Saucers().First(s => s.Rarity == SaucerRarity.Mythic);
            view.Apply(mythic.Joystick);
            Assert.AreEqual(mythic.Joystick.Base, baseImage.sprite);
            Assert.AreEqual(mythic.Joystick.Handle, handle.GetComponent<Image>().sprite);
            Assert.AreEqual(8, view.Layers.Count, "halo + ring + runes + 3 sparks + emblem + sweep");
            Assert.AreEqual(joyRt.childCount - 1, handleRt.GetSiblingIndex(), "knob drawn above every layer");
            foreach (GameObject layer in view.Layers)
            {
                Assert.IsFalse(layer.GetComponent<Image>().raycastTarget, layer.name + " must not steal presses");
            }

            view.Pose(1f, 1f); // animates without errors

            view.Apply(Saucers().First(s => s.IsDefault).Joystick);
            Assert.AreEqual(0, view.Layers.Count);
            Assert.AreEqual(authoredBase, baseImage.sprite, "Galactic Scout = authored joystick");
            Assert.AreEqual(authoredHandle, handle.GetComponent<Image>().sprite);
            Assert.AreEqual(0.35f, baseImage.color.a, 0.001f);
            Assert.AreEqual(1, joyRt.childCount, "every layer removed");
        }

        [Test]
        public void LevelTakeoff_IsRecolouredWithExtras_ThenReset()
        {
            UnityEngine.SceneManagement.Scene scene = EditorSceneManager.OpenScene("Assets/_Game/Scenes/Levels/Level_01.unity", OpenSceneMode.Additive);
            try
            {
                UFOTakeoffVFX vfx = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<UFOTakeoffVFX>(true)).FirstOrDefault();
                Assert.IsNotNull(vfx, "Level_01 takeoff");
                Renderer ring = vfx.GetComponentsInChildren<ParticleSystem>(true).First(p => p.name == "PS_GroundRing").GetComponent<Renderer>();
                ParticleSystem sparks = vfx.GetComponentsInChildren<ParticleSystem>(true).First(p => p.name == "PS_GroundSparks");
                Color authoredSparks = sparks.main.startColor.colorMin;
                Color authoredRingMaterial = ring.sharedMaterial.GetColor("_BaseColor");

                SaucerDefinition mythic = Saucers().First(s => s.Rarity == SaucerRarity.Mythic);
                vfx.ApplyProfile(mythic.Beam);
                Assert.IsTrue(vfx.HasProfile);
                Assert.IsTrue(ring.HasPropertyBlock(), "pad ring tinted");
                Assert.AreEqual(authoredRingMaterial, ring.sharedMaterial.GetColor("_BaseColor"), "shared material untouched");
                Assert.AreNotEqual(authoredSparks, sparks.main.startColor.colorMin, "sparks recoloured");
                Assert.IsNotNull(vfx.ThemeFxInstance, "Mythic pad extras");
                Assert.Greater(vfx.StartupFxCount, 0);
                Assert.Greater(vfx.LiftOffFxCount, 0);

                vfx.ApplyProfile(null);
                Assert.IsFalse(vfx.HasProfile);
                Assert.IsFalse(ring.HasPropertyBlock(), "authored pad ring restored");
                Assert.AreEqual(authoredSparks, sparks.main.startColor.colorMin, "authored spark colours restored");
                Assert.IsNull(vfx.ThemeFxInstance);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true); // never saved
            }
        }
    }
}
