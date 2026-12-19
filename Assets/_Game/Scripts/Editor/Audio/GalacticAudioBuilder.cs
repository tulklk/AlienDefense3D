using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using AlienDefense.Audio;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.EditorTools.AudioTools
{
    /// <summary>GALACTIC AUDIO V1.0 builder (menu AlienDefense/Audio/1). Writes Assets/_Game/Audio/Configs/GalacticAudioCatalog.asset
    /// from the imported packs (no file is moved or copied - every clip stays in its pack, GUIDs untouched), links it from
    /// MetaContentCatalog, and sets Android-friendly import settings on the clips the catalog USES only (music = Vorbis
    /// streaming stereo, loops = Vorbis compressed in memory, short SFX = ADPCM decompress-on-load, 3D SFX forced mono).
    /// Clips were chosen by name, duration, channel count and pack purpose - they were NOT auditioned (no audio playback
    /// here); the report lists each choice so the owner can swap a clip in the catalog Inspector. Idempotent.</summary>
    public static class GalacticAudioBuilder
    {
        public const string CatalogPath = "Assets/_Game/Audio/Configs/GalacticAudioCatalog.asset";
        private const string MetaContentPath = "Assets/_Game/Data/Meta/MetaContentCatalog.asset";
        private const string ReportPath = "Docs/Audio/GalacticAudioClipReport.md";

        private static readonly string[] PackRoots =
        {
            "Assets/Abrar - Cosmic Music Pack", "Assets/Soma Animus", "Assets/Universe Sounds Free Pack", "Assets/chisper-spaceships-ufos-machine-hums",
            "Assets/Laser Weapons Sound Pack", "Assets/AmazingSFX", "Assets/kenney_sci-fi-sounds", "Assets/kenney_interface-sounds",
            "Assets/ZombieHorrorPackageFree", "Assets/Cartoon Game Sound 2.0",
        };

        private static Dictionary<string, AudioClip> _index;
        private static readonly List<string> Missing = new List<string>();
        private static readonly HashSet<AudioClip> Music = new HashSet<AudioClip>(), Loops = new HashSet<AudioClip>(), Spatial = new HashSet<AudioClip>(), Shorts = new HashSet<AudioClip>();

        [MenuItem("AlienDefense/Audio/1. Build Galactic Audio Catalog", false, 501)]
        public static void Menu() => Debug.Log(Build());

        public static string Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "[GalacticAudio] exit Play mode first";
            Missing.Clear();
            Music.Clear();
            Loops.Clear();
            Spatial.Clear();
            Shorts.Clear();
            Index();

            Directory.CreateDirectory(Path.GetDirectoryName(CatalogPath));
            var catalog = AssetDatabase.LoadAssetAtPath<AudioCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<AudioCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }

            var so = new SerializedObject(catalog);
            WriteMusic(so.FindProperty("_music"));
            WriteCues(so.FindProperty("_cues"));
            WriteBuses(so.FindProperty("_buses"));
            WriteTowers(so.FindProperty("_towers"), so.FindProperty("_defaultTower"));
            so.FindProperty("_musicFade").floatValue = 1.5f;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(catalog);

            var meta = AssetDatabase.LoadAssetAtPath<ScriptableObject>(MetaContentPath);
            if (meta != null)
            {
                var mso = new SerializedObject(meta);
                mso.FindProperty("_audio").objectReferenceValue = catalog;
                mso.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(meta);
            }

            int imports = ApplyImportSettings();
            AssetDatabase.SaveAssets();
            WriteReport(catalog);
            return "[GalacticAudio] catalog " + catalog.Cues.Count + " cues, " + catalog.MusicEntries.Count + " music states, "
                   + catalog.TowerProfiles.Count + " tower profiles; import settings changed on " + imports + " clips; missing: "
                   + (Missing.Count == 0 ? "none" : string.Join(", ", Missing));
        }

        // ------------------------------------------------------------------ clip lookup

        private static void Index()
        {
            _index = new Dictionary<string, AudioClip>();
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", PackRoots.Where(AssetDatabase.IsValidFolder).ToArray()))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip != null) _index[path] = clip;
            }
        }

        /// <summary>The clip whose path ends with <paramref name="file"/> inside a pack whose path contains <paramref name="pack"/>.</summary>
        private static AudioClip C(string pack, string file)
        {
            foreach (KeyValuePair<string, AudioClip> kv in _index)
            {
                if (kv.Key.Contains(pack) && kv.Key.EndsWith("/" + file)) return kv.Value;
            }

            Missing.Add(pack + "/" + file);
            return null;
        }

        private static AudioClip[] Many(string pack, string format, params int[] numbers) => numbers.Select(n => C(pack, string.Format(format, n))).Where(c => c != null).ToArray();

        private const string Abrar = "Abrar - Cosmic Music Pack", Soma = "Soma Animus", Universe = "Universe Sounds Free Pack", Chisper = "chisper-spaceships",
            Laser = "Laser Weapons Sound Pack", Cozy = "Cozy Feedback SFX Free", Kenney = "kenney_sci-fi-sounds", KenneyUi = "kenney_interface-sounds",
            Zombie = "ZombieHorrorPackageFree", Cartoon = "Cartoon Game Sound 2.0";

        // ------------------------------------------------------------------ music

        private static void WriteMusic(SerializedProperty list)
        {
            var rows = new List<(MusicCue cue, AudioClip clip, float vol, bool loop)>
            {
                (MusicCue.Loading, C(Abrar, "A1 Moment Of Calm ( 100BPM Loop ).wav"), 0.85f, true),
                (MusicCue.MainMenu, C(Abrar, "1 Start of an adventure (115 BPM Loop).wav"), 0.85f, true),
                (MusicCue.Base, C(Universe, "Universe Music.wav"), 0.85f, true),
                (MusicCue.Preparation, C(Abrar, "A3 Engine Room ( 100BPM Loop ).wav"), 0.85f, true),
                (MusicCue.Combat, C(Soma, "01 - Genesis [Loop] - Soma Animus.wav"), 0.85f, true),
                (MusicCue.HighIntensity, C(Soma, "02 - Synthstorm [Loop] - Soma Animus.wav"), 0.85f, true),
                (MusicCue.Boss, C(Abrar, "3 Boss battle (130BPM LOOP).wav"), 0.85f, true),
                (MusicCue.Victory, C(Abrar, "A1 Moment Of Calm ( 100BPM Loop ).wav"), 0.85f, true),
                (MusicCue.Defeat, C(Abrar, "A2 We Are Lost ( 100BPM non loop ).wav"), 0.85f, false),
                (MusicCue.EventTreasure, C(Abrar, "2 Cave Exploration (90BPM LOOP).wav"), 0.85f, true),
                (MusicCue.EventInvasion, C(Abrar, "A5 Danger 2 ( 130BPM Loop ).wav"), 0.85f, true),
                (MusicCue.Endless, C(Soma, "02 - Synthstorm [Loop] - Soma Animus.wav"), 0.85f, true),
                (MusicCue.Arena, C(Soma, "01 - Genesis [Loop] - Soma Animus.wav"), 0.85f, true),
                (MusicCue.ClanBoss, C(Abrar, "3 Boss battle (130BPM LOOP).wav"), 0.85f, true),
            };
            list.arraySize = rows.Count;
            for (int i = 0; i < rows.Count; i++)
            {
                SerializedProperty e = list.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("Cue").enumValueIndex = System.Array.IndexOf(System.Enum.GetValues(typeof(MusicCue)), rows[i].cue);
                e.FindPropertyRelative("Clip").objectReferenceValue = rows[i].clip;
                e.FindPropertyRelative("Volume").floatValue = rows[i].vol;
                e.FindPropertyRelative("Loop").boolValue = rows[i].loop;
                if (rows[i].clip != null) Music.Add(rows[i].clip);
            }
        }

        // ------------------------------------------------------------------ cues

        private sealed class Row
        {
            public string Id;
            public AudioBus Bus;
            public AudioClip[] Clips;
            public float Volume = 1f, Cooldown = 0.05f, PitchMin = 0.96f, PitchMax = 1.04f;
            public int Max = 3, Priority = 128;
            public bool Spatial, Loop;
            public float Blend = 0.6f;
        }

        private static Row R(string id, AudioBus bus, float volume, params AudioClip[] clips) =>
            new Row { Id = id, Bus = bus, Volume = volume, Clips = clips.Where(c => c != null).ToArray() };

        private static void WriteCues(SerializedProperty list)
        {
            var rows = new List<Row>
            {
                // UI (2D) - Kenney Interface clicks, Cozy Feedback states
                With(R(AudioIds.UiClick, AudioBus.UI, 0.5f, Many(KenneyUi, "click_00{0}.ogg", 1, 2, 3, 4)), cooldown: 0.04f, priority: 64),
                With(R(AudioIds.UiTab, AudioBus.UI, 0.45f, Many(KenneyUi, "switch_00{0}.ogg", 2, 3)), cooldown: 0.08f),
                With(R(AudioIds.UiOpen, AudioBus.UI, 0.5f, Many(KenneyUi, "open_00{0}.ogg", 1, 2)), cooldown: 0.1f),
                With(R(AudioIds.UiClose, AudioBus.UI, 0.45f, Many(KenneyUi, "close_00{0}.ogg", 1, 2)), cooldown: 0.1f),
                With(R(AudioIds.UiConfirm, AudioBus.UI, 0.6f, Many(Cozy, "UI_Confirm_0{0}.wav", 1, 2, 3)), cooldown: 0.1f),
                With(R(AudioIds.UiCancel, AudioBus.UI, 0.4f, Many(Cozy, "UI_Cancel_0{0}.wav", 1, 2, 3)), cooldown: 0.12f),
                With(R(AudioIds.UiError, AudioBus.UI, 0.55f, Many(Cozy, "UI_Error_0{0}.wav", 1, 2, 3)), cooldown: 0.3f),
                With(R(AudioIds.UiNotification, AudioBus.UI, 0.55f, Many(Cozy, "UI_Notification_0{0}.wav", 1, 2, 3)), cooldown: 0.5f),

                // rewards (2D)
                With(R(AudioIds.RewardCoin, AudioBus.Rewards, 0.6f, Many(Cozy, "Item_Coin_0{0}.wav", 1, 2, 3)), cooldown: 0.06f, max: 4),
                With(R(AudioIds.RewardCommon, AudioBus.Rewards, 0.7f, Many(Cozy, "Reward_Common_0{0}.wav", 1, 2, 3)), cooldown: 0.2f),
                With(R(AudioIds.RewardRare, AudioBus.Rewards, 0.75f, Many(Cozy, "Reward_Rare_0{0}.wav", 1, 2, 3)), cooldown: 0.3f),
                With(R(AudioIds.RewardLevelUp, AudioBus.Rewards, 0.8f, Many(Cozy, "Reward_LevelUp_0{0}.wav", 1, 2, 3)), cooldown: 0.5f),
                With(R(AudioIds.RewardQuest, AudioBus.Rewards, 0.75f, Many(Cozy, "Reward_QuestComplete_0{0}.wav", 1, 2, 3)), cooldown: 0.5f),
                With(R(AudioIds.RewardChest, AudioBus.Rewards, 0.8f, Many(Cozy, "Reward_Rare_0{0}.wav", 1, 2, 3)), cooldown: 0.8f),

                // UFO - Chisper loops / power, Kenney force field, Cozy pickups
                Loop(With(R(AudioIds.UfoHover, AudioBus.Ufo, 0.4f, C(Chisper, "ufo-hover-loop.ogg")), priority: 40)),
                With(R(AudioIds.UfoPowerOn, AudioBus.Ufo, 0.45f, C(Chisper, "ufo-power-on.ogg")), cooldown: 2f),
                With(R(AudioIds.UfoBeamStart, AudioBus.Ufo, 0.4f, C(Kenney, "forceField_000.ogg")), cooldown: 0.25f),
                Loop(With(R(AudioIds.UfoBeamLoop, AudioBus.Ufo, 0.45f, C(Chisper, "ufo-tractor-beam-loop.ogg")), priority: 40)),
                With(R(AudioIds.UfoBeamStop, AudioBus.Ufo, 0.3f, C(Kenney, "forceField_002.ogg")), cooldown: 0.25f),
                With(R(AudioIds.UfoAbsorb, AudioBus.Ufo, 0.5f, Many(Kenney, "slime_00{0}.ogg", 0, 1)), cooldown: 0.12f),
                With(R(AudioIds.UfoAbsorbProp, AudioBus.Ufo, 0.5f, Many(Cozy, "Item_Store_0{0}.wav", 1, 2, 3)), cooldown: 0.12f),
                With(R(AudioIds.UfoEnergy, AudioBus.Rewards, 0.45f, Many(Cozy, "Item_Pickup_0{0}.wav", 1, 2, 3)), cooldown: 0.05f, max: 4),
                With(R(AudioIds.UfoMissile, AudioBus.Ufo, 0.5f, Many(Laser, "heavy_blast_00{0}.wav", 2, 3)), cooldown: 0.2f),
                With(R(AudioIds.UfoCargoFull, AudioBus.UI, 0.5f, Many(Cozy, "UI_Error_0{0}.wav", 1, 2, 3)), cooldown: 1.2f),

                // battle flow (2D)
                With(R(AudioIds.Build, AudioBus.Combat, 0.7f, Many(Cozy, "Craft_Success_0{0}.wav", 1, 2, 3)), cooldown: 0.15f),
                With(R(AudioIds.Upgrade, AudioBus.Combat, 0.65f, Many(Cozy, "Reward_LevelUp_0{0}.wav", 1, 2, 3)), cooldown: 0.2f),
                With(R(AudioIds.Sell, AudioBus.Combat, 0.6f, Many(Cozy, "Item_Coin_0{0}.wav", 1, 2, 3)), cooldown: 0.2f),
                With(R(AudioIds.Countdown, AudioBus.UI, 0.6f, C(KenneyUi, "bong_001.ogg")), cooldown: 0.5f, pitch: (1f, 1f)),
                With(R(AudioIds.WaveStart, AudioBus.Combat, 0.65f, C(Universe, "Target acquired (Voice).wav")), cooldown: 2f, pitch: (1f, 1f), priority: 20),
                With(R(AudioIds.WaveComplete, AudioBus.Rewards, 0.55f, Many(Cozy, "Reward_QuestComplete_0{0}.wav", 1, 2, 3)), cooldown: 1f),
                With(R(AudioIds.FinalWave, AudioBus.Combat, 0.6f, C(Universe, "Teleportation Jump.wav")), cooldown: 2f, priority: 20),
                With(R(AudioIds.BossWarning, AudioBus.Combat, 0.7f, C(Abrar, "SFX 2 Engine Alarm (100BPM).wav")), cooldown: 5f, pitch: (1f, 1f), priority: 10),
                With(R(AudioIds.BaseHit, AudioBus.Combat, 0.45f, Many(Kenney, "impactMetal_00{0}.ogg", 0, 1, 2, 3, 4)), cooldown: 0.5f),
                With(R(AudioIds.BaseCritical, AudioBus.Combat, 0.65f, C(Universe, "Blow shield.wav")), cooldown: 5f, priority: 20),
                With(R(AudioIds.Victory, AudioBus.Rewards, 0.85f, Many(Cozy, "Reward_LevelUp_0{0}.wav", 1, 2, 3)), cooldown: 3f, priority: 5),
                With(R(AudioIds.Defeat, AudioBus.Combat, 0.7f, C(Abrar, "SFX 1 Wrong Choice (100BPM).wav")), cooldown: 3f, pitch: (1f, 1f), priority: 5),

                // enemies - Zombie pack (cartoon level: hurt groans, no gore / splashes), Kenney low explosion for bosses
                With(R(AudioIds.ZombieGroan, AudioBus.Enemy, 0.3f, C(Zombie, "Zombie001_Idle_A_001.wav"), C(Zombie, "Zombie001_Idle_A_002.wav"), C(Zombie, "Zombie003_Idle_A_001.wav"), C(Zombie, "Zombie003_Idle_A_002.wav")), cooldown: 4f, max: 1),
                Spat(With(R(AudioIds.ZombieDeath, AudioBus.Enemy, 0.4f, C(Zombie, "Zombie001_Hurt_A_001.wav"), C(Zombie, "Zombie001_Hurt_A_002.wav"), C(Zombie, "Zombie003_Hurt_A_001.wav"), C(Zombie, "Zombie003_Hurt_A_002.wav")), cooldown: 0.09f, max: 3, pitch: (1.0f, 1.2f))),
                Spat(With(R(AudioIds.BossRoar, AudioBus.Enemy, 0.9f, Many(Zombie, "Zombie003_Attack_A_00{0}.wav", 1, 2, 3)), cooldown: 3f, max: 1, pitch: (0.72f, 0.8f), priority: 10), 0.3f),
                Spat(With(R(AudioIds.BossDeath, AudioBus.Enemy, 0.9f, Many(Kenney, "lowFrequency_explosion_00{0}.ogg", 0, 1)), cooldown: 1f, max: 1, priority: 10), 0.3f),

                // tower attacks / impacts (3D)
                Spat(With(R("tower.laser.light", AudioBus.Combat, 0.42f, Many(Laser, "light_blast_{0}.wav", 1, 2, 3, 4)), cooldown: 0.05f, max: 4)),
                Spat(With(R("tower.laser.heavy", AudioBus.Combat, 0.5f, Many(Laser, "heavy_blast_00{0}.wav", 1, 4, 5, 6)), cooldown: 0.08f, max: 3)),
                Spat(With(R("tower.zap", AudioBus.Combat, 0.42f, Many(Kenney, "laserRetro_00{0}.ogg", 0, 1, 2, 3, 4)), cooldown: 0.05f, max: 4)),
                Spat(With(R("tower.small", AudioBus.Combat, 0.32f, Many(Kenney, "laserSmall_00{0}.ogg", 0, 1, 2, 3, 4)), cooldown: 0.05f, max: 4)),
                Spat(With(R("tower.large", AudioBus.Combat, 0.5f, Many(Kenney, "laserLarge_00{0}.ogg", 0, 1, 2, 3, 4)), cooldown: 0.1f, max: 2)),
                Spat(With(R("tower.ice", AudioBus.Combat, 0.42f, Many(Kenney, "forceField_00{0}.ogg", 1, 3, 4)), cooldown: 0.08f, max: 3)),
                Spat(With(R("tower.slime", AudioBus.Combat, 0.45f, Many(Kenney, "slime_00{0}.ogg", 0, 1)), cooldown: 0.1f, max: 3)),
                Spat(With(R("tower.pulse", AudioBus.Combat, 0.45f, C(Cartoon, "s_ef_ce_atfield.wav")), cooldown: 0.5f, max: 2)),
                Spat(With(R("tower.gravity", AudioBus.Combat, 0.42f, C(Universe, "Teleportation Jump.wav")), cooldown: 0.8f, max: 2, pitch: (0.8f, 0.9f))),
                Spat(With(R("tower.missile", AudioBus.Combat, 0.48f, Many(Laser, "heavy_blast_00{0}.wav", 7, 8, 9)), cooldown: 0.12f, max: 3)),
                Spat(With(R("impact.explosion", AudioBus.Combat, 0.45f, Many(Kenney, "explosionCrunch_00{0}.ogg", 0, 1, 2, 3, 4)), cooldown: 0.06f, max: 3)),
                Spat(With(R("impact.big", AudioBus.Combat, 0.55f, Many(Kenney, "lowFrequency_explosion_00{0}.ogg", 0, 1)), cooldown: 0.25f, max: 2)),
                Spat(With(R("impact.zap", AudioBus.Combat, 0.25f, Many(Kenney, "impactMetal_00{0}.ogg", 0, 2, 4)), cooldown: 0.06f, max: 3)),
                Spat(With(R("impact.ice", AudioBus.Combat, 0.35f, Many(KenneyUi, "glass_00{0}.ogg", 1, 2, 3, 4, 5, 6)), cooldown: 0.06f, max: 3)),
                Spat(With(R("impact.slime", AudioBus.Combat, 0.35f, C(Kenney, "slime_001.ogg")), cooldown: 0.08f, max: 2)),
            };

            list.arraySize = rows.Count;
            for (int i = 0; i < rows.Count; i++)
            {
                Row r = rows[i];
                SerializedProperty e = list.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("Id").stringValue = r.Id;
                e.FindPropertyRelative("Bus").enumValueIndex = (int)r.Bus;
                SerializedProperty clips = e.FindPropertyRelative("Clips");
                clips.arraySize = r.Clips.Length;
                for (int c = 0; c < r.Clips.Length; c++) clips.GetArrayElementAtIndex(c).objectReferenceValue = r.Clips[c];
                e.FindPropertyRelative("Volume").floatValue = r.Volume;
                e.FindPropertyRelative("Pitch").vector2Value = new Vector2(r.PitchMin, r.PitchMax);
                e.FindPropertyRelative("Cooldown").floatValue = r.Cooldown;
                e.FindPropertyRelative("MaxConcurrent").intValue = r.Max;
                e.FindPropertyRelative("Priority").intValue = r.Priority;
                e.FindPropertyRelative("Spatial").boolValue = r.Spatial;
                e.FindPropertyRelative("SpatialBlend").floatValue = r.Blend;
                e.FindPropertyRelative("MinDistance").floatValue = 15f;
                e.FindPropertyRelative("MaxDistance").floatValue = 80f;
                foreach (AudioClip clip in r.Clips)
                {
                    if (r.Loop) Loops.Add(clip);
                    else if (r.Spatial) Spatial.Add(clip);
                    else Shorts.Add(clip);
                }
            }
        }

        private static Row With(Row r, float cooldown = 0.05f, int max = 3, (float, float)? pitch = null, int priority = 128)
        {
            r.Cooldown = cooldown;
            r.Max = max;
            r.Priority = priority;
            if (pitch.HasValue) { r.PitchMin = pitch.Value.Item1; r.PitchMax = pitch.Value.Item2; }
            return r;
        }

        private static Row Spat(Row r, float blend = 0.6f)
        {
            r.Spatial = true;
            r.Blend = blend;
            return r;
        }

        private static Row Loop(Row r)
        {
            r.Loop = true;
            r.PitchMin = r.PitchMax = 1f;
            return r;
        }

        private static void WriteBuses(SerializedProperty list)
        {
            var levels = new (AudioBus bus, float level)[]
            {
                (AudioBus.Music, 0.6f), (AudioBus.UI, 0.65f), (AudioBus.Combat, 0.55f), (AudioBus.Ufo, 0.4f),
                (AudioBus.Enemy, 0.3f), (AudioBus.Rewards, 0.7f), (AudioBus.Ambience, 0.25f),
            };
            list.arraySize = levels.Length;
            for (int i = 0; i < levels.Length; i++)
            {
                list.GetArrayElementAtIndex(i).FindPropertyRelative("Bus").enumValueIndex = (int)levels[i].bus;
                list.GetArrayElementAtIndex(i).FindPropertyRelative("Level").floatValue = levels[i].level;
            }
        }

        /// <summary>One profile per real tower, by its attack (TowerDefinition / TowerMechanics), not by its look.</summary>
        public static readonly (string id, string attack, string impact, float interval, string why)[] TowerMap =
        {
            ("tower_blaster", "tower.laser.light", "impact.zap", 0.08f, "projectile blaster (Lightning label) - short laser shot, small spark"),
            ("tower_frost", "tower.ice", "impact.ice", 0.1f, "slowing frost shot - icy shimmer, glass tick on hit"),
            ("tower_mortar", "tower.laser.heavy", "impact.explosion", 0.15f, "splash mortar (Fire) - heavy launch, crunchy blast"),
            ("tower_pumpkin", "tower.laser.heavy", "impact.explosion", 0.2f, "area soul cannon - heavy launch, blast on the area"),
            ("tower_gatling", "tower.small", null, 0.1f, "fast multi-barrel gatling - light rapid shots, no per-bullet impact (spam guard)"),
            ("tower_bloom", "tower.slime", "impact.slime", 0.15f, "plasma DOT seeds (Burn status) - gooey shot / splat"),
            ("tower_storm_coil", "tower.zap", "impact.zap", 0.1f, "chain lightning (chain targets) - retro zap"),
            ("tower_cryo", "tower.ice", "impact.ice", 0.12f, "freeze-chance obelisk - icy shimmer, glass shatter"),
            ("tower_singularity", "tower.gravity", null, 0.8f, "gravity field (no projectile) - deep warp whoosh per field"),
            ("tower_arc_tesla", "tower.zap", "impact.zap", 0.1f, "tesla chain - zap"),
            ("tower_plasma_reactor", "tower.pulse", null, 0.6f, "aura pulse (no projectile) - energy field pulse"),
            ("tower_quantum_missile", "tower.missile", "impact.explosion", 0.15f, "missiles + splash - heavy launch, explosion"),
            ("tower_omega", "tower.large", "impact.big", 0.2f, "Omega Blast cycle - large laser, low-frequency blast"),
        };

        private static void WriteTowers(SerializedProperty list, SerializedProperty fallback)
        {
            list.arraySize = TowerMap.Length;
            for (int i = 0; i < TowerMap.Length; i++)
            {
                SerializedProperty e = list.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("TowerId").stringValue = TowerMap[i].id;
                e.FindPropertyRelative("Attack").stringValue = TowerMap[i].attack;
                e.FindPropertyRelative("Impact").stringValue = TowerMap[i].impact ?? string.Empty;
                e.FindPropertyRelative("MinInterval").floatValue = TowerMap[i].interval;
            }

            fallback.FindPropertyRelative("TowerId").stringValue = "default";
            fallback.FindPropertyRelative("Attack").stringValue = "tower.laser.light";
            fallback.FindPropertyRelative("Impact").stringValue = "impact.zap";
            fallback.FindPropertyRelative("MinInterval").floatValue = 0.1f;
        }

        // ------------------------------------------------------------------ import settings (used clips only)

        private static int ApplyImportSettings()
        {
            int changed = 0;
            foreach (AudioClip c in Music) changed += Import(c, AudioClipLoadType.Streaming, AudioCompressionFormat.Vorbis, 0.55f, false) ? 1 : 0;
            foreach (AudioClip c in Loops) changed += Import(c, AudioClipLoadType.CompressedInMemory, AudioCompressionFormat.Vorbis, 0.5f, true) ? 1 : 0;
            foreach (AudioClip c in Spatial) changed += Import(c, AudioClipLoadType.DecompressOnLoad, AudioCompressionFormat.ADPCM, 1f, true) ? 1 : 0;
            foreach (AudioClip c in Shorts)
            {
                if (Music.Contains(c) || Spatial.Contains(c) || Loops.Contains(c)) continue;
                bool longClip = c.length > 3f;
                changed += Import(c, longClip ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad,
                    longClip ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM, 0.6f, false) ? 1 : 0;
            }

            return changed;
        }

        private static bool Import(AudioClip clip, AudioClipLoadType load, AudioCompressionFormat format, float quality, bool mono)
        {
            string path = AssetDatabase.GetAssetPath(clip);
            if (!(AssetImporter.GetAtPath(path) is AudioImporter importer)) return false;
            AudioImporterSampleSettings s = importer.defaultSampleSettings;
            bool same = s.loadType == load && s.compressionFormat == format && Mathf.Approximately(s.quality, quality) && importer.forceToMono == mono
                        && importer.loadInBackground == (load == AudioClipLoadType.Streaming);
            if (same) return false;
            s.loadType = load;
            s.compressionFormat = format;
            s.quality = quality;
            s.sampleRateSetting = AudioSampleRateSetting.OptimizeSampleRate;
            importer.defaultSampleSettings = s;
            importer.forceToMono = mono;
            importer.loadInBackground = load == AudioClipLoadType.Streaming;
            importer.SetOverrideSampleSettings("Android", s);
            importer.SaveAndReimport();
            return true;
        }

        // ------------------------------------------------------------------ report

        private static void WriteReport(AudioCatalog catalog)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# Galactic Audio - chosen clips (generated by AlienDefense/Audio/1)");
            sb.AppendLine();
            sb.AppendLine("Chosen by file name, duration, channels and pack purpose. NOT auditioned by the tool - swap any clip in the catalog Inspector.");
            sb.AppendLine();
            sb.AppendLine("## Music");
            foreach (MusicEntry m in catalog.MusicEntries)
                sb.AppendLine($"- {m.Cue}: {(m.Clip != null ? AssetDatabase.GetAssetPath(m.Clip) + $" ({m.Clip.length:0.0}s, loop {m.Loop}, vol {m.Volume:0.00})" : "MISSING")}");
            sb.AppendLine();
            sb.AppendLine("## Sound events");
            foreach (AudioCue c in catalog.Cues)
                sb.AppendLine($"- `{c.Id}` [{c.Bus}{(c.Spatial ? ", 3D" : "")}] vol {c.Volume:0.00}, cooldown {c.Cooldown:0.00}s, max {c.MaxConcurrent}: " +
                              string.Join(", ", c.Clips.Where(x => x != null).Select(x => Path.GetFileName(AssetDatabase.GetAssetPath(x)) + $" ({x.length:0.00}s)")));
            sb.AppendLine();
            sb.AppendLine("## Towers");
            foreach (var t in TowerMap) sb.AppendLine($"- {t.id}: attack `{t.attack}`, impact `{t.impact ?? "-"}`, min interval {t.interval}s - {t.why}");
            if (Missing.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("## Missing clips");
                foreach (string m in Missing) sb.AppendLine("- " + m);
            }

            Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
            File.WriteAllText(ReportPath, sb.ToString());
        }
    }
}
