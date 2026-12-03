using System;
using AlienDefense.Enemies;
using AlienDefense.Progression;
using UnityEngine;

namespace AlienDefense.Meta.Loot
{
    /// <summary>When a drop line can pay out.</summary>
    [Flags]
    public enum LootTrigger
    {
        /// <summary>The UFO's tractor beam finished abducting the enemy.</summary>
        Captured = 1,

        /// <summary>The enemy was killed (towers, missiles, UFO damage).</summary>
        Defeated = 2,

        Any = Captured | Defeated,
    }

    /// <summary>One possible drop: a resource, an amount range and a chance. Rolled independently.</summary>
    [Serializable]
    public struct LootDrop
    {
        public VictoryRewardType Resource;

        [Min(0)]
        public int MinAmount;

        [Min(0)]
        public int MaxAmount;

        [Range(0f, 1f)]
        public float Chance;

        public LootTrigger Trigger;

        public bool IsValid => MaxAmount > 0 && Chance > 0f && MaxAmount >= MinAmount;
    }

    /// <summary>Drops for one enemy id (EnemyDefinition.Id). Replaces the default normal-rank drops for that enemy.</summary>
    [Serializable]
    public sealed class EnemyLootEntry
    {
        public string EnemyId;
        public LootDrop[] Drops = Array.Empty<LootDrop>();
    }

    /// <summary>Drops for absorbed props, matched by name keyword (case-insensitive, first matching rule wins) -
    /// animals give Bio Samples, vehicles and machines give Scrap. Props carry no category of their own.</summary>
    [Serializable]
    public sealed class PropLootRule
    {
        public string Label;

        [Tooltip("Any of these words in the prop's name (or its parent's) selects this rule.")]
        public string[] Keywords = Array.Empty<string>();

        public LootDrop Drop;
    }

    /// <summary>Everything the battlefield can drop, in one asset (MetaContentCatalog.BattleLoot):
    /// default normal-enemy drops, per-enemy overrides, extra drops by rank (mini boss / final boss) and prop rules.
    /// BattleLootTracker rolls it; LevelRewardService pays the total on victory.</summary>
    [CreateAssetMenu(fileName = "BattleLootTable", menuName = "AlienDefense/Meta/Battle Loot Table")]
    public sealed class BattleLootTable : ScriptableObject
    {
        [Header("Enemies")]
        [SerializeField]
        [Tooltip("Normal-rank enemies without their own entry below.")]
        private LootDrop[] _defaultEnemyDrops = Array.Empty<LootDrop>();

        [SerializeField]
        private EnemyLootEntry[] _enemyOverrides = Array.Empty<EnemyLootEntry>();

        [SerializeField]
        [Tooltip("Added on top of the enemy's own drops when it spawned as a mini boss.")]
        private LootDrop[] _miniBossDrops = Array.Empty<LootDrop>();

        [SerializeField]
        [Tooltip("Added on top of the enemy's own drops when it spawned as the level's final boss.")]
        private LootDrop[] _finalBossDrops = Array.Empty<LootDrop>();

        [Header("Props (tractor-absorbed scenery)")]
        [SerializeField]
        private PropLootRule[] _propRules = Array.Empty<PropLootRule>();

        [Header("Economy")]
        [SerializeField, Min(0f)]
        [Tooltip("Multiplies every rolled amount (rounded, min 1 when something dropped). Economy tuning knob.")]
        private float _battleRewardMultiplier = 1f;

        [Header("Presentation")]
        [SerializeField]
        [Tooltip("Icons for the in-battle '+N' popups come from the same catalog the victory panel uses.")]
        private AlienDefense.UI.VictoryRewardCatalog _rewardCatalog;

        [SerializeField]
        [Tooltip("Tower kills of normal enemies drop silently (they happen constantly); captures, bosses and props " +
            "always show a popup.")]
        private bool _popupOnNormalKills;

        public LootDrop[] DefaultEnemyDrops => _defaultEnemyDrops;
        public EnemyLootEntry[] EnemyOverrides => _enemyOverrides;
        public LootDrop[] MiniBossDrops => _miniBossDrops;
        public LootDrop[] FinalBossDrops => _finalBossDrops;
        public PropLootRule[] PropRules => _propRules;
        public float BattleRewardMultiplier => _battleRewardMultiplier;
        public AlienDefense.UI.VictoryRewardCatalog RewardCatalog => _rewardCatalog;
        public bool PopupOnNormalKills => _popupOnNormalKills;

        /// <summary>The drops that apply to an enemy of this id at its base rank (normal drops).</summary>
        public LootDrop[] GetEnemyDrops(string enemyId)
        {
            if (!string.IsNullOrEmpty(enemyId) && _enemyOverrides != null)
            {
                for (int i = 0; i < _enemyOverrides.Length; i++)
                {
                    EnemyLootEntry entry = _enemyOverrides[i];
                    if (entry != null && entry.EnemyId == enemyId)
                    {
                        return entry.Drops ?? Array.Empty<LootDrop>();
                    }
                }
            }

            return _defaultEnemyDrops ?? Array.Empty<LootDrop>();
        }

        public LootDrop[] GetRankDrops(EnemyRank rank)
        {
            switch (rank)
            {
                case EnemyRank.MiniBoss:
                    return _miniBossDrops ?? Array.Empty<LootDrop>();
                case EnemyRank.FinalBoss:
                    return _finalBossDrops ?? Array.Empty<LootDrop>();
                default:
                    return Array.Empty<LootDrop>();
            }
        }

        /// <summary>First rule whose keyword appears in <paramref name="lowerName"/> (already lower-case).</summary>
        public PropLootRule FindPropRule(string lowerName)
        {
            if (string.IsNullOrEmpty(lowerName) || _propRules == null)
            {
                return null;
            }

            for (int i = 0; i < _propRules.Length; i++)
            {
                PropLootRule rule = _propRules[i];
                if (rule?.Keywords == null)
                {
                    continue;
                }

                for (int k = 0; k < rule.Keywords.Length; k++)
                {
                    string keyword = rule.Keywords[k];
                    if (!string.IsNullOrEmpty(keyword) && lowerName.Contains(keyword))
                    {
                        return rule;
                    }
                }
            }

            return null;
        }

        public Sprite GetIcon(VictoryRewardType type)
        {
            return _rewardCatalog != null && _rewardCatalog.TryGet(type, out AlienDefense.UI.VictoryRewardCatalog.Entry entry)
                ? entry.Icon
                : null;
        }
    }
}
