using System;
using System.Collections.Generic;
using AlienDefense.Core;
using AlienDefense.Enemies;
using AlienDefense.UI;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.Levels
{
    /// <summary>Level 05 "Abyssal Defense Alert" + level announcements, all through one LevelAlertBanner:
    /// - Opening: the level title once combat starts ("ABYSSAL NEXUS" / "The city is under invasion!").
    /// - Mini bosses: "MINI BOSS: CORAL TITAN" etc. the first time each one appears (rank MiniBoss, by display name).
    /// - Multi-lane alert: every CheckInterval, lanes whose enemies are within DangerRadius of the base are "under
    ///   attack" (at least MinEnemiesPerLane). When MinLanes or more are, and the alert is off cooldown, the base fence
    ///   lights switch to the alert colour and those lanes' minimap lines flash red for AlertSeconds (no text banner
    ///   since 2026-11-28 - user request). Cooldown keeps it from spamming.
    /// Polls the EnemyRegistry a few times per second (no per-frame allocation).</summary>
    public sealed class AbyssalDefenseAlert : MonoBehaviour, ILevelMechanic
    {
        [SerializeField]
        private LevelAlertBanner _banner;

        [SerializeField]
        private string _title = "ABYSSAL NEXUS";

        [SerializeField]
        private string _subtitle = "The underwater city is under invasion!";

        [Tooltip("Seconds the alert beacons flash with the opening title (the city's security switching to alert). 0 = off.")]
        [SerializeField, Min(0f)]
        private float _introAlertSeconds = 5f;

        [SerializeField, Min(0.5f)]
        private float _checkInterval = 0.5f;

        [SerializeField, Min(5f)]
        private float _dangerRadius = 42f;

        [SerializeField, Min(1)]
        private int _minEnemiesPerLane = 2;

        [SerializeField, Min(2)]
        private int _minLanes = 3;

        [SerializeField, Min(1f)]
        private float _alertSeconds = 6f;

        [SerializeField, Min(5f)]
        private float _cooldownSeconds = 35f;

        [Tooltip("Base fence / core glow renderers: shown in the alert colour while the alert is on.")]
        [SerializeField]
        private Renderer[] _alertLights = Array.Empty<Renderer>();

        [Tooltip("Minimap line of each route (index = route index).")]
        [SerializeField]
        private Graphic[] _minimapLanes = Array.Empty<Graphic>();

        [SerializeField]
        private Color _laneAlertColor = new Color(1f, 0.25f, 0.3f, 1f);

        private LevelMechanicContext _context;
        private readonly HashSet<string> _announced = new HashSet<string>();
        private int[] _perLane = Array.Empty<int>();
        private Color[] _laneColors = Array.Empty<Color>();
        private bool[] _laneFlashing = Array.Empty<bool>();
        private bool _titleShown;
        private float _check;
        private float _cooldown;
        private float _alertLeft;
        private float _blink;

        public void Initialize(LevelMechanicContext context)
        {
            _context = context;
            int paths = context.Waves != null ? context.Waves.PathCount : 0;
            _perLane = new int[paths];
            _laneFlashing = new bool[_minimapLanes.Length];
            _laneColors = new Color[_minimapLanes.Length];
            for (int i = 0; i < _minimapLanes.Length; i++)
            {
                _laneColors[i] = _minimapLanes[i] != null ? _minimapLanes[i].color : Color.white;
            }

            SetLights(false);
        }

        private void Update()
        {
            if (_context == null || !_context.IsPlaying)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (!_titleShown && _context.CombatElapsed > 0.5f)
            {
                _titleShown = true;
                _banner?.Show(_title, _subtitle, new Color(0.45f, 0.95f, 1f), 4f, 3);
                if (_introAlertSeconds > 0f && _alertLeft <= 0f)
                {
                    // opening beat: the city's security switches to alert while the title is up
                    _alertLeft = _introAlertSeconds;
                    _blink = 0f;
                    SetLights(true);
                }
            }

            _cooldown -= dt;
            if (_alertLeft > 0f)
            {
                _alertLeft -= dt;
                _blink += dt;
                bool on = Mathf.Repeat(_blink, 0.5f) < 0.3f;
                for (int i = 0; i < _minimapLanes.Length; i++)
                {
                    if (_minimapLanes[i] != null && _laneFlashing[i])
                    {
                        _minimapLanes[i].color = on ? _laneAlertColor : _laneColors[i];
                    }
                }

                if (_alertLeft <= 0f)
                {
                    EndAlert();
                }
            }

            _check -= dt;
            if (_check > 0f)
            {
                return;
            }

            _check = _checkInterval;
            Scan();
        }

        private void Scan()
        {
            Array.Clear(_perLane, 0, _perLane.Length);
            float r2 = _dangerRadius * _dangerRadius;
            EnemyRegistry enemies = _context.Enemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyController enemy = enemies.GetAt(i);
                if (enemy == null)
                {
                    continue;
                }

                if (enemy.Rank == EnemyRank.MiniBoss && enemy.Definition != null && _announced.Add(enemy.Definition.Id))
                {
                    _banner?.Show("MINI BOSS: " + enemy.Definition.DisplayName.ToUpperInvariant(), "Focus your towers on it!",
                        new Color(1f, 0.55f, 0.85f), 3.2f, 2);
                }

                Vector3 d = enemy.transform.position - _context.BasePoint;
                d.y = 0f;
                if (d.sqrMagnitude > r2 || enemy.Movement == null)
                {
                    continue;
                }

                int lane = LaneOf(enemy.Movement.Path);
                if (lane >= 0)
                {
                    _perLane[lane]++;
                }
            }

            int lanes = 0;
            for (int l = 0; l < _perLane.Length; l++)
            {
                if (_perLane[l] >= _minEnemiesPerLane)
                {
                    lanes++;
                }
            }

            if (lanes >= _minLanes && _cooldown <= 0f && _alertLeft <= 0f)
            {
                StartAlert(lanes);
            }
        }

        private int LaneOf(EnemyPath3D path)
        {
            for (int l = 0; l < _perLane.Length; l++)
            {
                if (_context.Waves.GetPath(l) == path)
                {
                    return l;
                }
            }

            return -1;
        }

        private void StartAlert(int lanes)
        {
            _alertLeft = _alertSeconds;
            _cooldown = _cooldownSeconds;
            _blink = 0f;
            for (int i = 0; i < _laneFlashing.Length; i++)
            {
                _laneFlashing[i] = i < _perLane.Length && _perLane[i] >= _minEnemiesPerLane;
            }

            SetLights(true);
            // no "MULTIPLE LANES UNDER ATTACK!" banner any more (user request 2026-11-28): the fence lights and the flashing
            // minimap lanes carry the alert without covering the battlefield
        }

        private void EndAlert()
        {
            for (int i = 0; i < _minimapLanes.Length; i++)
            {
                if (_minimapLanes[i] != null)
                {
                    _minimapLanes[i].color = _laneColors[i];
                }

                _laneFlashing[i] = false;
            }

            SetLights(false);
        }

        private void SetLights(bool on)
        {
            foreach (Renderer r in _alertLights)
            {
                if (r != null)
                {
                    r.enabled = on;
                }
            }
        }
    }
}
