using System.Collections.Generic;
using System.Linq;
using AlienDefense.Audio;
using AlienDefense.Towers;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.Tests.EditMode
{
    /// <summary>Galactic Audio V1.0: engine rules (music never restarts, cooldown, concurrency, battle pause) on a test
    /// catalog, and the built catalog's integrity (every tower profiled, no missing clip, Android import settings).</summary>
    public sealed class GalacticAudioTests
    {
        private readonly List<Object> _temp = new List<Object>();

        [TearDown]
        public void Clean()
        {
            foreach (Object o in _temp) if (o != null) Object.DestroyImmediate(o);
            _temp.Clear();
        }

        private static AudioClip Tone(string name, float seconds = 0.5f)
        {
            int samples = Mathf.CeilToInt(44100 * seconds);
            return AudioClip.Create(name, samples, 1, 44100, false);
        }

        private GalacticAudio Engine(params AudioCue[] cues)
        {
            var catalog = ScriptableObject.CreateInstance<AudioCatalog>();
            _temp.Add(catalog);
            var so = new SerializedObject(catalog);
            SerializedProperty list = so.FindProperty("_cues");
            list.arraySize = cues.Length;
            so.ApplyModifiedPropertiesWithoutUndo();
            // plain object fields: fill through reflection-free serialized copy
            var field = typeof(AudioCatalog).GetField("_cues", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            field.SetValue(catalog, cues);
            var music = typeof(AudioCatalog).GetField("_music", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            music.SetValue(catalog, new[]
            {
                new MusicEntry { Cue = MusicCue.MainMenu, Clip = Tone("menu", 2f) },
                new MusicEntry { Cue = MusicCue.Combat, Clip = Tone("combat", 2f) },
            });
            var go = new GameObject("AudioTest");
            _temp.Add(go);
            var audio = go.AddComponent<GalacticAudio>();
            audio.Configure(catalog);
            return audio;
        }

        private static AudioCue Cue(string id, AudioBus bus, float cooldown, int max) =>
            new AudioCue { Id = id, Bus = bus, Clips = new[] { Tone(id) }, Cooldown = cooldown, MaxConcurrent = max };

        [Test]
        public void Music_SameCueNeverRestarts_NewCueCrossfades()
        {
            GalacticAudio audio = Engine();
            audio.PlayMusic(MusicCue.MainMenu);
            Assert.AreEqual(MusicCue.MainMenu, audio.CurrentMusic);
            audio.PlayMusic(MusicCue.MainMenu); // tab change to another menu tab
            Assert.AreEqual(MusicCue.MainMenu, audio.CurrentMusic);
            audio.PlayMusic(MusicCue.Combat);
            Assert.AreEqual(MusicCue.Combat, audio.CurrentMusic);
        }

        [Test]
        public void Cooldown_BlocksRepeatSpam()
        {
            GalacticAudio audio = Engine(Cue("t.cool", AudioBus.UI, 10f, 5));
            Assert.IsTrue(audio.Play("t.cool"));
            Assert.IsFalse(audio.Play("t.cool"), "same cue inside its cooldown");
        }

        [Test]
        public void MaxConcurrent_LimitsVoicesOfOneCue()
        {
            GalacticAudio audio = Engine(Cue("t.max", AudioBus.Combat, 0f, 2));
            Assert.IsTrue(audio.Play("t.max"));
            Assert.IsTrue(audio.Play("t.max"));
            Assert.IsFalse(audio.Play("t.max"), "third voice refused");
        }

        [Test]
        public void BattlePause_SilencesWorld_KeepsUi()
        {
            GalacticAudio audio = Engine(Cue("t.world", AudioBus.Combat, 0f, 3), Cue("t.ui", AudioBus.UI, 0f, 3));
            audio.SetBattlePaused(true);
            Assert.IsFalse(audio.Play("t.world"));
            Assert.IsTrue(audio.Play("t.ui"));
            audio.SetBattlePaused(false);
            Assert.IsTrue(audio.Play("t.world"));
        }

        [Test]
        public void UnknownCue_IsSilent_NotAnError()
        {
            GalacticAudio audio = Engine();
            Assert.IsFalse(audio.Play("does.not.exist"));
            Assert.IsNull(audio.StartLoop("does.not.exist"));
        }

        // ------------------------------------------------------------------ built catalog

        private static AudioCatalog Built()
        {
            var c = AssetDatabase.LoadAssetAtPath<AudioCatalog>("Assets/_Game/Audio/Configs/GalacticAudioCatalog.asset");
            Assert.IsNotNull(c, "run AlienDefense/Audio/1. Build Galactic Audio Catalog");
            return c;
        }

        [Test]
        public void Catalog_IsLinked_AndEveryCueHasClips()
        {
            AudioCatalog c = Built();
            var meta = AssetDatabase.LoadAssetAtPath<AlienDefense.Meta.MetaContentCatalog>("Assets/_Game/Data/Meta/MetaContentCatalog.asset");
            Assert.AreEqual(c, meta.Audio);
            foreach (AudioCue cue in c.Cues) Assert.IsTrue(cue.Clips.Length > 0 && cue.Clips.All(x => x != null), cue.Id + " has clips");
            foreach (FieldInfoId id in typeof(AudioIds).GetFields().Select(f => new FieldInfoId((string)f.GetValue(null))))
                Assert.IsNotNull(c.Find(id.Value), "AudioIds." + id.Value + " is in the catalog");
            foreach (MusicCue m in new[] { MusicCue.Loading, MusicCue.MainMenu, MusicCue.Base, MusicCue.Preparation, MusicCue.Combat, MusicCue.HighIntensity, MusicCue.Boss, MusicCue.Victory, MusicCue.Defeat })
                Assert.IsNotNull(c.Music(m)?.Clip, m + " music");
        }

        private readonly struct FieldInfoId
        {
            public readonly string Value;
            public FieldInfoId(string v) => Value = v;
        }

        [Test]
        public void EveryRealTower_HasItsOwnProfile_WithExistingCues()
        {
            AudioCatalog c = Built();
            foreach (string guid in AssetDatabase.FindAssets("t:TowerDefinition", new[] { "Assets/_Game/Data/Towers" }))
            {
                var tower = AssetDatabase.LoadAssetAtPath<TowerDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (tower == null || string.IsNullOrEmpty(tower.Id)) continue;
                TowerAudioProfile p = c.Tower(tower.Id);
                Assert.AreEqual(tower.Id, p.TowerId, tower.Id + " has a dedicated profile");
                Assert.IsNotNull(c.Find(p.Attack), tower.Id + " attack cue");
                if (!string.IsNullOrEmpty(p.Impact)) Assert.IsNotNull(c.Find(p.Impact), tower.Id + " impact cue");
            }

            Assert.IsNotNull(c.Find(c.Tower("tower_singularity").Attack));
            Assert.AreNotEqual(c.Tower("tower_singularity").Attack, c.Tower("tower_cryo").Attack, "gravity never sounds like ice");
        }

        [Test]
        public void MusicStreams_WorldSfxAreMono()
        {
            AudioCatalog c = Built();
            foreach (MusicEntry m in c.MusicEntries.Where(x => x.Clip != null))
            {
                var imp = (AudioImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(m.Clip));
                Assert.AreEqual(AudioClipLoadType.Streaming, imp.defaultSampleSettings.loadType, m.Cue + " streams");
            }

            foreach (AudioCue cue in c.Cues.Where(x => x.Spatial))
            {
                foreach (AudioClip clip in cue.Clips)
                    Assert.IsTrue(((AudioImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(clip))).forceToMono, cue.Id + " 3D clip mono");
            }
        }
    }
}
