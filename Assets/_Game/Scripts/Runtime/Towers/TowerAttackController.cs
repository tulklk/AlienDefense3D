using Unity.Profiling;
using System;
using AlienDefense.Combat;
using AlienDefense.Enemies;
using AlienDefense.Vfx;
using UnityEngine;

namespace AlienDefense.Towers
{
    /// <summary>Owns attack cooldown and delegates the actual attack to an IAttackStrategy.</summary>
    public sealed class TowerAttackController : MonoBehaviour
    {
        [SerializeField]
        private Transform _firePoint;

        [SerializeField]
        [Tooltip("Optional. Extra muzzles (e.g. the second barrel of a twin gun). When Alternate Fire Points is " +
            "off, every muzzle fires together and the attack's damage is shared evenly so DPS is unchanged; " +
            "on-hit effects (slow, stun build-up) ride only on the fire point's shot. When Alternate is on, " +
            "exactly one muzzle fires per attack (cycling) with full damage.")]
        private Transform[] _extraFirePoints = Array.Empty<Transform>();

        [SerializeField]
        [Tooltip("Cycle one muzzle per attack (L→R→L…) with full damage. Off = simultaneous multi-muzzle fire " +
            "with damage split (Frost twin barrels).")]
        private bool _alternateFirePoints;

        private IAttackStrategy _attackStrategy;
        private GameObject _sourceObject;
        private float _damage;
        private float _attacksPerSecond;
        private float _cooldownTimer;
        private bool _isAttackEnabled = true;
        private VfxService _vfxService;
        private VfxDefinition _muzzleVfx;
        private VfxDefinition[] _muzzleVfxByTier = Array.Empty<VfxDefinition>();
        private int _visualTier = 1;
        private float _muzzleScale = 1f;
        private int _alternateMuzzleIndex;
        private int _activeMuzzleCount = int.MaxValue;
        private float _critChance;
        private float _critDamage = 1f;

        /// <summary>Raised after a successful shot from a specific muzzle (visuals only — recoil, etc.).</summary>
        public event Action<Transform> FiredFromMuzzle;

        private ITickableAttack _tickable;
        private IAttackRhythm _rhythm;
        private DamageType _damageType = DamageType.Physical;

        /// <summary>Damage type every attack carries (Physical by default, as the classic towers always had).</summary>
        public void SetDamageType(DamageType damageType)
        {
            _damageType = damageType;
        }

        public void Initialize(IAttackStrategy attackStrategy, GameObject sourceObject)
        {
            _attackStrategy = attackStrategy;
            _tickable = attackStrategy as ITickableAttack;
            _rhythm = attackStrategy as IAttackRhythm;
            _sourceObject = sourceObject;
            _cooldownTimer = 0f;
            _alternateMuzzleIndex = 0;
        }

        /// <summary>Optional. Wires the muzzle flash VFX played on every successful attack.</summary>
        public void SetMuzzleVfx(VfxService vfxService, VfxDefinition muzzleVfx)
        {
            _vfxService = vfxService;
            _muzzleVfx = muzzleVfx;
        }

        /// <summary>Optional per-phase muzzle flashes (index 0 = Phase 1); a missing entry falls back to the base
        /// flash, scaled up a little per phase. Visual only.</summary>
        public void SetMuzzleVfxByTier(VfxDefinition[] byTier)
        {
            _muzzleVfxByTier = byTier ?? Array.Empty<VfxDefinition>();
        }

        /// <summary>The tower's visual phase (1-3): picks the phase's muzzle flash, and every shot carries it so hit
        /// effects can grow with the upgrade. Never touches damage, range or cooldown.</summary>
        public void SetVisualTier(int tier)
        {
            _visualTier = Mathf.Clamp(tier, 1, 3);
            bool hasOwn = _visualTier - 1 < _muzzleVfxByTier.Length && _muzzleVfxByTier[_visualTier - 1] != null;
            _muzzleScale = hasOwn ? 1f : 1f + 0.15f * (_visualTier - 1);
        }

        public int VisualTier => _visualTier;

        private VfxDefinition CurrentMuzzleVfx
        {
            get
            {
                int i = _visualTier - 1;
                return i < _muzzleVfxByTier.Length && _muzzleVfxByTier[i] != null ? _muzzleVfxByTier[i] : _muzzleVfx;
            }
        }

        /// <summary>Optional. Chance (0-1) that an attack is a critical hit and the multiplier it then deals (see
        /// DefenseMetaConfig). One roll per attack: every barrel of a volley shares it. Off (0) by default.</summary>
        public void SetCritical(float chance, float damageMultiplier)
        {
            _critChance = Mathf.Clamp01(chance);
            _critDamage = Mathf.Max(1f, damageMultiplier);
        }

        private float RollDamage(out bool critical)
        {
            critical = _critChance > 0f && UnityEngine.Random.value < _critChance;
            return critical ? _damage * _critDamage : _damage;
        }

        /// <summary>The shot's damage event, carrying the visual-only phase and crit flags for the hit effects.</summary>
        private DamageInfo MakeShot(float amount, bool critical, EnemyController target)
        {
            return new DamageInfo(amount, _sourceObject, target.AimPoint.position, _damageType, null, DamagePopupStyle.None,
                (byte)_visualTier, critical);
        }

        public void ApplyStats(float damage, float attacksPerSecond)
        {
            _damage = damage;
            _attacksPerSecond = Mathf.Max(0.01f, attacksPerSecond);
        }

