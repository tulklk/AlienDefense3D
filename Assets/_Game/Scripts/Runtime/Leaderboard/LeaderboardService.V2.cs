using System;
using AlienDefense.Save;

namespace AlienDefense.Leaderboards
{
    /// <summary>Galactic Rankings V2 additions: public visibility (with an honest sync state), current season, friends
    /// availability and the "new personal best" hand-off to the menu.</summary>
    public sealed partial class LeaderboardService
    {
        private IFriendsProvider _friends = new UnavailableFriendsProvider();
        private SeasonInfo? _season;
        private bool _seasonRequested;
        /// <summary>The level whose best the last victory of this session raised (NEW RECORD tag); not consumed.</summary>
        public string RecentPersonalBestLevelId => _bestNote.RecentLevelId;

        public bool FriendsAvailable => _friends != null && _friends.IsAvailable;
        public bool IsPublic => _profile == null || !_profile.LeaderboardHideFromPublic;
        public bool VisibilitySyncPending => _profile != null && _profile.LeaderboardVisibilitySyncPending;

        /// <summary>Replace when a real friends backend exists (never a fake list).</summary>
        public void SetFriendsProvider(IFriendsProvider provider)
        {
            _friends = provider ?? new UnavailableFriendsProvider();
        }

        /// <summary>Saves the choice locally right away. Online, it is also sent to the server and only reported as
        /// Synced when the server acknowledges; offline it stays "pending sync" (never claimed as updated online).</summary>
        public VisibilityChangeResult SetPublicVisibility(bool isPublic, Action<VisibilityChangeResult> onSynced = null)
        {
            if (_profile == null) return VisibilityChangeResult.Unchanged;
            bool hide = !isPublic;
            if (_profile.LeaderboardHideFromPublic == hide && !_profile.LeaderboardVisibilitySyncPending)
            {
                return VisibilityChangeResult.Unchanged;
            }

            _profile.SetLeaderboardHideFromPublic(hide);
            if (!IsOnline)
            {
                return VisibilityChangeResult.SavedLocallyPendingSync;
            }

            _remote.SetVisibility(isPublic, ok =>
            {
                if (ok) _profile.MarkLeaderboardVisibilitySynced();
                onSynced?.Invoke(ok ? VisibilityChangeResult.Synced : VisibilityChangeResult.SavedLocallyPendingSync);
            });
            return VisibilityChangeResult.SavedLocallyPendingSync;
        }

        /// <summary>The server's current season (cached for the session). Null offline - the UI then says the season has
        /// not started instead of running a fake countdown.</summary>
        public void RequestCurrentSeason(Action<SeasonInfo?> onDone)
        {
            if (_seasonRequested)
            {
                onDone?.Invoke(_season);
                return;
            }

            _remote.FetchCurrentSeason(season =>
            {
                _seasonRequested = true;
                _season = season;
                onDone?.Invoke(season);
            });
        }

        /// <summary>True when this build reads the server season board (seasons enabled for its UGS environment).</summary>
        public bool HasSeasonBoard => _remote.HasSeasonBoard;

        /// <summary>Forgets the cached season so the next request asks the server again (manual refresh).</summary>
        public void InvalidateSeason() => _seasonRequested = false;

        public SeasonRankTier TierForSeasonScore(int score) => SeasonRules.TierForScore(score, _config != null ? _config.SeasonTierThresholds : null);

        /// <summary>Remembers a new personal best for the menu's notification (in memory, app session only).</summary>
        private void NotePersonalBest(string levelId)
        {
            if (_profile != null && _profile.LastRecordWasNewBest)
            {
                _bestNote.Note(levelId, _profile.LastRecordImprovement);
            }
        }

        /// <summary>One-shot: the level whose personal best the last victory raised (and by how much).</summary>
        public bool TakePendingPersonalBest(out string levelId, out int improvement)
        {
            return _bestNote.Take(out levelId, out improvement);
        }

        public bool LastVictoryWasNewBest(out int improvement)
        {
            improvement = _profile != null ? _profile.LastRecordImprovement : 0;
            return _profile != null && _profile.LastRecordWasNewBest;
        }
    }
}
