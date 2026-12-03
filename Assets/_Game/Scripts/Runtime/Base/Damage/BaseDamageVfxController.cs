using System;
using System.Collections.Generic;
using AlienDefense.Audio;
using AlienDefense.Base.Headquarters;
using AlienDefense.Towers;
using UnityEngine;

namespace AlienDefense.Base.Damage
{
    /// <summary>Dynamic base damage presentation. Observes the level's canonical BaseHealthService (handed over by
    /// BaseHeadquartersView, which LevelCompositionRoot already initialises in every campaign / event battle) and turns
    /// the real normalised health into a visual state:
    ///   >= 30 % Normal (nothing) / &lt; 30 % Critical / &lt;= 15 % Severe / &lt;= 5 % NearDestruction / 0 Destroyed.
    /// Burning sites (layered flame + dark smoke + embers, pre-placed on the hull by the builder) are switched on in
    /// anchor order; their emission / size ramp smoothly over TransitionSeconds (no restart per hit). Sparks fire on an
    /// irregular timer. Dome instability and machinery-light flicker use one global shader value (_AlienBaseDamage) read
    /// only by the HQ shaders - no material copies. Destruction plays once. Visual only: never touches health,
    /// collision or combat. Sleeps (enabled = false) while the base is healthy.</summary>
    public sealed class BaseDamageVfxController : MonoBehaviour, IVisualOnlyComponent
    {
        private static readonly int DamageId = Shader.PropertyToID("_AlienBaseDamage");

        [Serializable]
        public sealed class FireSite
        {
            public Transform Anchor;
            [Tooltip("Root particle system of the site (flame layers, smoke and embers are its children).")]
            public ParticleSystem Root;
        }

        [SerializeField] private BaseDamageVfxConfig _config;
        [SerializeField, Tooltip("Burning sites in activation order (most visible first).")] private FireSite[] _fireSites = Array.Empty<FireSite>();
        [SerializeField, Tooltip("Electrical failure bursts (sparks + arc children), fired on an irregular timer.")] private ParticleSystem[] _sparkSites = Array.Empty<ParticleSystem>();
        [SerializeField, Tooltip("One-shot destruction sequence (explosion, shockwave, debris...).")] private ParticleSystem _destruction;
        [SerializeField] private BaseCriticalWarningView _warning;
        [SerializeField] private AudioSource _fireAudio;

        private enum Kind { Fire, Smoke, Ember, Other }

        private struct Sys
        {
            public ParticleSystem Ps;
            public Kind Kind;
            public float Rate;
            public float Size;
            public Color ColorA, ColorB;
            public bool TwoColors;
        }

        private struct Values
        {
            public float FireRate, FireSize, SmokeRate, SmokeSize, SmokeAlpha, Ember, Shield, Lights, Vignette, Audio;
        }

        private readonly List<Sys> _systems = new List<Sys>();
        private readonly List<int> _siteOfSystem = new List<int>();
        private bool[] _siteActive = Array.Empty<bool>();
        private BaseHealthService _health;
        private BaseHeadquartersView _hq;
        private AudioService _audio;
        private BaseDamageState _state = BaseDamageState.Normal;
        private Values _current, _target;
        private float _nextSpark = -1f;
        private float _lastCriticalMessage = -999f, _lastNearMessage = -999f;
        private bool _captured, _destroyedPlayed, _battleEnded, _applyPending;

        public BaseDamageState State => _state;
        public int ActiveSites { get; private set; }
        public int DestructionPlays { get; private set; }
        public bool IsBound => _health != null;
        public BaseDamageVfxConfig Config => _config;

        private void Awake()
        {
            Capture();
            StopAllImmediate();
            enabled = false;
        }

        /// <summary>Binds to the level's base health (null detaches). Called by BaseHeadquartersView.Initialize.</summary>
        public void Initialize(BaseHealthService health, BaseHeadquartersView hq)
        {
            Unbind();
            Capture();
            _hq = hq;
            _health = health;
            _battleEnded = false;
            _destroyedPlayed = false;
            DestructionPlays = 0;
            StopAllImmediate();
            _state = BaseDamageState.Normal;
            _current = _target = default;
            if (_health == null) return;
            _health.HealthChanged += HandleHealthChanged;
            _health.Destroyed += HandleDestroyed;
            // start from the real health (a battle may begin damaged in some modes)
            Apply(_config != null ? _config.Evaluate(_health.CurrentHealth, _health.MaxHealth) : BaseDamageState.Normal, false, true);
        }

        public void SetAudio(AudioService audio) => _audio = audio;

        /// <summary>Settings > Reduced Motion: the edge warning stops pulsing.</summary>
        public void SetReducedMotion(bool reduced) => _warning?.SetReducedMotion(reduced);

