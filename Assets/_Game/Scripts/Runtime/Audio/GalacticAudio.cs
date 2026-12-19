using System;
using System.Collections.Generic;
using UnityEngine;

namespace AlienDefense.Audio
{
    /// <summary>The app-wide Galactic Audio engine, created once by ApplicationCompositionRoot on its DontDestroyOnLoad
    /// object and handed out through ApplicationServices (never a static accessor).
    ///  * Music: two sources, crossfaded on unscaled time; asking for the cue already playing never restarts it; music
    ///    keeps its pitch at x2 game speed and keeps playing while a battle is paused.
    ///  * SFX: fixed pools (2D for UI / rewards, 3D for the world) created once - no AudioSource per sound. Every play
    ///    goes through the cue's cooldown, max-concurrency and priority (a full pool steals the least important voice).
    ///  * Loops (UFO hover, tractor beam): a small pool of looping sources with fade in / out and an optional driver
    ///    (engine pitch follows the UFO's real speed).
    ///  * Buses: catalog design level x player setting (Music slider for music, SFX slider for the rest) x Master.
    ///    Implemented here instead of an AudioMixer asset (Unity has no public API to author one from code); every voice
    ///    is tagged with its bus, so ducking and pause work per bus.
    ///  * Battle pause pauses world sounds only; app background (Android focus loss) pauses everything.</summary>
    public sealed class GalacticAudio : MonoBehaviour
    {
        private const int Pool2D = 10, Pool3D = 16, LoopPool = 6;

        private sealed class Voice
        {
            public AudioSource Source;
            public string CueId;
            public AudioBus Bus;
            public float EndTime;
            public int Priority;
            public bool PausedByBattle;
        }

        public sealed class Loop
        {
            internal AudioSource Source;
            internal AudioCue Cue;
            internal float Fade;          // 0..1 current fade
            internal float FadeTarget;    // 0 or 1
            internal float FadeSpeed;
            internal Func<float> Volume01; // optional driver (0..1 extra volume factor)
            internal Func<float> Pitch;    // optional driver (absolute pitch)
            internal bool PausedByBattle;
            public bool IsPlaying => Source != null && Source.isPlaying && FadeTarget > 0f;

            public void Drive(Func<float> volume01, Func<float> pitch)
            {
                Volume01 = volume01;
                Pitch = pitch;
            }
        }

        private AudioCatalog _catalog;
        private AudioSource _musicA, _musicB;
        private bool _aIsCurrent = true;
        private MusicCue _musicCue = MusicCue.None;
        private float _musicFadeT = 1f, _musicFadeTime = 1.5f;
        private float _musicVolumeCurrent, _musicVolumePrevious;
        private readonly List<Voice> _voices2D = new List<Voice>(Pool2D);
        private readonly List<Voice> _voices3D = new List<Voice>(Pool3D);
        private readonly List<Loop> _loops = new List<Loop>(LoopPool);
        private readonly Dictionary<string, float> _lastPlay = new Dictionary<string, float>();
        private readonly List<Action<float>> _tickers = new List<Action<float>>();
        private float _master = 1f, _music = 1f, _sfx = 1f;
        private float _duck = 1f, _duckTarget = 1f, _duckUntil;
        private bool _battlePaused;

        public AudioCatalog Catalog => _catalog;
        public MusicCue CurrentMusic => _musicCue;
        public bool BattlePaused => _battlePaused;

        /// <summary>Counts for QA / tests: voices currently sounding.</summary>
        public int ActiveVoiceCount
        {
            get
            {
                int n = 0;
                float now = Time.unscaledTime;
                foreach (Voice v in _voices2D) if (v.CueId != null && v.EndTime > now) n++;
                foreach (Voice v in _voices3D) if (v.CueId != null && v.EndTime > now) n++;
                return n;
            }
        }

