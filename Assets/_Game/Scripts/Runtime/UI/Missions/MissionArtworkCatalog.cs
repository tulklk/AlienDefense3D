using System;
using System.Collections.Generic;
using AlienDefense.Missions;
using UnityEngine;

namespace AlienDefense.UI.Missions
{
    /// <summary>Galactic Missions presentation artwork (the official owner art set, referenced as sprites). Data only:
    /// it never decides a mission / honor / reward state, it only maps the authoritative state the presenter passes in to a
    /// sprite. Filled by AlienDefense > UI > Galactic Missions > Rebind Official Artwork (stable ids, never list positions).
    /// Mission icon order: exact mission id -> objective type -> legacy MissionIcon -> generic fallback.</summary>
    [CreateAssetMenu(menuName = "AlienDefense/Missions/Mission Artwork Catalog", fileName = "MissionArtworkCatalog")]
    public sealed class MissionArtworkCatalog : ScriptableObject
    {
        [Serializable]
        public struct IdIcon
        {
            public string MissionId;
            public Sprite Icon;
        }

        [Serializable]
        public struct ObjectiveIcon
        {
            public MissionObjective Objective;
            public Sprite Icon;
        }

        [Serializable]
        public struct LegacyIcon
        {
            public MissionIcon Icon;
            public Sprite Sprite;
        }

        /// <summary>Complete badges of one honor group, one per SUPPORTED tier (the game has no Epic tier), plus the
        /// standalone emblem (toasts, social cards).</summary>
        [Serializable]
        public struct HonorBadgeSet
        {
            public string Group;
            public Sprite Locked;
            public Sprite Bronze;
            public Sprite Silver;
            public Sprite Gold;
            public Sprite Legendary;
            public Sprite Emblem;
        }

        [Header("Mission icons")]
        [SerializeField] private List<IdIcon> _missionIcons = new List<IdIcon>();
        [SerializeField] private List<ObjectiveIcon> _objectiveIcons = new List<ObjectiveIcon>();
        [SerializeField] private List<LegacyIcon> _legacyIcons = new List<LegacyIcon>();
        [SerializeField] private Sprite _fallbackIcon;

        [Header("Honors")]
        [SerializeField] private List<HonorBadgeSet> _honors = new List<HonorBadgeSet>();
        [Tooltip("Shown while a secret honor is still hidden (never reveals the real badge).")]
        [SerializeField] private Sprite _secretBadge;

        [Tooltip("Official HonorFrames (Locked, Bronze, Silver, Gold, Legendary) for honors WITHOUT a complete badge (frame + emblem composition).")]
        [SerializeField] private Sprite[] _frames = Array.Empty<Sprite>();

        [Header("Reward track chests")]
        [SerializeField] private Sprite _chestLocked;
        [SerializeField] private Sprite _chestClaimable;
        [SerializeField] private Sprite _chestClaimed;

        [Header("Status icons")]
        [SerializeField] private Sprite _statusCompleted;
        [SerializeField] private Sprite _statusLocked;
        [SerializeField] private Sprite _statusNotification;
        [SerializeField] private Sprite _statusNext;

        public Sprite ChestLocked => _chestLocked;
        public Sprite ChestClaimable => _chestClaimable;
        public Sprite ChestClaimed => _chestClaimed;
        public Sprite StatusCompleted => _statusCompleted;
        public Sprite StatusLocked => _statusLocked;
        public Sprite StatusNotification => _statusNotification;
        public Sprite StatusNext => _statusNext;
        public Sprite FallbackIcon => _fallbackIcon;
        public IReadOnlyList<HonorBadgeSet> Honors => _honors;

        public enum IconRule
        {
            None,
            MissionId,
            Objective,
            LegacyIcon,
            Fallback,
        }

        public Sprite ResolveMissionIcon(MissionDefinition d) => ResolveMissionIcon(d, out _);

        public Sprite ResolveMissionIcon(MissionDefinition d, out IconRule rule)
        {
            rule = IconRule.None;
            if (d == null) return null;
            foreach (IdIcon e in _missionIcons)
            {
                if (e.Icon != null && string.Equals(e.MissionId, d.Id, StringComparison.Ordinal))
                {
                    rule = IconRule.MissionId;
                    return e.Icon;
                }
            }

            foreach (ObjectiveIcon e in _objectiveIcons)
            {
                if (e.Icon != null && e.Objective == d.Objective)
                {
                    rule = IconRule.Objective;
                    return e.Icon;
                }
            }

            Sprite legacy = ResolveLegacy(d.Icon);
            if (legacy != null)
            {
                rule = IconRule.LegacyIcon;
                return legacy;
            }

            rule = _fallbackIcon != null ? IconRule.Fallback : IconRule.None;
            return _fallbackIcon;
        }

        /// <summary>Official art for an old MissionIcon value (rail / toast / rewards callers that only know the enum).</summary>
        public Sprite ResolveLegacy(MissionIcon icon)
        {
            foreach (LegacyIcon e in _legacyIcons)
            {
                if (e.Sprite != null && e.Icon == icon) return e.Sprite;
            }

            return null;
        }

        public bool TryGetHonor(string group, out HonorBadgeSet set)
        {
            foreach (HonorBadgeSet s in _honors)
            {
                if (string.Equals(s.Group, group, StringComparison.Ordinal))
                {
                    set = s;
                    return true;
                }
            }

            set = default;
            return false;
        }

        /// <summary>Complete badge for the AUTHORITATIVE displayed tier (None = not earned yet = Locked art). A hidden secret
        /// honor always gets the secret badge. Null = no official art for this group / tier (the caller keeps its fallback).</summary>
        public Sprite ResolveBadge(string group, MissionTier tier, bool hiddenSecret)
        {
            if (hiddenSecret) return _secretBadge;
            if (!TryGetHonor(group, out HonorBadgeSet s)) return null;
            switch (tier)
            {
                case MissionTier.Bronze: return s.Bronze;
                case MissionTier.Silver: return s.Silver;
                case MissionTier.Gold: return s.Gold;
                case MissionTier.Legendary: return s.Legendary;
                default: return s.Locked;
            }
        }

        /// <summary>Official frame for composition (index = MissionTier: 0 locked .. 4 legendary); null = none.</summary>
        public Sprite ResolveFrame(MissionTier tier)
        {
            int i = (int)tier;
            return _frames != null && i >= 0 && i < _frames.Length ? _frames[i] : null;
        }

        public Sprite ResolveEmblem(string group) => TryGetHonor(group, out HonorBadgeSet s) ? s.Emblem : null;

        /// <summary>Reward track chest for the milestone state from MissionService (claimed wins, then claimable, else locked).</summary>
        public Sprite ResolveChest(bool claimable, bool claimed) => claimed ? _chestClaimed : claimable ? _chestClaimable : _chestLocked;
    }
}