        /// <summary>Victory / defeat: warnings and audio stop; burning sites keep smouldering behind the result screen.</summary>
        public void HandleBattleEnded()
        {
            _battleEnded = true;
            _warning?.SetLevel(0f);
            _target.Vignette = 0f;
            _target.Audio = 0f;
            enabled = true;
        }

        private void Unbind()
        {
            if (_health != null)
            {
                _health.HealthChanged -= HandleHealthChanged;
                _health.Destroyed -= HandleDestroyed;
            }

            _health = null;
        }

        private void HandleHealthChanged(int current, int max)
        {
            if (_config == null) return;
            BaseDamageState next = _config.Evaluate(current, max);
            if (next != _state) Apply(next, true, false);
        }

        private void HandleDestroyed() => Apply(BaseDamageState.Destroyed, true, false);

        // ------------------------------------------------------------------ state

        private void Apply(BaseDamageState next, bool announce, bool snap)
        {
            if (_config == null) return;
            if (_state == BaseDamageState.Destroyed && next != BaseDamageState.Destroyed) return; // destruction overrides everything
            BaseDamageState previous = _state;
            _state = next;
            BaseDamageStateProfile p = _config.Profile(next);
            int quality = QualitySettings.GetQualityLevel();
            float q = _config.QualityRate(quality);
            _target = new Values
            {
                FireRate = p.FireRate * q, FireSize = p.FireSize, SmokeRate = p.SmokeRate * q, SmokeSize = p.SmokeSize, SmokeAlpha = p.SmokeAlpha,
                Ember = p.EmberRate * q, Shield = p.ShieldInstability, Lights = p.EmergencyLights, Vignette = _battleEnded || next == BaseDamageState.Destroyed ? 0f : p.Vignette,
                Audio = _battleEnded || next == BaseDamageState.Destroyed ? 0f : p.FireAudio,
            };
            if (next == BaseDamageState.Normal) _target = default;

            int sites = p.FireSites;
            if (sites > 0) sites = Mathf.Min(sites, Mathf.Max(2, sites - _config.SitesRemoved(quality))); // Low keeps >= 2 fires
            SetSites(next == BaseDamageState.Normal ? 0 : sites);

            if (snap) _current = _target;
            _applyPending = true;
            _warning?.SetLevel(_target.Vignette);

            if (next == BaseDamageState.Destroyed) PlayDestruction();
            else if (announce && !_battleEnded) Announce(previous, next);

            _nextSpark = p.SparkInterval.y > 0f ? Time.time + UnityEngine.Random.Range(0.2f, Mathf.Max(0.3f, p.SparkInterval.x)) : -1f;
            enabled = true;
        }

        private void Announce(BaseDamageState previous, BaseDamageState next)
        {
            if (_warning == null || next <= previous) return; // only when getting worse
            float now = Time.time;
            if (next == BaseDamageState.NearDestruction && now - _lastNearMessage >= _config.WarningCooldown)
            {
                _lastNearMessage = now;
                _warning.ShowMessage(_config.NearDestructionMessage, _config.WarningSeconds);
            }
            else if (previous == BaseDamageState.Normal && next != BaseDamageState.NearDestruction && now - _lastCriticalMessage >= _config.WarningCooldown)
            {
                _lastCriticalMessage = now;
                _warning.ShowMessage(_config.CriticalMessage, _config.WarningSeconds);
            }
        }

        private void SetSites(int count)
        {
            ActiveSites = Mathf.Clamp(count, 0, _fireSites.Length);
            for (int i = 0; i < _fireSites.Length; i++)
            {
                bool on = i < ActiveSites;
                if (_siteActive.Length > i && _siteActive[i] == on) continue;
                if (_siteActive.Length > i) _siteActive[i] = on;
                ParticleSystem root = _fireSites[i]?.Root;
                if (root == null) continue;
                if (on)
                {
                    if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);
                    root.Play(true);
                }
                else
                {
                    root.Stop(true, ParticleSystemStopBehavior.StopEmitting); // existing flames / smoke fade out naturally
                }
            }
        }

        private void PlayDestruction()
        {
            if (_destroyedPlayed) return;
            _destroyedPlayed = true;
            DestructionPlays++;
            _warning?.SetLevel(0f);
            if (_destruction != null)
            {
                if (!_destruction.gameObject.activeSelf) _destruction.gameObject.SetActive(true);
                _destruction.Clear(true);
                _destruction.Play(true);
            }

            for (int i = 0; i < _sparkSites.Length; i++) Burst(_sparkSites[i]);
        }

        // ------------------------------------------------------------------ per frame (only while damaged / fading)

