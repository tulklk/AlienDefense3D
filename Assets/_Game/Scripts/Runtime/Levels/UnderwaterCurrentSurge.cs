using System;
using System.Collections.Generic;
using AlienDefense.Core;
using AlienDefense.Enemies;
using AlienDefense.UI;
using UnityEngine;

namespace AlienDefense.Levels
{
    /// <summary>Level 05 "Underwater Current Surge": at scheduled combat times one lane gets a strong current. The
    /// player is warned (banner + the lane's current arrows blink) WarningSeconds before; then regular enemies walking
    /// that lane move faster for DurationSeconds and the arrows glow steadily; then everything returns to normal.
    ///
    /// Speed uses EnemyMovement.SetBehaviorSpeedMultiplier, reset to 1 when the surge ends (and by EnemyMovement itself
    /// when a pooled enemy is reused), so no buff can stay forever. Only EnemyRank.Normal is pushed - mini bosses and
    /// the final boss keep their own pace (the boss uses that multiplier for its phase two). One lane at a time; the UFO
    /// is never affected. Time = the invasion's combat clock (LevelMechanicContext.CombatElapsed).</summary>
    public sealed class UnderwaterCurrentSurge : MonoBehaviour, ILevelMechanic
    {
        [Serializable]
        public sealed class Surge
        {
            [Min(0f)] public float Time;
            [Min(0)] public int PathIndex;
            public string LaneLabel = "Lane";
        }

        [Serializable]
        public sealed class LaneArrows
        {
            [Min(0)] public int PathIndex;
            public Renderer[] Renderers = Array.Empty<Renderer>();
        }

        [SerializeField]
        private Surge[] _schedule = Array.Empty<Surge>();

        [SerializeField]
        private LaneArrows[] _arrows = Array.Empty<LaneArrows>();

        [SerializeField]
        private LevelAlertBanner _banner;

        [SerializeField, Min(1f)]
        private float _warningSeconds = 9f;

        [SerializeField, Min(1f)]
        private float _durationSeconds = 14f;

        [SerializeField, Range(1f, 2f)]
        private float _speedMultiplier = 1.35f;

        [SerializeField, Min(0.05f)]
        private float _tickInterval = 0.25f;

        private LevelMechanicContext _context;
        private readonly List<EnemyController> _pushed = new List<EnemyController>(64);
        private int _next;
        private int _active = -1;
        private float _activeUntil;
        private bool _warned;
        private float _tick;
        private float _blink;

        public void Initialize(LevelMechanicContext context)
        {
            _context = context;
            _next = 0;
            _active = -1;
            SetArrows(-1, false);
        }

        private void Update()
        {
            if (_context == null || !_context.IsPlaying)
            {
                return;
            }

            float now = _context.CombatElapsed;
            if (_active < 0 && _next < _schedule.Length)
            {
                Surge s = _schedule[_next];
                if (!_warned && now >= s.Time - _warningSeconds)
                {
                    _warned = true;
                    _banner?.Show("CURRENT SURGE INCOMING", s.LaneLabel + " - enemies will speed up", new Color(0.35f, 0.95f, 1f), 3.2f, 1);
                }

                if (_warned)
                {
                    _blink += Time.deltaTime;
                    SetArrows(s.PathIndex, Mathf.Repeat(_blink, 0.6f) < 0.35f);
                }

                if (now >= s.Time)
                {
                    _active = _next;
                    _activeUntil = now + _durationSeconds;
                    _next++;
                    _warned = false;
                    SetArrows(s.PathIndex, true);
                    _banner?.Show("CURRENT SURGE!", s.LaneLabel, new Color(0.2f, 0.85f, 1f), 2.4f, 1);
                }
            }

            if (_active < 0)
            {
                return;
            }

            _tick -= Time.deltaTime;
            if (_tick <= 0f)
            {
                _tick = _tickInterval;
                Push(_schedule[_active].PathIndex);
            }

            if (now >= _activeUntil || _context.Waves.CurrentState != AlienDefense.Waves.WaveState.Spawning)
            {
                Release();
                SetArrows(-1, false);
                _active = -1;
                _blink = 0f;
            }
        }

        private void Push(int pathIndex)
        {
            EnemyPath3D path = _context.Waves.GetPath(pathIndex);
            EnemyRegistry enemies = _context.Enemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyController enemy = enemies.GetAt(i);
                if (enemy == null || enemy.Rank != EnemyRank.Normal || enemy.Movement == null || enemy.Movement.Path != path)
                {
                    continue;
                }

                if (!_pushed.Contains(enemy))
                {
                    enemy.Movement.SetBehaviorSpeedMultiplier(_speedMultiplier);
                    _pushed.Add(enemy);
                }
            }
        }

        private void Release()
        {
            for (int i = 0; i < _pushed.Count; i++)
            {
                EnemyController enemy = _pushed[i];
                // still the same walker on the lane (a pooled enemy re-initialised elsewhere is already back to 1)
                if (enemy != null && enemy.isActiveAndEnabled && enemy.Rank == EnemyRank.Normal && enemy.Movement != null)
                {
                    enemy.Movement.SetBehaviorSpeedMultiplier(1f);
                }
            }

            _pushed.Clear();
        }

        private void SetArrows(int pathIndex, bool on)
        {
            foreach (LaneArrows lane in _arrows)
            {
                bool visible = on && lane.PathIndex == pathIndex;
                foreach (Renderer r in lane.Renderers)
                {
                    if (r != null && r.enabled != visible)
                    {
                        r.enabled = visible;
                    }
                }
            }
        }

        private void OnDisable()
        {
            Release();
        }
    }
}
