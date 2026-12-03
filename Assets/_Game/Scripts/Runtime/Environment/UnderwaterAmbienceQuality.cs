using UnityEngine;

namespace AlienDefense.Environment
{
    /// <summary>Level 05 ambience density per quality tier, driven by the player's existing graphics setting
    /// (SettingsService -> QualitySettings level; nothing global is changed here).
    ///   Low    (Very Low / Low):   only the "always" groups; caustics off (global _L05CausticsOff = 1); particle
    ///                              systems capped to 35 %.
    ///   Medium (Medium):           + medium groups; caustics on; particles 65 %.
    ///   High   (High and above):   everything, full particles.
    /// Polls the quality level once a second (a player can change it from the pause menu) - no per-frame work.
    /// Resets the caustics global when the level unloads so no other scene inherits it.</summary>
    [DisallowMultipleComponent]
    public sealed class UnderwaterAmbienceQuality : MonoBehaviour
    {
        public enum Tier
        {
            Low,
            Medium,
            High,
        }

        private static readonly int CausticsOffId = Shader.PropertyToID("_L05CausticsOff");

        [SerializeField]
        [Tooltip("Shown from Medium up (extra fish schools, light shafts, current streaks).")]
        private GameObject[] _mediumAndUp = System.Array.Empty<GameObject>();

        [SerializeField]
        [Tooltip("Shown on High only (background giants, extra decoration groups).")]
        private GameObject[] _highOnly = System.Array.Empty<GameObject>();

        [SerializeField]
        [Tooltip("Particle systems whose max particle count scales with the tier.")]
        private ParticleSystem[] _scaledParticles = System.Array.Empty<ParticleSystem>();

        private int[] _fullMax;
        private int _appliedLevel = -1;
        private float _timer;

        public static Tier TierFor(int qualityLevel)
        {
            return qualityLevel <= 1 ? Tier.Low : qualityLevel == 2 ? Tier.Medium : Tier.High;
        }

        public void Configure(GameObject[] mediumAndUp, GameObject[] highOnly, ParticleSystem[] scaledParticles)
        {
            _mediumAndUp = mediumAndUp;
            _highOnly = highOnly;
            _scaledParticles = scaledParticles;
        }

        private void Awake()
        {
            _fullMax = new int[_scaledParticles.Length];
            for (int i = 0; i < _scaledParticles.Length; i++)
            {
                _fullMax[i] = _scaledParticles[i] != null ? _scaledParticles[i].main.maxParticles : 0;
            }

            Apply(QualitySettings.GetQualityLevel());
        }

        private void Update()
        {
            _timer -= Time.unscaledDeltaTime;
            if (_timer > 0f)
            {
                return;
            }

            _timer = 1f;
            int level = QualitySettings.GetQualityLevel();
            if (level != _appliedLevel)
            {
                Apply(level);
            }
        }

        private void OnDestroy()
        {
            Shader.SetGlobalFloat(CausticsOffId, 0f);
        }

        private void Apply(int level)
        {
            _appliedLevel = level;
            Tier tier = TierFor(level);
            SetActive(_mediumAndUp, tier >= Tier.Medium);
            SetActive(_highOnly, tier == Tier.High);
            Shader.SetGlobalFloat(CausticsOffId, tier == Tier.Low ? 1f : 0f);
            float share = tier == Tier.Low ? 0.35f : tier == Tier.Medium ? 0.65f : 1f;
            for (int i = 0; i < _scaledParticles.Length; i++)
            {
                if (_scaledParticles[i] == null)
                {
                    continue;
                }

                ParticleSystem.MainModule main = _scaledParticles[i].main;
                main.maxParticles = Mathf.Max(4, Mathf.RoundToInt(_fullMax[i] * share));
            }
        }

        private static void SetActive(GameObject[] list, bool active)
        {
            for (int i = 0; i < list.Length; i++)
            {
                if (list[i] != null && list[i].activeSelf != active)
                {
                    list[i].SetActive(active);
                }
            }
        }
    }
}