        public void Configure(AudioCatalog catalog)
        {
            _catalog = catalog;
            if (_musicA != null) return;
            _musicA = NewSource("Music_A", false);
            _musicB = NewSource("Music_B", false);
            for (int i = 0; i < Pool2D; i++) _voices2D.Add(new Voice { Source = NewSource("Sfx2D_" + i, false) });
            for (int i = 0; i < Pool3D; i++) _voices3D.Add(new Voice { Source = NewSource("Sfx3D_" + i, true) });
            for (int i = 0; i < LoopPool; i++) _loops.Add(new Loop { Source = NewSource("Loop_" + i, false) });
            AlienDefense.UI.UiPressScale.AnyPressed += HandleButtonPressed;
            AlienDefense.UI.Kit.UiPressScale.AnyPressed += HandleButtonPressed;
        }

        /// <summary>Every kit button press: a click, or a soft cancel tone when the button cannot act (locked / unaffordable).</summary>
        private void HandleButtonPressed(Component button, bool interactable) => Play(interactable ? AudioIds.UiClick : AudioIds.UiCancel);

        private void OnDestroy()
        {
            AlienDefense.UI.UiPressScale.AnyPressed -= HandleButtonPressed;
            AlienDefense.UI.Kit.UiPressScale.AnyPressed -= HandleButtonPressed;
        }

        private AudioSource NewSource(string name, bool spatial)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.dopplerLevel = 0f;
            s.spatialBlend = spatial ? 0.65f : 0f;
            s.rolloffMode = AudioRolloffMode.Linear;
            return s;
        }

        // ------------------------------------------------------------------ settings / buses

        /// <summary>Player settings (0 = muted). Applied to every bus at once.</summary>
        public void SetVolumes(float master, float music, float sfx)
        {
            _master = Mathf.Clamp01(master);
            _music = Mathf.Clamp01(music);
            _sfx = Mathf.Clamp01(sfx);
            ApplyMusicVolumes();
        }

        public float BusVolume(AudioBus bus)
        {
            float design = _catalog != null ? _catalog.BusDesignLevel(bus) : 1f;
            float setting = bus == AudioBus.Music ? _music : _sfx;
            float duck = bus == AudioBus.Music || bus == AudioBus.Ambience || bus == AudioBus.Combat || bus == AudioBus.Enemy ? _duck : 1f;
            return design * setting * _master * duck;
        }

        /// <summary>Lowers music, ambience and combat for a moment (boss warning, victory, big reward).</summary>
        public void Duck(float to, float seconds)
        {
            _duckTarget = Mathf.Clamp01(to);
            _duckUntil = Time.unscaledTime + Mathf.Max(0.1f, seconds);
        }

        // ------------------------------------------------------------------ music

        public void PlayMusic(MusicCue cue)
        {
            if (cue == _musicCue || _catalog == null || _musicA == null) return; // never restart the track already playing
            MusicEntry entry = _catalog.Music(cue);
            _musicCue = cue;
            AudioSource next = _aIsCurrent ? _musicB : _musicA;
            _aIsCurrent = !_aIsCurrent;
            _musicFadeTime = Mathf.Max(0.05f, _catalog.MusicFade);
            _musicFadeT = 0f;
            _musicVolumePrevious = _musicVolumeCurrent;
            if (entry == null || entry.Clip == null)
            {
                next.Stop();
                next.clip = null;
                _musicVolumeCurrent = 0f;
                return;
            }

            next.clip = entry.Clip;
            next.loop = entry.Loop;
            next.pitch = 1f;
            next.volume = 0f;
            next.Play();
            _musicVolumeCurrent = entry.Volume;
        }

        public void StopMusic() => PlayMusic(MusicCue.None);

        private void ApplyMusicVolumes()
        {
            if (_musicA == null) return;
            float bus = BusVolume(AudioBus.Music);
            float t = Mathf.Clamp01(_musicFadeT);
            AudioSource current = _aIsCurrent ? _musicA : _musicB, previous = _aIsCurrent ? _musicB : _musicA;
            current.volume = _musicVolumeCurrent * t * bus;
            previous.volume = _musicVolumePrevious * (1f - t) * bus;
            if (t >= 1f && previous.isPlaying) previous.Stop();
        }

        // ------------------------------------------------------------------ one-shots

        public bool Play(string id) => PlayInternal(id, null);

        public bool PlayAt(string id, Vector3 position) => PlayInternal(id, position);