        /// <summary>How many of the tower's muzzles (fire point first, then the extras in order) may fire at its
        /// current level - see TowerLevelData.ActiveMuzzles. 1 = only the fire point's barrel; the others stay
        /// silent until a level that unlocks them.</summary>
        public void SetActiveMuzzleCount(int count)
        {
            count = Mathf.Max(1, count);
            if (_activeMuzzleCount == count)
            {
                return;
            }

            _activeMuzzleCount = count;
            _alternateMuzzleIndex = 0;
        }

        public void SetAttackEnabled(bool value)
        {
            _isAttackEnabled = value;
        }

        /// <summary>Switches the muzzles to another model's (a new visual phase). <paramref name="extras"/> is kept by
        /// reference - pass an array that lives as long as the model. Damage, cooldown and target are untouched.</summary>
        public void SetFirePoints(Transform primary, Transform[] extras)
        {
            _firePoint = primary;
            _extraFirePoints = extras ?? Array.Empty<Transform>();
            _alternateMuzzleIndex = 0;
        }

        /// <summary>Holds the next shot for at least <paramref name="seconds"/> (a model swap is animating). Never
        /// shortens a cooldown that is already longer.</summary>
        public void DelayNextShot(float seconds)
        {
            _cooldownTimer = Mathf.Max(_cooldownTimer, seconds);
        }

        private static readonly ProfilerMarker TickMarker = new ProfilerMarker("AlienDefense.Tower.Attack");

        public void Tick(float deltaTime, EnemyController target)
        {
            using (TickMarker.Auto())
            {
                TickCore(deltaTime, target);
            }
        }

        private void TickCore(float deltaTime, EnemyController target)
        {
            if (_isAttackEnabled && _tickable != null)
            {
                _tickable.Tick(deltaTime); // lingering fields / pulse cooldowns run with or without a target
            }

            if (!_isAttackEnabled || target == null || _firePoint == null || _attackStrategy == null)
            {
                return;
            }

            _cooldownTimer -= deltaTime;
            if (_cooldownTimer > 0f)
            {
                return;
            }

            if (_alternateFirePoints)
            {
                TryAlternateAttack(target);
                return;
            }

            int muzzleCount = 1 + CountExtraFirePoints();
            float rolled = RollDamage(out bool critical);
            DamageInfo damageInfo = MakeShot(rolled / muzzleCount, critical, target);
            if (!_attackStrategy.TryAttack(target, damageInfo, _firePoint))
            {
                return;
            }

            _cooldownTimer = 1f / _attacksPerSecond + (_rhythm != null ? _rhythm.ConsumeExtraDelay() : 0f);
            PlayMuzzleFeedback(_firePoint, true);

            int extrasLeft = muzzleCount - 1;
            DamageInfo followUp = damageInfo.AsFollowUp();
            for (int i = 0; i < _extraFirePoints.Length && extrasLeft > 0; i++)
            {
                Transform muzzle = _extraFirePoints[i];
                if (muzzle == null)
                {
                    continue;
                }

                extrasLeft--;
                if (_attackStrategy.TryAttack(target, followUp, muzzle, isFollowUpShot: true))
                {
                    // Up to four barrels flash; beyond that the volley reads as one burst anyway (an 8-tube Phase 3
                    // would otherwise stack eight flashes on one turret every shot).
                    PlayMuzzleFeedback(muzzle, muzzleCount - extrasLeft <= 4);
                }
            }
        }

        private void TryAlternateAttack(EnemyController target)
        {
            Transform muzzle = ResolveAlternateMuzzle();
            if (muzzle == null)
            {
                return;
            }

            float rolled = RollDamage(out bool critical);
            DamageInfo damageInfo = MakeShot(rolled, critical, target);
            if (!_attackStrategy.TryAttack(target, damageInfo, muzzle))
            {
                return;
            }

            _cooldownTimer = 1f / _attacksPerSecond + (_rhythm != null ? _rhythm.ConsumeExtraDelay() : 0f);
            PlayMuzzleFeedback(muzzle, true);
            AdvanceAlternateMuzzle();
        }

        private void PlayMuzzleFeedback(Transform muzzle, bool flash)
        {
            if (flash)
            {
                _vfxService?.Play(CurrentMuzzleVfx, muzzle.position, muzzle.rotation, _muzzleScale);
            }

            FiredFromMuzzle?.Invoke(muzzle);
        }

        private Transform ResolveAlternateMuzzle()
        {
            int total = 1 + CountExtraFirePoints();
            if (total <= 0)
            {
                return null;
            }

            int index = _alternateMuzzleIndex % total;
            if (index < 0)
            {
                index += total;
            }

            if (index == 0)
            {
                return _firePoint;
            }

            int seen = 0;
            for (int i = 0; i < _extraFirePoints.Length; i++)
            {
                if (_extraFirePoints[i] == null)
                {
                    continue;
                }

                seen++;
                if (seen == index)
                {
                    return _extraFirePoints[i];
                }
            }

            return _firePoint;
        }

        private void AdvanceAlternateMuzzle()
        {
            int total = 1 + CountExtraFirePoints();
            if (total <= 0)
            {
                return;
            }

            _alternateMuzzleIndex = (_alternateMuzzleIndex + 1) % total;
        }

        /// <summary>Extra muzzles allowed to fire at the current level (never more than exist).</summary>
        private int CountExtraFirePoints()
        {
            int allowed = _activeMuzzleCount - 1;
            if (allowed <= 0)
            {
                return 0;
            }

            int count = 0;
            for (int i = 0; i < _extraFirePoints.Length; i++)
            {
                if (_extraFirePoints[i] != null)
                {
                    count++;
                }
            }

            return Mathf.Min(count, allowed);
        }
    }
}
