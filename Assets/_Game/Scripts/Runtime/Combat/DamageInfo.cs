using AlienDefense.Vfx;
using UnityEngine;

namespace AlienDefense.Combat
{
    /// <summary>Immutable description of one damage event: how much, from where, hitting where.</summary>
    public readonly struct DamageInfo
    {
        public readonly float Amount;
        public readonly GameObject Source;
        public readonly Vector3 HitPosition;
        public readonly DamageType DamageType;

        /// <summary>Optional. If this damage is the killing blow, the victim plays this instead of its usual
        /// defeat effect (e.g. an ice lance shattering the enemy it kills).</summary>
        public readonly VfxDefinition KillVfx;

        /// <summary>Floating damage number shown over the victim for the damage that actually lands.</summary>
        public readonly DamagePopupStyle PopupStyle;

        /// <summary>Visual only: the firing tower's in-level phase (1-3, 0 = unknown). Hit effects grow a little and
        /// gain an accent layer with it. Never read by any damage rule.</summary>
        public readonly byte VisualTier;

        /// <summary>Visual only: this shot rolled a critical hit (the amount already includes the multiplier).</summary>
        public readonly bool IsCritical;

        /// <summary>Visual only: an extra barrel of a multi-muzzle volley. Its hit plays the light follow-up effect so
        /// eight shells landing together read as one blast, not eight overlapping ones.</summary>
        public readonly bool IsFollowUp;

        public DamageInfo(float amount, GameObject source, Vector3 hitPosition, DamageType damageType = DamageType.Physical,
            VfxDefinition killVfx = null, DamagePopupStyle popupStyle = DamagePopupStyle.None, byte visualTier = 0,
            bool isCritical = false, bool isFollowUp = false)
        {
            Amount = amount;
            Source = source;
            HitPosition = hitPosition;
            DamageType = damageType;
            KillVfx = killVfx;
            PopupStyle = popupStyle;
            VisualTier = visualTier;
            IsCritical = isCritical;
            IsFollowUp = isFollowUp;
        }

        public DamageInfo WithKillVfx(VfxDefinition killVfx)
        {
            return new DamageInfo(Amount, Source, HitPosition, DamageType, killVfx, PopupStyle, VisualTier, IsCritical, IsFollowUp);
        }

        public DamageInfo WithPopupStyle(DamagePopupStyle popupStyle)
        {
            return new DamageInfo(Amount, Source, HitPosition, DamageType, KillVfx, popupStyle, VisualTier, IsCritical, IsFollowUp);
        }

        /// <summary>Same event with another amount / type (mechanic towers rescale the base shot) - visual flags kept.</summary>
        public DamageInfo WithAmount(float amount, DamageType damageType)
        {
            return new DamageInfo(amount, Source, HitPosition, damageType, KillVfx, PopupStyle, VisualTier, IsCritical, IsFollowUp);
        }

        public DamageInfo AsFollowUp()
        {
            return new DamageInfo(Amount, Source, HitPosition, DamageType, KillVfx, PopupStyle, VisualTier, IsCritical, true);
        }
    }
}