        private bool PlayInternal(string id, Vector3? position)
        {
            AudioCue cue = _catalog != null ? _catalog.Find(id) : null;
            if (cue == null || cue.Clips == null || cue.Clips.Length == 0) return false;
            if (_battlePaused && cue.Bus != AudioBus.UI && cue.Bus != AudioBus.Rewards && cue.Bus != AudioBus.Music) return false;
            float now = Time.unscaledTime;
            if (_lastPlay.TryGetValue(cue.Id, out float last) && now - last < cue.Cooldown) return false;
            bool spatial = cue.Spatial && position.HasValue;
            List<Voice> pool = spatial ? _voices3D : _voices2D;
            if (CountPlaying(pool, cue.Id, now) >= Mathf.Max(1, cue.MaxConcurrent)) return false;
            Voice voice = PickVoice(pool, cue.Priority, now);
            if (voice == null) return false;
            AudioClip clip = cue.Clips[UnityEngine.Random.Range(0, cue.Clips.Length)];
            if (clip == null) return false;

            AudioSource s = voice.Source;
            s.Stop();
            s.clip = clip;
            s.priority = cue.Priority;
            s.pitch = UnityEngine.Random.Range(Mathf.Min(cue.Pitch.x, cue.Pitch.y), Mathf.Max(cue.Pitch.x, cue.Pitch.y));
            s.volume = cue.Volume * BusVolume(cue.Bus);
            if (spatial)
            {
                s.transform.position = position.Value;
                s.spatialBlend = cue.SpatialBlend;
                s.minDistance = cue.MinDistance;
                s.maxDistance = Mathf.Max(cue.MinDistance + 1f, cue.MaxDistance);
            }

            s.Play();
            voice.CueId = cue.Id;
            voice.Bus = cue.Bus;
            voice.Priority = cue.Priority;
            voice.EndTime = now + clip.length / Mathf.Max(0.1f, s.pitch);
            voice.PausedByBattle = false;
            _lastPlay[cue.Id] = now;
            return true;
        }

        private static int CountPlaying(List<Voice> pool, string id, float now)
        {
            int n = 0;
            foreach (Voice v in pool) if (v.CueId == id && v.EndTime > now) n++;
            return n;
        }

        /// <summary>A free voice, else the least important one that is not more important than the new sound.</summary>
        private static Voice PickVoice(List<Voice> pool, int priority, float now)
        {
            Voice steal = null;
            foreach (Voice v in pool)
            {
                if (v.CueId == null || v.EndTime <= now) return v;
                if (v.Priority >= priority && (steal == null || v.Priority > steal.Priority || (v.Priority == steal.Priority && v.EndTime < steal.EndTime))) steal = v;
            }

            return steal;
        }

        // ------------------------------------------------------------------ loops

        /// <summary>Starts a looping cue on a pooled source with a fade-in. Null when the cue or a free loop source is missing.</summary>
        public Loop StartLoop(string id, float fadeSeconds = 0.25f)
        {
            AudioCue cue = _catalog != null ? _catalog.Find(id) : null;
            if (cue == null || cue.Clips == null || cue.Clips.Length == 0 || cue.Clips[0] == null) return null;
            Loop loop = null;
            foreach (Loop l in _loops)
            {
                if (l.Cue == null) { loop = l; break; }
            }

            if (loop == null) return null;
            loop.Cue = cue;
            loop.Fade = 0f;
            loop.FadeTarget = 1f;
            loop.FadeSpeed = 1f / Mathf.Max(0.01f, fadeSeconds);
            loop.Volume01 = null;
            loop.Pitch = null;
            loop.PausedByBattle = false;
            AudioSource s = loop.Source;
            s.clip = cue.Clips[0];
            s.loop = true;
            s.pitch = 1f;
            s.volume = 0f;
            s.priority = cue.Priority;
            s.time = UnityEngine.Random.Range(0f, Mathf.Max(0f, s.clip.length - 0.1f)); // no identical phase on restart
            s.Play();
            return loop;
        }

