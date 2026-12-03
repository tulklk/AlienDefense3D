using UnityEngine;

namespace AlienDefense.Enemies
{
    /// <summary>Alien Overlord (Level 01 boss, 2026-11-15 redesign) energy visuals - visual only, no gameplay.
    /// The eyes, chest core and armour conduits share one energy sub-mesh on the boss's single skinned renderer, drawn
    /// with URP Unlit; this drives that sub-mesh's HDR base colour (values above 1 feed bloom) through a
    /// MaterialPropertyBlock - no material copies, no lights, no shader keywords:
    /// a slow heartbeat pulse while it walks, a brighter hold while it is being introduced (frozen by the intro),
    /// and, when BossController really enters phase two (its PhaseChanged event), an enraged look - hotter magenta
    /// colour, stronger pulse, an electric flicker and a short flash at the moment of the change.
    /// Resets itself whenever the pooled boss is re-enabled.</summary>
    [DisallowMultipleComponent]
    public sealed class BossOverlordVisuals : MonoBehaviour
    {
        private static readonly int ColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField]
        private SkinnedMeshRenderer _renderer;

        [SerializeField, Min(0)]
        [Tooltip("Material slot of the emissive sub-mesh (eyes, core, conduits).")]
        private int _energyMaterialIndex = 2;

        [SerializeField]
        private BossController _boss;

        [SerializeField]
        private EnemyController _enemy;

        [SerializeField, ColorUsage(false, true)]
        private Color _calmEmission = new Color(1.25f, 1.2f, 2.4f, 1f);

        [SerializeField, ColorUsage(false, true)]
        private Color _enragedEmission = new Color(3.6f, 0.9f, 2.1f, 1f);

        [SerializeField, Range(0.3f, 4f)]
        [Tooltip("Seconds per heartbeat.")]
        private float _pulsePeriod = 1.6f;

        [SerializeField, Range(0f, 1f)]
        private float _pulseAmount = 0.3f;

        [SerializeField, Range(1f, 3f)]
        [Tooltip("Extra brightness while the boss is held for its introduction.")]
        private float _introBoost = 1.45f;

        [SerializeField]
        [Tooltip("Optional extra renderers that share the energy look (e.g. a weapon on the hand bone).")]
        private Renderer[] _extraRenderers = new Renderer[0];

        [SerializeField]
        [Tooltip("Energy material slot on each extra renderer, same order as Extra Renderers.")]
        private int[] _extraEnergyIndices = new int[0];

        [SerializeField]
        [Tooltip("Optional. Energy palette swapped in (base map) once the boss is enraged, so phase two can change hue " +
            "per part - eyes, sigils, weapon lines - instead of only tinting everything. Leave empty to only tint.")]
        private Texture _enragedEnergyTexture;

        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private MaterialPropertyBlock _block;
        private bool _enraged;
        private float _flash;
        private float _rage; // 0 calm .. 1 enraged, eased

        private void Awake()
        {
            if (_renderer == null)
            {
                _renderer = GetComponentInChildren<SkinnedMeshRenderer>();
            }

            if (_boss == null)
            {
                _boss = GetComponent<BossController>();
            }

            if (_enemy == null)
            {
                _enemy = GetComponent<EnemyController>();
            }

            _block = new MaterialPropertyBlock();
        }

        private void OnEnable()
        {
            if (_boss != null)
            {
                _boss.PhaseChanged += HandlePhaseChanged;
            }

            _enraged = _boss != null && _boss.State == BossState.PhaseTwo;
            _rage = _enraged ? 1f : 0f;
            _flash = 0f;
        }

        private void OnDisable()
        {
            if (_boss != null)
            {
                _boss.PhaseChanged -= HandlePhaseChanged;
            }
        }

        private void HandlePhaseChanged(BossState state)
        {
            bool enraged = state == BossState.PhaseTwo;
            if (enraged && !_enraged)
            {
                _flash = 1f; // shock flash as the armour lights up
            }

            _enraged = enraged;
        }

        private void LateUpdate()
        {
            if (_renderer == null || _energyMaterialIndex >= _renderer.sharedMaterials.Length)
            {
                return;
            }

            float dt = Time.deltaTime;
            _rage = Mathf.MoveTowards(_rage, _enraged ? 1f : 0f, dt * 1.5f);
            _flash = Mathf.Max(0f, _flash - dt * 2.2f);

            float period = Mathf.Lerp(_pulsePeriod, _pulsePeriod * 0.55f, _rage); // the heart races when enraged
            float beat = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(Time.time * Mathf.PI * 2f / period), 2f);
            float intensity = 1f + _pulseAmount * (beat - 0.5f) * 2f * Mathf.Lerp(1f, 1.6f, _rage);
            if (_rage > 0.01f)
            {
                // electric flicker on the conduits
                intensity *= 1f + _rage * 0.22f * (Mathf.PerlinNoise(Time.time * 18f, 0.37f) - 0.5f) * 2f;
            }

            if (_enemy != null && !_enemy.IsCombatActive)
            {
                intensity *= _introBoost; // held for the intro (or the victory freeze): eyes and core blaze
            }

            intensity += _flash * 2.5f;
            Color colour = Color.Lerp(_calmEmission, _enragedEmission, _rage) * intensity;

            _renderer.GetPropertyBlock(_block, _energyMaterialIndex);
            colour.a = 1f;
            bool swapTexture = _enragedEnergyTexture != null && _rage > 0.5f;
            Apply(_renderer, _energyMaterialIndex, colour, swapTexture);
            for (int i = 0; i < _extraRenderers.Length; i++)
            {
                if (_extraRenderers[i] != null && i < _extraEnergyIndices.Length)
                {
                    Apply(_extraRenderers[i], _extraEnergyIndices[i], colour, swapTexture);
                }
            }
        }

        private void Apply(Renderer target, int index, Color colour, bool swapTexture)
        {
            if (index < 0 || index >= target.sharedMaterials.Length)
            {
                return;
            }

            target.GetPropertyBlock(_block, index);
            _block.SetColor(ColorId, colour);
            if (_enragedEnergyTexture != null)
            {
                Texture calm = target.sharedMaterials[index] != null ? target.sharedMaterials[index].GetTexture(BaseMapId) : null;
                Texture texture = swapTexture ? _enragedEnergyTexture : calm;
                if (texture != null)
                {
                    _block.SetTexture(BaseMapId, texture);
                }
            }

            target.SetPropertyBlock(_block, index);
        }

#if UNITY_EDITOR
        public void EditorSetup(SkinnedMeshRenderer renderer, int energyMaterialIndex, BossController boss, EnemyController enemy)
        {
            _renderer = renderer;
            _energyMaterialIndex = energyMaterialIndex;
            _boss = boss;
            _enemy = enemy;
        }

        public void EditorSetupExtras(Renderer[] extraRenderers, int[] extraEnergyIndices, Texture enragedEnergyTexture,
            Color calmEmission, Color enragedEmission)
        {
            _extraRenderers = extraRenderers ?? new Renderer[0];
            _extraEnergyIndices = extraEnergyIndices ?? new int[0];
            _enragedEnergyTexture = enragedEnergyTexture;
            _calmEmission = calmEmission;
            _enragedEmission = enragedEmission;
        }
#endif
    }
}
