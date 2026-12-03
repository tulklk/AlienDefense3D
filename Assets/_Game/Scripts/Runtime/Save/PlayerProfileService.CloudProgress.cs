using System;
using System.Collections.Generic;
using UnityEngine;

namespace AlienDefense.Save
{
    /// <summary>The PROGRESSION subset that the Development cloud-progress prototype synchronizes (cloud_progress.js
    /// accepts exactly these fields). Economy (coins, gems, energy, inventory, rewards, purchases) is deliberately absent:
    /// it has no server authority yet and is never uploaded or restored.</summary>
    [Serializable]
    public sealed class CloudProgressPayload
    {
        public string HighestUnlockedLevelId;
        public List<CloudLevelProgress> Levels = new List<CloudLevelProgress>();
        public int PlayerExperience;
        public List<string> UnlockedTowerIds = new List<string>();

        public bool HasProgress => PlayerExperience > 0 || (Levels != null && Levels.Exists(l => l.IsCompleted || l.CompletionCount > 0));
    }

    [Serializable]
    public sealed class CloudLevelProgress
    {
        public string LevelId;
        public bool IsCompleted;
        public int BestStars;
        public int CompletionCount;
        public int BestRemainingHpPercent;
    }

    public sealed partial class PlayerProfileService
    {
        public CloudProgressPayload ExportCloudProgress()
        {
            var p = new CloudProgressPayload { HighestUnlockedLevelId = _data.HighestUnlockedLevelId ?? string.Empty, PlayerExperience = Mathf.Max(0, _data.PlayerExperience) };
            foreach (LevelProgressSaveData l in _data.LevelProgress)
            {
                if (l == null || string.IsNullOrEmpty(l.LevelId)) continue;
                p.Levels.Add(new CloudLevelProgress { LevelId = l.LevelId, IsCompleted = l.IsCompleted, BestStars = Mathf.Clamp(l.BestStars, 0, 3),
                    CompletionCount = Mathf.Max(0, l.CompletionCount), BestRemainingHpPercent = Mathf.Clamp(l.BestRemainingHpPercent, 0, 100) });
            }

            p.UnlockedTowerIds.AddRange(_data.UnlockedTowerIds);
            return p;
        }

        /// <summary>Merges cloud progression into this account MONOTONICALLY: a level / XP / tower can only be gained,
        /// never lost, so applying the same payload twice or in any order gives the same result (idempotent). Returns
        /// true when anything changed. Never touches economy, rewards, settings or the owner.</summary>
        public bool MergeCloudProgress(CloudProgressPayload cloud)
        {
            if (cloud == null) return false;
            bool changed = false;
            if (cloud.PlayerExperience > _data.PlayerExperience)
            {
                _data.PlayerExperience = cloud.PlayerExperience;
                changed = true;
            }

            foreach (CloudLevelProgress c in cloud.Levels ?? new List<CloudLevelProgress>())
            {
                if (c == null || string.IsNullOrEmpty(c.LevelId)) continue;
                LevelProgressSaveData l = FindOrCreateLevelProgress(c.LevelId);
                if (c.IsCompleted && !l.IsCompleted) { l.IsCompleted = true; changed = true; }
                if (c.BestStars > l.BestStars) { l.BestStars = Mathf.Clamp(c.BestStars, 0, 3); changed = true; }
                if (c.CompletionCount > l.CompletionCount) { l.CompletionCount = c.CompletionCount; changed = true; }
                if (c.BestRemainingHpPercent > l.BestRemainingHpPercent) { l.BestRemainingHpPercent = Mathf.Clamp(c.BestRemainingHpPercent, 0, 100); changed = true; }
            }

            foreach (string t in cloud.UnlockedTowerIds ?? new List<string>())
            {
                if (!string.IsNullOrEmpty(t) && !_data.UnlockedTowerIds.Contains(t)) { _data.UnlockedTowerIds.Add(t); changed = true; }
            }

            if (LevelOrder(cloud.HighestUnlockedLevelId) > LevelOrder(_data.HighestUnlockedLevelId))
            {
                _data.HighestUnlockedLevelId = cloud.HighestUnlockedLevelId;
                changed = true;
            }

            if (changed) RequestImmediateSave();
            return changed;
        }

        /// <summary>"level_07" -> 7; unknown formats rank lowest (never replace a known level with an unknown one).</summary>
        public static int LevelOrder(string levelId)
        {
            if (string.IsNullOrEmpty(levelId)) return -1;
            int us = levelId.LastIndexOf('_');
            return us >= 0 && int.TryParse(levelId.Substring(us + 1), out int n) ? n : 0;
        }
    }
}
