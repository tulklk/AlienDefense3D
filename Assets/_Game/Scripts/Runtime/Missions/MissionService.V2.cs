using System;
using System.Collections.Generic;
using AlienDefense.Economy;
using AlienDefense.Meta;
using UnityEngine;

namespace AlienDefense.Missions
{
    /// <summary>Progress of one campaign chapter (all campaign missions of one level).</summary>
    public readonly struct ChapterStatus
    {
        public readonly string LevelId;
        public readonly int Total;
        public readonly int Claimed;
        public readonly int Ready;
        public readonly bool Locked;

        public ChapterStatus(string levelId, int total, int claimed, int ready, bool locked)
        {
            LevelId = levelId;
            Total = total;
            Claimed = claimed;
            Ready = ready;
            Locked = locked;
        }

        public bool Mastered => Total > 0 && Claimed >= Total;
    }

    /// <summary>Galactic Missions V2 additions: Claim All, campaign chapters, achievement tier details and the
    /// one-time honouring of the legacy single daily quest.</summary>
    public sealed partial class MissionService
    {
        private readonly List<string> _chapterIds = new List<string>(8);

        /// <summary>Pays every claimable mission of a tab (and, for Daily / Weekly, every milestone the new points
        /// reach) in ONE profile batch = one save. Each key is still marked before it is paid, so nothing can be paid
        /// twice; an invalid reward line is skipped (and logged), never half-paid. Returns how many were claimed.</summary>
        public int TryClaimAll(MissionCategory category, List<GrantedObjectiveReward> granted)
        {
            granted?.Clear();
            if (!IsAvailable || _claimInProgress)
            {
                return 0;
            }

            EnsureCurrent();
            int claimed = 0;
            var lines = new List<GrantedObjectiveReward>(16);
            _claimInProgress = true;
            _profile.BeginBatch();
            try
            {
                for (int i = 0; i < _valid.Count; i++)
                {
                    MissionDefinition d = _valid[i];
                    if (d.Category != category) continue;
                    MissionStatus s = GetStatus(d);
                    if (s.State != MissionState.ReadyToClaim) continue;
                    if (!RewardBundleGranter.Validate(d.Rewards, _items, out string error))
                    {
                        Debug.LogError("[MissionService] Claim All skipped '" + d.Id + "': " + error);
                        continue;
                    }

                    if (RewardBundleGranter.NeedsServerWallet(_profile, d.Rewards)) continue; // stays claimable (server Gems)

                    if (!_profile.TryMarkMissionKeyClaimed(s.ClaimKey)) continue;
                    RewardBundleGranter.Grant(_profile, d.Rewards, lines);
                    claimed++;
                }

                if (category == MissionCategory.Daily || category == MissionCategory.Weekly)
                {
                    int points = GetPoints(category);
                    for (int i = 0; i < _catalog.Milestones.Count; i++)
                    {
                        MissionMilestone m = _catalog.Milestones[i];
                        if (m == null || m.Category != category || points < m.PointsRequired) continue;
                        string key = MilestoneKeyOf(m);
                        if (_profile.IsMissionKeyClaimed(key) || !RewardBundleGranter.Validate(m.Rewards, _items, out _)) continue;
                        if (RewardBundleGranter.NeedsServerWallet(_profile, m.Rewards)) continue; // stays claimable (server Gems)
                        if (!_profile.TryMarkMissionKeyClaimed(key)) continue;
                        RewardBundleGranter.Grant(_profile, m.Rewards, lines);
                        claimed++;
                    }
                }
            }
            finally
            {
                _profile.EndBatch();
                _claimInProgress = false;
            }

            if (granted != null) MergeRewards(lines, granted);
            if (claimed > 0) Changed?.Invoke();
            return claimed;
        }

        /// <summary>Adds identical reward lines together (one card per currency / item in the reveal).</summary>
        public static void MergeRewards(List<GrantedObjectiveReward> source, List<GrantedObjectiveReward> target)
        {
            for (int i = 0; i < source.Count; i++)
            {
                GrantedObjectiveReward r = source[i];
                int found = -1;
                for (int j = 0; j < target.Count; j++)
                {
                    if (target[j].Kind == r.Kind && target[j].ItemId == r.ItemId) { found = j; break; }
                }

                if (found < 0) target.Add(r);
                else target[found] = new GrantedObjectiveReward(r.Kind, r.ItemId, target[found].Amount + r.Amount);
            }
        }

        // ------------------------------------------------------------------ campaign chapters

        /// <summary>Level ids that own campaign missions, in catalog order (= chapter order).</summary>
        public void GetChapterLevelIds(List<string> results)
        {
            results.Clear();
            for (int i = 0; i < _valid.Count; i++)
            {
                MissionDefinition d = _valid[i];
                if (d.Category == MissionCategory.Campaign && !string.IsNullOrEmpty(d.LevelId) && !results.Contains(d.LevelId))
                {
                    results.Add(d.LevelId);
                }
            }
        }

