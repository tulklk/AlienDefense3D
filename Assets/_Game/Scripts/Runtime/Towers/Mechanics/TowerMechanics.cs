using System;
using AlienDefense.Combat;
using AlienDefense.Vfx;
using UnityEngine;

namespace AlienDefense.Towers
{
    /// <summary>How a mechanic tower attacks. None = the classic Standard / Status / Splash behaviour of the
    /// definition (Blaster, Frost, Mortar keep it).</summary>
    public enum TowerMechanicKind
    {
        None = 0,
        /// <summary>A projectile per attack, with an optional shot cycle, splash, on-hit effects, burst rhythm.</summary>
        Projectile = 1,
        /// <summary>Instant lightning that jumps from the target to nearby enemies.</summary>
        Chain = 2,
        /// <summary>Damages everything around the tower every attack; builds energy towards a pulse.</summary>
        Aura = 3,
        /// <summary>Creates a lingering area at the target that damages and slows whatever is inside.</summary>
        Field = 4,
    }

    /// <summary>What a mastery perk changes. Values are serialized - only ever append.</summary>
    public enum TowerPerkKind
    {
        None = 0,
        SpecialRadius = 1,       // +x (fraction) radius on special shots
        CycleShorter = 2,        // the special comes x shots sooner
        BurstShots = 3,          // +x (fraction) shots per burst
        BurstCooldown = 4,       // -x (fraction) burst cooldown
        DeathBurst = 5,          // +x (fraction) seed explosion damage
        SeedSpread = 6,          // a dying seeded enemy passes a seed on once
        ChainTargets = 7,        // +x chain targets
        FinalChainBonus = 8,     // +x (fraction) damage on the last chain jump
        FreezeDuration = 9,      // +x seconds freeze
        FrozenVulnerability = 10,// frozen enemies take more damage (uses the mastery freeze status)
        FieldRadius = 11,        // +x (fraction) field radius
        FieldExtension = 12,     // +x (fraction) time gained per kill in the field
        SpecialChains = 13,      // special attacks jump to x more enemies
        PulseCooldown = 14,      // -x seconds pulse cooldown
        PulseSlow = 15,          // pulses also slow (PulseStatus)
        BossBonus = 16,          // +x (fraction) damage against bosses
        SecondaryExplosion = 17, // a second blast for x (fraction) of the splash damage
        EmpoweredSpecial = 18,   // every third special deals +x (fraction)
    }

    /// <summary>One step of a shot cycle (e.g. Omega: beam, burst, blast). An empty cycle = every shot is normal.</summary>
    [Serializable]
    public struct TowerShotStep
    {
        [Tooltip("Damage multiplier of this shot (1 = the tower's damage).")]
        public float DamageMultiplier;
        [Tooltip("Splash radius multiplier (0 = no splash on this shot even if the tower has one).")]
        public float RadiusMultiplier;
        [Tooltip("The signature shot of the cycle (Soul Burst, Supercharge, Omega Blast): special VFX and perks.")]
        public bool Special;
        [Tooltip("Optional status put on the main target by this shot (e.g. Supercharge stun).")]
        public StatusEffectDefinition Status;
        [Tooltip("Optional projectile for this shot (e.g. the bigger Omega Blast). Empty = the tower's.")]
        public ProjectileDefinition Projectile;
    }

    /// <summary>A mastery reward unlocked at a permanent (Defense tab) level.</summary>
    [Serializable]
    public struct TowerPerk
    {
        [Tooltip("Permanent level that unlocks it (5 or 10).")]
        [Min(1)] public int Level;
        public TowerPerkKind Kind;
        public float Value;
        [Tooltip("Shown in the review's Full Stats.")]
        public string Label;
    }

    /// <summary>Everything that makes a mechanic tower play differently (the 10 collection towers). Off (Kind None)
    /// for the classic towers, so they keep exactly their old behaviour. Damage, range and attack speed per in-level
    /// level stay in TowerDefinition._levels; this block only adds how the damage is delivered.</summary>
    [Serializable]
    public sealed class TowerMechanics
    {
        public TowerMechanicKind Kind = TowerMechanicKind.None;

