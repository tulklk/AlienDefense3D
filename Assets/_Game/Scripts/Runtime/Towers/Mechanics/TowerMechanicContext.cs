using AlienDefense.Combat;
using AlienDefense.Enemies;
using AlienDefense.Vfx;
using UnityEngine;

namespace AlienDefense.Towers
{
    /// <summary>What a mechanic tower's attack strategy can see: its definition, the level services, its own visuals
    /// and the live numbers TowerController keeps up to date (range, permanent level). One per tower instance; the
    /// VFX service arrives after Initialize (TowerFactory order), so strategies read it from here at use time.</summary>
    public sealed class TowerMechanicContext
    {
        public TowerDefinition Definition;
        public TowerMechanics Mechanics;
        public GameObject Tower;
        public EnemyRegistry Enemies;
        public ProjectileFactory Projectiles;
        public AreaDamageResolver Area;
        public VfxService Vfx;
        public TowerMechanicVfx Visuals;

        /// <summary>0-based permanent (Defense tab) level - drives mastery perks.</summary>
        public int PermanentLevelIndex;

        /// <summary>Current attack range (in-level level x mastery).</summary>
        public float Range;

        /// <summary>Damage of the last attack before any shot multiplier (seed bursts, spreads).</summary>
        public float LastDamage;

        /// <summary>Visual only: the tower's in-level phase (1-3). Its effects (arcs, pulses, impacts) grow a little
        /// with it; damage and radii never read this.</summary>
        public int VisualTier = 1;

        /// <summary>Visual size factor for the current phase: 1 / 1.15 / 1.3.</summary>
        public float VisualScale => 1f + 0.15f * (Mathf.Clamp(VisualTier, 1, 3) - 1);

        public float Perk(TowerPerkKind kind) => Mechanics.GetPerk(kind, PermanentLevelIndex);
        public bool HasPerk(TowerPerkKind kind) => Mechanics.HasPerk(kind, PermanentLevelIndex);

        /// <summary>Damage multiplier against this target: bosses take BossBonus (+ perk) more.</summary>
        public float TargetMultiplier(EnemyController target)
        {
            if (target == null || target.Rank == EnemyRank.Normal)
            {
                return 1f;
            }

            return 1f + Mechanics.BossBonus + Perk(TowerPerkKind.BossBonus);
        }

        public DamageInfo MakeDamage(float amount, Vector3 position, DamagePopupStyle popup = DamagePopupStyle.Kinetic)
        {
            return new DamageInfo(amount, Tower, position, Mechanics.DamageType, null, popup, (byte)VisualTier);
        }

        /// <summary>Plays a pooled effect, sized by <paramref name="scale"/> (an area effect passes its real radius
        /// ratio) times the phase's visual factor.</summary>
        public void PlayVfx(VfxDefinition vfx, Vector3 position, float scale = 1f)
        {
            if (vfx != null && Vfx != null)
            {
                Vfx.Play(vfx, position, Quaternion.identity, scale * VisualScale);
            }
        }

        /// <summary>Area effects whose ground ring is drawn at the real radius: no phase-tier enlargement, so the ring
        /// never claims more reach than the damage / status really has.</summary>
        public void PlayAreaVfx(VfxDefinition vfx, Vector3 position, float scale = 1f)
        {
            if (vfx != null && Vfx != null)
            {
                Vfx.Play(vfx, position, Quaternion.identity, scale);
            }
        }
    }
}
