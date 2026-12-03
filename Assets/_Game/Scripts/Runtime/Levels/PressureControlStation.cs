using AlienDefense.Combat;
using AlienDefense.Core;
using AlienDefense.Enemies;
using AlienDefense.UI;
using UnityEngine;

namespace AlienDefense.Levels
{
    /// <summary>Level 05 "Pressure Control Station": a pump platform beside one lane. When the UFO hovers over it
    /// (within ActivationRadius on the ground plane) for ChargeSeconds while it is ready, it fires a pressure wave:
    /// every enemy on its lane within WaveRadius gets the station's slow status (a normal timed status, so mini bosses
    /// and the boss resist it through EnemyStatusController's rank rules and nothing can be locked for good). Then it
    /// cools down for CooldownSeconds. No button, no currency - the UFO just parks on the pad. Visuals: ready / cooldown
    /// lights, a charge ring that grows while the UFO waits, an expanding wave ring.</summary>
    public sealed class PressureControlStation : MonoBehaviour, ILevelMechanic
    {
        [SerializeField, Min(0)]
        private int _pathIndex;

        [SerializeField]
        private string _laneLabel = "Lane";

        [SerializeField]
        private StatusEffectDefinition _slow;

        [SerializeField, Min(0.5f)]
        private float _activationRadius = 4.5f;

        [SerializeField, Min(0.1f)]
        private float _chargeSeconds = 1.0f;

        [SerializeField, Min(1f)]
        private float _waveRadius = 22f;

        [SerializeField, Min(1f)]
        private float _cooldownSeconds = 30f;

        [SerializeField]
        private Renderer[] _readyLights = System.Array.Empty<Renderer>();

        [SerializeField]
        private Renderer[] _cooldownLights = System.Array.Empty<Renderer>();

        [SerializeField]
        private Transform _chargeRing;

        [SerializeField]
        private Transform _waveRing;

        [SerializeField]
        private LevelAlertBanner _banner;

        private LevelMechanicContext _context;
        private float _charge;
        private float _cooldown;
        private float _wave = -1f;
        private bool _readyShown = true;

        public bool IsReady => _cooldown <= 0f;

        public void Initialize(LevelMechanicContext context)
        {
            _context = context;
            _cooldown = 0f;
            _readyShown = false;
            SetReady(true);
            if (_chargeRing != null)
            {
                _chargeRing.localScale = Vector3.zero;
            }

            if (_waveRing != null)
            {
                _waveRing.gameObject.SetActive(false);
            }
        }

        private void Update()
        {
            if (_context == null)
            {
                return;
            }

            float dt = Time.deltaTime;
            UpdateWave(dt);
            if (!_context.IsPlaying)
            {
                return;
            }

            if (_cooldown > 0f)
            {
                _cooldown -= dt;
                if (_cooldown <= 0f)
                {
                    SetReady(true);
                }

                return;
            }

            bool hovering = false;
            if (_context.Player != null)
            {
                Vector3 d = _context.Player.position - transform.position;
                d.y = 0f;
                hovering = d.sqrMagnitude <= _activationRadius * _activationRadius;
            }

            _charge = hovering ? _charge + dt : Mathf.Max(0f, _charge - dt * 2f);
            if (_chargeRing != null)
            {
                float t = Mathf.Clamp01(_charge / _chargeSeconds);
                _chargeRing.localScale = new Vector3(t, 1f, t);
            }

            if (_charge >= _chargeSeconds)
            {
                Fire();
            }
        }

        private void Fire()
        {
            _charge = 0f;
            _cooldown = _cooldownSeconds;
            SetReady(false);
            if (_chargeRing != null)
            {
                _chargeRing.localScale = Vector3.zero;
            }

            int slowed = 0;
            EnemyPath3D path = _context.Waves.GetPath(_pathIndex);
            float r2 = _waveRadius * _waveRadius;
            for (int i = 0; i < _context.Enemies.Count; i++)
            {
                EnemyController enemy = _context.Enemies.GetAt(i);
                if (enemy == null || enemy.Movement == null || enemy.Movement.Path != path || enemy.StatusController == null)
                {
                    continue;
                }

                Vector3 d = enemy.transform.position - transform.position;
                d.y = 0f;
                if (d.sqrMagnitude <= r2)
                {
                    enemy.StatusController.ApplyStatus(_slow, gameObject);
                    slowed++;
                }
            }

            _wave = 0f;
            if (_waveRing != null)
            {
                _waveRing.gameObject.SetActive(true);
            }

            _banner?.Show("PRESSURE WAVE!", _laneLabel + (slowed > 0 ? " - " + slowed + " enemies slowed" : " - lane flooded"),
                new Color(0.45f, 0.9f, 1f), 2.2f, 0);
        }

        private void UpdateWave(float dt)
        {
            if (_wave < 0f || _waveRing == null)
            {
                return;
            }

            _wave += dt;
            float t = Mathf.Clamp01(_wave / 0.9f);
            float s = Mathf.Lerp(1f, _waveRadius, 1f - (1f - t) * (1f - t));
            _waveRing.localScale = new Vector3(s, 1f, s);
            if (t >= 1f)
            {
                _wave = -1f;
                _waveRing.gameObject.SetActive(false);
            }
        }

        private void SetReady(bool ready)
        {
            if (_readyShown == ready && _context != null)
            {
                return;
            }

            _readyShown = ready;
            foreach (Renderer r in _readyLights)
            {
                if (r != null)
                {
                    r.enabled = ready;
                }
            }

            foreach (Renderer r in _cooldownLights)
            {
                if (r != null)
                {
                    r.enabled = !ready;
                }
            }
        }
    }
}
