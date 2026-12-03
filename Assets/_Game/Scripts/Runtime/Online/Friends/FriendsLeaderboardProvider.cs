using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AlienDefense.Leaderboards;
using AlienDefense.Online.Authentication;
using AlienDefense.Online.Identity;
using AlienDefense.Online.Leaderboards;

namespace AlienDefense.Online.Friends
{
    /// <summary>Friends ranking: the real All-Time scores of the player's UGS friends + the player, ranked among
    /// themselves. Unity Leaderboards has no friends board; the client read (GetScoresByPlayerIds) is a POST that the
    /// write-deny Access Control statement refuses, so the scores of exactly those ids are read SERVER-side through
    /// Cloud Code get_friends_scores (chunks of 50) - never thousands of profiles. Friends without a score are listed last as
    /// "no score yet". Public data only: name (filtered) and score.</summary>
    public sealed class FriendsLeaderboardProvider : IFriendsProvider
    {
        public const int ChunkSize = 50;

        private readonly GalacticFriendsService _friends;
        private readonly ITrustedScoreSubmitter _scores;
        private readonly IPlayerAuthenticationService _auth;
        private readonly string _boardId;

        /// <param name="boardKey">"alltime" or "season" (the script maps keys to board ids; ids never come from the client).</param>
        public FriendsLeaderboardProvider(GalacticFriendsService friends, ITrustedScoreSubmitter scores, IPlayerAuthenticationService auth, string boardKey = "alltime")
        {
            _friends = friends;
            _scores = scores;
            _auth = auth;
            _boardId = boardKey;
        }

        public bool IsAvailable => _friends != null && _scores != null && _scores.IsAvailable && !string.IsNullOrEmpty(_boardId);

        public void FetchFriendsBoard(LeaderboardQuery query, Action<LeaderboardPage> onDone)
        {
            if (onDone == null) return;
            _ = BuildAsync(query, onDone);
        }

        private async Task BuildAsync(LeaderboardQuery query, Action<LeaderboardPage> onDone)
        {
            var page = new LeaderboardPage { Source = LeaderboardDataSource.Online, Query = query, FetchedUtc = DateTime.UtcNow };
            try
            {
                if (_auth == null || !_auth.IsAuthorized)
                {
                    page.Status = LeaderboardPageStatus.NotSignedIn;
                    page.Message = "Sign in to see your alliance ranking.";
                    onDone(page);
                    return;
                }

                await _friends.EnsureLoadedAsync();
                if (_friends.State != FriendsState.Ready)
                {
                    page.Status = _friends.State == FriendsState.Offline ? LeaderboardPageStatus.NotSignedIn : LeaderboardPageStatus.ServiceError;
                    page.Message = "The Galactic Alliance is not reachable right now.";
                    onDone(page);
                    return;
                }

                string me = _auth.PlayerId;
                // One call: the SERVER reads the caller's verified friends (Friends service, blocks removed) - the client
                // never decides whose scores are returned.
                var scored = new List<RemoteScoreEntry>();
                FriendsScoresAnswer answer = await _scores.GetFriendsScoresAsync(BoardKeyFor(query, _boardId), null);
                if (answer != null && answer.status == "disabled")
                {
                    // Server-side kill switch (script enabledEnvironments): an honest "offline" state, no error.
                    page.Status = LeaderboardPageStatus.Unsupported;
                    page.Message = "ALLIANCE OFFLINE - alliance rankings are paused on the server.";
                    onDone(page);
                    return;
                }

                if (answer == null || answer.status != "ok") throw new LeaderboardBackendException(LeaderboardBackendError.ServiceUnavailable);
                if (answer.entries != null)
                {
                    foreach (FriendScoreDto e in answer.entries)
                    {
                        if (e == null || string.IsNullOrEmpty(e.playerId)) continue;
                        DateTime updated = e.updatedUtcMs > 0 ? DateTimeOffset.FromUnixTimeMilliseconds(e.updatedUtcMs).UtcDateTime : default;
                        scored.Add(new RemoteScoreEntry(e.playerId, 0, e.score, updated, null, e.playerName));
                    }
                }

                Build(page, scored, _friends.Friends, me);
                page.Status = page.Entries.Count == 0 ? LeaderboardPageStatus.Empty : LeaderboardPageStatus.Ok;
            }
            catch (LeaderboardBackendException e)
            {
                page.Status = e.Error == LeaderboardBackendError.Network ? LeaderboardPageStatus.NetworkError : LeaderboardPageStatus.ServiceError;
            }
            catch (Exception)
            {
                page.Status = LeaderboardPageStatus.ServiceError;
            }

            onDone(page);
        }

        /// <summary>Friends filter rides on LeaderboardQuery.LevelId (unused by the Friends category): "season" reads the
        /// current season board, anything else the default key. Only the two public keys can leave the client.</summary>
        public const string SeasonFilter = "season";

        public static string BoardKeyFor(LeaderboardQuery query, string defaultKey) =>
            query.LevelId == SeasonFilter ? SeasonFilter : defaultKey;

        /// <summary>Pure: ranks scored players by score (desc, ties by player id for a stable order), then friends
        /// with no score yet. Rank numbers are positions INSIDE the alliance, not global ranks.</summary>
        public static void Build(LeaderboardPage page, IReadOnlyList<RemoteScoreEntry> scored, IReadOnlyList<FriendEntry> friends, string me)
        {
            var list = new List<RemoteScoreEntry>(scored);
            list.Sort((a, b) =>
            {
                int c = b.Score.CompareTo(a.Score);
                return c != 0 ? c : string.CompareOrdinal(a.PlayerId, b.PlayerId);
            });

            var seen = new HashSet<string>();
            int rank = 0;
            foreach (RemoteScoreEntry r in list)
            {
                if (string.IsNullOrEmpty(r.PlayerId) || !seen.Add(r.PlayerId)) continue;
                double score = double.IsNaN(r.Score) || double.IsInfinity(r.Score) ? 0d : Math.Max(0d, Math.Min(int.MaxValue, r.Score));
                page.Entries.Add(new LeaderboardEntry
                {
                    Rank = ++rank,
                    Kind = LeaderboardEntryKind.Player,
                    PublicId = CommanderAlias.Tag(r.PlayerId),
                    DisplayName = CommanderNamePolicy.SafeDisplayName(r.PlayerName, r.PlayerId),
                    Handle = CommanderNamePolicy.PublicHandle(r.PlayerName),
                    Score = (int)Math.Round(score),
                    AchievedUtcTicks = r.UpdatedUtc.Ticks,
                    IsCurrentPlayer = r.PlayerId == me,
                });
                if (r.PlayerId == me) page.PlayerEntry = page.Entries[page.Entries.Count - 1];
            }

            if (friends != null)
            {
                foreach (FriendEntry f in friends)
                {
                    if (string.IsNullOrEmpty(f.MemberId) || !seen.Add(f.MemberId)) continue;
                    page.Entries.Add(new LeaderboardEntry
                    {
                        Rank = 0, // no score yet
                        Kind = LeaderboardEntryKind.Player,
                        PublicId = CommanderAlias.Tag(f.MemberId),
                        DisplayName = CommanderNamePolicy.SafeDisplayName(f.FullName, f.MemberId),
                        Handle = CommanderNamePolicy.PublicHandle(f.FullName),
                        Score = 0,
                    });
                }
            }

            page.TotalCount = page.Entries.Count;
        }
    }
}
