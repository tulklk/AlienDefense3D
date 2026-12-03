using System.Collections.Generic;
using AlienDefense.Save;

namespace AlienDefense.Meta
{
    /// <summary>Validates and pays a list of configured reward lines (coins, gems, meta items) through
    /// PlayerProfileService's validated mutators. Shared by mission, milestone and leaderboard-season claims so every
    /// claim pays the same way the campaign objective chests do (ObjectiveRewardEntry lines). It never decides WHETHER
    /// a reward may be paid - the caller marks its claim key inside the same save batch first.</summary>
    public static class RewardBundleGranter
    {
        /// <summary>False when a line is malformed or names an item the catalog does not know (nothing is paid then).
        /// A null catalog skips the item lookup (tests / scenes without inventory).</summary>
        public static bool Validate(IReadOnlyList<ObjectiveRewardEntry> rewards, MetaItemCatalog catalog, out string error)
        {
            error = null;
            if (rewards == null)
            {
                return true;
            }

            for (int i = 0; i < rewards.Count; i++)
            {
                ObjectiveRewardEntry entry = rewards[i];
                if (entry == null || entry.Amount <= 0)
                {
                    continue;
                }

                if (entry.Kind != ObjectiveRewardKind.MetaItem)
                {
                    continue;
                }

                if (string.IsNullOrWhiteSpace(entry.ItemId))
                {
                    error = "reward line " + i + " has no item id";
                    return false;
                }

                if (catalog != null && !catalog.TryGet(entry.ItemId, out _))
                {
                    error = "unknown item id '" + entry.ItemId + "'";
                    return false;
                }
            }

            return true;
        }

        /// <summary>Mail 5.0: true when the bundle pays Gems but this account's Gems are server-authoritative. Such a bundle has
        /// no server-validated grant path yet, so the claim must NOT happen (it stays claimable): granting it would mark it claimed
        /// while the local Gems grant is refused - the player would silently lose the Gems.</summary>
        public static bool NeedsServerWallet(PlayerProfileService profile, IReadOnlyList<ObjectiveRewardEntry> rewards)
        {
            if (profile == null || rewards == null || !profile.GemsAreServerAuthoritative) return false;
            for (int i = 0; i < rewards.Count; i++)
            {
                if (rewards[i] != null && rewards[i].Kind == ObjectiveRewardKind.Gems && rewards[i].Amount > 0) return true;
            }

            return false;
        }

        /// <summary>Pays every positive line and appends what was paid to <paramref name="granted"/>. Call inside the
        /// caller's PlayerProfileService batch so the claim flag and the payout land in one save.</summary>
        public static void Grant(PlayerProfileService profile, IReadOnlyList<ObjectiveRewardEntry> rewards, List<GrantedObjectiveReward> granted)
        {
            if (profile == null || rewards == null)
            {
                return;
            }

            for (int i = 0; i < rewards.Count; i++)
            {
                ObjectiveRewardEntry entry = rewards[i];
                if (entry == null || entry.Amount <= 0)
                {
                    continue;
                }

                switch (entry.Kind)
                {
                    case ObjectiveRewardKind.Coins:
                        profile.AddMetaCurrency(entry.Amount);
                        granted?.Add(new GrantedObjectiveReward(ObjectiveRewardKind.Coins, null, entry.Amount));
                        break;
                    case ObjectiveRewardKind.Gems:
                        profile.AddGems(entry.Amount);
                        granted?.Add(new GrantedObjectiveReward(ObjectiveRewardKind.Gems, null, entry.Amount));
                        break;
                    default:
                        profile.AddItem(entry.ItemId, entry.Amount);
                        granted?.Add(new GrantedObjectiveReward(ObjectiveRewardKind.MetaItem, entry.ItemId, entry.Amount));
                        break;
                }
            }
        }
    }
}