        private void Update()
        {
            float dt = Time.deltaTime;
            bool paused = Time.timeScale <= 0f;
            UpdateAudio(paused);
            if (paused) return;

            float step = dt / Mathf.Max(0.05f, _config != null ? _config.TransitionSeconds : 1f);
            bool moving = MoveValues(step);
            if (moving || _applyPending)
            {
                _applyPending = false;
                ApplyValues();
            }

            if (_nextSpark > 0f && !_battleEnded && Time.time >= _nextSpark && _config != null)
            {
                Vector2 range = _config.Profile(_state).SparkInterval;
                _nextSpark = range.y > 0f ? Time.time + UnityEngine.Random.Range(range.x, range.y) : -1f;
                if (_sparkSites.Length > 0) Burst(_sparkSites[UnityEngine.Random.Range(0, _sparkSites.Length)]);
            }

            bool idle = _state == BaseDamageState.Normal && !moving && (_fireAudio == null || !_fireAudio.isPlaying);
            if (idle)
            {
                Shader.SetGlobalFloat(DamageId, 0f);
                _hq?.SetDamageAlertFloor(0f);
                enabled = false;
            }
        }

        private bool MoveValues(float step)
        {
            bool moving = false;
            Values t = _target;
            _current.FireRate = Mv(_current.FireRate, t.FireRate, step * Mathf.Max(1f, t.FireRate), ref moving);
            _current.FireSize = Mv(_current.FireSize, t.FireSize, step * Mathf.Max(1f, t.FireSize), ref moving);
            _current.SmokeRate = Mv(_current.SmokeRate, t.SmokeRate, step * Mathf.Max(1f, t.SmokeRate), ref moving);
            _current.SmokeSize = Mv(_current.SmokeSize, t.SmokeSize, step * Mathf.Max(1f, t.SmokeSize), ref moving);
            _current.SmokeAlpha = Mv(_current.SmokeAlpha, t.SmokeAlpha, step, ref moving);
            _current.Ember = Mv(_current.Ember, t.Ember, step * Mathf.Max(1f, t.Ember), ref moving);
            _current.Shield = Mv(_current.Shield, t.Shield, step, ref moving);
            _current.Lights = Mv(_current.Lights, t.Lights, step, ref moving);
            _current.Vignette = Mv(_current.Vignette, t.Vignette, step, ref moving);
            _current.Audio = Mv(_current.Audio, t.Audio, step, ref moving);
            return moving;
        }

        private static float Mv(float from, float to, float maxDelta, ref bool moving)
        {
            if (from == to) return from;
            moving = true;
            return Mathf.MoveTowards(from, to, maxDelta);
        }

        private void ApplyValues()
        {
            for (int i = 0; i < _systems.Count; i++)
            {
                Sys s = _systems[i];
                if (s.Ps == null) continue;
                int site = _siteOfSystem[i];
                if (site >= 0 && (site >= _siteActive.Length || !_siteActive[site])) continue; // stopped sites keep their last values while fading
                ParticleSystem.EmissionModule emission = s.Ps.emission;
                ParticleSystem.MainModule main = s.Ps.main;
                switch (s.Kind)
                {
                    case Kind.Fire:
                        emission.rateOverTimeMultiplier = s.Rate * _current.FireRate;
                        main.startSizeMultiplier = s.Size * Mathf.Max(0.05f, _current.FireSize);
                        break;
                    case Kind.Smoke:
                        emission.rateOverTimeMultiplier = s.Rate * _current.SmokeRate;
                        main.startSizeMultiplier = s.Size * Mathf.Max(0.05f, _current.SmokeSize);
                        Color a = s.ColorA, b = s.ColorB;
                        a.a *= _current.SmokeAlpha;
                        b.a *= _current.SmokeAlpha;
                        main.startColor = s.TwoColors ? new ParticleSystem.MinMaxGradient(a, b) : new ParticleSystem.MinMaxGradient(a);
                        break;
                    case Kind.Ember:
                        emission.rateOverTimeMultiplier = s.Rate * _current.Ember;
                        break;
                }
            }

            Shader.SetGlobalFloat(DamageId, _current.Shield);
            _hq?.SetDamageAlertFloor(_current.Lights);
        }

        private void UpdateAudio(bool paused)
        {
            if (_fireAudio == null || _config == null || _config.FireLoop == null) return;
            if (paused)
            {
                if (_fireAudio.isPlaying) _fireAudio.Pause();
                return;
            }

            float volume = _config.FireLoopVolume * _current.Audio * (_audio != null ? _audio.SfxVolume : 1f);
            if (volume > 0.001f)
            {
                if (_fireAudio.clip != _config.FireLoop) _fireAudio.clip = _config.FireLoop;
                _fireAudio.loop = true;
                _fireAudio.volume = volume;
                if (!_fireAudio.isPlaying)
                {
                    _fireAudio.UnPause();
                    if (!_fireAudio.isPlaying) _fireAudio.Play();
                }
            }
            else if (_fireAudio.isPlaying)
            {
                _fireAudio.Stop();
            }
        }