        /// <summary>Fades the loop out and frees its source (safe with null / already stopped).</summary>
        public void StopLoop(Loop loop, float fadeSeconds = 0.3f)
        {
            if (loop == null || loop.Cue == null) return;
            loop.FadeTarget = 0f;
            loop.FadeSpeed = 1f / Mathf.Max(0.01f, fadeSeconds);
        }

        // ------------------------------------------------------------------ battle lifecycle

        /// <summary>Battle pause: world sounds (combat, enemy, UFO loops) pause; music, UI and rewards go on.</summary>
        public void SetBattlePaused(bool paused)
        {
            if (_battlePaused == paused) return;
            _battlePaused = paused;
            foreach (Voice v in _voices3D) PauseVoice(v, paused);
            foreach (Voice v in _voices2D)
            {
                if (v.Bus != AudioBus.UI && v.Bus != AudioBus.Rewards) PauseVoice(v, paused);
            }

            foreach (Loop l in _loops)
            {
                if (l.Cue == null) continue;
                if (paused && l.Source.isPlaying) { l.Source.Pause(); l.PausedByBattle = true; }
                else if (!paused && l.PausedByBattle) { l.Source.UnPause(); l.PausedByBattle = false; }
            }
        }

        private static void PauseVoice(Voice v, bool paused)
        {
            if (paused && v.Source.isPlaying) { v.Source.Pause(); v.PausedByBattle = true; }
            else if (!paused && v.PausedByBattle) { v.Source.UnPause(); v.PausedByBattle = false; }
        }

        /// <summary>Scene change / battle end: every world voice and loop stops at once, music stays.</summary>
        public void StopWorldSounds()
        {
            foreach (Voice v in _voices3D) { v.Source.Stop(); v.CueId = null; v.PausedByBattle = false; }
            foreach (Voice v in _voices2D)
            {
                if (v.Bus == AudioBus.UI || v.Bus == AudioBus.Rewards) continue;
                v.Source.Stop();
                v.CueId = null;
                v.PausedByBattle = false;
            }

            foreach (Loop l in _loops) Release(l);
            _battlePaused = false;
        }

        /// <summary>Per-frame callbacks for audio drivers that live outside a MonoBehaviour (battle director). Unscaled dt.</summary>
        public void AddTicker(Action<float> tick)
        {
            if (tick != null && !_tickers.Contains(tick)) _tickers.Add(tick);
        }

        public void RemoveTicker(Action<float> tick) => _tickers.Remove(tick);

        private static void Release(Loop l)
        {
            if (l.Source != null) { l.Source.Stop(); l.Source.clip = null; }
            l.Cue = null;
            l.Volume01 = null;
            l.Pitch = null;
            l.PausedByBattle = false;
        }

        // ------------------------------------------------------------------ frame

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float now = Time.unscaledTime;
            if (now > _duckUntil) _duckTarget = 1f;
            _duck = Mathf.MoveTowards(_duck, _duckTarget, dt * 2.5f);
            if (_musicFadeT < 1f) _musicFadeT += dt / _musicFadeTime;
            ApplyMusicVolumes();

            foreach (Loop l in _loops)
            {
                if (l.Cue == null || l.PausedByBattle) continue;
                l.Fade = Mathf.MoveTowards(l.Fade, l.FadeTarget, dt * l.FadeSpeed);
                if (l.FadeTarget <= 0f && l.Fade <= 0f)
                {
                    Release(l);
                    continue;
                }

                float drive = l.Volume01 != null ? Mathf.Clamp01(l.Volume01()) : 1f;
                l.Source.volume = l.Cue.Volume * BusVolume(l.Cue.Bus) * l.Fade * drive;
                if (l.Pitch != null) l.Source.pitch = Mathf.Clamp(l.Pitch(), 0.5f, 2f);
            }

            for (int i = _tickers.Count - 1; i >= 0; i--)
            {
                if (i < _tickers.Count) _tickers[i]?.Invoke(dt);
            }
        }

        /// <summary>Android: losing focus (call, home button) pauses every source; coming back resumes them.</summary>
        private void OnApplicationPause(bool paused) => AudioListener.pause = paused;
    }
}