        /// <summary>The campaign missions of one chapter, in catalog order.</summary>
        public void GetChapterMissions(string levelId, List<MissionStatus> results)
        {
            results.Clear();
            if (!IsAvailable) return;
            for (int i = 0; i < _valid.Count; i++)
            {
                MissionDefinition d = _valid[i];
                if (d.Category == MissionCategory.Campaign && d.LevelId == levelId) results.Add(GetStatus(d));
            }
        }

        public ChapterStatus GetChapter(string levelId)
        {
            int total = 0, claimed = 0, ready = 0;
            bool locked = true;
            for (int i = 0; i < _valid.Count; i++)
            {
                MissionDefinition d = _valid[i];
                if (d.Category != MissionCategory.Campaign || d.LevelId != levelId) continue;
                total++;
                MissionStatus s = GetStatus(d);
                if (s.State == MissionState.Claimed) claimed++;
                else if (s.State == MissionState.ReadyToClaim) ready++;
                if (s.State != MissionState.Locked) locked = false;
            }

            return new ChapterStatus(levelId, total, claimed, ready, locked);
        }

        /// <summary>The chapter the player is working on: the first unlocked one not mastered yet (else the last).</summary>
        public string GetCurrentChapterLevelId()
        {
            GetChapterLevelIds(_chapterIds);
            string last = null;
            for (int i = 0; i < _chapterIds.Count; i++)
            {
                ChapterStatus c = GetChapter(_chapterIds[i]);
                if (!c.Locked) last = _chapterIds[i];
                if (!c.Locked && !c.Mastered) return _chapterIds[i];
            }

            return last ?? (_chapterIds.Count > 0 ? _chapterIds[0] : null);
        }

        // ------------------------------------------------------------------ achievements

        /// <summary>Achievement group ids (a single ungrouped achievement uses its own id), in catalog order.</summary>
        public void GetAchievementGroups(List<string> results)
        {
            results.Clear();
            for (int i = 0; i < _valid.Count; i++)
            {
                MissionDefinition d = _valid[i];
                if (d.Category != MissionCategory.Achievement) continue;
                string g = string.IsNullOrEmpty(d.Group) ? d.Id : d.Group;
                if (!results.Contains(g)) results.Add(g);
            }
        }

        /// <summary>Every tier of a group, lowest first (an ungrouped achievement = one tier).</summary>
        public void GetGroupTiers(string group, List<MissionStatus> results)
        {
            results.Clear();
            for (int i = 0; i < _valid.Count; i++)
            {
                MissionDefinition d = _valid[i];
                if (d.Category != MissionCategory.Achievement) continue;
                if ((string.IsNullOrEmpty(d.Group) ? d.Id : d.Group) == group) results.Add(GetStatus(d));
            }

            results.Sort((a, b) =>
            {
                int c = a.Definition.Tier.CompareTo(b.Definition.Tier);
                return c != 0 ? c : a.Definition.Target.CompareTo(b.Definition.Target);
            });
        }

        public MissionDefinition FindDefinition(string id)
        {
            for (int i = 0; i < _valid.Count; i++)
            {
                if (_valid[i].Id == id) return _valid[i];
            }

            return null;
        }

        /// <summary>Completed achievement tiers (claimed or ready) / all tiers - the collection meter.</summary>
        public void GetHonorsProgress(out int unlocked, out int total)
        {
            unlocked = 0;
            total = 0;
            for (int i = 0; i < _valid.Count; i++)
            {
                MissionDefinition d = _valid[i];
                if (d.Category != MissionCategory.Achievement) continue;
                total++;
                MissionState s = GetStatus(d).State;
                if (s == MissionState.Claimed || s == MissionState.ReadyToClaim) unlocked++;
            }
        }

        // ------------------------------------------------------------------ legacy daily quest

        /// <summary>True when the old single daily quest ("complete 1 level today") was completed on or before the day
        /// the unified missions took over and its 30 coins were never claimed. It stays claimable once (same rule as
        /// before: until the UTC day ends); the Alien Defender mission covers every later day.</summary>
        public bool IsLegacyQuestClaimable(out int coins)
        {
            coins = DailyQuestRewardTable.CoinReward;
            if (_profile == null) return false;
            long cutoff = _profile.LegacyQuestCutoffUtcTicks;
            long questDay = _profile.LegacyQuestDayUtcTicks;
            if (cutoff <= 0 || questDay <= 0) return false;
            if (new DateTime(questDay, DateTimeKind.Utc).Date > new DateTime(cutoff, DateTimeKind.Utc).Date) return false;
            DateTime now = _clock.UtcNow;
            return _profile.IsDailyQuestCompleted(now) && !_profile.IsDailyQuestClaimed(now);
        }

        /// <summary>Claims the legacy quest through the profile's original, atomic claim (no second payout path).</summary>
        public bool TryClaimLegacyQuest(List<GrantedObjectiveReward> granted)
        {
            granted?.Clear();
            if (!IsLegacyQuestClaimable(out int coins)) return false;
            if (!_profile.TryClaimDailyQuest(_clock.UtcNow, coins, out int paid) || paid <= 0) return false;
            granted?.Add(new GrantedObjectiveReward(ObjectiveRewardKind.Coins, null, paid));
            Changed?.Invoke();
            return true;
        }
    }
}