        private static void Burst(ParticleSystem root)
        {
            if (root == null) return;
            if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);
            root.Play(true); // the burst systems have Burst emission and no loop: Play restarts one discharge
        }

        // ------------------------------------------------------------------ setup / cleanup

        private void Capture()
        {
            if (_captured) return;
            _captured = true;
            _systems.Clear();
            _siteOfSystem.Clear();
            _siteActive = new bool[_fireSites.Length];
            for (int i = 0; i < _fireSites.Length; i++)
            {
                ParticleSystem root = _fireSites[i]?.Root;
                if (root == null) continue;
                foreach (ParticleSystem ps in root.GetComponentsInChildren<ParticleSystem>(true))
                {
                    _systems.Add(Describe(ps));
                    _siteOfSystem.Add(i);
                }
            }
        }

        private static Sys Describe(ParticleSystem ps)
        {
            string n = ps.gameObject.name;
            Kind kind = n.StartsWith("Smoke", StringComparison.Ordinal) ? Kind.Smoke
                : n.StartsWith("Ember", StringComparison.Ordinal) ? Kind.Ember
                : n.StartsWith("Flame", StringComparison.Ordinal) || n.StartsWith("Glow", StringComparison.Ordinal) || n.StartsWith("Wisp", StringComparison.Ordinal) ? Kind.Fire
                : Kind.Other;
            ParticleSystem.MainModule main = ps.main;
            ParticleSystem.MinMaxGradient color = main.startColor;
            bool two = color.mode == ParticleSystemGradientMode.TwoColors;
            return new Sys
            {
                Ps = ps, Kind = kind, Rate = ps.emission.rateOverTimeMultiplier, Size = main.startSizeMultiplier,
                ColorA = two ? color.colorMin : color.color, ColorB = two ? color.colorMax : color.color, TwoColors = two,
            };
        }

        private void StopAllImmediate()
        {
            for (int i = 0; i < _fireSites.Length; i++)
            {
                ParticleSystem root = _fireSites[i]?.Root;
                if (root != null) root.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                if (_siteActive.Length > i) _siteActive[i] = false;
            }

            if (_destruction != null) _destruction.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            for (int i = 0; i < _sparkSites.Length; i++)
            {
                if (_sparkSites[i] != null) _sparkSites[i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }

            ActiveSites = 0;
            _warning?.HideImmediate();
            if (_fireAudio != null) _fireAudio.Stop();
            Shader.SetGlobalFloat(DamageId, 0f);
            _hq?.SetDamageAlertFloor(0f);
        }

        private void OnDestroy()
        {
            Unbind();
            Shader.SetGlobalFloat(DamageId, 0f);
        }

#if UNITY_EDITOR
        /// <summary>Editor preview / capture only: shows the look of a normalised health value without any BaseHealthService
        /// (no save, no progression, no gameplay). <paramref name="snap"/> skips the transition.</summary>
        public void EditorPreview(float normalized, bool snap)
        {
            Capture();
            _battleEnded = false;
            if (_config == null) return;
            BaseDamageState next = _config.Evaluate(normalized);
            if (next != BaseDamageState.Destroyed) _destroyedPlayed = false;
            if (_state == BaseDamageState.Destroyed && next != BaseDamageState.Destroyed) _state = BaseDamageState.Normal; // preview may go back up
            Apply(next, Application.isPlaying, snap);
            if (snap)
            {
                ApplyValues();
                _applyPending = false;
            }
        }

        /// <summary>Editor capture: advance every particle system of the base damage setup by <paramref name="seconds"/>.</summary>
        public void EditorSimulate(float seconds)
        {
            foreach (ParticleSystem ps in GetComponentsInChildren<ParticleSystem>(true))
            {
                if (ps.transform.parent != null && ps.transform.parent.GetComponent<ParticleSystem>() != null) continue; // roots only (withChildren)
                if (ps.isPlaying || ps.particleCount > 0) ps.Simulate(seconds, true, false, true);
            }
        }

        public void EditorSetup(BaseDamageVfxConfig config, FireSite[] sites, ParticleSystem[] sparks, ParticleSystem destruction, BaseCriticalWarningView warning, AudioSource fireAudio)
        {
            _config = config;
            _fireSites = sites ?? Array.Empty<FireSite>();
            _sparkSites = sparks ?? Array.Empty<ParticleSystem>();
            _destruction = destruction;
            _warning = warning;
            _fireAudio = fireAudio;
            _captured = false;
        }

        public FireSite[] EditorSites => _fireSites;
        public ParticleSystem[] EditorSparkSites => _sparkSites;
        public ParticleSystem EditorDestruction => _destruction;
        public BaseCriticalWarningView EditorWarning => _warning;
#endif
    }
}