        [Tooltip("Physical is reduced by armour; Energy / Explosive / True are not.")]
        public DamageType DamageType = DamageType.Physical;

        [Tooltip("Own critical chance (0-1). Below 0 = the Defense tab's global chance. Crit damage is always global.")]
        public float CritChance = -1f;

        [Header("Shot cycle (Projectile / Chain)")]
        public TowerShotStep[] Cycle = Array.Empty<TowerShotStep>();

        [Header("Splash (Projectile)")]
        [Min(0f)] public float SplashRadius;
        [Tooltip("0 = everything in the radius takes full damage. Above 0 = the target takes full damage and the rest this share.")]
        [Range(0f, 1f)] public float SplashFraction;
        [Tooltip("Optional status put on everything in the splash (e.g. Pumpkin's soul slow).")]
        public StatusEffectDefinition AreaStatus;

        [Header("On hit")]
        [Tooltip("Optional status on the target every hit (e.g. Cryo chill; its proc gives the guaranteed freeze).")]
        public StatusEffectDefinition HitStatus;
        public StatusEffectDefinition FreezeStatus;
        [Range(0f, 1f)] public float FreezeChance;
        [Tooltip("Optional freeze used from the FrozenVulnerability perk on (frozen enemies take more damage).")]
        public StatusEffectDefinition MasteryFreezeStatus;
        [Tooltip("Damage-over-time seed (a Burn). Its tick damage = this share of the shot.")]
        public StatusEffectDefinition DotStatus;
        [Tooltip("The seed a dying enemy passes on (SeedSpread perk). It explodes but never spreads again.")]
        public StatusEffectDefinition DotSpreadStatus;
        [Min(0f)] public float DotFractionPerTick;
        [Tooltip("A seeded enemy that dies explodes for this share of the shot.")]
        [Min(0f)] public float DeathBurstFraction;
        [Min(0f)] public float DeathBurstRadius;

        [Header("Damage modifiers")]
        [Tooltip("Extra damage against mini / final bosses (0.2 = +20%).")]
        [Min(0f)] public float BossBonus;

        [Header("Burst rhythm (Gatling heat)")]
        [Tooltip("Shots before the barrels overheat. 0 = no burst.")]
        [Min(0)] public int BurstShots;
        [Min(0f)] public float BurstCooldown;

        [Header("Chain")]
        [Min(1)] public int ChainTargets = 1;
        [Min(0f)] public float ChainRange = 3f;
        [Tooltip("Damage share of each jump after the first target (index 0 = second target).")]
        public float[] ChainMultipliers = Array.Empty<float>();
        [Range(0f, 1f)] public float OverchargeChance;
        [Tooltip("Overcharge: +1 target and this much more damage on the jumps.")]
        [Min(0f)] public float OverchargeBonus;

        [Header("Aura")]
        [Tooltip("Energy (1 per enemy per tick) needed for a Plasma Pulse.")]
        [Min(0f)] public float PulseEnergy;
        [Min(0f)] public float PulseCooldown;
        [Tooltip("Pulse damage = this x the tick damage.")]
        [Min(0f)] public float PulseDamageMultiplier;
        public StatusEffectDefinition PulseStatus;

        [Header("Area cap (Aura / Field)")]
        [Tooltip("Most enemies damaged per tick (the slow still reaches everyone inside). 0 = no limit. Keeps the area " +
            "towers from out-scaling everything in Level 3's densest piles.")]
        [Min(0)] public int MaxTargets;

        [Header("Field")]
        [Min(0f)] public float FieldRadius;
        [Min(0f)] public float FieldDuration;
        [Min(0.05f)] public float FieldTick = 0.5f;
        public StatusEffectDefinition FieldStatus;
        [Min(0f)] public float FieldExtendPerKill;
        [Min(0f)] public float FieldMaxExtend;

