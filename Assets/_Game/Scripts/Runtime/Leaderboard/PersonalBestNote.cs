namespace AlienDefense.Leaderboards
{
    /// <summary>The "new personal best" hand-off from a won level to MainMenu (toast + NEW RECORD tag). In memory for
    /// the app session only. ApplicationServices is rebuilt on every scene load, so the app root owns one instance and
    /// passes it to each LeaderboardService it builds (same pattern as PendingRewardPresentation).</summary>
    public sealed class PersonalBestNote
    {
        private string _pendingLevelId;
        private int _pendingImprovement;

        /// <summary>The level whose best the last victory of this session raised; not consumed.</summary>
        public string RecentLevelId { get; private set; }

        public void Note(string levelId, int improvement)
        {
            if (string.IsNullOrEmpty(levelId)) return;
            _pendingLevelId = levelId;
            _pendingImprovement = improvement;
            RecentLevelId = levelId;
        }

        /// <summary>One shot: returns the pending note and clears it.</summary>
        public bool Take(out string levelId, out int improvement)
        {
            levelId = _pendingLevelId;
            improvement = _pendingImprovement;
            _pendingLevelId = null;
            _pendingImprovement = 0;
            return !string.IsNullOrEmpty(levelId);
        }
    }
}
