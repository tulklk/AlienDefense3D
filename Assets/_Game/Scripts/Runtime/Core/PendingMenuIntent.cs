namespace AlienDefense.Core
{
    /// <summary>What MainMenu should open right after it loads (e.g. the victory panel's "Missions" button). Owned by
    /// ApplicationServices like PendingRewardPresentation; consumed once, so reloading the menu never reopens it.</summary>
    public sealed class PendingMenuIntent
    {
        public enum Target
        {
            None = 0,
            Missions = 1,
            Leaderboard = 2,
            Events = 3
        }

        private Target _target;

        public void Set(Target target)
        {
            _target = target;
        }

        public Target Consume()
        {
            Target t = _target;
            _target = Target.None;
            return t;
        }
    }
}
