using AlienDefense.Combat;
using AlienDefense.Vfx;
using UnityEngine;

namespace AlienDefense.Towers
{
    /// <summary>Config-only description of a tower type: identity, cost, targeting default, and per-level stats.</summary>
    [CreateAssetMenu(fileName = "TowerDefinition", menuName = "AlienDefense/Towers/Tower Definition")]
    public sealed class TowerDefinition : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField]
        private string _id = "tower_blaster";

        [SerializeField]
        private string _displayName = "Tower";

        [SerializeField]
        private Sprite _icon;

        [SerializeField]
        [Tooltip("Optional. Round portrait used by result screens (damage statistics); falls back to Icon.")]
        private Sprite _statsIcon;

        [SerializeField]
        [Tooltip("Optional. Small damage-type badge shown before the name on the damage statistics (fire, lightning...).")]
        private Sprite _statsTypeIcon;

        [SerializeField]
        [Tooltip("Optional. Full card artwork for the 'Choose Tower' panel (name, art and description are painted " +
            "into the sprite); falls back to Icon.")]
        private Sprite _choiceCardSprite;

        [SerializeField, TextArea]
        [Tooltip("Flavor text (Defense tab About). The Choose Tower card prints Card Tagline instead when it is set.")]
        private string _description = "";

        [SerializeField]
        [Tooltip("One short line for the in-level Choose Tower card, e.g. \"Chain lightning specialist\". Empty = Description.")]
        private string _cardTagline = "";

        [SerializeField]
        [Tooltip("Transparent picture of the tower drawn on the Choose Tower card. Empty = Icon. Rendered from the model " +
            "by AlienDefense/Setup/HUD/Build Tower Choice Cards when missing - nothing is rendered at runtime.")]
        private Sprite _cardPreviewSprite;

        [SerializeField]
        [Tooltip("Angle, size and offset of the tower in its Choose Tower card picture. Edit, then run " +
            "AlienDefense/Setup/HUD/Render Tower Card Previews (or the TowerDefinition context menu).")]
        private TowerCardPreviewSettings _cardPreview = new TowerCardPreviewSettings();

        [Header("Defense tab")]
        [SerializeField]
        [Tooltip("MetaItem id of the upgrade card a permanent level-up of this tower consumes (see TowerLevelData.MetaCardCost).")]
        private string _upgradeCardItemId = "";

        [SerializeField]
        [Tooltip("Damage type name shown on the Defense tab (Fire, Ice, Physical...). The badge itself is Stats Type Icon.")]
        private string _damageTypeLabel = "Physical";

        [SerializeField]
        private TowerController _prefab;

        [Header("Economy (used by later phases)")]
        [SerializeField, Min(0)]
        private int _buildCost = 75;

        [SerializeField, Range(0f, 1f)]
        private float _sellPercentage = 0.5f;

        [SerializeField, Min(0)]
        [Tooltip("One-time Coin (MetaCurrency) cost to permanently unlock this tower type on the Defense screen. " +
            "0 for towers meant to be unlocked from the start (see PlayerProfileDefaults.DefaultUnlockedTowerIds).")]
        private int _unlockCost = 200;

        [Header("Combat")]
        [SerializeField]
        private TargetingMode _defaultTargetingMode = TargetingMode.First;

        [SerializeField]
        private ProjectileDefinition _projectileDefinition;

        [Header("Advanced Attack (optional)")]
        [SerializeField]
        private TowerAttackBehavior _attackBehavior = TowerAttackBehavior.Standard;

        [SerializeField]
        [Tooltip("Required when Attack Behavior is Status.")]
        private StatusEffectDefinition _statusEffectOnHit;

        [SerializeField, Min(0f)]
        [Tooltip("Required when Attack Behavior is Splash.")]
        private float _splashRadius;

        [Header("Tower Collection card (look only)")]
        [SerializeField]
        [Tooltip("Card frame / glow on the Defense tab. No gameplay effect.")]
        private TowerRarity _rarity = TowerRarity.Common;

        [SerializeField]
        [Tooltip("Element badge colour and the glow behind the tower on its card. The badge picture is Stats Type Icon.")]
        private TowerElement _element = TowerElement.Physical;

        [Header("Tower Collection 3D review (look only)")]
        [SerializeField]
        [Tooltip("Optional visual-only prefab for the review. Empty = the gameplay prefab's \"Model...\" child is used.")]
        private GameObject _previewPrefab;

        [SerializeField]
        private TowerPreviewSettings _preview;

        [Header("Visual Phases (in-level look: Phase 1 = built, 2 = first upgrade, 3 = second upgrade)")]
        [SerializeField]
        [Tooltip("Exactly 3 entries. Visual only - stats stay on Levels. Missing models fall back to the nearest phase.")]
        private TowerPhaseVisual[] _phaseVisuals =
        {
            new TowerPhaseVisual(), new TowerPhaseVisual(), new TowerPhaseVisual(),
        };

        [Header("Mechanics (collection towers; Kind None = classic behaviour)")]
        [SerializeField]
        private TowerMechanics _mechanics = new TowerMechanics();

        [Header("VFX (optional)")]
        [SerializeField]
        private VfxDefinition _muzzleVfxDefinition;

        [SerializeField]
        [Tooltip("Optional. Muzzle flash once the tower reaches Phase 2 (its in-level level 2 model). Empty = the base flash, a little bigger.")]
        private VfxDefinition _muzzleVfxPhase2;

        [SerializeField]
        [Tooltip("Optional. Muzzle flash at Phase 3. Empty = the Phase 2 / base flash, a little bigger.")]
        private VfxDefinition _muzzleVfxPhase3;

        [Header("Levels")]
        [Tooltip("Index 0 is Level 1. UpgradeCost at index N is the cost to reach it from N-1.")]
        [SerializeField]
        private TowerLevelData[] _levels;

        public string Id => _id;
        public TowerRarity Rarity => _rarity;
        public TowerElement Element => _element;
        public GameObject PreviewPrefab => _previewPrefab;
        public TowerMechanics Mechanics => _mechanics;
        public bool HasMechanics => _mechanics != null && _mechanics.IsActive;

        /// <summary>Permanent (Defense tab) damage multiplier at 0-based <paramref name="levelIndex"/>: the tower's
        /// own mastery growth if it has one, else the shared DefenseMetaConfig curve.</summary>
        public float GetPermanentDamageMultiplier(int levelIndex, DefenseMetaConfig config)
        {
            float own = _mechanics != null && _mechanics.IsActive ? _mechanics.GetGrowthMultiplier(levelIndex) : -1f;
            if (own > 0f)
            {
                return own;
            }

            return config != null ? config.GetTowerDamageMultiplier(levelIndex) : 1f;
        }
        public TowerPreviewSettings Preview => _preview;
        public string DisplayName => _displayName;
        public Sprite Icon => _icon;
        public Sprite StatsIcon => _statsIcon != null ? _statsIcon : _icon;
        public Sprite StatsTypeIcon => _statsTypeIcon;
        public Sprite ChoiceCardSprite => _choiceCardSprite != null ? _choiceCardSprite : _icon;
        public string Description => _description;
        public string CardTagline => string.IsNullOrEmpty(_cardTagline) ? _description : _cardTagline;

        /// <summary>The Choose Tower card's tower picture: Card Preview Sprite, else Icon, else null (the card shows its
        /// placeholder).</summary>
        public Sprite CardPreviewSprite => _cardPreviewSprite != null ? _cardPreviewSprite : _icon;
        public TowerCardPreviewSettings CardPreview => _cardPreview ??= new TowerCardPreviewSettings();
        public string UpgradeCardItemId => _upgradeCardItemId;
        public string DamageTypeLabel => _damageTypeLabel;
        public TowerController Prefab => _prefab;
        public int BuildCost => _buildCost;
        public float SellPercentage => _sellPercentage;
        public int UnlockCost => _unlockCost;
        public TargetingMode DefaultTargetingMode => _defaultTargetingMode;
        public ProjectileDefinition ProjectileDefinition => _projectileDefinition;
        public TowerAttackBehavior AttackBehavior => _attackBehavior;
        public StatusEffectDefinition StatusEffectOnHit => _statusEffectOnHit;
        public float SplashRadius => _splashRadius;
        public VfxDefinition MuzzleVfxDefinition => _muzzleVfxDefinition;

        /// <summary>Per-phase muzzle flashes (index 0 = Phase 1 = the base flash); entries may be null.</summary>
        public VfxDefinition[] MuzzleVfxByPhase => new[] { _muzzleVfxDefinition, _muzzleVfxPhase2, _muzzleVfxPhase3 != null ? _muzzleVfxPhase3 : _muzzleVfxPhase2 };
        public int LevelCount => _levels?.Length ?? 0;

        public TowerLevelData GetLevel(int index)
        {
            return _levels[index];
        }

        public const int PhaseCount = 3;

        /// <summary>Visual phase (1-3) of an in-level level index: level 1 = Phase 1, the first upgrade = Phase 2, the
        /// second = Phase 3. Towers with more or fewer levels spread them evenly over the 3 phases.</summary>
        public int GetPhaseForLevel(int levelIndex)
        {
            int levels = Mathf.Max(1, LevelCount);
            if (levels == PhaseCount)
            {
                return Mathf.Clamp(levelIndex + 1, 1, PhaseCount);
            }

            float t = levels <= 1 ? 0f : Mathf.Clamp01(levelIndex / (float)(levels - 1));
            return 1 + Mathf.RoundToInt(t * (PhaseCount - 1));
        }

        /// <summary>The data of <paramref name="phase"/> (1-3) as authored - may have no model.</summary>
        public TowerPhaseVisual GetPhaseVisual(int phase)
        {
            int index = Mathf.Clamp(phase, 1, PhaseCount) - 1;
            return _phaseVisuals != null && index < _phaseVisuals.Length ? _phaseVisuals[index] : null;
        }

        /// <summary>The phase whose model is shown for <paramref name="phase"/>: itself if it has a model, else the nearest
        /// lower phase with one, else the nearest higher; 0 when no phase has a model.</summary>
        public int ResolvePhaseWithModel(int phase)
        {
            phase = Mathf.Clamp(phase, 1, PhaseCount);
            for (int p = phase; p >= 1; p--)
            {
                if (GetPhaseVisual(p)?.Model != null)
                {
                    return p;
                }
            }

            for (int p = phase + 1; p <= PhaseCount; p++)
            {
                if (GetPhaseVisual(p)?.Model != null)
                {
                    return p;
                }
            }

            return 0;
        }

        /// <summary>The model shown for <paramref name="phase"/> after fallback (null when the tower has no phase models).</summary>
        public GameObject GetPhaseModel(int phase)
        {
            int resolved = ResolvePhaseWithModel(phase);
            return resolved > 0 ? GetPhaseVisual(resolved).Model : null;
        }

        private void OnValidate()
        {
            if (_phaseVisuals == null || _phaseVisuals.Length != PhaseCount)
            {
                var resized = new TowerPhaseVisual[PhaseCount];
                for (int i = 0; i < PhaseCount; i++)
                {
                    resized[i] = _phaseVisuals != null && i < _phaseVisuals.Length && _phaseVisuals[i] != null
                        ? _phaseVisuals[i]
                        : new TowerPhaseVisual();
                }

                _phaseVisuals = resized;
            }

            // Only a partly set up tower is worth a warning; none at all = the tower simply keeps its prefab model.
            int assigned = 0;
            for (int i = 0; i < PhaseCount; i++)
            {
                assigned += _phaseVisuals[i] != null && _phaseVisuals[i].Model != null ? 1 : 0;
            }

            if (assigned > 0 && assigned < PhaseCount)
            {
                for (int i = 0; i < PhaseCount; i++)
                {
                    if (_phaseVisuals[i] == null || _phaseVisuals[i].Model == null)
                    {
                        Debug.LogWarning($"[TowerVisual] {name} Phase{i + 1} visual is missing (Phase{ResolvePhaseWithModel(i + 1)} is shown instead).", this);
                    }
                }
            }

            if (string.IsNullOrWhiteSpace(_id))
            {
                Debug.LogError($"[TowerDefinition] '{name}' has an empty Id.", this);
            }

            if (_prefab == null)
            {
                Debug.LogError($"[TowerDefinition] '{name}' has no Prefab assigned.", this);
            }

            if (_buildCost < 0)
            {
                _buildCost = 0;
            }

            bool needsProjectile = _mechanics == null || !_mechanics.IsActive || _mechanics.Kind == TowerMechanicKind.Projectile;
            if (_projectileDefinition == null && needsProjectile)
            {
                Debug.LogError($"[TowerDefinition] '{name}' has no Projectile Definition assigned.", this);
            }

            if (_attackBehavior == TowerAttackBehavior.Status && _statusEffectOnHit == null)
            {
                Debug.LogError($"[TowerDefinition] '{name}' uses Status attack behavior but has no Status Effect On Hit assigned.", this);
            }

            if (_attackBehavior == TowerAttackBehavior.Splash && _splashRadius <= 0f)
            {
                Debug.LogError($"[TowerDefinition] '{name}' uses Splash attack behavior but Splash Radius is 0.", this);
            }

            if (_levels == null || _levels.Length == 0)
            {
                Debug.LogError($"[TowerDefinition] '{name}' has no levels.", this);
                return;
            }

            for (int i = 0; i < _levels.Length; i++)
            {
                TowerLevelData level = _levels[i];
                if (level == null || !level.IsValid)
                {
                    Debug.LogError($"[TowerDefinition] '{name}' has an invalid level at index {i}.", this);
                }
            }
        }
    }
}
