using System;
using System.Collections.Generic;
using UnityEngine;

namespace AlienDefense.Online.Leaderboards
{
    /// <summary>Parses the DISPLAY mirror the Cloud Code script writes into the player's own leaderboard entry:
    /// {"v":1,"f":1,"levels":[{"id":"level_01","best":2300}, ...]}. Public data written by the server only (players
    /// cannot write once the Access Control policy is deployed); shown in the UI, never used to validate anything.</summary>
    public static class ServerBoardMetadata
    {
        public const int MaxLevels = 64;

        [Serializable]
        private sealed class Level
        {
            public string id;
            public int best;
        }

        [Serializable]
        private sealed class Mirror
        {
            public int v;
            public int f;
            public Level[] levels;
        }

        public static bool TryParse(string json, out Dictionary<string, int> bests, out int formulaVersion)
        {
            bests = null;
            formulaVersion = 0;
            if (string.IsNullOrEmpty(json) || json.Length > 8192) return false;
            Mirror m;
            try
            {
                m = JsonUtility.FromJson<Mirror>(json);
            }
            catch (Exception)
            {
                return false;
            }

            if (m == null || m.v != 1 || m.levels == null) return false;
            bests = new Dictionary<string, int>(Math.Min(m.levels.Length, MaxLevels));
            for (int i = 0; i < m.levels.Length && bests.Count < MaxLevels; i++)
            {
                Level l = m.levels[i];
                if (l == null || string.IsNullOrEmpty(l.id) || l.id.Length > 64) continue;
                bests[l.id] = Math.Max(0, l.best);
            }

            formulaVersion = Math.Max(0, m.f);
            return true;
        }
    }
}
