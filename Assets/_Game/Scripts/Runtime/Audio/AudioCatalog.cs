using System;
using System.Collections.Generic;
using UnityEngine;

namespace AlienDefense.Audio
{
    /// <summary>Mixing buses of the Galactic Audio system. Each bus has a design level in the catalog and follows one
    /// of the player's settings (Music bus = Music slider, every other bus = SFX slider; Master scales all).</summary>
    public enum AudioBus
    {
        Music = 0,
        UI = 1,
        Combat = 2,
        Ufo = 3,
        Enemy = 4,
        Rewards = 5,
        Ambience = 6,
    }

    /// <summary>Background music states. Menus share MainMenu; gameplay moves Preparation -> Combat -> HighIntensity / Boss
    /// on real game state, then Victory / Defeat.</summary>
    public enum MusicCue
    {
        None = 0,
        Loading = 1,
        MainMenu = 2,
        Base = 3,
        Preparation = 10,
        Combat = 11,
        HighIntensity = 12,
        Boss = 13,
        Victory = 14,
        Defeat = 15,
        EventTreasure = 20,
        EventInvasion = 21,
        Endless = 22,
        Arena = 23,
        ClanBoss = 24,
    }

    /// <summary>One sound event: a few clip variations plus how it may be played (bus, volume, pitch spread, cooldown,
    /// concurrency, priority, 2D / 3D).</summary>
    [Serializable]
    public sealed class AudioCue
    {
        public string Id;
        public AudioBus Bus = AudioBus.UI;
        public AudioClip[] Clips = Array.Empty<AudioClip>();
        [Range(0f, 1f)] public float Volume = 1f;
        [Tooltip("Random pitch range per play (keep music cues out of here: music never changes pitch).")]
        public Vector2 Pitch = new Vector2(0.97f, 1.03f);
        [Tooltip("Minimum seconds between two plays of this cue (repeat spam guard).")]
        public float Cooldown = 0.05f;
        [Tooltip("At most this many voices of this cue at once.")]
        public int MaxConcurrent = 3;
        [Tooltip("0 = most important, 256 = least (Unity AudioSource priority).")]
        [Range(0, 256)] public int Priority = 128;
        [Tooltip("Played in the world (towers, enemies, UFO) - needs a position.")]
        public bool Spatial;
        [Range(0f, 1f)] public float SpatialBlend = 0.65f;
        public float MinDistance = 15f;
        public float MaxDistance = 80f;
    }

    [Serializable]
    public sealed class MusicEntry
    {
        public MusicCue Cue;
        public AudioClip Clip;
        [Range(0f, 1f)] public float Volume = 1f;
        public bool Loop = true;
    }

    [Serializable]
    public sealed class BusLevel
    {
        public AudioBus Bus;
        [Range(0f, 1f)] public float Level = 1f;
    }

    /// <summary>Per-tower sound set, chosen from the tower's real attack (cue ids from this catalog).</summary>
    [Serializable]
    public sealed class TowerAudioProfile
    {
        public string TowerId;
        public string Attack;
        public string Impact;
        [Tooltip("Same tower: at most one attack sound this often (multi-barrel volleys read as one shot).")]
        public float MinInterval = 0.08f;
    }

    /// <summary>Data side of the Galactic Audio system: every sound event, music state, bus level and tower profile by id.
    /// Built by AlienDefense/Audio/1. Build Galactic Audio Catalog; code only ever names ids (AudioIds).</summary>
    [CreateAssetMenu(fileName = "GalacticAudioCatalog", menuName = "AlienDefense/Audio/Galactic Audio Catalog")]
    public sealed class AudioCatalog : ScriptableObject
    {
        [SerializeField] private AudioCue[] _cues = Array.Empty<AudioCue>();
        [SerializeField] private MusicEntry[] _music = Array.Empty<MusicEntry>();
        [SerializeField] private BusLevel[] _buses = Array.Empty<BusLevel>();
        [SerializeField] private TowerAudioProfile[] _towers = Array.Empty<TowerAudioProfile>();
        [SerializeField] private TowerAudioProfile _defaultTower = new TowerAudioProfile();
        [Tooltip("Crossfade between music states, seconds.")]
        [SerializeField] private float _musicFade = 1.5f;

        private Dictionary<string, AudioCue> _byId;

        public IReadOnlyList<AudioCue> Cues => _cues;
        public IReadOnlyList<MusicEntry> MusicEntries => _music;
        public IReadOnlyList<TowerAudioProfile> TowerProfiles => _towers;
        public float MusicFade => _musicFade;

        public AudioCue Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (_byId == null)
            {
                _byId = new Dictionary<string, AudioCue>(_cues.Length);
                foreach (AudioCue c in _cues)
                {
                    if (c != null && !string.IsNullOrEmpty(c.Id)) _byId[c.Id] = c;
                }
            }

            return _byId.TryGetValue(id, out AudioCue cue) ? cue : null;
        }

        public MusicEntry Music(MusicCue cue)
        {
            foreach (MusicEntry m in _music)
            {
                if (m != null && m.Cue == cue) return m;
            }

            return null;
        }

        public float BusDesignLevel(AudioBus bus)
        {
            foreach (BusLevel b in _buses)
            {
                if (b != null && b.Bus == bus) return b.Level;
            }

            return 1f;
        }

        public TowerAudioProfile Tower(string towerId)
        {
            foreach (TowerAudioProfile p in _towers)
            {
                if (p != null && p.TowerId == towerId) return p;
            }

            return _defaultTower;
        }

        private void OnValidate() => _byId = null;
    }
}
