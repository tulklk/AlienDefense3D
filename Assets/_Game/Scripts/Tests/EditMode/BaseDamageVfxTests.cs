using System.Collections.Generic;
using AlienDefense.Base;
using AlienDefense.Base.Damage;
using AlienDefense.Base.Headquarters;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AlienDefense.Tests.EditMode
{
    /// <summary>Dynamic base damage VFX: exact thresholds on real health, progressive sites, multi-threshold jumps, one
    /// destruction, re-bind / retry reset, unsubscribe, healing (preview path), warning trigger, level wiring L1-L5.
    /// Visual only - the tests also check the controller never changes health.</summary>
    public class BaseDamageVfxTests
    {
        private const string ConfigPath = "Assets/_Game/Data/Vfx/BaseDamage/BaseDamageVfxConfig.asset";
        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in _created) if (o != null) Object.DestroyImmediate(o);
            _created.Clear();
            Shader.SetGlobalFloat("_AlienBaseDamage", 0f);
        }

        [Test]
        public void Thresholds_AreExact_OnRealHealth()
        {
            Assert.AreEqual(BaseDamageState.Normal, BaseDamageStates.Evaluate(200, 200));
            Assert.AreEqual(BaseDamageState.Normal, BaseDamageStates.Evaluate(60, 200), "exactly 30 % stays normal");
            Assert.AreEqual(BaseDamageState.Critical, BaseDamageStates.Evaluate(59, 200), "below 30 % burns");
            Assert.AreEqual(BaseDamageState.Normal, BaseDamageStates.Evaluate(300, 1000));
            Assert.AreEqual(BaseDamageState.Critical, BaseDamageStates.Evaluate(299, 1000));
            Assert.AreEqual(BaseDamageState.Critical, BaseDamageStates.Evaluate(31, 200), "15.5 %");
            Assert.AreEqual(BaseDamageState.Severe, BaseDamageStates.Evaluate(30, 200), "exactly 15 %");
            Assert.AreEqual(BaseDamageState.Severe, BaseDamageStates.Evaluate(11, 200));
            Assert.AreEqual(BaseDamageState.NearDestruction, BaseDamageStates.Evaluate(10, 200), "exactly 5 %");
            Assert.AreEqual(BaseDamageState.NearDestruction, BaseDamageStates.Evaluate(1, 200));
            Assert.AreEqual(BaseDamageState.Destroyed, BaseDamageStates.Evaluate(0, 200));
            Assert.AreEqual(BaseDamageState.Normal, BaseDamageStates.Evaluate(0.3f));
            Assert.AreEqual(BaseDamageState.Critical, BaseDamageStates.Evaluate(0.29f));
        }

        private BaseDamageVfxConfig Config()
        {
            var shipped = AssetDatabase.LoadAssetAtPath<BaseDamageVfxConfig>(ConfigPath);
            Assert.IsNotNull(shipped, "config asset (run AlienDefense/VFX/Build Base Damage VFX)");
            var c = Object.Instantiate(shipped);
            c.LowQualitySitesRemoved = 0; // deterministic site counts whatever the editor quality level
            c.LowQualityRate = c.MediumQualityRate = c.HighQualityRate = 1f;
            _created.Add(c);
            return c;
        }

        private ParticleSystem Ps(string name, Transform parent)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            else _created.Add(go);
            var ps = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            return ps;
        }

        private BaseDamageVfxController Controller(BaseDamageVfxConfig config, out BaseCriticalWarningView warning)
        {
            var root = new GameObject("BaseDamageVfx");
            _created.Add(root);
            var sites = new BaseDamageVfxController.FireSite[16]; // HQ + compound sites (config near destruction = 16)
            for (int i = 0; i < sites.Length; i++)
            {
                ParticleSystem site = Ps("Site" + i, root.transform);
                Ps("Flame_Core", site.transform);
                Ps("Smoke_Dark", site.transform);
                Ps("Ember_Float", site.transform);
                sites[i] = new BaseDamageVfxController.FireSite { Anchor = site.transform, Root = site };
            }

            ParticleSystem blast = Ps("Explosion", root.transform);
            var warningGo = new GameObject("Warning");
            _created.Add(warningGo);
            warning = warningGo.AddComponent<BaseCriticalWarningView>();
            var c = root.AddComponent<BaseDamageVfxController>();
            c.EditorSetup(config, sites, new[] { Ps("Sparks", root.transform) }, blast, warning, null);
            return c;
        }

        [Test]
        public void Controller_FollowsRealHealth_Progressively_AndDestroysOnce()
        {
            BaseDamageVfxConfig config = Config();
            BaseDamageVfxController c = Controller(config, out BaseCriticalWarningView warning);
            var health = new BaseHealthService(200);
            c.Initialize(health, null);
            Assert.AreEqual(BaseDamageState.Normal, c.State);
            Assert.AreEqual(0, c.ActiveSites);

            health.TakeDamage(140); // 60 / 200 = exactly 30 %
            Assert.AreEqual(BaseDamageState.Normal, c.State, "30 % is not critical");
            Assert.AreEqual(0, c.ActiveSites);
            Assert.IsFalse(warning.IsMessageShowing);

            health.TakeDamage(1); // 29.5 %
            Assert.AreEqual(BaseDamageState.Critical, c.State);
            Assert.AreEqual(config.Critical.FireSites, c.ActiveSites);
            Assert.IsTrue(warning.IsMessageShowing, "critical warning on the first crossing");
            Assert.AreEqual(59, health.CurrentHealth, "the VFX never changes health");

            health.TakeDamage(29); // 15 %
            Assert.AreEqual(BaseDamageState.Severe, c.State);
            Assert.AreEqual(config.Severe.FireSites, c.ActiveSites);

            health.TakeDamage(25); // 2.5 % in one hit from severe
            Assert.AreEqual(BaseDamageState.NearDestruction, c.State);
            Assert.AreEqual(config.NearDestruction.FireSites, c.ActiveSites);
            Assert.Greater(config.NearDestruction.FireSites, config.Critical.FireSites, "severity grows");

            health.TakeDamage(1000);
            Assert.AreEqual(BaseDamageState.Destroyed, c.State);
            Assert.AreEqual(1, c.DestructionPlays);
            health.TakeDamage(5); // ignored by the service after zero
            Assert.AreEqual(1, c.DestructionPlays, "destruction plays once");
        }

        [Test]
        public void HugeHit_FromFullHealth_JumpsStraightToTheRightState()
        {
            BaseDamageVfxController c = Controller(Config(), out _);
            var health = new BaseHealthService(1000);
            c.Initialize(health, null);
            health.TakeDamage(960); // 4 %
            Assert.AreEqual(BaseDamageState.NearDestruction, c.State);
            health.TakeDamage(40);
            Assert.AreEqual(1, c.DestructionPlays);
        }

        [Test]
        public void Rebind_Retry_Unsubscribe_AndHealing()
        {
            BaseDamageVfxConfig config = Config();
            BaseDamageVfxController c = Controller(config, out _);
            var first = new BaseHealthService(100);
            c.Initialize(first, null);
            first.TakeDamage(100);
            Assert.AreEqual(BaseDamageState.Destroyed, c.State);

            // retry: a new battle hands a new service - the old damage state is gone
            var second = new BaseHealthService(100);
            c.Initialize(second, null);
            Assert.AreEqual(BaseDamageState.Normal, c.State);
            Assert.AreEqual(0, c.ActiveSites);
            Assert.AreEqual(0, c.DestructionPlays);
            first.TakeDamage(1); // old service no longer observed (already destroyed, but must not throw / react)
            second.TakeDamage(80);
            Assert.AreEqual(BaseDamageState.Critical, c.State);

            // healing (preview path: the game has no heal API yet) - back to normal stops emission, no destruction
            c.EditorPreview(0.8f, true);
            Assert.AreEqual(BaseDamageState.Normal, c.State);
            Assert.AreEqual(0, c.ActiveSites);

            c.Initialize(null, null);
            second.TakeDamage(15);
            Assert.AreEqual(BaseDamageState.Normal, c.State, "unbound: no reaction");
        }

        [Test]
        public void EveryLevel_HasTheDamageSetup_WiredToItsHq()
        {
            foreach (string path in new[] { "Level_01", "Level_02", "Level_03", "Level_04", "Level_05" })
            {
                string scenePath = "Assets/_Game/Scenes/Levels/" + path + ".unity";
                Scene scene = SceneManager.GetSceneByPath(scenePath);
                bool opened = !scene.isLoaded;
                if (opened) scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
                try
                {
                    BaseHeadquartersView hq = null;
                    foreach (GameObject r in scene.GetRootGameObjects()) hq = hq != null ? hq : r.GetComponentInChildren<BaseHeadquartersView>(true);
                    Assert.IsNotNull(hq, path + " HQ");
                    BaseDamageVfxController c = hq.DamageVfx;
                    Assert.IsNotNull(c, path + " HQ -> damage VFX");
                    Assert.AreSame(hq.transform, c.transform.parent, path + " under the HQ (moves / scales with it)");
                    Assert.IsNotNull(c.Config, path + " config");
                    Assert.GreaterOrEqual(c.EditorSites.Length, 9, path + " enough sites");
                    int compound = 0;
                    foreach (BaseDamageVfxController.FireSite s in c.EditorSites) if (s.Anchor.name.StartsWith("Complex_")) compound++;
                    Assert.GreaterOrEqual(compound, 3, path + " the whole compound burns, not only the central HQ");
                    bool earlyCompound = false;
                    for (int i = 0; i < Mathf.Min(c.Config.Critical.FireSites, c.EditorSites.Length); i++) earlyCompound |= c.EditorSites[i].Anchor.name.StartsWith("Complex_");
                    Assert.IsTrue(earlyCompound, path + " compound buildings already burn in the critical state");
                    foreach (BaseDamageVfxController.FireSite s in c.EditorSites)
                    {
                        Assert.IsNotNull(s.Root, path + " site root");
                        Assert.GreaterOrEqual(s.Root.GetComponentsInChildren<ParticleSystem>(true).Length, 5, path + " layered site");
                    }

                    Assert.IsNotNull(c.EditorDestruction, path + " destruction");
                    Assert.IsNotNull(c.EditorWarning, path + " HUD warning");
                    var vignette = new SerializedObject(c.EditorWarning).FindProperty("_vignette").objectReferenceValue as UnityEngine.UI.Image;
                    Assert.IsNotNull(vignette, path + " vignette");
                    Assert.IsNotNull(vignette.sprite, path + " vignette uses the edge mask sprite (a null sprite tints the whole screen)");
                    Assert.IsFalse(vignette.raycastTarget, path + " vignette never blocks taps");
                    Assert.AreEqual(0, c.GetComponentsInChildren<Collider>(true).Length, path + " decorative only: no colliders");
                    foreach (ParticleSystemRenderer r in c.GetComponentsInChildren<ParticleSystemRenderer>(true))
                    {
                        if (!r.enabled) continue;
                        Assert.IsNotNull(r.sharedMaterial, path + " " + r.name + " material");
                        Assert.IsNotNull(r.sharedMaterial.GetTexture("_BaseMap"), path + " " + r.name + " texture");
                    }

                    foreach (ParticleSystem ps in c.GetComponentsInChildren<ParticleSystem>(true))
                    {
                        Assert.IsFalse(ps.main.playOnAwake, path + " " + ps.name + " never plays on its own");
                        Assert.LessOrEqual(ps.main.maxParticles, 40, path + " " + ps.name + " bounded budget");
                    }
                }
                finally
                {
                    if (opened) EditorSceneManager.CloseScene(scene, true);
                }
            }
        }
    }
}