        [Header("Mastery (permanent level 1-10)")]
        [Tooltip("Damage x Growth^(level-1). 0 = the shared Defense tab curve.")]
        [Min(0f)] public float DamageGrowth;
        [Tooltip("Total attack interval reduction reached at level 10 (0.08 = -8%), in three steps (Lv3, 6, 9).")]
        [Range(0f, 0.3f)] public float IntervalReduction;
        [Tooltip("Range bonus at Lv4 / 7 / 10 (cumulative, e.g. 0.03, 0.06, 0.10).")]
        public Vector3 RangeBonus = Vector3.zero;
        public TowerPerk[] Perks = Array.Empty<TowerPerk>();
        [Tooltip("Multiplier on the shared permanent-level cost curve (coins and cards). 0 = 1.")]
        [Min(0f)] public float UpgradeCostMultiplier;

        [Header("Look")]
        public Color EffectColor = Color.cyan;
        public Color EffectColorSecondary = Color.white;
        [Tooltip("Played on special shots / pulses / seed bursts.")]
        public VfxDefinition SpecialVfx;
        [Tooltip("Played where chain lightning or aura damage lands.")]
        public VfxDefinition ImpactVfx;
        [Tooltip("One line for the review: the tower's signature mechanic.")]
        [TextArea(1, 3)] public string Signature;
        [Tooltip("Name of the special shot of the cycle (\"Soul Burst\", \"Supercharge\", \"Omega Blast\").")]
        public string SpecialName;

        /// <summary>The special step of the cycle and how many shots the cycle has, or false if there is none.</summary>
        public bool TryGetSpecial(out TowerShotStep special, out int cycleLength)
        {
            special = default;
            cycleLength = Cycle != null ? Cycle.Length : 0;
            for (int i = 0; i < cycleLength; i++)
            {
                if (Cycle[i].Special)
                {
                    special = Cycle[i];
                    return true;
                }
            }

            return false;
        }

        public bool IsActive => Kind != TowerMechanicKind.None;

        /// <summary>Permanent damage multiplier for 0-based <paramref name="levelIndex"/>, or a negative value when
        /// the tower uses the shared Defense tab curve.</summary>
        public float GetGrowthMultiplier(int levelIndex)
        {
            return DamageGrowth > 0f ? Mathf.Pow(DamageGrowth, Mathf.Max(0, levelIndex)) : -1f;
        }

        /// <summary>Attack speed multiplier from mastery: a third of the reduction at Lv3, 6 and 9.</summary>
        public float GetAttackSpeedMultiplier(int levelIndex)
        {
            int steps = (levelIndex + 1) / 3; // Lv3 -> 1, Lv6 -> 2, Lv9+ -> 3
            float reduction = IntervalReduction * Mathf.Clamp(steps, 0, 3) / 3f;
            return 1f / Mathf.Max(0.5f, 1f - reduction);
        }

        /// <summary>Range multiplier from mastery: Lv4 / Lv7 / Lv10.</summary>
        public float GetRangeMultiplier(int levelIndex)
        {
            int level = levelIndex + 1;
            float bonus = level >= 10 ? RangeBonus.z : level >= 7 ? RangeBonus.y : level >= 4 ? RangeBonus.x : 0f;
            return 1f + bonus;
        }

        /// <summary>Sum of the values of every perk of <paramref name="kind"/> unlocked at 0-based level index.</summary>
        public float GetPerk(TowerPerkKind kind, int levelIndex)
        {
            float total = 0f;
            for (int i = 0; i < Perks.Length; i++)
            {
                if (Perks[i].Kind == kind && levelIndex + 1 >= Perks[i].Level)
                {
                    total += Perks[i].Value;
                }
            }

            return total;
        }

        public bool HasPerk(TowerPerkKind kind, int levelIndex)
        {
            for (int i = 0; i < Perks.Length; i++)
            {
                if (Perks[i].Kind == kind && levelIndex + 1 >= Perks[i].Level)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
