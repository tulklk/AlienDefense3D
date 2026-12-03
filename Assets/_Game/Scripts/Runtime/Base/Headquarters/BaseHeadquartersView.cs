using System;
using AlienDefense.Audio;
using AlienDefense.Base.Damage;
using AlienDefense.Towers;
using UnityEngine;

namespace AlienDefense.Base.Headquarters
{
    /// <summary>Root of the UFO Base headquarters model (visual only - no collider, no gameplay). Built by
    /// AlienDefense/Setup/46. Build UFO Base Headquarters and placed in the levels by 47. Apply UFO Base HQ To Levels.
    ///
    /// Two jobs, both cheap:
    /// - Damage feedback: LevelCompositionRoot hands it the level's BaseHealthService; every hit sets the global shader
    ///   value _AlienBaseAlert to 1 and lets it fade over a couple of seconds. Beacons, light strips and the dome
    ///   (AlienDefense/BaseHQ shaders) blink red from that one value - no material copies, no per-renderer work. The
    ///   component sleeps (enabled = false) whenever no alert is running.
    /// - Detail level: cosmetic extras listed in Low Quality Hidden are switched off on the lowest quality levels.</summary>
    public sealed class BaseHeadquartersView : MonoBehaviour, IVisualOnlyComponent
    {
        private static readonly int AlertId = Shader.PropertyToID("_AlienBaseAlert");

        [SerializeField, Min(0.1f)]
        [Tooltip("Seconds the warning lights keep blinking after the base takes damage.")]
        private float _alertDuration = 2.4f;

        [SerializeField]
        [Tooltip("Cosmetic extras (crew walker, small props, particles) hidden when the quality level is at or below Low Detail Max Quality.")]
        private GameObject[] _lowQualityHidden = Array.Empty<GameObject>();

        [SerializeField]
        [Tooltip("Level-specific extras (module drones, guards, holograms) placed by the level integrator; hidden like Low Quality Hidden.")]
        private GameObject[] _levelExtrasHidden = Array.Empty<GameObject>();

        [SerializeField]
        [Tooltip("Quality index at or below which Low Quality Hidden objects are switched off (0 = Very Low, 1 = Low).")]
        private int _lowDetailMaxQuality = 1;

        [SerializeField]
        [Tooltip("Dynamic damage VFX (fire, smoke, sparks, destruction) under this HQ - built by AlienDefense/VFX/Build Base Damage VFX.")]
        private BaseDamageVfxController _damageVfx;

        private BaseHealthService _baseHealth;
        private float _alert;
        private float _alertFloor;

        private void Awake()
        {
            Shader.SetGlobalFloat(AlertId, 0f);
            ApplyQualityLevel(QualitySettings.GetQualityLevel());
            enabled = false;
        }

        /// <summary>Called by LevelCompositionRoot once the level's base health exists. Null detaches.</summary>
        public void Initialize(BaseHealthService baseHealth)
        {
            if (_baseHealth != null)
            {
                _baseHealth.HealthChanged -= HandleBaseHealthChanged;
            }

            _baseHealth = baseHealth;
            if (_baseHealth != null)
            {
                _baseHealth.HealthChanged += HandleBaseHealthChanged;
            }

            if (_damageVfx != null)
            {
                _damageVfx.Initialize(baseHealth, this);
            }
        }

        /// <summary>Lets the damage VFX respect the SFX volume (called after the level audio system exists).</summary>
        public void AttachAudio(AudioService audio)
        {
            if (_damageVfx != null)
            {
                _damageVfx.SetAudio(audio);
            }
        }

        /// <summary>Settings > Reduced Motion for the damage warning.</summary>
        public void SetReducedMotion(bool reduced)
        {
            if (_damageVfx != null)
            {
                _damageVfx.SetReducedMotion(reduced);
            }
        }

        /// <summary>Victory or defeat: damage warnings and loops stop (the burning look stays behind the result screen).</summary>
        public void HandleBattleEnded()
        {
            if (_damageVfx != null)
            {
                _damageVfx.HandleBattleEnded();
            }
        }

        /// <summary>Critical damage keeps the warning lights pulsing at this level (0..1) between hits.</summary>
        public void SetDamageAlertFloor(float level)
        {
            _alertFloor = Mathf.Clamp01(level);
            if (_alertFloor > 0f)
            {
                enabled = true;
            }
        }

        public BaseDamageVfxController DamageVfx => _damageVfx;

        /// <summary>Shows or hides the cosmetic extras for a quality index (Settings changes it at runtime).</summary>
        public void ApplyQualityLevel(int qualityIndex)
        {
            bool show = qualityIndex > _lowDetailMaxQuality;
            SetActive(_lowQualityHidden, show);
            SetActive(_levelExtrasHidden, show);
        }

        private static void SetActive(GameObject[] objects, bool show)
        {
            for (int i = 0; i < objects.Length; i++)
            {
                if (objects[i] != null && objects[i].activeSelf != show)
                {
                    objects[i].SetActive(show);
                }
            }
        }

        private void HandleBaseHealthChanged(int current, int max)
        {
            _alert = 1f;
            Shader.SetGlobalFloat(AlertId, _alert);
            enabled = true;
        }

        private void Update()
        {
            _alert -= Time.deltaTime / _alertDuration;
            if (_alert <= 0f)
            {
                _alert = 0f;
                if (_alertFloor <= 0f)
                {
                    enabled = false;
                }
            }

            // emergency lights while critically damaged: a slow pulse on top of the floor level
            float floor = _alertFloor > 0f ? _alertFloor * (0.55f + 0.45f * Mathf.Sin(Time.time * 5.2f)) : 0f;
            Shader.SetGlobalFloat(AlertId, Mathf.Max(_alert, floor));
        }

        private void OnDestroy()
        {
            if (_baseHealth != null)
            {
                _baseHealth.HealthChanged -= HandleBaseHealthChanged;
                _baseHealth = null;
            }

            Shader.SetGlobalFloat(AlertId, 0f);
        }

#if UNITY_EDITOR
        public void EditorSetup(GameObject[] lowQualityHidden)
        {
            _lowQualityHidden = lowQualityHidden ?? Array.Empty<GameObject>();
        }

        public void EditorSetDamageVfx(BaseDamageVfxController vfx)
        {
            _damageVfx = vfx;
        }

        public void EditorSetLevelExtras(GameObject[] extras)
        {
            _levelExtrasHidden = extras ?? Array.Empty<GameObject>();
        }
#endif
    }
}
